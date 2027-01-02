using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using static ESportsClub.Club.LegacyOpeningBusinessView;
using static ESportsClub.Club.LegacyOpeningScheduleView;
using Object = UnityEngine.Object;

namespace ESportsClub.Club
{
    internal sealed partial class LegacyPlayerCareerView
    {
        private readonly Action refreshCaptions;
        private static string[] Positions => LegacyMobaEnglish.LaneNames(ChinesePositions);
        private static readonly string[] ChinesePositions = { "上单", "打野", "中单", "射手", "辅助" };
        private static readonly string[] EnglishAbilities = { "Solo kills", "Teamfights", "Farming", "Awareness", "Judgment" };
        private static string[] Abilities => LegacyTitleGameSettings.English ? EnglishAbilities : ChineseAbilities;
        private static readonly string[] ChineseAbilities = { "单杀", "团战", "发育", "意识", "判断" };
        private readonly string directory;
        private readonly Font font;
        private readonly Func<bool> unlocked;
        private readonly Action returnToMenu;
        private readonly RectTransform root, chapter, story, playerForm, teamForm;
        private readonly Button selectChapter, resume, openSaves, advance, createPlayer, createTeam;
        private readonly Button eveningCoachButton;
        private readonly Button noonRoomButton, freeTimeButton, socialButton, chaptersButton;
        private readonly Button[] choices;
        private readonly Text notice, date, speaker, dialogue, profile, advanceCaption;
        private readonly Text[] abilityLabels;
        private readonly Text chapterWarning;
        private readonly InputField playerName, playerId, teamName;
        private readonly Dropdown playerPosition;
        private readonly LegacyPlayerCareerRadar radar;
        private readonly Image selectedLogo;
        private readonly Image[] logoImages;
        private readonly Button[] teamLogos;
        private readonly Dictionary<string, Sprite> logos;
        private LegacyPlayerCareerTitleSaves chapterSaves;
        private IReadOnlyList<LegacyPlayerCareerStore.Entry> entries;
        private LegacyPlayerCareerStore.Entry resumeEntry;
        private string pendingLadderSlot;
        private LegacyPlayerCareer career;
        private LegacyPlayerCareerTrainingView training;
        private LegacyPlayerCareerPracticeView practice;
        private LegacyPlayerCareerDraftView draft;
        private LegacyPlayerCareerPreparationView preparation;
        private LegacyPlayerCareerSettlementView settlement;
        private LegacyPlayerCareerRoomView bedroom;
        private LegacyPlayerCareerFreeTimeView freeTime;
        private LegacyPlayerCareerSocialView social;
        private LegacyPlayerCareerEveningLadderView eveningLadder;
        private LegacyPlayerCareerEveningOpponentView eveningOpponents;
        private LegacyPlayerCareerCoachView eveningCoach;
        private bool coachFromFreeTime;
        private LegacyPlayerCareerCoachRosterView coachRoster;
        private LegacyPlayerCareerResearchView research;
        private LegacyPlayerCareerQualifierView qualifierStory;
        private LegacyPlayerCareerQualifierPointView qualifierPoints;
        private Action<Action> loadProfile;
        private Action showTitle, refreshStorySaves;
        private int logoIndex;

