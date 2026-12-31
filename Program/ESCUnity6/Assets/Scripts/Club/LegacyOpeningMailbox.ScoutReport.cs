using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using static ESportsClub.Club.LegacyTitleGameSettings;
using Candidate = ESportsClub.Club.LegacyOpeningRecruitment.Candidate;
using Seek = ESportsClub.Club.LegacyOpeningScouting.Seek;

namespace ESportsClub.Club
{
    public sealed partial class LegacyOpeningMailbox
    {
        private RectTransform scoutPaper, scoutContent, scoutList, scoutTemplate;
        private ScrollRect scoutScroll;
        private RectTransform scoutProfile;
        private Button confirmScout;
        private Text scoutSummary;
        private Seek scoutNotice;
        private Candidate selectedScout;
        private string scoutOrder;
        private bool scoutDescending;
        private readonly List<RectTransform> scoutLines = new();
        private readonly List<Candidate> scoutOrderRows = new();
        internal event Action<Seek, Candidate> ScoutCandidateRequested;

        private void CreateScoutLetter()
        {
            scoutPaper = CreateMailPaper("Player Market Letter");
            var viewport = new GameObject("Scout Report Viewport", typeof(RectTransform), typeof(RectMask2D))
                .GetComponent<RectTransform>();
            viewport.SetParent(scoutPaper, false);
            FitBody(viewport);
            scoutScroll = scoutPaper.gameObject.AddComponent<ScrollRect>();
            scoutScroll.viewport = viewport;
            scoutScroll.horizontal = false;
            scoutScroll.movementType = ScrollRect.MovementType.Clamped;
            scoutScroll.scrollSensitivity = 35;
            scoutContent = (RectTransform)LegacyOpeningCareerMenu.Instantiate(
                "UI/Club/mail_content_player_market", viewport, "Content_PlayerMarketView", sender.font).transform;
            scoutScroll.content = scoutContent;
            scoutContent.GetComponent<VerticalLayoutGroup>().childForceExpandWidth = true;
            scoutList = (RectTransform)scoutContent.Find("TeamMember");
            scoutTemplate = (RectTransform)scoutList.Find("Item");
            scoutTemplate.gameObject.SetActive(false);
            var description = scoutContent.Find("description");
            description.GetComponent<Text>().raycastTarget = false;
            var market = description.Find("Market").GetComponent<Button>();
            market.name = "View Scout Report From Mail";
            market.GetComponentInChildren<Text>(true).raycastTarget = true;
            market.onClick.AddListener(() =>
            {
                if (showingSocial?.ScoutReport is { } report)
                    ScoutReportRequested?.Invoke(report);
            });
            confirmScout = CreateFinanceMailConfirmation(scoutPaper, "Acknowledge Social Mail", () =>
            {
                if (showingSocial?.ScoutReport == null || showingSocial.Acknowledge?.Invoke() != true)
                    return;
                RefreshScoutReport();
                SocialNoticeChanged?.Invoke();
            });
            scoutSummary = LegacyOpeningScheduleView.Label("Club Social Mail Body", confirmScout.transform.parent,
                sender.font, "", 17, new Vector2(.012f, 0), new Vector2(.80f, 1), TextAnchor.MiddleLeft);
            scoutSummary.resizeTextForBestFit = true;
            scoutSummary.resizeTextMinSize = 13;
            scoutSummary.resizeTextMaxSize = 17;
            scoutSummary.raycastTarget = false;
            foreach (Transform header in scoutContent.Find("title"))
            {
                if (!header.gameObject.activeSelf) continue;
                string key = header.name;
                var sort = header.GetComponent<Button>();
                var caption = header.GetComponent<Text>();
                caption.raycastTarget = true;
                caption.resizeTextForBestFit = true;
                caption.resizeTextMaxSize = caption.fontSize;
                caption.resizeTextMinSize = 11;
                sort.onClick.AddListener(() =>
                {
                    if (showingSocial?.ScoutReport == null) return;
                    scoutDescending = key == scoutOrder && !scoutDescending;
                    scoutOrder = key;
                    RefreshScoutRows(reset: true);
                });
            }
        }

