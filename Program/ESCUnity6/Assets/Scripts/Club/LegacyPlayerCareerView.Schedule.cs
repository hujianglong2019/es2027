using System;
using System.Globalization;
using UnityEngine;
using UnityEngine.UI;
using static ESportsClub.Club.LegacyOpeningScheduleView;
using static ESportsClub.Club.LegacyTitleGameSettings;
using Object = UnityEngine.Object;

namespace ESportsClub.Club
{
    internal sealed partial class LegacyPlayerCareerFreeTimeView
    {
        internal Action ScheduleRequested { get; set; }
        internal RawImage ScheduleArtwork => background;
        internal bool Visible => root.gameObject.activeInHierarchy;
        private bool returnToSchedule;

        internal RectTransform ScheduleClock(Transform parent)
        {
            // Clone the populated scene header. Runtime listeners belong to the original scene only.
            var copy = Object.Instantiate(clock, parent, false);
            copy.name = "Career Schedule Time";
            copy.gameObject.SetActive(true);
            return copy;
        }

        internal void ScheduleTeam()
        {
            ReturnToLocation(career);
            OpenTeam(false);
            returnToSchedule = true;
        }

        private Button CreateScheduleAction(Transform parent, string symbol, string name, UnityEngine.Events.UnityAction click)
        {
            var control = Object.Instantiate(exit, parent, false);
            var rect = (RectTransform)control.transform;
            rect.pivot = new Vector2(.5f, .5f);
            SetSymbol(control, symbol);
            control.onClick = new Button.ButtonClickedEvent();
            control.onClick.AddListener(click);
            control.name = name;
            control.gameObject.SetActive(true);
            return control;
        }

        internal Button ScheduleAction(Transform parent, string symbol, int column, string name,
            UnityEngine.Events.UnityAction click)
        {
            var control = CreateScheduleAction(parent, symbol, name, click);
            var rect = (RectTransform)control.transform;
            rect.anchorMin = rect.anchorMax = new Vector2(1, .5f);
            rect.anchoredPosition = new Vector2(-420 - 276 * column, 0);
            return control;
        }

        internal Button ScheduleOpponent(Transform match)
        {
            // UICareerMain.OpenOpTeam starts on the first opponent. Keep both links inside
            // NextMatchDetail so the no-fixture state hides them with the date and logos.
            void Inspect() => OpenNextOpponent(true);
            var crest = match.Find("Club2").GetComponent<Image>();
            crest.raycastTarget = true;
            var link = crest.gameObject.AddComponent<Button>();
            link.targetGraphic = crest;
            link.onClick.AddListener(Inspect);
            var control = CreateScheduleAction(match, "icon_detail2", "Open Career Schedule Opponent", Inspect);
            var rect = (RectTransform)control.transform;
            rect.anchorMin = rect.anchorMax = new Vector2(.5f, .5f);
            rect.anchoredPosition = new Vector2(0, -560);
            return control;
        }
    }

    internal sealed partial class LegacyPlayerCareerView
    {
        private readonly RectTransform summary;
        private RectTransform schedule, scheduleClock;
        private LegacyPlayerCareerScheduleBackdrop scheduleArt;
        private Button scheduleNext, scheduleCoach, scheduleDorm, scheduleReturn, scheduleTeam, scheduleOpponent;
        private Text scheduleDate, scheduleCash, scheduleName, scheduleProgress;

        private void HideSchedule()
        {
            if (schedule != null)
                schedule.gameObject.SetActive(false);
            summary.gameObject.SetActive(true);
        }