        internal LegacyPlayerCareerView(Transform parent, Font font, string directory, Func<bool> unlocked, Action returnToMenu)
        {
            this.directory = directory;
            this.font = font;
            this.unlocked = unlocked;
            this.returnToMenu = returnToMenu;
            root = Rect("Standalone Player Career", parent, Vector2.zero, Vector2.one);
            root.gameObject.AddComponent<LegacyPlayerCareerInterfaceAudio>();
            root.gameObject.AddComponent<Image>().color = new Color(0.045f, 0.065f, 0.10f);
            logos = LegacyPlayerCareer.Original.logoNames.ToDictionary(key => key,
                key => Resources.Load<Sprite>("PlayerCareer/" + key));

            chapter = Load("chapter", root);
            var first = chapter.Find("Chapter1");
            selectChapter = first.Find("BtnSelect").GetComponent<Button>();
            selectChapter.gameObject.name = "Select Player Career Chapter 1";
            first.Find("BtnBuyAndInstall").gameObject.SetActive(false);
            first.Find("Lock").gameObject.SetActive(false);
            first.Find("TBC").gameObject.SetActive(false);
            selectChapter.GetComponentInChildren<Text>(true).text = "选择";
            selectChapter.onClick.AddListener(StartChapter);
            chapterWarning = selectChapter.transform.Find("Warning").GetComponent<Text>();
            chapterWarning.text = "请先在经理模式中存档或完成一场比赛，即可解锁故事模式。";
            chapterWarning.resizeTextMinSize = 16;
            chapterWarning.resizeTextMaxSize = 22;
            chapterWarning.resizeTextForBestFit = true;
            for (int index = 2; index <= 3; index++)
            {
                var later = chapter.Find("Chapter" + index);
                later.Find("Title").GetComponent<Text>().text = index == 2 ? "故事模式-第二章" : "故事模式-第三章";
                var description = later.Find("Desc").GetComponent<Text>();
                description.text = index == 2
                    ? "从地区级赛事突围而出，获得全国赛的参赛资格！"
                    : "成为全国赛的一匹黑马，一路闯进全国赛决赛！";
                description.gameObject.SetActive(true);
                later.Find("BtnSelect").gameObject.SetActive(false);
                later.Find("BtnBuyAndInstall").gameObject.SetActive(false);
                later.Find("Lock").gameObject.SetActive(true);
                later.Find("TBC").gameObject.SetActive(true);
            }
            var chapterBack = chapter.Find("BtnBack").GetComponent<Button>();
            chapterBack.gameObject.name = "Return from Player Career";
            chapterBack.onClick.AddListener(() => { Hide(); returnToMenu(); });
            resume = SlotButton("Continue Player Career", "继续选手生涯", -406, () => OpenSlot(resumeEntry));
            openSaves = SlotButton("Open Player Career Saves", "读取选手存档", 406, ShowSlots);

            story = Rect("Player Career Story", root, Vector2.zero, Vector2.one);
            summary = Rect("Career Story Summary", story, Vector2.zero, Vector2.one);
            date = Label("Player Career Date", summary, font, "", 28, new Vector2(.08f, .85f), new Vector2(.52f, .92f), TextAnchor.MiddleLeft);
            profile = Label("Player Career Profile", summary, font, "", 23, new Vector2(.08f, .46f), new Vector2(.92f, .82f), TextAnchor.UpperLeft);
            var paper = Rect("Player Career Dialogue", summary, new Vector2(.08f, .09f), new Vector2(.92f, .44f));
            var image = paper.gameObject.AddComponent<Image>();
            image.sprite = Resources.Load<Sprite>("PlayerCareer/bg_11");
            speaker = Label("Player Career Speaker", paper, font, "", 26, new Vector2(.049f, .72f), new Vector2(.88f, .93f), TextAnchor.MiddleLeft);
            dialogue = Label("Player Career Line", paper, font, "", 28, new Vector2(.13f, .32f), new Vector2(.941f, .75f), TextAnchor.MiddleLeft);
            speaker.color = dialogue.color = new Color(.11f, .10f, .08f);
            speaker.supportRichText = dialogue.supportRichText = profile.supportRichText = false;
            advance = AddButton("Advance Player Career Story", paper, font, LegacyTitleGameSettings.Localize("继续", "Continue"), new Vector2(.74f, .064f), new Vector2(.92f, .28f),
                () => Progress(() => career.Advance()));
            advanceCaption = advance.GetComponentInChildren<Text>();
            eveningCoachButton = AddButton("Open Player Career Evening Coach", paper, font, LegacyTitleGameSettings.Localize("前往战队基地", "Go to team base"),
                new Vector2(.15f, .064f), new Vector2(.42f, .28f), OpenEveningCoach);
            noonRoomButton = AddButton("Open Player Career Noon Bedroom", paper, font, "选手宿舍",
                new Vector2(.15f, .064f), new Vector2(.42f, .28f), () => FreeTimeView.ShowDorm(career));
            freeTimeButton = AddButton("Open Player Career Free Time", paper, font, "外出",
                new Vector2(.44f, .064f), new Vector2(.63f, .28f), OpenFreeTime);
            choices = new[] { AddChoice(0, .05f, .49f), AddChoice(1, .51f, .95f) };
            socialButton = AddButton("Open Player Career Social", summary, font, "社交", new Vector2(.67f, .86f),
                new Vector2(.79f, .92f), () =>
                {
                    social ??= new LegacyPlayerCareerSocialView(root, font);
                    social.BindStory(story);
                    social.Show(career, schedule != null && schedule.gameObject.activeInHierarchy
                        ? freeTime.ScheduleArtwork : null);
                });
            chaptersButton = AddButton("Return to Player Career Chapters", summary, font, "主菜单", new Vector2(.82f, .86f), new Vector2(.92f, .92f), Show);

            playerForm = Load("register_player", root);
            var playerInputs = playerForm.GetComponentsInChildren<InputField>(true);
            (playerName, playerId) = (playerInputs[0], playerInputs[1]);
            playerName.gameObject.name = "Player Career Name";
            playerId.gameObject.name = "Player Career ID";
            playerForm.Find("Image/Title_id").GetComponent<Text>().text = "选手ID";
            playerForm.Find("Image/NameError").gameObject.SetActive(false);
            playerPosition = playerForm.Find("Image/Dropdown").GetComponent<Dropdown>();
            playerPosition.gameObject.name = "Player Career Position";
            abilityLabels = Enumerable.Range(1, 5).Select(index =>
                playerForm.Find($"Image/AbilityBg/Ability/txt_abilityName{index}").GetComponent<Text>()).ToArray();
            radar = playerForm.Find("Image/AbilityBg/Ability/abilityValue").GetComponent<LegacyPlayerCareerRadar>();
            createPlayer = playerForm.Find("Image/BtnConfirm").GetComponent<Button>();
            createPlayer.gameObject.name = "Create Player Career Player";
            LegacyPlayerCareerInterfaceAudio.Bind(createPlayer);
            createPlayer.onClick.AddListener(() => Progress(() => career.CreatePlayer(playerName.text, playerId.text, playerPosition.value)));
            playerName.onValueChanged.AddListener(_ => ValidatePlayer());
            playerId.onValueChanged.AddListener(_ => ValidatePlayer());
            playerPosition.onValueChanged.AddListener(ShowAbility);

            teamForm = Load("register_team", root);
            teamForm.Find("Image/NameError").gameObject.SetActive(false);
            teamName = teamForm.GetComponentInChildren<InputField>(true);
            teamName.gameObject.name = "Player Career Team Name";
            selectedLogo = teamForm.Find("Image/Image_logo/Image").GetComponent<Image>();
            var logoList = teamForm.Find("Image/Logos");
            if (logoList.TryGetComponent<GridLayoutGroup>(out var layout))
                layout.enabled = false;
            var template = (RectTransform)logoList.Find("Item");
            template.gameObject.SetActive(false);
            teamLogos = new Button[LegacyPlayerCareer.Original.logoNames.Length];
            logoImages = new Image[teamLogos.Length];
            for (int index = 0; index < teamLogos.Length; index++)
            {
                int selected = index;
                var item = Object.Instantiate(template, logoList, false);
                item.anchorMin = item.anchorMax = new Vector2(0f, .5f);
                item.anchoredPosition = new Vector2((index + .5f) * (((RectTransform)logoList).sizeDelta.x / teamLogos.Length), 0f);
                item.name = "Select Player Career Team Logo " + index;
                item.Find("Image").GetComponent<Image>().sprite = logos[LegacyPlayerCareer.Original.logoNames[index]];
                logoImages[index] = item.Find("select").GetComponent<Image>();
                teamLogos[index] = item.GetComponent<Button>();
                LegacyPlayerCareerInterfaceAudio.Bind(teamLogos[index]);
                teamLogos[index].onClick.AddListener(() => SelectLogo(selected));
                item.gameObject.SetActive(true);
            }
            createTeam = teamForm.Find("Image/BtnConfirm").GetComponent<Button>();
            createTeam.gameObject.name = "Create Player Career Team";
            LegacyPlayerCareerInterfaceAudio.Bind(createTeam);
            createTeam.onClick.AddListener(() => Progress(() => career.CreateTeam(teamName.text, LegacyPlayerCareer.Original.logoNames[logoIndex])));
            teamName.onValueChanged.AddListener(_ => ValidateTeam());

            notice = Label("Player Career Notice", root, font, "", 20, new Vector2(.08f, .021f), new Vector2(.94f, .068f), TextAnchor.MiddleLeft);
            refreshCaptions = LegacyTitleGameSettings.BindCaptions(root.gameObject);
            Hide();

            Button SlotButton(string name, string title, float x, Action click)
            {
                var button = Object.Instantiate(selectChapter, chapter, false);
                button.name = name;
                button.transform.Find("Warning").gameObject.SetActive(false);
                var rect = (RectTransform)button.transform;
                rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.one * .5f;
                rect.anchoredPosition = new Vector2(x, -485);
                var label = button.transform.Find("Text").GetComponent<Text>();
                label.text = title;
                label.resizeTextMinSize = 16;
                label.resizeTextMaxSize = 26;
                label.resizeTextForBestFit = true;
                button.onClick = new Button.ButtonClickedEvent();
                button.onClick.AddListener(() =>
                {
                    LegacyTitleSettingsView.PlayClick();
                    click();
                });
                return button;
            }
            Button AddChoice(int index, float min, float max) => AddButton("Player Career Dialogue Choice " + index,
                paper, font, "", new Vector2(min, .065f), new Vector2(max, .28f), () => Progress(() => career.Advance(index)));
        }

        internal void Show() => ShowCareerMenu(null);

        private void ShowCareerMenu(string ladderSlot)
        {
            pendingLadderSlot = ladderSlot;
            refreshCaptions();
            playerPosition.ClearOptions();
            playerPosition.AddOptions(Positions.ToList());
            career = null;
            root.SetAsLastSibling();
            root.gameObject.SetActive(true);
            SetPanel(chapter);
            notice.text = "";
            RefreshCareerEntries(ladderSlot);
            bool allowed = unlocked();
            selectChapter.gameObject.SetActive(true);
            selectChapter.interactable = allowed;
            chapterWarning.gameObject.SetActive(!allowed);
            resume.gameObject.SetActive(resumeEntry != null);
            resume.interactable = resumeEntry != null;
            if (resumeEntry?.Checkpoint is { } checkpoint && checkpoint.ladder.attempt.hero != 0)
                resume.GetComponentInChildren<Text>(true).text = LegacyTitleGameSettings.Localize("继续 · ", "Continue · ") +
                    LadderStage(checkpoint);
            else if (ladderSlot != null && resumeEntry == null && notice.text.Length == 0)
                notice.text = LegacyTitleGameSettings.Localize("无法读取刚才的天梯存档。", "Could not read the previous ladder save.");
            openSaves.gameObject.SetActive(entries.Count != 0);
            openSaves.interactable = entries.Count != 0;
        }

        private void RefreshCareerEntries(string ladderSlot)
        {
            try
            {
                entries = LegacyPlayerCareerStore.Discover(directory);
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException)
            {
                entries = Array.Empty<LegacyPlayerCareerStore.Entry>();
                notice.text = LegacyTitleGameSettings.Localize("无法读取选手生涯存档。", "Could not read the career saves.");
            }
            // A saved offer or receipt can be older than another slot. Do not rewrite it to change the sort order.
            resumeEntry = entries.FirstOrDefault(entry => entry.Checkpoint.HasValue &&
                (ladderSlot == null || entry.Store.FileName == ladderSlot));
        }

        internal static string LadderStage(LegacyPlayerCareer.Checkpoint save) =>
            save.ladder.result.hero != 0 ? LegacyTitleGameSettings.Localize("天梯待结算", "Ladder results") :
            save.ladder.attempt.control == LegacyPlayerCareer.LadderControl.None
                ? LegacyTitleGameSettings.Localize("天梯待选指挥", "Ladder controls")
                : LegacyTitleGameSettings.Localize("天梯对战中", "Ladder battle");

        internal void Hide()
        {
            ClosePracticeMatch();
            chapterSaves?.Hide();
            titleSaves?.Hide();
            root.gameObject.SetActive(false);
        }

