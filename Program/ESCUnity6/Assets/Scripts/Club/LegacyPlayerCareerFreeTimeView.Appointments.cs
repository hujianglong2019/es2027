using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using static ESportsClub.Club.LegacyOpeningScheduleView;
using static ESportsClub.Club.LegacyOpeningBusinessView;
using static ESportsClub.Club.LegacyTitleGameSettings;

namespace ESportsClub.Club
{
    internal sealed partial class LegacyPlayerCareerFreeTimeView
    {
        private AppointmentView appointment;
        private bool inSceneConversation;
        private AppointmentView Conversation => appointment ??= new AppointmentView(root, phoneFont, advanceOuting);

        internal bool TryDialogueShortcut() => appointment?.TryAdvance() == true;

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

        private string MentorCondition(LegacyPlayerCareer.MentorLesson lesson)
        {
            static string Gold(string value) => $"<color=#FFCF39>{value}</color>";
            string tier = LegacyPlayerCareerResearchView.MasteryName(lesson.stars);
            string count = Gold(lesson.count.ToString());
            string Target(LegacyPlayerCareer.TrainingPlan plan)
            {
                string role = career.TrainingPlanClass(plan);
                if (!English)
                {
                    string skill = tier + role + (lesson.common ? "英雄通用技巧" : "英雄专用技巧");
                    return $"{count}个{Gold(skill)}";
                }
                string type = lesson.common ? "class skill" : "hero-specific skill";
                string target = tier + (plan.isAll ? "" : " " + role) + " " + type + (lesson.count == 1 ? "" : "s");
                return $"{count} {Gold(target)}";
            }

            string separator = lesson.anyRole ? Localize("或", " or ") : Localize("和", " and ");
            string skills = string.Join(separator, lesson.plans.Select(Target));
            string attribute = "";
            if (lesson.trait >= 0)
            {
                string name = career.StatusTrait(lesson.trait).Name;
                string trait = Gold(Localize($"社会属性[{name[0]}]", name));
                attribute = Localize($"，并且将{trait}提高到{lesson.rank}级", $" You'll also need level {lesson.rank} in {trait}.");
            }
            return Localize($"如果你能开发{skills}{attribute}，我就能给你提供新的训练方案。",
                $"To earn a new plan, develop {skills}.{attribute}") + "\n" + career.MentorRequirements(lesson);
        }

        private string MentorReceipt(LegacyPlayerCareer.TrainingPlan plan)
        {
            string name = $"<color=#FFCF39>{plan.DisplayName}</color>";
            string usage = Localize($"晨训消耗　行动力 -{plan.stamina}", $"Training cost　Stamina -{plan.stamina}");
            string trait = career.TrainingPlanTraitCost(plan);
            if (trait.Length > 0)
                usage += " · " + trait;
            if (plan.stress != 0)
                usage += Localize($" · 压力 +{plan.stress}", $" · Stress +{plan.stress}");
            string gains = Localize($"下次晨训可选　选手经验 +{plan.exp} · 英雄理解 +{plan.understand}",
                $"Next morning   Player XP +{plan.exp} · Hero knowledge +{plan.understand}");
            return Localize($"解锁训练方案　{name}", $"Training plan unlocked   {name}") + "\n" + gains + "\n" + usage;
        }

