using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using static ESportsClub.Club.LegacyTitleGameSettings;

namespace ESportsClub.Club
{
    public sealed partial class LegacyOpeningMailbox
    {
        private static string RetirementReportTitle => Localize("本赛季已经结束，以下选手已经正式宣布退役：",
            "The following players retired at the end of the season.");

        private static string RetirementMessage(string name) => Localize(
            $"本赛季的比赛已经结束，{name}已经决定结束他的职业生涯，他说会怀念在俱乐部里的时光，祝愿他今后的生活一帆风顺。",
            $"{name} has decided to retire now that the season is over. He says he will miss his time at the club. We wish him all the best.");
        private readonly Dictionary<(int MemberId, DateTime Day), LegacyOpeningMailGroup> retirementGroups = new();
        private readonly Dictionary<(int Member, DateTime Day), LegacyOpeningMailGroup> contractDepartureGroups = new();
        private readonly Dictionary<LegacyOpeningLeague.ArrivalLetter, LegacyOpeningMailGroup> arrivalGroups = new();
        private LegacyOpeningMailGroup selectedRetirement;
        private RectTransform retirementPaper, retirementReportPaper;
        private LegacyOpeningRetirementMailTable retirementTable;
        private ScrollRect retirementScroll;
        private Text retirementText;
        private Button viewDeparturePlayer;
        private LegacyOpeningTrainingSidebar arrivalSidebar;
        private LegacyFormerMemberSidebar departureSidebar;
        private int departurePlayerId;

        internal event Action RetirementMailChanged;
        internal event Action<LegacyOpeningLeague.RetirementNotice> RetiredProfileRequested;

        private void RefreshRetirementGroups()
        {
            foreach (var group in retirementGroups.Values)
                group.gameObject.SetActive(false);
            if (category.value is not (0 or TeamCategory))
                return;

            foreach (var notice in league.RetiredPlayers.Where(item => item.Day <= currentDate.Date))
            {
                var key = (notice.Member.Id, notice.Day);
                ShowRetirementRow(key, Localize("队内选手退役", "Player retirement"), notice.Read, () =>
                {
                    string name = notice.Member.Draft.PlayerIdentity.Name;
                    OpenRetirementMail(retirementGroups[key], notice.Member.Id, notice.Read,
                        RetirementMessage(name),
                        () => notice.Read = true);
                });
            }

            foreach (var report in league.RetirementReports.Where(item => item.Day <= currentDate.Date))
            {
                var key = (0, report.Day);
                ShowRetirementRow(key, RetirementReportTitle, report.Read, () =>
                {
                    PrepareRetirementMail(retirementGroups[key]);
                    if (retirementTable == null)
                    {
                        retirementReportPaper = CreateMailPaper("Retirement Report");
                        retirementTable = new LegacyOpeningRetirementMailTable(retirementReportPaper, league, sender.font,
                            RetirementReportTitle, member => RetiredProfileRequested?.Invoke(member));
                    }
                    retirementTable.SetDescription(RetirementReportTitle);
                    retirementTable.Show(report.Members);
                    bool wasRead = report.Read;
                    report.Read = true;
                    RefreshRetirementReadState(wasRead);
                });
            }
        }

        private void ShowRetirementRow((int MemberId, DateTime Day) key, string title, bool read, Action select)
        {
            if (!retirementGroups.TryGetValue(key, out var group))
            {
                group = Instantiate(groupTemplate, list.content, false);
                group.name = "Retirement Mail";
                var rect = (RectTransform)group.transform;
                rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.up;
                group.Initialize("队伍", select);
                retirementGroups.Add(key, group);
            }
            group.gameObject.SetActive(true);
            string date = key.Day == currentDate.Date ? todayLabel :
                string.Format(CultureInfo.InvariantCulture, daysAgoFormat, (currentDate.Date - key.Day).Days);
            group.SetCategoryLabel(Localize("队伍", "Team"));
            group.Show(true, date, title, SecretaryName, SecretaryPortrait);
            group.SetReadState(read, selected: false);
        }

