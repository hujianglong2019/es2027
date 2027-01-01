using System;
using System.Globalization;
using System.Linq;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using static ESportsClub.Club.LegacyOpeningScheduleView;
using static ESportsClub.Club.LegacyTitleGameSettings;
using Object = UnityEngine.Object;

namespace ESportsClub.Club
{
    // UICareerTutorialSkill has three panels, followed by fourteen UICareerResearch panels.
    // Several panels share a card for multiple lines. The four Next prompts are transient
    // selections, so old checkpoints still use the same twenty dialogue offsets.
    internal sealed class LegacyPlayerCareerResearchLesson
    {
        private readonly RectTransform root, room, clock, coach, options, introduction, steps;
        private readonly Transform matchCard;
        private readonly Text mapExitCaption;
        private readonly Button[] choices;
        private readonly Button advance;
        private readonly Text counter;
        private readonly Font font;
        private readonly Action<Func<bool>> save;
        private LegacyPlayerCareerResearchView workbench;
        private LegacyPlayerCareer state;
        private RectTransform frame, focus, card;
        private Button command;
        private Text hint;
        private LegacyPlayerCareerDialogueReveal reveal;
        private int opened;
        private bool showNext;
        private bool Choosing => state.ResearchStep is 4 or 8 or 13 or 16;
        private bool Pointing => Choosing || state.ResearchStep is 2 or 3;
        internal bool Open => root.gameObject.activeInHierarchy;

        internal LegacyPlayerCareerResearchLesson(Transform parent, Font font, Action<Func<bool>> save)
        {
            this.font = font;
            this.save = save;
            root = Rect("Player Career Research Tutorial", parent, Vector2.zero, Vector2.one);
            room = Rect("Research Training Room", root, Vector2.zero, Vector2.one);
            room.gameObject.AddComponent<RawImage>().texture = Resources.Load<Texture2D>("PlayerCareer/Coach/base");
            clock = Load("FreeTime/scene_time", "Lesson Clock", room);
            clock.Find("icon").GetComponent<Image>().sprite =
                Resources.LoadAll<Sprite>("PlayerCareer/CareerUI2").First(sprite => sprite.name == "icon_training");
            foreach (var text in clock.GetComponentsInChildren<Text>(true))
                LegacyPlayerCareerHeroCatalogView.Fit(text);
            var contacts = Load("FreeTime/scene_npcs", "Lesson Contacts", room);
            coach = (RectTransform)contacts.Find("Item");
            coach.gameObject.SetActive(true);
            LegacyPlayerCareerHeroCatalogView.Fit(coach.Find("Text").GetComponent<Text>());
            coach.anchoredPosition = new Vector2(10, 0);
            coach.Find("Image").GetComponent<Image>().sprite = Resources.Load<Sprite>("PlayerCareer/FreeTime/visit_16");
            coach.Find("Icon_relation_levelup").gameObject.SetActive(false);
            coach.Find("Icon_talk").gameObject.SetActive(true);

            matchCard = LegacyPlayerCareerFreeTimeView.CreateMatchCard(room, font, "Lesson Next Match");
            matchCard.GetComponent<Button>().enabled = false;
            var mapExit = LegacyPlayerCareerFreeTimeView.CreateMapExit(room, font, "Lesson Map Exit");
            mapExit.enabled = false;
            mapExitCaption = mapExit.GetComponentInChildren<Text>(true);
            LegacyPlayerCareerHeroCatalogView.Fit(mapExitCaption);

            var dialogue = Load("Room/dialogue", "Lesson Coach Menu", room);
            dialogue.Find("SubtitlesGroup").gameObject.SetActive(false);
            options = (RectTransform)dialogue.Find("DialogueOptionsGroup/Options");
            options.parent.gameObject.SetActive(true);
            var template = options.Find("Option").GetComponent<Button>();
            choices = new Button[5];
            for (int i = 0; i < choices.Length; i++)
                choices[i] = i == 0 ? template : Object.Instantiate(template, options, false);
            introduction = Load("Research/lesson_room", "Original Career Training Guide", root);
            steps = Load("Research/lesson_skill", "Original Career Skill Guide", root);
            foreach (var guide in new[] { introduction, steps })
            {
                guide.anchorMin = Vector2.zero;
                guide.anchorMax = Vector2.one;
                guide.offsetMin = guide.offsetMax = Vector2.zero;
                foreach (Transform page in guide)
                    page.gameObject.SetActive(false);
            }

            // Preserve the original stacking. Only the highlighted target can act through
            // the overlay, and a new control cannot inherit keyboard focus from a prior page.
            var mask = Rect("Lesson Input Mask", root, Vector2.zero, Vector2.one);
            mask.gameObject.AddComponent<Image>().color = Color.clear;
            var hit = Rect("Advance Player Career Research Tutorial", root, Vector2.one * .5f, Vector2.one * .5f);
            var surface = hit.gameObject.AddComponent<Image>();
            surface.color = Color.clear;
            advance = hit.gameObject.AddComponent<Button>();
            advance.targetGraphic = surface;
            advance.transition = Selectable.Transition.None;
            advance.navigation = new Navigation { mode = Navigation.Mode.None };
            advance.onClick.AddListener(Continue);
            counter = Caption("Player Career Research Step", new Vector2(.90f, .932f), new Vector2(.985f, .98f));

            RectTransform Load(string path, string title, Transform host) =>
                (RectTransform)LegacyOpeningCareerMenu.Instantiate("PlayerCareer/" + path, host, title, font).transform;
            Text Caption(string title, Vector2 min, Vector2 max)
            {
                var text = Rect(title, root, min, max).gameObject.AddComponent<Text>();
                text.font = font;
                text.fontSize = 20;
                text.alignment = TextAnchor.MiddleCenter;
                text.raycastTarget = false;
                text.gameObject.AddComponent<Shadow>();
                return text;
            }
        }

