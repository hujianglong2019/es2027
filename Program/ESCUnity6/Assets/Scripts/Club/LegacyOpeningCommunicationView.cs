using System;
using System.Collections.Generic;
using System.Linq;
using static ESportsClub.Club.LegacyTitleGameSettings;
using UnityEngine;
using UnityEngine.UI;
using static ESportsClub.Club.LegacyOpeningBusinessView;
using static ESportsClub.Club.LegacyOpeningScheduleView;
using static ESportsClub.Club.LegacyOpeningSocialPanel;
using Member = ESportsClub.Club.LegacyOpeningLeague.LeagueMember;
using Offer = ESportsClub.Club.LegacyOpeningCommunication.Offer;
using Kind = ESportsClub.Club.LegacyOpeningCommunication.OfferKind;
using Status = ESportsClub.Club.LegacyOpeningCommunication.OfferStatus;
using Resource = ESportsClub.Club.LegacyOpeningCommunication.Resource;
using ResourceKind = ESportsClub.Club.LegacyOpeningCommunication.ResourceKind;
using TrainingSelection = ESportsClub.Club.LegacyOpeningCommunication.TrainingSelection;

namespace ESportsClub.Club
{
    internal sealed partial class LegacyOpeningCommunicationView
    {
        private static readonly string[] Positions = { "上单", "打野", "中单", "射手", "辅助" };
        private static readonly string[] Roles = { "", "战士", "法师", "刺客", "坦克", "射手", "辅助" };
        private static readonly string[] EnglishRoles = { "", "Fighter", "Mage", "Assassin", "Tank", "Marksman", "Support" };
        internal static string Role(int index) => English ? EnglishRoles[index] : Roles[index];
        private const int PageSize = 16;
        private readonly RectTransform root, panel, tradePanel, trainingPanel;
        private readonly Font font;
        private readonly Func<string, string> localize;
        private readonly Action changed, refreshCaptions;
        private readonly Action<int> openRelations;
        private readonly Transform tabs, tradePage, trainingPage;
        private readonly List<RectTransform> entries = new();
        private readonly HashSet<int> participants = new();
        private readonly Dictionary<int, List<int>> chosenHeroes = new();
        private LegacyOpeningLeague league;
        private DateTime day;
        private Kind tab;
        private int? selection;
        private int page, durationIndex;
        private Text feedback;
        private RectTransform memberWindow;
        private LegacyOpeningPlayerDetail memberProfile;
        private Text memberTitle;
        private Button closeMember;
        private Action refreshMemberCaptions;
        private int inspectedMember;

        internal bool IsOpen => root.gameObject.activeInHierarchy;
        internal int? InspectedMember => IsOpen && memberWindow != null && memberWindow.gameObject.activeInHierarchy &&
            league.AllPlayerMembers.Any(member => member.Id == inspectedMember) ? inspectedMember : null;

        internal LegacyOpeningCommunicationView(Transform parent, Font font, Func<string, string> localize,
            Action changed, Action close, Action<int> openRelations)
        {
            this.font = font;
            this.localize = localize;
            this.changed = changed;
            this.openRelations = openRelations;
            root = Rect("Club Communication", parent, Vector2.zero, Vector2.one);
            root.gameObject.AddComponent<Image>().color = Color.clear;
            LegacyOpeningHomeView.FitPageBackdrop(root.GetComponent<Image>());
            panel = LoadPanel("communication", root, "UICommunicationNew", font);
            tabs = Shell(panel, font, "外交", "Communication Heading", "Close Club Communication", close);
            Wire(tabs.Find("1 (0)"), "Communication Trades", () => ChangeTab(Kind.Trade));
            Wire(tabs.Find("1 (1)"), "Communication Training", () => ChangeTab(Kind.Training));
            tradePage = panel.Find("Trade");
            trainingPage = panel.Find("Train");
            tradePage.Find("AllRequests/Item").gameObject.SetActive(false);
            trainingPage.Find("ScrollView/Viewport/Train/Item").gameObject.SetActive(false);
            tradePanel = LoadPanel("communication_trade", panel, "UICommunicationNewTrade", font);
            trainingPanel = LoadPanel("communication_training", panel, "UITeamQuickTraining", font);
            tradePanel.anchoredPosition = trainingPanel.anchoredPosition = Vector2.zero;
            SetupTrade();
            SetupTraining();
            SetupHeroes();
            refreshCaptions = BindCaptions(root.gameObject);
            Close();
        }