        internal void ConfirmPreparationFromKeyboard()
        {
            if (playerForm.gameObject.activeInHierarchy || teamForm.gameObject.activeInHierarchy)
            {
                // Let the IME and the position list consume Return before submitting the form.
                if (!string.IsNullOrEmpty(Input.compositionString) || playerPosition.transform.Find("Dropdown List") != null)
                    return;
                var confirm = playerForm.gameObject.activeInHierarchy ? createPlayer : createTeam;
                if (confirm.isActiveAndEnabled && confirm.IsInteractable())
                    confirm.onClick.Invoke();
                return;
            }
            if (practiceSpectator?.TryConfirm() == true || practice?.TryConfirm() == true)
                return;
            if (draft?.TryConfirm() != true && qualifierPoints?.TryConfirm() != true && qualifierStory?.TryConfirm() != true &&
                research?.TryConfirm() != true && eveningLadder?.TryConfirm() != true &&
                eveningOpponents?.TryConfirm() != true && eveningCoach?.TryConfirm() != true &&
                settlement?.TryConfirm() != true &&
                bedroom?.TryConfirm() != true && training?.TryConfirm() != true)
                preparation?.ConfirmFromKeyboard();
        }

        internal void BindTitle(Action<Action> loading, Action title, Action refreshSaves = null)
        {
            loadProfile = loading;
            showTitle = title;
            refreshStorySaves = refreshSaves;
        }

        private void StartChapter()
        {
            if (unlocked())
                RestartChapter();
        }

        // The chapter picker checks CareerUnlock. RestartGame is already inside a story.
        private void RestartChapter()
        {
            WithProfileLoading(() =>
            {
                career = new LegacyPlayerCareer(LegacyPlayerCareerStore.New(directory));
                RenderStory();
            });
        }

        private void ShowSlots()
        {
            chapterSaves ??= new LegacyPlayerCareerTitleSaves(root, font);
            chapter.gameObject.SetActive(false);
            // Browsing saves can change the list. Keep the ladder return target until a fresh menu opens.
            chapterSaves.Show(entries, OpenSlot, () => ShowCareerMenu(pendingLadderSlot));
        }

        private void OpenSlot(LegacyPlayerCareerStore.Entry entry)
        {
            if (entry?.Checkpoint == null)
                return;
            WithProfileLoading(() => RestoreSlot(entry));
        }

        private void WithProfileLoading(Action open)
        {
            if (loadProfile == null)
                open();
            else
                loadProfile(open);
        }

        private void RestoreSlot(LegacyPlayerCareerStore.Entry entry)
        {
            try
            {
                career = new LegacyPlayerCareer(entry.Store, entry.Store.Load());
                RenderStory();
            }
            catch (Exception error) when (error is ArgumentException or IOException or InvalidDataException or UnauthorizedAccessException)
            {
                Show();
                notice.text = LegacyTitleGameSettings.Localize("无法读取该选手生涯。", "Could not load this career.");
            }
        }

        private bool Progress(Func<bool> move) => Progress(move, false);

        private bool Progress(Func<bool> move, bool returnToLocation, Action afterSave = null)
        {
            try
            {
                if (!move())
                    return false;
                if (afterSave == null)
                    RenderStory(returnToLocation);
                else
                    afterSave();
                return true;
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException)
            {
                if (training?.TryShowClaimError() != true)
                    notice.text = LegacyTitleGameSettings.Localize("选手生涯保存失败，请检查存档目录或其他正在运行的游戏。", "Save failed. Check the save folder and close other running copies of the game.");
                return false;
            }
        }

        private bool practiceEnglish;

        private void RenderStory() => RenderStory(false);

