using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using static ESportsClub.Club.LegacyOpeningScheduleView;
using static ESportsClub.Club.LegacyOpeningBusinessView;

namespace ESportsClub.Club
{
    internal sealed partial class LegacyPlayerCareerFreeTimeView
    {
        private AppointmentView appointment;
        private bool inSceneConversation;
        private AppointmentView Conversation => appointment ??= new AppointmentView(root, phoneFont, advanceOuting);

        private void Ask(string text, Action<int> answer, params string[] choices)
        {
            HideCityReward();
            inSceneConversation = true;
            HideSceneControls();
            Conversation.Ask(text, answer, choices);
        }

        private void LeaveConversation(int choice = 0)
        {
            if (career.CanVisitFreeTime)
                ShowAt(career, selected);
            else
            {
                inSceneConversation = false;
                appointment?.Hide();
                Hide();
                refreshStory?.Invoke();
            }
        }

        private void VisitMentor()
        {
            int scene = selected.id;
            var lesson = career.NextMentorLesson(scene);
            string name = LegacyPlayerCareer.MentorName(scene);
            if (lesson == null)
            {
                Ask(name + "　" + LegacyTitleGameSettings.Localize("本月的方案都给你了。", "You have all my plans for this month."), LeaveConversation);
                return;
            }
            string requirements = career.MentorRequirements(lesson);
            Ask(name + "　" + lesson.Names + "\n" + requirements, answer =>
            {
                if (answer != 0)
                {
                    LeaveConversation();
                    return;
                }
                if (!SaveSceneChoice(() => career.TryLearnMentorLesson(scene, lesson.Id)))
                    return;
                Ask(LegacyTitleGameSettings.Localize("获得训练方案　", "Training plans unlocked   ") + lesson.Names + "\n" +
                    LegacyTitleGameSettings.Localize("下次晨训时可以选择。", "Choose them at your next morning session."), LeaveConversation);
            }, LegacyTitleGameSettings.Localize("我满足条件了", "Check my progress"),
                LegacyTitleGameSettings.Localize("下次再说", "Maybe later"));
        }

        private bool SaveSceneChoice(Func<bool> action)
        {
            try
            {
                if (action())
                    return true;
                Ask(LegacyTitleGameSettings.Localize("还没达到要求，准备好再来吧。", "You haven't met the requirements yet. Come back later."),
                    LeaveConversation);
            }
            catch (Exception error) when (error is System.IO.IOException or UnauthorizedAccessException)
            {
                Ask(LegacyTitleGameSettings.Localize("未能保存，请检查存档目录后重试。", "Could not save. Check the save folder and try again."),
                    LeaveConversation);
            }
            return false;
        }

        // Phone conversations have their own contact, messages and answer sheet.
        // UICareerSNSPhone is the public feed and must not replace these messages.
        private sealed class AppointmentView
        {
            private readonly RectTransform layer, rows, options;
            private readonly GameObject phone;
            private readonly Transform prototype;
            private readonly Text name, level, speech, speakerName;
            private readonly Transform portrait, nameBlock, arrow;
            private readonly List<Transform> bubbles = new();
            private readonly Button advance;
            private readonly Action<int> advanceStory;
            private Action<int> respond;
            private readonly Button[] replies = new Button[4];

            internal AppointmentView(Transform parent, Font font, Action<int> choose)
            {
                advanceStory = choose;
                layer = Rect("Career Appointment", parent, Vector2.zero, Vector2.one);
                phone = LegacyOpeningCareerMenu.Instantiate("PlayerCareer/Coach/appointment", layer,
                    "Original Career Contact Messages", font);
                var content = phone.transform.Find("Appointment/Content");
                name = At(content, "Name");
                level = At(content, "Relation");
                rows = (RectTransform)content.Find("Talk");
                prototype = rows.Find("Item");
                prototype.gameObject.SetActive(false);

                var dialogue = LegacyOpeningCareerMenu.Instantiate("PlayerCareer/Room/dialogue", layer,
                    "Original Career Appointment Dialogue", font);
                var titles = dialogue.transform.Find("SubtitlesGroup");
                portrait = titles.Find("Portrait");
                nameBlock = titles.Find("NameBG");
                speakerName = At(nameBlock, "Name");
                speakerName.resizeTextMaxSize = speakerName.fontSize;
                speakerName.resizeTextMinSize = 14;
                speakerName.resizeTextForBestFit = true;
                arrow = titles.Find("WaitInput");
                speech = At(titles, "Speech");
                speech.name = "Free Time Dialogue";
                speech.resizeTextForBestFit = true;
                speech.resizeTextMinSize = 18;
                speech.resizeTextMaxSize = speech.fontSize;
                speech.supportRichText = true;
                options = (RectTransform)dialogue.transform.Find("DialogueOptionsGroup/Options");
                var original = options.Find("Option");
                for (int i = 0; i < replies.Length; i++)
                {
                    int index = i;
                    Transform item = i == 0 ? original : UnityEngine.Object.Instantiate(original, options, false);
                    var button = replies[i] = item.GetComponent<Button>();
                    LegacyPlayerCareerDialogueOption.Bind(item.gameObject);
                    button.onClick.AddListener(() => respond(index));
                }
                foreach (var graphic in layer.GetComponentsInChildren<Graphic>(true))
                    graphic.raycastTarget = Array.Exists(replies, button => button.targetGraphic == graphic);
                var input = Rect("Advance Free Time Dialogue", layer, Vector2.zero, Vector2.one);
                var hit = input.gameObject.AddComponent<Image>();
                hit.color = Color.clear;
                hit.canvasRenderer.cullTransparentMesh = false;
                advance = input.gameObject.AddComponent<Button>();
                advance.targetGraphic = hit;
                advance.onClick.AddListener(() => respond(0));
            }