        internal void Show(LegacyOpeningLeague state, DateTime currentDay, int? offerId = null)
        {
            league = state;
            day = currentDay.Date;
            var offer = state.Communication.Offers.FirstOrDefault(item => item.Id == offerId && item.OfferedOn <= day);
            tab = offer?.Kind ?? Kind.Trade;
            page = offer == null ? 0 : Math.Max(0, Array.IndexOf(Visible(), offer) / PageSize);
            tradeResult.SetActive(false);
            refreshCaptions();
            Copy(tabs, "Communication Trades/Text").text = Localize("商谈", "Trade");
            Copy(tabs, "Communication Training/Text").text = Localize("集训", "Training");
            root.SetAsLastSibling();
            root.gameObject.SetActive(true);
            SelectOffer(offer?.Id);
        }

        internal void Close() => root.gameObject.SetActive(false);

        internal void ReturnFromRelations()
        {
            // SelectOffer resets duration, participants and targets. Keep the open invitation and its scroll position.
            root.SetAsLastSibling();
            root.gameObject.SetActive(true);
            var roster = Roster();
            var member = roster.FirstOrDefault(player => player.Id == inspectedMember);
            // A player can leave the club through a contract opened from the relationship graph.
            participants.RemoveWhere(id => !roster.Any(player => player.Id == id) || Blocked(id).Length != 0);
            foreach (int id in chosenHeroes.Keys.Where(id => !roster.Any(player => player.Id == id)).ToArray())
                chosenHeroes.Remove(id);
            Refresh();
            if (member != null)
                ShowOfferMember(member);
            else
                memberWindow.gameObject.SetActive(false);
        }

        private static Text Caption(Selectable button) => button.GetComponentInChildren<Text>(true);
        private Member[] Roster() => league.AllPlayerMembers.ToArray();
        private Offer Selected => league.Communication.Offers.FirstOrDefault(offer => offer.Id == selection);
        private Offer[] Visible() => league.Communication.Offers.Where(offer => offer.Kind == tab && offer.OfferedOn <= day)
            .OrderByDescending(offer => offer.Status == Status.Active)
            .ThenByDescending(offer => offer.Status == Status.Waiting)
            .ThenByDescending(offer => offer.OfferedOn).ThenByDescending(offer => offer.Id).ToArray();

        private void ChangeTab(Kind kind)
        {
            tab = kind;
            page = 0;
            SelectOffer(null);
        }

        private void SelectOffer(int? id)
        {
            participants.Clear();
            chosenHeroes.Clear();
            if (memberWindow != null)
                memberWindow.gameObject.SetActive(false);
            targetPicker.Hide();
            panel.gameObject.SetActive(true);
            durationIndex = 0;
            selection = id;
            if (Selected is { IsRead: false } offer)
            {
                league.Communication.MarkRead(offer.Id);
                changed();
            }
            Refresh();
            if (id != null)
                ResetScroll(tab == Kind.Training ? trainingPanel.Find("Scroll View") : tradePanel.Find("ScrollView"));
            else
                ResetScroll(ListScroll);
        }

        private Transform ListScroll => tab == Kind.Training ? trainingPage.Find("ScrollView") :
            tradePage.Find("AllRequests/ScrollView");