        internal void Hide()
        {
            workbench?.Hide();
            root.gameObject.SetActive(false);
        }

        internal void Show(LegacyPlayerCareer career)
        {
            state = career;
            int line = state.ResearchStep;
            showNext = false;
            root.gameObject.SetActive(true);
            root.SetAsLastSibling();
            room.gameObject.SetActive(line < 4);
            counter.rectTransform.anchorMin = new Vector2(line < 4 ? .62f : .90f, .932f);
            counter.rectTransform.anchorMax = new Vector2(line < 4 ? .705f : .985f, .98f);
            command = null;
            if (line < 4)
                ShowCoach(line);
            else
            {
                workbench ??= new LegacyPlayerCareerResearchView(root, font, () => { });
                command = workbench.ShowLesson(career, line);
            }
            counter.text = $"{line + 1} / {LegacyPlayerCareer.Training.tutorial.Length}";
            ShowStep();
        }

        private void ShowCoach(int line)
        {
            LegacyPlayerCareerFreeTimeView.RefreshNextMatch(matchCard, state);
            var locations = LegacyPlayerCareer.FreeTime.locations;
            int parent = locations.Single(place => place.id == 2).parent;
            mapExitCaption.text = locations.Single(place => place.id == parent).DisplayName;
            var date = state.Date;
            void Set(string path, string value) => clock.Find(path).GetComponent<Text>().text = value;
            Set("date", date.ToString("MM/dd", CultureInfo.InvariantCulture));
            Set("week", English ? date.ToString("ddd", CultureInfo.InvariantCulture) :
                "星期" + "日一二三四五六"[(int)date.DayOfWeek]);
            Set("time", Localize("中午", "Noon"));
            Set("location", Localize("训练室", "Training room"));
            Set("Status/League", Localize("初创战队", "Startup team"));
            Set("Status/Ladder", Localize($"天梯{state.LadderScore}分", $"Ladder {state.LadderScore}"));
            Set("Status/Stamina", $"{state.Stamina}/{LegacyPlayerCareer.Original.startingStamina}");
            Set("SNS/Title", state.CareerSocialTitle);
            Set("SNS/Level", state.CareerSocialLevel.ToString(CultureInfo.InvariantCulture));
            Set("Btn_esc/Text", "ESC");
            coach.Find("Text").GetComponent<Text>().text = Localize("教练", "Coach");
            options.parent.parent.gameObject.SetActive(line == 3);
            string[] labels = English
                ? new[] { "Talk", "Play ranked tonight", "Scrim tonight", "Develop hero skills", "Nothing" }
                : new[] { "交谈", "今晚进行天梯练习", "今晚进行战队训练赛", "开发新的英雄技巧", "没什么" };
            for (int i = 0; i < choices.Length; i++)
                choices[i].GetComponentInChildren<Text>(true).text = labels[i];
        }