        private void VisitMentor()
        {
            int scene = selected.id;
            var lesson = career.NextMentorLesson(scene);
            // Only Zhao Feng speaks with a nameplate and portrait. City coaches use subtitles.
            void Say(string text, Action<int> next, params string[] choices)
            {
                Ask(text, next, choices);
                if (scene == 2)
                    Conversation.Speaker(career, 16);
            }

            bool coach = scene == 2;
            if (lesson == null)
            {
                // June is the last month with lessons. Do not promise an unavailable July lesson.
                string reply = career.Date.Month >= 6
                    ? Localize("本月的方案都给你了。", "You have all my plans for this month.")
                    : coach
                        ? Localize("别太着急，现在还不是时候，下个月再来找我。", "Give it some time. Come see me again next month.")
                        : Localize("下个月再来找我吧，我会给你新的方案。", "Come back next month for a new plan.");
                Say(reply, LeaveConversation);
                return;
            }
            string requirements = MentorCondition(lesson);
            Say(career.MentorGreeting(lesson), _ => Say(requirements, Offer));

            void Offer(int _) => Say(requirements, Answer,
                coach ? Localize("已经开发了", "I'm ready") : Localize("我满足条件了", "I meet the requirements"),
                Localize("下次再说", "Maybe later"));

            void Answer(int answer)
            {
                if (answer != 0)
                {
                    LeaveConversation();
                    return;
                }
                if (!career.CanLearnMentorLesson(lesson))
                {
                    string reply = coach
                        ? Localize("……还没有啊，再努力一下，等你开发了再来找我。", "Not yet. Keep practicing and come back when you're ready.")
                        : Localize("我看一下……不行……你还没有到达标准。", "Let me see… No, you don't meet the requirements yet.");
                    Say(reply + "\n" + career.MentorShortfall(lesson), LeaveConversation);
                    return;
                }
                // Commit both roles together. A partially collected imported pair only needs one receipt.
                var rewards = lesson.plans.Where(plan => !career.OwnsMentorPlan(plan.id)).Select(MentorReceipt).ToArray();
                if (!SaveSceneChoice(() => career.TryLearnMentorLesson(scene, lesson.Id)))
                    return;
                Say(coach
                    ? Localize("……确实有了。那让你看看这个新方案吧！", "You did it! Let me show you this new plan.")
                    : Localize("我看一下……果然……那么你来看看这个特别的方案吧！", "Let's see… You qualify! Take a look at this special plan."),
                    _ => CityLines(() => LeaveConversation(), rewards));
            }
        }

        private bool SaveSceneChoice(Func<bool> action)
        {
            try
            {
                if (action())
                    return true;
                Ask(Localize("还没达到要求，准备好再来吧。", "You haven't met the requirements yet. Come back later."),
                    LeaveConversation);
            }
            catch (Exception error) when (error is System.IO.IOException or UnauthorizedAccessException)
            {
                Ask(Localize("未能保存，请检查存档目录后重试。", "Could not save. Check the save folder and try again."),
                    LeaveConversation);
            }
            return false;
        }

        // Phone conversations have their own contact, messages and answer sheet.
        // UICareerSNSPhone is the public feed and must not replace these messages.
        private sealed class AppointmentView
        {
            private readonly RectTransform layer, rows, options, handset;
            private readonly GameObject phone;
            private readonly Transform prototype, titles;
            private readonly Text name, level, speech, speakerName;
            private readonly Transform portrait, nameBlock, arrow;
            private readonly LegacyPlayerCareerDialogueReveal reveal;
            private readonly List<Transform> bubbles = new();
            private readonly Button advance;
            private readonly Action<int> advanceStory;
            private Action<int> respond;
            private int displayedFrame;
            private float slide;
            internal bool Visible => layer.gameObject.activeInHierarchy;
            private readonly Button[] replies = new Button[4];

            internal AppointmentView(Transform parent, Font font, Action<int> choose)
            {
                advanceStory = choose;
                layer = Rect("Career Appointment", parent, Vector2.zero, Vector2.one);
                phone = LegacyOpeningCareerMenu.Instantiate("PlayerCareer/Coach/appointment", layer,
                    "Original Career Contact Messages", font);
                handset = (RectTransform)phone.transform.Find("Appointment");
                var content = handset.Find("Content");
                name = At(content, "Name");
                level = At(content, "Relation");
                rows = (RectTransform)content.Find("Talk");
                prototype = rows.Find("Item");
                prototype.gameObject.SetActive(false);

                var dialogue = LegacyOpeningCareerMenu.Instantiate("PlayerCareer/Room/dialogue", layer,
                    "Original Career Appointment Dialogue", font);
                titles = dialogue.transform.Find("SubtitlesGroup");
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
                reveal = speech.gameObject.AddComponent<LegacyPlayerCareerDialogueReveal>();
                options = (RectTransform)dialogue.transform.Find("DialogueOptionsGroup/Options");
                var original = options.Find("Option");
                for (int i = 0; i < replies.Length; i++)
                {
                    int index = i;
                    Transform item = i == 0 ? original : UnityEngine.Object.Instantiate(original, options, false);
                    replies[i] = LegacyPlayerCareerTrainingShopView.Choice(item, item.name, () => Answer(index));
                }
                foreach (var graphic in layer.GetComponentsInChildren<Graphic>(true))
                    graphic.raycastTarget = Array.Exists(replies, button => button.targetGraphic == graphic);
                var input = Rect("Advance Free Time Dialogue", layer, Vector2.zero, Vector2.one);
                var hit = input.gameObject.AddComponent<Image>();
                hit.color = Color.clear;
                hit.canvasRenderer.cullTransparentMesh = false;
                advance = input.gameObject.AddComponent<Button>();
                advance.targetGraphic = hit;
                advance.navigation = new Navigation { mode = Navigation.Mode.None };
                advance.onClick.AddListener(() => Answer(0));
            }