        // Both types of invitation use UITeamMemberHead.ShowUITeamMember. Keep a
        // single read-only sheet alongside the terms without rebuilding the offer.
        private void ShowOfferMember(Member member)
        {
            if (memberProfile == null)
            {
                memberProfile = LegacyOpeningFpsTacticManagerView.CreateProfile(panel, out var window);
                memberProfile.BindEmotion(openRelations);
                memberWindow = (RectTransform)window.transform;
                // UICenterSide is authored relative to the full canvas, not the invitation.
                memberWindow.anchoredPosition -= panel.anchoredPosition;
                var scroll = (RectTransform)memberProfile.GetComponentInParent<ScrollRect>(true).transform;
                scroll.anchoredPosition = new Vector2(232.5f, -460);
                scroll.sizeDelta = new Vector2(435, 803);
                closeMember = LegacyOpeningCareerMenu.Bind(memberWindow, "Btn_Close", "Close Communication Trainee",
                    () => window.SetActive(false));
                closeMember.transform.SetAsLastSibling();
                memberTitle = Copy(memberWindow, "Title/Text");
                LegacyOpeningPlayerDetail.FitIdentity(memberTitle);
                refreshMemberCaptions = BindCaptions(window);
            }
            inspectedMember = member.Id;
            bool trade = tab == Kind.Trade;
            memberWindow.name = trade ? "Trade Member Profile" : "Communication Trainee Profile";
            closeMember.name = trade ? "Close Trade Member" : "Close Communication Trainee";
            memberWindow.gameObject.SetActive(true);
            refreshMemberCaptions();
            memberTitle.text = MemberName(member);
            memberProfile.SetVisible(true);
            memberProfile.SetClubAndLeague(league.PlayerClub, league.GetDomesticLeagueName(league.GetEnrolledLeagueId(day)),
                league.IdentityEditConfig.Colors);
            memberProfile.Show(member, league, LegacyOpeningCoachView.TrainingPositionName, day);
            memberProfile.ShowOverview();
        }

        private void Refresh()
        {
            var current = Selected;
            bool training = tab == Kind.Training;
            Copy(tabs.parent, "Title/Communication Heading").text = current == null
                ? Localize("外交", "Club relations")
                : training ? Localize("合作集训", "Joint training") : Localize("商谈详情", "Trade details");
            tabs.gameObject.SetActive(current == null);
            trainingPage.gameObject.SetActive(current == null && training);
            tradePage.gameObject.SetActive(current == null && !training);
            trainingPanel.gameObject.SetActive(current != null && training);
            tradePanel.gameObject.SetActive(current != null && !training);
            if (current == null)
            {
                AlignBusinessTab(tabs, training ? "Communication Training" : "Communication Trades");
                RefreshList();
                return;
            }
            feedback = training ? trainingFeedback : tradeFeedback;
            feedback.text = "";
            if (training)
                ShowTraining(current);
            else
                ShowTrade(current);
        }

