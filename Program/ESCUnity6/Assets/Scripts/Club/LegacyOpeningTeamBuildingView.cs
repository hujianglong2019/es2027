using System;
using System.Collections.Generic;
using System.Linq;
using static ESportsClub.Club.LegacyTitleGameSettings;
using UnityEngine;
using UnityEngine.UI;
using Activity = ESportsClub.Club.LegacyOpeningCoachOptions.TeamActivity;
using ActivityType = ESportsClub.Club.LegacyOpeningCoachOptions.ActivityType;
using Member = ESportsClub.Club.LegacyOpeningLeague.LeagueMember;
using static ESportsClub.Club.LegacyOpeningCareerMenu;

namespace ESportsClub.Club
{
    internal sealed class LegacyOpeningTeamBuildingView
    {
        private readonly RectTransform root, content;
        private readonly ScrollRect scroll;
        private readonly Transform[] cards, organizers, guests;
        private readonly Transform organizerRow, guestRow, chooseOrganizer, chooseGuests, locked, noConcern;
        private readonly Transform navigation;
        private readonly Button previous, next, confirm;
        private readonly Button firstPage;
        private readonly List<Button> pageButtons = new();
        private readonly Text summary;
        private readonly Action started, close;
        private readonly List<int> selected = new();
        private LegacyOpeningTeamRelations model;
        private IReadOnlyList<Activity> activities;
        private Member[] roster;
        private DateTime day;
        private Activity activity;
        private int page;

        internal LegacyOpeningTeamBuildingView(Transform parent, Font font, Action started, Action close)
        {
            this.started = started;
            this.close = close;
            root = (RectTransform)Instantiate("UI/Club/team_building", parent, "Original Team Building Planner", font).transform;
            root.anchoredPosition = Vector2.zero;
            scroll = root.Find("Scroll View").GetComponent<ScrollRect>();
            content = scroll.content;
            var catalog = content.Find("Activities");
            cards = new[] { catalog.Find("Activity"), catalog.Find("Activity (1)"), catalog.Find("Activity (2)") };
            for (int index = 0; index < cards.Length; index++)
            {
                int slot = index;
                var select = Bind(cards[index], "Bg", $"Team Activity {index}", () => SelectActivity(slot));
                // The source button is a sibling of the card's illustration and rating graphics.
                foreach (var decoration in cards[index].GetComponentsInChildren<Graphic>(true))
                    decoration.raycastTarget = decoration == select.targetGraphic;
            }

            navigation = catalog.Find("Navigation");
            firstPage = navigation.Find("1").GetComponent<Button>();
            previous = Bind(catalog, "BtnLeft", "Previous Team Activities", () => SetPage(page - 1));
            next = Bind(catalog, "BtnRight", "Next Team Activities", () => SetPage(page + 1));
            var playerOne = content.Find("Player1");
            var playerTwo = content.Find("Player2");
            organizerRow = playerOne.Find("Row1");
            guestRow = playerTwo.Find("Row2");
            LegacyOpeningTeamActivityCard.Text(organizerRow, "Title", "选择队员");
            LegacyOpeningTeamActivityCard.Text(guestRow, "Title", "选择队员");
            organizers = BindMembers(organizerRow, true);
            guests = BindMembers(guestRow, false);
            chooseOrganizer = playerOne.Find("Warning1");
            chooseGuests = playerTwo.Find("Warning2");
            noConcern = playerTwo.Find("NeedWaitAndSee");
            locked = playerTwo.Find("Locked");
            summary = content.Find("Summary/Content").GetComponent<Text>();

            Bind(root, "UICenter/Btn_Close", "Close Team Building Planner", () => this.close());
            Bind(root, "Btn/btnCancel", "Cancel Team Building", () => this.close());
            confirm = Bind(root, "Btn/btnConfirm", "Start Team Activity", Start);
            BindSection(catalog);
            BindSection(playerOne);
            BindSection(playerTwo);
            BindSection(content.Find("Summary"));
            Hide();
        }

        internal void Show(LegacyOpeningTeamRelations state, Member[] members, DateTime currentDay)
        {
            model = state;
            roster = members;
            day = currentDay.Date;
            activities = model.Activities;
            selected.Clear();
            activity = null;
            root.SetAsLastSibling();
            root.gameObject.SetActive(true);
            var bounds = ((RectTransform)root.parent).rect;
            float scale = Mathf.Clamp(Mathf.Min(bounds.width / 1115f, bounds.height / 890f), 0.1f, 1f);
            root.localScale = new Vector3(scale, scale, 1f);
            SetPage(0);
            RefreshPlayers();
            Canvas.ForceUpdateCanvases();
            scroll.StopMovement();
            scroll.verticalNormalizedPosition = 1;
        }

        internal void Hide() => root.gameObject.SetActive(false);