        private void ShowSchedule()
        {
            if (career == null || !career.CanVisitFreeTime || !story.gameObject.activeInHierarchy)
                return;
            if (schedule == null)
                BuildSchedule();

            summary.gameObject.SetActive(false);
            scheduleArt.SetLocation(freeTime.ScheduleArtwork);
            schedule.gameObject.SetActive(true);
            LegacyPlayerCareerCoachRosterView.PopulateStatus(schedule.Find("Career Schedule Status/StatusPanel"),
                career, Resources.Load<Sprite>("PlayerCareer/Qualifier/Artwork/UI_0000_主角"));

            if (scheduleClock != null)
            {
                scheduleClock.gameObject.SetActive(false);
                Object.Destroy(scheduleClock.gameObject);
            }
            scheduleClock = freeTime.ScheduleClock(schedule);
            void Header(string path, string name, UnityEngine.Events.UnityAction click)
            {
                var button = scheduleClock.Find(path).GetComponent<Button>();
                button.name = name;
                button.onClick = new Button.ButtonClickedEvent();
                button.onClick.AddListener(click);
            }
            Header("Open Free Time Social", socialButton.name, socialButton.onClick.Invoke);
            Header("Open Career Menu", chaptersButton.name, chaptersButton.onClick.Invoke);
            scheduleClock.Find(chaptersButton.name + "/Text").GetComponent<Text>().text = Localize("主菜单", "Menu");
            Header("Status", "Show Career Schedule Team", freeTime.ScheduleTeam);
            scheduleClock.Find("Free Time Location").GetComponent<Text>().text = Localize("日程", "Schedule");
            scheduleCash.text = career.Money.ToString("N0", CultureInfo.InvariantCulture);
            scheduleDate.text = FormatDate(career.Date) + "    " +
                (career.IsNoonFreeTime ? Localize("午间", "Noon") : Localize("晚上", "Evening"));
            scheduleName.text = $"{career.TeamName}    {career.PlayerNickname}    {Positions[career.PlayerRole.position]}";
            scheduleProgress.text = Localize("选手经验 ", "Player XP ") + career.GameExperience(0);
            if (career.LastTrainedHero is { } hero)
                scheduleProgress.text += English ? $"    {hero.DisplayName} · Hero knowledge {career.HeroUnderstanding(hero.id)}" :
                    $"    {hero.name}理解 {career.HeroUnderstanding(hero.id)}";
            void Caption(Button b, string text) => b.GetComponentInChildren<Text>(true).text = text;
            Caption(scheduleReturn, Localize("外出", "Go out"));
            Caption(scheduleTeam, Localize("队伍", "Squad"));
            Caption(scheduleOpponent, Localize("查看对手", "Scout"));
            Caption(scheduleNext, advanceCaption.text);
            Caption(scheduleCoach, career.CoachAppointmentAvailable ? Localize("教练预约", "Coach meeting") :
                Localize("教练与备战", "Match prep"));
            Caption(scheduleDorm, Localize("选手宿舍", "Dorm"));
            scheduleCoach.gameObject.SetActive(eveningCoachButton.gameObject.activeSelf);
            scheduleDorm.gameObject.SetActive(noonRoomButton.gameObject.activeSelf);
            scheduleNext.gameObject.SetActive(advance.gameObject.activeSelf);
        }

        private void BuildSchedule()
        {
            schedule = Rect("Career Schedule", story, Vector2.zero, Vector2.one);
            schedule.gameObject.AddComponent<Image>().color = Color.black;
            var art = Rect("Schedule Location", schedule, Vector2.zero, Vector2.one);
            var image = art.gameObject.AddComponent<RawImage>();
            image.color = new Color(.48f, .43f, .48f);
            image.raycastTarget = false;
            art.gameObject.AddComponent<AspectRatioFitter>().aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
            scheduleArt = art.gameObject.AddComponent<LegacyPlayerCareerScheduleBackdrop>();
            Transform Load(string asset, string name) => LegacyOpeningCareerMenu.Instantiate(
                "PlayerCareer/FreeTime/" + asset, schedule, name, font).transform;
            var status = Load("status_panel", "Career Schedule Status");
            status.Find("BottomBar").gameObject.SetActive(false);
            scheduleOpponent = freeTime.ScheduleOpponent(status.Find("StatusPanel/NextMatchDetail"));
            var bar = Load("scene_bottom", "Career Schedule Bar").Find("Content");
            scheduleDate = bar.Find("Date").GetComponent<Text>();
            scheduleCash = bar.Find("Money").GetComponent<Text>();
            scheduleReturn = bar.Find("BtnBack").GetComponent<Button>();
            scheduleReturn.name = freeTimeButton.name;
            scheduleReturn.onClick.AddListener(() =>
            {
                LegacyTitleSettingsView.PlayClick();
                HideSchedule();
                freeTime.ReturnToLocation(career);
            });
            scheduleNext = freeTime.ScheduleAction(bar, "icon_moon", 0, advance.name, advance.onClick.Invoke);
            scheduleCoach = freeTime.ScheduleAction(bar, "icon_book", 1, eveningCoachButton.name, eveningCoachButton.onClick.Invoke);
            scheduleDorm = freeTime.ScheduleAction(bar, "icon_bed", 1, noonRoomButton.name, noonRoomButton.onClick.Invoke);
            scheduleTeam = freeTime.ScheduleAction(bar, "icon_jidi2", 2, "Open Career Schedule Squad", freeTime.ScheduleTeam);
            scheduleName = Label("Schedule Player", schedule, font, "", 30,
                new Vector2(.51f, .943f), new Vector2(.97f, .988f), TextAnchor.MiddleRight);
            scheduleProgress = Label("Schedule Progress", schedule, font, "", 23,
                new Vector2(.51f, .898f), new Vector2(.97f, .943f), TextAnchor.MiddleRight);
            scheduleName.supportRichText = scheduleProgress.supportRichText = false;
            foreach (var label in schedule.GetComponentsInChildren<Text>(true))
            {
                if (label.GetComponent<ContentSizeFitter>() != null) continue;
                label.resizeTextMaxSize = Math.Max(16, label.fontSize);
                label.resizeTextMinSize = 12;
                label.resizeTextForBestFit = true;
            }
        }
    }
}
