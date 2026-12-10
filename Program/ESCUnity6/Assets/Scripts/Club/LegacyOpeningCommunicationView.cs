using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using static ESportsClub.Club.LegacyOpeningBusinessView;
using static ESportsClub.Club.LegacyOpeningScheduleView;
using Member = ESportsClub.Club.LegacyOpeningLeague.LeagueMember;
using Offer = ESportsClub.Club.LegacyOpeningCommunication.Offer;
using Kind = ESportsClub.Club.LegacyOpeningCommunication.OfferKind;
using Status = ESportsClub.Club.LegacyOpeningCommunication.OfferStatus;
using Resource = ESportsClub.Club.LegacyOpeningCommunication.Resource;
using ResourceKind = ESportsClub.Club.LegacyOpeningCommunication.ResourceKind;
using TrainingSelection = ESportsClub.Club.LegacyOpeningCommunication.TrainingSelection;

namespace ESportsClub.Club
{
    internal sealed class LegacyOpeningCommunicationView
    {
        private static readonly string[] Positions = { "上单", "打野", "中单", "射手", "辅助" };
        private static readonly string[] Roles = { "", "战士", "法师", "刺客", "坦克", "射手", "辅助" };
        private readonly RectTransform root;
        private readonly Func<string, string> localize;
        private readonly Action changed;
        private readonly Button[] rows = new Button[7];
        private readonly Button[] members = new Button[10];
        private readonly Button[] memberHeroes = new Button[10];
        private readonly Button[] duration = new Button[3];
        private readonly Button[] heroChoices = new Button[36];
        private readonly Button trade, training, accept, decline, previous, next;
        private readonly Text header, descriptions, feedback, acceptLabel, heroHeading;
        private readonly RectTransform heroPanel;
        private readonly HashSet<int> participants = new();
        private readonly Dictionary<int, HashSet<int>> chosenHeroes = new();
        private LegacyOpeningLeague league;
        private DateTime day;
        private Kind tab;
        private int? selection;
        private int page, durationIndex, editingHeroMember;

        internal bool IsOpen => root.gameObject.activeInHierarchy;

