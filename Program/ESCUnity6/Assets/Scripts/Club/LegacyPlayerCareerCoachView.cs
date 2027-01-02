using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using static ESportsClub.Club.LegacyOpeningScheduleView;
using Object = UnityEngine.Object;

namespace ESportsClub.Club
{
    internal sealed class LegacyPlayerCareerCoachView
    {
        private readonly RectTransform root, options;
        private readonly Transform phoneMessages, phonePrototype;
        private readonly GameObject phone, portrait, arrow;
        private readonly LegacyPlayerCareerDialogueReveal reveal;
        private readonly Text speech, name, phoneLevel, phoneName;
        private readonly Button next;
        private readonly Button[] choices;
        private readonly List<Transform> messages = new();
        private readonly Sprite head;
        private readonly Action openLadder, openPractice, openResearch, openRoster, close;
        private LegacyPlayerCareer career;
        private string[] lines;
        private int line, displayedFrame;
        private Action afterLine;
        private bool appointment;
        internal bool FromSchedule { get; set; } = true;

        internal LegacyPlayerCareerCoachView(Transform parent, Font font, Action openLadder, Action openPractice,
            Action openResearch, Action openRoster, Action close)
        {
            (this.openLadder, this.openPractice, this.openResearch, this.openRoster, this.close) =
                (openLadder, openPractice, openResearch, openRoster, close);
            root = Rect("Original Player Career Coach Scene", parent, Vector2.zero, Vector2.one);
            var backdrop = Rect("Original Career Base Floor 1", root, Vector2.zero, Vector2.one).gameObject.AddComponent<RawImage>();
            backdrop.texture = Resources.Load<Texture2D>("PlayerCareer/Coach/base");
            backdrop.raycastTarget = false;
            var dialogue = LegacyOpeningCareerMenu.Instantiate("PlayerCareer/Room/dialogue", root,
                "Original Player Career Coach Dialogue", font);
            var subtitles = dialogue.transform.Find("SubtitlesGroup");
            name = At(subtitles, "NameBG/Name");
            speech = At(subtitles, "Speech");
            speech.name = "Player Career Coach Dialogue Line";
            speech.supportRichText = false;
            speech.verticalOverflow = VerticalWrapMode.Overflow;
            reveal = speech.gameObject.AddComponent<LegacyPlayerCareerDialogueReveal>();
            portrait = subtitles.Find("Portrait").gameObject;
            portrait.GetComponent<Image>().sprite = Resources.Load<Sprite>("PlayerCareer/Coach/portrait");
            arrow = subtitles.Find("WaitInput").gameObject;
            var input = Rect("Advance Player Career Coach Dialogue", root, Vector2.zero, Vector2.one);
            var hit = input.gameObject.AddComponent<Image>();
            hit.color = Color.clear;
            hit.canvasRenderer.cullTransparentMesh = false;
            next = input.gameObject.AddComponent<Button>();
            next.targetGraphic = hit;
            next.navigation = new Navigation { mode = Navigation.Mode.None };
            next.onClick.AddListener(NextLine);

            options = (RectTransform)dialogue.transform.Find("DialogueOptionsGroup/Options");
            var original = options.Find("Option");
            choices = new Button[LegacyPlayerCareer.OriginalCoach.choices.Length];
            for (int i = 0; i < choices.Length; i++)
            {
                int index = i;
                Transform item = i == 0 ? original : Object.Instantiate(original, options, false);
                var button = item.GetComponent<Button>();
                button.name = $"Player Career Coach Choice {index}";
                button.onClick.AddListener(() => Choose(index));
                choices[i] = button;
            }
            foreach (var graphic in dialogue.GetComponentsInChildren<Graphic>(true))
                graphic.raycastTarget = Array.Exists(choices, button => button.targetGraphic == graphic);
            phone = LegacyOpeningCareerMenu.Instantiate("PlayerCareer/Coach/appointment", root,
                "Original Player Career Coach Appointment", font);
            var content = phone.transform.Find("Appointment/Content");
            phoneName = At(content, "Name");
            phoneLevel = At(content, "Relation");
            phoneMessages = content.Find("Talk");
            phonePrototype = phoneMessages.Find("Item");
            phonePrototype.gameObject.SetActive(false);
            head = Resources.Load<Sprite>("PlayerCareer/Coach/head");
            foreach (var graphic in phone.GetComponentsInChildren<Graphic>(true))
                graphic.raycastTarget = false;
            phone.transform.SetSiblingIndex(dialogue.transform.GetSiblingIndex());
            Hide();
        }