        private void RefreshList()
        {
            foreach (var old in entries)
            {
                old.gameObject.SetActive(false);
                UnityEngine.Object.Destroy(old.gameObject);
            }
            entries.Clear();
            var content = ListScroll.GetComponent<ScrollRect>().content;
            var all = Visible();
            page = Mathf.Clamp(page, 0, Math.Max(0, (all.Length - 1) / PageSize));
            var offers = all.Skip(page * PageSize).Take(PageSize).ToArray();
            float top = 0;
            int slot = 0;

            void Append(Offer offer)
            {
                bool training = tab == Kind.Training;
                var template = training ? content.Find("Item") : tradePage.Find("AllRequests/Item");
                var row = Clone(template, content, $"Communication Card {slot}");
                entries.Add(row);
                Place(row, 0, top, 1039.6f, 178);
                top += 178;
                var team = OfferTeam(offer);
                var badge = row.Find("BlueTeam");
                ShowClub(badge, team, offer.ClubName);
                badge.Find("name").gameObject.SetActive(training);
                bool active = offer.Status == Status.Active;
                string summary = StatusText(offer);
                if (training)
                {
                    Copy(row, "Bg/Image (3)/Text").text = Localize("集训重点", "Training focus");
                    Copy(row, "TextContent").text = TrainingFocus(offer).Replace(" · ", "\n");
                    row.Find("Doing").gameObject.SetActive(active);
                    row.Find("Waiting").gameObject.SetActive(!active);
                    if (active)
                        ShowProgress(row.Find("Doing"), offer);
                    else
                        Copy(row, "Waiting/TextTime").text = summary;
                }
                else
                {
                    Copy(row, "TextTitle").text = Localize($"{offer.ClubName} 发起了商谈", $"Trade request from {offer.ClubName}");
                    Copy(row, "TextTime").text = summary;
                }
                var action = active ? row.Find("Doing") : row.Find(training ? "Waiting/Button" : "Button");
                var button = Wire(action, $"Communication Offer {slot++}", () => SelectOffer(offer.Id));
                if (!active)
                {
                    Caption(button).text = Localize("查看详情", "View details");
                    row.Find(training ? "Waiting/Red" : "Red").gameObject.SetActive(!offer.IsRead);
                }
            }

            if (tab == Kind.Training)
            {
                void Section(string key, string title, string empty, Offer[] rows)
                {
                    var header = Copy(content, key + "Title");
                    header.text = title;
                    Place(header.transform, 0, top, 1038, 36);
                    top += 36;
                    var blank = Copy(content, key + "Empty");
                    blank.gameObject.SetActive(rows.Length == 0);
                    if (rows.Length == 0)
                    {
                        blank.text = empty;
                        Place(blank.transform, 0, top, 1038, 60);
                        top += 60;
                    }
                    foreach (var offer in rows)
                        Append(offer);
                }
                Section("Doing", Localize("进行中的集训", "Training in progress"), Localize("暂无进行中的集训", "No training in progress"),
                    offers.Where(o => o.Status == Status.Active).ToArray());
                Section("Request", Localize("集训邀请及记录", "Invitations and training history"),
                    Localize("暂无集训邀请", "No training invitations"), offers.Where(o => o.Status != Status.Active).ToArray());
            }
            else
            {
                var empty = Copy(tradePage, "EmptyText");
                empty.text = Localize("暂无商谈请求", "No trade requests");
                empty.gameObject.SetActive(offers.Length == 0);
                foreach (var offer in offers)
                    Append(offer);
            }
            if (all.Length > PageSize)
            {
                for (int delta = -1; delta <= 1; delta += 2)
                {
                    int target = page + delta;
                    var footer = Clone(tradePage.Find("AllRequests/Item/Button"), content, "Navigation");
                    entries.Add(footer);
                    Place(footer, delta < 0 ? 290 : 560, top + 10, 195, 36);
                    var button = Wire(footer, delta < 0 ? "Previous Communication Offers" : "Next Communication Offers",
                        () => { page = target; SelectOffer(null); });
                    Caption(button).text = delta < 0 ? Localize("上一页", "Previous") : Localize("下一页", "Next");
                    button.interactable = target >= 0 && target * PageSize < all.Length;
                }
                top += 60;
            }
            SetHeight(content, top + 8);
        }

        private LegacyOpeningLeague.LeagueTeam OfferTeam(Offer offer) => OfferTeam(league, offer);

        private static LegacyOpeningLeague.LeagueTeam OfferTeam(LegacyOpeningLeague league, Offer offer) =>
            league.GetCupDomesticTeams(league.CommunicationDivisionLevel(offer.OfferedOn), offer.OfferedOn)
                .FirstOrDefault(team => team.ClubId == offer.ClubId);

        internal static LegacyOpeningLeague.LeagueTeam ShowOfferClub(LegacyOpeningLeague league, Transform badge, Offer offer)
        {
            var team = OfferTeam(league, offer);
            ShowClub(league, badge, team, offer.ClubName);
            return team;
        }

        private void ShowClub(Transform badge, LegacyOpeningLeague.LeagueTeam team, string name) =>
            ShowClub(league, badge, team, name);

