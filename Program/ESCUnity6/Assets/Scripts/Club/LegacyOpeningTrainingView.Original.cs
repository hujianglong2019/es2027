using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using static ESportsClub.Club.LegacyOpeningBusinessView;
using static ESportsClub.Club.LegacyOpeningScheduleView;
using static ESportsClub.Club.LegacyTitleGameSettings;
using Member = ESportsClub.Club.LegacyOpeningLeague.LeagueMember;
using Object = UnityEngine.Object;

namespace ESportsClub.Club
{
    internal sealed partial class LegacyOpeningTrainingView
    {
        private RectTransform original, nativeBase, report, playerWindow, stopDialog;
        private Transform nativeTabs, nativeResearch, counters, baseTab, actionBar;
        private LegacyOpeningPlayerDetail profile;
        private LegacyOpeningMobaPickSelector profileHeroes;
        private LegacyOpeningMobaSkillGuide skillGuide;
        private LegacyOpeningMobaDraftBoard draftAssets;
        private Action updateProfile;
        private CanvasGroup nativeInputs;
        private Text profileName, noMembers;
        private Font nativeFont;
        private ScrollRect rosterScroll;
        private Dropdown periodMenu;
        private readonly List<RectTransform> trainingRows = new();
        private readonly RectTransform[] reportRows = new RectTransform[5];
        private static readonly Color FocusColor = new Color32(14, 72, 108, 96);

        private void CreateOriginal(Font font, Action close, Action openResearch, Action openReports,
            LegacyOpeningMobaDraftBoard assets, Action<Member, bool, bool> contract, Action<int> emotion)
        {
            nativeFont = font;
            draftAssets = assets;
            original = Rect("Original Training Layout", root, Vector2.zero, Vector2.one);
            nativeInputs = original.gameObject.AddComponent<CanvasGroup>();
            nativeBase = (RectTransform)LegacyOpeningCareerMenu.Instantiate("UI/Club/training_main",
                original, "Original Training", font).transform;
            var shell = (RectTransform)LegacyOpeningCareerMenu.Instantiate("UI/Club/business_publicity_shell",
                nativeBase, "Training Window", font).transform;
            shell.SetAsFirstSibling();
            shell.anchoredPosition = Vector2.zero;
            shell.gameObject.SetActive(true);
            shell.Find("Time").gameObject.SetActive(false);
            LegacyOpeningCareerMenu.Bind(shell, "Btn_Close", "Close Club Training", () => close());
            nativeTabs = shell.Find("TabsBg");
            baseTab = nativeTabs.Find("1 (0)");
            nativeResearch = LegacyOpeningCareerMenu.Bind(nativeTabs, "1 (1)", "Research", () => openResearch()).transform;
            counters = LegacyOpeningCareerMenu.Bind(nativeTabs, "1 (2)", "Training Skill Counters", ShowCounters).transform;
            nativeTabs.Find("1 (3)").gameObject.SetActive(false);
            nativeTabs.Find("1 (4)").gameObject.SetActive(false);
            baseTab.GetComponent<Button>().onClick.AddListener(() => SelectTrainee(memberIndex, true));
            var page = nativeBase.Find("TrainingBase");
            rosterScroll = page.Find("Scroll View").GetComponent<ScrollRect>();
            report = (RectTransform)page.Find("Report");
            periodMenu = report.Find("Dropdown").GetComponent<Dropdown>();
            periodMenu.onValueChanged.AddListener(_ => RefreshReport());
            var trendsScroll = report.Find("Scroll View").GetComponent<ScrollRect>();
            trendsScroll.content.anchoredPosition = Vector2.zero;
            trendsScroll.content.sizeDelta = new Vector2(0, 288);
            for (int i = 0; i < reportRows.Length; i++)
            {
                var row = Object.Instantiate((RectTransform)trendsScroll.transform.Find("Item"), trendsScroll.content, false);
                row.name = $"Reported Ability {i}";
                row.anchoredPosition = new Vector2(168, -29 - 57.5f * i);
                row.gameObject.SetActive(true);
                reportRows[i] = row;
            }

            noMembers = Label("No Trainees", page, font, "", 24, new Vector2(.04f, .4f),
                new Vector2(.6f, .72f), TextAnchor.MiddleCenter);
            actionBar = Rect("Training Tools", page, new Vector2(.665f, .004f), new Vector2(.98f, .054f));
            AddButton("Compare Training Plans", actionBar, font, "", Vector2.zero, new Vector2(.34f, 1), () => Compare(false));
            AddButton("Recent Training Results", actionBar, font, "", new Vector2(.355f, 0), new Vector2(.66f, 1), () => Compare(true));
            AddButton("Open Training Reports", actionBar, font, "", new Vector2(.675f, 0), Vector2.one, () => openReports());

            profile = LegacyOpeningFpsTacticManagerView.CreateProfile(original, out var window);
            playerWindow = (RectTransform)window.transform;
            playerWindow.name = "Training Sidebar";
            var profileScroll = (RectTransform)profile.GetComponentInParent<ScrollRect>(true).transform;
            profileScroll.anchoredPosition = new Vector2(232.5f, -460);
            profileScroll.sizeDelta = new Vector2(435, 803);
            LegacyOpeningCareerMenu.Bind(playerWindow, "Btn_Close", "Close Training Sidebar",
                () => playerWindow.gameObject.SetActive(false)).transform.SetAsLastSibling();
            profileName = playerWindow.Find("Title/Text").GetComponent<Text>();
            profileName.name = "Training Member Name";
            updateProfile = BindCaptions(window);
            profile.BindListing(player => contract(player, true, false));
            profile.BindRenewal(player => contract(player, false, false));
            profile.BindTermination(player => contract(player, false, true));
            profile.BindEmotion(emotion);
            var more = profile.GetComponentInChildren<LegacyOpeningHeroPool>(true).transform.Find("DetailBtn").GetComponent<Button>();
            more.interactable = true;
            more.onClick.AddListener(InspectTraineeHeroes);
            CreateStopDialog();
            original.gameObject.SetActive(false);
        }