        internal void Show(LegacyPlayerCareer state) => Show(state, false);

        internal void Show(LegacyPlayerCareer state, bool greet)
        {
            if (!state.CanVisitEveningCoach)
                return;
            Present(state);
            appointment = false;
            phone.SetActive(false);
            // DT_CommonNight_Teamclub starts with statement 2. Only a fresh visit
            // enters it. Closing the ladder or research returns to choices 4.
            var script = LegacyPlayerCareer.OriginalCoach;
            void Menu() => ShowChoices(Format(script.greeting), script.choices);
            if (greet)
                StartLines(new[] { script.greeting }, Menu);
            else
                Menu();
        }

        internal void ShowAppointment(LegacyPlayerCareer state)
        {
            if (state.PendingCoachAppointment is not { } invitation)
                return;
            Present(state);
            appointment = true;
            phone.SetActive(true);
            phoneName.text = state.ActorName(16);
            phoneLevel.text = state.CoachRelationLevel.ToString();
            for (int i = messages.Count; i < invitation.messages.Length; i++)
            {
                var message = Object.Instantiate(phonePrototype, phoneMessages, false);
                message.Find("Icon").GetComponent<Image>().sprite = head;
                messages.Add(message);
            }
            for (int i = 0; i < messages.Count; i++)
            {
                bool shown = i < invitation.messages.Length;
                messages[i].gameObject.SetActive(shown);
                if (shown)
                    SetPhoneMessage(messages[i], Format(invitation.messages[i]));
            }
            LayoutRebuilder.ForceRebuildLayoutImmediate((RectTransform)phoneMessages);
            ShowChoices(Format(invitation.invitation), LegacyPlayerCareer.OriginalCoach.appointmentChoices);
        }

        internal void ResumeAfterRoster(LegacyPlayerCareer state)
        {
            Show(state);
            StartLines(new[] { LegacyPlayerCareer.OriginalCoach.prepare[^1] }, Finish);
        }

        // PracticeMatch spends the attempt before PRACTICE.DIALOG.START01.
        // Only a new booking shows the subtitle. A resumed booking opens the list directly.
        internal void ShowPracticePrompt()
        {
            Present(career);
            StartLines(new[] { LegacyTitleGameSettings.Localize("选择一支战队作为训练对手。",
                "Choose a team as a training opponent.") }, Finish);
            name.transform.parent.gameObject.SetActive(false);
            portrait.SetActive(false);
        }

        internal bool TryConfirm()
        {
            if (!next.gameObject.activeInHierarchy)
                return root.gameObject.activeInHierarchy;
            // A focused uGUI button receives the same Return as the career shortcut.
            if (!Input.GetButtonDown("Submit") || EventSystem.current?.currentSelectedGameObject != next.gameObject)
                NextLine();
            return true;
        }

        internal void Tick(float delta)
        {
            if (FromSchedule || !next.gameObject.activeInHierarchy || displayedFrame == Time.frameCount)
                return;
            if (Input.anyKeyDown && !Input.GetMouseButtonDown(0) &&
                !Input.GetButtonDown("Submit") && !Input.GetButtonDown("Cancel"))
            {
                NextLine();
                return;
            }
            if (!reveal.Printing)
                return;
            reveal.Tick(delta);
            arrow.SetActive(!reveal.Printing);
        }

        internal bool TryClose()
        {
            if (!root.gameObject.activeInHierarchy)
                return false;
            if (appointment)
                Choose(1);
            else
                Finish();
            return true;
        }

        internal void Hide()
        {
            var events = EventSystem.current;
            if (events != null && !events.alreadySelecting &&
                events.currentSelectedGameObject is { } selected && selected.transform.IsChildOf(root))
                events.SetSelectedGameObject(null);
            reveal.Complete();
            lines = null;
            afterLine = null;
            root.gameObject.SetActive(false);
        }

        private void Present(LegacyPlayerCareer state)
        {
            career = state;
            name.text = state.ActorName(16);
            root.SetAsLastSibling();
            root.gameObject.SetActive(true);
            line = 0;
            lines = null;
            afterLine = null;
        }

