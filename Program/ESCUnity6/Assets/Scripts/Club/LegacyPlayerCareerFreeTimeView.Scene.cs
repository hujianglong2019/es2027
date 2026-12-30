using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;
using static ESportsClub.Club.LegacyTitleGameSettings;
using Scene = ESportsClub.Club.LegacyPlayerCareer.FreeTimeLocation;

namespace ESportsClub.Club
{
    internal sealed partial class LegacyPlayerCareerFreeTimeView
    {
        private readonly RectTransform clock, actions, card, contacts;
        private readonly LegacyPlayerCareerSceneEntrance entrance;
        internal bool EnteringScene => entrance.Playing;
        private readonly List<RectTransform> people = new();
        private readonly Dictionary<string, Sprite> artIcons =
            Resources.LoadAll<Sprite>("PlayerCareer/CareerUI2").ToDictionary(sprite => sprite.name);

        private RectTransform ScenePart(string key, string title) =>
            (RectTransform)LegacyOpeningCareerMenu.Instantiate("PlayerCareer/FreeTime/scene_" + key, root, title, phoneFont).transform;

        private static void FitLabels(Transform panel)
        {
            foreach (var label in panel.GetComponentsInChildren<Text>(true))
            {
                if (label.GetComponent<ContentSizeFitter>() != null)
                    continue;
                label.resizeTextMaxSize = Math.Max(16, label.fontSize);
                label.resizeTextMinSize = 12;
                label.resizeTextForBestFit = true;
            }
        }

        private void RefreshClock()
        {
            if (career.InOuting || career.InNpcDialogue)
                return;
            void Set(string path, string value) => clock.Find(path).GetComponent<Text>().text = value;

            Set("Open Career Menu/Text", "ESC");
            var date = career.Date;
            var invariant = CultureInfo.InvariantCulture;
            bool noon = career.IsNoonFreeTime;
            Set("date", date.ToString("MM/dd", invariant));
            Set("week", English ? date.ToString("ddd", invariant) : "星期" + "日一二三四五六"[(int)date.DayOfWeek]);
            Set("time", noon ? Localize("自由时间", "Free time") : Localize("晚上", "Evening"));
            clock.Find("icon").GetComponent<Image>().sprite = artIcons[noon ? "icon_training" : "icon_moon"];
            Set("Status/League", string.IsNullOrEmpty(career.QualifierTitle)
                ? Localize("初创战队", "Startup team") : LegacyPlayerCareerView.CompetitionTitle(career.QualifierTitle));
            Set("Status/Ladder", Localize($"天梯{career.LadderScore}分", $"Ladder {career.LadderScore}"));
            Set("Status/Stamina", $"{career.Stamina}/{LegacyPlayerCareer.Original.startingStamina}");
            socialTitle.text = career.CareerSocialTitle;
            socialLevel.text = career.CareerSocialLevel.ToString(invariant);
        }

        private Button SceneAction(Button template, string name, UnityAction click)
        {
            var button = UnityEngine.Object.Instantiate(template, actions, false);
            button.name = name;
            button.gameObject.SetActive(true);
            button.onClick.AddListener(() =>
            {
                LegacyTitleSettingsView.PlayClick();
                click();
            });
            FitLabels(button.transform);
            return button;
        }

        private void PlaceExit()
        {
            var rect = (RectTransform)exit.transform;
            rect.anchorMin = rect.anchorMax = new Vector2(1, 0);
            rect.anchoredPosition = new Vector2(-409, 27);
            SetSymbol(exit, "icon_back");
        }

        private void SetSymbol(Button button, string symbol)
        {
            var icon = button.transform.Find("Image").GetComponent<Image>();
            icon.sprite = artIcons[symbol];
            icon.preserveAspect = true;
            icon.raycastTarget = false;
            if (button != dormBed && button != dormComputer)
            {
                icon.rectTransform.sizeDelta = new Vector2(36, 36);
                icon.rectTransform.anchoredPosition = new Vector2(-75, 0);
            }
        }

        private void ArrangeActions(Scene scene)
        {
            int slot = 0;
            void Place(Button button, string icon)
            {
                if (!button.gameObject.activeSelf)
                    return;
                SetSymbol(button, icon);
                ((RectTransform)button.transform).anchoredPosition = Vector2.up * (slot++ * (scene.id == 5 ? 108 : 72));
            }
            Place(dormBed, "icon_bed");
            Place(dormComputer, "icon_computer");
            Place(visit, scene.id == 2 ? "icon_jidi2" : scene.mapIcon);
            Place(encounter, "icon_gantanhao2");
            Place(plans, "icon_book");
            actions.gameObject.SetActive(slot > 0);
        }

        private void HideSceneControls()
        {
            HideActions();
            CloseNavigation();
            clock.gameObject.SetActive(false);
            up.gameObject.SetActive(false);
            exit.gameObject.SetActive(false);
            finish.gameObject.SetActive(false);
            matchCard.gameObject.SetActive(false);
        }

