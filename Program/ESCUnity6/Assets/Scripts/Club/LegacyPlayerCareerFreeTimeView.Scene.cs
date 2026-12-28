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
        private readonly RectTransform clock, actions, card;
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
            icon.rectTransform.sizeDelta = new Vector2(36, 36);
            icon.rectTransform.anchoredPosition = new Vector2(-75, 0);
        }

        private void ArrangeActions(Scene scene)
        {
            int slot = 0;
            void Place(Button button, string icon)
            {
                if (!button.gameObject.activeSelf)
                    return;
                SetSymbol(button, icon);
                ((RectTransform)button.transform).anchoredPosition = Vector2.up * (slot++ * 72);
            }
            Place(visit, scene.id is 2 or 5 ? career.IsNoonFreeTime ? "icon_sushe2" : "icon_jidi2" : scene.mapIcon);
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
            matchCard.gameObject.SetActive(false);
        }

        private void HideActions()
        {
            actions.gameObject.SetActive(false);
            foreach (var person in people)
                person.gameObject.SetActive(false);
        }

        private void ShowContacts(LegacyPlayerCareer.NpcActor[] visitors, Scene place)
        {
            foreach (var person in people)
                person.gameObject.SetActive(false);
            if (visitors.Length == 0)
                return;

            // UICareerMain.OnRefreshNpcs uses the width of the template as its horizontal stride.
            for (int i = 0; i < visitors.Length; i++)
            {
                if (i == people.Count)
                {
                    var item = UnityEngine.Object.Instantiate(card, card.parent, false);
                    item.name = "Career Scene Visitor " + i;
                    item.anchoredPosition = new Vector2(10 + card.sizeDelta.x * i, 0);
                    var button = item.Find("Button");
                    button.name = "Talk to Career NPC " + i;
                    var label = item.Find("Text");
                    label.SetParent(button, false);
                    label.GetComponent<Text>().raycastTarget = false;
                    FitLabels(item);
                    people.Add(item);
                }
                var actor = visitors[i];
                var tile = people[i];
                tile.gameObject.SetActive(true);
                var portrait = tile.Find("Image").GetComponent<Image>();
                portrait.sprite = Resources.Load<Sprite>("PlayerCareer/FreeTime/visit_" + actor.id);
                portrait.preserveAspect = true;
                var relation = career.KnownRelationships().FirstOrDefault(entry => entry.actor.id == actor.id).relation;
                bool canTalk = relation.level < actor.maxLevel;
                tile.Find("Icon_talk").gameObject.SetActive(canTalk);
                tile.Find("Icon_relation_levelup").gameObject.SetActive(canTalk && relation.points == 100);
                var talk = tile.GetComponentInChildren<Button>();
                talk.GetComponentInChildren<Text>().text = career.NpcName(actor.id);
                talk.onClick.RemoveAllListeners();
                talk.onClick.AddListener(() =>
                {
                    LegacyTitleSettingsView.PlayClick();
                    startNpc(place.id, actor.id);
                });
            }
        }
    }
}