            internal void Hide() => layer.gameObject.SetActive(false);

            internal void Show(LegacyPlayerCareer state)
            {
                layer.SetAsLastSibling();
                layer.gameObject.SetActive(true);
                var current = state.ActiveNpcLine;
                var contact = state.ActiveNpcPhone;
                phone.SetActive(contact != null);
                string text = state.NpcLineCopy(state.NpcAppointmentCaption);
                if (contact != null)
                {
                    var pair = state.KnownRelationships().FirstOrDefault(p => p.actor.id == contact.attribute);
                    name.text = pair.actor == null ? state.NpcName(contact.attribute) : state.RelationshipName(pair.actor);
                    level.text = pair.relation.level.ToString();
                    if (!string.IsNullOrEmpty(name.text))
                        text = text.Replace(name.text, "<color=#0089ff>" + name.text + "</color>");
                    ShowMessages(state, contact);
                }
                Display(text, advanceStory, current.choices?.Select(state.NpcLineCopy).ToArray());
                if (contact == null)
                    Speaker(state, state.NpcDialoguePrompt.speaker);
            }

            internal void Ask(string text, Action<int> onAnswer, string[] choices, bool besidePhone = false)
            {
                layer.SetAsLastSibling();
                layer.gameObject.SetActive(true);
                phone.SetActive(false);
                Display(text, onAnswer, choices, besidePhone);
            }

            internal void Speaker(LegacyPlayerCareer state, int id)
            {
                nameBlock.gameObject.SetActive(id != 0);
                speakerName.text = id == 0 ? "" : state.NpcSpeaker(id);
                bool show = id != 0 && advance.gameObject.activeSelf;
                portrait.gameObject.SetActive(show);
                if (show)
                    LegacyPlayerCareerRelationView.SetPortrait(portrait, id);
            }

            internal void ConfigureChoice(int index, string title, bool enabled = true)
            {
                replies[index].name = title;
                replies[index].interactable = enabled;
            }

            private void Display(string text, Action<int> onAnswer, string[] choices, bool besidePhone = false)
            {
                layer.anchorMin = besidePhone ? new Vector2(.26f, 0f) : Vector2.zero;
                nameBlock.gameObject.SetActive(false);
                portrait.gameObject.SetActive(false);
                respond = onAnswer;
                speech.text = text;
                int count = choices?.Length ?? 0;
                arrow.gameObject.SetActive(count == 0);
                advance.gameObject.SetActive(count == 0);
                options.parent.gameObject.SetActive(count > 0);
                for (int i = 0; i < replies.Length; i++)
                {
                    ConfigureChoice(i, "Career Outing Choice " + i);
                    var button = replies[i];
                    button.gameObject.SetActive(i < count);
                    if (i < count)
                    {
                        var caption = button.GetComponentInChildren<Text>(true);
                        caption.text = choices[i];
                        caption.resizeTextMaxSize = caption.fontSize;
                        caption.resizeTextMinSize = 18;
                        caption.resizeTextForBestFit = true;
                    }
                }
                if (count > 0)
                    LayoutRebuilder.ForceRebuildLayoutImmediate(options);
            }

            private void ShowMessages(LegacyPlayerCareer state, LegacyPlayerCareer.NpcLine contact)
            {
                string avatar = contact.attribute switch
                {
                    16 => "PlayerCareer/Coach/head",
                    >= 17 and <= 21 => "PlayerCareer/Practice/player_" + contact.attribute,
                    _ => "PlayerCareer/FreeTime/contact_" + contact.attribute
                };
                var icon = Resources.Load<Sprite>(avatar);
                for (int i = bubbles.Count; i < contact.messages.Length; i++)
                {
                    var bubble = UnityEngine.Object.Instantiate(prototype, rows, false);
                    bubble.name = "Career Contact Message " + i;
                    bubbles.Add(bubble);
                }
                for (int i = 0; i < bubbles.Count; i++)
                {
                    var bubble = bubbles[i];
                    bubble.gameObject.SetActive(i < contact.messages.Length);
                    if (i >= contact.messages.Length)
                        continue;
                    bubble.Find("Icon").GetComponent<Image>().sprite = icon;
                    LegacyPlayerCareerCoachView.SetPhoneMessage(bubble, state.NpcLineCopy(contact.messages[i]));
                }
                LayoutRebuilder.ForceRebuildLayoutImmediate(rows);
            }

            private static Text At(Transform parent, string path) => parent.Find(path).GetComponent<Text>();
        }
    }
}