        private void HideActions()
        {
            entrance.Stop();
            actions.gameObject.SetActive(false);
            foreach (var person in people)
                person.gameObject.SetActive(false);
        }

        private void ShowContacts(LegacyPlayerCareer.NpcActor[] visitors, Scene place)
        {
            foreach (var person in people)
                person.gameObject.SetActive(false);
            if (career.InOuting || career.InNpcDialogue)
                return;

            // Scene elements and visitors share the same row. Item buttons (e.g. the
            // dorm computer) stay in the right-hand group used by the original.
            int index = 0;
            void Tile(string key, string label, string portrait, UnityAction select, bool chat = false, bool levelUp = false)
            {
                if (index == people.Count)
                {
                    var item = UnityEngine.Object.Instantiate(card, card.parent, false);
                    item.name = "Career Scene Visitor " + index;
                    item.anchoredPosition = new Vector2(10 + card.sizeDelta.x * index, 0);
                    var text = item.Find("Text");
                    text.SetParent(item.Find("Button"), false);
                    text.GetComponent<Text>().raycastTarget = false;
                    FitLabels(item);
                    people.Add(item);
                }
                var tile = people[index++];
                tile.gameObject.SetActive(true);
                var picture = tile.Find("Image").GetComponent<Image>();
                picture.sprite = Resources.Load<Sprite>("PlayerCareer/FreeTime/" + portrait);
                picture.preserveAspect = true;
                tile.Find("Icon_talk").gameObject.SetActive(chat);
                tile.Find("Icon_relation_levelup").gameObject.SetActive(levelUp);
                var button = tile.GetComponentInChildren<Button>();
                button.name = key;
                button.GetComponentInChildren<Text>().text = label;
                button.onClick.RemoveAllListeners();
                button.onClick.AddListener(select);
            }

            void Item(string key, string text, int head, UnityAction onClick)
            {
                Tile(key, text, head == 10 ? "visit_16" : head == 15 ? "visit_15" : "head_" + head, () =>
                {
                    LegacyTitleSettingsView.PlayClick();
                    onClick();
                });
            }

            void MoveToCard(Button action, string text, int head)
            {
                if (!action.gameObject.activeSelf)
                    return;
                // Preserve existing input names and keep exactly one active target.
                Tile(action.name, text, head == 15 ? "visit_15" : "head_" + head, action.onClick.Invoke);
                action.gameObject.SetActive(false);
            }

            void Merchant() => MoveToCard(plans, Localize("神秘人", "Stranger"), place.id == 6 ? 24 : 15);
            // Zhao Feng is a scene character during evening free time, separate from his noon mentor events.
            if (place.id == 2 && !career.IsNoonFreeTime && visit.gameObject.activeSelf)
            {
                Tile(visit.name, career.NpcName(16), "visit_16", visit.onClick.Invoke,
                    career.CoachRelationLevel < 7, career.CoachAppointmentAvailable);
                visit.gameObject.SetActive(false);
            }
            if (place.id == 4 && career.IsNoonFreeTime)
                Item("Career City Ballot", Localize("票选选手活动", "Fan vote"), 19, VisitBallot);
            if (place.id == 1 && !career.IsNoonFreeTime)
                Item("Career Bar Special", place.DisplayName, 23, VisitBar);
            if (place.id is 14 or 15 or 16)
                Merchant();
            int icon = place.id switch
            {
                6 => 15, 14 => 16, 15 => 17, 16 => 18, 12 => 19, 11 => 20, 10 => 21, 7 => 22, _ => 0
            };
            if (icon > 0)
                MoveToCard(visit, place.DisplayName, icon);
            if (place.id is not (14 or 15 or 16))
                Merchant();
            if (place.id == 1)
                MoveToCard(visit, Localize("奇怪商品的市场人员", "Sales rep"), 15);
            MoveToCard(encounter, Localize("突发事件", "Chance event"), 26);
            if (career.CanVisitMentor(place.id))
                Item("Visit Career Mentor " + place.id, LegacyPlayerCareer.MentorName(place.id),
                    place.id == 2 ? 10 : 19, place.id == 2 ? TalkToTrainingCoach : VisitMentor);

            for (int i = 0; i < visitors.Length; i++)
            {
                var actor = visitors[i];
                var relation = career.KnownRelationships().FirstOrDefault(entry => entry.actor.id == actor.id).relation;
                bool canTalk = relation.level < actor.maxLevel;
                Tile("Talk to Career NPC " + i, career.NpcName(actor.id), "visit_" + actor.id, () =>
                {
                    LegacyTitleSettingsView.PlayClick();
                    startNpc(place.id, actor.id);
                }, canTalk, canTalk && relation.points == 100);
            }
        }
    }
}