        private void ShowStep()
        {
            EventSystem.current?.SetSelectedGameObject(null);
            opened = Time.frameCount;
            int line = state.ResearchStep;
            int index = line switch
            {
                < 2 => 1, 2 => 2, 3 => 3,
                4 => showNext ? 2 : 1,
                < 8 => 3, 8 => showNext ? 5 : 4,
                < 13 => 6, 13 => showNext ? 8 : 7,
                < 16 => 9, 16 => showNext ? 11 : 10,
                _ => line - 5
            };
            if (frame != null)
                frame.gameObject.SetActive(false);
            var guide = line < 4 ? introduction : steps;
            guide.SetAsLastSibling();
            frame = (RectTransform)guide.Find("Step" + index);
            frame.gameObject.SetActive(true);
            frame.anchoredPosition = Vector2.zero;
            card = (RectTransform)frame.Find("Animation");
            focus = (RectTransform)frame.Find("TargetRect");
            var bg = card.Find("bg");
            var speech = (bg.Find("TextContent") ?? bg.Find("Player Career Research Line")).GetComponent<Text>();
            speech.name = "Player Career Research Line";
            speech.text = showNext ? Localize("点击下一步。", "Select Next.") : LessonText(line);
            speech.fontSize = 20;
            speech.resizeTextForBestFit = true;
            speech.resizeTextMinSize = 17;
            speech.resizeTextMaxSize = 20;
            speech.rectTransform.anchoredPosition = new Vector2(445, -70);
            speech.rectTransform.sizeDelta = new Vector2(365, 111);
            hint = bg.Find("TextContent2").GetComponent<Text>();
            hint.text = Pointing ? Localize("请点击高亮部分", "Select the highlighted area.") :
                Localize("按任意键继续", "Press any key to continue");
            hint.rectTransform.anchoredPosition = new Vector2(445, -148);
            hint.rectTransform.sizeDelta = new Vector2(370, 50);
            hint.resizeTextForBestFit = true;
            hint.resizeTextMinSize = 14;
            hint.resizeTextMaxSize = 18;
            hint.enabled = false;
            reveal = speech.GetComponent<LegacyPlayerCareerDialogueReveal>() ??
                speech.gameObject.AddComponent<LegacyPlayerCareerDialogueReveal>();
            reveal.Begin(speech);
            root.Find("Lesson Input Mask").SetAsLastSibling();
            advance.transform.SetAsLastSibling();
            counter.transform.SetAsLastSibling();
            Canvas.ForceUpdateCanvases();
            FitTarget();
        }