        private void RenderStory(bool returnToLocation)
        {
            coachFromFreeTime = false;
            // A title-language change can reopen a checkpoint in any preparation stage.
            // Recreate only the cached panels, keeping the draft decisions in the career.
            if (practiceEnglish != LegacyTitleGameSettings.English)
            {
                practiceEnglish = LegacyTitleGameSettings.English;
                practice?.Release();
                draft?.Release();
                preparation?.Release();
                practice = null;
                draft = null;
                preparation = null;
            }
            notice.text = "";
            var node = career.Node;
            if (career.InQuiz)
            {
                SetPanel(null);
                FreeTimeView.ResumeQuiz(career);
                notice.transform.SetAsLastSibling();
                return;
            }
            if (career.CanVisitFreeTime && !career.InNpcDialogue && Progress(career.TryStartNpcAppointment))
                return;
            if (career.InNpcDialogue)
            {
                SetPanel(null);
                FreeTimeView.ShowNpc(career);
                notice.transform.SetAsLastSibling();
                return;
            }
            if (career.HasPendingLadder)
            {
                OpenEveningLadder();
                return;
            }
            if (career.PendingResearch.HasValue)
            {
                OpenEveningResearch();
                return;
            }
            if (node.action == "OpenUICreatePlayer")
            {
                SetPanel(playerForm);
                qualifierStory ??= new LegacyPlayerCareerQualifierView(root, font, AdvanceQualifier);
                qualifierStory.Show(career);
                playerForm.SetAsLastSibling();
                notice.transform.SetAsLastSibling();
                playerName.SetTextWithoutNotify("");
                playerId.SetTextWithoutNotify("");
                playerPosition.SetValueWithoutNotify(0);
                ShowAbility(0);
                ValidatePlayer();
                return;
            }
            if (node.action == "OpenUICreateTeam")
            {
                SetPanel(teamForm);
                qualifierStory ??= new LegacyPlayerCareerQualifierView(root, font, AdvanceQualifier);
                qualifierStory.Show(career);
                teamForm.SetAsLastSibling();
                notice.transform.SetAsLastSibling();
                teamName.SetTextWithoutNotify("");
                SelectLogo(0);
                ValidateTeam();
                return;
            }
            if (node.action is "TrainingPlan" or "TrainingHero" or "TrainingResult" or "ResearchTutorial")
            {
                SetPanel(null);
                training ??= new LegacyPlayerCareerTrainingView(root, font, move => Progress(move), Show);
                training.Show(career);
                notice.transform.SetAsLastSibling();
                return;
            }
            if (node.action == "CalendarFriendlyOpponents")
            {
                OpenEveningOpponents();
                return;
            }
            if (node.action is "PracticeOpponent" or "PracticeLineup" or "PracticePreferences")
            {
                bool entering = node.action != "PracticeOpponent" && practice?.Preparing != true;
                SetPanel(null);
                practice ??= new LegacyPlayerCareerPracticeView(root, font, move => Progress(move), LeavePracticePreparation);
                notice.transform.SetAsLastSibling();
                practice.Show(career);
                if (entering)
                    LegacyPlayerCareerInterfaceAudio.Play(root, LegacyPlayerCareerInterfaceAudio.Cue.Prematch);
                return;
            }

            if (node.action == "PracticeTutorial" || career.AwaitingDraftConfirmation)
            {
                if (practice?.Preparing == true)
                    LegacyPlayerCareerInterfaceAudio.Play(root, LegacyPlayerCareerInterfaceAudio.Cue.StartMatch);
                SetPanel(null);
                draft ??= new LegacyPlayerCareerDraftView(root, font, Progress, LeavePracticePreparation, RenderStory, ReviewPracticeDraft);
                notice.transform.SetAsLastSibling();
                draft.Show(career, review: career.AwaitingDraftConfirmation);
                return;
            }

            if (node.action is "PracticeDuty" or "PracticeTalents" or "PracticeTactics")
            {
                SetPanel(null);
                preparation ??= new LegacyPlayerCareerPreparationView(root, font, Progress, LeavePracticePreparation, ReviewPracticeDraft);
                notice.transform.SetAsLastSibling();
                preparation.Show(career);
                return;
            }

            if (node.action == "PracticeChess")
            {
                OpenPracticeMatch();
                return;
            }

            if (career.InEveningDorm || node.action is "Rest" or "Bedroom" or "BedroomDialogue" or "BedroomRestEffect")
            {
                SetPanel(null, keepBedroom: true);
                bedroom ??= new LegacyPlayerCareerRoomView(root, font, directory, move => Progress(move));
                bedroom.Show(career);
                notice.transform.SetAsLastSibling();
                return;
            }

            if (career.ActiveMeal is { } meal)
            {
                SetPanel(null);
                FreeTimeView.ShowMeal(career, meal);
                notice.transform.SetAsLastSibling();
                return;
            }

            if (node is LegacyPlayerCareer.OutingNode outing)
            {
                SetPanel(null);
                FreeTimeView.ShowOuting(career, outing);
                notice.transform.SetAsLastSibling();
                return;
            }

            if (career.FirstScrimTransition || node.action is "PracticeResult" or "PracticeNextMorning" or
                "PracticeNextNoon" or "PracticeNextEvening" or "CareerCalendarTransition")
            {
                SetPanel(null);
                settlement ??= new LegacyPlayerCareerSettlementView(root, font, move => Progress(move));
                if (node.action == "PracticeResult")
                    settlement.ShowResult(career);
                else
                    settlement.ShowThirdDayTransition(career);
                notice.transform.SetAsLastSibling();
                return;
            }

            if (node.action == "QualifierAllocatePoints")
            {
                SetPanel(null);
                qualifierPoints ??= new LegacyPlayerCareerQualifierPointView(root, font,
                    CompleteAbilityAllocation);
                qualifierPoints.Show(career);
                notice.transform.SetAsLastSibling();
                return;
            }

            // Dig_06_b ends each answer with a TakeAction, not another line to click.
            // Resume a pending action here too. The checkpoint advances before showing the gain.
            if (node.action == "CalendarTrainingAward")
            {
                int before = career.GameExperience(0);
                if (Progress(career.TryAdvanceCalendarTrainingAward))
                {
                    int gained = career.GameExperience(0) - before;
                    if (gained > 0)
                        qualifierStory?.ShowTrainingValue(gained);
                    return;
                }
            }
            if (LegacyPlayerCareerQualifierView.UsesStoryDialogue(career) || node.action == LegacyPlayerCareer.SettlementLevelUpAction ||
                career.IsQualifierNarrative || career.IsInterviewNarrative || career.IsAprilNarrative)
            {
                SetPanel(null);
                qualifierStory ??= new LegacyPlayerCareerQualifierView(root, font, AdvanceQualifier);
                // A restart can skip the chapter menu after completing a new story.
                if (node.action == "InvitationEndingOptions")
                    RefreshCareerEntries(null);
                qualifierStory.Show(career, resumeEntry != null);
                notice.transform.SetAsLastSibling();
                return;
            }

            SetPanel(story);
            HideSchedule();
            chaptersButton.GetComponentInChildren<Text>(true).text = LegacyTitleGameSettings.Localize("主菜单", "Menu");
            date.text = career.Date.ToString("yyyy/MM/dd", CultureInfo.InvariantCulture) + "  " +
                LegacyPlayerCareer.TimeLabel(career.Date, node.id);
            var role = career.PlayerRole;
            var rules = LegacyPlayerCareer.Original;
            bool english = LegacyTitleGameSettings.English;
            profile.text = role == null ? "" : english ?
                $"{career.PlayerNickname}   {career.PlayerName}   {Positions[role.position]}   Lv.{career.SettledMemberLevel(0)}\nFunds {career.Money}   Stamina {career.Stamina}/{rules.startingStamina}   Ladder {career.LadderScore}" :
                $"{career.PlayerNickname}   {career.PlayerName}   {Positions[role.position]}   Lv.{career.SettledMemberLevel(0)}\n资金 {career.Money}   体力 {career.Stamina}/{rules.startingStamina}   天梯 {career.LadderScore}";
            if (career.Date >= new DateTime(2017, 4, 17) || career.CareerFans != 0)
                profile.text += english ? $"   Fans {career.CareerFans}" : $"   粉丝 {career.CareerFans}";
            if (career.GameExperience(0) > 0)
            {
                profile.text += english ? $"\nPlayer XP {career.GameExperience(0)}" : $"\n选手经验 {career.GameExperience(0)}";
                if (career.LastTrainedHero is { } trained)
                    profile.text += english ? $"   {trained.DisplayName} · Hero knowledge {career.HeroUnderstanding(trained.id)}" : $"   {trained.name}理解 {career.HeroUnderstanding(trained.id)}";
            }
            if (!string.IsNullOrEmpty(career.TeamName))
                profile.text += "\n\n" + career.TeamName + (career.QualifiedForPreliminaries ? $" · {CompetitionTitle(career.QualifierTitle)}" : "") +
                    "\n" + string.Join("\n", career.TeamMembers()
                    .Select((id, index) => $"{(index < Positions.Length ? Positions[index] : english ? "Bench" : "替补")}    {(id == 0 ? career.PlayerNickname : career.ActorName(id))}"));
            speaker.text = node.actor == 0 ? "" : career.ActorName(node.actor);
            foreach (var button in choices)
                button.gameObject.SetActive(false);
            bool hasChoices = node.choices is { Length: > 0 };
            advance.gameObject.SetActive(!hasChoices && (node.next.Length > 0 || career.CanAdvanceEveningCalendar));
            eveningCoachButton.gameObject.SetActive(career.CanVisitEveningCoach);
            noonRoomButton.gameObject.SetActive(node.action == "CalendarNoonFree");
            freeTimeButton.gameObject.SetActive(career.CanVisitFreeTime);
            socialButton.gameObject.SetActive(career.HasCalendarDay);
            noonRoomButton.GetComponentInChildren<Text>(true).text = LegacyTitleGameSettings.Localize("选手宿舍", "Dorm");
            freeTimeButton.GetComponentInChildren<Text>(true).text = LegacyTitleGameSettings.Localize("外出", "Go out");
            socialButton.GetComponentInChildren<Text>(true).text = LegacyTitleGameSettings.Localize("社交", "Social");
            eveningCoachButton.GetComponentInChildren<Text>().text = career.CoachAppointmentAvailable
                ? LegacyTitleGameSettings.Localize("查看教练预约", "Coach appointment")
                : LegacyTitleGameSettings.Localize("教练与赛前准备", "Coach & match prep");
            dialogue.text = node.action switch
            {
                "OpenMap" => LegacyTitleGameSettings.Localize("战队基地", "Team base"),
                "Rest" => LegacyTitleGameSettings.Localize("在家休息", "Rest at home"),
                "OpeningComplete" => LegacyTitleGameSettings.Localize("战队已经成立。", "Your team is ready."),
                "ThirdNoonFree" or "ThirdEveningFree" => LegacyTitleGameSettings.Localize("自由时间", "Free time"),
                "CalendarNoonFree" => NoonSummary(career.Stress, career.StressLimit),
                "AfternoonComplete" => LegacyTitleGameSettings.Localize("中午训练和技巧开发教学已经结束。下一项是晚上的训练赛。", "Training and skill development are complete. Next up is the evening scrim."),
                "PracticeChess" => LegacyTitleGameSettings.Localize("训练赛赛前设置已确认。", "Scrim setup confirmed."),
                _ => career.Substitute(StoryLine(node.id, node.text))
            };
            advanceCaption.text = node.action switch
            {
                "OpenMap" => LegacyTitleGameSettings.Localize("前往战队基地", "Go to team base"), "Rest" => LegacyTitleGameSettings.Localize("休息", "Rest"), "OpeningComplete" => LegacyTitleGameSettings.Localize("开始午间日程", "Start noon session"),
                "AfternoonComplete" => LegacyTitleGameSettings.Localize("前往晚间训练赛", "Go to scrim"), "ThirdNoonFree" => LegacyTitleGameSettings.Localize("选手宿舍", "Dorm"),
                "ThirdEveningFree" or "CalendarFriendlyClose" => LegacyTitleGameSettings.Localize("休息", "Rest"), "CalendarNoonFree" => LegacyTitleGameSettings.Localize("结束自由时间", "End free time"), _ => LegacyTitleGameSettings.Localize("继续", "Continue")
            };
            if (hasChoices)
                for (int index = 0; index < node.choices.Length; index++)
                {
                    choices[index].gameObject.SetActive(true);
                    choices[index].GetComponentInChildren<Text>().text = career.Substitute(StoryChoice(node.id, index, node.choices[index]));
                }

            // Keep Schedule available behind the scene, after calls, matches and receipts take precedence.
            // Resolve the destination once. Opening the default site first would overwrite the
            // selected shop or coach office before a cancelled outing can return there.
            if (career.CanVisitFreeTime)
            {
                if (returnToLocation)
                    FreeTimeView.ReturnToLocation(career);
                else
                    OpenFreeTime();
            }
        }