        private void InspectTraineeHeroes()
        {
            if (league.GameType != LegacyOpeningConfig.Game.MOBA || memberIndex >= members.Length)
                return;
            if (profileHeroes == null)
            {
                profileHeroes = Object.Instantiate(Resources.Load<LegacyOpeningMobaPickSelector>("UI/Club/moba_pick_preferences"), root, false);
                profileHeroes.name = "Training Sidebar Heroes";
                profileHeroes.GetComponent<Image>().raycastTarget = true;
                profileHeroes.Closed += () => nativeInputs.interactable = nativeInputs.blocksRaycasts = true;
            }
            nativeInputs.interactable = nativeInputs.blocksRaycasts = false;
            profileHeroes.transform.SetAsLastSibling();
            profileHeroes.InspectPool(league, members[memberIndex]);
        }

        private void ShowCounters()
        {
            if (skillGuide == null)
            {
                skillGuide = Object.Instantiate(Resources.Load<LegacyOpeningMobaSkillGuide>("UI/Club/moba_skill_guide"), original, false);
                skillGuide.Bind(league.DevelopmentRules,
                    (hero, id, level) => draftAssets.ShowGuideHero(league, hero, id, level),
                    () => { skillGuide.gameObject.SetActive(false); nativeBase.gameObject.SetActive(true); });
            }
            nativeBase.gameObject.SetActive(false);
            skillGuide.transform.SetAsLastSibling();
            skillGuide.Show();
        }

        private void Compare(bool results, int resultIndex = 0)
        {
            original.gameObject.SetActive(false);
            root.GetComponent<Image>().color = new Color(.025f, .04f, .07f, .89f);
            trainingControls.gameObject.SetActive(true);
            ShowHistory(results, resultIndex);
        }

