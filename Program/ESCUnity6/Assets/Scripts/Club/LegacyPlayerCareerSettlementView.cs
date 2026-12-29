using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace ESportsClub.Club
{
    internal sealed class LegacyPlayerCareerSettlementView
    {
        private const string ResourcesPath = "PlayerCareer/Practice/";
        private const float RevealInterval = .5f;
        private const float RevealDuration = 1f;
        private const float ExperienceWidth = 476f;

        private readonly RectTransform root;
        private readonly Font font;
        private readonly Action<Func<bool>> progress;
        private readonly List<ReceiptRow> rows = new();
        private GameObject screen;
        private LegacyPlayerCareer career;
        private Button finish;
        private AnimationClip nextDay, nextTime;
        private GameObject dayPanel, timePanel;
        private float elapsed;
        private bool transitionComplete, timeStarted, timeOutPlayed;
        private AudioSource calendarSound;

        internal LegacyPlayerCareerSettlementView(RectTransform root, Font font, Action<Func<bool>> progress) =>
            (this.root, this.font, this.progress) = (root, font, progress);

        // Winning by destroying the nexus does not require a kill lead.
        internal static string ResultHeading(bool won, int blueKills, int redKills, int gameSeconds)
        {
            string outcome = won ? LegacyTitleGameSettings.Localize("胜利", "Victory") :
                LegacyTitleGameSettings.Localize("失败", "Defeat");
            string kills = LegacyTitleGameSettings.Localize("击杀", "Kills");
            return $"{outcome} · {kills} {blueKills}–{redKills} · {LegacyOpeningMobaSpectatorView.FormatTime(gameSeconds)}";
        }

        internal void ShowResult(LegacyPlayerCareer state)
        {
            Hide();
            career = state;
            screen = Mount("match_result", "Original Player Career Match Result", root);
            var title = TextAt(screen.transform, "Bg/Title");
            title.text = state.CurrentPracticeResult is { } result
                ? ResultHeading(result.Won, result.blueKills, result.redKills, result.GameSeconds)
                : LegacyTitleGameSettings.Localize("比赛结算", "Match result");
            title.resizeTextForBestFit = true;
            title.resizeTextMinSize = Math.Min(14, title.fontSize);
            title.resizeTextMaxSize = title.fontSize;
            var items = (RectTransform)screen.transform.Find("Content/Viewport/Content");
            var template = (RectTransform)items.Find("Player");
            template.gameObject.SetActive(false);

            float y = 0f;
            var money = (RectTransform)items.Find("Money");
            money.gameObject.SetActive(state.PracticeMoneyReward > 0);
            if (money.gameObject.activeSelf)
            {
                TextAt(money, "Content/Count").text = state.PracticeMoneyReward.ToString(CultureInfo.InvariantCulture);
                Place(money, ref y);
                Reveal(money);
            }

            var firstWin = state.PendingPracticeFirstWinRewards;
            var reward = (RectTransform)items.Find("Rewards");
            reward.gameObject.SetActive(firstWin.Count > 0);
            if (firstWin.Count > 0)
            {
                TextAt(reward, "Content/Desc").text = LegacyTitleGameSettings.Localize("首胜奖励", "First win rewards");
                var rewardText = TextAt(reward, "Content/Text");
                rewardText.text = string.Join("\n", firstWin.Select(LegacyPlayerCareerEveningOpponentView.DescribeReward));
                rewardText.verticalOverflow = VerticalWrapMode.Overflow;
                Place(reward, ref y);
                Reveal(reward);
            }

            foreach (int memberId in state.TeamMembers().Take(5))
            {
                var row = Object.Instantiate(template, items, false);
                row.name = $"Player Career Match Reward {memberId}";
                row.gameObject.SetActive(true);
                Place(row, ref y);
                BindPlayer(row.Find("Content"), memberId);
                Reveal(row);
            }

            items.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, y);
            items.anchoredPosition = Vector2.zero;
            var bar = Mount("receipt_bottom", "Original Player Career Result Controls", screen.transform);
            TextAt(bar.transform, "Content/Money").text = state.Money.ToString("N0", CultureInfo.InvariantCulture);
            TextAt(bar.transform, "Content/Date").text = LegacyTitleGameSettings.FormatDate(state.Date) + "    " +
                (state.IsQualifierMatch ? LegacyTitleGameSettings.Localize("上午", "Morning") : LegacyTitleGameSettings.Localize("晚上", "Evening"));
            finish = bar.GetComponentInChildren<Button>(true);
            finish.GetComponentInChildren<Text>(true).text = LegacyTitleGameSettings.Localize("返回", "Back");
            finish.name = "Confirm Player Career Match Result";
            finish.gameObject.SetActive(true);
            finish.onClick.AddListener(Confirm);
            Tick(0f);
        }

        internal void ShowThirdDayTransition(LegacyPlayerCareer state)
        {
            Hide();
            career = state;
            bool evening = LegacyPlayerCareer.IsThirdEvening(state.Node.id) || LegacyPlayerCareer.IsCalendarEvening(state.Node.id);
            bool newDay = state.Node.action == "PracticeNextMorning" || state.Node.id == "calendar:day:transition";
            screen = Mount("next_day", newDay ? "Original Player Career Next Day" : "Original Player Career Next Time", root);
            // Standalone players require an Animator on the root sampled by both non-legacy clips.
            if (!screen.TryGetComponent<Animator>(out _))
                screen.AddComponent<Animator>();
            nextTime = Resources.Load<AnimationClip>(ResourcesPath + "calendar_time");
            dayPanel = screen.transform.Find("Day").gameObject;
            timePanel = screen.transform.Find("Time").gameObject;
            dayPanel.SetActive(newDay);
            timePanel.SetActive(false);
            if (newDay)
            {
                nextDay = Resources.Load<AnimationClip>(ResourcesPath + "calendar_day");
                BindCalendar(state.Date);
            }

            timePanel.transform.Find("Bg").GetComponent<Image>().color =
                newDay ? new Color32(40, 95, 108, 255) : evening ? new Color32(44, 38, 72, 255) : new Color32(108, 75, 40, 255);
            // The source strip uses a 20 px gap. Size localized labels before laying out both rules.
            var strip = (RectTransform)timePanel.transform.Find("Content");
            strip.anchoredPosition = new Vector2(newDay ? -15 : evening ? 800 : 334, 187);
            calendarSound = screen.AddComponent<AudioSource>();
            calendarSound.playOnAwake = false;
            calendarSound.volume = LegacyTitleSettingsView.EffectVolume;
            if (newDay)
                PlayCalendarCue("calendar_turn");
            var dateLabel = TextAt(timePanel.transform, "Content/Date");
            dateLabel.text = LegacyTitleGameSettings.Localize($"{state.Date.Month}月{state.Date.Day}日", LegacyTitleGameSettings.FormatShortDate(state.Date));
            TextAt(timePanel.transform, "Content/Text").text = state.FirstScrimTransition ?
                LegacyTitleGameSettings.Localize("自由时间", "Free time") : newDay ? LegacyTitleGameSettings.Localize("上午", "Morning") :
                evening ? LegacyTitleGameSettings.Localize("晚上", "Evening") : LegacyTitleGameSettings.Localize("中午", "Noon");
            timePanel.transform.Find("Bg/Moon").gameObject.SetActive(!newDay);
            timePanel.transform.Find("Bg/Sun").gameObject.SetActive(!evening);
            Tick(0f);
        }

        private void BindCalendar(DateTime day)
        {
            var calendar = dayPanel.transform.Find("Days");
            TextAt(dayPanel.transform, "Month").text = LegacyTitleGameSettings.Localize($"{day.Month}月", day.ToString("MMM", CultureInfo.InvariantCulture));
            const string weekdays = "日一二三四五六";
            for (int index = 0; index < calendar.childCount; index++)
            {
                var column = (RectTransform)calendar.Find($"DayItem{index}");
                DateTime date = day.AddDays(index - 4);
                column.anchoredPosition = new Vector2(200 * (index - 3), 0);
                TextAt(column, "Day").text = date.Day.ToString(CultureInfo.InvariantCulture);
                TextAt(column, "Week").text = LegacyTitleGameSettings.Localize($"周{weekdays[(int)date.DayOfWeek]}", date.ToString("ddd", CultureInfo.InvariantCulture));
                column.Find("Icon").gameObject.SetActive(false);
            }
        }

        internal void Tick(float delta)
        {
            if (screen == null)
                return;
            elapsed += delta;
            if (nextTime == null)
            {
                for (int index = 0; index < rows.Count; index++)
                    rows[index].Show(Mathf.Clamp01((elapsed - index * RevealInterval) / RevealDuration));
                return;
            }

            float dayDuration = nextDay != null ? nextDay.length : 0f;
            if (elapsed < dayDuration)
            {
                nextDay.SampleAnimation(screen, elapsed);
                return;
            }

            if (!timeStarted)
            {
                dayPanel.SetActive(false);
                timePanel.SetActive(true);
                LayoutTimeStrip();
                timeStarted = true;
                PlayCalendarCue("calendar_time_in");
            }
            float afterDay = elapsed - dayDuration;
            nextTime.SampleAnimation(screen, Mathf.Min(afterDay, nextTime.length));
            if (!timeOutPlayed && afterDay >= 1.5f)
            {
                timeOutPlayed = true;
                PlayCalendarCue("calendar_time_out");
            }
            if (!transitionComplete && afterDay >= nextTime.length)
            {
                transitionComplete = true;
                progress(career.ContinueThirdDayTransition);
            }
        }

        private void LayoutTimeStrip()
        {
            var strip = (RectTransform)timePanel.transform.Find("Content");
            float width = 0;
            foreach (RectTransform item in strip)
            {
                if (item.TryGetComponent<Text>(out var label))
                {
                    if (item.TryGetComponent<ContentSizeFitter>(out var fitter))
                        fitter.enabled = false;
                    item.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, Mathf.Ceil(label.preferredWidth));
                }
                item.anchoredPosition = new Vector2(width + item.pivot.x * item.rect.width, item.anchoredPosition.y);
                width += item.rect.width + 20;
            }
            strip.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, width - 20);
        }
        internal bool TryConfirm()
        {
            if (transitionComplete)
            {
                progress(career.ContinueThirdDayTransition);
                return true;
            }
            if (finish == null || !finish.gameObject.activeInHierarchy)
                return false;
            Confirm();
            return true;
        }

        internal void Hide()
        {
            if (screen != null)
            {
                screen.SetActive(false);
                Object.Destroy(screen);
            }
            screen = null;
            finish = null;
            nextDay = nextTime = null;
            dayPanel = timePanel = null;
            elapsed = 0f;
            transitionComplete = timeStarted = timeOutPlayed = false;
            calendarSound = null;
            rows.Clear();
        }

        private void Confirm() => progress(career.ConfirmPracticeResult);

        private void PlayCalendarCue(string cue)
        {
            if (Array.Exists(Object.FindObjectsByType<AudioListener>(FindObjectsSortMode.None), listener => listener.isActiveAndEnabled))
                calendarSound.PlayOneShot(Resources.Load<AudioClip>(ResourcesPath + cue));
        }

        private void BindPlayer(Transform player, int memberId)
        {
            var info = career.PracticeMember(memberId);
            int level = career.IsFollowUpMatch ? career.SettledMemberLevel(memberId) :
                memberId == 0 ? career.PlayerRole.level : info.level;
            TextAt(player, "Level").color = new Color32(255, 207, 57, 255);
            TextAt(player, "Level").text = $"Lv.{level}";
            player.Find("Icon").GetComponent<Image>().sprite = Resources.Load<Sprite>(info.portrait);

            BindExperience(player.Find("EXP"), level, career.AccumulatedExperience(memberId),
                career.PracticeExperienceReward(memberId));

            var heroes = player.Find("Hero");
            var specific = heroes.Find("Specific");
            heroes.gameObject.SetActive(memberId == 0 && career.PracticeUnderstandingReward > 0);
            heroes.Find("Common").gameObject.SetActive(false);
            if (!heroes.gameObject.activeSelf)
                return;
            specific.gameObject.SetActive(true);
            TextAt(specific, "Text").text = LegacyTitleGameSettings.Localize("英雄理解", "Hero knowledge");
            TextAt(specific, "Understand").text = $"+{career.PracticeUnderstandingReward}";
            var hero = LegacyPlayerCareer.Training.heroes.Single(item => item.id == career.PracticeRewardHero);
            TextAt(specific, "Hero/Name").text = hero.DisplayName;
            TextAt(specific, "Hero/UnderstandCount").text = career.HeroUnderstanding(hero.id).ToString(CultureInfo.InvariantCulture);
            specific.Find("Hero/Icon").GetComponent<Image>().sprite = Resources.Load<Sprite>(hero.portrait);
            specific.Find("Hero/Level").gameObject.SetActive(false);
            specific.Find("Hero/Select").gameObject.SetActive(false);
        }

        internal static void BindExperience(Transform experience, int level, float current, float reward)
        {
            float goal = LegacyPlayerCareer.ExperienceForLevel(level);
            var caption = TextAt(experience, "Text");
            caption.gameObject.SetActive(true);
            caption.enabled = true;
            caption.text = "EXP";
            TextAt(experience, "ExpText").text = $"+{Mathf.FloorToInt(reward)}";
            var baseBar = (RectTransform)experience.Find("ProgressBg/Base");
            var rewardBar = (RectTransform)experience.Find("ProgressBg/Add");
            float initial = Mathf.Clamp01(current / goal);
            baseBar.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, initial * ExperienceWidth);
            rewardBar.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal,
                (Mathf.Clamp01((current + reward) / goal) - initial) * ExperienceWidth);
            experience.Find("LevelUp").gameObject.SetActive(current + reward >= goal);
        }

        private GameObject Mount(string path, string name, Transform parent)
        {
            var item = Object.Instantiate(Resources.Load<GameObject>(ResourcesPath + path), parent, false);
            item.name = name;
            item.SetActive(true);
            item.transform.SetAsLastSibling();
            foreach (var label in item.GetComponentsInChildren<Text>(true))
                label.font = font;
            return item;
        }

        private static Text TextAt(Transform parent, string path) => parent.Find(path).GetComponent<Text>();

        private static void Place(RectTransform item, ref float y)
        {
            item.anchorMin = item.anchorMax = new Vector2(.5f, 1f);
            item.pivot = new Vector2(.5f, 1f);
            item.anchoredPosition = new Vector2(0, -y);
            y += item.sizeDelta.y;
        }

        private void Reveal(RectTransform item)
        {
            if (!item.TryGetComponent<CanvasGroup>(out var canvas))
                canvas = item.gameObject.AddComponent<CanvasGroup>();
            rows.Add(new ReceiptRow(canvas, (RectTransform)item.Find("Content")));
        }

        private readonly struct ReceiptRow
        {
            private readonly CanvasGroup group;
            private readonly RectTransform content;
            private readonly Vector2 original;

            internal ReceiptRow(CanvasGroup group, RectTransform content) =>
                (this.group, this.content, original) = (group, content, content.anchoredPosition);

            internal void Show(float fraction)
            {
                float ease = 1f - (1f - fraction) * (1f - fraction);
                group.alpha = ease;
                content.anchoredPosition = original + Vector2.left * (200f * (1f - ease));
            }
        }
    }
}