        private static void ShowClub(LegacyOpeningLeague league, Transform badge, LegacyOpeningLeague.LeagueTeam team, string name)
        {
            if (team != null)
                LegacyClubBadgeView.BindOriginal(badge).ShowNamedBadge(name, team.BadgeFigure, league.IdentityEditConfig.Colors);
            else
            {
                // Archived offers can outlive a division roster. Never display a template club as the counterparty.
                badge.GetComponent<Image>().enabled = false;
                foreach (string part in new[] { "kuang", "di2", "logo" })
                    badge.Find(part).gameObject.SetActive(false);
                Copy(badge, "name").text = name;
            }
        }

        private void ShowProgress(Transform doing, Offer offer)
        {
            var progress = doing.Find("Progress/Progress").GetComponent<Image>();
            progress.type = Image.Type.Filled;
            progress.fillMethod = Image.FillMethod.Horizontal;
            progress.fillAmount = Mathf.Clamp01((float)(day - offer.CompletesOn.AddDays(-offer.TrainingDays)).TotalDays / Mathf.Max(1, offer.TrainingDays));
            var caption = Copy(doing, "Progress/Text");
            caption.text = Localize($"至 {offer.CompletesOn:yyyy-MM-dd}", $"Until {offer.CompletesOn:yyyy-MM-dd}");
            Place(caption.transform, 0, 0, 351, 24);
            var template = doing.Find("Member");
            template.gameObject.SetActive(false);
            var roster = Roster();
            for (int i = 0; i < offer.MemberIds.Count; i++)
            {
                int id = offer.MemberIds[i];
                var member = roster.FirstOrDefault(m => m.Id == id) ?? FormerTrainee(id);
                var card = Clone(template, doing, $"Attendee {id}");
                float step = Mathf.Min(90f, 475f / offer.MemberIds.Count);
                card.localScale = Vector3.one * Mathf.Min(0.82f, step / 88);
                Place(card, 15 + i * step, 35, 72, 87);
                if (member != null)
                    LegacyOpeningTeamBuildingView.ShowPortrait(card, member);
                else
                    foreach (var layer in card.GetComponentsInChildren<Image>(true))
                        layer.enabled = false;
                var names = card.GetComponentsInChildren<Text>(true);
                foreach (var label in names)
                    label.gameObject.SetActive(label == names[0]);
                names[0].text = MemberName(member, id);
            }
        }

        private void ChangeDuration(int index)
        {
            durationIndex = index;
            participants.RemoveWhere(id => Blocked(id).Length > 0);
            Refresh();
        }

        private string Blocked(int memberId) =>
            league.Communication.TrainingMemberBlocker(memberId, LegacyOpeningCommunication.TrainingOptions[durationIndex].Days);

        internal static string StatusLabel(Status value) => value switch
        {
            Status.Waiting => Localize("待回复", "Pending"),
            Status.Active => Localize("进行中", "In progress"),
            Status.Accepted => Localize("已成交", "Accepted"),
            Status.Declined => Localize("已拒绝", "Declined"),
            Status.Expired => Localize("已失效", "Expired"),
            Status.Completed => Localize("已完成", "Completed"),
            _ => ""
        };

        internal static string TrainingFocus(Offer offer) =>
            Localize($"经验重点 {Positions[offer.TargetPosition]} · 英雄理解重点 {Role(offer.TargetHeroRole)}",
                $"XP focus: {LegacyMobaEnglish.LaneNames(Positions)[offer.TargetPosition]} · Knowledge: {Role(offer.TargetHeroRole)}");

        internal static string StatusText(Offer offer) => offer.Status switch
        {
            Status.Waiting => Localize($"有效至 {offer.ExpiresOn:yyyy-MM-dd}", $"Expires {offer.ExpiresOn:yyyy-MM-dd}"),
            Status.Active or Status.Completed => $"{StatusLabel(offer.Status)} · {offer.CompletesOn:yyyy-MM-dd}",
            _ => StatusLabel(offer.Status)
        };