        internal LegacyOpeningCommunicationView(Transform parent, Font font, Func<string, string> localize,
            Action changed, Action close)
        {
            this.localize = localize;
            this.changed = changed;
            root = Rect("Club Communication", parent, Vector2.zero, Vector2.one);
            root.gameObject.AddComponent<Image>().color = new Color(0.025f, 0.04f, 0.07f, 0.89f);
            var panel = Rect("Club Communication Panel", root, new Vector2(0.08f, 0.11f), new Vector2(0.92f, 0.89f));
            panel.gameObject.AddComponent<Image>().color = new Color(0.10f, 0.16f, 0.24f);
            Label("Communication Heading", panel, font, "外交", 29, new Vector2(0.03f, 0.89f),
                new Vector2(0.32f, 0.98f), TextAnchor.MiddleLeft);
            trade = AddButton("Communication Trades", panel, font, "商谈", new Vector2(0.04f, 0.79f),
                new Vector2(0.19f, 0.87f), () => ChangeTab(Kind.Trade));
            training = AddButton("Communication Training", panel, font, "集训", new Vector2(0.20f, 0.79f),
                new Vector2(0.35f, 0.87f), () => ChangeTab(Kind.Training));
            AddButton("Close Club Communication", panel, font, "返回", new Vector2(0.86f, 0.89f),
                new Vector2(0.97f, 0.97f), () => close());
            for (int i = 0; i < rows.Length; i++)
            {
                int slot = i;
                float top = 0.75f - 0.087f * i;
                rows[i] = AddButton($"Communication Offer {i}", panel, font, "", new Vector2(0.04f, top - 0.073f),
                    new Vector2(0.35f, top), () => SelectOffer(Visible()[page * rows.Length + slot].Id));
            }
            previous = AddButton("Previous Communication Offers", panel, font, "上一页", new Vector2(0.04f, 0.045f),
                new Vector2(0.19f, 0.121f), () => { page--; Refresh(); });
            next = AddButton("Next Communication Offers", panel, font, "下一页", new Vector2(0.20f, 0.045f),
                new Vector2(0.35f, 0.121f), () => { page++; Refresh(); });
            header = Label("Communication Details", panel, font, "", 25, new Vector2(0.40f, 0.78f),
                new Vector2(0.96f, 0.88f), TextAnchor.MiddleLeft);
            descriptions = Label("Communication Terms", panel, font, "", 19, new Vector2(0.40f, 0.24f),
                new Vector2(0.96f, 0.77f), TextAnchor.UpperLeft);
            descriptions.resizeTextForBestFit = true;
            descriptions.resizeTextMinSize = 15;
            descriptions.resizeTextMaxSize = 19;
            for (int i = 0; i < duration.Length; i++)
            {
                int slot = i;
                float x = 0.40f + i * 0.188f;
                duration[i] = AddButton($"Communication Duration {i}", panel, font, "", new Vector2(x, 0.51f),
                    new Vector2(x + 0.175f, 0.577f), () => ChangeDuration(slot));
            }
            for (int i = 0; i < members.Length; i++)
            {
                int slot = i;
                float x = i < 5 ? 0.40f : 0.68f;
                float top = 0.485f - (i % 5) * 0.065f;
                members[i] = AddButton($"Communication Member {i}", panel, font, "", new Vector2(x, top - 0.054f),
                    new Vector2(x + 0.187f, top), () => ToggleParticipant(Roster()[slot].Id));
                memberHeroes[i] = AddButton($"Communication Member Heroes {i}", panel, font, "",
                    new Vector2(x + 0.194f, top - 0.054f), new Vector2(x + 0.270f, top),
                    () => OpenHeroSelection(Roster()[slot].Id));
            }
            feedback = Label("Communication Feedback", panel, font, "", 17, new Vector2(0.40f, 0.085f),
                new Vector2(0.96f, 0.158f), TextAnchor.MiddleLeft);
            accept = AddButton("Accept Communication Offer", panel, font, "", new Vector2(0.69f, 0.021f),
                new Vector2(0.82f, 0.085f), AcceptOffer);
            acceptLabel = Caption(accept);
            decline = AddButton("Decline Communication Offer", panel, font, "拒绝", new Vector2(0.83f, 0.021f),
                new Vector2(0.96f, 0.085f), DeclineOffer);
            heroPanel = Rect("Communication Hero Selection", panel, new Vector2(0.365f, 0.015f), new Vector2(0.997f, 0.887f));
            heroPanel.gameObject.AddComponent<Image>().color = new Color(0.105f, 0.18f, 0.27f);
            heroHeading = Label("Communication Hero Selection Heading", heroPanel, font, "", 21,
                new Vector2(0.05f, 0.84f), new Vector2(0.93f, 0.97f), TextAnchor.MiddleLeft);
            for (int i = 0; i < heroChoices.Length; i++)
            {
                int slot = i;
                float x = 0.035f + (i % 6) * 0.158f;
                float y = 0.78f - (i / 6) * 0.113f;
                heroChoices[i] = AddButton($"Communication Hero {i}", heroPanel, font, "",
                    new Vector2(x, y - 0.08f), new Vector2(x + 0.149f, y), () => ToggleHero(slot));
            }
            AddButton("Close Communication Heroes", heroPanel, font, "确定", new Vector2(0.79f, 0.035f),
                new Vector2(0.96f, 0.126f), () => { heroPanel.gameObject.SetActive(false); Refresh(); });
            heroPanel.gameObject.SetActive(false);
            Close();
        }

        internal void Show(LegacyOpeningLeague state, DateTime currentDay, int? offerId = null)
        {
            league = state;
            day = currentDay.Date;
            var offer = state.Communication.Offers.FirstOrDefault(item => item.Id == offerId);
            tab = offer?.Kind ?? Kind.Trade;
            page = 0;
            selection = null;
            participants.Clear();
            chosenHeroes.Clear();
            feedback.text = "";
            heroPanel.gameObject.SetActive(false);
            root.SetAsLastSibling();
            root.gameObject.SetActive(true);
            if (offer == null)
                Refresh();
            else
            {
                page = Math.Max(0, Array.IndexOf(Visible(), offer) / rows.Length);
                SelectOffer(offer.Id);
            }
        }

        internal void Close() => root.gameObject.SetActive(false);

        private static Text Caption(Button button) => button.GetComponentInChildren<Text>(true);
        private Member[] Roster() => league.AllPlayerMembers.ToArray();
        private Offer Selected => league.Communication.Offers.FirstOrDefault(offer => offer.Id == selection);
        private Offer[] Visible() => league.Communication.Offers.Where(offer => offer.Kind == tab && offer.OfferedOn <= day)
            .OrderByDescending(offer => offer.Status is Status.Waiting or Status.Active)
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
            heroPanel.gameObject.SetActive(false);
            durationIndex = 0;
            selection = id;
            feedback.text = "";
            if (Selected is { IsRead: false } offer)
            {
                league.Communication.MarkRead(offer.Id);
                changed();
            }
            Refresh();
        }