        private void HideScoutLetter()
        {
            if (scoutPaper == null || scoutNotice == null) return;
            scoutPaper.gameObject.SetActive(false);
            CloseScoutProfile();
            scoutNotice = null;
            selectedScout = null;
            scoutOrderRows.Clear();
            foreach (var row in scoutLines)
            {
                row.GetComponent<Button>().onClick.RemoveAllListeners();
                row.Find("follow").GetComponent<Button>().onClick.RemoveAllListeners();
                row.Find("signbtn").GetComponent<Button>().onClick.RemoveAllListeners();
                row.gameObject.SetActive(false);
            }
        }

        private void ShowScoutLetter(Seek report)
        {
            if (scoutPaper == null) CreateScoutLetter();
            bool reset = scoutNotice != report;
            if (reset)
            {
                CloseScoutProfile();
                scoutNotice = report;
                selectedScout = null;
                scoutOrder = "follow";
                scoutDescending = false;
            }
            scoutPaper.gameObject.SetActive(true);
            int count = league.Scouting.SeekResults(report).Count;
            var description = scoutContent.Find("description");
            description.GetComponent<Text>().text = Localize($"搜寻结束，共找到 {count} 名候选选手。",
                count == 1 ? "The search found one prospect." : $"The search found {count} prospects.");
            description.Find("View Scout Report From Mail/Text").GetComponent<Text>().text = Localize("选手市场", "Player market");
            SetFinanceMailConfirmation(confirmScout, report.Pending);
            confirmScout.name = report.Pending ? "Acknowledge Social Mail" : "Acknowledged Scout Report";
            scoutSummary.text = ScoutReportBody(report);
            RefreshScoutRows(reset);
            socialGroups[showingSocial.Key].SetReadState(showingSocial.IsRead(), selected: true);
            RefreshUnreadCount();
        }

        private bool ScoutFollowed(Candidate candidate) =>
            league.ContractMarket.IsFollowed(league.RecruitedMemberId(candidate.Sequence));

        private void RefreshScoutRows(bool reset)
        {
            var report = showingSocial?.ScoutReport;
            if (report == null) return;
            foreach (Transform header in scoutContent.Find("title"))
            {
                if (!header.gameObject.activeSelf) continue;
                header.GetComponent<Text>().text = header.name switch
                {
                    "follow" => Localize("关注", "Follow"),
                    "potential" => Localize("潜力", "Potential"),
                    "id" => "ID",
                    "age" => Localize("年龄", "Age"),
                    "position" => Localize("位置", "Role"),
                    "style" => Localize("了解程度", "Knowledge"),
                    "club" => Localize("俱乐部", "Club"),
                    "nation" => Localize("国家", "Country"),
                    "value" => Localize("身价", "Value"),
                    _ => ""
                };
                var arrow = header.GetChild(0);
                arrow.gameObject.SetActive(header.name == scoutOrder);
                arrow.localEulerAngles = new Vector3(0, 0, scoutDescending ? -90 : 90);
            }
            var found = league.Scouting.SeekResults(report);
            IComparable Value(Candidate c) => scoutOrder switch
            {
                "follow" => ScoutFollowed(c),
                "potential" => c.Player.GetPotentialRating(league.RatingMagnification),
                "id" => c.Player.PlayerIdentity.Nickname,
                "age" => currentDate.Year - c.Player.PlayerIdentity.BirthDate.Year,
                "position" => c.Player.Positions[0],
                "style" => league.Scouting.ProspectReport(c, currentDate).Knowledge,
                "club" => league.Recruitment.WasSigned(c),
                "nation" => c.Player.PlayerIdentity.Nation,
                "value" => league.ContractMarket.KnownFreeAgentValue(c, currentDate) ?? 0L,
                _ => 0
            };
            // Preserve the selected row when toggling follow, assigning a scout or returning from a contract.
            if (reset || scoutOrderRows.Count != found.Count)
            {
                scoutOrderRows.Clear();
                scoutOrderRows.AddRange(scoutDescending ? found.OrderByDescending(Value) : found.OrderBy(Value));
            }
            int index = 0;
            foreach (var candidate in scoutOrderRows)
            {
                if (index == scoutLines.Count)
                {
                    var row = Instantiate(scoutTemplate, scoutList, false);
                    if (!row.TryGetComponent<LayoutElement>(out var size)) size = row.gameObject.AddComponent<LayoutElement>();
                    size.preferredHeight = 60;
                    size.preferredWidth = 1055;
                    scoutLines.Add(row);
                }
                BindScoutCandidate(scoutLines[index], candidate, index);
                index++;
            }
            for (; index < scoutLines.Count; index++) scoutLines[index].gameObject.SetActive(false);
            LayoutRebuilder.ForceRebuildLayoutImmediate(scoutContent);
            if (reset)
            {
                scoutScroll.StopMovement();
                scoutScroll.verticalNormalizedPosition = 1;
            }
        }