        private void FitTarget()
        {
            var panel = (RectTransform)advance.transform;
            frame.Find("Cover").gameObject.SetActive(false);
            focus.gameObject.SetActive(Pointing);
            var bounds = frame.rect;
            if (!Pointing)
            {
                panel.sizeDelta = bounds.size;
                panel.anchoredPosition = Vector2.zero;
            }
            else
            {
                RectTransform item = state.ResearchStep switch
                {
                    2 => coach,
                    3 => (RectTransform)choices[3].transform,
                    _ => (RectTransform)command.transform
                };
                var corners = new Vector3[4];
                item.GetWorldCorners(corners);
                Vector2 min = frame.InverseTransformPoint(corners[0]);
                Vector2 max = frame.InverseTransformPoint(corners[2]);
                Vector2 center = (min + max) * .5f;
                // The research type panel deliberately outlines the whole row in the original.
                if (state.ResearchStep == 13 && !showNext)
                    center.x = 0;
                var delta = center - focus.anchoredPosition;
                var pointer = (RectTransform)card.Find("Arrow");
                if (pointer != null)
                    pointer.anchoredPosition += delta;
                focus.anchoredPosition = center;
                panel.anchoredPosition = center;
                panel.sizeDelta = focus.sizeDelta;
            }
            Vector2 lo = panel.anchoredPosition - panel.sizeDelta * .5f;
            Vector2 hi = panel.anchoredPosition + panel.sizeDelta * .5f;
            Side("Top", bounds.xMin, hi.y, bounds.xMax, bounds.yMax);
            Side("Bottom", bounds.xMin, bounds.yMin, bounds.xMax, lo.y);
            Side("Left", bounds.xMin, lo.y, lo.x, hi.y);
            Side("Right", hi.x, lo.y, bounds.xMax, hi.y);

            void Side(string part, float left, float bottom, float right, float top)
            {
                var side = (RectTransform)frame.Find("Cover_" + part);
                side.gameObject.SetActive(Pointing);
                side.anchoredPosition = new Vector2(left + right, top + bottom) * .5f;
                side.sizeDelta = new Vector2(Mathf.Max(0, right - left), Mathf.Max(0, top - bottom));
            }
        }

        internal void Tick()
        {
            if (!Open) return;
            reveal.Tick(Time.unscaledDeltaTime);
            hint.enabled = !reveal.Printing;
            if (Time.frameCount == opened || Pointing || !Input.anyKeyDown ||
                Input.GetMouseButtonDown(0) || Input.GetKeyDown(KeyCode.Return) ||
                Input.GetKeyDown(KeyCode.KeypadEnter) || Input.GetKeyDown(KeyCode.Escape))
                return;
            Continue();
        }

        internal bool TryConfirm()
        {
            if (!Open) return false;
            if (Time.frameCount != opened) Continue();
            return true;
        }

        private void Continue()
        {
            if (!Open) return;
            if (!Pointing && reveal.Complete())
            {
                hint.enabled = true;
                return;
            }
            if (Choosing && !showNext)
            {
                if (!command.isActiveAndEnabled || !command.IsInteractable()) return;
                command.onClick.Invoke();
                command = workbench.LessonNext;
                showNext = true;
                ShowStep();
                return;
            }
            if (showNext && !command.IsInteractable()) return;
            save(() => state.AdvanceResearchTutorial());
        }

        private static string LessonText(int line)
        {
            if (English) return ResearchEnglish[line];
            return line switch
            {
                4 => "开发英雄技巧需要消耗英雄理解。先选中这位英雄。",
                5 => "英雄技巧分为多个等级。等级越高，技巧越强。",
                18 => "正式研发时，点击确定即可消耗理解并获得技巧。这次只是演示。",
                _ => LegacyPlayerCareer.Training.tutorial[line]
            };
        }

        // Keep the original step indices so a language change can resume any saved lesson.
        private static readonly string[] ResearchEnglish =
        {
            "Today we'll learn how to develop hero skills.",
            "Mastering hero skills is one of the things that sets a pro apart.",
            "In the training room at night, select my portrait.",
            "Choose Develop hero skills.",
            "Let's use this hero to see how much hero knowledge you need.",
            "Skills come in tiers. Higher tiers give you stronger abilities.",
            "They also cost more hero knowledge to develop.",
            "You can unlock advanced skills by challenging other teams and through other activities.",
            "For now, select the first tier.",
            "The main skill types are burst, melee, ranged and support.",
            "Each type can counter other types.",
            "A hero can develop only the types they support.",
            "The hero's attack type determines whether a skill deals physical or magic damage.",
            "Select the first skill type.",
            "You can add a special effect to each hero skill.",
            "You'll earn these effects through other activities.",
            "Let's choose this effect.",
            "You can now preview the finished skill.",
            "In regular research, Confirm spends knowledge and grants the skill. This is a demo.",
            "That's it! Try different combinations as you grow as a player."
        };
    }
}