            private void Answer(int index)
            {
                // A Space press closing the relationship receipt can open a line
                // before the input module processes that same Submit.
                if (slide < 1f || displayedFrame == Time.frameCount && Input.GetButtonDown("Submit"))
                    return;
                if (reveal.Complete())
                {
                    arrow.gameObject.SetActive(true);
                    return;
                }
                respond(index);
            }

            // Only subtitles accept arbitrary input. The reply list owns its own Submit and arrows.
            internal bool TryAdvance()
            {
                if (!advance.gameObject.activeInHierarchy || slide < 1f || displayedFrame == Time.frameCount)
                    return false;
                Answer(0);
                return true;
            }

            internal void Tick(float delta)
            {
                if (slide < 1f)
                {
                    slide = Mathf.Min(1f, slide + delta);
                    PositionPhone();
                    if (slide == 1f)
                    {
                        titles.gameObject.SetActive(true);
                        reveal.PlayCue();
                        displayedFrame = Time.frameCount;
                    }
                    return;
                }
                if (!reveal.Printing)
                    return;
                reveal.Tick(delta);
                if (!reveal.Printing)
                    arrow.gameObject.SetActive(true);
            }

            // UICareerNPCAppointment.Show moves 600 units over one second before the next subtitle.
            private void PositionPhone() =>
                handset.anchoredPosition = new Vector2(307 - 600 * (1 - slide) * (1 - slide), -14);

            internal void Hide()
            {
                var events = EventSystem.current;
                if (events != null && !events.alreadySelecting &&
                    events.currentSelectedGameObject is { } selected && selected.transform.IsChildOf(layer))
                    events.SetSelectedGameObject(null);
                layer.gameObject.SetActive(false);
            }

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
                Display(text, advanceStory, current.choices?.Select(state.NpcLineCopy).ToArray(),
                    invitation: state.InNpcAppointment, openPhone: state.InNpcAppointment &&
                        contact != null && contact.next.Contains(current.id));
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

            private void Display(string text, Action<int> onAnswer, string[] choices, bool besidePhone = false,
                bool invitation = false, bool openPhone = false)
            {
                layer.anchorMin = besidePhone ? new Vector2(.26f, 0f) : Vector2.zero;
                nameBlock.gameObject.SetActive(false);
                portrait.gameObject.SetActive(false);
                respond = onAnswer;
                displayedFrame = Time.frameCount;
                speech.text = text;
                int count = choices?.Length ?? 0;
                slide = openPhone && count == 0 ? 0f : 1f;
                PositionPhone();
                titles.gameObject.SetActive(slide == 1f);
                reveal.Complete();
                if (invitation && count == 0)
                    reveal.Begin(speech, deferCue: openPhone);
                arrow.gameObject.SetActive(count == 0 && !reveal.Printing);
                advance.gameObject.SetActive(count == 0);
                options.parent.gameObject.SetActive(count > 0);
                for (int i = 0; i < replies.Length; i++)
                {
                    ConfigureChoice(i, "Career Outing Choice " + i);
                    var button = replies[i];
                    button.gameObject.SetActive(i < count);
                    if (i < count)
                    {
                        button.navigation = new Navigation
                        {
                            mode = Navigation.Mode.Explicit,
                            selectOnUp = i > 0 ? replies[i - 1] : null,
                            selectOnDown = i + 1 < count ? replies[i + 1] : null
                        };
                        var caption = button.GetComponentInChildren<Text>(true);
                        caption.text = choices[i];
                        caption.resizeTextMaxSize = caption.fontSize;
                        caption.resizeTextMinSize = 18;
                        caption.resizeTextForBestFit = true;
                    }
                }
                if (count > 0)
                    LayoutRebuilder.ForceRebuildLayoutImmediate(options);
                // Give the original wait arrow and the visible replies a single
                // Submit route. The scene behind this conversation must not receive it.
                var events = EventSystem.current;
                if (events != null && !events.alreadySelecting)
                    events.SetSelectedGameObject(count == 0 ? advance.gameObject : replies[0].gameObject);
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