        private void BindScoutCandidate(RectTransform row, Candidate candidate, int index)
        {
            row.name = "Scout Mail Candidate " + candidate.Sequence;
            row.gameObject.SetActive(true);
            var player = candidate.Player;
            var identity = player.PlayerIdentity;
            var button = row.GetComponent<Button>();
            button.image.raycastTarget = true;
            button.image.color = selectedScout == candidate ? new Color32(21, 212, 255, 64) :
                index % 2 == 0 ? new Color32(105, 159, 171, 64) : new Color32(78, 105, 127, 64);
            button.onClick.RemoveAllListeners();
            button.onClick.AddListener(() => ShowScoutProfile(candidate));
            var follow = row.Find("follow").GetComponent<Button>();
            follow.transform.Find("Image").gameObject.SetActive(ScoutFollowed(candidate));
            follow.targetGraphic.raycastTarget = true;
            follow.onClick.RemoveAllListeners();
            follow.onClick.AddListener(() =>
            {
                if (showingSocial?.ScoutReport != scoutNotice) return;
                league.ContractMarket.ToggleFollow(league.RecruitedMemberId(candidate.Sequence));
                follow.transform.Find("Image").gameObject.SetActive(ScoutFollowed(candidate));
                SocialNoticeChanged?.Invoke();
            });
            void Cell(string path, string text)
            {
                var label = row.Find(path).GetComponent<Text>();
                label.text = text;
                label.supportRichText = false;
                label.resizeTextMaxSize = Math.Max(14, label.fontSize);
                label.resizeTextMinSize = 11;
                label.resizeTextForBestFit = true;
            }
            Cell("nickName", identity.Nickname);
            Cell("Age", (currentDate.Year - identity.BirthDate.Year).ToString());
            Cell("knownledge", LegacyOpeningScoutingView.Percent(league.Scouting.ProspectReport(candidate, currentDate).Knowledge));
            LegacyRosterPortraits.ShowNationFlag(row.Find("Nation").GetComponent<Image>(), identity.Nation);
            LegacyRosterStars.Bind(row.Find("potential/potential")).Show(player.GetPotentialRating(league.RatingMagnification),
                player.GetOverallRating(league.RatingMagnification));
            row.Find("Position/Position3").gameObject.SetActive(false);
            row.Find("Position/Position2").gameObject.SetActive(false);
            Cell("Position/Position1/Text", LegacyOpeningFreeMarketView.InvestigationRole(league, player.Positions[0]));
            foreach (var role in row.Find("Position").GetComponentsInChildren<Button>()) role.enabled = false;
            row.Find("clubicon").gameObject.SetActive(false);
            var value = league.ContractMarket.KnownFreeAgentValue(candidate, currentDate);
            Cell("value", value.HasValue ? FormatMoney(value.Value) : Localize("待考察", "Unknown"));
            bool signed = league.Recruitment.WasSigned(candidate);
            bool available = league.Recruitment.CanListScoutCandidate(candidate, currentDate);
            bool eligible = available && league.Recruitment.OffersLeft(candidate, currentDate) > 0;
            var offer = row.Find("signbtn").GetComponent<Button>();
            offer.targetGraphic.raycastTarget = true;
            offer.interactable = eligible;
            offer.transform.Find("green").gameObject.SetActive(eligible);
            offer.transform.Find("gray").gameObject.SetActive(!eligible);
            Cell("signbtn/Text", signed ? Localize("已签约", "Signed") : !available ? Localize("已过期", "Expired") :
                eligible ? Localize("转会", "Negotiate") : Localize("机会用完", "No offers"));
            offer.onClick.RemoveAllListeners();
            offer.onClick.AddListener(() =>
            {
                if (showingSocial?.ScoutReport != scoutNotice || !offer.IsInteractable()) return;
                CloseScoutProfile();
                selectedScout = candidate;
                ScoutCandidateRequested?.Invoke(scoutNotice, candidate);
            });
        }