        private void BindSection(Transform section)
        {
            var bounds = (RectTransform)section;
            float originalHeight = bounds.sizeDelta.y;
            var caption = section.Find("Title/Button").GetComponent<Button>();
            caption.onClick.RemoveAllListeners();
            caption.onClick.AddListener(() =>
            {
                LegacyTitleSettingsView.PlayClick();
                bool collapse = bounds.sizeDelta.y > 38;
                bounds.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, collapse ? 38 : originalHeight);
                for (int index = 2; index < section.childCount; index++)
                {
                    var graphic = section.GetChild(index);
                    if (!graphic.TryGetComponent<CanvasGroup>(out var group))
                        group = graphic.gameObject.AddComponent<CanvasGroup>();
                    group.alpha = collapse ? 0 : 1;
                    group.blocksRaycasts = group.interactable = !collapse;
                }
                float y = 0;
                foreach (RectTransform item in content)
                {
                    if (item != content.Find("Activities") && item != content.Find("Player1") &&
                        item != content.Find("Player2") && item != content.Find("Summary"))
                        continue;
                    item.anchoredPosition = new Vector2(item.anchoredPosition.x, -y);
                    y += item.sizeDelta.y;
                }
                content.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, y);
            });
        }

        private int PageCount => (activities.Count + cards.Length - 1) / cards.Length;

        private void SetPage(int target)
        {
            if (target < 0 || target >= PageCount)
                return;
            page = target;
            while (pageButtons.Count < PageCount)
            {
                int index = pageButtons.Count;
                var button = index == 0 ? firstPage : UnityEngine.Object.Instantiate(firstPage, navigation, false);
                button.onClick.RemoveAllListeners();
                button.onClick.AddListener(() =>
                {
                    LegacyTitleSettingsView.PlayClick();
                    SetPage(index);
                });
                button.name = "Team Activities Page " + (index + 1);
                button.GetComponentInChildren<Text>().text = (index + 1).ToString();
                pageButtons.Add(button);
            }

            for (int index = 0; index < pageButtons.Count; index++)
            {
                var button = pageButtons[index];
                button.gameObject.SetActive(index < PageCount);
                button.interactable = index != page;
                var rect = (RectTransform)button.transform;
                rect.anchoredPosition = new Vector2((index - (PageCount - 1) / 2f) * (rect.sizeDelta.x + 10), 0);
            }
            for (int slot = 0; slot < cards.Length; slot++)
            {
                int index = page * cards.Length + slot;
                var card = cards[slot];
                card.gameObject.SetActive(index < activities.Count);
                if (index >= activities.Count)
                    continue;
                var value = activities[index];
                LegacyOpeningTeamActivityCard.Show(card, value);
                card.Find("Select").gameObject.SetActive(activity == value);
            }
            previous.interactable = page > 0;
            next.interactable = page + 1 < PageCount;
        }

        private void SelectActivity(int slot)
        {
            int index = page * cards.Length + slot;
            if (index >= activities.Count)
                return;
            activity = activities[index];
            selected.Clear();
            SetPage(page);
            RefreshPlayers();
        }

        private Transform[] BindMembers(Transform row, bool organizer)
        {
            var items = new Transform[LegacyOpeningRecruitment.RosterLimit];
            for (int index = 0; index < items.Length; index++)
            {
                int slot = index;
                var card = row.Find("Member" + (index + 1));
                var head = card.Find("head").GetComponent<Image>();
                head.raycastTarget = true;
                var button = card.gameObject.AddComponent<Button>();
                button.targetGraphic = head;
                button.transition = Selectable.Transition.None;
                card.name = organizer ? $"Team Activity Organizer {index}" : $"Team Activity Member {index}";
                button.onClick.AddListener(() =>
                {
                    LegacyTitleSettingsView.PlayClick();
                    SelectMember(slot, organizer);
                });
                items[index] = card;
            }
            return items;
        }

        private void SelectMember(int slot, bool organizer)
        {
            if (slot >= roster.Length || activity == null)
                return;
            int id = roster[slot].Id;
            int first = selected.Count == 0 ? 0 : selected[0];
            if (!string.IsNullOrEmpty(model.ParticipantBlock(activity.Id, id, organizer, first)))
                return;
            if (organizer)
            {
                selected.Clear();
                if (id != first)
                    selected.Add(id);
            }
            else if (first != 0 && !selected.Remove(id) && selected.Count < activity.MaxMembers)
                selected.Add(id);
            RefreshPlayers();
        }

        private void RefreshPlayers()
        {
            bool hasActivity = activity != null;
            bool hasOrganizer = selected.Count > 0;
            chooseOrganizer.gameObject.SetActive(!hasActivity);
            chooseGuests.gameObject.SetActive(!hasActivity);
            organizerRow.gameObject.SetActive(hasActivity);
            guestRow.gameObject.SetActive(hasActivity);
            locked.gameObject.SetActive(hasActivity && !hasOrganizer);
            noConcern.gameObject.SetActive(hasActivity && activity.Type == ActivityType.Emotion &&
                !roster.Any(member => model.HasWaitingEmotion(member.Id)));
            if (hasActivity)
            {
                int first = hasOrganizer ? selected[0] : 0;
                RefreshMembers(organizers, true, first);
                RefreshMembers(guests, false, first);
            }

            bool enough = hasActivity && model.StartBlock(activity.Id, selected, day).Length == 0;
            confirm.interactable = enough;
            if (!hasOrganizer)
            {
                summary.text = string.Empty;
                return;
            }
            if (activity.Type == ActivityType.Emotion && selected.Count > 1)
            {
                string guest = Name(roster.First(member => member.Id == selected[1]));
                string topic = model.MediationTopic(selected[1]);
                summary.text = Localize($"{guest} · 当前调解{topic}。团建结束时，只处理最早提出且仍在观望的那一项。",
                    $"{guest} · {topic}. When the activity ends, mediation covers only the oldest concern still under review.");
                return;
            }
            string names = string.Join(Localize("、", ", "), selected.Select(id => Name(roster.First(member => member.Id == id))));
            summary.text = activity.Type switch
            {
                ActivityType.Morale => Localize($"提升{names}的士气", $"Boost morale for {names}"),
                ActivityType.Normal when selected.Count > 1 => Localize($"改善{names}之间的关系。", $"Improve relationships among {names}."),
                _ => string.Empty
            };
        }

        private void RefreshMembers(Transform[] cardsToShow, bool organizer, int first)
        {
            bool hasOrganizer = selected.Count > 0;
            for (int index = 0; index < cardsToShow.Length; index++)
            {
                var card = cardsToShow[index];
                card.gameObject.SetActive(index < roster.Length);
                if (index >= roster.Length)
                    continue;
                Member member = roster[index];
                bool picked = organizer ? hasOrganizer && first == member.Id :
                    member.Id != first && selected.Contains(member.Id);
                bool busy = model.IsBusy(member.Id);
                bool rowLocked = !organizer && !hasOrganizer;
                bool unavailable = !rowLocked && model.ParticipantBlock(activity.Id, member.Id, organizer, first).Length != 0;
                card.GetComponent<Button>().interactable = !rowLocked && !unavailable &&
                    (organizer || picked || selected.Count < activity.MaxMembers);
                card.Find("select").gameObject.SetActive(picked);
                card.Find("busy").gameObject.SetActive(busy);
                card.Find("waring").gameObject.SetActive(unavailable && !busy);
                var relation = card.Find("other");
                bool showRelation = !organizer && hasOrganizer && member.Id != first;
                relation.gameObject.SetActive(showRelation);
                if (showRelation)
                    LegacyOpeningTeamActivityCard.Text(relation, "relation",
                        LegacyOpeningTeamActivityCard.RelationName((int)model.GetRelation(member.Id, first)));
                LegacyOpeningTeamActivityCard.Text(card, "head/nickname", Name(member));
                ShowPortrait(card, member);
            }
        }

        internal static void ShowPortrait(Transform card, Member member) => ShowDraftPortrait(card, member.Draft);

        internal static void ShowDraftPortrait(Transform card, LegacyStarterRoster.Starter draft)
        {
            var identity = draft.PlayerIdentity;
            var face = string.IsNullOrEmpty(identity.CustomFigure)
                ? LegacyRosterPortraits.ResolveFace(identity.Figure) : default;
            SetLayer(card.Find("head").GetComponent<Image>(), face.Head ?? LegacyRosterPortraits.ResolvePlayer(identity.CustomFigure));
            SetLayer(card.Find("hair").GetComponent<Image>(), face.Hair);
            var glasses = card.Find("glass").GetComponent<Image>();
            var brows = card.Find("Eyebrow")?.GetComponent<Image>() ?? NewEyeLayer(glasses, "Eyebrow", 2);
            var eyes = card.Find("Eyes")?.GetComponent<Image>() ?? NewEyeLayer(glasses, "Eyes", 3);
            SetLayer(brows, face.Brows);
            SetLayer(eyes, face.Eyes);
            SetLayer(glasses, face.Glasses);
            SetLayer(card.Find("bread").GetComponent<Image>(), face.Beard);
        }

        private static Image NewEyeLayer(Image glasses, string name, int index)
        {
            var layer = UnityEngine.Object.Instantiate(glasses, glasses.transform.parent, false);
            layer.name = name;
            layer.transform.SetSiblingIndex(index);
            return layer;
        }

        private static void SetLayer(Image image, Sprite sprite)
        {
            image.sprite = sprite;
            image.gameObject.SetActive(sprite != null);
        }

        private static string Name(Member member)
        {
            var identity = member.Draft.PlayerIdentity;
            return string.IsNullOrWhiteSpace(identity.Nickname) ? identity.Name : identity.Nickname;
        }

        private void Start()
        {
            if (!confirm.isActiveAndEnabled || !confirm.IsInteractable())
                return;
            if (activity != null && model.TryStart(activity.Id, selected, day))
                started();
            else
                RefreshPlayers();
        }
    }
}
