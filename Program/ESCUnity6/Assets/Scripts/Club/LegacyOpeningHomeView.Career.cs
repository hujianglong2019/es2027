using System;
using UnityEngine;
using UnityEngine.UI;
using static ESportsClub.Club.LegacyOpeningBusinessView;

namespace ESportsClub.Club
{
    public sealed partial class LegacyOpeningHomeView
    {
        private GameObject clubPause;
        private Action refreshPauseCaptions;
        internal Action leaveBankruptCareer;
        internal Action<Action> SavePreparationAs { get; set; }

        internal bool CanLeaveCareer => advancing == null && !IsMobaMatchRunning && fpsSpectator == null && fpsResult == null && fpsMapDraft == null && fpsKnife == null && !DraftOpen;

        internal void AddCareerMenuButton(Action leave)
        {
            var menu = AddButton("Return to Career Menu", transform, funds.font, "主菜单",
                new Vector2(0.895f, 0.93f), new Vector2(0.98f, 0.983f), () => leave());
            refreshPauseCaptions = LegacyTitleGameSettings.BindCaptions(menu.gameObject);
        }

        internal void BindOriginalPause(Func<bool> save, Action saveAs, Action load,
            Action leave, Action settings, Action mailSettings)
        {
            var entry = System.Array.Find(GetComponentsInChildren<Button>(true), button => button.name == "Btn_Pause");
            if (entry == null)
                throw new InvalidOperationException("The original club HUD requires Btn_Pause.");
            entry.name = "Open Club Pause Menu";
            entry.gameObject.SetActive(true);
            entry.interactable = true;
            Button tutorialExit = null;
            entry.onClick.AddListener(() =>
            {
                if (!CanLeaveCareer)
                    return;
                if (clubPause != null)
                {
                    tutorialExit.gameObject.SetActive(CanExitManagerTutorial);
                    refreshPauseCaptions?.Invoke();
                    clubPause.SetActive(true);
                    clubPause.transform.SetAsLastSibling();
                    return;
                }
                clubPause = Instantiate(Resources.Load<GameObject>("UI/Club/club_pause"), transform, false);
                clubPause.name = "Original Club Pause";
                refreshPauseCaptions = LegacyTitleGameSettings.BindCaptions(clubPause);
                var panel = clubPause.transform.Find("Panel");
                Button Original(string name) => panel.Find(name).GetComponent<Button>();
                void Close() => clubPause.SetActive(false);
                Original("Resume").onClick.AddListener(Close);
                Original("Save Game").onClick.AddListener(() => { if (save()) Close(); });
                Original("Save Game  As").onClick.AddListener(saveAs.Invoke);
                Original("Load Game").onClick.AddListener(load.Invoke);
                tutorialExit = Original("ExitTutrial");
                tutorialExit.gameObject.SetActive(CanExitManagerTutorial);
                tutorialExit.onClick.AddListener(() =>
                {
                    ExitManagerTutorial();
                    Close();
                });
                Original("Setting").onClick.AddListener(settings.Invoke);
                Original("GameSetting").onClick.AddListener(mailSettings.Invoke);
                var exit = Original("ExitToMenu");
                exit.name = "Return to Career Menu";
                exit.onClick.AddListener(leave.Invoke);
                Original("Exit").onClick.AddListener(Application.Quit);
            });
        }
    }
}