        private void CloseScoutProfile()
        {
            if (scoutProfile == null) return;
            scoutProfile.gameObject.SetActive(false);
            Destroy(scoutProfile.gameObject);
            scoutProfile = null;
        }

        private void ShowScoutProfile(Candidate candidate)
        {
            CloseScoutProfile();
            selectedScout = candidate;
            RefreshScoutRows(reset: false);
            // The mailbox root only spans the inbox. Align the player sheet with the club canvas.
            var home = (RectTransform)transform.parent;
            scoutProfile = new GameObject("Scout Mail Profile", typeof(RectTransform)).GetComponent<RectTransform>();
            scoutProfile.SetParent(transform, false);
            scoutProfile.sizeDelta = home.rect.size;
            scoutProfile.position = home.TransformPoint(home.rect.center);
            var panel = scoutProfile;
            void PositionSheet(RectTransform sheet)
            {
                sheet.anchorMin = sheet.anchorMax = sheet.pivot = new Vector2(1, .5f);
                sheet.anchoredPosition = new Vector2(-10, 0);
                LegacyOpeningCareerMenu.Bind(sheet, "Btn_Close", "Close Scout Mail Profile", CloseScoutProfile);
            }
            if (league.Recruitment.WasSigned(candidate))
            {
                var member = league.AllPlayerMembers.FirstOrDefault(m => m.Id == league.RecruitedMemberId(candidate.Sequence));
                if (member != null)
                {
                    var profile = LegacyOpeningPlayerContractSheet.OwnedProfile(panel, league, member, currentDate, null,
                        out var side, out var scroll);
                    PositionSheet((RectTransform)side);
                    profile.ShowOverview();
                    scroll.verticalNormalizedPosition = 1;
                    return;
                }
            }
            CanvasGroup controls = null;
            var rect = (RectTransform)LegacyOpeningFreeMarketView.AgentProfile(panel, panel, sender.font, league, currentDate,
                candidate, LegacyOpeningFreeMarketView.InvestigationRole(league, candidate.Player.Positions[0]), () =>
                {
                    if (panel != scoutProfile || !controls.interactable ||
                        !league.Recruitment.CanListScoutCandidate(candidate, currentDate)) return;
                    new LegacyOpeningScoutSearchView(panel, controls, sender.font, league, currentDate,
                        scoutNotice.observerId, _ =>
                        {
                            RefreshScoutRows(false);
                            ShowScoutProfile(candidate);
                            SocialNoticeChanged?.Invoke();
                        }, candidate);
                }, out _);
            controls = LegacyOpeningFreeMarketView.ProfileControls(rect);
            PositionSheet(rect);
            if (!league.Recruitment.CanListScoutCandidate(candidate, currentDate))
                rect.GetComponentsInChildren<Button>(true).Single(b => b.name == "Contract Scout Player").interactable = false;
        }
    }
}
