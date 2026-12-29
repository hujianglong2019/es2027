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

        // Phone conversations have their own contact, messages and answer sheet.
        // UICareerSNSPhone is the public feed and must not replace these messages.
        private sealed class AppointmentView
        {
            private readonly RectTransform layer, rows, options;
            private readonly GameObject phone;
            private readonly Transform prototype;
            private readonly Text name, level, speech;
            private readonly List<Transform> bubbles = new();
            private readonly Button advance;
            private readonly Button[] replies = new Button[2];

            internal AppointmentView(Transform parent, Font font, Action<int> choose)
            {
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
                titles.Find("Portrait").gameObject.SetActive(false);
                titles.Find("NameBG").gameObject.SetActive(false);
                titles.Find("WaitInput").gameObject.SetActive(true);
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
                    button.name = "Career Outing Choice " + index;
                    button.onClick.AddListener(() => choose(index));
                }
                foreach (var graphic in layer.GetComponentsInChildren<Graphic>(true))
                    graphic.raycastTarget = Array.Exists(replies, button => button.targetGraphic == graphic);
                var input = Rect("Advance Free Time Dialogue", layer, Vector2.zero, Vector2.one);
                var hit = input.gameObject.AddComponent<Image>();
                hit.color = Color.clear;
                hit.canvasRenderer.cullTransparentMesh = false;
                advance = input.gameObject.AddComponent<Button>();
                advance.targetGraphic = hit;
                advance.onClick.AddListener(() => choose(0));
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
                speech.text = text;
                int count = current.choices?.Length ?? 0;
                advance.gameObject.SetActive(count == 0);
                options.parent.gameObject.SetActive(count > 0);
                for (int i = 0; i < replies.Length; i++)
                {
                    var button = replies[i];
                    button.gameObject.SetActive(i < count);
                    if (i < count)
                        button.GetComponentInChildren<Text>(true).text = state.NpcLineCopy(current.choices[i]);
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