        private void ChangeDuration(int index)
        {
            durationIndex = index;
            participants.RemoveWhere(id => Blocked(id).Length > 0);
            feedback.text = "";
            Refresh();
        }

        private string Blocked(int memberId) =>
            league.Communication.TrainingMemberBlocker(memberId, LegacyOpeningCommunication.TrainingOptions[durationIndex].Days);

        private void ToggleParticipant(int memberId)
        {
            if (!participants.Add(memberId))
                participants.Remove(memberId);
            feedback.text = "";
            Refresh();
        }

        private int HeroTarget(int slot) => slot < 6 ? -slot - 1 :
            league.DevelopmentRules.Champions.ElementAtOrDefault(slot - 6)?.Id ?? 0;

        private void OpenHeroSelection(int id)
        {
            editingHeroMember = id;
            if (!chosenHeroes.ContainsKey(id))
                chosenHeroes.Add(id, new HashSet<int>());
            heroPanel.gameObject.SetActive(true);
            RefreshHeroes();
        }

        private void ToggleHero(int slot)
        {
            int target = HeroTarget(slot);
            var chosen = chosenHeroes[editingHeroMember];
            if (!chosen.Remove(target) && chosen.Count < 3 && target != 0)
                chosen.Add(target);
            RefreshHeroes();
        }

        private void RefreshHeroes()
        {
            var chosen = chosenHeroes[editingHeroMember];
            heroHeading.text = $"{MemberName(editingHeroMember)} · 集训目标 {chosen.Count}/3";
            for (int i = 0; i < heroChoices.Length; i++)
            {
                int target = HeroTarget(i);
                heroChoices[i].gameObject.SetActive(target != 0);
                if (target == 0)
                    continue;
                bool selected = chosen.Contains(target);
                string title = target < 0 ? $"{Roles[-target]}类" : HeroName(target);
                int understanding = league.Communication.HeroUnderstanding(editingHeroMember, target);
                Caption(heroChoices[i]).text = (selected ? "✓ " : "") + title + $"\n{understanding}/1000";
                heroChoices[i].interactable = selected || chosen.Count < 3;
            }
        }

        private void Refresh()
        {
            trade.interactable = tab != Kind.Trade;
            training.interactable = tab != Kind.Training;
            var visible = Visible();
            for (int i = 0; i < rows.Length; i++)
            {
                var offer = visible.ElementAtOrDefault(page * rows.Length + i);
                rows[i].gameObject.SetActive(offer != null);
                if (offer == null)
                    continue;
                Caption(rows[i]).text = (offer.IsRead ? "" : "● ") + offer.ClubName + " · " + StatusLabel(offer.Status);
                rows[i].interactable = offer.Id != selection;
            }
            previous.interactable = page > 0;
            next.interactable = (page + 1) * rows.Length < visible.Length;
            var current = Selected;
            bool waiting = current?.Status == Status.Waiting;
            bool pickTraining = waiting && tab == Kind.Training;
            descriptions.rectTransform.anchorMin = new Vector2(0.40f, pickTraining ? 0.585f : 0.24f);
            header.text = current?.ClubName ?? (visible.Length == 0 ? (tab == Kind.Training ? "暂无集训邀请" : "暂无商谈请求") : "选择邀请");
            descriptions.text = current == null ? "" : OfferTerms(current);
            var roster = Roster();
            for (int i = 0; i < members.Length; i++)
            {
                bool available = pickTraining && i < roster.Length;
                members[i].gameObject.SetActive(available);
                memberHeroes[i].gameObject.SetActive(available);
                if (!available)
                    continue;
                var member = roster[i];
                string block = Blocked(member.Id);
                Caption(members[i]).text = (participants.Contains(member.Id) ? "✓ " : "") + MemberName(member) +
                    (block.Length == 0 ? "" : $" · {block}");
                members[i].interactable = block.Length == 0;
                memberHeroes[i].interactable = block.Length == 0 && participants.Contains(member.Id);
                int selectedCount = chosenHeroes.GetValueOrDefault(member.Id)?.Count ?? 0;
                Caption(memberHeroes[i]).text = $"英雄 {selectedCount}";
            }
            for (int i = 0; i < duration.Length; i++)
            {
                duration[i].gameObject.SetActive(pickTraining);
                var option = LegacyOpeningCommunication.TrainingOptions[i];
                Caption(duration[i]).text = $"{option.Days} 天 · 耐力 {option.EnduranceCost}";
                duration[i].interactable = i != durationIndex;
            }
            accept.gameObject.SetActive(waiting);
            decline.gameObject.SetActive(waiting);
            accept.interactable = !pickTraining || participants.Count > 0;
            acceptLabel.text = tab == Kind.Training ? "安排集训" : "接受";
        }