        internal static string CompetitionTitle(string original) => !LegacyTitleGameSettings.English ? original : original switch
        {
            "预选资格" => "Preliminary berth",
            "城市16强" => "City Top 16",
            "城市8强" => "City Top 8",
            "城市4强" => "City Top 4",
            "城市决赛" => "City finalist",
            "城市冠军" => "City champion",
            _ => original
        };

        internal static string NoonSummary(float stress, float limit) => LegacyTitleGameSettings.English
            ? FormattableString.Invariant($"Free time · Stress {stress:0.#}/{limit:0.#} · A nap relieves up to {LegacyPlayerCareer.BedRelief:0.#} stress. The PC relieves up to {LegacyPlayerCareer.ComputerRelief:0.#} and improves a trait.")
            : FormattableString.Invariant($"自由时间　压力 {stress:0.#}/{limit:0.#}　午睡最多减压 {LegacyPlayerCareer.BedRelief:0.#}，电脑放松最多减压 {LegacyPlayerCareer.ComputerRelief:0.#} 并提升一项品格");

        // Resolve only at display time. Calendar and tutorial rooms share the bed prompt.
        internal static string StoryChoice(string id, int index, string original) =>
            !LegacyTitleGameSettings.English ? original : (id, index) switch
        {
            ("noon3:rest-question" or "calendar:noon:rest-question", 0) => "Take a nap",
            ("noon3:rest-question" or "calendar:noon:rest-question", 1) => "Never mind",
            _ when id.StartsWith("interview:", StringComparison.Ordinal) => LegacyPlayerCareer.InterviewCopy(original),
            _ when id is "calendar:digB:12" or "qualifier:loss:options" or "invite:end:options" ||
                id.StartsWith("april:", StringComparison.Ordinal) || id.StartsWith("may:", StringComparison.Ordinal)
                => ScheduleChoice(original),
            ("invite:10", 0) => "Answer",
            ("invite:28", 0) => "Of course! I can't wait.",
            ("invite:28", 1) => "I don't want to go pro.",
            _ => original
        };

        private static string ScheduleChoice(string original) => original switch
        {
            "帮助IceSword" => "Help IceSword",
            "专注自身" => "Focus on my own lane",
            "专注自身发育，带崩对面兵线。" => "Farm and overwhelm their lane.",
            "支援中路，开启小规模团战。" => "Rotate mid and start a skirmish.",
            "提前进入中路草丛，埋伏对面打野。" => "Hide in the mid brush and ambush their jungler.",
            "支援FFFire" => "Help FFFire",
            "回应Watch的支援" => "Follow up on Watch's support",
            "治疗Anword，并继续在线上辅助" => "Heal Anword and keep supporting in lane",
            "视野侦查，并发出gank请求" => "Scout for vision and request a gank",
            "没空，要进行训练" => "I'm busy training",
            "有空，今天刚好放松一下" => "I'm free. I could use a break",
            "聊一聊一些战队趣事" => "Share funny team stories",
            "聊聊近期热点新闻(社会属性[德]达到1级)" => "Discuss news (Integrity Lv. 1 recommended)",
            "挑战快速问答(社会属性[智]达到1级)" => "Quick quiz (Intelligence Lv. 1 recommended)",
            "直播运动锻炼(社会属性[体]达到1级)" => "Work out live (Fitness Lv. 1 recommended)",
            "翻唱几首歌曲(社会属性[美]达到1级)" => "Sing covers (Taste Lv. 1 recommended)",
            "展示泡面新吃法(社会属性[劳]达到1级)" => "Share a ramen hack (Diligence Lv. 1 recommended)",
            "起头敬酒。" => "Propose a toast.",
            "还是算了吧……" => "Better not…",
            "黄色" => "Yellow",
            "红色" => "Red",
            "白色" => "White",
            "载入最近存档" => "Load latest save",
            "重新开始游戏" => "Restart game",
            "退出游戏" => "Quit game",
            "和Anword一起解决对面打野" => "Take out their jungler with Anword",
            "和Anword一起上去帮助FFFire" => "Head top with Anword to help FFFire",
            "和Anword夺取下线优势，推掉下路" => "Push bot with Anword and take the tower",
            "专注自身，放弃协同。" => "Play solo and forget coordination.",
            "尝试协同，向对方施压。" => "Coordinate to put them under pressure.",
            "前往中路帮助IceSword" => "Help IceSword in mid",
            "前往野区和Anword收掉buff" => "Secure the buff with Anword",
            "没有等待赛方通知，直接在台上拿起奖杯。" => "Lifting the trophy before the organizers gave the signal.",
            "没有与对手进行握手，直接在台上拿起奖杯。" => "Lifting the trophy without shaking hands with the opponents.",
            "申请暂停游戏，并联系裁判进行调试。" => "Request a pause and ask the referee to fix the issue.",
            "直接和身后的裁判申请进行调试。" => "Ask the referee behind me to fix it directly.",
            "和对手交流后，待停止比赛联系裁判进行调试。" => "Talk to the opponents and call the referee once play stops.",
            "人际交往" => "Interpersonal skills",
            "团结互助" => "Teamwork and mutual support",
            "可以。" => "Yes.",
            "不可以。" => "No.",
            "通过提示、提醒引导队友。" => "Guide teammates with calls and reminders.",
            "语言激励队友。" => "Encourage teammates verbally.",
            "提示两人注意走位" => "Remind both players to watch their positioning",
            "帮助IceSword集火目标" => "Focus fire with IceSword",
            "是啊，{npc:20:nickname}也想拿个冠军不是吗？" => "Yeah, {npc:20:nickname} wants a title too, right?",
            "对啊，而且最近{npc:19:nickname}还挺努力的。" => "Right, and {npc:19:nickname} has been working hard lately.",
            "嗯，比赛前{npc:18:nickname}都不怎么去网吧了。" => "Yeah, {npc:18:nickname} barely visits the internet cafe before matches.",
            "直接去上路支援FFFire" => "Go straight to top to help FFFire",
            "让Get配合推掉下路一塔" => "Have Get help take the first bot tower",
            "野区拿Buff，强化自身。" => "Take the jungle buff for myself.",
            "听Get的，包夹对面。" => "Follow Get's call and flank them.",
            "听Anword的，赶走对方打野。" => "Follow Anword's call and push their jungler out.",
            "先打野区Buff，专注自身。" => "Take the jungle buff first and focus on myself.",
            "继续对线，专注自身" => "Stay in lane and farm",
            "参加团战，支援IceSword" => "Join the fight to help IceSword",
            "收缩战线，准备防守反击。" => "Fall back and prepare a counterattack.",
            "聊聊近期热点新闻(建议{ability:0}达到2级)" => "Discuss news ({ability:0} Lv. 2 recommended)",
            "挑战快速问答(建议{ability:1}达到2级)" => "Quick quiz ({ability:1} Lv. 2 recommended)",
            "直播运动锻炼(建议{ability:2}达到2级)" => "Work out live ({ability:2} Lv. 2 recommended)",
            "翻唱几首歌曲(建议{ability:3}达到2级)" => "Sing covers ({ability:3} Lv. 2 recommended)",
            "展示泡面新吃法(建议{ability:4}达到2级)" => "Share a ramen hack ({ability:4} Lv. 2 recommended)",
            "感觉{npc:19:nickname}最能喝。" => "I bet {npc:19:nickname} can drink the most.",
            "应该是{npc:17:nickname}最能喝吧？" => "Wouldn't {npc:17:nickname} drink the most?",
            "{npc:18:nickname}应该酒量不错？" => "I think {npc:18:nickname} can hold their liquor.",
            "帮Watch打野。" => "Help Watch in the jungle.",
            "继续对线。" => "Stay in lane.",
            "蹲守在草丛，偷袭对方打野。" => "Hide in the brush and ambush their jungler.",
            "谨慎行事，专注对线" => "Play safe and focus on laning",
            "相信Anword，继续听从他的建议。" => "Trust Anword and keep following his calls.",
            "去上路帮助FFFire" => "Go top to help FFFire",
            "不了吧，别被对面骗进陷阱。" => "No, they could be baiting us into a trap.",
            "和Get一起给对面压力。" => "Pressure them with Get.",
            "论述职业选手和沉迷游戏的不同。" => "Explain how professional play differs from gaming addiction.",
            "论述电子竞技和电子游戏的关系。" => "Explain the relationship between esports and video games.",
            "道德上，电竞与传统体育……" => "In terms of ethics, esports and traditional sports…",
            "竞技性上，电竞与传统体育……" => "In terms of competition, esports and traditional sports…",
            "拒绝比赛并将此情况上报电子竞技协会。" => "Refuse to play and report it to the esports association.",
            "正常比赛，赛后将情况上报电子竞技协会。" => "Play as usual and report it to the association afterwards.",
            "没有问题。" => "There's no problem.",
            "有问题。" => "There's a problem.",
            "找队友倾诉，逐渐疏导。" => "Talk it through with teammates over time.",
            "通过微博曝光，分享给粉丝。" => "Post it on social media for fans to see.",
            "哈哈，先让他们缓一会，我们几个先喝着吧。" => "Ha! Let's give them a break and have a drink ourselves.",
            "……（沉默）" => "… (Stay silent)",
            "还是专注gank下路，以“偷”为主。" => "Keep ganking bot and look for sneaky picks.",
            "支援IceSword中路的团战。" => "Join IceSword's team fight in mid.",
            "专注输出，干掉对面的核心人员。" => "Focus on damage and take out their carries.",
            "保护IceSword安全。" => "Keep IceSword safe.",
            "暂时不需要，专注中路自身。" => "No need yet. Focus on mid.",
            "来吧，一鼓作气推掉对面。" => "Come on, let's push all the way!",
            "专注打野，强化队伍buff" => "Focus on jungling and securing team buffs",
            "帮助FFFire，在上路gank" => "Help FFFire with a top gank",
            "聊聊近期热点新闻(建议{ability:0}达到3级)" => "Discuss news ({ability:0} Lv. 3 recommended)",
            "挑战快速问答(建议{ability:1}达到3级)" => "Quick quiz ({ability:1} Lv. 3 recommended)",
            "直播运动锻炼(建议{ability:2}达到3级)" => "Work out live ({ability:2} Lv. 3 recommended)",
            "翻唱几首歌曲(建议{ability:3}达到3级)" => "Sing covers ({ability:3} Lv. 3 recommended)",
            "展示泡面新吃法(建议{ability:4}达到3级)" => "Share a ramen hack ({ability:4} Lv. 3 recommended)",
            _ => original
        };