        private void RefreshContractDepartureGroups()
        {
            foreach (var existing in contractDepartureGroups.Values)
                existing.gameObject.SetActive(false);
            foreach (var existing in arrivalGroups.Values)
                existing.gameObject.SetActive(false);
            if (category.value is not (0 or TransferCategory))
                return;

            foreach (var notice in league.ArrivalLettersOn(currentDate))
            {
                if (!arrivalGroups.TryGetValue(notice, out var group))
                {
                    group = Instantiate(groupTemplate, list.content, false);
                    group.name = "Player Joined Mail " + notice.Player.Id;
                    var rect = (RectTransform)group.transform;
                    rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.up;
                    group.Initialize("转会", () =>
                    {
                        if (!group.HasMail || !league.ArrivalLettersOn(currentDate).Contains(notice)) return;
                        string name = Sender().Draft.PlayerIdentity.Name;
                        OpenRetirementMail(group, notice.Player.Id, notice.Read,
                            Localize($"我是{name}，今天已经正式加入了您的俱乐部，我会在新俱乐部中表现出最好的自己，让我们拭目以待。",
                                $"I'm {name} and am now part of the team. I'll do my best and let's see what we can do."),
                            () => notice.Read = true);
                    });
                    arrivalGroups.Add(notice, group);
                }
                // Retain the original letter if the player's market record has since expired.
                LegacyOpeningLeague.LeagueMember Sender() => LetterPlayer(notice.Player.Id).Player ?? notice.Player;
                var player = Sender();
                string date = notice.Day == currentDate.Date ? todayLabel :
                    string.Format(CultureInfo.InvariantCulture, daysAgoFormat, (currentDate.Date - notice.Day).Days);
                group.gameObject.SetActive(true);
                group.SetCategoryLabel(Localize("转会", "Transfer"));
                group.Show(true, date, Localize("新选手加入", "New Player Joined"), player.Draft.PlayerIdentity.Name, player: player);
                group.SetReadState(notice.Read, selected: false);
            }

            foreach (var notice in league.ContractDepartures.Where(item => !item.Record.terminated && item.Day <= currentDate.Date))
            {
                var key = (notice.Member.Id, notice.Day);
                if (!contractDepartureGroups.TryGetValue(key, out var group))
                {
                    group = Instantiate(groupTemplate, list.content, false);
                    group.name = "Contract Departure Mail";
                    var rect = (RectTransform)group.transform;
                    rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.up;
                    var row = group;
                    group.Initialize("转会", () => OpenRetirementMail(row, notice.Member.Id, notice.Read,
                        Localize("我的合同已经结束，成为自由选手。很感谢这段时间，战队给了我很大帮助，希望大家可以继续加油！",
                            "My contract has ended and I'm now a free agent. Thanks for all the support. Good luck to everyone on the team!"),
                        () => notice.Read = true));
                    contractDepartureGroups.Add(key, group);
                }
                var identity = notice.Member.Draft.PlayerIdentity;
                string date = notice.Day == currentDate.Date ? todayLabel :
                    string.Format(CultureInfo.InvariantCulture, daysAgoFormat, (currentDate.Date - notice.Day).Days);
                group.gameObject.SetActive(true);
                group.SetCategoryLabel(Localize("转会", "Transfer"));
                group.Show(true, date, Localize("选手合同已结束", "Player contract expired"), identity.Name, player: notice.Member);
                group.SetReadState(notice.Read, selected: false);
            }
        }

        private void OpenRetirementMail(LegacyOpeningMailGroup group, int memberId, bool wasRead, string body, Action markRead)
        {
            PrepareRetirementMail(group);
            if (retirementPaper == null)
                CreateRetirementPaper();
            markRead();
            retirementText.text = body;
            retirementPaper.gameObject.SetActive(true);
            LayoutRebuilder.ForceRebuildLayoutImmediate(retirementScroll.content);
            retirementScroll.StopMovement();
            retirementScroll.verticalNormalizedPosition = 1f;
            departurePlayerId = memberId;
            ShowDeparturePlayer();
            RefreshRetirementReadState(wasRead);
        }

        // UIEmailContentPlayerEmail opens UITeamMember for arrival, expiry and retirement letters.
        private void ShowDeparturePlayer()
        {
            if (selectedRetirement == null || !retirementPaper.gameObject.activeSelf) return;
            var (player, _, owned) = LetterPlayer(departurePlayerId);
            viewDeparturePlayer.gameObject.SetActive(player != null);
            if (player == null) return;
            LegacyOpeningTrainingView.SetValue(viewDeparturePlayer.GetComponentInChildren<Text>(true),
                Localize("选手资料", "Player profile"));
            // A letter may outlive a transfer or a contract. Only today's own squad can be edited.
            if (owned)
            {
                arrivalSidebar ??= CreateMailSidebar("Arrival", () =>
                {
                    // Editing the roster can replace the member and the sender's display name.
                    RefreshContractDepartureGroups();
                    selectedRetirement?.Open();
                    RetirementMailChanged?.Invoke();
                });
                arrivalSidebar.Show(league, currentDate, player);
                return;
            }
            ShowFormerMember(player);
        }

        private void ShowFormerMember(LegacyOpeningLeague.LeagueMember player)
        {
            departureSidebar ??= new LegacyFormerMemberSidebar(transform);
            departureSidebar.Show(league, currentDate, player);
        }

        private void PrepareRetirementMail(LegacyOpeningMailGroup group)
        {
            HidePlayerReports();
            HideSponsor();
            HideWinterTransfer();
            HideRegistration();
            HideCupReward();
            HidePayroll();
            HideMemberEvent();
            HideRetirementMail();
            message.SetActive(false);
            if (welcomeGroup >= 0)
                groups[welcomeGroup].SetReadState(league.WelcomeMail.IsRead, selected: false);

            selectedRetirement = group;
        }

