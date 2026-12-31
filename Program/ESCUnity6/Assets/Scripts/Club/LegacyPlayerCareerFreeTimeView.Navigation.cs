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
        private int activePage;
        private Button previousPage, nextPage;
        private GameObject settings;
        private Action refreshStory;

        internal void BindStoryRefresh(Action refresh) => refreshStory = refresh;

        private void CreateNavigation()
        {
            navigation = ScenePart("navigation", "Career Scene Navigation");
            navigation.gameObject.AddComponent<Image>().color = Color.clear;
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
                Tab("BtnStatus", "Open Career Status", () => ChangePage(0)),
                Tab("BtnTeam", "Open Career Home Team", () => ChangePage(1)),
                Tab("BtnHeroPool", "Open Career Hero Catalog", () => ChangePage(2)),
                Tab("BtnRelation", "Open Career Relationships", () => ChangePage(3)),
                Tab("BtnBag", "Open Career Food Bag", () => ChangePage(4)),
                Tab("BtnSetting", "Open Career Settings", () => ChangePage(5))
            };
            previousPage = Tab("BtnL", "Previous Career Page", () => ChangePage(activePage - 1));
            nextPage = Tab("BtnR", "Next Career Page", () => ChangePage(activePage + 1));
            FitLabels(tabs);
        }

        private void ShowNavigationPage(int page)
        {
            if (navigation == null)
                CreateNavigation();
            activePage = page;
            navigation.gameObject.SetActive(true);
            navigation.SetAsLastSibling();
            tabs.gameObject.SetActive(true);
            tabs.SetAsLastSibling();
            if (page < 2)
                scoutLayer.SetParent(navigation.Find("Panels"), false);
            previousPage.interactable = page > 0 && (page != 5 || career.CanOpenFoodBag);
            nextPage.interactable = page < 5;
            string[] labels = English
                ? new[] { "Status", "Team", "Heroes", "Relationships", "Bag", "Settings" }
                : new[] { "状态", "队伍", "英雄", "关系", "背包", "设置" };
            for (int i = 0; i < navButtons.Length; i++)
            {
                var button = navButtons[i];
                button.interactable = i != page && (i != 4 || career.CanOpenFoodBag);
                var label = button.GetComponentInChildren<Text>(true);
                label.text = labels[i];
                label.color = i == page ? Color.white : new Color(.7f, .7f, .75f);
                button.transform.Find("Image").GetComponent<Image>().color = i == page
                    ? new Color(.8f, .66f, .45f) : new Color(.62f, .62f, .66f);
            }
            LayoutRebuilder.ForceRebuildLayoutImmediate(tabs);
            tabs.Find("Select").localPosition = navButtons[page].transform.localPosition;
            LegacyOpeningModalBackdrop.Show(navigation, .86f);
        }

        private void ChangePage(int page)
        {
            if (page < 0 || page >= navButtons.Length || (page == 4 && !career.CanOpenFoodBag) ||
                settings != null || browsingSaves || leavePrompt?.Open == true ||
                (foodView.InNavigation && !foodView.CanSwitchPage))
                return;
            HideNavigation();
            if (page <= 1)
                OpenTeam(page == 0);
            else if (page <= 3)
                OpenCatalog(page == 3);
            else if (page == 4)
            {
                ShowNavigationPage(4);
                foodView.ShowNavigationBag(career, navigation.Find("Panels"), CloseNavigation);
            }
            else
                ShowCareerSettings();
        }

        private void HideNavigation()
        {
            HideCareerSettings();
            if (foodView.InNavigation) foodView.Hide();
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

        private void CloseNavigation()
        {
            if (!returnToSchedule)
            {
                HideNavigation();
                return;
            }
            Hide();
            ScheduleRequested?.Invoke();
        }

        private void OpenSystemSettings()
        {
            if (settings != null)
                return;
            bool priorLanguage = English;
            var priorDates = DateOrder;
            var priorCurrency = Currency;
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
                ShowCareerSettings();
            });
        }
    }
}
