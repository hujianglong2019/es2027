using System;
using System.Linq;
using UnityEngine;
using static ESportsClub.Club.LegacyTitleGameSettings;
using UnityEngine.UI;
using Email = ESportsClub.Club.LegacyOpeningSettings.EmailType;
using TeamSeason = ESportsClub.Club.LegacyOpeningLeagueResultMail.TeamSeason;

namespace ESportsClub.Club
{
    public sealed partial class LegacyOpeningMailbox
    {
        [SerializeField] private Sprite[] seasonTrophies;
        private TeamSeason[] visibleTeamSeasonResults = Array.Empty<TeamSeason>();
        private TeamSeason shownTeamSeasonResult;
        private GameObject teamPrizeFooter;
        internal Func<TeamSeason, Action, bool> TeamPrizeLedgerRequested { private get; set; }

        internal static string TeamPrizeAction(LegacyOpeningLeague state, TeamSeason season)
        {
            if (season.Data.prize <= 0)
                return Localize("查看战队赛季结果", "View team results");
            if (!season.Pending)
                return Localize("查看联赛奖金回执", "View league prize receipt");
            return state.Settings.IsEmailAutoConfirmed(Email.LeagueSeasonResultTeam)
                ? Localize("打开并领取联赛奖金", "Open & claim league prize")
                : Localize("查看待领联赛奖金", "View unclaimed league prize");
        }

        private static string TeamSeasonSubject(TeamSeason season) => season.Data.rank switch
        {
            1 => Localize("战队赛季结果 · 冠军", "Season results · Champions"),
            2 => Localize("战队赛季结果 · 亚军", "Season results · Runners-up"),
            3 => Localize("战队赛季结果 · 季军", "Season results · Third place"),
            _ => Localize("战队赛季结果", "Season results")
        };

        private void OpenTeamSeasonMail(TeamSeason season)
        {
            PrepareLeagueResultPaper();
            shownTeamSeasonResult = season;
            bool changed = season.MarkRead();
            if (league.Settings.IsEmailAutoConfirmed(Email.LeagueSeasonResultTeam))
                changed |= league.LeagueResultMail.TryClaim(season, currentDate);
            RenderTeamSeasonMail(season);
            ShowLeagueResultPaper(season.Id, changed);
        }

        internal void BindTeamSeasonPodium(Transform body, LegacyOpeningLeague state, TeamSeason season, Font font,
            Action<Graphic, int> bindExternalClub = null)
        {
            var division = state.LeagueOptions.Single(option => option.Id == season.CompetitionId);
            var places = new[] { "first", "second", "third" };
            for (int i = 0; i < places.Length; i++)
            {
                var place = body.Find(places[i]);
                if (place == null)
                {
                    // Only the standings are reused outside the original 903 letter, never its claim controls.
                    var original = Resources.Load<GameObject>("UI/Club/mail_content_team_season");
                    place = Instantiate(original.transform.Find("Content/" + places[i]), body, false);
                    place.name = places[i];
                    foreach (var label in place.GetComponentsInChildren<Text>(true))
                    {
                        label.font = font;
                        label.raycastTarget = false;
                    }
                }
                var club = state.GetMatchTeam(season.Data.podium[i]);
                // The original atlas orders the three divisions from level 2 to level 4.
                place.GetComponent<Image>().sprite = seasonTrophies[(division.Level - 2) * 3 + i];
                var badge = LegacyClubBadgeView.BindOriginal(place.Find($"clubicon{i + 1}"));
                badge.ShowNamedBadge(club.Name, club.BadgeFigure, state.IdentityEditConfig.Colors);
                if (place.IsChildOf(transform)) BindMailClub(badge, club.Id);
                else bindExternalClub?.Invoke(badge.ClubNameLabel, club.Id);
                place.Find($"prize{i + 1}").GetComponent<Text>().text = FormatMoney(division.RankPrize(i + 1));
            }
        }