        private void ShowOriginal()
        {
            trainingControls.gameObject.SetActive(false);
            root.GetComponent<Image>().color = Color.clear;
            original.gameObject.SetActive(true);
            nativeBase.gameObject.SetActive(true);
            if (skillGuide != null)
                skillGuide.gameObject.SetActive(false);
            if (planWindow != null)
                planWindow.gameObject.SetActive(false);
            stopDialog.gameObject.SetActive(false);
            nativeInputs.interactable = nativeInputs.blocksRaycasts = true;
            bool fps = league.GameType == LegacyOpeningConfig.Game.FPS;
            counters.gameObject.SetActive(!fps);
            nativeResearch.name = research.name;
            CopyText(nativeBase, "Training Window/Title/Text", Localize("训练", "Training"), false);
            CopyText(baseTab, "Text", Localize("基础训练", "Basic training"));
            CopyText(nativeResearch, "Text", research.GetComponentInChildren<Text>(true).text);
            CopyText(counters, "Text", Localize("技巧克制", "Skill counters"));
            AlignBusinessTab(nativeTabs, "1 (0)");
            var tip = CopyText(nativeBase, "TrainingBase/tips", CoachingTip);
            tip.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, 675);
            tip.rectTransform.anchoredPosition = new Vector2(-187, -386.5f);
            CopyText(report, "title", Localize("训练报告", "Training report"));
            periodMenu.ClearOptions();
            periodMenu.AddOptions(new List<string> { Localize("上周", "Last week"), Localize("上月", "Last month"), Localize("上年", "Last year") });
            periodMenu.SetValueWithoutNotify(0);
            periodMenu.RefreshShownValue();
            SetValue(actionBar.GetChild(0).GetComponentInChildren<Text>(), Localize("计划对比", "Compare"));
            SetValue(actionBar.GetChild(1).GetComponentInChildren<Text>(), Localize("近期结果", "Results"));
            SetValue(actionBar.GetChild(2).GetComponentInChildren<Text>(), Localize("队务邮箱", "Team mail"));
            noMembers.text = Localize("当前没有可安排训练的选手", "No players available");
            updateProfile();
            RefreshRoster(true);
        }

        private static string CoachingTip => Localize("一个教练同时进行的训练项目越多，单个项目的效果会越差",
            "The more players a coach trains at once, the less each player benefits.");

        private void RefreshRoster(bool focus = false)
        {
            members = league.AllPlayerMembers.ToArray();
            var content = rosterScroll.content;
            while (trainingRows.Count < members.Length)
            {
                int index = trainingRows.Count;
                var item = Object.Instantiate((RectTransform)content.Find("Item"), content, false);
                item.name = $"Training Row {index}";
                item.Find("Button").SetAsFirstSibling();
                foreach (var graphic in item.GetComponentsInChildren<Graphic>(true))
                    graphic.raycastTarget = false;
                trainingRows.Add(item);
                foreach (var button in item.GetComponentsInChildren<Button>(true))
                    button.enabled = false;
                BindAction(item.Find("Button"), "Inspect Trainee " + index, () => SelectTrainee(index, false));
                BindAction(item.Find("okBtn"), "Add Training Plan " + index, () => OpenPlan(index));
                BindAction(item.Find("cancelBtn"), "End Training Plan " + index, () => ConfirmEnd(index));
            }
            for (int i = 0; i < trainingRows.Count; i++)
            {
                var row = trainingRows[i];
                row.gameObject.SetActive(i < members.Length);
                if (i < members.Length)
                    DrawTrainee(row, i);
            }
            noMembers.gameObject.SetActive(members.Length == 0);
            report.gameObject.SetActive(members.Length > 0);
            actionBar.GetChild(1).GetComponent<Button>().interactable = members.Length > 0;
            if (members.Length > 0)
                SelectTrainee(Math.Clamp(memberIndex, 0, members.Length - 1), focus);
            else
                playerWindow.gameObject.SetActive(false);
        }

