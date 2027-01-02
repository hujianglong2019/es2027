#if ES2027_STANDALONE_CHECK && UNITY_STANDALONE_WIN && !UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace ESportsClub.Club
{
    internal sealed partial class LegacyPlayerCareer
    {
        // Layout samples use a copy of the value-type checkpoint. Never advance or save the sample.
        internal IEnumerable<LegacyPlayerCareer> PhoneLayoutSamples()
        {
            foreach (var node in NpcLines.Value.Values.Where(n => n.kind == "OpenPhone")
                .OrderByDescending(n => n.messages.Length).ThenByDescending(n => n.messages.Sum(m => m.Length)))
            {
                var sample = (LegacyPlayerCareer)MemberwiseClone();
                sample.current.calendar.npcDialogue = new NpcDialogueProgress
                    { npc = node.attribute, scene = 2, line = node.next[0], phone = true };
                yield return sample;
            }
        }
    }

    internal sealed partial class LegacyPlayerCareerView
    {
        internal void PreviewPhoneSample(LegacyPlayerCareer state) => FreeTimeView.ShowNpc(state);
        internal bool AdvanceContactByKey() => FreeTimeView.TryDialogueShortcut();
    }

    public sealed partial class LegacyOpeningPreview
    {
        private static bool CheckCoachCall => Environment.GetCommandLineArgs().Contains("-checkCoachCall");
        private static bool CheckNetbarVisit => Environment.GetCommandLineArgs().Contains("-checkNetbarVisit");

        private static void PrepareContactQueue(string path)
        {
            var input = JsonUtility.FromJson<LegacyPlayerCareer.Checkpoint>(File.ReadAllText(path));
            if (!LegacyPlayerCareer.CanResume(input))
                throw new InvalidDataException("The base appointment checkpoint must load.");
            if (CheckCoachCall || CheckNetbarVisit)
            {
                // Only the isolated PhoneVisit copy is changed. June 21 has Lu Ming's evening shift.
                bool netbar = CheckNetbarVisit;
                bool evening = netbar || Environment.GetCommandLineArgs().Contains("-checkCoachEvening");
                input.node = evening ? "evening3:free" : "calendar:noon:free";
                input.imported.day = input.calendar.dayOffset = netbar ? 72 : 64;
                input.imported.startAtNoon = !evening;
                input.thirdEvening.juneUnlocked = true;
                input.calendar.npcRelations = Array.Empty<LegacyPlayerCareer.NpcRelation>();
                input.calendar.coach = netbar ? default :
                    new LegacyPlayerCareer.CoachProgress { relationLevel = 1, relationValue = 100 };
                if (netbar)
                    input.imported.traits = new[] { 180, 0, 0, 0, 0 };
                input.freeTimeScene = 5;
                if (!LegacyPlayerCareer.CanResume(input))
                    throw new InvalidDataException("The contact check must start from a valid June dorm checkpoint.");
                File.WriteAllText(path, JsonUtility.ToJson(input));
                return;
            }
            input.calendar.npcRelations = new[]
            {
                new LegacyPlayerCareer.NpcRelation { npc = 12, level = 1, points = 100 },
                new LegacyPlayerCareer.NpcRelation { npc = 18, level = 1, points = 100 }
            };
            if (!LegacyPlayerCareer.CanResume(input))
                throw new InvalidDataException("Check both pending appointments before travel.");
            input.freeTimeScene = 5;
            if (!LegacyPlayerCareer.CanResume(input))
                throw new InvalidDataException("The noon appointment must allow a dorm origin.");
            File.WriteAllText(path, JsonUtility.ToJson(input));
            var slot = LegacyPlayerCareerStore.Discover(Application.persistentDataPath)
                .Single(entry => entry.Store.FileName == Path.GetFileName(path));
            if (!slot.Checkpoint.HasValue)
                throw new InvalidDataException("The invitation queue must survive the first write.");

            // This fixture predates imported personality traits. Only missing and empty are equivalent.
            var check = slot.Checkpoint.Value;
            if (check.imported?.traits == null || check.imported.traits.Length != 0)
                throw new InvalidDataException("Expected the legacy fixture to re-save with an empty traits array.");
            foreach (var traits in new[] { new int[4], new int[6], new[] { 0, -1, 0, 0, 0 }, new[] { 0, 0, 0, 0, int.MaxValue } })
            {
                check.imported.traits = traits;
                if (LegacyPlayerCareer.CanResume(check))
                    throw new InvalidDataException("Malformed nonempty traits must still fail validation.");
            }
        }

        private LegacyPlayerCareerDialogueReveal InvitationText() =>
            GetComponentsInChildren<LegacyPlayerCareerDialogueReveal>().SingleOrDefault(r => r.name == "Free Time Dialogue");

        private IEnumerable WaitForInvitation(Action<bool, string> require, bool finish = true)
        {
            float deadline = Time.realtimeSinceStartup + 12f;
            while (Time.realtimeSinceStartup < deadline)
            {
                if (InvitationText() is { } text && (!finish || !text.Printing))
                {
                    require(text.transform.parent.Find("WaitInput").gameObject.activeSelf == !text.Printing,
                        "The invitation arrow should only appear after the subtitle finishes.");
                    yield break;
                }
                yield return null;
            }
            require(false, "The invitation did not finish its phone entrance or subtitle.");
        }

        private IEnumerable InspectContactQueue(LegacyPlayerCareer career, string path, bool restart,
            Action<string> press, Func<string, Button> button, Func<string, IEnumerable> capture, Action<bool, string> require)
        {
            string Location() => GetComponentsInChildren<Text>().Single(t => t.name == "Free Time Location").text;
            LegacyPlayerCareer Reload()
            {
                var slot = LegacyPlayerCareerStore.Discover(Application.persistentDataPath)
                    .Single(entry => entry.Store.FileName == Path.GetFileName(path));
                return new LegacyPlayerCareer(slot.Store, slot.Store.Load());
            }
            if (CheckNetbarVisit)
            {
                bool AtCafe() => Location() == LegacyPlayerCareer.FreeTimeCopy("网吧") &&
                    button("Talk to Career NPC 0")?.GetComponentInChildren<Text>().text == career.NpcName(13);
                string before = File.ReadAllText(path);
                if (!restart)
                {
                    for (int step = 0; step < 2; step++)
                    {
                        press("Back to Free Time Map");
                        yield return new WaitForSecondsRealtime(1.05f);
                    }
                    foreach (var step in capture("NetbarCity")) yield return step;
                    press("Career Map Site 6");
                    foreach (var step in capture("NetbarVisit")) yield return step;
                    require(AtCafe() && File.ReadAllText(path) == before,
                        "The café must open on Lu Ming's evening without saving mere travel.");
                    press("Talk to Career NPC 0");
                    for (int line = 0; line < 8 && button("Advance Free Time Dialogue") != null; line++)
                    {
                        yield return null;
                        press("Advance Free Time Dialogue");
                    }
                    foreach (var step in capture("NetbarChoice")) yield return step;
                    var pending = Reload();
                    require(pending.InNpcDialogue && pending.SavedFreeTimeLocation?.id == 6 &&
                        pending.ActiveNpcLine.choices is { Length: 2 } &&
                        button("Career Outing Choice 1")?.GetComponentInChildren<Text>().text ==
                            LegacyTitleGameSettings.Localize("还好吧，我还不是很累。", "I'm fine. I'm not that tired yet."),
                        "Both choices and the evening café must survive a reload.");
                    press("Career Outing Choice 1");
                    yield return null;
                    press("Advance Free Time Dialogue");
                }
                else
                {
                    foreach (var step in capture("NetbarReload")) yield return step;
                    require(AtCafe(), "Continue must return to Lu Ming at the café.");
                    press("Exit Career Free Time");
                    yield return null;
                    press("Open Player Career Free Time");
                }
                foreach (var step in capture("NetbarReturn")) yield return step;
                var saved = Reload();
                require(AtCafe() && !saved.InNpcDialogue && saved.SavedFreeTimeLocation?.id == 6 &&
                    saved.Date == new DateTime(2017, 6, 21) && !saved.IsNoonFreeTime &&
                    (!restart || File.ReadAllText(path) == before),
                    "Declining and opening the schedule must keep the same evening and visitor.");
                yield break;
            }
            if (CheckCoachCall)
            {
                bool accept = !Environment.GetCommandLineArgs().Contains("-checkCoachDecline");
                int venue = career.IsNoonFreeTime ? 4 : 2;
                if (!restart)
                {
                    require(career.InNpcAppointment && career.NpcDialogueScene == 5 &&
                        Reload().InNpcAppointment, "Start the coach notice in the dorm and preserve it on reload.");
                    foreach (var step in WaitForInvitation(require)) yield return step;
                    press("Advance Free Time Dialogue");
                    foreach (var step in WaitForInvitation(require)) yield return step;
                    foreach (var step in capture("CoachMessage")) yield return step;
                    require(career.ActiveNpcPhone?.attribute == 16 && Reload().ActiveNpcPhone?.attribute == 16 &&
                        InvitationText().GetComponent<Text>().text.IndexOf(
                            LegacyPlayerCareer.FreeTimeCopy(career.IsNoonFreeTime ? "城市赛场" : "战队基地"),
                            StringComparison.OrdinalIgnoreCase) >= 0, "Show Zhao Feng and the correct meeting place.");
                    press("Advance Free Time Dialogue");
                    foreach (var step in capture("CoachReply")) yield return step;
                    require(Reload().ActiveNpcLine.choices.Length == 2 && button("Career Outing Choice 1") != null,
                        "Both replies must survive reloading the invitation.");
                    press("Career Outing Choice " + (accept ? 0 : 1));
                }
                foreach (var step in capture("CoachArrival")) yield return step;
                var loaded = Reload();
                var answer = JsonUtility.FromJson<LegacyPlayerCareer.Checkpoint>(File.ReadAllText(path)).calendar.coach;
                require(!career.InNpcDialogue && !loaded.InNpcDialogue && !loaded.TryStartNpcAppointment() &&
                    answer.response == (accept ? 1 : 2) && answer.notifiedLevel == 1 && answer.responseDay == 64 &&
                    loaded.IsNoonFreeTime == !Environment.GetCommandLineArgs().Contains("-checkCoachEvening") &&
                    loaded.SavedFreeTimeLocation?.id == (accept ? venue : 5) &&
                    Location() == loaded.SavedFreeTimeLocation.DisplayName,
                    "Answer once, reopen in the correct room and keep the current period.");
                var action = accept && career.IsNoonFreeTime
                    ? GetComponentsInChildren<Button>().SingleOrDefault(b => b.name.StartsWith("Talk to Career NPC ",
                        StringComparison.Ordinal) && b.GetComponentInChildren<Text>().text == career.NpcName(16))
                    : button(accept ? "Enter Free Time Activity" : "Use Original Player Career Computer");
                require(action != null, "Return to a usable coach or dorm action.");
                if (restart && accept)
                {
                    press(action.name);
                    if (!career.IsNoonFreeTime)
                        AdvanceCoachLine(press);
                    foreach (var step in capture("CoachTalk")) yield return step;
                    require(career.IsNoonFreeTime ? career.InNpcDialogue && !career.InNpcAppointment :
                        button("Player Career Coach Choice 5") != null, "Meet the coach without repeating his invitation.");
                }
                yield break;
            }
            if (!restart)
            {
                require(career.InNpcAppointment && !career.NpcDialoguePhone, "Open the most recent contact first.");
                foreach (var step in WaitForInvitation(require)) yield return step;
                require(playerCareer.AdvanceContactByKey(), "A keyboard press should open the phone from the notice.");
                var handset = GetComponentsInChildren<Transform>().Single(t => t.name == "Original Career Contact Messages")
                    .Find("Appointment") as RectTransform;
                require(handset.anchoredPosition == new Vector2(-293, -14) && InvitationText() == null,
                    "Keep the subtitle hidden while the phone is entering.");
                string entering = File.ReadAllText(path);
                press("Advance Free Time Dialogue");
                require(!playerCareer.AdvanceContactByKey() && File.ReadAllText(path) == entering,
                    "Clicking or pressing a key during the entrance must not answer a call.");
                foreach (var step in WaitForInvitation(require)) yield return step;
                require(handset.anchoredPosition == new Vector2(307, -14) && File.ReadAllText(path) == entering,
                    "The original phone settles before the message advances.");
                foreach (var step in capture("First")) yield return step;
                require(career.ActiveNpcPhone?.attribute == 18, "IceSword should be the first sender.");
                string before = File.ReadAllText(path);
                var senders = new HashSet<int>();
                int groups = 0, messages = 0;
                foreach (var sample in career.PhoneLayoutSamples())
                {
                    var contact = sample.ActiveNpcPhone;
                    playerCareer.PreviewPhoneSample(sample);
                    yield return null;
                    Canvas.ForceUpdateCanvases();
                    var bubbles = GetComponentsInChildren<Transform>().Where(t =>
                        t.name.StartsWith("Career Contact Message ", StringComparison.Ordinal)).ToArray();
                    require(bubbles.Length == contact.messages.Length, "Do not leave bubbles from a previous message.");
                    if (senders.Add(contact.attribute))
                        foreach (var step in capture("Sender" + contact.attribute)) yield return step;
                    foreach (var row in bubbles)
                    {
                        var label = row.Find("Text").GetComponent<Text>();
                        require(row.Find("Icon").GetComponent<Image>().sprite != null && label.text.Length > 0 &&
                            !label.text.Contains("{") && label.cachedTextGenerator.characterCountVisible >= label.text.Length,
                            $"Missing text or avatar for {contact.id} in {row.name}.");
                        var corners = new Vector3[4];
                        label.rectTransform.GetWorldCorners(corners);
                        var camera = label.GetComponentInParent<Canvas>().worldCamera;
                        foreach (var corner in corners)
                        {
                            var point = RectTransformUtility.WorldToScreenPoint(camera, corner);
                            require(point.x >= 0 && point.y >= 0 && point.x <= Screen.width && point.y <= Screen.height,
                                "Message text outside the screen for " + contact.id);
                        }
                    }
                    groups++;
                    messages += bubbles.Length;
                }
                require(groups == 45 && messages == 97 && senders.Count == 10 && File.ReadAllText(path) == before,
                    "Every original phone layout must render without a write.");
                Debug.Log($"Career phone layouts checked: {senders.Count} contacts, {groups} groups, {messages} messages.");
                playerCareer.PreviewPhoneSample(career);
                foreach (var step in WaitForInvitation(require, false)) yield return step;
                // Use the real selection from the incoming call. The second
                // invitation below still takes the pointer route through arrival.
                var events = EventSystem.current;
                GameObject Focus(string name)
                {
                    var selected = events.currentSelectedGameObject;
                    require(selected != null && selected == button(name)?.gameObject &&
                        selected.GetComponent<Button>().IsInteractable(), $"Expected focus on {name}, got {selected}.");
                    return selected;
                }
                void Submit(string name) => ExecuteEvents.Execute(Focus(name), new BaseEventData(events),
                    ExecuteEvents.submitHandler);
                void Move(string name, MoveDirection direction) => ExecuteEvents.Execute(Focus(name),
                    new AxisEventData(events) { moveDir = direction }, ExecuteEvents.moveHandler);
                require(InvitationText().Printing, "Start printing after the phone arrives.");
                yield return null;
                Submit("Advance Free Time Dialogue");
                require(!InvitationText().Printing && File.ReadAllText(path) == before &&
                    button("Career Outing Choice 0") == null, "The first Submit completes the line without answering.");
                yield return null;
                Submit("Advance Free Time Dialogue");
                yield return null;
                string pending = File.ReadAllText(path);
                require(!playerCareer.AdvanceContactByKey(), "A non-Submit key must not pick an invitation reply.");
                Move("Career Outing Choice 0", MoveDirection.Down);
                Move("Career Outing Choice 1", MoveDirection.Up);
                Move("Career Outing Choice 0", MoveDirection.Down);
                Move("Career Outing Choice 1", MoveDirection.Down);
                require(career.ActiveNpcPhone?.attribute == 18 && File.ReadAllText(path) == pending,
                    "Moving between replies must not answer an invitation.");
                Submit("Career Outing Choice 1");
                foreach (var step in WaitForInvitation(require)) yield return step;
                foreach (var step in capture("Notice")) yield return step;
                Focus("Advance Free Time Dialogue");
                require(career.InNpcAppointment && !career.NpcDialoguePhone && career.NpcDialogueScene == 5,
                    "Decline at the dorm and show the next unhandled call.");
                press("Advance Free Time Dialogue");
                foreach (var step in WaitForInvitation(require)) yield return step;
                foreach (var step in capture("Message")) yield return step;
                require(career.ActiveNpcPhone?.attribute == 12, "Luo Han must be second in the queue.");
                press("Advance Free Time Dialogue");
                require(handset.anchoredPosition == new Vector2(307, -14), "A reminder must not reopen the phone.");
                foreach (var step in WaitForInvitation(require)) yield return step;
                foreach (var step in capture("Reminder")) yield return step;
                press("Advance Free Time Dialogue");
                foreach (var step in capture("Reply")) yield return step;
                press("Career Outing Choice 0");
                foreach (var step in capture("Arrival")) yield return step;
                require(career.NpcArrival == 4, "Accepting must travel to the visitor's actual venue.");
            }
            else
                foreach (var step in capture("Arrival")) yield return step;
            var checkpoint = JsonUtility.FromJson<LegacyPlayerCareer.Checkpoint>(File.ReadAllText(path));
            require(career.CanVisitFreeTime && !career.InNpcDialogue && checkpoint.freeTimeScene == 4 &&
                checkpoint.calendar.npcRelations.All(n => n.invitedThrough == n.level) &&
                Location() == LegacyPlayerCareer.FreeTimeCopy("城市赛场"), "Resume at the arena without duplicate invitations.");
            var visitor = GetComponentsInChildren<Button>().Single(b => b.name.StartsWith("Talk to Career NPC ",
                StringComparison.Ordinal) && b.GetComponentInChildren<Text>().text == career.NpcName(12));
            if (!restart)
                yield break;
            press(visitor.name);
            foreach (var step in capture("Talk")) yield return step;
            require(career.InNpcDialogue && career.NpcDialogueScene == 4 && !career.InNpcAppointment,
                "The accepted invitation must lead to the actual arena conversation.");
        }
    }
}
#endif