        private void RefreshRetirementReadState(bool wasRead)
        {
            selectedRetirement.SetReadState(read: true, selected: true);
            RefreshUnreadCount();
            if (!wasRead)
                RetirementMailChanged?.Invoke();
        }

        private void CreateRetirementPaper()
        {
            retirementPaper = CreateMailPaper("Retirement Mail Content");
            retirementScroll = CreatePlayerLetter(retirementPaper, out retirementText);
            var footer = LoadSponsorPart("SponsorMailControls", retirementPaper);
            footer.anchorMin = Vector2.zero;
            footer.anchorMax = Vector2.right;
            footer.sizeDelta = new Vector2(0, 50);
            footer.anchoredPosition = new Vector2(0, -50.5f);
            viewDeparturePlayer = footer.GetComponentInChildren<Button>(true);
            viewDeparturePlayer.name = "Open Departure Player";
            viewDeparturePlayer.transform.GetChild(1).gameObject.SetActive(false);
            viewDeparturePlayer.onClick.AddListener(ShowDeparturePlayer);
        }

        private ScrollRect CreatePlayerLetter(RectTransform paper, out Text body)
        {
            var viewport = new GameObject("Viewport", typeof(RectTransform), typeof(RectMask2D)).GetComponent<RectTransform>();
            viewport.SetParent(paper, false);
            FitBody(viewport);
            var prefab = Resources.Load<GameObject>("UI/Club/mail_content_player_text");
            var content = (RectTransform)Instantiate(prefab, viewport, false).transform;
            body = content.Find("Text").GetComponent<Text>();
            body.font = sender.font;
            var scroll = paper.gameObject.AddComponent<ScrollRect>();
            scroll.viewport = viewport;
            scroll.content = content;
            scroll.horizontal = false;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            return scroll;
        }

        private void HideRetirementMail()
        {
            if (selectedRetirement != null)
                selectedRetirement.SetReadState(selectedRetirement.Read, selected: false);
            selectedRetirement = null;
            if (arrivalSidebar != null)
            {
                arrivalSidebar.ClosePool();
                arrivalSidebar.Show(league, currentDate, null);
            }
            departureSidebar?.Hide();
            if (retirementPaper != null)
                retirementPaper.gameObject.SetActive(false);
            if (retirementReportPaper != null)
                retirementReportPaper.gameObject.SetActive(false);
            HidePublicityMail();
            HideEndorsementMail();
            if (outgoingSalePaper != null)
                outgoingSalePaper.gameObject.SetActive(false);
            if (contractReminderPaper != null)
                contractReminderPaper.gameObject.SetActive(false);
        }
    }

    // Shared read-only player sheet for departures, old mail and paid installments.
    internal sealed class LegacyFormerMemberSidebar
    {
        private readonly LegacyOpeningPlayerDetail departureProfile;
        private readonly RectTransform departureSidebar;
        private readonly Action localizeDeparture;

        internal LegacyFormerMemberSidebar(Transform parent, Action closed = null)
        {
            departureProfile = LegacyOpeningFpsTacticManagerView.CreateProfile(parent, out var frame);
            departureSidebar = (RectTransform)frame.transform;
            departureSidebar.name = "Departure Sidebar";
            departureSidebar.anchoredPosition -= ((RectTransform)parent).anchoredPosition;
            var scroll = (RectTransform)departureProfile.GetComponentInParent<ScrollRect>(true).transform;
            scroll.anchoredPosition = new Vector2(232.5f, -460);
            scroll.sizeDelta = new Vector2(435, 803);
            LegacyOpeningCareerMenu.Bind(departureSidebar, "Btn_Close", "Close Departure Sidebar", () =>
            {
                Hide();
                closed?.Invoke();
            }).transform.SetAsLastSibling();
            localizeDeparture = BindCaptions(frame);
        }

        internal void Hide() => departureSidebar.gameObject.SetActive(false);

        internal void Show(LegacyOpeningLeague league, DateTime currentDate, LegacyOpeningLeague.LeagueMember player)
        {
            localizeDeparture();
            departureSidebar.gameObject.SetActive(true);
            departureSidebar.SetAsLastSibling();
            LegacyOpeningTrainingView.SetValue(departureSidebar.Find("Title/Text").GetComponent<Text>(),
                LegacyOpeningCommunicationView.MemberName(player));
            var retirement = league.RetirementHistory.FirstOrDefault(item => item.Member.Id == player.Id && item.Day <= currentDate);
            var day = retirement?.Day ?? currentDate;
            var club = player.TeamId == 0 ? null : league.GetMatchTeam(player.TeamId);
            var caption = club == null ? Localize("自由选手", "Free agent") : club.Id == league.PlayerTeam.Id ?
                league.GetDomesticLeagueName(league.GetEnrolledLeagueId(day)) : club.Name;
            departureProfile.SetVisible(true);
            departureProfile.SetMatchTeam(club, league.IdentityEditConfig.Colors, caption, false);
            departureProfile.Show(player, league, LegacyOpeningCoachView.TrainingPositionName, day, retirement != null);
            departureProfile.ShowOverview();
        }
    }
}
