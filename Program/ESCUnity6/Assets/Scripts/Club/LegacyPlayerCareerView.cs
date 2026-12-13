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
        private static readonly string[] Positions = { "上单", "打野", "中单", "射手", "辅助" };
        private static readonly string[] Abilities = { "单杀", "团战", "发育", "意识", "判断" };
        private readonly string directory;
        private readonly Font font;
        private readonly Func<bool> unlocked;
        private readonly Action returnToMenu;
        private readonly RectTransform root, chapter, story, playerForm, teamForm, saves;
        private readonly Button selectChapter, resume, openSaves, advance, createPlayer, createTeam;
        private readonly Button eveningCoachButton;
        private readonly Button noonRoomButton, freeTimeButton, socialButton;
        private readonly Button[] choices, slotButtons = new Button[6];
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
        private readonly Button previous, next;
        private IReadOnlyList<LegacyPlayerCareerStore.Entry> entries;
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
        private LegacyPlayerCareerCoachRosterView coachRoster;
        private LegacyPlayerCareerResearchView research;
        private LegacyPlayerCareerQualifierView qualifierStory;
        private LegacyPlayerCareerQualifierPointView qualifierPoints;
        private Action<Action> loadProfile;
        private int page, logoIndex;

        internal LegacyPlayerCareerView(Transform parent, Font font, string directory, Func<bool> unlocked, Action returnToMenu)
        {
            this.directory = directory;
            this.font = font;
            this.unlocked = unlocked;
            this.returnToMenu = returnToMenu;
            root = Rect("Standalone Player Career", parent, Vector2.zero, Vector2.one);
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
            chapterWarning.text = "新选手要先体验一下经理模式，完成一场MOBA比赛才能进行故事模式。";
            for (int index = 2; index <= 3; index++)
            {
                var later = chapter.Find("Chapter" + index);
                later.Find("Title").GetComponent<Text>().text = index == 2 ? "故事模式-第二章" : "故事模式-第三章";
                later.Find("Desc").gameObject.SetActive(false);
                later.Find("BtnSelect").gameObject.SetActive(false);
                later.Find("BtnBuyAndInstall").gameObject.SetActive(false);
                later.Find("Lock").gameObject.SetActive(true);
                later.Find("TBC").gameObject.SetActive(true);
            }
            var chapterBack = chapter.Find("BtnBack").GetComponent<Button>();
            chapterBack.gameObject.name = "Return from Player Career";
            chapterBack.onClick.AddListener(() => { Hide(); returnToMenu(); });
            resume = AddButton("Continue Player Career", chapter, font, "继续选手生涯", new Vector2(0.28f, .06f), new Vector2(.48f, .12f),
                () => OpenSlot(entries.First(entry => entry.Checkpoint.HasValue)));
            openSaves = AddButton("Open Player Career Saves", chapter, font, "读取选手存档", new Vector2(.52f, .06f),
                new Vector2(.72f, .12f), () => { page = 0; ShowSlots(); });

            story = Rect("Player Career Story", root, Vector2.zero, Vector2.one);
            date = Label("Player Career Date", story, font, "", 28, new Vector2(.08f, .85f), new Vector2(.52f, .92f), TextAnchor.MiddleLeft);
            profile = Label("Player Career Profile", story, font, "", 23, new Vector2(.08f, .46f), new Vector2(.92f, .82f), TextAnchor.UpperLeft);
            var paper = Rect("Player Career Dialogue", story, new Vector2(.08f, .09f), new Vector2(.92f, .44f));
            var image = paper.gameObject.AddComponent<Image>();
            image.sprite = Resources.Load<Sprite>("PlayerCareer/bg_11");
            speaker = Label("Player Career Speaker", paper, font, "", 26, new Vector2(.049f, .72f), new Vector2(.88f, .93f), TextAnchor.MiddleLeft);
            dialogue = Label("Player Career Line", paper, font, "", 28, new Vector2(.13f, .32f), new Vector2(.941f, .75f), TextAnchor.MiddleLeft);
            speaker.color = dialogue.color = new Color(.11f, .10f, .08f);
            speaker.supportRichText = dialogue.supportRichText = profile.supportRichText = false;
            advance = AddButton("Advance Player Career Story", paper, font, "继续", new Vector2(.74f, .064f), new Vector2(.92f, .28f),
                () => Progress(() => career.Advance()));
            advanceCaption = advance.GetComponentInChildren<Text>();
            eveningCoachButton = AddButton("Open Player Career Evening Coach", paper, font, "前往战队基地",
                new Vector2(.15f, .064f), new Vector2(.42f, .28f), OpenEveningCoach);
            noonRoomButton = AddButton("Open Player Career Noon Bedroom", paper, font, "选手宿舍",
                new Vector2(.15f, .064f), new Vector2(.42f, .28f), () => Progress(() => career.Advance(1)));
            freeTimeButton = AddButton("Open Player Career Free Time", paper, font, "外出",
                new Vector2(.44f, .064f), new Vector2(.63f, .28f), OpenFreeTime);
            choices = new[] { AddChoice(0, .05f, .49f), AddChoice(1, .51f, .95f) };
            socialButton = AddButton("Open Player Career Social", story, font, "社交", new Vector2(.67f, .86f),
                new Vector2(.79f, .92f), () =>
                {
                    social ??= new LegacyPlayerCareerSocialView(root, font);
                    social.Show(career);
                });
            AddButton("Return to Player Career Chapters", story, font, "主菜单", new Vector2(.82f, .86f), new Vector2(.92f, .92f), Show);

            playerForm = Load("register_player", root);
            var playerInputs = playerForm.GetComponentsInChildren<InputField>(true);
            (playerName, playerId) = (playerInputs[0], playerInputs[1]);
            playerName.gameObject.name = "Player Career Name";
            playerId.gameObject.name = "Player Career ID";
            playerForm.Find("Image/Title_id").GetComponent<Text>().text = "选手ID";
            playerForm.Find("Image/NameError").gameObject.SetActive(false);
            playerPosition = playerForm.Find("Image/Dropdown").GetComponent<Dropdown>();
            playerPosition.gameObject.name = "Player Career Position";
            playerPosition.ClearOptions();
            playerPosition.AddOptions(Positions.ToList());
            abilityLabels = Enumerable.Range(1, 5).Select(index =>
                playerForm.Find($"Image/AbilityBg/Ability/txt_abilityName{index}").GetComponent<Text>()).ToArray();
            radar = playerForm.Find("Image/AbilityBg/Ability/abilityValue").GetComponent<LegacyPlayerCareerRadar>();
            createPlayer = playerForm.Find("Image/BtnConfirm").GetComponent<Button>();
            createPlayer.gameObject.name = "Create Player Career Player";
            createPlayer.onClick.AddListener(() => Progress(() => career.CreatePlayer(playerName.text, playerId.text, playerPosition.value)));
            playerName.onValueChanged.AddListener(_ => ValidatePlayer());
            playerId.onValueChanged.AddListener(_ => ValidatePlayer());
            playerPosition.onValueChanged.AddListener(ShowAbility);
            AddButton("Close Player Career Registration", playerForm, font, "主菜单", new Vector2(.82f, .86f), new Vector2(.92f, .92f), Show);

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
                teamLogos[index].onClick.AddListener(() => SelectLogo(selected));
                item.gameObject.SetActive(true);
            }
            createTeam = teamForm.Find("Image/BtnConfirm").GetComponent<Button>();
            createTeam.gameObject.name = "Create Player Career Team";
            createTeam.onClick.AddListener(() => Progress(() => career.CreateTeam(teamName.text, LegacyPlayerCareer.Original.logoNames[logoIndex])));
            teamName.onValueChanged.AddListener(_ => ValidateTeam());
            AddButton("Close Player Career Team Registration", teamForm, font, "主菜单", new Vector2(.82f, .86f), new Vector2(.92f, .92f), Show);

            saves = Rect("Player Career Save Slots", root, new Vector2(.19f, .13f), new Vector2(.81f, .86f));
            saves.gameObject.AddComponent<Image>().color = new Color(.089f, .15f, .23f);
            for (int index = 0; index < slotButtons.Length; index++)
            {
                int slot = index;
                float top = .96f - .125f * index;
                slotButtons[index] = AddButton("Player Career Save Slot " + index, saves, font, "",
                    new Vector2(.06f, top - .11f), new Vector2(.94f, top), () => OpenSlot(entries[page * slotButtons.Length + slot]));
            }
            previous = AddButton("Previous Player Career Saves", saves, font, "上一页", new Vector2(.06f, .04f), new Vector2(.29f, .14f),
                () => { page--; ShowSlots(); });
            next = AddButton("Next Player Career Saves", saves, font, "下一页", new Vector2(.32f, .04f), new Vector2(.55f, .14f),
                () => { page++; ShowSlots(); });
            AddButton("Close Player Career Saves", saves, font, "返回", new Vector2(.71f, .04f), new Vector2(.94f, .14f), Show);
            notice = Label("Player Career Notice", root, font, "", 20, new Vector2(.08f, .021f), new Vector2(.94f, .068f), TextAnchor.MiddleLeft);
            Hide();

            Button AddChoice(int index, float min, float max) => AddButton("Player Career Dialogue Choice " + index,
                paper, font, "", new Vector2(min, .065f), new Vector2(max, .28f), () => Progress(() => career.Advance(index)));
        }

        internal void Show()
        {
            career = null;
            root.SetAsLastSibling();
            root.gameObject.SetActive(true);
            SetPanel(chapter);
            notice.text = "";
            try
            {
                entries = LegacyPlayerCareerStore.Discover(directory);
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException)
            {
                entries = Array.Empty<LegacyPlayerCareerStore.Entry>();
                notice.text = "无法读取选手生涯存档。";
            }
            bool allowed = unlocked();
            selectChapter.gameObject.SetActive(true);
            selectChapter.interactable = allowed;
            chapterWarning.gameObject.SetActive(!allowed);
            resume.interactable = entries.Any(entry => entry.Checkpoint.HasValue);
            openSaves.interactable = entries.Count != 0;
        }

        internal void Hide()
        {
            ClosePracticeMatch();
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
            if (qualifierPoints?.TryConfirm() != true && qualifierStory?.TryConfirm() != true &&
                research?.TryConfirm() != true && eveningLadder?.TryConfirm() != true &&
                eveningOpponents?.TryConfirm() != true && eveningCoach?.TryConfirm() != true &&
                settlement?.TryConfirm() != true &&
                bedroom?.TryConfirm() != true && training?.TryConfirm() != true)
                preparation?.ConfirmFromKeyboard();
        }

        internal void SetProfileLoading(Action<Action> loading) => loadProfile = loading;

        private void StartChapter()
        {
            if (!unlocked())
                return;
            WithProfileLoading(() =>
            {
                career = new LegacyPlayerCareer(LegacyPlayerCareerStore.New(directory));
                RenderStory();
            });
        }

        private void ShowSlots()
        {
            SetPanel(saves);
            previous.interactable = page > 0;
            next.interactable = (page + 1) * slotButtons.Length < entries.Count;
            for (int index = 0; index < slotButtons.Length; index++)
            {
                var entry = entries.ElementAtOrDefault(page * slotButtons.Length + index);
                var button = slotButtons[index];
                button.gameObject.SetActive(entry != null);
                if (entry == null)
                    continue;
                button.interactable = entry.Checkpoint.HasValue;
                button.GetComponentInChildren<Text>(true).text = entry.Checkpoint is { } checkpoint ?
                    $"{checkpoint.nickname}   {LegacyPlayerCareer.CareerDateFor(checkpoint):yyyy/MM/dd}" : "选手生涯存档无法读取";
            }
        }

        private void OpenSlot(LegacyPlayerCareerStore.Entry entry)
        {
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
                notice.text = "无法读取该选手生涯。";
            }
        }

        private bool Progress(Func<bool> move)
        {
            try
            {
                if (!move())
                    return false;
                RenderStory();
                return true;
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException)
            {
                notice.text = "选手生涯保存失败，请检查存档目录或其他正在运行的游戏。";
                return false;
            }
        }

        private void RenderStory()
        {
            notice.text = "";
            var node = career.Node;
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
                teamName.SetTextWithoutNotify("");
                SelectLogo(0);
                ValidateTeam();
                return;
            }
            if (node.action is "TrainingPlan" or "TrainingHero" or "TrainingResult" or "ResearchTutorial")
            {
                SetPanel(null);
                training ??= new LegacyPlayerCareerTrainingView(root, font, move => Progress(move), Show);
                notice.transform.SetAsLastSibling();
                training.Show(career);
                return;
            }
            if (node.action == "CalendarFriendlyOpponents")
            {
                OpenEveningOpponents();
                return;
            }
            if (node.action is "PracticeOpponent" or "PracticeLineup" or "PracticePreferences")
            {
                SetPanel(null);
                practice ??= new LegacyPlayerCareerPracticeView(root, font, move => Progress(move), LeavePracticePreparation);
                notice.transform.SetAsLastSibling();
                practice.Show(career);
                return;
            }

            if (node.action == "PracticeTutorial")
            {
                SetPanel(null);
                draft ??= new LegacyPlayerCareerDraftView(root, font, Progress, LeavePracticePreparation, RenderStory);
                notice.transform.SetAsLastSibling();
                draft.Show(career);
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

            if (node.action is "Bedroom" or "BedroomDialogue" or "BedroomRestEffect")
            {
                SetPanel(null, keepBedroom: true);
                bedroom ??= new LegacyPlayerCareerRoomView(root, font, move => Progress(move));
                bedroom.Show(career);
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

            if (node.action is "PracticeResult" or "PracticeNextMorning" or "PracticeNextNoon" or "PracticeNextEvening" or "CareerCalendarTransition")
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

            if (node.action == LegacyPlayerCareer.SettlementLevelUpAction ||
                career.IsQualifierNarrative || career.IsInterviewNarrative || career.IsAprilNarrative)
            {
                SetPanel(null);
                qualifierStory ??= new LegacyPlayerCareerQualifierView(root, font, AdvanceQualifier);
                qualifierStory.Show(career);
                notice.transform.SetAsLastSibling();
                return;
            }

            SetPanel(story);
            string time = career.Date == LegacyPlayerCareer.Original.Starts || LegacyPlayerCareer.IsEvening(node.id) ||
                LegacyPlayerCareer.IsThirdEvening(node.id) || LegacyPlayerCareer.IsCalendarEvening(node.id) ? "  晚上" :
                LegacyPlayerCareer.IsAfternoon(node.id) ? "  中午" : "  上午";
            date.text = career.Date.ToString("yyyy/MM/dd", CultureInfo.InvariantCulture) + time;
            var role = career.PlayerRole;
            var rules = LegacyPlayerCareer.Original;
            profile.text = role == null ? "" :
                $"{career.PlayerNickname}   {career.PlayerName}   {Positions[role.position]}   Lv.{career.SettledMemberLevel(0)}\n资金 {career.Money}   体力 {career.Stamina}/{rules.startingStamina}   天梯 {career.LadderScore}";
            if (career.Date >= new DateTime(2017, 4, 17) || career.CareerFans != 0)
                profile.text += $"   粉丝 {career.CareerFans}";
            if (career.GameExperience(0) > 0)
            {
                profile.text += $"\n选手经验 {career.GameExperience(0)}";
                if (career.LastTrainedHero is { } trained)
                    profile.text += $"   {trained.name}理解 {career.HeroUnderstanding(trained.id)}";
            }
            if (!string.IsNullOrEmpty(career.TeamName))
                profile.text += "\n\n" + career.TeamName + (career.QualifiedForPreliminaries ? $" · {career.QualifierTitle}" : "") +
                    "\n" + string.Join("\n", career.TeamMembers()
                    .Select((id, index) => $"{(index < Positions.Length ? Positions[index] : "替补")}    {(id == 0 ? career.PlayerNickname : career.ActorName(id))}"));
            speaker.text = node.actor == 0 ? "" : career.ActorName(node.actor);
            foreach (var button in choices)
                button.gameObject.SetActive(false);
            bool hasChoices = node.choices is { Length: > 0 };
            advance.gameObject.SetActive(!hasChoices && (node.next.Length > 0 || career.CanAdvanceEveningCalendar));
            eveningCoachButton.gameObject.SetActive(career.CanVisitEveningCoach);
            noonRoomButton.gameObject.SetActive(node.action == "CalendarNoonFree");
            freeTimeButton.gameObject.SetActive(career.CanVisitFreeTime);
            socialButton.gameObject.SetActive(career.HasCalendarDay);
            eveningCoachButton.GetComponentInChildren<Text>().text = career.CoachAppointmentAvailable ? "查看教练预约" : "前往战队基地";
            dialogue.text = node.action switch
            {
                "OpenMap" => "战队基地",
                "Rest" => "在家休息",
                "OpeningComplete" => "战队已经成立。",
                "ThirdNoonFree" or "ThirdEveningFree" => "自由时间",
                "CalendarNoonFree" => $"自由时间　压力 {career.Stress:0.#}/{LegacyPlayerCareer.PlayerStressLimit:0.#}　午休可减轻 20 点压力",
                "AfternoonComplete" => "中午训练和技巧开发教学已经结束。下一项是晚上的训练赛。",
                "PracticeChess" => "训练赛赛前设置已确认。",
                _ => career.Substitute(node.text)
            };
            advanceCaption.text = node.action switch
            {
                "OpenMap" => "前往战队基地", "Rest" => "休息", "OpeningComplete" => "开始午间日程",
                "AfternoonComplete" => "前往晚间训练赛", "ThirdNoonFree" => "选手宿舍",
                "ThirdEveningFree" or "CalendarFriendlyClose" => "休息", "CalendarNoonFree" => "结束自由时间", _ => "继续"
            };
            if (hasChoices)
                for (int index = 0; index < node.choices.Length; index++)
                {
                    choices[index].gameObject.SetActive(true);
                    choices[index].GetComponentInChildren<Text>().text = career.Substitute(node.choices[index]);
                }
        }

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
            draft ??= new LegacyPlayerCareerDraftView(root, font, Progress, LeavePracticePreparation, RenderStory);
            draft.Show(career, review: true);
        }

        private void AdvanceQualifier(int choice)
        {
            if (career.Node.action != "QualifierEndingOptions")
            {
                Progress(() => career.Advance(choice));
                return;
            }
            switch (choice)
            {
                case 0: WithProfileLoading(() => Progress(career.TryRetryQualifier)); break;
                case 1: StartChapter(); break;
                case 2: Hide(); returnToMenu(); break;
            }
        }

        private void OpenEveningCoach()
        {
            SetPanel(null);
            eveningCoach ??= new LegacyPlayerCareerCoachView(root, font,
                OpenEveningLadder, () => Progress(career.TryOpenEveningPracticeOpponents), OpenEveningResearch, OpenCoachRoster, RenderStory);
            if (career.CoachAppointmentAvailable)
                eveningCoach.ShowAppointment(career);
            else
                eveningCoach.Show(career);
            notice.transform.SetAsLastSibling();
        }

        private void OpenCoachRoster()
        {
            SetPanel(null);
            coachRoster ??= new LegacyPlayerCareerCoachRosterView(root, font, ResumeCoachPreparation);
            coachRoster.Show(career.UpcomingScoutOpponent);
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

        private void OpenEveningLadder()
        {
            SetPanel(null);
            eveningLadder ??= new LegacyPlayerCareerEveningLadderView(root, font, OpenEveningCoach)
            {
                SettlementLevelUp = RenderStory
            };
            eveningLadder.Show(career);
            notice.transform.SetAsLastSibling();
        }

        private bool CompleteAbilityAllocation(int[] increases)
        {
            bool reopenLadder = career.ResumeLadderAfterAllocation;
            if (!Progress(() => career.TryFinishQualifierAllocation(increases)))
                return false;
            if (reopenLadder && career.LadderStartBlock == null)
                OpenEveningLadder();
            return true;
        }

        private void OpenEveningOpponents()
        {
            SetPanel(null);
            eveningOpponents ??= new LegacyPlayerCareerEveningOpponentView(root, font,
                id => Progress(() => career.SelectPracticeOpponent(id)), null);
            eveningOpponents.Show(career.EveningOpponents, career.HasDefeatedEveningTeam, career.DailyPracticeRemaining,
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
                    () => Progress(() => career.Advance(1)), OpenEveningCoach,
                    kind => Progress(() => career.TryDine((LegacyPlayerCareer.MealKind)kind)),
                    (site, random) => Progress(() => career.TryStartOuting(site, random)), choice =>
                    {
                        if (Progress(() => career.Advance(choice)) && career.CanVisitFreeTime && !career.InNpcDialogue)
                            freeTime.ReturnToLocation(career);
                    });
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
            saves.gameObject.SetActive(panel == saves);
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