        internal static string StoryLine(string id, string original)
        {
            // The release stores a missing localization key at the shared end of this exercise.
            if (id == "may:training:10:exercise:29" &&
                original == "STRINGS.CAREER.DAILY_STORY.DAILY_TARIN_100.DIG_08.DAY_TRAIN_WORD_1030")
                original = "训练结束了。";
            return LegacyTitleGameSettings.English ? LegacyPlayerCareer.MealCopy(id, OpeningLine(id, original)) : original;
        }

        private static string OpeningLine(string id, string original) => id switch
        {
            "midday:2" => "Hi everyone, I'm your coach, {npc:16:nickname}. I take it you've all met?",
            "midday:4" => "Today is our first day as {playerteam:name}. Let's learn to play as a team!",
            "midday:6" => "We'll start with a short practice. Tonight's scrim will give us a chance to work together.",
            "midday:12" => "{player:nickname}, you've got a real feel for these heroes.",
            "midday:14" => "Let me show you how to put that knowledge to use.",
            "midday:20" => "That's it! Hero skills show how well you've mastered a hero.",
            "midday:22" => "Those skills can make a big difference in a match.",
            "midday:24" => "That's enough for now. Rest up for tonight's scrim.",
            "training:start00" or "morning3:start00" or "calendar:train:start00" => "Time for daily team training.",
            "training:start01" or "morning3:start01" or "calendar:train:start01" => "Choose a training plan and a hero.",
            "training:start02" or "morning3:start02" or "calendar:train:start02" or "calendar:train:common02" =>
                "You start training with {training:hero}.",
            "training:start03" or "morning3:start03" or "calendar:train:start03" or "calendar:train:common03" or "calendar:digB:2" =>
                "Training in progress…",
            "training:end01" or "morning3:end01" or "calendar:train:end01" => "A while later…",
            "training:end02" or "morning3:end02" or "calendar:train:end02" => "Training paid off!",
            "training:stamina" or "morning3:stamina" or "calendar:train:stamina" => "Stamina -{training:stamina}",
            "training:end03" or "morning3:end03" or "calendar:train:end03" => "Daily training is over.",
            "morning3:review:2" => "Nice work. Let's play a few more games.",
            "morning3:review:4" => "After a little more practice, everyone headed upstairs to rest.",
            "morning3:coach:2" => "Everyone up?",
            "morning3:coach:4" => "Time to start our regular training!",
            "morning3:coach:6" => "Our qualifier is coming up. Let's keep working hard!",
            "evening:2" => "Our scrim starts soon.",
            "evening:4" => "Relax. It's our first time playing together.",
            "evening:6" => "Let's get to know each other's play styles. Good luck!",
            "evening:8" => "Choose a team to scrim against.",
            "noon3:start" => "You've got some free time. Spend it however you like.",
            "noon3:4" => "Oh, {npc:13:name} misses you. Drop by and see him. I think he has something for you!",
            "noon3:6" => "It was {npc:13:name} who helped me spot your potential.",
            "noon3:8" => "You've made quite a name for yourself at his internet café!",
            "noon3:rest-question" or "calendar:noon:rest-question" => "Take a break?",
            "noon3:rest-asleep" or "calendar:noon:rest-asleep" => "You had a good rest.",
            "noon3:rest-computer-game" or "calendar:noon:rest-computer-game" => "You played games for a while…",
            "noon3:rest-computer-news" or "calendar:noon:rest-computer-news" => "You caught up on the news…",
            "noon3:rest-computer-movies" or "calendar:noon:rest-computer-movies" => "You watched a few movies…",
            "noon3:rest-computer-relaxed" or "calendar:noon:rest-computer-relaxed" => "You feel a little more relaxed.",
            "noon3:rest-time" or "calendar:noon:rest-time" => "Time flew by.",
            "evening3:start" => "Listen up. I've set new ladder goals for everyone this month.",
            "evening3:4" => "Train hard and see how soon you can reach them.",
            "calendar:digA:2" => "IceSword, Anword… and you too, {player:nickname}. Come over here.",
            "calendar:digA:4" => "Today you'll back up IceSword in mid. Use each skirmish to take the lead or keep us from falling further behind.",
            "calendar:digA:6" => "Hey, IceSword. Why are you so tired?",
            "calendar:digA:8" => "Coach, I was up all night…",
            "calendar:digA:10" => "How many times have I told you? Train when it's time to train, rest when…",
            "calendar:digA:12" => "I was gaming all night…",
            "calendar:digA:14" => "What am I going to do with you? You're still training today.",
            _ when id.StartsWith("interview:", StringComparison.Ordinal) => LegacyPlayerCareer.InterviewCopy(original),
            _ when id.StartsWith("april:", StringComparison.Ordinal) || id.StartsWith("may:", StringComparison.Ordinal)
                => LegacyPlayerCareer.ScheduleLine(original),
            "qualifier:morning" => "The match is about to start. Are you ready?",
            "qualifier:morning:8" => "I think so… I should be able to play just fine.",
            "qualifier:morning:10" => "Uh…",
            "qualifier:morning:12" => "Nervous, FFFFire? You looked so confident yesterday.",
            "qualifier:morning:14" => "First official match? That's normal. You'll get used to it.",
            "qualifier:morning:16" => "Who's nervous? I just ate too much at breakfast!",
            "qualifier:morning:18" => "Don't worry, FFFFire. Just hold top. I'll take care of the rest!",
            "qualifier:morning:20" => "Are you kidding? I'm going to wipe the floor with them!",
            "qualifier:morning:22" => "Good. You're all in the right frame of mind. A few pregame jitters can help.",
            "qualifier:morning:24" => "Let's win this one, team. We don't want to go down in history as the shortest-lived team ever!",
            "qualifier:win" => "We won! We actually won! Woohoo!",
            "qualifier:win:4" => "Hey, take it easy!",
            "qualifier:win:6" => "Ha! Of course I'm excited. That's my first win as a pro!",
            "qualifier:win:8" => "Let's celebrate with a proper meal. The boss is paying!",
            "qualifier:win:10" => "Come on, let's go! Just talking about food makes me hungry!",
            "qualifier:win:12" => "Everyone leaves the venue.",
            "qualifier:win:noon:story" => "Wow, this barbecue is the real deal.",
            "qualifier:win:noon:8" => "Another skewer of chicken wings, please!",
            "qualifier:win:noon:10" => "This is the most famous barbecue place in town. I used to come here all the time when I played professionally.",
            "qualifier:win:noon:12" => "You all played really well today.",
            "qualifier:win:noon:14" => "When I saw that beautiful team fight from the sidelines, I knew you'd win!",
            "qualifier:win:noon:16" => "Everyone played their part.",
            "qualifier:win:noon:18" => "Yeah, I thought we had it at that point too.",
            "qualifier:win:noon:20" => "Have a little faith, Anword! I knew we'd win before the match even started.",
            "qualifier:win:noon:22" => "Ha! Now's the perfect time for a bite of grilled tofu!",
            "qualifier:win:noon:24" => "Ow! Hot, hot!",
            "qualifier:win:noon:26" => "Hoo! Hoo! Hoo!",
            "qualifier:win:noon:28" => "That's what you get for bragging.",
            "qualifier:win:noon:30" => "You were so tense before the match you could barely speak!",
            "qualifier:win:noon:32" => "Yeah, you were stiff as a board.",
            "qualifier:win:noon:34" => "I told you, I ate too much at breakfast! Me, nervous? Never!",
            "qualifier:win:noon:36" => "Uh… FFFFire, your tofu's slipping off the skewer.",
            "qualifier:win:noon:38" => "Aah! Hot! Hot! Hot! HOT!",
            "qualifier:win:noon:40" => "Everyone celebrates the win over dinner.",
            "qualifier:win:noon:42" => "It grows dark outside…",
            "qualifier:win:noon:44" => "After dinner, the team heads back to the training room.",
            "qualifier:win:base:story" => "There you are. Meet {npc:12:name}, the official MOBA tournament manager for our city.",
            "qualifier:win:base:8" => "He helped us a lot when we were putting the team together.",
            "qualifier:win:base:10" => "Hello! I watched you play today. You were outstanding.",
            "qualifier:win:base:12" => "Just what I'd expect from a team coached by {npc:16:name}.",
            "qualifier:win:base:14" => "They deserve all the credit. Everyone played well today.",
            "qualifier:win:base:16" => "We're still a new team. We'd appreciate your support.",
            "qualifier:win:base:18" => "If there's anything I can help with on the tournament side, just ask.",
            "qualifier:win:base:20" => "I still have some work to do today, so I'll get going.",
            "qualifier:win:base:22" => "Contact me directly if you need anything.",
            "qualifier:win:base:24" => "The MOBA tournament manager leaves.",
            "qualifier:win:base:26" => "Looks like we're already getting noticed.",
            "qualifier:win:base:28" => "See? I told you we were great today!",
            "qualifier:win:base:30" => "You were. It's no small feat for a new team to beat an established pro squad.",
            "qualifier:win:base:32" => "This team has a bright future!",
            "qualifier:win:base:34" => "You've had a long day. Get some rest.",
            "qualifier:win:base:36" => "Call me if you need anything.",
            "qualifier:win:base:38" => "{npc:25:name} leaves.",
            "qualifier:win:base:40" => "We're all tired. Let's wash up and get to bed.",
            "qualifier:win:base:42" => "Your rooms are upstairs. Get a good night's sleep. Training starts in earnest tomorrow.",
            "qualifier:win:base:44" => "Exhausted, you wash up and go straight to bed.",
            "qualifier:loss" => "You lost to a team that weak in the qualifier?",
            "qualifier:loss:4" => "How am I supposed to explain this to our investors?",
            "qualifier:loss:6" => "We might as well disband.",
            "qualifier:loss:game-over" => "Game over",
            "qualifier:next-morning" => "It's the weekend. There's no training today.",
            "qualifier:next-morning:4" => "Go out and relax a little.",
            "salary:morning" => "It's payday. Your salaries have been deposited. Check your accounts.",
            "salary:notice" => "You received {salary:all}, including {salary:base} in base pay and a {salary:sns} social level bonus.",
            "salary:thanks" => "Keep up the good work, everyone!",
            "qualifier:win:level-up" => "Level up!",
            "calendar:digA:16" => "No more all-nighters. What if we'd had a match today?",
            "calendar:digA:18" => "Fine, fine. We don't have a match today, do we?",
            "calendar:digA:20" => "You still need to… Oh, just get to practice!",
            "calendar:digB:4" => "Anword! {player:nickname}! Come in!",
            "calendar:digB:6" => "I can't hold mid! I need help!",
            "calendar:digB:8" => "On our way…",
            "calendar:digB:10" => "{player:nickname}, should we help our jungler secure this buff first?",
            "calendar:digB:20" => "Clearing waves in bot gave you steady gold. You've learned how to farm more efficiently.",
            "calendar:digB:26" => "Training is over.",
            "calendar:digB:28" => "You drove them off before the first mid tower fell and started a fight that got IceSword a pentakill.",
            "calendar:digB:37" => "Leaving IceSword on his own cost you mid, but gave you time to clear both jungles.",
            "calendar:friendly:close" => "You trained late. Exhausted, you washed up and went straight to bed.",
            "invite:end:1" => "I thought it over. I had other things in my life to consider.",
            "invite:end:2" => "So I told {npc:16:name} what was on my mind…",
            "invite:end:3" => "All right.",
            "invite:end:4" => "I understand.",
            "invite:end:5" => "Let's leave it at that, then.",
            "invite:end:6" => "…",
            "invite:end:7" => "I turned down the chance to go pro…",
            "invite:end:8" => "Will I ever get another chance?",
            "invite:end:9" => "Probably not.",
            "invite:end:10" => "There's so much else to do.",
            "invite:end:11" => "I guess I'll settle back into my quiet life.",
            "invite:end:12" => "Game over",
            "invite:2" => "Beep, beep! You have a new message.",
            "invite:8" => "{npc:16:name} is calling.",
            "invite:18" => "Good news! Regional qualifiers for this year's MOBA World Championship are about to start.",
            "invite:20" => "We've just put a team together…",
            "invite:22" => "And I'd like you to join us.",
            "invite:24" => "I know how long you've waited for this chance.",
            "invite:26" => "Are you in?",
            "invite:34" => "I've emailed you a form. Fill it out and I'll get you on the roster!",
            "invite:40" => "Remember to report to the training room on time tomorrow!",
            "invite:42" => "Get some rest!",
            "invite:44" => "I'm halfway through a game… I'd better save it on the computer first.",
            "invite:46" => "Then it's straight to bed!",
            "invite:48" => "A team manager I used to work with wanted to start her own team.",
            "invite:50" => "She and I have been friends for years.",
            "invite:52" => "So I brought a few players from my old team along. That's how we got started.",
            "invite:54" => "Come and see for yourself!",
            "phone:2" => "It's been a while.",
            "phone:4" => "Got a minute to talk?",
            "base:2" => "I was too excited to sleep last night. Might as well get up early and head to the team base!",
            "base:12" => "You must be {player:nickname}. I'm {npc:25:name}, the owner.",
            "base:14" => "Come on, everyone's here. Let me introduce you!",
            "base:16" => "{npc:25:nickname} leads you to the training room to meet the team.",
            "base:18" => "Let's introduce ourselves. This is our new teammate, {player:name}, also known as {player:nickname}.",
            "base:20" => "Hi, I'm {npc:17:name}. I go by {npc:17:nickname}.",
            "base:22" => "Hi, I'm {npc:18:name}. I go by {npc:18:nickname}.",
            "base:24" => "Hi, I'm {npc:19:name}. I go by {npc:19:nickname}.",
            "base:26" => "Hi, I'm {npc:20:name}. I go by {npc:20:nickname}.",
            "base:28" => "Hi, I'm {npc:21:name}. I go by {npc:21:nickname}.",
            "base:30" => "Have you thought about what to call our team?",
            "base:36" => "{playerteam:name}? I like it. Team {playerteam:name} is officially up and running!",
            "base:38" => "It's our first official day as a team!",
            "base:40" => "You'll meet your coach this afternoon.",
            "base:42" => "You'll learn a few new things, too!",
            "base:44" => "{npc:25:name} leaves.",
            _ => original
        };