        private string TrainingResults(Offer offer)
        {
            string Attendee(int id) => MemberName(league.AllPlayerMembers.FirstOrDefault(m => m.Id == id) ?? FormerTrainee(id), id);
            string attendees = string.Join("\n", offer.Selections.Select(item =>
                Attendee(item.MemberId) + "   " + string.Join(Localize("、", ", "), item.HeroIds.Select(TargetName))));
            string rewards = offer.Status == Status.Completed && offer.Rewards.Count != 0
                ? Localize("\n\n集训收益\n", "\n\nTraining rewards\n") + string.Join("\n", offer.Rewards.GroupBy(item => item.MemberId).Select(group =>
                    Attendee(group.Key) + " · " + string.Join(Localize("、", ", "), group.Select(item => DescribeResource(item, false)))))
                : "";
            return attendees + rewards;
        }

        private string DescribeResource(Resource item, bool showMember)
        {
            string member = showMember && item.MemberId > 0 ? $"{MemberName(item.MemberId)} · " : "";
            return item.Kind switch
            {
                ResourceKind.Money => Localize("资金 ", "Funds ") + FormatMoney(Convert.ToInt64(item.Amount)),
                ResourceKind.Experience => Localize($"{member}{item.Amount:0.##} 经验", $"{member}{item.Amount:0.##} XP"),
                ResourceKind.HeroUnderstanding => $"{member}{TargetName(item.HeroId)} · {item.Amount:0.##} {Localize("理解", "knowledge")}",
                ResourceKind.Credit => Localize($"{item.Amount:0} 信用币", $"{item.Amount:0} credits"),
                ResourceKind.CupPoints => Localize($"{item.Amount:0} 杯赛积分", $"{item.Amount:0} cup points"),
                _ => ""
            };
        }

        private string HeroName(int id)
        {
            string key = league.DevelopmentRules.GetChampion(id).NameKey;
            return LegacyMobaEnglish.Resolve(key, localize(key));
        }
        private string TargetName(int id) => id < 0 ? Localize($"{Role(-id)}类", Role(-id)) : HeroName(id);
        private string MemberName(int id) => MemberName(league.AllPlayerMembers.FirstOrDefault(member => member.Id == id), id);

        internal static string MemberName(Member member, int fallbackId = 0)
        {
            if (member == null)
                return Localize($"选手 {fallbackId}", $"Player {fallbackId}");
            var identity = member.Draft.PlayerIdentity;
            return !string.IsNullOrWhiteSpace(identity.Nickname) ? identity.Nickname :
                !string.IsNullOrWhiteSpace(identity.Name) ? identity.Name : Localize($"选手 {member.Id}", $"Player {member.Id}");
        }

        private void AcceptOffer()
        {
            if (selection is not int id)
                return;
            bool accepted = tab == Kind.Trade
                ? league.Communication.TryAcceptTrade(id, day, out string error)
                : league.Communication.TryAcceptTraining(id, day, LegacyOpeningCommunication.TrainingOptions[durationIndex].Days,
                    // UICommunicationTrain.Confirm walks roster slots, regardless of click order.
                    participants.OrderBy(memberId => memberCards.FindIndex(slot => slot.MemberId == memberId))
                        .Select(memberId => new TrainingSelection(memberId, chosenHeroes.GetValueOrDefault(memberId))).ToArray(), out error);
            Finish(accepted, error);
        }

        private void DeclineOffer()
        {
            if (selection is int id)
                Finish(league.Communication.TryDecline(id, day, out string error), error);
        }

        private void Finish(bool applied, string error)
        {
            if (applied)
            {
                var answer = Selected;
                changed();
                SelectOffer(null);
                if (answer?.Kind == Kind.Trade)
                    ShowTradeResult(answer.Status == Status.Accepted);
            }
            else
                feedback.text = error;
        }
    }
}
