using System;
using UnityEngine;
using UnityEngine.UI;
using static ESportsClub.Club.LegacyTitleGameSettings;

namespace ESportsClub.Club
{
    internal sealed partial class LegacyPlayerCareerFreeTimeView
    {
        private RectTransform navigation;
        private RectTransform tabs;
        private Button[] navButtons;
        private bool showStatus;
        private GameObject settings;
        private Action refreshStory;

        internal void BindStoryRefresh(Action refresh) => refreshStory = refresh;

        private void CreateNavigation()
        {
            navigation = ScenePart("navigation", "Career Scene Navigation");
            // The original draws the navigation panel over an empty scene canvas.
            // Keep the map in place for Back, but prevent its HUD showing through the tinted panel.
            navigation.gameObject.AddComponent<Image>().color = Color.black;
            tabs = (RectTransform)navigation.Find("Buttons");
            tabs.Find("BtnMap").gameObject.SetActive(false);
            tabs.GetComponent<HorizontalLayoutGroup>().enabled = true;
            Button Tab(string path, string id, Action click)
            {
                var button = tabs.Find(path).GetComponent<Button>();
                button.name = id;
                button.onClick.AddListener(() => click());
                return button;
            }
            navButtons = new[]
            {
                Tab("BtnStatus", "Open Career Status", () => OpenTeam(true)),
                Tab("BtnTeam", "Open Career Home Team", () => OpenTeam(false)),
                Tab("BtnHeroPool", "Open Career Hero Catalog", () => ChangePage(2)),
                Tab("BtnRelation", "Open Career Relationships", () => ChangePage(3)),
                Tab("BtnBag", "Open Career Food Bag", () => ChangePage(4)),
                Tab("BtnSetting", "Open Career Settings", OpenSettings)
            };
            Tab("BtnL", "Previous Career Page", () => ChangePage(showStatus ? 5 : 0));
            Tab("BtnR", "Next Career Page", () => ChangePage(showStatus ? 1 : 2));
            FitLabels(tabs);
        }

        private void ShowNavigation(bool status)
        {
            if (navigation == null)
                CreateNavigation();
            showStatus = status;
            navigation.gameObject.SetActive(true);
            navigation.SetAsLastSibling();
            tabs.gameObject.SetActive(true);
            scoutLayer.SetParent(navigation.Find("Panels"), false);
            navButtons[4].interactable = career.CanOpenFoodBag;
            string[] labels = English
                ? new[] { "Status", "Team", "Heroes", "Relationships", "Bag", "Settings" }
                : new[] { "状态", "队伍", "英雄", "关系", "背包", "设置" };
            int selectedTab = status ? 0 : 1;
            for (int i = 0; i < navButtons.Length; i++)
            {
                var button = navButtons[i];
                if (i < 2)
                    button.interactable = i != selectedTab;
                var label = button.GetComponentInChildren<Text>(true);
                label.text = labels[i];
                label.color = i == selectedTab ? Color.white : new Color(.7f, .7f, .75f);
                button.transform.Find("Image").GetComponent<Image>().color = i == selectedTab
                    ? new Color(.8f, .66f, .45f) : new Color(.62f, .62f, .66f);
            }
            LayoutRebuilder.ForceRebuildLayoutImmediate(tabs);
            tabs.Find("Select").localPosition = navButtons[selectedTab].transform.localPosition;
        }

        private void ChangePage(int page)
        {
            if (page == 5)
            {
                OpenSettings();
                return;
            }
            if (page == 4 && !career.CanOpenFoodBag)
                return;
            CloseNavigation();
            if (page <= 1)
                OpenTeam(page == 0);
            else if (page <= 3)
                OpenCatalog(page == 3);
            else
                foodView.Show(career);
        }

        private void CloseNavigation()
        {
            scout?.Hide();
            if (scoutLayer != null)
            {
                scoutLayer.gameObject.SetActive(false);
                if (scoutLayer.parent != root)
                    scoutLayer.SetParent(root, false);
            }
            if (navigation != null)
                navigation.gameObject.SetActive(false);
        }

        private void OpenSettings()
        {
            if (settings != null)
                return;
            bool priorLanguage = English;
            var priorDates = DateOrder;
            var priorCurrency = Currency;
            bool contacts = catalog?.ShowingRelationships == true;
            bool heroes = catalog?.IsOpen == true;
            settings = LegacyTitleSettingsView.Show(root, phoneFont, () =>
            {
                settings = null;
                if (priorLanguage == English && priorDates == DateOrder && priorCurrency == Currency)
                    return;
                // Rebuild captions behind the modal without advancing the calendar or visiting a second site.
                bool map = browsingMap;
                int district = parent;
                var place = selected;
                refreshStory?.Invoke();
                ShowAt(career, place);
                if (map)
                    OpenGroup(district);
                if (heroes)
                    OpenCatalog(contacts);
                else
                    OpenTeam(showStatus);
            });
        }
    }
}