        private void RenderTeamSeasonMail(TeamSeason season)
        {
            var content = (RectTransform)LegacyOpeningCareerMenu.Instantiate("UI/Club/mail_content_team_season",
                leagueResultScroll.viewport, "Content_ThisSeasonResultTeam", sender.font).transform;
            leagueResultScroll.content = content;
            var data = season.Data;
            var division = league.LeagueOptions.Single(option => option.Id == season.CompetitionId);
            var body = content.Find("Content");
            BindTeamSeasonPodium(body, league, season, sender.font);

            var rank = body.Find("content").GetComponent<Text>();
            rank.name = "Team Season Rank";
            rank.GetComponent<ContentSizeFitter>().enabled = false;
            rank.rectTransform.sizeDelta = new Vector2(590, 72);
            rank.alignment = TextAnchor.MiddleLeft;
            rank.fontSize = 24;
            string movement = data.promoted ? Localize(" · 晋级", " · Promoted") :
                data.relegated ? Localize(" · 降级", " · Relegated") : "";
            rank.text = Localize($"{division.DisplayName} · 第 {data.rank} 名{movement}",
                $"{division.DisplayName} · Rank {data.rank}{movement}");
            var matches = Detail("Team Season Matches", 76);
            float winRate = data.played == 0 ? 0f : 100f * data.wins / data.played;
            matches.text = Localize($"本赛季 {data.played} 场，胜 {data.wins} 场，胜率 {winRate:0.0}%",
                $"Played {data.played}    Won {data.wins}    Win rate {winRate:0.0}%");
            var status = Detail("Team Season Claim Status", 146);
            status.text = ClaimStatus();

            content.Find("title/Text").GetComponent<Text>().text = Localize("赛季奖金", "Season rewards");
            var prize = content.Find("Items/item");
            SetFinanceAmount(SetFinanceLine(prize, Localize("联赛奖金", "League prize")), data.prize);
            // Keep the two awards independent, even if both require a reply.
            if (league.LeagueSponsors.SeasonBonus(data.season, currentDate) is { } bonus)
            {
                var row = Instantiate(prize, prize.parent, false);
                row.name = "Team Season Sponsor Bonus";
                string brand = league.LeagueSponsors.PaymentContract(bonus).DisplayName;
                SetFinanceAmount(SetFinanceLine(row, Localize("赞助奖金 · ", "Sponsor bonus · ") + brand),
                    league.LeagueSponsors.Amount(bonus));
                if (StatementMail(bonus) is { } notice)
                {
                    string action = bonus.paid ? Localize("查看赞助回执", "View sponsor receipt") :
                        league.Settings.IsEmailAutoConfirmed(notice.MailType)
                            ? Localize("打开并领取赞助奖金", "Open & claim sponsor bonus")
                            : Localize("查看待领赞助奖金", "View unclaimed bonus");
                    var link = RowButton(row, "Open Team Season Sponsor", action);
                    link.onClick.AddListener(() =>
                    {
                        if (shownTeamSeasonResult != season || !link.gameObject.activeInHierarchy ||
                            FindSponsorNotice(notice.Key) is not { } live)
                            return;
                        var origin = (season, category.value, list.verticalNormalizedPosition);
                        category.SetValueWithoutNotify(SponsorCategory);
                        RefreshInbox(false, sponsor: live);
                        if (displayedSponsor?.Key == live.Key && leagueResultGroups.ContainsKey(season.Id))
                            SetTeamSeasonReturn(origin);
                    });
                }
                else
                {
                    // A disabled 904 still belongs to this season. Never auto-claim it when opening 903.
                    var state = RowButton(row, "Team Season Sponsor Status", bonus.paid
                        ? Localize("赞助奖金已到账", "Sponsor bonus paid") : Localize("领取赞助奖金", "Claim sponsor bonus"));
                    void ShowPaidBonus(LegacyOpeningLeagueSponsors.Entry posted)
                    {
                        state.interactable = false;
                        state.GetComponentInChildren<Text>().text = Localize("赞助奖金已到账", "Sponsor bonus paid");
                        if (SponsorLedgerRequested == null)
                            return;
                        state.gameObject.SetActive(false);
                        var ledger = RowButton(row, "Open Team Season Sponsor Ledger",
                            Localize("已到账 · 查看流水", "Paid · View transaction"));
                        ledger.onClick.AddListener(() =>
                        {
                            if (shownTeamSeasonResult != season || !ledger.isActiveAndEnabled)
                                return;
                            float position = leagueResultScroll.verticalNormalizedPosition;
                            ShowSponsorLedger(posted, located =>
                            {
                                RefreshInbox(false, teamResult: season);
                                if (shownTeamSeasonResult != season)
                                    return;
                                leagueResultScroll.verticalNormalizedPosition = position;
                                if (!located && leagueResultScroll.content.Find(
                                    "Items/Team Season Sponsor Bonus/Open Team Season Sponsor Ledger") is { } action)
                                    action.GetComponentInChildren<Text>().text = Localize("未找到对应流水", "Transaction not found");
                            });
                        });
                    }

                    if (bonus.paid)
                        ShowPaidBonus(bonus);
                    else
                        state.onClick.AddListener(() =>
                        {
                            if (shownTeamSeasonResult != season || !state.isActiveAndEnabled || !state.IsInteractable() ||
                                league.Settings.IsEmailEnabled(Email.LeagueSponsorPromotion) ||
                                !league.LeagueSponsors.TryCollectPayment(bonus, currentDate, out var posted))
                                return;
                            ShowPaidBonus(posted);
                            SponsorMailChanged?.Invoke();
                        });
                }
            }
            // 903 uses the original mail footer. A separate sponsor receipt must never claim the league prize.
            Button confirm = null;
            Text caption = null;
            confirm = CreateFinanceMailConfirmation(leagueResultPaper, "Confirm Season Team Prize", ClaimPrize);
            teamPrizeFooter = confirm.transform.parent.gameObject;
            caption = confirm.transform.GetChild(0).GetComponent<Text>();
            caption.resizeTextMinSize = 14;
            caption.resizeTextMaxSize = 20;
            caption.resizeTextForBestFit = true;
            RefreshPrize();
            if (!season.Pending)
                BindPrizeLedger();

            void RefreshPrize()
            {
                SetFinanceMailConfirmation(confirm, season.Pending);
                caption.text = ClaimCaption();
            }

            void ClaimPrize()
            {
                if (shownTeamSeasonResult != season || !confirm.isActiveAndEnabled || !confirm.IsInteractable() ||
                    !league.LeagueResultMail.TryClaim(season, currentDate))
                    return;
                status.text = ClaimStatus();
                RefreshPrize();
                BindPrizeLedger();
                leagueResultGroups[season.Id].SetPending(false);
                LeagueResultMailChanged?.Invoke();
            }
            LegacyOpeningBusinessView.PrepareCards(content);
            LayoutRebuilder.ForceRebuildLayoutImmediate(content);

            void BindPrizeLedger()
            {
                // Bind after cloning the sponsor row. Only the original league prize owns this link.
                if (data.prize <= 0 || TeamPrizeLedgerRequested == null)
                    return;
                var title = prize.Find("title").GetComponent<Text>();
                title.text = Localize("联赛奖金 · 查看流水 >", "League prize · View transaction >");
                BindLink(title);
                BindLink(prize.Find("value").GetComponent<Text>());

                void BindLink(Text label)
                {
                    label.raycastTarget = true;
                    var link = label.gameObject.AddComponent<Button>();
                    link.targetGraphic = label;
                    link.onClick.AddListener(() => OpenPrizeLedger(link));
                }
            }

            void OpenPrizeLedger(Button link)
            {
                var locate = TeamPrizeLedgerRequested;
                if (locate == null || season.Pending || shownTeamSeasonResult != season ||
                    !link.isActiveAndEnabled || !link.IsInteractable() || leagueResultScroll.content != content)
                    return;
                LegacyTitleSettingsView.PlayClick();
                float position = leagueResultScroll.verticalNormalizedPosition;
                ShowMailLedger(back => locate(season, back), located =>
                {
                    RefreshInbox(false, teamResult: season);
                    if (shownTeamSeasonResult != season || leagueResultScroll.content == null)
                    {
                        // A long-pending result can leave the inbox as soon as it is paid.
                        HideMailShell();
                        return;
                    }
                    leagueResultScroll.verticalNormalizedPosition = position;
                    if (located)
                        return;
                    var row = leagueResultScroll.content.Find("Items/item");
                    row.Find("title").GetComponent<Text>().text =
                        Localize("联赛奖金 · 无法定位流水", "League prize · Transaction unavailable");
                    row.Find("title").GetComponent<Button>().interactable = false;
                    row.Find("value").GetComponent<Button>().interactable = false;
                });
            }

            string ClaimStatus()
            {
                if (data.prize <= 0)
                    return season.Pending ? Localize("待确认", "Awaiting confirmation") : Localize("已确认", "Confirmed");
                if (season.Pending)
                    return Localize("待领取", "Unclaimed");
                string posted = FormatDate(new DateTime(season.Data.claimedTicks));
                return Localize($"联赛奖金已到账 · {posted}", $"League prize paid · {posted}");
            }

            string ClaimCaption() => !season.Pending ? Localize("已确认", "Confirmed") :
                data.prize > 0 ? Localize("领取联赛奖金", "Claim league prize") : Localize("确认", "Confirm");

            Text Detail(string name, float offset)
            {
                var line = Instantiate(rank, body, false);
                line.name = name;
                line.fontSize = 20;
                line.rectTransform.anchoredPosition -= new Vector2(0, offset);
                return line;
            }

            Button RowButton(Transform row, string name, string caption)
            {
                var template = Resources.Load<GameObject>(SponsorMailResources + "SponsorMailControls")
                    .GetComponentInChildren<Button>(true);
                var button = Instantiate(template, row, false);
                button.name = name;
                var rect = (RectTransform)button.transform;
                rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(.5f, .5f);
                rect.anchoredPosition = Vector2.zero;
                rect.sizeDelta = new Vector2(270, 40);
                var label = button.GetComponentInChildren<Text>(true);
                label.font = sender.font;
                label.text = caption;
                button.transform.GetChild(1).gameObject.SetActive(false);
                return button;
            }
        }
    }
}