        private void ShowAbility(int position)
        {
            var role = LegacyPlayerCareer.Original.roles[position];
            radar.Show(role);
            for (int index = 0; index < abilityLabels.Length; index++)
                abilityLabels[index].text = $"{Abilities[index]}({(int)role.baseAbility[index]})";
        }

        private void ValidatePlayer() => createPlayer.gameObject.SetActive(
            LegacyPlayerCareer.ValidName(playerName.text) && LegacyPlayerCareer.ValidName(playerId.text));

        private void ValidateTeam() => createTeam.gameObject.SetActive(LegacyPlayerCareer.ValidName(teamName.text));

        private void SelectLogo(int index)
        {
            logoIndex = index;
            selectedLogo.sprite = logos[LegacyPlayerCareer.Original.logoNames[index]];
            for (int current = 0; current < logoImages.Length; current++)
                logoImages[current].gameObject.SetActive(index == current);
        }

        private void LeavePracticePreparation()
        {
            if (career.IsQualifierMatch)
                return;
            if (!career.IsEveningPractice)
            {
                Show();
                return;
            }
            Progress(career.CancelEveningPractice);
        }

        private void ReviewPracticeDraft()
        {
            SetPanel(null);
            draft ??= new LegacyPlayerCareerDraftView(root, font, Progress, LeavePracticePreparation, RenderStory, ReviewPracticeDraft);
            draft.Show(career, review: true);
        }