        internal static string StatusLabel(Status value) => value switch
        {
            Status.Waiting => "待回复",
            Status.Active => "进行中",
            Status.Accepted => "已成交",
            Status.Declined => "已拒绝",
            Status.Expired => "已失效",
            Status.Completed => "已完成",
            _ => ""
        };

        internal static string TrainingFocus(Offer offer) =>
            $"经验重点 {Positions[offer.TargetPosition]} · 英雄理解重点 {Roles[offer.TargetHeroRole]}";

        private string OfferTerms(Offer offer)
        {
            string state = offer.Status switch
            {
                Status.Waiting => $"有效至 {offer.ExpiresOn:yyyy-MM-dd}",
                Status.Active or Status.Completed => $"{StatusLabel(offer.Status)} · {offer.CompletesOn:yyyy-MM-dd}",
                _ => StatusLabel(offer.Status)
            };
            if (offer.Kind == Kind.Trade)
                return $"{state}\n\n我方给出\n{DescribeResources(offer.Requested)}\n\n我方获得\n{DescribeResources(offer.Offered)}";
            string attendees = offer.MemberIds.Count == 0 ? "" :
                "\n\n参加选手\n" + string.Join("、", offer.MemberIds.Select(MemberName));
            string rewards = offer.Status == Status.Completed && offer.Rewards.Count != 0
                ? "\n\n集训收益\n" + string.Join("\n", offer.Rewards.GroupBy(item => item.MemberId).Select(group =>
                    MemberName(group.Key) + " · " + string.Join("、", group.Select(item => DescribeResource(item, false)))))
                : "";
            return $"{state}\n{TrainingFocus(offer)}{attendees}{rewards}";
        }

        private string DescribeResources(IEnumerable<Resource> resources) =>
            string.Join("\n", resources.Select(item => DescribeResource(item, true)));

        private string DescribeResource(Resource item, bool showMember)
        {
            string member = showMember && item.MemberId > 0 ? $"{MemberName(item.MemberId)} · " : "";
            return item.Kind switch
            {
                ResourceKind.Money => FormattableString.Invariant($"资金 {LegacyTitleGameSettings.FormatMoney(Convert.ToInt64(item.Amount))}"),
                ResourceKind.Experience => $"{member}{item.Amount:0.##} 经验",
                ResourceKind.HeroUnderstanding => $"{member}{TargetName(item.HeroId)} · {item.Amount:0.##} 理解",
                ResourceKind.Credit => $"{item.Amount:0} 信用币",
                ResourceKind.CupPoints => $"{item.Amount:0} 杯赛积分",
                _ => ""
            };
        }

        private string HeroName(int id) => localize(league.DevelopmentRules.GetChampion(id).NameKey);
        private string TargetName(int id) => id < 0 ? $"{Roles[-id]}类" : HeroName(id);
        private string MemberName(int id) => MemberName(league.AllPlayerMembers.FirstOrDefault(member => member.Id == id), id);

        private static string MemberName(Member member, int fallbackId = 0)
        {
            if (member == null)
                return $"选手 {fallbackId}";
            var identity = member.Draft.PlayerIdentity;
            return !string.IsNullOrWhiteSpace(identity.Nickname) ? identity.Nickname :
                !string.IsNullOrWhiteSpace(identity.Name) ? identity.Name : $"选手 {member.Id}";
        }

        private void AcceptOffer()
        {
            if (selection is not int id)
                return;
            bool accepted = tab == Kind.Trade
                ? league.Communication.TryAcceptTrade(id, day, out string error)
                : league.Communication.TryAcceptTraining(id, day, LegacyOpeningCommunication.TrainingOptions[durationIndex].Days,
                    participants.Select(member => new TrainingSelection(member,
                        chosenHeroes.GetValueOrDefault(member)?.ToArray() ?? Array.Empty<int>())).ToArray(), out error);
            Finish(accepted, error);
        }

        private void DeclineOffer()
        {
            if (selection is int id)
                Finish(league.Communication.TryDecline(id, day, out string error), error);
        }

        private void Finish(bool applied, string error)
        {
            feedback.text = applied ? "" : error;
            if (applied)
            {
                participants.Clear();
                chosenHeroes.Clear();
                changed();
            }
            Refresh();
        }
    }
}