        private void SelectTrainee(int index, bool focus)
        {
            if (index < 0 || index >= members.Length)
                return;
            memberIndex = index;
            memberPage = index / memberRows.Length;
            SelectedLetter = null;
            for (int i = 0; i < members.Length; i++)
                trainingRows[i].Find("Inspect Trainee " + i).GetComponent<Image>().color = i == index ? FocusColor : Color.clear;
            if (focus)
            {
                LayoutRebuilder.ForceRebuildLayoutImmediate(rosterScroll.content);
                rosterScroll.StopMovement();
                float height = rosterScroll.content.rect.height - rosterScroll.viewport.rect.height;
                rosterScroll.verticalNormalizedPosition = height <= 0 ? 1 : 1 - Mathf.Clamp01(-trainingRows[index].anchoredPosition.y / height);
                if (index == 0)
                    rosterScroll.verticalNormalizedPosition = 1;
            }
            playerWindow.gameObject.SetActive(true);
            var player = members[index];
            SetValue(profileName, Name(player));
            profile.SetVisible(true);
            profile.SetClubAndLeague(league.PlayerClub, league.GetDomesticLeagueName(league.GetEnrolledLeagueId(day)),
                league.IdentityEditConfig.Colors);
            profile.Show(player, league, LegacyOpeningCoachView.TrainingPositionName, day);
            profile.ShowOverview();
            RefreshReport();
        }

        private void RefreshReport()
        {
            if (members == null || memberIndex >= members.Length || periodMenu.value < 0)
                return;
            var member = members[memberIndex];
            var baseline = league.Training.BenchmarkFor(member, periodMenu.value);
            var names = AbilityNames(league);
            for (int i = 0; i < reportRows.Length; i++)
            {
                var row = reportRows[i];
                float before = baseline.values[i], delta = member.Draft.Abilities[i] - before;
                CopyText(row, "name", names[i]);
                CopyText(row, "Slider/num", before.ToString("0.00"));
                var change = CopyText(row, "Slider/add", delta.ToString("+0.00;-0.00;0.00"));
                change.color = delta > 0 ? new Color32(166, 240, 101, 255) :
                    delta < 0 ? new Color32(253, 110, 110, 255) : new Color32(224, 229, 238, 255);
                ((RectTransform)row.Find("Slider/Slider (1)")).SetSizeWithCurrentAnchors(
                    RectTransform.Axis.Horizontal, 245.6f * Mathf.Clamp01(before / 100f));
            }
        }

        private void DrawTrainee(Transform row, int index)
        {
            var member = members[index];
            var course = league.Training.GetActive(member.Id);
            bool training = course != null;
            var player = row.Find("Player");
            var coach = row.Find("Coach");
            var instructor = course?.WithCoach == true ? league.TrainingCoach(course.CoachId) : null;
            CopyText(player, "player", Localize("选手", "Player"));
            CopyText(player, "training", training ? LegacyOpeningCoachView.TrainingPlanName(course.Definition)
                : Localize("训练计划", "Training plan"));
            DrawPerson(player.Find("person"), member);
            player.Find("trainIcon (1)").gameObject.SetActive(!training);
            var icon = player.Find("trainIcon").GetComponent<Image>();
            icon.gameObject.SetActive(training);
            if (training)
                icon.sprite = LegacyOpeningPlayerCardArt.TrainingIcon(course.Definition.Icon);
            player.Find("expBar").gameObject.SetActive(!training);
            player.Find("enduranceBar").gameObject.SetActive(!training);
            var slider = player.Find("slider");
            slider.gameObject.SetActive(training);
            if (training)
            {
                int left = Math.Max(0, (course.EndsOn - day).Days);
                float completed = Mathf.Clamp01(1 - (float)left / course.Definition.Days);
                ((RectTransform)slider.Find("sVlue")).SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, 360.55f * completed);
                CopyText(slider, "Text", Duration(left));
            }
            else
                DrawResources(player, member, 0, 0);

