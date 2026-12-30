using System;
using System.IO;
using UnityEngine;
using UnityEngine.UI;
using static ESportsClub.Club.LegacyTitleGameSettings;
using Entry = ESportsClub.Club.LegacyPlayerCareerStore.Entry;

namespace ESportsClub.Club
{
    internal sealed partial class LegacyPlayerCareerFreeTimeView
    {
        private RectTransform settingPage, settingFooter;
        private Button loadCareer, leaveCareer, exitGame, systemOptions, settingsBack;
        private LegacyPlayerCareerTitleSaves settingsSaves;
        private LegacyPlayerCareerSaveDialog leavePrompt;
        private Action<Entry> loadFromMenu;
        private Action returnToTitle;
        private bool browsingSaves;

        internal void BindCareerMenu(Action<Entry> load, Action title)
        {
            loadFromMenu = load;
            returnToTitle = title;
        }

        private void CreateCareerSettings()
        {
            settingPage = (RectTransform)LegacyOpeningCareerMenu.Instantiate("PlayerCareer/FreeTime/setting_panel",
                navigation.Find("Panels"), "Career Settings Panel", phoneFont).transform;
            settingFooter = ScenePart("bottom", "Career Settings Footer");
            settingFooter.SetParent(navigation, false);
            settingsBack = settingFooter.Find("Content/BtnBack").GetComponent<Button>();
            settingsBack.name = "Close Career Settings";
            settingsBack.onClick.RemoveAllListeners();
            settingsBack.onClick.AddListener(() => { LegacyTitleSettingsView.PlayClick(); CloseNavigation(); });
            loadCareer = Bind("BtnLoad", "Load From Career Settings", ShowCareerSaves);
            leaveCareer = Bind("BtnQuitToMain", "Return To Title From Career", () => ShowExitConfirmation(false));
            exitGame = Bind("BtnQuit", "Quit From Career Settings", () => ShowExitConfirmation(true));

            // Retain access to language, currency, controls and display without changing the three original actions.
            systemOptions = UnityEngine.Object.Instantiate(loadCareer, settingsBack.transform.parent, false);
            systemOptions.name = "Open Career System Settings";
            var rect = (RectTransform)systemOptions.transform;
            rect.pivot = rect.anchorMin = rect.anchorMax = new Vector2(1, .5f);
            rect.anchoredPosition = new Vector2(-335, 0);
            rect.sizeDelta = new Vector2(268, 48);
            systemOptions.onClick = new Button.ButtonClickedEvent();
            systemOptions.onClick.AddListener(() => { LegacyTitleSettingsView.PlayClick(); OpenSystemSettings(); });
            FitLabels(settingPage);
            FitLabels(settingFooter);
            var dialog = LegacyOpeningScheduleView.Rect("Career Settings Confirmation", root, Vector2.zero, Vector2.one);
            leavePrompt = dialog.gameObject.AddComponent<LegacyPlayerCareerSaveDialog>();
            leavePrompt.Bind(navigation, phoneFont, null);
            dialog.gameObject.SetActive(false);

            Button Bind(string path, string id, Action click)
            {
                var button = settingPage.Find("Btns/" + path).GetComponent<Button>();
                button.name = id;
                button.onClick.RemoveAllListeners();
                button.onClick.AddListener(() => { LegacyTitleSettingsView.PlayClick(); click(); });
                button.gameObject.SetActive(true);
                return button;
            }
        }

        private void ShowCareerSettings()
        {
            ShowNavigationPage(5);
            if (settingPage == null) CreateCareerSettings();
            settingPage.gameObject.SetActive(true);
            settingFooter.gameObject.SetActive(true);
            settingsBack.GetComponentInChildren<Text>(true).text = Localize("返回", "Back");
            loadCareer.interactable = loadFromMenu != null;
            leaveCareer.interactable = returnToTitle != null;
            loadCareer.GetComponentInChildren<Text>(true).text = Localize("载入存档", "Load Game");
            leaveCareer.GetComponentInChildren<Text>(true).text = Localize("返回主界面", "Return to Main Menu");
            exitGame.GetComponentInChildren<Text>(true).text = Localize("退出游戏", "Quit Game");
            systemOptions.GetComponentInChildren<Text>(true).text = Localize("系统设置", "System Settings");
            settingFooter.Find("Content/Money").GetComponent<Text>().text = career.Money.ToString("N0",
                System.Globalization.CultureInfo.InvariantCulture);
            settingFooter.Find("Content/Date").GetComponent<Text>().text =
                FormatDate(career.Date) + "    " + (career.IsNoonFreeTime ? Localize("自由时间", "Free time") : Localize("晚上", "Evening"));
            LayoutRebuilder.ForceRebuildLayoutImmediate(settingPage);
        }

        private void ShowCareerSaves()
        {
            if (browsingSaves || leavePrompt.Open || loadFromMenu == null) return;
            try
            {
                var entries = LegacyPlayerCareerStore.Discover(saveDirectory);
                settingsSaves ??= new LegacyPlayerCareerTitleSaves(root, phoneFont);
                browsingSaves = true;
                settingsSaves.Show(entries, entry =>
                {
                    browsingSaves = false;
                    loadFromMenu(entry);
                }, () => browsingSaves = false, career.SaveFileName);
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException)
            {
                browsingSaves = false;
                settingsSaves?.Hide();
                ShowSettingsPrompt(Localize("无法读取选手生涯存档。", "Could not read the career saves."), "", null);
            }
        }

        private void ShowSettingsPrompt(string text, string id, Action confirm)
        {
            if (leavePrompt.Open || browsingSaves) return;
            var panel = leavePrompt.gameObject;
            panel.SetActive(true);
            panel.transform.SetAsLastSibling();
            leavePrompt.Show(text, id, confirm == null ? null : () =>
            {
                panel.SetActive(false);
                confirm();
            }, () => panel.SetActive(false));
        }

        private void ShowExitConfirmation(bool quit)
        {
            if (quit)
                ShowSettingsPrompt(Localize("确定退出游戏吗？", "Quit the game?"), "Confirm Quit From Career", () => Application.Quit());
            else
                ShowSettingsPrompt(Localize("确定返回主界面吗？", "Return to the main menu?"), "Confirm Return From Career", returnToTitle);
        }

        private void HideCareerSettings()
        {
            if (settingPage == null || !settingPage.gameObject.activeSelf) return;
            settingsSaves?.Hide();
            browsingSaves = false;
            leavePrompt.Dismiss();
            leavePrompt.gameObject.SetActive(false);
            settingPage.gameObject.SetActive(false);
            settingFooter.gameObject.SetActive(false);
        }
    }
}