        private void AdvanceQualifier(int choice)
        {
            if (qualifierStory.HasTrainingCosts)
            {
                qualifierStory.AdvanceTrainingCost(career, () => Progress(() => career.Advance(choice)));
                return;
            }
            if (career.Node.action == "CalendarTrainingAward")
            {
                // A failed save left the TakeAction pending. Retry the same guarded award.
                RenderStory();
                return;
            }
            bool invitation = career.Node.action == "InvitationEndingOptions";
            if (!invitation && career.Node.action != "QualifierEndingOptions")
            {
                Progress(() =>
                {
                    if (!career.Advance(choice))
                        return false;
                    // Both messages are already on the phone when the incoming call appears.
                    while (career.Node.id is "phone:2" or "phone:4")
                        if (!career.Advance())
                            return false;
                    return true;
                });
                return;
            }
            switch (choice)
            {
                case 0 when invitation: OpenSlot(resumeEntry); break;
                case 0: WithProfileLoading(() => Progress(career.TryRetryQualifier)); break;
                case 1: RestartChapter(); break;
                case 2: Hide(); returnToMenu(); showTitle?.Invoke(); break;
            }
        }

        private void OpenEveningCoach() => OpenEveningCoach(false);

        private void OpenEveningCoach(bool visit)
        {
            if (visit)
            {
                if (!career.CanVisitEveningCoach || career.InNpcDialogue || career.SavedFreeTimeLocation?.id != 2)
                    return;
                coachFromFreeTime = true;
            }
            SetPanel(null);
            eveningCoach ??= new LegacyPlayerCareerCoachView(root, font,
                OpenEveningLadder, () => Progress(career.TryOpenEveningPracticeOpponents, false, eveningCoach.ShowPracticePrompt),
                OpenEveningResearch, OpenCoachRoster, CloseEveningCoach);
            eveningCoach.FromSchedule = !coachFromFreeTime;
            if (career.CoachAppointmentAvailable)
                eveningCoach.ShowAppointment(career);
            else
                eveningCoach.Show(career, visit);
            notice.transform.SetAsLastSibling();
        }

        private void CloseEveningCoach()
        {
            bool returnToBase = coachFromFreeTime && career.CanVisitFreeTime && career.CanVisitEveningCoach;
            RenderStory(returnToBase);
            if (!returnToBase && story.gameObject.activeSelf)
            {
                freeTime?.Hide();
                if (career.CanVisitFreeTime)
                    ShowSchedule();
            }
        }

        private void OpenCoachRoster()
        {
            coachFromFreeTime = career.CanVisitFreeTime;
            SetPanel(null);
            coachRoster ??= new LegacyPlayerCareerCoachRosterView(root, font, ResumeCoachPreparation);
            coachRoster.ShowRival(career, career.UpcomingScoutOpponent);
            notice.transform.SetAsLastSibling();
        }

        private void ResumeCoachPreparation()
        {
            SetPanel(null);
            eveningCoach.ResumeAfterRoster(career);
            notice.transform.SetAsLastSibling();
        }

        private void OpenEveningResearch()
        {
            SetPanel(null);
            research ??= new LegacyPlayerCareerResearchView(root, font, OpenEveningCoach);
            research.ShowResearch(career);
            notice.transform.SetAsLastSibling();
        }

        private void OpenLadderResearch(LegacyPlayerCareer.ThirdEveningReward reward, Action resumeGoals)
        {
            if (!career.CanResearchLadderReward(reward))
                return;
            SetPanel(null);
            research ??= new LegacyPlayerCareerResearchView(root, font, OpenEveningCoach);
            research.ShowReward(career, reward, resumeGoals);
            notice.transform.SetAsLastSibling();
        }

        private void OpenEveningLadder() => ShowEveningLadder(false);

        private void ShowEveningLadder(bool afterAllocation)
        {
            SetPanel(null);
            eveningLadder ??= new LegacyPlayerCareerEveningLadderView(root, font, OpenEveningCoach,
                () => ShowCareerMenu(career.SaveFileName), () => Progress(career.TryAdvanceEveningCalendar))
            {
                SettlementLevelUp = RenderStory,
                ResearchReward = OpenLadderResearch
            };
            eveningLadder.Show(career, afterAllocation);
            notice.transform.SetAsLastSibling();
        }

        private bool CompleteAbilityAllocation(int[] increases)
        {
            bool reopenLadder = career.ResumeLadderAfterAllocation;
            if (!Progress(() => career.TryFinishQualifierAllocation(increases)))
                return false;
            if (reopenLadder)
                ShowEveningLadder(true);
            return true;
        }

        private void OpenEveningOpponents()
        {
            SetPanel(null);
            eveningOpponents ??= new LegacyPlayerCareerEveningOpponentView(root, font,
                id => Progress(() => career.SelectPracticeOpponent(id)), null);
            eveningOpponents.Show(career, career.DailyPracticeRemaining,
                attemptReserved: true);
            notice.transform.SetAsLastSibling();
        }

        private void OpenFreeTime()
        {
            if (!career.CanVisitFreeTime)
                return;
            FreeTimeView.Show(career);
        }

        private LegacyPlayerCareerFreeTimeView FreeTimeView
        {
            get
            {
                if (freeTime != null)
                    return freeTime;
                freeTime = new LegacyPlayerCareerFreeTimeView(root, font,
                    directory, () => OpenEveningCoach(true),
                    kind => Progress(() => career.TryDine((LegacyPlayerCareer.MealKind)kind)),
                    (site, random) => Progress(() => career.TryStartOuting(site, random)),
                    choice => Progress(() => career.Advance(choice), returnToLocation: true));
                freeTime.ScheduleRequested = ShowSchedule;
                freeTime.BindStoryRefresh(RenderStory);
            freeTime.BindCareerMenu(OpenSlot, () =>
            {
                freeTime.Hide();
                Hide();
                returnToMenu();
                showTitle?.Invoke();
            });
                freeTime.BindEndPeriod(() => Progress(() => career.Advance()));
                freeTime.BindNpcVisits((scene, npc) => Progress(() => career.TryStartNpc(scene, npc)));
                return freeTime;
            }
        }

        private void SetPanel(RectTransform panel, bool keepBedroom = false)
        {
            ClosePracticeMatch();
            chapter.gameObject.SetActive(panel == chapter);
            story.gameObject.SetActive(panel == story);
            playerForm.gameObject.SetActive(panel == playerForm);
            teamForm.gameObject.SetActive(panel == teamForm);
            chapterSaves?.Hide();
            training?.Hide();
            practice?.Hide();
            draft?.Hide();
            preparation?.Hide();
            settlement?.Hide();
            eveningLadder?.Hide();
            eveningOpponents?.Hide();
            eveningCoach?.Hide();
            coachRoster?.Hide();
            research?.Hide();
            qualifierStory?.Hide();
            qualifierPoints?.Hide();
            freeTime?.Hide();
            social?.Hide();
            if (!keepBedroom)
                bedroom?.Hide();
        }

        private static RectTransform Load(string name, Transform parent) =>
            (RectTransform)Object.Instantiate(Resources.Load<GameObject>("PlayerCareer/" + name), parent, false).transform;
    }
}