            var add = row.Find("Add Training Plan " + index).GetComponent<Button>();
            var cancel = row.Find("End Training Plan " + index).GetComponent<Button>();
            add.gameObject.SetActive(!training);
            cancel.gameObject.SetActive(training);
            add.interactable = member.Draft.GetOverallAbility() < member.Draft.Potential;
            CopyText(add.transform, "Text", add.interactable ? Localize("添加训练计划", "Add training plan")
                : Localize("已达到当前潜力", "At potential cap"));
            CopyText(cancel.transform, "Text", Localize("取消训练计划", "Cancel training plan"));
            CopyText(coach, "training", Localize("教练", "Coach"));
            CopyText(coach, "effect", Localize("训练效果", "Training effect"));
            var item = coach.Find("Item");
            item.Find("Head (1)").gameObject.SetActive(instructor == null);
            item.Find("Head").gameObject.SetActive(instructor != null);
            item.Find("name").gameObject.SetActive(instructor != null);
            item.Find("energy/value").gameObject.SetActive(instructor != null);
            if (instructor != null)
                DrawCoach(item, instructor, league.Training.CoachBonus(member, instructor.Id));
        }

        private static void DrawCoach(Transform item, LegacyOpeningStaff instructor, float bonus)
        {
            item.Find("Head").GetComponent<Image>().sprite = LegacyRosterPortraits.ResolveStaff(instructor.Portrait);
            CopyText(item, "name", instructor.Name);
            DrawSegments(item.Find("energy/value"), bonus / .3f);
        }

        private static void DrawSegments(Transform value, float fraction)
        {
            float amount = Mathf.Clamp01(fraction) * 5;
            int part = Mathf.Min(4, Mathf.FloorToInt(amount));
            var segment = (RectTransform)value.GetChild(part);
            var mask = (RectTransform)value.Find("valuemask");
            mask.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal,
                segment.anchoredPosition.x + segment.sizeDelta.x * (amount - part));
        }

        private void DrawPerson(Transform person, Member member)
        {
            var identity = member.Draft.PlayerIdentity;
            LegacyOpeningFpsTacticManagerView.BindPortrait(person.Find("Head"), member);
            CopyText(person, "id", "");
            CopyText(person, "id/nickName", Name(member));
            if (person.Find("age") != null)
            {
                CopyText(person, "age", "");
                CopyText(person, "age/age", (day.Year - identity.BirthDate.Year).ToString());
                CopyText(person, "nation", "");
                LegacyRosterPortraits.ShowNationFlag(person.Find("nation/img_nation").GetComponent<Image>(), identity.Nation);
            }
            Positions(person.Find("Position"), member.Draft.Positions);
        }

        private static void Positions(Transform label, IReadOnlyList<string> positions)
        {
            SetValue(label.GetComponent<Text>(), "");
            for (int j = 0; j < 3; j++)
            {
                var item = label.Find("Position/Position" + (j + 1));
                item.gameObject.SetActive(j < positions.Count);
                if (j < positions.Count)
                    CopyText(item, "Text", LegacyOpeningCoachView.TrainingPositionName(positions[j]));
            }
        }

        private static void DrawResources(Transform card, Member player, int xpCost, int staminaCost)
        {
            CopyText(card, "expBar", "EXP");
            DrawResource(card.Find("expBar/UISizeBar"), player.Experience, player.Draft.Growth.ExperienceMax, xpCost);
            DrawResource(card.Find("enduranceBar/UISizeBar"), player.Draft.Endurance, player.Draft.Growth.Endurance, staminaCost);
        }

        private static void DrawResource(Transform bar, float current, int capacity, int cost)
        {
            var grid = bar.Find("UIbarFront").GetComponent<GridLayoutGroup>();
            var front = grid.transform;
            var back = bar.Find("UIbarBG");
            var template = bar.Find("frontItem").GetComponent<Image>();
            Color normal = bar.parent.name == "expBar" ? template.color :
                current <= 3 ? new Color(.95f, .26f, .26f) :
                current <= 8 ? new Color(1f, .81f, .22f) : new Color(.65f, .94f, .39f);
            ResizeCells(back, bar.Find("bgItem"), capacity);
            int visible = Mathf.CeilToInt(current);
            ResizeCells(front, template.transform, visible);
            for (int i = 0; i < visible; i++)
                front.GetChild(i).GetComponent<Image>().color = i < current - cost ? normal : new Color32(219, 62, 62, 255);
            float width = Mathf.Floor(current) * (grid.cellSize.x + grid.spacing.x) + (current % 1f) * grid.cellSize.x;
            ((RectTransform)front).SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, width);
        }

        private static void ResizeCells(Transform group, Transform template, int count)
        {
            while (group.childCount < count)
                Object.Instantiate(template, group, false);
            for (int i = 0; i < group.childCount; i++)
                group.GetChild(i).gameObject.SetActive(i < count);
        }

        private void CreateStopDialog()
        {
            stopDialog = ColorPanel("Training Cancellation", original, new Color(0, 0, 0, .6f), 0, 0, 1, 1);
            var box = ColorPanel("Confirm End", stopDialog, PanelColor, .3f, .365f, .7f, .635f);
            Label("No Refund", box, nativeFont, "", 24, new Vector2(.06f, .38f), new Vector2(.94f, .95f), TextAnchor.MiddleCenter);
            AddButton("Keep Current Training", box, nativeFont, "", new Vector2(.07f, .1f), new Vector2(.46f, .33f),
                () => stopDialog.gameObject.SetActive(false));
            AddButton("Stop Current Training", box, nativeFont, "", new Vector2(.54f, .1f), new Vector2(.93f, .33f), () =>
            {
                if (!stopDialog.gameObject.activeInHierarchy)
                    return;
                stopDialog.gameObject.SetActive(false);
                if (league.Training.TryStop(members[memberIndex].Id, day))
                    changed();
                RefreshRoster();
            });
        }

        private void ConfirmEnd(int index)
        {
            if (league.Training.GetActive(members[index].Id) == null)
                return;
            SelectTrainee(index, false);
            var box = stopDialog.GetChild(0);
            CopyText(box, "No Refund", Name(members[index]) + "\n" + Localize(
                "停止后保留已有成长，不退还体力和经验，也不结算训练房加成。",
                "Keep gains so far. No stamina or XP refund and no training room bonus."));
            SetValue(box.GetChild(1).GetComponentInChildren<Text>(true), Localize("继续训练", "Keep training"));
            SetValue(box.GetChild(2).GetComponentInChildren<Text>(true), Localize("确认停止", "Stop training"));
            stopDialog.SetAsLastSibling();
            stopDialog.gameObject.SetActive(true);
        }

        private static Button BindAction(Transform target, string name, Action press)
        {
            var button = target.GetComponent<Button>();
            button.enabled = button.interactable = true;
            button.name = name;
            var hit = button.GetComponent<Image>();
            if (!hit.enabled)
            {
                hit.color = Color.clear;
                hit.enabled = true;
            }
            hit.raycastTarget = true;
            button.onClick.RemoveAllListeners();
            button.onClick.AddListener(() =>
            {
                LegacyTitleSettingsView.PlayClick();
                press();
            });
            return button;
        }

        private static Text CopyText(Transform parent, string path, string text, bool fit = true)
        {
            var result = parent.Find(path).GetComponent<Text>();
            SetValue(result, text, fit);
            return result;
        }

        private static void SetValue(Text label, string text, bool fit = true)
        {
            label.supportRichText = false;
            label.text = text;
            if (!fit)
                return;
            label.resizeTextForBestFit = true;
            label.resizeTextMinSize = Math.Min(12, label.fontSize);
            label.resizeTextMaxSize = label.fontSize;
        }
    }
}