        private void ShowChoices(string text, string[] labels)
        {
            displayedFrame = Time.frameCount;
            lines = null;
            afterLine = null;
            speech.text = text;
            portrait.SetActive(false);
            name.transform.parent.gameObject.SetActive(!appointment);
            arrow.SetActive(!FromSchedule && !appointment);
            next.gameObject.SetActive(false);
            options.parent.gameObject.SetActive(true);
            for (int i = 0; i < choices.Length; i++)
            {
                var button = choices[i];
                // The released DT_CommonNight_Teamclub has five options. Keep the extra
                // pre-match review from the earlier project accessible through the schedule.
                bool available = i < labels.Length && (i != 1 || appointment || FromSchedule);
                button.gameObject.SetActive(available);
                if (available)
                    button.GetComponentInChildren<Text>(true).text = Format(labels[i]);
                button.interactable = appointment || (i switch
                {
                    1 => openRoster != null,
                    3 => openPractice != null && career.DailyPracticeRemaining > 0,
                    4 => openResearch != null,
                    _ => true
                });
            }
            LayoutRebuilder.ForceRebuildLayoutImmediate(options);
            var visible = Array.FindAll(choices, button => button.isActiveAndEnabled && button.IsInteractable());
            for (int i = 0; i < visible.Length; i++)
                visible[i].navigation = new Navigation
                {
                    mode = Navigation.Mode.Explicit,
                    selectOnUp = i > 0 ? visible[i - 1] : null,
                    selectOnDown = i + 1 < visible.Length ? visible[i + 1] : null
                };
            if (!FromSchedule && visible.Length != 0)
                visible[0].Select();
        }

        private void Choose(int index)
        {
            if (!FromSchedule && displayedFrame == Time.frameCount && Input.GetButtonDown("Submit"))
                return;
            if (appointment)
            {
                if (!career.TryAnswerCoachAppointment(index == 0))
                    return;
                if (index == 0)
                    Show(career, !FromSchedule);
                else
                    Finish();
                return;
            }

            var script = LegacyPlayerCareer.OriginalCoach;
            switch (index)
            {
                case 0: StartLines(script.chat, Finish); break;
                case 1: StartLines(script.prepare[..^1], () => SwitchTo(openRoster)); break;
                case 2: StartLines(script.ladder, () => SwitchTo(openLadder)); break;
                case 3 when career.DailyPracticeRemaining > 0: StartLines(script.friendly, () => SwitchTo(openPractice)); break;
                case 4: SwitchTo(openResearch); break;
                case 5: Finish(); break;
            }
        }

        private void StartLines(string[] copy, Action complete)
        {
            options.parent.gameObject.SetActive(false);
            name.transform.parent.gameObject.SetActive(true);
            portrait.SetActive(true);
            next.gameObject.SetActive(true);
            next.transform.SetAsLastSibling();
            lines = copy;
            line = 0;
            afterLine = complete;
            ShowLine();
        }

        private void ShowLine()
        {
            displayedFrame = Time.frameCount;
            speech.text = Format(lines[line]);
            if (!FromSchedule)
            {
                reveal.Begin(speech);
                next.Select();
            }
            arrow.SetActive(!reveal.Printing);
        }

        private void NextLine()
        {
            if (lines == null || !FromSchedule && displayedFrame == Time.frameCount && Input.GetButtonDown("Submit"))
                return;
            if (reveal.Complete())
            {
                displayedFrame = Time.frameCount;
                arrow.SetActive(true);
                return;
            }
            if (++line < lines.Length)
                ShowLine();
            else
                afterLine();
        }

        private void SwitchTo(Action action)
        {
            if (action == null)
                return;
            Hide();
            action();
        }

        private void Finish()
        {
            Hide();
            close();
        }

        // Unity 6 fonts can need more than the original 50.5 px for two lines.
        // Grow inside the 122 px row, then shrink only unusually long messages.
        internal static void SetPhoneMessage(Transform row, string value)
        {
            var label = At(row, "Text");
            label.supportRichText = false;
            label.text = value;
            label.resizeTextForBestFit = false;
            label.horizontalOverflow = HorizontalWrapMode.Wrap;
            label.verticalOverflow = VerticalWrapMode.Truncate;
            float height = Mathf.Clamp(Mathf.Ceil(label.preferredHeight) + 2, 50.5f, 86);
            label.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, height);
            var bubble = row.Find("Bg (1)") as RectTransform;
            if (bubble != null)
                bubble.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, height + 14.5f);
            label.resizeTextMaxSize = label.fontSize;
            label.resizeTextMinSize = 14;
            label.resizeTextForBestFit = true;
        }

        private string Format(string text) => career.Substitute(LegacyPlayerCareer.CoachCopy(text));
        private static Text At(Transform origin, string path) => origin.Find(path).GetComponent<Text>();
    }
}
