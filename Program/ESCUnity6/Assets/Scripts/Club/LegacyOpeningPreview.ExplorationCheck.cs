#if ES2027_STANDALONE_CHECK && UNITY_STANDALONE_WIN && !UNITY_EDITOR
using System;
using System.Collections;
using System.IO;
using System.Linq;
using ESportsClub.Simulation;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace ESportsClub.Club
{
    public sealed partial class LegacyOpeningPreview
    {
        private IEnumerable InspectShops(LegacyPlayerCareer career, string phase, string path,
            Action<string> press, Func<string, Button> button, Func<string, IEnumerable> capture, Action<bool, string> require)
        {
            const string next = "Advance Free Time Dialogue", enter = "Enter Free Time Activity",
                first = "Career Outing Choice 0", second = "Career Outing Choice 1";
            bool books = phase is "BookVisit" or "SocialFeed";
            ScrollRect timeline = null;
            void ScrollToOldest()
            {
                var viewport = timeline.viewport;
                var events = EventSystem.current;
                var pointer = new PointerEventData(events)
                {
                    position = RectTransformUtility.WorldToScreenPoint(timeline.GetComponentInParent<Canvas>().worldCamera,
                        viewport.TransformPoint(viewport.rect.center)),
                    scrollDelta = new Vector2(0, -120)
                };
                var hits = new System.Collections.Generic.List<RaycastResult>();
                events.RaycastAll(pointer, hits);
                require(hits.Count > 0 && ExecuteEvents.ExecuteHierarchy(hits[0].gameObject, pointer,
                    ExecuteEvents.scrollHandler) == timeline.gameObject, "The phone must receive wheel input through the visible row.");
            }
            void RequireOldest()
            {
                var viewport = timeline.viewport;
                var last = (RectTransform)timeline.content.GetChild(LegacyPlayerCareer.CareerSocialHistoryLimit - 1);
                var lower = viewport.InverseTransformPoint(last.TransformPoint(last.rect.min));
                var upper = viewport.InverseTransformPoint(last.TransformPoint(last.rect.max));
                require(last.gameObject.activeInHierarchy && Mathf.Abs(timeline.verticalNormalizedPosition) < .02f &&
                    lower.y >= viewport.rect.yMin - 1 && upper.y <= viewport.rect.yMax + 1 && upper.y > lower.y,
                    "The oldest post must be fully inside the phone after a fast wheel scroll.");
            }
            string before = File.ReadAllText(path);
            int funds = career.Money, knowledge = career.OutingTrait(1);
            LegacyPlayerCareer Reopen()
            {
                var entry = LegacyPlayerCareerStore.Discover(Application.persistentDataPath)
                    .Single(item => item.Store.FileName == Path.GetFileName(path));
                return new LegacyPlayerCareer(entry.Store, entry.Store.Load());
            }

            require(button("Finish Career Free Time") != null, "Open the original scene directly from the schedule.");
            yield return null;
            press("Back to Free Time Map");
            yield return null;
            if (phase == "SocialFeed")
            {
                press("Career Map Site 5");
                yield return null;
                press("Open Free Time Social");
                yield return new WaitForSecondsRealtime(1.1f);
                foreach (var step in capture("Dorm")) yield return step;
                press("Close Player Career Social");
                yield return null;
                require(button("Use Original Player Career Computer") != null && button("Use Original Player Career Bed") != null,
                    "Closing the feed must restore the dorm actions.");
                foreach (var step in capture("DormReturn")) yield return step;
                press("Back to Free Time Map");
                yield return null;
            }
            press("Back to Free Time Map");
            yield return null;
            press("Career Map Site " + (books ? 8 : 9));
            yield return null;
            if (phase == "SocialFeed")
            {
                yield return new WaitForSecondsRealtime(1.05f);
                foreach (var step in capture("Map")) yield return step;
                press("Open Free Time Social");
                yield return null;
                var close = button("Close Player Career Social");
                var phone = (RectTransform)close.transform.parent.Find("SNS");
                require(phone.anchoredPosition.x < 307 && button("Career Map Site 14") == null &&
                    button("Open Free Time Social") == null, "A district must hide its controls while sliding in.");
                yield return new WaitForSecondsRealtime(.2f);
                foreach (var step in capture("Opening")) yield return step;
                yield return new WaitForSecondsRealtime(1f);
                require(phone.anchoredPosition == new Vector2(307, -14) &&
                    Mathf.Abs(((RectTransform)close.transform).anchoredPosition.x) < .1f,
                    "The social phone or return control stopped moving before the original destination.");
                foreach (var step in capture("Window")) yield return step;
                var scroll = timeline = phone.Find("Scroll View").GetComponent<ScrollRect>();
                var notices = career.CareerSocialHistory.ToArray();
                require(notices.Length == 10 && phone.Find("Info/IconBg/Icon").GetComponent<Image>().sprite ==
                    Resources.Load<Sprite>("PlayerCareer/Practice/player_0") &&
                    phone.Find("Info/Title").GetComponent<Text>().text == career.CareerSocialTitle,
                    "Use the protagonist portrait and the current social title.");
                for (int i = 0; i < notices.Length; i++)
                {
                    var row = scroll.content.GetChild(i);
                    var post = notices[i];
                    var date = LegacyPlayerCareer.Original.Starts.AddDays(2 + post.day).AddSeconds(post.second);
                    require(row.Find("Time").GetComponent<Text>().text == LegacyTitleGameSettings.FormatShortDate(date, true),
                        "Social times follow the player's date order.");
                    var body = row.Find(post.level == 0 ? "Notice/Text" : "LevelChange/Title").GetComponent<Text>();
                    string expected = post.level == 0 ? LegacyPlayerCareer.SocialPost(post.post) :
                        LegacyPlayerCareer.SocialTitle(post.level);
                    require(body.gameObject.activeInHierarchy && body.text == expected &&
                        body.cachedTextGenerator.characterCountVisible >= expected.Replace("\n", "").Length,
                        $"Keep the complete social post or level title in row {i}.");
                    if (post.level == 0)
                    {
                        var label = (RectTransform)row.Find("Notice/Fans");
                        float bottom = body.rectTransform.TransformPoint(body.rectTransform.rect.min).y;
                        require(bottom >= label.TransformPoint(label.rect.max).y - 1, "Post must clear its fan count.");
                    }
                }
                ScrollToOldest();
                foreach (var step in capture("Oldest")) yield return step;
                RequireOldest();
                playerCareer.ExitPracticeMatch();
                yield return null;
                require(button("Career Map Site 14") != null && button("Close Player Career Social") == null,
                    "The Escape handler must reveal the original shopping district.");
                press("Open Free Time Social");
                yield return new WaitForSecondsRealtime(1.1f);
                foreach (var step in capture("Reopened")) yield return step;
                require(scroll.verticalNormalizedPosition > .98f, "Reopen at the newest social notice.");
                press("Close Player Career Social");
                yield return null;
                require(button("Career Map Site 14") != null && before == File.ReadAllText(path),
                    "Restore the selected mall district with no writes.");
                foreach (var step in capture("Return")) yield return step;
            }
            press("Career Map Site " + (books ? 14 : 11));
            foreach (var step in capture("Site")) yield return step;
            for (int visit = 0; visit < 2; visit++)
            {
                press(enter);
                foreach (var step in capture(visit == 0 ? "Intro" : "Return")) yield return step;
                for (int line = 0; line < 5; line++)
                {
                    press(next);
                    yield return null;
                }
                foreach (var step in capture("Options" + visit)) yield return step;
                if (books)
                {
                    var reopened = Reopen();
                    require(reopened.Node is LegacyPlayerCareer.OutingNode prompt && reopened.OutingCopy(prompt) ==
                        LegacyTitleGameSettings.Localize("要参加读书交流会吗？", "Join the book club meeting?"),
                        "The book club prompt must be readable after a reload.");
                    if (visit == 0)
                    {
                        press(second);
                        yield return null;
                        press(next);
                    }
                    else
                        press(first);
                }
                else if (visit == 0)
                {
                    press("Open Career Restaurant Shop");
                    var shop = button("Close Career Goods").transform.parent.GetComponent<CanvasGroup>();
                    require(shop != null && shop.alpha < 1f, "Begin the store transition on entry.");
                    yield return new WaitForSecondsRealtime(.25f);
                    foreach (var step in capture("FadingIn")) yield return step;
                    yield return new WaitForSecondsRealtime(.4f);
                    require(shop.alpha == 1f, "Finish the store transition.");
                    foreach (var step in capture("Shop")) yield return step;
                    if (phase == "FoodUse")
                    {
                        foreach (var step in InspectFood(career, path, Reopen, press, button, capture, require))
                            yield return step;
                        string soldOut = File.ReadAllText(path);
                        while (playerCareer.EnteringScene) yield return null;
                        press(enter);
                        yield return null;
                        for (int i = 0; i < 5; i++)
                        {
                            press(next);
                            yield return null;
                        }
                        foreach (var step in capture("SoldOut")) yield return step;
                        require(button("Open Career Restaurant Shop")?.GetComponentInChildren<Text>().text ==
                            LegacyTitleGameSettings.Localize("特殊盒饭", "Special lunch boxes"),
                            "Keep the Friday special in the dialogue after the last box is sold.");
                        press("Open Career Restaurant Shop");
                        yield return null;
                        require(button("Close Career Goods") == null && button(enter) != null &&
                            career.IsNoonFreeTime && File.ReadAllText(path) == soldOut,
                            "An empty shop should return to the restaurant without another transaction.");
                        yield break;
                    }
                    press("Close Career Goods");
                    yield return null;
                    press("Cancel Career Lunch");
                }
                else
                    press("Order Career Lunch");
                yield return null;
                if (visit == 0)
                {
                    require(career.Money == funds && career.IsNoonFreeTime &&
                        (books || before == File.ReadAllText(path)), "Cancel without spending money or time.");
                    require(button(enter) != null, "Return to the same shop after cancelling the offer.");
                    foreach (var step in capture("Cancelled")) yield return step;
                    if (!books)
                    {
                        press("Back to Free Time Map");
                        yield return null;
                        press("Career Map Site 12");
                        yield return null;
                        float deadline = Time.realtimeSinceStartup + 5;
                        while (playerCareer.EnteringScene && Time.realtimeSinceStartup < deadline)
                            yield return null;
                        require(!playerCareer.EnteringScene && button(enter) != null,
                            "The noodle shop must finish sliding its staff and action buttons into view.");
                        foreach (var step in capture("NoodleShop")) yield return step;
                    }
                }
            }

            Transform bookReward = null;
            if (books)
            {
                bookReward = GetComponentsInChildren<Transform>().Single(t => t.name == "Career City Reward");
                require(bookReward.Find("Value").gameObject.activeInHierarchy &&
                    bookReward.Find("Value/Value").GetComponent<Text>().text == "-50G",
                    "Show the book club admission fee on the original cash panel.");
            }
            foreach (var step in capture("Paid")) yield return step;
            require(Reopen().Money == funds - 50, "Reopen after a single payment.");
            if (books)
            {
                for (int i = 0; i < 3; i++)
                {
                    press(next);
                    yield return null;
                }
                foreach (var step in capture("Discussion")) yield return step;
                if (phase == "SocialFeed")
                {
                    int fans = career.CareerFans;
                    press(second);
                    yield return null;
                    for (int step = 0; step < 12 && !career.OutingPhone; step++)
                    {
                        press(next);
                        yield return null;
                    }
                    int award = career.CareerFans - fans;
                    require(career.OutingPhone && award is >= 45 and <= 54 && !string.IsNullOrEmpty(career.OutingPost) &&
                        career.OutingTrait(1) == knowledge + 5 && button("Close Player Career Social") == null,
                        "The actual social branch must award one post, fans and five knowledge.");
                    var pending = File.ReadAllText(path);
                    press(next);
                    require(pending == File.ReadAllText(path), "Tapping before the phone arrives consumed the dialogue.");
                    yield return new WaitForSecondsRealtime(1.1f);
                    foreach (var step in capture("Post")) yield return step;
                    require(timeline.gameObject.activeInHierarchy && timeline.verticalNormalizedPosition > .98f &&
                        button("Close Player Career Social") == null, "A story post starts at the top with no standalone back button.");
                    ScrollToOldest();
                    foreach (var step in capture("PostHistory")) yield return step;
                    RequireOldest();
                    require(pending == File.ReadAllText(path),
                        "Reading history must not advance the story or repeat the reward.");
                    for (int step = 0; step < 12 && career.InOuting; step++)
                    {
                        press(button(first) != null ? first : next);
                        yield return null;
                    }
                    var restored = Reopen();
                    require(restored.CareerFans == fans + award && restored.Money == funds - 50 &&
                        !restored.InOuting && !restored.IsNoonFreeTime && restored.OutingTrait(1) == knowledge + 5,
                        "Leaving the social feed must neither repeat the reward nor lose it after reload.");
                    foreach (var step in capture("End")) yield return step;
                    Debug.Log($"Career social post restored with +{award} fans, +5 knowledge and one 50G fee.");
                    yield break;
                }
                press(first);
                yield return null;
                press(next);
                require(Reopen().OutingTrait(1) == knowledge + 10 && bookReward.Find("Ability").gameObject.activeInHierarchy &&
                    GetComponentsInChildren<Text>().Any(t => t.name == "Free Time Dialogue" &&
                        t.text.Contains(LegacyTitleGameSettings.Localize("提升 10", "increased by 10"))),
                    "The book club must display and grant its trait reward once.");
                foreach (var step in capture("Reward")) yield return step;
            }
            else
                require(Reopen().ActiveMeal?.kind == LegacyPlayerCareer.MealKind.Noodles, "Restore the noodle scene.");
            for (int i = 0; i < 8 && (career.InOuting || career.ActiveMeal != null); i++)
            {
                if (career.Node.action == "MealBenefit" || career.Node.id == career.ActiveMeal?.ReceiptId)
                    foreach (var step in capture("Receipt")) yield return step;
                press(next);
                yield return null;
            }
            foreach (var step in capture("End")) yield return step;
            var loaded = Reopen();
            require(loaded.Money == funds - 50 && !loaded.InOuting && loaded.ActiveMeal == null && !loaded.IsNoonFreeTime,
                "One activity must consume exactly one free slot.");
        }
        private static IEnumerable InspectDorm(LegacyPlayerCareer career, string phase, string path,
            Action<string> press, Func<string, Button> button, Func<string, IEnumerable> capture, Action<bool, string> require)
        {
            const string bed = "Use Original Player Career Bed", pc = "Use Original Player Career Computer";
            var before = File.ReadAllText(path);
            bool computer = phase is "DormPC" or "NightPC" or "NightPCReload";
            bool evening = phase.StartsWith("Night", StringComparison.Ordinal);
            bool reload = phase is "NightPCReload" or "NightBedReload";
            int day = career.CareerDayOffset;
            float stress = career.Stress;
            int[] traits = Enumerable.Range(0, 5).Select(career.OutingTrait).ToArray();
            if (reload)
            {
                var source = JsonUtility.FromJson<LegacyPlayerCareer.Checkpoint>(before);
                var prior = source.calendar.eveningRests;
                require(career.InEveningDorm && source.calendar.eveningRoom == "stress" && prior.Length == 1 &&
                    !career.CanVisitFreeTime && !career.CanVisitEveningCoach && !career.TryBeginDormActivity(computer),
                    "Reload the result in the bedroom without another activity or a second reward.");
                source.calendar.eveningRests = prior.Concat(prior).ToArray();
                require(!LegacyPlayerCareer.CanResume(source), "Reject a duplicate evening receipt.");
                source.calendar.eveningRests = null;
                require(!LegacyPlayerCareer.CanResume(source), "Do not invent a receipt when resuming the result.");
                source.calendar.eveningRoom = null;
                require(LegacyPlayerCareer.CanResume(source), "Reconstruct the state just before the evening reward.");
                var active = LegacyPlayerCareerStore.Discover(Application.persistentDataPath)
                    .Single(item => item.Store.FileName == Path.GetFileName(path));
                var previous = new LegacyPlayerCareer(active.Store, source);
                stress = previous.Stress;
                traits = Enumerable.Range(0, 5).Select(previous.OutingTrait).ToArray();
            }
            else
            {
                if (phase == "DormNap")
                {
                    press("Exit Career Free Time");
                    yield return null;
                    press("Open Player Career Noon Bedroom");
                }
                else
                {
                    require(button("Finish Career Free Time") != null, "Open the original scene directly from the schedule.");
                    yield return null;
                    press("Back to Free Time Map");
                    yield return null;
                    press("Career Map Site 5");
                }
                foreach (var step in capture("Room")) yield return step;
                require(button(bed).transform.Find("Image").GetComponent<Image>().sprite.name == "icon_bed" &&
                    button(pc).transform.Find("Image").GetComponent<Image>().sprite.name == "icon_computer" &&
                    button("Talk to Career NPC 0") == null, "The dorm must have its two original item buttons.");
                if (phase == "DormForum")
                {
                    require(career.CanBrowseForum, "The forum visitor is due in the dorm on this date.");
                    press(pc);
                    foreach (var step in capture("Menu")) yield return step;
                    require(button("Career Outing Choice 3") != null, "Forum, relaxation, manual save and exit.");
                    press("Career Outing Choice 0");
                    foreach (var step in capture("Post")) yield return step;
                    require(career.InNpcDialogue && career.NpcDialogueScene == 5 &&
                        !string.IsNullOrEmpty(career.ActiveNpcLine.text) && File.ReadAllText(path) != before,
                        "Open the forum story on the scheduled Saturday.");
                    press("Advance Free Time Dialogue");
                    foreach (var step in capture("Thread")) yield return step;
                    yield break;
                }
                if (computer)
                {
                    press(pc);
                    foreach (var step in capture("Menu")) yield return step;
                    require(!career.CanBrowseForum && !career.TryBrowseForum() && button("Career Outing Choice 3") == null &&
                        File.ReadAllText(path) == before, "Do not open the forum before the visitor arrives.");
                    press("Career Outing Choice 2");
                    foreach (var step in capture("MenuBack")) yield return step;
                    require(button(pc) != null && File.ReadAllText(path) == before, "Leaving the computer spends no time.");
                    press(pc);
                    yield return null;
                    press("Career Outing Choice 1");
                    foreach (var step in capture("Slots")) yield return step;
                    press("Close Player Career Computer Saves");
                    yield return null;
                    press("Career Outing Choice 1");
                    yield return null;
                    var prior = LegacyPlayerCareerStore.Discover(Application.persistentDataPath);
                    const string slotName = "Player Career Computer Slot ";
                    const string confirmSave = "Confirm Player Career Computer Save";
                    const string cancelSave = "Cancel Player Career Save Confirmation";
                    var list = button(slotName + "0").GetComponentInParent<ScrollRect>();
                    Button[] Rows() => list.content.GetComponentsInChildren<Button>()
                        .Where(row => row.name.StartsWith(slotName, StringComparison.Ordinal)).ToArray();
                    bool Empty(Button row) => row.interactable && !row.transform.Find("Panel").gameObject.activeSelf;
                    var destinations = Rows();
                    require(destinations.Length >= 20 && destinations[19].transform.Find("Number/Text")
                        .GetComponent<Text>().text == "20" && destinations.Any(row => !row.interactable &&
                            row.transform.Find("Panel").gameObject.activeSelf), "Offer twenty slots and protect the active file.");
                    var destination = destinations.Last(Empty);
                    int number = Array.IndexOf(destinations, destination) + 1;
                    void Reveal()
                    {
                        Canvas.ForceUpdateCanvases();
                        list.StopMovement();
                        float y = -((RectTransform)destination.transform).anchoredPosition.y;
                        float limit = list.content.rect.height - list.viewport.rect.height;
                        require(limit > 0 && list.verticalScrollbar.gameObject.activeInHierarchy, "A long save list must scroll.");
                        float delta = Mathf.Min(y, limit) - list.content.anchoredPosition.y;
                        ExecuteEvents.Execute(list.gameObject, new PointerEventData(EventSystem.current)
                            { scrollDelta = Vector2.down * (delta / list.scrollSensitivity) }, ExecuteEvents.scrollHandler);
                    }
                    Reveal();
                    foreach (var step in capture("LastEmpty")) yield return step;
                    if (!destination.transform.Find("select").gameObject.activeSelf) ClickStandalone(destination);
                    yield return null;
                    press(confirmSave);
                    foreach (var step in capture("CancelSave")) yield return step;
                    press(cancelSave);
                    yield return null;
                    require(destination.transform.Find("select").gameObject.activeSelf &&
                        LegacyPlayerCareerStore.Discover(Application.persistentDataPath).Count == prior.Count &&
                        File.ReadAllText(path) == before, "Cancellation keeps the selected empty slot and writes nothing.");
                    press(confirmSave);
                    foreach (var step in capture("Confirm")) yield return step;
                    press("Write Player Career Computer Save");
                    foreach (var step in capture("Saved")) yield return step;
                    var slots = LegacyPlayerCareerStore.Discover(Application.persistentDataPath);
                    require(slots.Count == prior.Count + 1 && slots[0].Store.FileName != career.SaveFileName &&
                        slots[0].Store.Load().node == (evening ? "evening3:free" : "calendar:noon:free") &&
                        slots[0].Checkpoint.Value.freeTimeScene == 5 && slots[0].Checkpoint.Value.manualSlot == number &&
                        File.ReadAllText(path) == before,
                        "A manual copy must preserve the room and not replace the active save or spend time.");
                    press("Advance Free Time Dialogue");
                    yield return null;
                    press("Career Outing Choice 1");
                    foreach (var step in capture("ReopenSlots")) yield return step;
                    require(destination.transform.Find("Panel").gameObject.activeInHierarchy &&
                        Rows().First(Empty).transform.Find("select").gameObject.activeSelf,
                        "The copy stays in place and the first free slot is selected.");
                    Reveal();
                    foreach (var step in capture("LastFilled")) yield return step;
                    ClickStandalone(destination);
                    yield return null;
                    press(confirmSave);
                    foreach (var step in capture("Overwrite")) yield return step;
                    press("Write Player Career Computer Save");
                    yield return null;
                    var updated = LegacyPlayerCareerStore.Discover(Application.persistentDataPath);
                    require(updated.Count == slots.Count && updated[0].Store.FileName == slots[0].Store.FileName &&
                        updated[0].Store.Load().manualSlot == number && File.ReadAllText(path) == before,
                        "Overwrite only the chosen copy, without changing the active autosave.");
                    press("Advance Free Time Dialogue");
                    yield return null;
                    press("Career Outing Choice 0");
                    foreach (string stepName in new[] { "game", "news", "movies", "relaxed" })
                    {
                        yield return null;
                        require(career.RoomNode.id == "calendar:noon:rest-computer-" + stepName,
                            "Computer relaxation must preserve the original order of events.");
                        foreach (var step in capture("Unwind-" + stepName)) yield return step;
                        press("Advance Player Career Rest");
                    }
                }
                else
                {
                    press(bed);
                    foreach (var step in capture("Offer")) yield return step;
                    press("Career Outing Choice 1");
                    yield return null;
                    require(File.ReadAllText(path) == before, "Cancelling a nap must not spend lunch.");
                    press(bed);
                    yield return null;
                    press("Career Outing Choice 0");
                    foreach (var step in capture("Nap")) yield return step;
                    press("Advance Player Career Rest");
                }
            }
            yield return null;
            var bedroom = GameObject.Find("Original Player Career Bedroom").transform;
            var effect = bedroom.Cast<Transform>().Single(t => t.Find("Ability/ProgressText") != null);
            var ability = effect.Find("Ability");
            var relief = effect.Find("Value");
            var entry = LegacyPlayerCareerStore.Discover(Application.persistentDataPath)
                .Single(item => item.Store.FileName == Path.GetFileName(path));
            var loaded = new LegacyPlayerCareer(entry.Store, entry.Store.Load());
            var receipt = loaded.RoomReceipt;
            require(receipt.day == day && Mathf.Approximately(loaded.Stress, Mathf.Max(0f, stress - (computer ? 10 : 30))) &&
                (computer ? receipt.dorm == LegacyPlayerCareer.DormActivity.Computer && receipt.gain == 3 &&
                    loaded.OutingTrait(receipt.trait) == traits[receipt.trait] + 3 :
                    receipt.dorm == LegacyPlayerCareer.DormActivity.Nap && receipt.gain == 0),
                "Check original bed and computer effects after reopening the slot.");
            if (evening && !reload)
            {
                require(loaded.InEveningDorm && loaded.RoomNode.id == "calendar:noon:rest-stress" &&
                    receipt.priorLadderGames == loaded.LadderHistory.Count, "Save the evening reward before its animation.");
                foreach (var step in capture("SavedResult")) yield return step;
                yield break;
            }
            if (computer)
            {
                require(LegacyPlayerCareer.TraitBar(29) == (0, 29, 30) &&
                    LegacyPlayerCareer.TraitBar(30) == (1, 0, 60) &&
                    LegacyPlayerCareer.TraitBar(90) == (2, 0, 90) &&
                    LegacyPlayerCareer.TraitBar(180) == (3, 0, 120) &&
                    LegacyPlayerCareer.TraitBar(300) == (3, 120, 120),
                    "Trait levels must roll over correctly at the cap and at each level boundary.");
                var bar = ability.Find("ProgressBar/Progress").GetComponent<RectTransform>();
                var count = ability.Find("ProgressText").GetComponent<Text>();
                var status = loaded.StatusTrait(receipt.trait);
                require(ability.gameObject.activeInHierarchy && !relief.gameObject.activeSelf &&
                    bedroom.GetComponentsInChildren<Text>().Any(t => t.text.Contains(status.Name)),
                    "The original trait result and localized dialogue must precede stress relief.");
                float finish = Time.realtimeSinceStartup + 4f;
                while (count.text != $"{status.Available}/{status.Span}" && Time.realtimeSinceStartup < finish)
                    yield return null;
                require(count.text == $"{status.Available}/{status.Span}" &&
                    Mathf.Abs(bar.rect.width / ((RectTransform)bar.parent).rect.width -
                        (float)status.Available / status.Span) < .001f,
                    "The original progress strip must match the saved trait total.");
                foreach (var step in capture("Attribute")) yield return step;
                if (LegacyTitleGameSettings.English)
                    press("Advance Player Career Rest");
                else
                    while (ability.gameObject.activeInHierarchy && Time.realtimeSinceStartup < finish + 2f)
                        yield return null;
            }
            require(relief.gameObject.activeInHierarchy && !ability.gameObject.activeSelf &&
                relief.Find("Title").GetComponent<Text>().text == LegacyTitleGameSettings.Localize("压力减少", "Stress relief") &&
                relief.Find("Value").GetComponent<Text>().text == (-loaded.RestStressRelief).ToString("0.#;-0.#;0",
                    System.Globalization.CultureInfo.InvariantCulture), "Missing separate stress result.");
            foreach (var step in capture("Effect")) yield return step;
            float deadline = Time.realtimeSinceStartup + 6f;
            if (evening)
            {
                while (relief.gameObject.activeInHierarchy && Time.realtimeSinceStartup < deadline)
                    yield return null;
                require(career.InEveningDorm && career.RoomNode.id == "calendar:noon:rest-stress" &&
                    !relief.gameObject.activeInHierarchy && File.ReadAllText(path) == before,
                    "Fading the stress panel must not consume the subtitle or award the result again.");
                foreach (var step in capture("Receipt")) yield return step;
                press("Advance Player Career Rest");
            }
            while (career.RoomNode.id == "calendar:noon:rest-stress" && Time.realtimeSinceStartup < deadline)
                yield return null;
            require(career.RoomNode.id == "calendar:noon:rest-time", "Missing passage of time after resting.");
            foreach (var step in capture("Time")) yield return step;
            press("Advance Player Career Rest");
            foreach (var step in capture("Return")) yield return step;
            if (evening)
            {
                var tomorrow = entry.Store.Load();
                require(tomorrow.calendar.dayOffset == day + 1 && string.IsNullOrEmpty(tomorrow.calendar.eveningRoom) &&
                    tomorrow.freeTimeScene == 0 && tomorrow.calendar.eveningRests.Length == 1 &&
                    LegacyPlayerCareer.CanResume(tomorrow), "The next morning must reload with a single night reward.");
            }
            require(career.CareerDayOffset == day + (evening ? 1 : 0) && !career.IsNoonFreeTime &&
                Mathf.Approximately(career.Stress, loaded.Stress) &&
                (!computer || career.OutingTrait(receipt.trait) == loaded.OutingTrait(receipt.trait)),
                "Move to the next period without a second reward.");
        }

        // Calendar and original-import fixtures are only reachable through CheckStandalone.
        private IEnumerable PlayManualLadder(LegacyPlayerCareer career, bool team, Action<string> press,
            Func<string, Button> button, Func<string, IEnumerable> capture, Action<bool, string> require)
        {
            string mode = team ? "Team" : "Player";
            press("Player Career Ladder Control " + mode);
            yield return null;
            for (int page = 1; page <= 3 && button("Confirm Chess Tutorial") != null; page++)
            {
                foreach (var step in capture("Guide" + page)) yield return step;
                press("Confirm Chess Tutorial");
                yield return null;
            }
            require(button("Confirm Chess Tutorial") == null, "Close the introductory guide before moving.");
            var board = career.LadderCheckBoard;
            var view = playerCareer.LadderCheckView;
            var pieces = board.Capture().Pieces;
            require(pieces.Count == 10 && pieces.Count(piece => piece.Participant.IsManual) == (team ? 5 : 1) &&
                pieces.All(piece => !piece.Participant.IsManual || piece.Side == 0),
                "Ladder control must only affect our chosen side or own player.");
            foreach (var step in PlayManualTurns(board, view, press, button, capture, require,
                "ladder " + mode, true)) yield return step;
        }

        private enum ManualPlan { Standard, Focus, Withdraw }

        private IEnumerable PlayManualTurns(Simulation.LegacyCareerChessBoard board, LegacyCareerChessView view,
            Action<string> press, Func<string, Button> button, Func<string, IEnumerable> capture,
            Action<bool, string> require, string route, bool requireAttack, ManualPlan plan = ManualPlan.Standard)
        {
            foreach (var step in capture("Board")) yield return step;
            float limit = Time.realtimeSinceStartup + 240;
            int walks = 0, attacks = 0, waits = 0;
            while (!board.IsComplete && Time.realtimeSinceStartup < limit)
            {
                yield return null;
                if (!view.ReadyForChessInput || button("Player Career Chess Wait") == null) continue;
                var frame = board.Capture();
                var active = frame.ActivePiece;
                if (active == null || !active.Participant.IsManual) continue;
                // The command row has just been enabled. Wait for its first drawn frame.
                yield return null;
                if (walks + attacks + waits == 0)
                {
                    CheckChessLandscape(require);
                    foreach (var step in capture("FirstTurn")) yield return step;
                }
                CheckChessAttack(button("Player Career Chess Attack").transform, active.Participant.Combat, require);
                if (plan == ManualPlan.Withdraw && !board.ClearingDanger)
                {
                    bool canRetreat = button("Player Career Chess Retreat")?.IsInteractable() == true;
                    press(canRetreat ? "Player Career Chess Retreat" : "Player Career Chess Wait");
                    waits++;
                    yield return null;
                    continue;
                }
                var enemies = frame.Pieces.Where(piece => piece.IsAlive && piece.Side != active.Side).ToArray();
                bool focus = plan == ManualPlan.Focus;
                if (focus && button("Player Career Chess Talent")?.IsInteractable() == true &&
                    board.GetLegalTalentTargets() is { Count: > 0 } spells)
                {
                    var target = spells.OrderBy(cell => frame.Pieces.First(p => p.IsAlive && p.Location == cell).Health).First();
                    press("Player Career Chess Talent");
                    yield return null;
                    TapChessCell(view, target, false, require);
                    yield return null;
                    continue;
                }
                var targets = board.GetLegalAttackTargets().Where(cell => enemies.Any(enemy => enemy.Location == cell)).ToArray();
                if (focus) targets = enemies.OrderBy(p => p.Health).Select(p => p.Location).Where(targets.Contains).ToArray();
                if (targets.Length > 0)
                {
                    press("Player Career Chess Attack");
                    yield return null;
                    if (attacks == 0)
                        foreach (var step in capture("Attack")) yield return step;
                    var previous = board.LastAttack;
                    TapChessCell(view, targets[0], false, require);
                    require(board.LastAttack != previous, "A legal attack must resolve on the selected enemy.");
                    attacks++;
                    continue;
                }
                float Nearest(Vector2Int cell) => enemies.Min(enemy => Vector2Int.Distance(enemy.Location, cell));
                var moves = board.GetLegalMoves();
                if (enemies.Length != 0 && moves.Count > 0)
                {
                    var destination = moves.OrderBy(Nearest).First();
                    Vector2Int? firingPosition = null;
                    if (focus)
                    {
                        float range = active.Participant.Combat.AttackRange;
                        firingPosition = enemies.OrderBy(enemy => enemy.Health)
                            .SelectMany(enemy => moves.Where(m => (m - enemy.Location).sqrMagnitude <= range * range)
                                .OrderByDescending(m => (m - enemy.Location).sqrMagnitude))
                            .Select(m => (Vector2Int?)m).FirstOrDefault();
                        if (firingPosition.HasValue) destination = firingPosition.Value;
                    }
                    if (firingPosition.HasValue || Nearest(destination) < Nearest(active.Location))
                    {
                        press("Player Career Chess Move");
                        yield return null;
                        if (walks == 0)
                            foreach (var step in capture("Move")) yield return step;
                        TapChessCell(view, destination, false, require);
                        require(board.LastMovePath.Last() == destination, "Move the active piece to the chosen tile.");
                        walks++;
                        continue;
                    }
                }
                press("Player Career Chess Wait");
                waits++;
            }
            require(board.IsComplete && (!requireAttack || attacks > 0), "Incomplete combat input on " + route);
            Debug.Log($"Standalone {route} completed with {walks} moves, {attacks} attacks and {waits} waits.");
        }

        private static void CheckStatusTraits(Transform panel, LegacyPlayerCareer career, Action<bool, string> require)
        {
            Bounds Box(Transform target) => RectTransformUtility.CalculateRelativeRectTransformBounds(panel, target);
            string[] keys = { "De", "Zhi", "Ti", "Mei", "Lao" };
            for (int i = 0; i < keys.Length; i++)
            {
                var trait = career.StatusTrait(i);
                var badge = panel.Find("Bg/" + keys[i]);
                var row = panel.Find("Ability" + keys[i]);
                var name = badge.Find("Text").GetComponent<Text>();
                var value = row.Find("ProgressText").GetComponent<Text>();
                var track = row.Find("ProgressBar");
                var hex = badge.Find("Image").GetComponent<Image>();
                require(hex.isActiveAndEnabled && hex.sprite != null && name.text == trait.Name &&
                    value.text == $"{trait.Available}/{trait.Span}" && name.fontSize >= 24 &&
                    name.preferredWidth <= name.rectTransform.rect.width + 1 &&
                    new[] { name, value }.All(t => t.cachedTextGenerator.lineCount == 1 &&
                        t.cachedTextGenerator.characterCountVisible >= t.text.Length),
                    $"Show the complete status badge, name and progress for {trait.Name}.");
                var title = Box(name.transform);
                var bar = Box(track);
                var count = Box(value.transform);
                require(bar.size.x >= 381 && (LegacyTitleGameSettings.English
                    ? title.min.x > Box(hex.transform).max.x && title.max.x < count.min.x &&
                        Mathf.Min(title.min.y, count.min.y) > bar.max.y
                    : title.max.x < bar.min.x && Mathf.Abs(title.center.x - Box(hex.transform).center.x) < 1),
                    $"Keep {trait.Name} separate from its progress track and value.");
            }
        }

        private static RectTransform CheckPickerHint(Button target, int hero, Action<bool, string> require)
        {
            Canvas.ForceUpdateCanvases();
            ExecuteEvents.Execute(target.gameObject, new PointerEventData(EventSystem.current), ExecuteEvents.pointerEnterHandler);
            Canvas.ForceUpdateCanvases();
            var window = GameObject.Find("UICareerChampionWindow")?.GetComponent<RectTransform>();
            require(window != null && !window.GetComponent<CanvasGroup>().blocksRaycasts,
                "Hero hints must not intercept selection or removal.");
            var name = window.Find("Name").GetComponent<Text>();
            var range = window.Find("bg/OutPut/OffenseAbility").GetComponent<Text>();
            require(name.text == LegacyPlayerCareer.Training.heroes.Single(item => item.id == hero).DisplayName &&
                name.cachedTextGenerator.vertexCount > 0 && range.cachedTextGenerator.vertexCount > 0,
                $"Preview the current hero and attack range on {target.name}.");
            var corners = new Vector3[4];
            window.GetWorldCorners(corners);
            var camera = window.GetComponentInParent<Canvas>().worldCamera;
            var card = (RectTransform)target.transform;
            var center = RectTransformUtility.WorldToScreenPoint(camera, card.TransformPoint(card.rect.center));
            require(!RectTransformUtility.RectangleContainsScreenPoint(window, center, camera),
                "Keep the hovered hero and its click target visible.");
            foreach (var corner in corners)
            {
                var point = RectTransformUtility.WorldToScreenPoint(camera, corner);
                require(point.x >= -1 && point.y >= -1 && point.x <= Screen.width + 1 && point.y <= Screen.height + 1,
                    "The hero hint must stay on screen.");
            }
            return window;
        }

        private static void CheckCareerHeroTier(LegacyPlayerCareer career, string context,
            Func<string, Button> button, Action<bool, string> require)
        {
            string tier = LegacyPlayerCareerResearchView.MasteryName(career.PlayerHeroMastery(1));
            var card = button($"Select Player Career {context} Hero 1").transform.parent;
            var slot = button($"Remove Player Career {context} Hero").transform.Find("Item");
            foreach (var item in new[] { card, slot })
            {
                var label = item.Find("Level").GetComponent<Text>();
                require(label.isActiveAndEnabled && label.text == tier && label.cachedTextGenerator.characterCountVisible >= tier.Length,
                    $"Show the same readable mastery name in the {context} pool and selected slot.");
            }
            require(card.Find("UnderstandCount").GetComponent<Text>().text == career.HeroUnderstanding(1).ToString(),
                "Keep hero knowledge separate from mastery.");
            var footer = card.GetComponentsInParent<RectTransform>()
                .Select(parent => parent.Find($"Original Player Career {context} Footer/Content")).First(t => t != null);
            var money = footer.Find("Money").GetComponent<Text>();
            var date = footer.Find("Date").GetComponent<Text>();
            var period = context == "Training" ? LegacyTitleGameSettings.Localize("白天", "Daytime") :
                LegacyTitleGameSettings.Localize("晚上", "Evening");
            require(money.text == career.Money.ToString("N0", System.Globalization.CultureInfo.InvariantCulture) &&
                date.text == LegacyTitleGameSettings.FormatDate(career.Date) + "    " + period &&
                new[] { money, date }.All(t => t.isActiveAndEnabled && t.cachedTextGenerator.characterCountVisible >= t.text.Length) &&
                footer.GetComponentsInChildren<Graphic>().All(g => !g.raycastTarget),
                $"Keep money, date and period visible without blocking {context} selection.");
        }

        private IEnumerable InspectLadder(LegacyPlayerCareer career, string phase, string save,
            Action<string> press, Func<string, Button> button, Func<string, IEnumerable> capture, Action<bool, string> require)
        {
            LegacyPlayerCareer Reload()
            {
                var entry = LegacyPlayerCareerStore.Discover(Application.persistentDataPath)
                    .Single(slot => slot.Store.FileName == Path.GetFileName(save));
                return new LegacyPlayerCareer(entry.Store, entry.Store.Load());
            }

            if (phase != "LadderResume")
            {
                require(career.CanVisitFreeTime && !career.IsNoonFreeTime && career.LadderStartBlock == null,
                    "A fresh evening with enough action points must allow ladder training.");
                int stamina = career.Stamina;
                // This evening save resumes directly in the training room.
                foreach (var step in capture("Training")) yield return step;
                press("Enter Free Time Activity");
                AdvanceCoachLine(press);
                yield return null;
                press("Player Career Coach Choice 2");
                yield return null;
                AdvanceCoachLine(press);
                foreach (var step in capture("Goals")) yield return step;
                var begin = button("Start Player Career Ladder").transform;
                var back = button("Close Player Career Ladder Goals").transform;
                var page = begin.parent;
                var effect = button("Player Career Ladder Reward 2250 0");
                bool HintVisible() => page.GetComponentsInChildren<RectTransform>().Any(item =>
                    item.name is "Player Career Ladder Effect Hint" or "Player Career Ladder Item Hint");
                var backKey = back.Find("Image").GetComponent<Image>().sprite;
                require(!HintVisible() && backKey != null && backKey != begin.Find("Image").GetComponent<Image>().sprite &&
                    page.Find("Bg/Title").GetComponent<Text>().cachedTextGenerator.characterCountVisible > 0,
                    "The ladder needs a readable heading, distinct Esc/Enter hints and an unobscured portrait.");
                var pointer = new PointerEventData(EventSystem.current);
                ExecuteEvents.Execute(effect.gameObject, pointer, ExecuteEvents.pointerEnterHandler);
                foreach (var step in capture("Reward")) yield return step;
                require(HintVisible(), "Preview the hovered ladder reward.");
                ExecuteEvents.Execute(effect.gameObject, pointer, ExecuteEvents.pointerExitHandler);
                require(!HintVisible(), "Stop previewing a reward when leaving its row.");
                press("Start Player Career Ladder");
                yield return null;
                press("Filter Player Career Ladder Role 1");
                yield return null;
                press("Filter Player Career Ladder Role 0");
                yield return null;
                const string candidate = "Select Player Career Ladder Hero 1";
                const string remove = "Remove Player Career Ladder Hero";
                string beforePicker = File.ReadAllText(save);
                var hint = CheckPickerHint(button(candidate), 1, require);
                ExecuteEvents.Execute(button(candidate).gameObject, pointer, ExecuteEvents.pointerExitHandler);
                require(!hint.gameObject.activeSelf && button("Confirm Player Career Ladder Hero") == null,
                    "Leaving the ladder preview must not select a hero.");
                press(candidate);
                foreach (var step in capture("Hero")) yield return step;
                CheckCareerHeroTier(career, "Ladder", button, require);
                require(CheckPickerHint(button(remove), 1, require) == hint, "Reuse the hint in the ranked hero slot.");
                foreach (var step in capture("HeroHint")) yield return step;
                press(remove);
                require(!hint.gameObject.activeSelf && button("Confirm Player Career Ladder Hero") == null &&
                    career.Stamina == stamina && File.ReadAllText(save) == beforePicker,
                    "Removing a previewed hero must leave the ladder match unstarted.");
                press(candidate);
                var randomState = UnityEngine.Random.state;
                try
                {
                    UnityEngine.Random.InitState(career.FullTeamfightSample(1));
                    press("Confirm Player Career Ladder Hero");
                }
                finally
                {
                    UnityEngine.Random.state = randomState;
                }
                const string advance = "Advance Player Career Ladder Intro";
                string offer = File.ReadAllText(save);
                for (int index = 0; index < 2; index++)
                {
                    yield return null;
                    var next = button(advance);
                    require(next != null && button("Player Career Ladder Control Team") == null,
                        "Both ladder subtitles must precede the control choice.");
                    var talk = next.transform.parent;
                    var arrow = talk.Find("SubtitlesGroup/WaitInput");
                    var line = talk.Find("SubtitlesGroup/Speech").GetComponent<Text>();
                    if (index == 0 && phase == "LadderAuto")
                    {
                        float deadline = Time.realtimeSinceStartup + 8;
                        while (!arrow.gameObject.activeInHierarchy && Time.realtimeSinceStartup < deadline) yield return null;
                    }
                    else if (!arrow.gameObject.activeInHierarchy)
                    {
                        press(advance);
                        yield return null;
                    }
                    string expected = LegacyTitleGameSettings.English
                        ? (index == 0 ? "Ladder training in progress…" : "A teamfight breaks out!")
                        : (index == 0 ? "天梯训练进行中……" : "团战爆发了!");
                    foreach (var step in capture("Intro" + (index + 1))) yield return step;
                    var room = talk.Find("Ladder Office").GetComponent<RawImage>();
                    require(room.texture != null && !room.raycastTarget && line.text == expected &&
                        arrow.gameObject.activeInHierarchy && line.cachedTextGenerator.characterCountVisible >= expected.Length,
                        $"Ladder intro {index} should show the office, caption and arrow. Got {line.text}.");
                    press(advance);
                }
                require(File.ReadAllText(save) == offer && button(advance) == null,
                    "The saved offer cannot change while presenting it.");
                foreach (var step in capture("Controls")) yield return step;
                var savedExit = button("Return From Saved Ladder");
                var exitLabel = savedExit.transform.Find("Text").GetComponent<Text>();
                require(exitLabel.text.Length > 0 && exitLabel.cachedTextGenerator.characterCountVisible >= exitLabel.text.Length,
                    "The original menu control must show the complete saved exit caption.");
                if (phase == "LadderAuto")
                {
                    // Simulate another writer on this disposable slot, without changing a byte in the save.
                    using (File.Open(save + ".lock", FileMode.Open, FileAccess.Write, FileShare.None))
                    {
                        press("Player Career Ladder Control Automatic");
                        foreach (var step in capture("SaveBusy")) yield return step;
                        var retry = button("Retry Player Career Ladder Save");
                        var cancel = button("Cancel Player Career Ladder Save");
                        var message = retry.transform.parent.parent.parent.Find("SubtitlesGroup/Speech").GetComponent<Text>();
                        require(cancel != null && retry.transform.Find("select/Image") != null &&
                            message.text.Length > 0 && message.cachedTextGenerator.characterCountVisible >= message.text.Length &&
                            File.ReadAllText(save) == offer, "A blocked control save must open the two-choice dialogue and keep the offer.");
                        press("Cancel Player Career Ladder Save");
                        yield return null;
                        require(button("Retry Player Career Ladder Save") == null && button("Player Career Ladder Control Team") != null &&
                            File.ReadAllText(save) == offer, "Cancelling a failed save must restore the control choices.");
                        press("Player Career Ladder Control Automatic");
                        yield return null;
                    }
                    press("Retry Player Career Ladder Save");
                    foreach (var step in capture("Retried")) yield return step;
                }
                else
                    foreach (var step in PlayManualLadder(career, phase == "LadderTeam", press, button, capture, require))
                        yield return step;
                float limit = Time.realtimeSinceStartup + 40;
                while (button("Finish Player Career Chess Encounter") == null && Time.realtimeSinceStartup < limit)
                    yield return null;
                var finish = button("Finish Player Career Chess Encounter");
                require(finish != null, "Wait for the ladder scorecard.");
                var rows = finish.transform.parent.Find("Content").GetComponentsInChildren<Button>()
                    .Where(b => b.name.StartsWith("Player Career Chess Result ", StringComparison.Ordinal))
                    .Select(b => (RectTransform)b.transform).ToArray();
                require(rows.Length == 10 && rows.Count(r => r.parent.name == "TeamBlue") == 5 &&
                    rows.Count(r => r.parent.name == "TeamRed") == 5, "Expect a full teamfight in both columns.");
                foreach (var team in rows.GroupBy(r => r.parent))
                {
                    var offsets = team.Select(row => row.anchoredPosition.x *
                        (row.parent.name == "TeamBlue" ? -1 : 1)).ToArray();
                    require(offsets.All(x => x >= 0 && x <= 700) && offsets.Last() > 0 &&
                        offsets.SequenceEqual(offsets.OrderBy(x => x)), "Slide the two teams inward in their own order.");
                }
                foreach (var step in capture("Entering")) yield return step;
                yield return new WaitForSecondsRealtime(.68f);
                require(rows.All(r => Mathf.Abs(r.anchoredPosition.x) < .01f),
                    "Every participant should stop at their exact final slot.");
                foreach (var row in rows)
                {
                    var body = row.Find("Content");
                    var icon = body.Find("PlayerInfo/Icon").GetComponent<Image>();
                    var heroIcon = body.Find("PlayerInfo/champion").GetComponent<Image>();
                    require(icon.sprite != null && heroIcon.sprite != null && icon.sprite != heroIcon.sprite &&
                        body.Find("PositionBg/position").GetComponent<Text>().cachedTextGenerator.characterCountVisible > 0 &&
                        body.Find("PlayerInfo/lv/lv").GetComponent<Text>().cachedTextGenerator.characterCountVisible > 0 &&
                        body.Find("Exp").GetComponent<Text>().cachedTextGenerator.characterCountVisible > 0 &&
                        body.Find("Eco").GetComponent<Text>().cachedTextGenerator.characterCountVisible > 0,
                        "Every occupied slot needs a portrait, champion, position, level and both gains.");
                    Vector3[] corners = new Vector3[4];
                    row.GetWorldCorners(corners);
                    require(corners.All(c => ((RectTransform)finish.transform).InverseTransformPoint(c).y >
                            ((RectTransform)finish.transform).rect.yMax),
                        "Even the last card should remain clear of the return button.");
                }
                foreach (var step in capture("Battle")) yield return step;
                foreach (var row in rows)
                {
                    var summary = row.Find("Summary").GetComponent<Text>();
                    require(!summary.supportRichText && summary.text.Contains("\n") &&
                        summary.cachedTextGenerator.characterCountVisible >= summary.text.Length,
                        $"Show the full participant, hero and outcome in {row.name}.");
                }
                var chessRoot = finish.transform.parent.parent.parent;
                void CheckBackdrop(Transform modal, int expected)
                {
                    var images = chessRoot.GetComponentsInChildren<RawImage>()
                        .Where(image => image.name == "Modal Background").ToArray();
                    require(images.Length == expected && images.Any(image =>
                            image.transform.parent == modal.parent &&
                            image.transform.GetSiblingIndex() + 1 == modal.GetSiblingIndex() &&
                            image.texture is RenderTexture texture && texture.width == Screen.width / 2 &&
                            texture.height == Screen.height / 2 && texture.IsCreated()) &&
                        modal.GetComponent<CanvasGroup>().alpha > .99f, "Restore the correct battle backdrop and panel.");
                }
                CheckBackdrop(finish.transform.parent.parent, 1);
                require(career.PendingLadderResult is { hero: 1 } && career.Stamina < stamina,
                    "Automatic play must finish a real battle and charge for training.");
                bool keyboard = phase == "LadderTeam";
                void Back(string name)
                {
                    if (keyboard)
                        HandleEscape();
                    else
                        press(name);
                }
                IEnumerable InspectPool(Transform source, string label)
                {
                    var portrait = source.Find("HeroIcon/Icon").GetComponent<Button>();
                    ClickStandalone(portrait);
                    var panel = portrait.GetComponentInParent<Canvas>().GetComponentsInChildren<RectTransform>()
                        .Single(item => item.name == "Career Member Hero Pool");
                    var fade = panel.GetComponent<CanvasGroup>();
                    IEnumerable FullyVisible(string suffix)
                    {
                        float end = Time.realtimeSinceStartup + 4;
                        while (fade.alpha < 1f && Time.realtimeSinceStartup < end) yield return null;
                        require(fade.alpha == 1f, "Finish the hero pool entrance before inspecting the page.");
                        foreach (var step in capture(label + suffix)) yield return step;
                    }
                    foreach (var step in FullyVisible("Pool")) yield return step;
                    var back = button("Close Career Member Heroes").GetComponentInChildren<Text>();
                    require(back.text == (LegacyTitleGameSettings.English ? "Back" : "返回") &&
                        back.cachedTextGenerator.characterCountVisible >= back.text.Length, "Localize the shared career footer.");
                    var face = panel.Find("Detail/PlayerHead").GetComponent<Image>().sprite;
                    var expected = Resources.Load<Sprite>(label == "Member" ? "PlayerCareer/Practice/player_0" :
                        "PlayerCareer/Training/blackRoleHead");
                    require(face != null && face == expected && panel.Find("Detail/Hero/Icon").GetComponent<Image>().sprite == portrait.GetComponent<Image>().sprite &&
                        panel.GetComponentsInChildren<RectTransform>().Any(t => t.name.StartsWith("Career Member Skill ")) &&
                        button("Manage Career Member Skills") == null, "Show the selected hero and learned skills in a read-only pool.");
                    press("Inspect Career Member Hero");
                    foreach (var step in capture(label + "Details")) yield return step;
                    Back("Back from Career Hero Catalog");
                    foreach (var step in FullyVisible("Return")) yield return step;
                    require(panel.gameObject.activeInHierarchy && panel.Find("Detail/PlayerHead").GetComponent<Image>().sprite == face &&
                        panel.Find("Detail/Hero/Icon").GetComponent<Image>().sprite == portrait.GetComponent<Image>().sprite,
                        "Restore the chosen player and hero.");
                    Back("Close Career Member Heroes");
                    yield return null;
                    require(!panel.gameObject.activeInHierarchy && source.gameObject.activeInHierarchy,
                        "Return to the same hero row.");
                }
                string Card(RectTransform result) => result.name.Replace("Chess Result", "Chess Participant");
                void CheckRoster(RectTransform selected)
                {
                    var panel = button("Player Career Chess Full Profile").transform.parent;
                    foreach (var result in rows)
                    {
                        var info = button(Card(result)).transform;
                        var body = result.Find("Content");
                        var original = body.Find("PlayerInfo");
                        var mark = info.Find("selected").GetComponent<Image>();
                        var caption = info.Find("txt_name").GetComponent<Text>();
                        var status = result.Find("Summary").GetComponent<Text>().text.Split('\n').Last();
                        require(info.Find("Icon").GetComponent<Image>().sprite == original.Find("Icon").GetComponent<Image>().sprite &&
                            info.Find("champion").GetComponent<Image>().sprite == original.Find("champion").GetComponent<Image>().sprite &&
                            info.Find("lv/lv").GetComponent<Text>().text == original.Find("lv/lv").GetComponent<Text>().text &&
                            info.Find("PositionBg/position").GetComponent<Text>().text == body.Find("PositionBg/position").GetComponent<Text>().text &&
                            !caption.supportRichText && caption.text.EndsWith("\n" + status, StringComparison.Ordinal) &&
                            caption.cachedTextGenerator.characterCountVisible >= caption.text.Length,
                            $"Keep both portraits, role, level and full result state on {info.name}.");
                        require(mark.sprite != null && mark.isActiveAndEnabled == (result == selected) &&
                            (info.position.x < panel.position.x) == (result.parent.name == "TeamBlue"),
                            $"Keep both teams in their original columns and select only {selected.name}.");
                        if (result == selected)
                            require(panel.Find("Hero Portrait").GetComponent<Image>().sprite ==
                                original.Find("champion").GetComponent<Image>().sprite, "The selected card must drive the dossier.");
                    }
                }
                var firstResult = rows.Single(row => row.name == "Player Career Chess Result 0");
                var opponent = rows.Last(row => row.parent.name == "TeamRed");
                press(firstResult.name);
                foreach (var step in capture("Member")) yield return step;
                CheckBackdrop(chessRoot.Find("Player Career Chess Roster Overlay"), 2);
                CheckRoster(firstResult);
                press(Card(opponent));
                yield return null;
                CheckRoster(opponent);
                press(Card(firstResult));
                yield return null;
                CheckRoster(firstResult);
                var poolTab = button("Toggle Chess Hero Pool").image;
                var inactive = poolTab.sprite;
                press("Toggle Chess Hero Pool");
                foreach (var step in capture("MemberRows")) yield return step;
                require(inactive != null && poolTab.sprite != null && poolTab.sprite != inactive &&
                    button("Toggle Chess Talents").image.sprite == inactive &&
                    poolTab.transform.parent.Find("Chess Hero Pool/Next Chess Pool").GetComponent<Image>().sprite != null,
                    "Highlight the active pool and keep the original paging controls.");
                foreach (var step in InspectPool(button("Chess Pool Row 0").transform, "Member")) yield return step;
                press("Toggle Chess Hero Pool");
                yield return null;
                press("Resume Player Career Chess");
                yield return null;
                require(rows.All(r => Mathf.Abs(r.anchoredPosition.x) < .01f) && finish.IsInteractable(),
                    "Returning from a player detail must not replay the entrance or block the result.");
                foreach (var step in capture("BattleBack")) yield return step;
                CheckBackdrop(finish.transform.parent.parent, 1);
                press(opponent.name);
                foreach (var step in capture("Opponent")) yield return step;
                press("Player Career Chess Full Profile");
                yield return null;
                if (keyboard)
                {
                    var view = playerCareer.LadderCheckView;
                    void Key(KeyCode code) => require(view.TryRosterShortcut(code), $"Missing roster shortcut {code}.");
                    var identity = chessRoot.GetComponentsInChildren<Text>().Single(t => t.name == "Career Combatant Identity");
                    string enemy = identity.text;
                    Key(KeyCode.RightArrow);
                    require(identity.text != enemy, "Right should wrap the last opponent to the first.");
                    Key(KeyCode.LeftArrow);
                    require(identity.text == enemy, "Left should restore the last opponent.");
                    Key(KeyCode.Q);
                    require(identity.text.StartsWith(LegacyTitleGameSettings.English ? "Allies" : "我方"),
                        "Q should change the combatant and its team.");
                    Key(KeyCode.Space);
                    require(button("Show Career Combatant Battle") != null &&
                        button("Show Career Combatant Base") == null, "Space should switch to base attributes.");
                    foreach (var step in capture("AllyBase")) yield return step;
                    Key(KeyCode.Space);
                    require(button("Show Career Combatant Base") != null, "Space should restore the battle attributes.");
                    Key(KeyCode.T);
                    Key(KeyCode.Q);
                    Key(KeyCode.Space);
                    require(button("Show Chess Player Heroes") != null && button("Show Chess Player Talents") == null,
                        "Switch back to the opponents and toggle their talents without closing the roster.");
                    foreach (var step in capture("OpponentTalents")) yield return step;
                    Key(KeyCode.Space);
                    Key(KeyCode.T);
                    require(identity.gameObject.activeInHierarchy &&
                        identity.text.StartsWith(LegacyTitleGameSettings.English ? "Enemies" : "敌方"),
                        "T should reopen the selected opponent's hero.");
                    Key(KeyCode.T);
                }
                else
                    press("Inspect Career Combatant");
                foreach (var step in capture("OpponentProfile")) yield return step;
                var first = finish.GetComponentInParent<Canvas>().GetComponentsInChildren<RectTransform>()
                    .Single(t => t.name == "Chess Player Profile").Find("HeroPanel/Scroll/Viewport/HeroPool")
                    .Cast<Transform>().First(t => t.gameObject.activeInHierarchy);
                foreach (var step in InspectPool(first, "Opponent")) yield return step;
                Back("Close Chess Player Profile");
                yield return null;
                require(button("Resume Player Career Chess") != null && !finish.IsInteractable(),
                    "Leaving the profile should keep the roster over the result.");
                Back("Resume Player Career Chess");
                yield return null;
                require(finish.IsInteractable(), "Leaving the roster should restore the result.");
                var resultAudio = finish.GetComponentInParent<LegacyPlayerCareerInterfaceAudio>();
                int beforeReturn = resultAudio.Played;
                Back("Finish Player Career Chess Encounter");
                require(resultAudio.Played == beforeReturn + 1, "Return from the battle result with one confirmation.");
                foreach (var step in WaitForCareerReceipt(career, "Ladder Receipt",
                    id => career.LadderReceiptExperience(career.PendingLadderResult.Value, id), require)) yield return step;
                foreach (var step in capture("Receipt")) yield return step;
                var receiptList = GetComponentInChildren<LegacyPlayerCareerExperienceBar>().GetComponentInParent<ScrollRect>();
                foreach (var step in ScrollReceiptToEnd(receiptList, require)) yield return step;
                foreach (var step in capture("ReceiptLast")) yield return step;
                var saved = Reload();
                require(saved.PendingLadderResult is { hero: 1 } &&
                    saved.PendingLadderResult.Value.points == career.PendingLadderResult.Value.points &&
                    saved.LadderScore == career.LadderScore, "The unclaimed score must be saved exactly once.");
                if (phase == "LadderAuto")
                {
                    press("Return From Saved Ladder");
                    yield break;
                }
            }

            if (phase == "LadderResume")
            {
                foreach (var step in WaitForCareerReceipt(career, "Ladder Receipt",
                    id => career.LadderReceiptExperience(career.PendingLadderResult.Value, id), require)) yield return step;
                foreach (var step in capture("Restored")) yield return step;
            }
            require(career.PendingLadderResult is { hero: 1 }, "Resume directly at the original unclaimed result.");
            var receipt = career.PendingLadderResult.Value;
            int score = Math.Max(0, career.LadderScore + receipt.points);
            var footer = button("Confirm Player Career Ladder Result").transform.parent;
            var date = footer.Find("Date").GetComponent<Text>();
            var money = footer.Find("Money").GetComponent<Text>();
            require(date.text == LegacyTitleGameSettings.FormatDate(career.Date) +
                    LegacyTitleGameSettings.Localize("    晚上", "    Evening") &&
                money.text == career.Money.ToString("N0", System.Globalization.CultureInfo.InvariantCulture) &&
                new[] { money, date }.All(t => t.isActiveAndEnabled && t.cachedTextGenerator.characterCountVisible >= t.text.Length) &&
                GetComponentsInChildren<Text>().Single(t => t.name == "Player Career Ladder Result Score").text == score.ToString(),
                "Show the final ladder score above the evening footer without changing the saved total.");
            int staminaAfterBattle = career.Stamina;
            int mastery = career.HeroUnderstanding(1) + career.LadderReceiptUnderstanding(receipt);
            require(GetComponentsInChildren<Text>().Single(item => item.name == "Player Career Ladder Result Points").text ==
                receipt.points.ToString("+0;-0;0"), "The receipt must display the saved point change.");
            var growth = career.TeamMembers().ToDictionary(id => id, id =>
                career.MemberProgress(id, career.LadderReceiptExperience(receipt, id)));
            if (phase == "LadderResume")
            {
                string unclaimed = File.ReadAllText(save);
                using (File.Open(save + ".lock", FileMode.Open, FileAccess.Write, FileShare.None))
                {
                    press("Confirm Player Career Ladder Result");
                    foreach (var step in capture("AwardBusy")) yield return step;
                    require(button("Cancel Player Career Ladder Save") != null && career.PendingLadderResult.HasValue &&
                        File.ReadAllText(save) == unclaimed, "On a write conflict keep the entire unclaimed receipt.");
                    press("Cancel Player Career Ladder Save");
                    yield return null;
                    require(button("Confirm Player Career Ladder Result") != null &&
                        button("Retry Player Career Ladder Save") == null && File.ReadAllText(save) == unclaimed,
                        "Back to results must restore this receipt without applying the award.");
                    press("Confirm Player Career Ladder Result");
                    yield return null;
                }
                press("Retry Player Career Ladder Save");
            }
            else
                press("Confirm Player Career Ladder Result");
            var settled = Reload();
            require(growth.All(pair => settled.LadderMemberProgress(pair.Key) == pair.Value),
                "Reload exactly the levels and remaining experience displayed on the ladder receipt.");
            require(settled.LadderScore == score && settled.Stamina == staminaAfterBattle &&
                settled.HeroUnderstanding(1) == mastery && !settled.PendingLadderResult.HasValue &&
                !settled.TryConfirmLadderResult(), "Reloaded ladder points and understanding must be awarded only once.");
            const string costNext = "Advance Player Career Ladder Intro", playAgain = "Continue Player Career Ladder Training";
            const string finishLadder = "Finish Player Career Ladder Training";
            string claimed = File.ReadAllText(save);
            var costLines = new[]
            {
                LegacyTitleGameSettings.Localize("行动值减少 10。", "Stamina decreased by 10."),
                LegacyTitleGameSettings.Localize("压力增加 10。", "Stress increased by 10."),
                LegacyTitleGameSettings.Localize("继续天梯练习吗？", "Play another ladder match?")
            };
            for (int i = 0; i < costLines.Length; i++)
            {
                yield return null;
                require(button(costNext) != null && button(playAgain) == null && button(finishLadder) == null &&
                    button("Return From Saved Ladder") == null, "Show the cost before offering a new match.");
                var caption = button(costNext).transform.parent.Find("SubtitlesGroup");
                if (!caption.Find("WaitInput").gameObject.activeInHierarchy)
                {
                    press(costNext);
                    yield return null;
                }
                var message = caption.Find("Speech").GetComponent<Text>();
                require(message.text == costLines[i] && message.cachedTextGenerator.characterCountVisible >= message.text.Length &&
                    !caption.Find("NameBG").gameObject.activeInHierarchy && !caption.Find("Portrait").gameObject.activeInHierarchy,
                    "Show the ladder cost without a speaker or portrait, step " + i);
                if (i > 0)
                {
                    var effect = GameObject.Find("Original Player Career Ladder Cost")?.transform.Find("Value");
                    require(effect != null && effect.Find("Value").GetComponent<Text>().text == (i == 1 ? "-10" : "+10") &&
                        effect.GetComponentsInChildren<Graphic>().All(g => !g.raycastTarget),
                        "The signed stamina and stress receipts must leave the dialogue clickable.");
                    foreach (var step in capture(i == 1 ? "Stamina" : "Stress")) yield return step;
                }
                press(costNext);
            }
            foreach (var step in capture("Claimed")) yield return step;
            require(button(playAgain) != null && button(finishLadder) != null && File.ReadAllText(save) == claimed,
                "Presenting costs must neither consume another match nor advance the evening.");
            if (phase == "LadderTeam")
            {
                press(playAgain);
                foreach (var step in capture("ReplayGoals")) yield return step;
                require(button("Start Player Career Ladder") != null && !career.HasPendingLadder &&
                    button(finishLadder) == null && File.ReadAllText(save) == claimed,
                    "Playing again must return to the goals without starting or charging a new game.");
                yield break;
            }
            if (phase == "LadderResume")
            {
                using (File.Open(save + ".lock", FileMode.Open, FileAccess.Write, FileShare.None))
                {
                    press(finishLadder);
                    yield return null;
                    require(button(finishLadder) != null && File.ReadAllText(save) == claimed && !career.PendingLadderResult.HasValue,
                        "A failed overnight save must leave the paid result intact and the day-end choice available.");
                }
            }
            press(finishLadder);
            var tomorrow = Reload();
            require(tomorrow.Date == settled.Date.AddDays(1) && tomorrow.Node.id == "calendar:day:transition" &&
                tomorrow.Stamina == LegacyPlayerCareer.Original.startingStamina && tomorrow.DailyPracticeRemaining == 1 &&
                tomorrow.LadderScore == score && tomorrow.LadderHistory.Count == settled.LadderHistory.Count &&
                tomorrow.HeroUnderstanding(1) == mastery && !tomorrow.HasPendingLadder,
                "End training once, restore stamina and carry the settled result into the next morning.");
            // The first frame of calendar_day is fully transparent. Wait for its incoming column.
            var calendar = GameObject.Find("Original Player Career Next Day").transform.Find("Day");
            var incoming = calendar.Find("Days/DayItem7").GetComponent<CanvasGroup>();
            float untilMorning = Time.realtimeSinceStartup + 15f;
            while (incoming.isActiveAndEnabled && incoming.alpha < .95f && Time.realtimeSinceStartup < untilMorning)
                yield return null;
            require(calendar.GetComponent<CanvasGroup>().alpha >= .95f && incoming.alpha >= .95f &&
                calendar.Find("Days/DayItem4/Day").GetComponent<Text>().text == tomorrow.Date.Day.ToString(),
                "The original calendar must actually display the date that was saved.");
            foreach (var step in capture("Returned")) yield return step;
            require(button("Confirm Player Career Ladder Result") == null && button(finishLadder) == null,
                "Closing the ladder must dismiss the paid result and the prompt.");
            while (career.Node.action == "CareerCalendarTransition" && Time.realtimeSinceStartup < untilMorning)
                yield return null;
            var morning = Reload();
            require(career.Node.action != "CareerCalendarTransition" && morning.Node.id == career.Node.id &&
                morning.Date == tomorrow.Date && morning.LadderScore == score &&
                morning.LadderHistory.Count == settled.LadderHistory.Count && !morning.HasPendingLadder,
                "The next morning must open and persist, without replaying the previous ladder result.");
            foreach (var step in capture("Morning")) yield return step;
        }

        // Each isolated route is month * 100 + map scene. Keep the normal five-slot cap
        // except for the May bookshop, where the level-four relationship supplies slot six.
        private static DateTime MentorDate(int route) => (route / 100) switch
        {
            4 => new DateTime(2017, 4, 30),
            5 => new DateTime(2017, 5, 20),
            6 => new DateTime(2017, 6, 11),
            _ => throw new ArgumentOutOfRangeException(nameof(route))
        };

        private static void PrepareMentorTour(ref LegacyPlayerCareer.Checkpoint input, int route)
        {
            var date = MentorDate(route);
            int scene = route % 100;
            // The May source already owns 20101. Start every tour before the first April award.
            input.imported.mentorPlans = Array.Empty<int>();
            input.imported.day = input.calendar.dayOffset = (date - new DateTime(2017, 4, 10)).Days;
            input.thirdEvening.mayUnlocked = date.Month >= 5;
            input.thirdEvening.juneUnlocked = date.Month >= 6;
            Array.Fill(input.imported.traits, 180);
            int player = Array.FindIndex(input.imported.members, member => member.id == 0);
            var skills = input.imported.members[player].skills;
            if (route == 514)
            {
                input.calendar.npcRelations = new[] { new LegacyPlayerCareer.NpcRelation { npc = 12, level = 4 } };
                Array.Resize(ref skills, 6);
                skills[5] = skills[4];
                skills[5].index++;
                input.imported.members[player].skills = skills;
            }
            var (role, heroes) = scene switch
            {
                2 or 6 => (1, new[] { 1, 2, 3, 4, 5 }),
                7 => (5, new[] { 7, 8, 15, 16, 20 }),
                14 => (4, date.Month == 6 ? new[] { 21, 22, 5, 9, 1 } : new[] { 5, 6, 13, 21, 22 }),
                15 => (2, new[] { 1, 2, 11, 12, 13 }),
                16 => (3, new[] { 3, 4, 11, 12, 18 }),
                _ => throw new ArgumentOutOfRangeException(nameof(route))
            };
            for (int i = 0; i < skills.Length; i++)
            {
                skills[i].character = route == 514 && i >= 3 ? 6 : role;
                skills[i].hero = date.Month == 5 && scene != 2 ? 0 : heroes[i];
                skills[i].level = date.Month == 6 ? 2 : 1;
            }
        }

        private IEnumerable InspectMentors(LegacyPlayerCareer career, string phase, string save, string original, Action<string> press,
            Func<string, Button> button, Func<string, IEnumerable> capture, Action<bool, string> require, int route)
        {
            const string next = "Advance Free Time Dialogue", accept = "Career Outing Choice 0",
                later = "Career Outing Choice 1", visit = "Visit Career Mentor ", map = "Back to Free Time Map";
            int day = career.CareerDayOffset, cash = career.Money, stamina = career.Stamina;
            float stress = career.Stress;
            int[] traits = Enumerable.Range(0, 5).Select(career.OutingTrait).ToArray();
            var store = LegacyPlayerCareerStore.Discover(Application.persistentDataPath)
                .Single(item => item.Store.FileName == Path.GetFileName(save)).Store;
            string Speech()
            {
                var label = GetComponentsInChildren<Text>().Single(t => t.name == "Free Time Dialogue");
                string visible = System.Text.RegularExpressions.Regex.Replace(label.text, "<[^>]+>", "").Replace("\n", "");
                require(label.cachedTextGenerator.characterCountVisible >= visible.Length &&
                    (!LegacyTitleGameSettings.English || !visible.Any(c => c >= '一' && c <= '鿿')),
                    $"Mentor text is cut off or not localized in {phase}: {label.text}");
                return label.text;
            }
            LegacyPlayerCareer Reload()
            {
                var checkpoint = store.Load();
                require(checkpoint.imported.startAtNoon && checkpoint.imported.day == day,
                    "Exercise the first lunch of the imported day.");
                return new LegacyPlayerCareer(store, checkpoint);
            }
            void CheckLunch(LegacyPlayerCareer state)
            {
                require(state.IsNoonFreeTime && state.CareerDayOffset == day && state.Money == cash &&
                    state.Stamina == stamina && state.Stress == stress &&
                    traits.SequenceEqual(Enumerable.Range(0, 5).Select(state.OutingTrait)),
                    "Visiting a mentor must not use lunch or charge morning training costs.");
            }
            IEnumerable Offer(int scene, string page)
            {
                var lesson = career.NextMentorLesson(scene);
                string before = File.ReadAllText(save);
                press(visit + scene);
                if (scene == 2)
                {
                    foreach (var step in capture(page == "CoachPlan" ? "Coach" : "CoachAgain")) yield return step;
                    press(next);
                    foreach (var step in capture(page == "CoachPlan" ? "Topics" : "TopicsAgain")) yield return step;
                    press(later); // Zhao Feng's second topic is training plans.
                }
                foreach (var step in capture(page + "Greeting")) yield return step;
                require(lesson != null && button(accept) == null && Speech() == career.MentorGreeting(lesson) &&
                    lesson.plans.All(plan => plan.isAll || Speech().Contains(career.TrainingPlanClass(plan))),
                    "Start with the mentor's role-specific greeting.");
                if (scene != 2)
                    require(Speech().Contains($"{lesson.stage}/2"), "Show the current stage for this month.");
                press(next);
                foreach (var step in capture(page + "Requirements")) yield return step;
                string requirements = Speech();
                require(button(accept) == null && requirements.Contains("/" + lesson.count) &&
                    requirements.Contains("<color=") && requirements.Contains(LegacyPlayerCareerResearchView.MasteryName(lesson.stars)) &&
                    (lesson.trait < 0 || requirements.Contains(career.StatusTrait(lesson.trait).Name)),
                    "Show the highlighted requirements and current progress before offering choices.");
                press(next);
                foreach (var step in capture(page)) yield return step;
                require(button(next) == null && Speech() == requirements && button(accept).IsInteractable() &&
                    button(later).IsInteractable() && File.ReadAllText(save) == before, "Premature mentor award.");
                require(button(accept).GetComponentInChildren<Text>().text ==
                    (scene == 2 ? LegacyTitleGameSettings.Localize("已经开发了", "I'm ready") :
                        LegacyTitleGameSettings.Localize("我满足条件了", "I meet the requirements")) &&
                    button(later).GetComponentInChildren<Text>().text == LegacyTitleGameSettings.Localize("下次再说", "Maybe later"),
                    "Missing localized mentor choices.");
            }
            IEnumerable Claim(int scene, int id, string page)
            {
                var lesson = career.NextMentorLesson(scene);
                require(lesson?.Id == id, "Unexpected mentor stage at " + page);
                press(accept);
                foreach (var step in capture(page + "Approved")) yield return step;
                require(Speech().Contains(scene == 2 ? LegacyTitleGameSettings.Localize("新方案吧", "this new plan") :
                    LegacyTitleGameSettings.Localize("特别的方案", "special plan")), "Use the right mentor's reply.");
                var loaded = Reload();
                CheckLunch(loaded);
                require(loaded.SavedFreeTimeLocation?.id == scene && !loaded.TryLearnMentorLesson(scene, id) &&
                    lesson.plans.All(plan => loaded.OwnsMentorPlan(plan.id) &&
                        loaded.AvailableCareerTrainingPlans.All(choice => choice.id != plan.id)),
                    "Save all awarded roles once without changing this morning's options.");
                string committed = File.ReadAllText(save);
                foreach (var plan in lesson.plans)
                {
                    press(next);
                    foreach (var step in capture(plan.id == id ? page : page + plan.id)) yield return step;
                    string receipt = Speech();
                    require(receipt.Contains(plan.DisplayName) && receipt.Contains(LegacyTitleGameSettings.Localize($"行动力 -{plan.stamina}", $"Stamina -{plan.stamina}")) &&
                        receipt.Contains(career.TrainingPlanTraitCost(plan)) &&
                        receipt.Contains("+" + plan.exp) && receipt.Contains("+" + plan.understand) &&
                        (plan.stress == 0 || receipt.Contains("+" + plan.stress)) &&
                        (!LegacyTitleGameSettings.English || !receipt.Any(c => c >= '一' && c <= '鿿')),
                        "Show each plan's localized name and the cost of using it.");
                }
                press(next);
                yield return null;
                require(button(visit + scene) != null && File.ReadAllText(save) == committed, "Receipt changed the save.");
            }
            IEnumerable Reject(int scene, int id, string page)
            {
                string before = File.ReadAllText(save);
                press(accept);
                foreach (var step in capture(page)) yield return step;
                var gap = career.MentorShortfall(career.NextMentorLesson(scene));
                require(gap.Length > 0 && Speech().Contains(gap) &&
                    Speech().Contains(scene == 2 ? LegacyTitleGameSettings.Localize("再努力一下", "Keep practicing") :
                        LegacyTitleGameSettings.Localize("没有到达标准", "don't meet the requirements")),
                    "The mentor must explain the failed check.");
                press(next);
                yield return null;
                CheckLunch(career);
                require(button(visit + scene) != null && career.NextMentorLesson(scene)?.Id == id &&
                    Reload().NextMentorLesson(scene)?.Id == id && File.ReadAllText(save) == before,
                    "Failed requirements must keep the same lesson available.");
            }

            if (route != 0)
            {
                int location = route % 100, month = route / 100;
                IEnumerable Revisit(int scene, string page)
                {
                    string saved = File.ReadAllText(save);
                    press(visit + scene);
                    yield return null;
                    if (scene == 2)
                    {
                        press(next);
                        yield return null;
                        press(later);
                    }
                    foreach (var step in capture(page)) yield return step;
                    require(Speech().Contains(month == 6 ? LegacyTitleGameSettings.Localize("本月", "this month") :
                            LegacyTitleGameSettings.Localize("下个月", "next month")) && button(accept) == null,
                        "The completed lesson must not offer another award or promise a July plan.");
                    press(next);
                    yield return null;
                    require(Reload().NextMentorLesson(scene) == null && File.ReadAllText(save) == saved,
                        "Do not award a completed plan twice.");
                }
                if (location is 2 or 6)
                {
                    foreach (var step in Offer(2, "CoachPlan")) yield return step;
                    int plan = 40101 + (month - 4) * 100;
                    if (location == 2)
                    {
                        foreach (var step in Reject(2, plan, "CoachRefused")) yield return step;
                        yield break;
                    }
                    foreach (var step in Claim(2, plan, "CoachReward")) yield return step;
                    foreach (var step in Revisit(2, "CoachDone")) yield return step;
                }
                press(map);
                yield return null;
                press(map);
                yield return null;
                if (location >= 14)
                {
                    press("Career Map Site 8");
                    yield return null;
                }
                press("Career Map Site " + location);
                foreach (var step in capture("Storefront")) yield return step;
                int firstPlan = (location switch { 6 => 20101, 14 => 20201, 15 => 20301, 16 => 20401, _ => 20501 })
                    + (month - 4) * 3;
                for (int stage = 0; stage < 2; stage++)
                {
                    foreach (var step in Offer(location, "Stage" + stage)) yield return step;
                    var lesson = career.NextMentorLesson(location);
                    require(lesson.stage == stage + 1 && lesson.plans.Length == (location == 14 ? 2 : 1) &&
                        (location != 14 || lesson.plans[1].id == firstPlan + stage + 400) &&
                        career.MentorShortfall(lesson).Length == 0, "Check the original plan pair before collecting it.");
                    foreach (var step in Claim(location, firstPlan + stage, "Award" + stage)) yield return step;
                }
                foreach (var step in Revisit(location, "Done")) yield return step;
                yield break;
            }
            if (phase is "MentorApril" or "MentorJune" or "MentorPair")
            {
                press(map);
                yield return null;
                press(map);
                yield return null;
                press("Career Map Site 8");
                yield return null;
                press("Career Map Site 14");
                foreach (var step in capture("Library")) yield return step;
                bool april = phase == "MentorApril";
                int first = april ? 20201 : 20207;
                require(career.NextMentorLesson(14)?.anyRole == april, "Check either role in April and both in June.");
                foreach (var step in Offer(14, "First")) yield return step;
                foreach (var step in Claim(14, first, "Pair")) yield return step;
                foreach (var step in Offer(14, "Second")) yield return step;
                var second = career.NextMentorLesson(14);
                if (phase == "MentorPair")
                {
                    foreach (var step in Claim(14, first + 1, "Final")) yield return step;
                    require(Reload().NextMentorLesson(14) == null, "Both paired rewards should persist.");
                }
                else
                {
                    string gap = career.MentorShortfall(second);
                    require(gap.Contains(career.TrainingPlanClass(second.plans[1])) &&
                        gap.Contains(career.TrainingPlanClass(second.plans[0])) == april,
                        "Give both alternatives in April and only missing Support skills in June.");
                    foreach (var step in Reject(14, first + 1, "Missing")) yield return step;
                }
                yield break;
            }
            if (phase == "MentorCinema")
            {
                // The training room opens inside the base. Leave both levels before visiting the mall.
                press(map);
                yield return null;
                press(map);
                yield return null;
                press("Career Map Site 8");
                yield return null;
                press("Career Map Site 16");
                foreach (var step in capture("Cinema")) yield return step;
                foreach (var step in Offer(16, "Assassin")) yield return step;
                foreach (var step in Claim(16, 20404, "CinemaPlan")) yield return step;
                require(Reload().NextMentorLesson(16)?.Id == 20405 && !Reload().OwnsMentorPlan(20104),
                    "The second cinema lesson must not depend on the internet cafe.");
                foreach (var step in Offer(16, "AssassinNext")) yield return step;
                foreach (var step in Claim(16, 20405, "CinemaNext")) yield return step;
                require(Reload().NextMentorLesson(16) == null && Reload().NextMentorLesson(6)?.Id == 20104,
                    "Completing the cinema must leave the internet cafe at stage one.");
                press(map);
                yield return null;
                press("Career Map Site 15");
                foreach (var step in capture("Gym")) yield return step;
                foreach (var step in Offer(15, "Mage")) yield return step;
                foreach (var step in Claim(15, 20304, "GymPlan")) yield return step;
                foreach (var step in Offer(15, "MageNext")) yield return step;
                foreach (var step in Reject(15, 20305, "GymRefused")) yield return step;
                var after = Reload();
                require(after.OwnsMentorPlan(20404) && after.OwnsMentorPlan(20405) && after.OwnsMentorPlan(20304) &&
                    !after.OwnsMentorPlan(20305), "Preserve the three earned plans after the refusal.");
                yield break;
            }

            foreach (var step in capture("Training")) yield return step;
            foreach (var step in Offer(2, "CoachPlan")) yield return step;
            press(later);
            yield return null;
            CheckLunch(career);
            require(File.ReadAllText(save) == original && button(visit + 2) != null, "Declining a lesson changed the save.");
            foreach (var step in Offer(2, "CoachRetry")) yield return step;
            foreach (var step in Claim(2, 40201, "CoachReward")) yield return step;
            press(map);
            yield return null;
            press(map);
            yield return null;
            press("Career Map Site 7");
            foreach (var step in capture("Grill")) yield return step;
            foreach (var step in Offer(7, "Marksman")) yield return step;
            foreach (var step in Reject(7, 20504, "GrillRefused")) yield return step;
            press(map);
            yield return null;
            press("Career Map Site 8");
            yield return null;
            press("Career Map Site 14");
            foreach (var step in capture("Library")) yield return step;
            foreach (var step in Offer(14, "EitherRole")) yield return step;
            foreach (var step in Claim(14, 20204, "Pair")) yield return step;
            foreach (var step in Offer(14, "BothRoles")) yield return step;
            require(career.ResearchCapacity == 5 && career.MentorShortfall(career.NextMentorLesson(14)).Contains(
                LegacyTitleGameSettings.Localize("技巧上限升到 6", "skill limit to 6")), "Explain the extra slot for six class skills.");
            foreach (var step in Reject(14, 20205, "PairRefused")) yield return step;
            press(map);
            yield return null;
            press(map);
            yield return null;
            press("Career Map Site 6");
            foreach (var step in capture("Netbar")) yield return step;
            require(button("Open Career Training Merchant") != null && button("Enter Free Time Activity") != null &&
                button("Talk to Career NPC 0") != null, "Missing location, stranger or weekend visitor.");
            foreach (var step in Offer(6, "Offer")) yield return step;
            foreach (var step in Claim(6, 20104, "Reward")) yield return step;
            require(Reload().NextMentorLesson(6)?.Id == 20105, "Reload the second lesson.");
            foreach (var step in Offer(6, "Second")) yield return step;
            foreach (var step in Claim(6, 20105, "SecondReward")) yield return step;
            string complete = File.ReadAllText(save);
            press(visit + 6);
            foreach (var step in capture("Complete")) yield return step;
            var final = Reload();
            require(button(accept) == null && final.NextMentorLesson(6) == null &&
                new[] { 40201, 20104, 20105, 20204, 20604 }.All(final.OwnsMentorPlan) &&
                !final.OwnsMentorPlan(20504) && !final.OwnsMentorPlan(20205) && !final.OwnsMentorPlan(20605),
                "Keep only the earned stages across visits and do not repeat completed lessons.");
            require(final.NextMentorLesson(16)?.Id == 20404, "Visiting the cafe cannot skip a cinema lesson.");
            press(next);
            yield return null;
            CheckLunch(career);
            require(File.ReadAllText(save) == complete, "Revisiting a completed mentor changed the save.");
            press("Open Career Training Merchant");
            foreach (var step in capture("Shop")) yield return step;
        }

        private IEnumerable InspectFriendlyMembers(LegacyPlayerCareer career, Action<string> press,
            Func<string, Button> button, Func<string, IEnumerable> capture, Action<bool, string> require)
        {
            var teams = career.EveningOpponents;
            var rival = teams.First(team => team.id != 103);
            string save = Path.Combine(Application.persistentDataPath, career.SaveFileName);
            string before = File.ReadAllText(save);
            int remaining = career.DailyPracticeRemaining;
            string Card(int id) => $"Inspect Player Career Evening Opponent Member {id}";
            Text Label(string name) => GetComponentsInChildren<Text>().Single(text => text.name == name);
            foreach (var team in teams.Take(3))
            foreach (var member in team.members)
            {
                var card = button(Card(member.id)).transform;
                var level = card.Find("Level").GetComponent<Text>();
                var position = card.Find("Position/Text").GetComponent<Text>();
                require(level.text == $"Lv. {member.level}" && !string.IsNullOrWhiteSpace(position.text) &&
                    new[] { level, position }.All(text => text.cachedTextGenerator.vertexCount > 0 &&
                        text.cachedTextGenerator.characterCountVisible == text.text.Length),
                    $"Empty or clipped friendly member card {member.id}.");
            }

            void CheckSlot(int slot)
            {
                var member = rival.members[slot];
                var position = button(Card(member.id)).transform.Find("Position/Text").GetComponent<Text>();
                require(Label("Player Career Coach Scout Nickname").text == member.nickname &&
                    Label("Player Career Coach Scout Club").text == rival.name &&
                    Label("Player Career Coach Scout Position").text == position.text &&
                    button("Open Career Member Bag") == null, $"Wrong friendly member at {slot}.");
            }
            press(Card(rival.members[4].id));
            yield return new WaitForSecondsRealtime(.55f);
            CheckSlot(4);
            playerCareer.ConfirmPreparationFromKeyboard();
            yield return null;
            CheckSlot(4);
            foreach (var frame in capture("Scout")) yield return frame;
            press("Next Player Career Coach Scout Member");
            yield return null;
            CheckSlot(0);
            press("Open Player Career Coach Scout Talents");
            foreach (var frame in capture("ScoutTalents")) yield return frame;
            press("Previous Player Career Coach Scout Member");
            yield return null;
            CheckSlot(4);
            press("Open Player Career Coach Scout Heroes");
            yield return null;
            press(GetComponentsInChildren<Button>().First(b =>
                b.name.StartsWith("Player Career Coach Scout Hero ", StringComparison.Ordinal)).name);
            yield return new WaitForSecondsRealtime(.5f);
            require(button("Manage Career Member Skills") == null && button("Inspect Career Member Hero") != null,
                "Friendly opponent hero pool should be view-only.");
            foreach (var frame in capture("ScoutHeroes")) yield return frame;
            press("Close Career Member Heroes");
            yield return null;
            press("Close Player Career Coach Scout");
            yield return null;
            require(button("Close Player Career Coach Scout") == null && career.DailyPracticeRemaining == remaining &&
                button("Select Player Career Evening Opponent 103").transform.Find("Selected").gameObject.activeInHierarchy &&
                File.ReadAllText(save) == before, "Scouting changed the friendly rival, allowance or save.");
            foreach (var frame in capture("ScoutReturn")) yield return frame;
        }

        private IEnumerable SelectDraftOpponent(Action<string> press, Func<string, Button> button,
            Func<string, IEnumerable> capture, Action<bool, string> require, bool inspect = false)
        {
            press("Enter Free Time Activity");
            AdvanceCoachLine(press);
            foreach (var frame in capture("Coach")) yield return frame;
            press("Player Career Coach Choice 3");
            yield return null;
            for (int i = 0; i < 20 && button("Advance Player Career Coach Dialogue") != null; i++)
            {
                press("Advance Player Career Coach Dialogue");
                yield return null;
            }
            foreach (var frame in capture("Opponents")) yield return frame;
            press("Select Player Career Evening Opponent 103");
            yield return null;
            if (inspect)
                foreach (var frame in InspectFriendlyMembers(playerCareer.StandaloneCareer, press, button, capture, require))
                    yield return frame;
            press("Confirm Player Career Evening Opponent");
            yield return null;
        }

        private IEnumerable InspectLineupPlayers(LegacyPlayerCareer career, Action<string> press,
            Func<string, Button> button, Func<string, IEnumerable> capture, Action<bool, string> require)
        {
            string path = Path.Combine(Application.persistentDataPath, career.SaveFileName);
            string before = File.ReadAllText(path);
            var players = career.TeamMembers().ToArray();
            var opponent = career.ActivePracticeOpponent;
            const string change = "Switch Player Career Lineup Team";
            const string back = "Close Player Career Coach Scout";
            Text Value(string id) => GetComponentsInChildren<Text>().Single(text => text.name == id);

            void Check(bool away, int slot)
            {
                int player = players[slot];
                string name = away ? opponent.opponents[slot].nickname :
                    player == 0 ? career.PlayerNickname : career.PracticeMember(player).nickname;
                var label = Value("Player Career Coach Scout Nickname");
                require(label.text == name && label.cachedTextGenerator.characterCountVisible >= name.Length &&
                    Value("Player Career Coach Scout Club").text == (away ? opponent.name : career.TeamName) &&
                    button(change) != null && button("Open Career Member Bag") == null,
                    $"Wrong lineup profile at side {away}, slot {slot}.");
            }

            foreach (bool away in new[] { false, true })
            {
                press(away ? "Career Practice Rival 4" : "Career Practice Starter 4");
                yield return new WaitForSecondsRealtime(.55f);
                Check(away, 4);
                playerCareer.ConfirmPreparationFromKeyboard();
                yield return null;
                Check(away, 4);
                foreach (var frame in capture(away ? "LineupAway" : "LineupHome")) yield return frame;
                press("Next Player Career Coach Scout Member");
                yield return null;
                Check(away, away ? 0 : 5);
                press("Open Player Career Coach Scout Talents");
                yield return null;
                press(change);
                yield return null;
                Check(!away, 0);
                require(button("Open Player Career Coach Scout Heroes") != null,
                    "Changing team must retain the talent tab.");
                foreach (var frame in capture(away ? "SwitchHome" : "SwitchAway")) yield return frame;
                press("Previous Player Career Coach Scout Member");
                yield return null;
                Check(!away, away ? 5 : 4);
                press(back);
                yield return null;
                require(button(back) == null && button("Confirm Player Career Practice Lineup") != null &&
                    button("Choose Player Career Lineup Slot 5") == null && career.TeamMembers().SequenceEqual(players) &&
                    File.ReadAllText(path) == before, "Viewing a player changed the lineup, save or preparation step.");
            }
            foreach (var frame in capture("LineupBack")) yield return frame;
        }

        private IEnumerable InspectDraftBench(LegacyPlayerCareer career, string phase, Action<string> press,
            Func<string, Button> button, Func<string, IEnumerable> capture, Action<bool, string> require)
        {
            bool equipped = phase == "DraftEquipped", library = phase == "DraftLibrary";
            foreach (var step in SelectDraftOpponent(press, button, capture, require, equipped || library)) yield return step;
            if (equipped || library)
                foreach (var step in InspectLineupPlayers(career, press, button, capture, require)) yield return step;
            int slot = library ? Array.IndexOf(career.TeamMembers().ToArray(), 0) : equipped ? 0 : phase[^1] - '0';
            int[] starterPicks = library ? new[] { 5, 6, 22 } : new[] { 1 };
            int[] reservePicks = equipped ? new[] { 9, 27, 28 } : new[] { 2 };
            int starter = career.TeamMembers()[slot], reserve = career.TeamMembers()[5];
            string Name(int id) => id == 0 ? career.PlayerNickname : career.PracticeMember(id).nickname;
            LegacyPlayerCareer Reload()
            {
                var entry = LegacyPlayerCareerStore.Discover(Application.persistentDataPath)
                    .Single(item => item.Store.FileName == career.SaveFileName);
                return new LegacyPlayerCareer(entry.Store, entry.Store.Load());
            }
            IEnumerable Choose(params int[] heroes)
            {
                press("Edit Player Career Pick Priorities " + slot);
                yield return null;
                foreach (int hero in heroes)
                {
                    string choice = "Select Player Career Draft Hero " + hero;
                    var card = (RectTransform)button(choice).transform;
                    var list = card.GetComponentInParent<ScrollRect>();
                    var viewport = list.viewport;
                    Canvas.ForceUpdateCanvases();
                    var local = viewport.InverseTransformPoint(card.TransformPoint(card.rect.center));
                    if (!viewport.rect.Contains(local))
                    {
                        var camera = viewport.GetComponentInParent<Canvas>().worldCamera;
                        Vector2 point = RectTransformUtility.WorldToScreenPoint(camera, viewport.TransformPoint(viewport.rect.center));
                        var wheel = new PointerEventData(EventSystem.current)
                        {
                            position = point, scrollDelta = Vector2.up * ((local.y - viewport.rect.center.y) / list.scrollSensitivity)
                        };
                        var hits = new System.Collections.Generic.List<RaycastResult>();
                        EventSystem.current.RaycastAll(wheel, hits);
                        require(hits.Count > 0 &&
                            ExecuteEvents.ExecuteHierarchy(hits[0].gameObject, wheel, ExecuteEvents.scrollHandler) == list.gameObject,
                            "The wheel must reach the original hero grid.");
                        yield return null;
                        foreach (var step in capture("Scroll" + hero)) yield return step;
                    }
                    press(choice);
                    yield return null;
                }
                press("Confirm Player Career Hero Priorities");
                yield return null;
            }
            IEnumerable Swap(int expected, string label)
            {
                press("Reopen Player Career Lineup");
                yield return null;
                press("Swap Player Career Starter " + slot);
                yield return null;
                if (library && expected == 0)
                {
                    foreach (var frame in capture("Replacement")) yield return frame;
                    var replacement = button("Choose Player Career Lineup Slot 5").transform.Find("Name").GetComponent<Text>();
                    require(replacement.text == career.PlayerNickname && replacement.cachedTextGenerator.characterCountVisible >= replacement.text.Length,
                        "The reserve selector must display the complete player nickname.");
                }
                press("Choose Player Career Lineup Slot 5");
                foreach (var step in capture(label + "Lineup")) yield return step;
                press("Open Player Career BP Settings");
                foreach (var step in capture(label)) yield return step;
                var row = button("Edit Player Career Pick Priorities " + slot).transform.parent;
                var name = row.Find("Player/Name").GetComponent<Text>();
                var icon = row.Find("Pick").GetChild(0).Find("Icon").GetComponent<Image>();
                var restored = Reload();
                require(restored.TeamMembers()[slot] == expected && name.text == Name(expected) &&
                    name.cachedTextGenerator.characterCountVisible >= name.text.Length &&
                    icon.gameObject.activeInHierarchy == restored.PracticePicks(expected).Any(),
                    "The returning starter must own the visible name and pick priority: " + label);
            }
            press("Confirm Player Career Practice Lineup");
            yield return null;
            press("Set Player Career Draft CustomAuto");
            yield return null;
            foreach (var step in Choose(starterPicks)) yield return step;
            foreach (var step in Swap(reserve, "Reserve")) yield return step;
            require(!career.PracticePicks(reserve).Any(), "The replacement cannot inherit the starter's picks.");
            foreach (var step in Choose(reservePicks)) yield return step;
            foreach (var step in Swap(starter, "Returned")) yield return step;
            if (!library)
                foreach (var step in Swap(reserve, "Recalled")) yield return step;
            var saved = Reload();
            require(saved.PracticePicks(starter).SequenceEqual(starterPicks) &&
                saved.PracticePicks(reserve).SequenceEqual(reservePicks), "Both lists must survive repeated swaps and a reload.");
            press("Proceed to Player Career Draft Tutorial");
            yield return null;
            press("Skip Player Career Draft Tutorial");
            yield return null;
            press("BtnStep");
            foreach (var step in capture("Locked")) yield return step;
            var pick = career.PracticePick(0, slot);
            var used = career.PracticeDraftDecisions.TakeWhile(move => move.IsBan || move.Side != 0 || move.Slot != slot)
                .Select(move => move.HeroId).ToArray();
            int available = (library ? starterPicks : reservePicks).FirstOrDefault(hero => !used.Contains(hero));
            require((available == 0 || pick.HeroId == available) && (!equipped || available > 0),
                "Custom auto must use the incoming starter's first available choice.");
            press("Confirm Player Career Draft");
            yield return null;
            press("Player Career Preparation Tab BP");
            yield return null;
            string target = "Change Player Career Draft Skill " + slot;
            var member = button(target).transform.parent;
            require(member.Find("Role/Name").GetComponent<Text>().text == Name(library ? starter : reserve) &&
                Reload().PracticePick(0, slot).HeroId == pick.HeroId, "Show the new starter on the locked draft.");
            press(target);
            foreach (var step in capture("Skills")) yield return step;
            var skill = career.PracticeMatchSkill(0, slot);
            if (library)
            {
                void CheckRows()
                {
                    var labels = GetComponentsInChildren<Text>().Where(t => t.name == "Name" &&
                        t.transform.parent.name == "Role" && t.transform.parent.parent.Find("Skill/Name") != null).ToArray();
                    require(labels.Length >= 2, "Inspect both active sides of the draft.");
                    foreach (var text in labels)
                    {
                        var row = text.transform.parent.parent;
                        Bounds Box(Transform child) => RectTransformUtility.CalculateRelativeRectTransformBounds(row, child);
                        var name = Box(text.transform);
                        var level = row.Find("Role/Level").GetComponent<Text>();
                        require(level.isActiveAndEnabled && level.text.StartsWith("Lv. ") &&
                            level.cachedTextGenerator.characterCountVisible >= level.text.Length &&
                            level.cachedTextGenerator.lineCount == 1, "Draw the player level on both teams: " + row.name);
                        require(!name.Intersects(Box(row.Find("Skill/Name"))) && !name.Intersects(Box(level.transform)) &&
                            !name.Intersects(Box(row.Find("Role/Position"))) &&
                            text.cachedTextGenerator.characterCountVisible >= text.text.Length,
                            "Keep nickname, level and skill separate on both sides: " + row.name);
                    }
                }
                CheckRows();
                var nickname = member.Find("Role/Name").GetComponent<Text>();
                require(nickname.cachedTextGenerator.characterCountVisible >= nickname.text.Length &&
                    nickname.cachedTextGenerator.lineCount <= 2, "Fit the nickname between the position and the level.");
                var optionsByLevel = career.CompatibleResearchSkills(pick.HeroId).OrderByDescending(s => s.level).ToArray();
                require(optionsByLevel.Length == 5 && skill?.index == optionsByLevel[0].index,
                    "Show the whole list, with the highest level equipped.");
                string last = "Choose Player Career Draft Skill " + optionsByLevel[^1].index;
                var bottom = button(last);
                var list = bottom.GetComponentInParent<ScrollRect>();
                var viewport = list.viewport;
                var wheel = new PointerEventData(EventSystem.current)
                {
                    position = RectTransformUtility.WorldToScreenPoint(viewport.GetComponentInParent<Canvas>().worldCamera,
                        viewport.TransformPoint(viewport.rect.center)),
                    scrollDelta = Vector2.down * 40
                };
                var hits = new System.Collections.Generic.List<RaycastResult>();
                EventSystem.current.RaycastAll(wheel, hits);
                require(hits.Count > 0 && list.content.rect.height > viewport.rect.height &&
                    ExecuteEvents.ExecuteHierarchy(hits[0].gameObject, wheel, ExecuteEvents.scrollHandler) == list.gameObject,
                    "Wheel over the list must reach the last match skill.");
                yield return null;
                foreach (var frame in capture("Last")) yield return frame;
                press(last);
                foreach (var frame in capture("Changed")) yield return frame;
                require(!button(last).IsInteractable() && Reload().PracticeMatchSkill(0, slot)?.index == optionsByLevel[^1].index,
                    "Changing from the best skill to the last one must update the match save.");
                press("Close Player Career Draft Skills");
                yield return null;
                press(target);
                foreach (var frame in capture("Restored")) yield return frame;
                var summary = list.transform.parent.Find("Title (2)").GetComponent<Text>();
                require(summary.text.Contains("5/5") && summary.cachedTextGenerator.characterCountVisible >= summary.text.Length,
                    "Identify the equipped skill in the full list.");
                require(!button(last).IsInteractable() &&
                    viewport.rect.Contains(viewport.InverseTransformPoint(button(last).transform.position)),
                    "Reopening must scroll the equipped skill back into view.");
                press("Close Player Career Draft Skills");
                yield return null;
                press("Open Player Career Draft Details");
                foreach (var frame in capture("Details")) yield return frame;
                CheckRows();
                var captions = GetComponentsInChildren<Text>().Where(t => t.text == career.PlayerNickname).ToArray();
                require(captions.Length > 0 && captions.All(t => t.cachedTextGenerator.characterCountVisible >= t.text.Length),
                    "Keep the long name visible when comparing heroes.");
                press("Draft Detail BtnBack");
                foreach (var frame in capture("Back")) yield return frame;
                yield break;
            }
            var options = career.PracticeDraftSkills(slot);
            if (equipped)
                require(skill != null && options.Count == 1, "The real reserve must equip his compatible technique.");
            require(options.All(choice => button("Choose Player Career Draft Skill " + choice.index)?.IsInteractable() ==
                (choice.index != skill?.index)) && (skill == null || options.Any(item => item.index == skill.index)),
                "Only the reserve's actual choices may appear. Its equipped technique cannot be equipped twice.");
            press("Close Player Career Draft Skills");
            yield return null;
            require(Reload().PracticeMatchSkill(0, slot)?.index == skill?.index, "Closing the inspector must preserve the match skill.");
        }

        private IEnumerable InspectDraftClock(LegacyPlayerCareer career, bool manual, string save,
            Action<string> press, Func<string, Button> button, Func<string, IEnumerable> capture, Action<bool, string> require)
        {
            foreach (var step in SelectDraftOpponent(press, button, capture, require)) yield return step;
            press("Confirm Player Career Practice Lineup");
            yield return null;
            press(manual ? "Set Player Career Draft Hand" : "Set Player Career Draft CustomAuto");
            yield return null;
            if (!manual)
            {
                press("Edit Player Career Ban Priorities");
                yield return null;
                press("Select Player Career Draft Hero 1");
                press("Select Player Career Draft Hero 3");
                press("Confirm Player Career Hero Priorities");
                yield return null;
            }
            press("Proceed to Player Career Draft Tutorial");
            yield return null;
            press("Skip Player Career Draft Tutorial");
            yield return null;
            var board = GetComponentInChildren<LegacyPlayerCareerDraftPlayback>().transform;
            int Clock(string side)
            {
                var timer = board.Find(side + "Timer");
                var label = timer.GetComponentInChildren<Text>(true);
                var art = timer.GetComponent<Image>();
                require(!art.raycastTarget && !label.raycastTarget && art.sprite != null, "The clock must not block the board.");
                return timer.gameObject.activeInHierarchy ? int.Parse(label.text) : 0;
            }

            void SwitchMode(LegacyPlayerCareer.DraftMode mode, string side, int seconds)
            {
                var toggle = board.Find("BanPanel/Controller/" + mode).GetComponent<Toggle>();
                ClickStandalone(toggle);
                require(career.EffectivePracticeDraftMode == mode && toggle.isOn && Clock(side) == seconds,
                    $"Changing to {mode} restarted the {side} timer or lost the selection.");
            }

            void CheckMarker(int side = -1, int slot = -1, bool ban = true)
            {
                var visible = board.GetComponentsInChildren<Image>().Where(image =>
                    image.name == "select" && image.transform.parent.name.Contains(" Ban ") ||
                    image.name == "Select" && image.transform.parent.name == "Hero" &&
                    image.transform.parent.parent.name.Contains(" Pick ")).ToArray();
                if (side < 0)
                {
                    require(visible.Length == 0, "Remove the acting slot after the final pick.");
                    return;
                }
                string row = $"Player Career Draft {side} {(ban ? "Ban" : "Pick")} {slot}";
                var target = visible.Single();
                require(target.sprite != null && !target.raycastTarget && target.color.g > target.color.r &&
                    (ban ? target.transform.parent : target.transform.parent.parent).name == row,
                    "Highlight only the acting slot with the original green frame.");
            }
            require(Clock("Blue") == 3 && Clock("Red") == 0 && career.PracticeDraftTurn == 0, "Begin with blue at three.");
            CheckMarker(0, 0);
            string initial = File.ReadAllText(save);
            foreach (var frame in capture("Blue3")) yield return frame;
            if (manual)
            {
                yield return new WaitForSecondsRealtime(3.25f);
                require(career.PracticeDraftNeedsInput && Clock("Blue") == 3 && File.ReadAllText(save) == initial,
                    "Manual BP must wait past the automatic deadline.");
                press("Open Player Career Manual Draft Heroes");
                yield return null;
                press("Select Player Career Manual Draft Hero 1");
                foreach (var frame in capture("Manual")) yield return frame;
                var tier = button("Select Player Career Manual Draft Hero 1").transform.parent.Find("Level").GetComponent<Text>();
                var filter = GetComponentsInChildren<Dropdown>().Single(menu => menu.name == "Player Career Draft Mastery Filter");
                require(tier.cachedTextGenerator.characterCountVisible >= tier.text.Length &&
                    Enumerable.Range(0, 6).All(i => filter.options[i + 2].text == LegacyPlayerCareerResearchView.MasteryName(5 - i)) &&
                    filter.options.Skip(2).Take(6).Any(entry => entry.text == tier.text),
                    "Manual draft filters and hero cards must show the same six named tiers.");
                void CheckBackdrop(string name)
                {
                    var panel = board.Find(name);
                    var index = panel.GetSiblingIndex();
                    require(panel.gameObject.activeInHierarchy && index > 0 &&
                        board.GetChild(index - 1).TryGetComponent<RawImage>(out var sheet) &&
                        sheet.name == "Modal Background" && sheet.isActiveAndEnabled && sheet.raycastTarget &&
                        sheet.texture is RenderTexture texture && texture.IsCreated(),
                        $"Freeze and block the lower draft layer behind {name}.");
                }
                const string picker = "Original Player Career Manual Draft Heroes";
                const string pools = "Compare Player Career Draft Pools";
                CheckBackdrop(picker);
                var key = (RectTransform)button(pools).transform.Find("Image");
                var label = button(pools).GetComponentInChildren<Text>().rectTransform;
                require(key.TransformVector(Vector3.right).x > 0 &&
                    key.TransformPoint(key.rect.max).x < label.TransformPoint(label.rect.min).x,
                    "Show the Space key without mirroring or overlapping the caption.");
                press(pools);
                foreach (var frame in capture("ManualDetails")) yield return frame;
                CheckBackdrop("Career Draft Details");
                press("Draft Detail BtnBack");
                foreach (var frame in capture("ManualReturn")) yield return frame;
                CheckBackdrop(picker);
                require(button("Lock Player Career Draft Hero").IsInteractable() && Clock("Blue") == 3 &&
                    career.PracticeDraftTurn == 0 && File.ReadAllText(save) == initial,
                    "Keep the selected hero and draft clock while comparing both pools.");
                press("Lock Player Career Draft Hero");
                yield return null;
            }
            else
            {
                while (Clock("Blue") == 3) yield return null;
                require(Clock("Blue") == 2, "Blue countdown must show two.");
                SwitchMode(LegacyPlayerCareer.DraftMode.Hand, "Blue", 2);
                var manualSlot = File.ReadAllText(save);
                foreach (var frame in capture("Manual2")) yield return frame;
                yield return new WaitForSecondsRealtime(3.1f);
                require(Clock("Blue") == 2 && career.PracticeDraftNeedsInput && career.PracticeDraftTurn == 0 &&
                    File.ReadAllText(save) == manualSlot, "The manual clock must wait at the interrupted second.");
                SwitchMode(LegacyPlayerCareer.DraftMode.FullAuto, "Blue", 2);
                yield return null;
                SwitchMode(LegacyPlayerCareer.DraftMode.CustomAuto, "Blue", 2);
                initial = File.ReadAllText(save);
                foreach (var frame in capture("Blue2")) yield return frame;
                press("BtnCollocationView");
                foreach (var frame in capture("Synergy")) yield return frame;
                yield return new WaitForSecondsRealtime(3.1f);
                require(Clock("Blue") == 0 && Clock("Red") == 0 && File.ReadAllText(save) == initial,
                    "Do not advance beneath the synergy list.");
                press("BtnHeroView");
                require(Clock("Blue") == 2, "Resume the remaining time.");
                while (Clock("Blue") == 2) yield return null;
                require(Clock("Blue") == 1, "Blue countdown must show one.");
                foreach (var frame in capture("Blue1")) yield return frame;
                while (career.PracticeDraftTurn == 0) yield return null;
            }
            require(career.PracticeDraftTurn == 1 && Clock("Blue") == 0 && Clock("Red") == 3 &&
                career.PracticeDraftDecisions.Single().HeroId == 1, "Commit the chosen blue ban once, then start red.");
            CheckMarker(1, 0);
            foreach (var frame in capture("Red3")) yield return frame;
            if (manual)
            {
                while (Clock("Red") == 3) yield return null;
                SwitchMode(LegacyPlayerCareer.DraftMode.FullAuto, "Red", 2);
                yield return null;
                SwitchMode(LegacyPlayerCareer.DraftMode.Hand, "Red", 2);
                foreach (var frame in capture("Red2")) yield return frame;
                double deadline = Time.realtimeSinceStartupAsDouble + 6;
                while (career.PracticeDraftTurn == 1 && Time.realtimeSinceStartupAsDouble < deadline)
                    yield return null;
                require(career.PracticeDraftTurn == 2 && Clock("Blue") == 3 && career.PracticeDraftNeedsInput,
                    "Hand mode pauses only our turn. The opponent must still finish the ban.");
                CheckMarker(0, 1);
            }
            else
            {
                while (career.PracticeDraftTurn < 6) yield return null;
                CheckMarker(0, 0, false);
                foreach (var frame in capture("BluePick")) yield return frame;
                while (career.PracticeDraftTurn < 7) yield return null;
                CheckMarker(1, 0, false);
                require(career.PracticeDraftDecisions.Count(move => move.IsBan) == 6 && Clock("Red") == 3,
                    "Complete both teams' bans and the first blue pick.");
                foreach (var frame in capture("FirstPick")) yield return frame;
            }
            var previous = career.PracticeDraftDecisions.Select(move => move.HeroId).ToArray();
            press("BtnStep");
            foreach (var frame in capture("Complete")) yield return frame;
            CheckMarker();
            var heroes = career.PracticeDraftDecisions.Select(move => move.HeroId).ToArray();
            require(career.AwaitingDraftConfirmation && Clock("Blue") == 0 && Clock("Red") == 0 &&
                heroes.Length == 16 && heroes.Distinct().Count() == 16 && heroes.Take(previous.Length).SequenceEqual(previous),
                "Fast completion must keep prior decisions and remove both timers.");
        }

        private IEnumerable InspectAprilCoach(LegacyPlayerCareer career, Action<string> press, Func<string, Button> button,
            Func<string, IEnumerable> capture, Action<bool, string> require)
        {
            const string advance = "Advance Player Career Story", rest = "Advance Player Career Rest";
            int cash = career.Money, xp = career.GameExperience(0);
            float stress = career.Stress;
            var room = Resources.Load<Texture2D>("PlayerCareer/FreeTime/club");
            var coach = Resources.Load<Sprite>("PlayerCareer/Coach/portrait");
            require(career.UsesOpeningSchedule && career.Date == new DateTime(2017, 4, 10) && room != null && coach != null,
                "Resume the released first noon with the training room and coach.");
            IEnumerable Lines(string period, params string[] ids)
            {
                foreach (string id in ids)
                {
                    var speech = GetComponentInChildren<LegacyPlayerCareerDialogueReveal>();
                    require(career.Node.id == id && career.Node.actor == 16 && speech != null &&
                        career.ActiveLadderGoal == null && career.EveningOpponents.Count == 0 &&
                        GameObject.Find("Career Story Summary") == null, $"Show the coach before unlocking activities at {id}.");
                    if (speech.Printing) press(advance);
                    Canvas.ForceUpdateCanvases();
                    var subtitles = speech.transform.parent;
                    var text = speech.GetComponent<Text>();
                    string line = text.text.Replace("<color=#238BFF>", "").Replace("</color>", "");
                    require(!speech.Printing && career.Node.id == id && subtitles.parent.name == "Original Career Qualifier Subtitles" &&
                        GameObject.Find("Original Career Qualifier Scene").GetComponent<RawImage>().texture == room &&
                        subtitles.Find("Portrait").GetComponent<Image>() is { isActiveAndEnabled: true } portrait && portrait.sprite == coach &&
                        subtitles.Find("NameBG/Name").GetComponent<Text>() is { isActiveAndEnabled: true } name &&
                        name.text == LegacyTitleGameSettings.Localize("赵峰", "Zhao Feng") &&
                        line == career.Substitute(LegacyPlayerCareerView.StoryLine(id, career.Node.text)) &&
                        line.Length > 0 && !line.Contains('{') && text.cachedTextGenerator.characterCountVisible >= line.Length &&
                        (!LegacyTitleGameSettings.English || !line.Any(c => c >= '一' && c <= '鿿')),
                        $"Finish the full localized coach line in its original layout without advancing {id}.");
                    if (id is "noon3:4" or "evening3:start")
                        foreach (var step in capture(period)) yield return step;
                    press(advance);
                    yield return null;
                }
            }
            foreach (var step in Lines("Noon", "noon3:start", "noon3:4", "noon3:6", "noon3:8")) yield return step;
            require(career.Node.id == "noon3:free" && GetComponentInChildren<LegacyPlayerCareerDialogueReveal>() == null,
                "Hand control back to the first noon dorm entrance.");
            press(advance);
            yield return null;
            press("Use Original Player Career Bed");
            yield return null;
            press("Player Career Rest Choice 0");
            yield return null;
            press(rest);
            float deadline = Time.realtimeSinceStartup + 8f;
            while (career.Node.id == "noon3:rest-stress" && Time.realtimeSinceStartup < deadline) yield return null;
            // Wait for the new subtitle to reach the canvas before performing the next pointer hit.
            yield return null;
            require(career.Node.id == "noon3:rest-time", "Wait for the bedroom stress receipt before the evening transition.");
            press(rest);
            deadline = Time.realtimeSinceStartup + 8f;
            while (career.Node.id == "evening3:transition" && Time.realtimeSinceStartup < deadline) yield return null;
            yield return null;
            foreach (var step in Lines("Evening", "evening3:start", "evening3:4")) yield return step;
            require(career.Node.id == "evening3:free" && career.ActiveLadderGoal?.score == 2250 && career.EveningOpponents.Count == 3 &&
                GetComponentInChildren<LegacyPlayerCareerDialogueReveal>() == null &&
                career.Money == cash && career.GameExperience(0) == xp && career.Stamina == 50 &&
                Mathf.Approximately(career.Stress, Mathf.Max(0, stress - LegacyPlayerCareer.BedroomStressRelief)),
                "Unlock the first targets after both lines with just one rest and no extra training payout.");
            press("Open Player Career Evening Coach");
            yield return null;
            require(button("Player Career Coach Choice 1") != null, "Continue to the evening coach menu.");
            press("Player Career Coach Choice 3");
            yield return null;
            const string next = "Advance Player Career Coach Dialogue";
            const string confirmOpponent = "Confirm Player Career Evening Opponent";
            var invitation = GameObject.Find("Player Career Coach Dialogue Line").GetComponent<Text>();
            var invitationPortrait = invitation.transform.parent.Find("Portrait").gameObject;
            var invitationName = invitation.transform.parent.Find("NameBG").gameObject;
            foreach (var line in LegacyPlayerCareer.OriginalCoach.friendly)
            {
                require(career.DailyPracticeRemaining == 1 && invitation.text == LegacyPlayerCareer.CoachCopy(line) &&
                    invitationPortrait.activeInHierarchy && invitationName.activeInHierarchy && button(confirmOpponent) == null,
                    "Keep both coach lines before reserving the evening scrim.");
                press(next);
                yield return null;
            }
            require(career.Node.action == "CalendarFriendlyOpponents" && career.DailyPracticeRemaining == 0 &&
                invitation.isActiveAndEnabled && !invitationPortrait.activeInHierarchy && !invitationName.activeInHierarchy &&
                invitation.text == LegacyTitleGameSettings.Localize("选择一支战队作为训练对手。", "Choose a team as a training opponent.") &&
                invitation.cachedTextGenerator.characterCountVisible >= invitation.text.Length && button(confirmOpponent) == null,
                "Reserve one attempt before the narrator asks for a rival. The list must wait for input.");
            foreach (var step in capture("ScrimPrompt")) yield return step;
            press(next);
            yield return null;
            press("Select Player Career Evening Opponent 102");
            yield return null;
            press(confirmOpponent);
            yield return null;
            press("Return from Player Career Practice Overview");
            yield return null;
            require(button(confirmOpponent) != null && button(next) == null && career.DailyPracticeRemaining == 0 &&
                career.CompletedEveningPracticeCount == 0, "Returning to the booked list must not replay the prompt or spend another attempt.");
            foreach (string id in new[] { "Select Player Career Evening Opponent 102", confirmOpponent,
                "Confirm Player Career Practice Lineup", "Proceed to Player Career Draft Tutorial" })
            {
                press(id);
                yield return null;
            }
            if (!career.PracticeDraftStarted)
            {
                press("Skip Player Career Draft Tutorial");
                yield return null;
            }
            foreach (string id in new[] { "BtnStep", "Confirm Player Career Draft", "Continue Player Career Preparation",
                "Continue Player Career Preparation", "Start Player Career Practice Match" })
            {
                press(id);
                yield return null;
            }
            deadline = Time.realtimeSinceStartup + 15f;
            while (!playerCareer.StandaloneMatchReady && Time.realtimeSinceStartup < deadline) yield return null;
            require(playerCareer.StandaloneMatchReady, "Start the evening practice on the same April 10 slot.");
            // Play out the actual draft and encounters. Either result must lead to the same bedtime narration.
            var match = playerCareer.StandaloneMatch;
            int moves = 0, attacks = 0;
            while (match.Result == null && match.TickCount < 2400)
            {
                if (match.PendingEncounter == null)
                {
                    if (!match.AdvanceTick()) break;
                    continue;
                }
                var outcome = LegacyCareerBoardValidation.ResolveBoard(match.CreatePendingBoard(), ref moves, ref attacks);
                require(match.TryApplyChessOutcome(outcome), "Apply the played encounter to the evening scrim.");
            }
            require(match.Result.HasValue, "The April 10 scrim must finish normally.");
            playerCareer.AdvancePracticeMatch(1f);
            yield return null;
            press("Confirm Player Career Match Result");
            yield return null;
            if (career.HasPendingSettlementAllocation)
            {
                press("Advance Player Career Settlement Level Up");
                yield return null;
                press("Return Player Career Qualifier Ability Points");
                yield return null;
            }
            var narration = GetComponentInChildren<LegacyPlayerCareerDialogueReveal>();
            require(career.Node.action == "CalendarFriendlyClose" && career.CompletedEveningPracticeCount == 1 &&
                career.DailyPracticeRemaining == 0 && narration != null && !narration.transform.parent.Find("Portrait").gameObject.activeInHierarchy &&
                !narration.transform.parent.Find("NameBG").gameObject.activeInHierarchy && GameObject.Find("Career Story Summary") == null,
                "Replace the first evening's summary with narration only after the match and any level-up.");
            if (narration.Printing) press(advance);
            foreach (var step in capture("Bedtime")) yield return step;
            var caption = narration.GetComponent<Text>();
            require(!narration.Printing && caption.text == LegacyTitleGameSettings.Localize("一直训练到很晚，精疲力尽。简单洗漱就上床睡觉了。",
                "You trained late. Exhausted, you washed up and went straight to bed.") &&
                caption.cachedTextGenerator.characterCountVisible >= caption.text.Length, "Read the complete fatigue line before sleeping.");
            press(advance);
            deadline = Time.realtimeSinceStartup + 12f;
            while (career.Node.id == "calendar:day:transition" && Time.realtimeSinceStartup < deadline) yield return null;
            require(career.Date == new DateTime(2017, 4, 11) && career.Node.id == "calendar:digA:2" &&
                career.DailyPracticeRemaining == 1 && career.Stamina == 90, "Begin the next morning with one fresh scrim.");
        }

        private IEnumerable StartAprilTraining(LegacyPlayerCareer career, Action<string> press, Action<bool, string> require)
        {
            for (int i = 0; i < 16 && career.Node.id != "calendar:train:start00"; i++)
            {
                PressStoryLine(press, career.IsAprilNarrative ? "Advance Player Career April Story" : "Advance Player Career Story");
                yield return null;
            }
            require(career.Node.id == "calendar:train:start00" &&
                GetComponentInChildren<LegacyPlayerCareerDialogueReveal>().GetComponent<Text>().text ==
                    LegacyTitleGameSettings.Localize("战队的日常训练要开始了。", "Time for daily team training."),
                "Start the team session in the original dialogue.");
            for (int i = 0; i < 2; i++)
            {
                PressStoryLine(press, "Advance Player Career Story");
                yield return null;
            }
            foreach (var step in SelectAprilTraining(press)) yield return step;
        }

        private static IEnumerable SelectAprilTraining(Action<string> press)
        {
            press("Select Player Career Training Plan 10001");
            yield return null;
            press("Confirm Player Career Training Plan");
            yield return null;
            press("Select Player Career Training Hero 1");
            yield return null;
            press("Confirm Player Career Training Hero");
            yield return null;
        }

        private IEnumerable InspectMorningTraining(LegacyPlayerCareer career, bool early, Action<string> press,
            Func<string, IEnumerable> capture, Action<bool, string> require, bool opening = false)
        {
            const string advance = "Advance Player Career Story", april = "Advance Player Career April Story";
            var date = new DateTime(2017, 4, opening ? 10 : early ? 12 : 13);
            string prefix = opening ? "morning3:" : "calendar:train:";
            require(career.Date == date && (opening
                ? career.UsesOpeningSchedule && career.Node.id == "morning3:plan" && career.Stamina == 90
                : career.Node.id == (early ? "april:early-training:2:intro:2" : "calendar:train:start00")),
                "Resume the correct authored morning.");
            float player = career.AccumulatedExperience(0), mid = career.AccumulatedExperience(18);
            int understanding = career.HeroUnderstanding(1);
            var start = opening ? SelectAprilTraining(press) : StartAprilTraining(career, press, require);
            foreach (var step in start) yield return step;
            var speech = GetComponentInChildren<LegacyPlayerCareerDialogueReveal>();
            var shade = GameObject.Find("Original Career Interview Black Screen").GetComponent<CanvasGroup>();
            string hero = career.TrainedHero.DisplayName;
            string drill = opening ? "morning3:start" : early ? "april:training:start" : "calendar:train:common";
            require(career.Node.id == drill + "02" &&
                speech.GetComponent<Text>().text == LegacyTitleGameSettings.Localize($"使用英雄： {hero} 开始了训练。", $"You start training with {hero}.") &&
                shade.alpha == 0, "Announce the selected hero in the training room before fading out.");
            if (speech.Printing) press(advance);
            foreach (var step in capture("Hero")) yield return step;
            PressStoryLine(press, early ? april : advance);
            for (int i = 0; i < 180 && shade.alpha < 1; i++) yield return null;
            require(shade.alpha == 1 && !shade.blocksRaycasts && career.Node.id == drill + "03",
                "Darken the background while training, keeping the dialogue clickable.");
            foreach (var step in capture("InProgress")) yield return step;
            for (int i = 0; i < 12 && career.Node.action != "TrainingResult"; i++)
            {
                if (career.Node.id == "april:early-training:2:exercise:4")
                    press("Player Career April Choice 1");
                else
                    PressStoryLine(press, career.IsAprilNarrative ? april : advance);
                yield return null;
            }
            require(career.Node.action == "TrainingResult" && career.Stamina == 50,
                "Each session must charge 40 stamina once on reaching the result.");
            press("Confirm Player Career Training Result");
            yield return null;
            require(career.Node.id == prefix + "stamina" && shade.alpha == 1 &&
                speech.GetComponent<Text>().text == LegacyTitleGameSettings.Localize("行动值减少40", "Stamina -40") &&
                (!opening || career.HeroUnderstanding(1) == understanding + 5) &&
                Mathf.Approximately(career.AccumulatedExperience(0), player + (early ? 7.2f : 4f)) &&
                Mathf.Approximately(career.AccumulatedExperience(18), mid + 4f),
                "Show the selected cost and pay only the eligible trainee the exercise bonus.");
            if (speech.Printing) press(advance);
            require(career.Node.id == prefix + "stamina" && GameObject.Find("Original Career Interview Stress Result") == null,
                "Finishing the subtitle must not also advance to the stamina effect.");
            foreach (var step in capture("Stamina")) yield return step;
            press(advance);
            var effect = GameObject.Find("Original Career Interview Stress Result");
            require(career.Node.id == prefix + "end03" && career.Stamina == 50 && effect != null &&
                effect.transform.Find("Value/Title").GetComponent<Text>().text == LegacyTitleGameSettings.Localize("行动值减少", "Stamina spent") &&
                effect.transform.Find("Value/Value").GetComponent<Text>().text == "-40",
                "The signed stamina card follows the subtitle without charging again.");
            foreach (var step in capture("Spent")) yield return step;
            if (career.Node.action == LegacyPlayerCareer.SettlementLevelUpAction)
            {
                press("Advance Player Career Settlement Level Up");
                yield return null;
                press("Confirm Player Career Qualifier Ability Points");
                yield return null;
            }
            for (int i = 0; i < 180 && shade.alpha > 0; i++) yield return null;
            require(shade.alpha == 0 && speech.GetComponent<Text>().text ==
                LegacyTitleGameSettings.Localize("战队日常训练结束了。", "Daily training is over."), "Restore the room after the receipt.");
            PressStoryLine(press, advance);
            string transition = opening ? "PracticeNextNoon" : "CareerCalendarTransition";
            for (int i = 0; i < 900 && career.Node.action == transition; i++) yield return null;
            // Tick mounts the noon coach. Give its graphic a frame to join the canvas before the pointer check.
            if (opening) yield return null;
            require((opening ? career.Node.id == "noon3:start" : career.IsNoonFreeTime) &&
                career.Date == date && career.Stamina == 50 && !effect.activeInHierarchy &&
                !career.SettleTraining(), "Leave training at noon with the cost and reward settled once.");
        }

        private IEnumerable InspectAprilTraining(LegacyPlayerCareer career, int answer, Action<string> press,
            Func<string, Button> button, Func<string, IEnumerable> capture, Action<bool, string> require)
        {
            const string advance = "Advance Player Career Story", choice = "Player Career Dialogue Choice ";
            int[] members = { 0, 18, 21 };
            var before = members.Select(career.AccumulatedExperience).ToArray();
            bool PaidOnce(LegacyPlayerCareer state, int regular) => members.Select((id, i) =>
                Mathf.Approximately(state.AccumulatedExperience(id), before[i] + regular + (i == answer ? 20 : 0))).All(ok => ok);
            require(career.Date == new DateTime(2017, 4, 11) && career.Node.id == "calendar:digA:2" &&
                GetComponentsInChildren<RawImage>().Any(bg => bg.name == "Original Career Qualifier Scene" &&
                    bg.texture == Resources.Load<Texture2D>("PlayerCareer/FreeTime/club")),
                "Enter the April 11 briefing in the training room.");
            foreach (var step in StartAprilTraining(career, press, require)) yield return step;
            for (int i = 0; i < 12 && career.Node.id != "calendar:digB:12"; i++)
            {
                PressStoryLine(press, advance);
                yield return null;
            }
            require(career.Node.id == "calendar:digB:12" && button(advance) == null && button(choice + 3) == null,
                "The exercise needs exactly three options and no full-screen advance target.");
            yield return new WaitForSecondsRealtime(.55f);
            foreach (var step in capture("Choices")) yield return step;
            var captions = LegacyTitleGameSettings.English
                ? new[] { "Focus on my own lane", "Help IceSword in mid", "Secure the buff with Anword" }
                : new[] { "专注自身", "前往中路帮助IceSword", "前往野区和Anword收掉buff" };
            for (int i = 0; i < 3; i++)
            {
                var option = button(choice + i);
                var label = option.GetComponentInChildren<Text>();
                var rect = (RectTransform)option.transform;
                var pointer = new PointerEventData(EventSystem.current) { position = RectTransformUtility.WorldToScreenPoint(
                    label.canvas.worldCamera, rect.TransformPoint(rect.rect.center)) };
                var hits = new System.Collections.Generic.List<RaycastResult>();
                EventSystem.current.RaycastAll(pointer, hits);
                require(option.IsInteractable() && label.text == captions[i] && label.cachedTextGenerator.characterCountVisible >= label.text.Length &&
                    hits.Count > 0 && ExecuteEvents.GetEventHandler<IPointerClickHandler>(hits[0].gameObject) == option.gameObject,
                    "Each original training option must be legible and receive its own click: " + i);
            }
            press(choice + answer);
            yield return null;
            require(career.Node.id == new[] { "calendar:digB:20", "calendar:digB:28", "calendar:digB:37" }[answer] &&
                members.Select(career.AccumulatedExperience).SequenceEqual(before), "Read the correct outcome before paying XP.");
            PressStoryLine(press, advance);
            var effect = GameObject.Find("Original Career Interview Stress Result");
            require(career.Node.id == "calendar:digB:26" && PaidOnce(career, 0) &&
                (answer == 0 ? effect != null && effect.transform.Find("Value/Value").GetComponent<Text>().text == "+20" &&
                    effect.transform.Find("Value/Title").GetComponent<Text>().text == LegacyTitleGameSettings.Localize("经验增加", "XP gained")
                    : effect == null), "Only personal XP has a popup. Teammate awards must resume the dialogue directly.");
            foreach (var step in capture("Outcome")) yield return step;
            for (int i = 0; i < 6 && career.Node.action != "TrainingResult"; i++)
            {
                PressStoryLine(press, advance);
                yield return null;
            }
            require(career.Stamina == 50 && PaidOnce(career, 0), "Training costs 40 stamina before the normal reward.");
            press("Confirm Player Career Training Result");
            yield return null;
            var store = LegacyPlayerCareerStore.Discover(Application.persistentDataPath)
                .Single(entry => entry.Store.FileName == career.SaveFileName).Store;
            var loaded = new LegacyPlayerCareer(store, store.Load());
            require(PaidOnce(loaded, 4) && !loaded.TryAdvanceCalendarTrainingAward() && !loaded.SettleTraining(),
                "Reload the separate 20 XP choice and 4 XP team reward without a second claim.");
        }

        private IEnumerator InspectExploration(string phase, Action<string> press, Func<string, Button> button,
            Func<string, string> snapshot, Action<bool, string> require)
        {
            bool aprilTraining = phase is "AprilTraining" or "AprilTrainingMid" or "AprilTrainingJungle";
            bool aprilMorning = phase == "AprilCoach" && Environment.GetCommandLineArgs().Contains("-checkAprilMorning");
            bool incoming = phase == "PhoneVisit";
            bool bookshop = phase is "MentorApril" or "MentorJune" or "MentorPair";
            bool tour = phase.StartsWith("MentorTour", StringComparison.Ordinal);
            int route = tour ? int.Parse(phase.Substring("MentorTour".Length)) : 0;
            bool mentor = tour || bookshop || phase is "MentorVisit" or "MentorCinema";
            bool aprilResult = phase is "AprilWin" or "AprilLoss";
            bool results = phase is "BallotEligible" or "BallotLoss" or "BallotClosed";
            bool vote = results || aprilResult || phase is "CityVote" or "AprilVote" or "BallotRegistered" or "BallotNoon";
            bool bar = phase is "BarVisit" or "BarBroke" or "BarExact";
            bool dorm = phase is "DormNap" or "DormPC" or "DormForum";
            bool shopping = phase is "Restaurant" or "BookVisit" or "SocialFeed" or "FoodUse" or "FoodReturn";
            bool noon = shopping || phase is "FoodPressure" or "PlanStore" or "PlanJuneStore" || dorm || mentor || incoming || vote || phase is "HeroCatalog" or "CareerRoster" or "FreeNoon" or "QuizStart";
            bool quizStart = phase == "QuizStart", quizResume = phase == "QuizResume";
            string save;
            int rank = InspectRankLevel(phase);
            if (quizResume || phase is "ContactReload" or "RankReload" or "FoodReturn" or "LadderResume" or
                "NightPCReload" or "NightBedReload")
            {
                var last = LegacyPlayerCareerStore.Discover(Application.persistentDataPath).First();
                save = Path.Combine(Application.persistentDataPath, last.Store.FileName);
            }
            else
            {
                string fixture = rank > 0 || phase is "CareerSettings" or "CareerRoster" or "HeroCatalog"
                    ? "FreeNoon" : phase == "ContactQueue" ? "PhoneVisit" : phase switch
                    {
                        _ when aprilTraining => "AprilTraining",
                        _ when aprilMorning => "AprilMorning",
                        "NightBed" or "NightPC" or "NightMap" or "DraftClock" or "DraftHand" or "DraftBench0" or "DraftBench1" or "DraftBench2" or "DraftBench3" or "DraftBench4" or "DraftEquipped" => "FreeEvening",
                        "DayMap" => "FreeNoon",
                        _ when tour => "MentorVisit",
                        "MentorApril" or "MentorJune" or "MentorPair" or "DraftLibrary" => "MentorVisit",
                        "MentorLimit" or "MentorNear" or "MentorOver" => "MentorTrain",
                        "PlanAprilFans" => "PlanFans",
                        "PlanJuneStore" => "PlanStore",
                        _ => phase
                    };
                string source = Path.Combine(Application.dataPath, "..", "Samples", fixture + ".json");
                save = Path.Combine(Application.persistentDataPath, "legacy-player-career." + Guid.NewGuid().ToString("N") + ".json");
                File.Copy(source, save);
                File.SetLastWriteTimeUtc(save, DateTime.UtcNow);
            }
            if (phase == "ContactQueue")
                PrepareContactQueue(save);
            if (phase is "MentorLimit" or "MentorNear" or "MentorOver")
            {
                var input = JsonUtility.FromJson<LegacyPlayerCareer.Checkpoint>(File.ReadAllText(save));
                int player = Array.FindIndex(input.imported.members, member => member.id == 0);
                input.imported.members[player].stress = phase == "MentorNear" ? 84 : phase == "MentorOver" ? 86 : 85;
                require(LegacyPlayerCareer.CanResume(input), "Invalid pressure boundary sample.");
                File.WriteAllText(save, JsonUtility.ToJson(input));
            }
            if (phase is "PlanAprilFans" or "PlanJuneStore")
            {
                bool june = phase == "PlanJuneStore";
                var input = JsonUtility.FromJson<LegacyPlayerCareer.Checkpoint>(File.ReadAllText(save));
                input.imported.day = input.calendar.dayOffset = june ? 62 : 20;
                input.imported.startAtNoon = june;
                input.thirdEvening.mayUnlocked = input.thirdEvening.juneUnlocked = june;
                input.imported.money = june ? 6001 : 12000;
                input.imported.fans = june ? 0 : 4001;
                input.imported.traits[0] = 180; // Exactly level 3 with no spendable progress.
                require(LegacyPlayerCareer.CanResume(input), "Invalid training store date.");
                File.WriteAllText(save, JsonUtility.ToJson(input));
            }
            if (mentor)
            {
                // Use the isolated copy to enter directly at lunch.
                var input = JsonUtility.FromJson<LegacyPlayerCareer.Checkpoint>(File.ReadAllText(save));
                input.imported.day = input.calendar.dayOffset;
                input.imported.startAtNoon = true;
                if (tour)
                    PrepareMentorTour(ref input, route);
                else if (bookshop)
                {
                    bool april = phase == "MentorApril";
                    input.imported.day = input.calendar.dayOffset = april ? 20 : 62; // 30 April follows the qualifier and is importable.
                    input.thirdEvening.mayUnlocked = input.thirdEvening.juneUnlocked = !april;
                    if (!april)
                        input.imported.traits[1] = 180; // Bookshop lessons in June require Intelligence level 3.
                    // 21 and 22 have both Tank and Support roles. Skills count once for each matching role.
                    int[] heroes = april ? new[] { 5, 6, 13, 14, 9 } :
                        new[] { 21, 5, 9, phase == "MentorPair" ? 22 : 6, 1 };
                    var skills = input.imported.members.Single(member => member.id == 0).skills;
                    require(skills.Length == heroes.Length, "Expected the five-skill sample.");
                    for (int i = 0; i < heroes.Length; i++)
                    {
                        skills[i].hero = heroes[i];
                        skills[i].level = april ? 1 : 2;
                    }
                }
                else if (phase == "MentorCinema")
                {
                    // On an isolated copy only, use the same five one-star class skills to
                    // qualify for both cinema lessons and just the first gym lesson.
                    var skills = input.imported.members.Single(member => member.id == 0).skills;
                    require(skills.Length == 5 && skills.All(skill => skill.hero == 0 && skill.level == 1),
                        "Expected a five-skill city sample.");
                    for (int i = 0; i < skills.Length; i++)
                        skills[i].character = i < 3 ? 3 : 2;
                }
                else
                    input.imported.traits[4] = 0; // Force the grill's Diligence check to fail.
                require(LegacyPlayerCareer.CanResume(input), "Invalid same-day mentor fixture.");
                File.WriteAllText(save, JsonUtility.ToJson(input));

                input.node = "evening3:free";
                input.freeTimeScene = 0;
                input.imported.startAtNoon = false;
                require(LegacyPlayerCareer.CanResume(input), "Invalid evening control.");
                input.calendar.mentorAwards = new[] { new LegacyPlayerCareer.MentorAward { day = input.imported.day, plan = bookshop ? (phase == "MentorApril" ? 20201 : 20207) : 20104 } };
                require(!LegacyPlayerCareer.CanResume(input), "Evening imports cannot claim a past lunch.");
            }
            if (rank > 0 && phase != "RankReload")
                PrepareRelationship(save, rank);
            if (phase is "CareerRoster" or "DraftLibrary")
            {
                var input = JsonUtility.FromJson<LegacyPlayerCareer.Checkpoint>(File.ReadAllText(save));
                input.name = LegacyTitleGameSettings.Localize("峡谷北风战队训练选手", "Training Team Member");
                input.nickname = LegacyTitleGameSettings.Localize("峡谷北风战队第十三号训练队长", "NorthWindTrainingCaptain");
                input.team = LegacyTitleGameSettings.Localize("北风职业电子竞技俱乐部", "North Wind Esports Club");
                if (phase == "DraftLibrary")
                {
                    input.node = "evening3:free";
                    input.freeTimeScene = 0;
                    // Five imported melee tank skills have distinct effects, with the weakest option last.
                    int[] effects = { 40401012, 40401013, 40401015, 40401016, 40401011 };
                    var skills = input.imported.members.Single(person => person.id == 0).skills;
                    for (int i = 0; i < skills.Length; i++)
                    {
                        skills[i].character = 4;
                        skills[i].effect = effects[i];
                        skills[i].level = 5 - i;
                    }
                    require(LegacyPlayerCareer.CanResume(input), "Invalid practice skill list.");
                }
                File.WriteAllText(save, JsonUtility.ToJson(input));
            }
            if (phase == "FoodPressure")
            {
                var input = JsonUtility.FromJson<LegacyPlayerCareer.Checkpoint>(File.ReadAllText(save));
                input.nickname = LegacyTitleGameSettings.Localize("峡谷北风战队第十三号训练队长", "NorthWindTrainingCaptain");
                File.WriteAllText(save, JsonUtility.ToJson(input));
            }
            if (phase == "SocialFeed")
            {
                // Populate an isolated copy of the noon sample. The game still reads and validates the whole slot.
                var input = JsonUtility.FromJson<LegacyPlayerCareer.Checkpoint>(File.ReadAllText(save));
                const string book = "参加了书店的“随机书单”分享活动，各位感觉书单上的书怎么样呢？推荐一下~";
                const string meal = "工作餐见图！今天又在烧烤摊帮忙了挺长时间，忙到连饭都忘记吃了。";
                input.calendar.socialNotices = Enumerable.Range(0, LegacyPlayerCareer.CareerSocialHistoryLimit)
                    .Select(i => new LegacyPlayerCareer.CareerSocialNotice
                    {
                        day = input.calendar.dayOffset, second = 8 * 3600 + i * 90,
                        level = i == 8 ? 7 : i == 1 ? 5 : 0,
                        post = i == 8 || i == 1 ? null : i % 2 == 1 ? book : meal,
                        change = i == 8 ? 1 : i == 1 ? -1 : i % 2 == 0 ? -3 : 11
                    }).ToArray();
                File.WriteAllText(save, JsonUtility.ToJson(input));
            }
            string original = File.ReadAllText(save);
            while (button("Enter Career Game") == null) yield return null;
            yield return null;
            press("Enter Career Game");
            yield return new WaitForSecondsRealtime(.55f);
            press("Open Career Story Mode");
            yield return new WaitForSecondsRealtime(.55f);
            press("Continue Latest Player Career");
            while (loadingProfile) yield return null;
            yield return null;

            var career = playerCareer.StandaloneCareer;
            while (playerCareer.EnteringScene) yield return null;
            if (phase == "AprilCoach")
            {
                if (aprilMorning)
                    foreach (var step in InspectMorningTraining(career, false, press, Capture, require, opening: true)) yield return step;
                foreach (var step in InspectAprilCoach(career, press, button, Capture, require)) yield return step;
                yield break;
            }
            if (phase is "AprilTrainingEarly" or "AprilTrainingCommon")
            {
                foreach (var step in InspectMorningTraining(career, phase == "AprilTrainingEarly", press, Capture, require)) yield return step;
                yield break;
            }
            if (aprilTraining)
            {
                int answer = phase == "AprilTraining" ? 0 : phase == "AprilTrainingMid" ? 1 : 2;
                foreach (var step in InspectAprilTraining(career, answer, press, button, Capture, require)) yield return step;
                yield break;
            }
            if (phase is "DraftClock" or "DraftHand" or "DraftBench0" or "DraftBench1" or "DraftBench2" or "DraftBench3" or "DraftBench4" or "DraftEquipped" or "DraftLibrary")
            {
                var checks = phase.StartsWith("DraftBench", StringComparison.Ordinal) || phase is "DraftEquipped" or "DraftLibrary"
                    ? InspectDraftBench(career, phase, press, button, Capture, require)
                    : InspectDraftClock(career, phase == "DraftHand", save, press, button, Capture, require);
                foreach (var frame in checks) yield return frame;
                yield break;
            }
            if (phase == "CareerSettings")
            {
                press("Open Career Menu");
                yield return null;
                require(!button("Previous Career Page").interactable, "Status is the first tab, without wrapping.");
                press("Open Career Settings");
                foreach (var step in Capture("Menu")) yield return step;
                require(!button("Next Career Page").interactable && button("Load From Career Settings").IsInteractable(),
                    "Keep the three career actions on the last tab.");
                press("Previous Career Page");
                foreach (var step in Capture("Bag")) yield return step;
                require(button("Career Bag Food Tab") != null && !button("Open Career Food Bag").interactable,
                    "Show the bag inside the six-tab navigation.");
                press("Next Career Page");
                yield return null;
                press("Return To Title From Career");
                foreach (var step in Capture("ReturnPrompt")) yield return step;
                press("Cancel Player Career Save Confirmation");
                yield return null;
                press("Quit From Career Settings");
                foreach (var step in Capture("QuitPrompt")) yield return step;
                require(button("Confirm Quit From Career").IsInteractable() &&
                    UnityEngine.EventSystems.EventSystem.current.currentSelectedGameObject ==
                    button("Cancel Player Career Save Confirmation").gameObject, "Default to cancel on quit.");
                press("Cancel Player Career Save Confirmation");
                yield return null;
                require(button("Close Career Settings").GetComponentInChildren<Text>(true).text ==
                    LegacyTitleGameSettings.Localize("返回", "Back"), "Display the localized label next to Esc.");
                press("Load From Career Settings");
                foreach (var step in Capture("Slots")) yield return step;
                require(button("Delete Player Career Save") == null &&
                    button("Confirm Player Career Title Load").IsInteractable(), "Protect the current career but allow reload.");
                press("Confirm Player Career Title Load");
                foreach (var step in Capture("LoadPrompt")) yield return step;
                press("Cancel Player Career Save Confirmation");
                yield return null;
                press("Cancel Player Career Title Load");
                yield return null;
                press("Open Career System Settings");
                for (int i = 0; i < 15; i++) yield return null;
                foreach (var step in Capture("System")) yield return step;
                press("Button_Cancel");
                yield return null;
                press("Load From Career Settings");
                yield return null;
                press("Confirm Player Career Title Load");
                yield return null;
                press("Load Selected Player Career");
                yield return null;
                while (loadingProfile) yield return null;
                foreach (var step in Capture("Loaded")) yield return step;
                require(playerCareer.StandaloneCareer != career && playerCareer.StandaloneCareer.Date == career.Date &&
                    playerCareer.StandaloneCareer.SaveFileName == career.SaveFileName && File.ReadAllText(save) == original,
                    "Load the selected career without touching its contents.");
                press("Open Career Menu");
                yield return null;
                press("Open Career Settings");
                yield return null;
                press("Return To Title From Career");
                yield return null;
                press("Confirm Return From Career");
                foreach (var step in Capture("Title")) yield return step;
                require(button("Enter Career Game") != null && File.ReadAllText(save) == original,
                    "Return to the title with the original save intact.");
                yield break;
            }

            if (phase is "MentorTrain" or "MentorLimit" or "MentorNear" or "MentorOver" or "PlanTrain" or "PlanJune")
            {
                bool fanPlan = phase == "PlanJune", earned = !fanPlan && phase != "PlanTrain";
                int plan = fanPlan ? 30201 : earned ? 20105 : 20106;
                int cost = fanPlan ? 0 : earned ? 5 : 12, understanding = fanPlan ? 30 : earned ? 13 : 16;
                int fansBefore = career.CareerFans, fansAfter = fansBefore - (fanPlan ? 50 : 0);
                require(career.Node.action == "TrainingPlan", "Expected a morning training session.");
                if (fanPlan)
                    require(career.Date == new DateTime(2017, 6, 15) && career.IsTrainingOfferSold(12113) &&
                        fansBefore >= 50 && career.Stamina == 90, "Resume the day after buying the June fighter plan.");
                if (earned)
                    require(new[] { 20104, 20105, 20204, 20604, 40201 }.All(id =>
                        career.AvailableCareerTrainingPlans.Count(choice => choice.id == id) == 1) &&
                        career.AvailableCareerTrainingPlans.All(choice => choice.id is not (20205 or 20605)),
                        "Monday must offer both fighter stages and exactly the earned paired and coach plans.");
                var planSort = button("Confirm Player Career Training Plan").GetComponentsInParent<RectTransform>()
                    .Select(t => t.Find("Left/Sort")).First(t => t != null).GetComponent<Dropdown>();
                foreach (int direction in new[] { 1, 0 })
                {
                    ClickStandalone(planSort);
                    yield return null;
                    ClickStandalone(planSort.GetComponentsInChildren<Toggle>()[direction]);
                    float deadline = Time.realtimeSinceStartup + 3;
                    while (planSort.transform.Find("Dropdown List") != null && Time.realtimeSinceStartup < deadline)
                        yield return null;
                    var option = career.AvailableCareerTrainingPlans;
                    int id = direction == 1 ? option.Last().id : option.First().id;
                    var first = button("Select Player Career Training Plan " + id);
                    require(planSort.value == direction && first != null &&
                        first.transform.GetSiblingIndex() == 0, "The selected order must reorder the first plan.");
                    if (direction == 1)
                        foreach (var step in Capture("Sorted")) yield return step;
                }
                press("Select Player Career Training Plan " + plan);
                foreach (var step in Capture("Plan")) yield return step;
                const string proceed = "Confirm Player Career Training Plan";
                var panel = button(proceed).GetComponentsInParent<RectTransform>()
                    .Select(t => t.Find("Right/Detail")).First(t => t != null);
                if (fanPlan)
                {
                    var quote = panel.Find("Fans/Info").GetComponent<Text>();
                    require(quote.isActiveAndEnabled && quote.text == LegacyTitleGameSettings.Localize(
                        $"粉丝（现有 {fansBefore}）", $"Fans ({fansBefore} available)") &&
                        quote.cachedTextGenerator.characterCountVisible >= quote.text.Length &&
                        panel.Find("Fans/Value").GetComponent<Text>().text == "- 50" &&
                        !panel.Find("Character").gameObject.activeSelf && File.ReadAllText(save) == original,
                        "Quote the repeat cost and current balance before committing to a hero.");
                }
                var warning = panel.Find("Stress/Warning").GetComponentInChildren<Text>(true);
                bool blocked = phase is "MentorLimit" or "MentorOver";
                require(warning.isActiveAndEnabled == blocked && button(proceed).interactable != blocked,
                    "The stress warning and the selected plan must agree.");
                if (blocked)
                {
                    require(career.Stress == (phase == "MentorLimit" ? 85 : 86) && career.StressLimit == 90 &&
                        warning.text == LegacyTitleGameSettings.Localize("训练后压力须低于上限", "Stress must stay below the limit") &&
                        warning.cachedTextGenerator.characterCountVisible >= warning.text.Length &&
                        !career.ChooseTrainingPlan(plan) && File.ReadAllText(save) == original,
                        "Reject the exact cap and overflow without accepting a hidden confirmation or changing the file.");
                    const string alternative = "Select Player Career Training Plan 10001";
                    var plans = button(alternative).GetComponentInParent<ScrollRect>();
                    foreach (var step in ScrollReceiptToEnd(plans, require)) yield return step;
                    press(alternative);
                    foreach (var step in Capture("Alternative")) yield return step;
                    require(!warning.isActiveAndEnabled && button(proceed).interactable && File.ReadAllText(save) == original,
                        "A no-stress alternative must immediately clear the warning and restore confirmation.");
                    yield break;
                }
                if (phase == "MentorNear")
                    require(career.Stress == 84 && career.StressLimit == 90, "Check one point below the cap.");
                press("Confirm Player Career Training Plan");
                foreach (var step in Capture("Heroes")) yield return step;
                require(career.Node.action == "TrainingHero" && career.ActiveCareerTrainingPlan.id == plan &&
                    career.CanTrainHero(1), "The awarded fighter plan must reach compatible hero selection.");
                const string hero = "Select Player Career Training Hero 1";
                int before = career.HeroUnderstanding(1), trait = career.OutingTrait(0);
                float xp = career.AccumulatedExperience(0), expectedStress = career.Stress + (earned ? 5 : 0);
                string pending = File.ReadAllText(save);
                var trainingCursor = new PointerEventData(EventSystem.current);
                const string trainingSlot = "Remove Player Career Training Hero";
                RectTransform TrainingHint(string target)
                {
                    var window = CheckPickerHint(button(target), 1, require);
                    var name = window.Find("Name").GetComponent<Text>();
                    var range = window.Find("bg/OutPut/OffenseAbility").GetComponent<Text>();
                    require(name.text == button(hero).transform.parent.Find("Name").GetComponent<Text>().text &&
                        range.text.StartsWith("1.5", StringComparison.Ordinal) && File.ReadAllText(save) == pending,
                        "Preview the same fighter and range without spending a training session.");
                    return window;
                }
                var poolHint = TrainingHint(hero);
                require(career.CareerFans == fansBefore && career.Stamina == 90, "Previewing a training plan must be free.");
                foreach (var step in Capture("PoolHint")) yield return step;
                ExecuteEvents.Execute(button(hero).gameObject, trainingCursor, ExecuteEvents.pointerExitHandler);
                require(!poolHint.gameObject.activeSelf && button("Confirm Player Career Training Hero") == null,
                    "Leaving a training candidate must close its preview without selecting it.");
                press(hero);
                foreach (var step in Capture("Pick")) yield return step;
                CheckCareerHeroTier(career, "Training", button, require);
                require(TrainingHint(trainingSlot) == poolHint, "The selected slot must reuse the training hero hint.");
                foreach (var step in Capture("SlotHint")) yield return step;
                press("Inspect Player Career Training Hero");
                foreach (var step in Capture("Details")) yield return step;
                require(!poolHint.gameObject.activeSelf, "A training hint survived opening the full profile.");
                press("Next Career Catalog Hero");
                yield return null;
                press("Back from Career Hero Catalog");
                foreach (var step in Capture("Return")) yield return step;
                CheckCareerHeroTier(career, "Training", button, require);
                TrainingHint(trainingSlot);
                press(trainingSlot);
                yield return null;
                require(!poolHint.gameObject.activeSelf && File.ReadAllText(save) == pending &&
                    button("Confirm Player Career Training Hero") == null,
                    "Previewing a fighter must not spend stamina, trait points or XP.");
                press(hero);
                yield return null;
                press("Confirm Player Career Training Hero");
                yield return null;
                for (int i = 0; i < 48 && career.Node.action != "TrainingResult"; i++)
                {
                    string advance = career.Node.action == LegacyPlayerCareer.SettlementLevelUpAction
                        ? "Advance Player Career Settlement Level Up" : career.IsAprilNarrative
                        ? "Advance Player Career April Story" : career.IsQualifierNarrative
                        ? "Advance Player Career Qualifier Story" : "Advance Player Career Story";
                    if (career.Node.choices is { Length: > 0 })
                    {
                        advance = career.IsAprilNarrative && career.Node.action != "QualifierEndingOptions"
                            ? "Player Career April Choice 0" : "Player Career Qualifier Ending Choice 0";
                        foreach (var step in Capture("Choice" + i)) yield return step;
                    }
                    else if (i == 0)
                        foreach (var step in Capture("Start")) yield return step;
                    require(button(advance) != null, "Expected " + advance + " at " + career.Node.id +
                        " with buttons " + string.Join(", ", GetComponentsInChildren<Button>()
                            .Where(item => item.IsInteractable()).Select(item => item.name).Take(15)));
                    PressStoryLine(press, advance);
                    yield return null;
                }
                var growth = career.TeamMembers().ToDictionary(id => id, id => career.MemberProgress(id, career.AprilTrainingReward(id)));
                bool expectsLevel = growth[0].Level > career.LadderMemberProgress(0).Level;
                foreach (var step in WaitForCareerReceipt(career, "Training Receipt", career.AprilTrainingReward, require))
                    yield return step;
                foreach (var step in Capture("Reward")) yield return step;
                var scroll = GetComponentInChildren<LegacyPlayerCareerExperienceBar>().GetComponentInParent<ScrollRect>();
                foreach (var step in ScrollReceiptToEnd(scroll, require)) yield return step;
                foreach (var step in Capture("RewardLast")) yield return step;
                var last = GetComponentsInChildren<LegacyPlayerCareerExperienceBar>().Last().transform;
                require(scroll.viewport.rect.Contains(scroll.viewport.InverseTransformPoint(last.position)),
                    "The last teammate must be visible after scrolling to the end of training.");
                string costs = GetComponentsInChildren<Text>().Single(t => t.name == "Career Training Costs Paid").text;
                string expense = fanPlan ? LegacyTitleGameSettings.Localize($"粉丝 -50（剩余 {fansAfter}）",
                    $"Fans -50 ({fansAfter} left)") : career.StatusTrait(0).Name + " -" + cost;
                require(career.Node.action == "TrainingResult" && career.Stamina == 0 && career.OutingTrait(0) == trait - cost &&
                    Mathf.Approximately(career.Stress, expectedStress) && costs.Contains(career.ActiveCareerTrainingPlan.DisplayName) &&
                    costs.Contains(expense) && career.CareerFans == fansAfter && (!earned || costs.Contains("+5")),
                    "Only training may charge and display the selected plan's cost.");
                float reward = career.AprilTrainingReward(0);
                press("Confirm Player Career Training Result");
                yield return null;
                const string costAdvance = "Advance Player Career Story";
                var costSpeech = GetComponentInChildren<LegacyPlayerCareerDialogueReveal>();
                var costText = costSpeech.GetComponent<Text>();
                string settledPlan = File.ReadAllText(save);
                const string receiptName = "Original Career Interview Stress Result";
                string ValueCard() => GameObject.Find(receiptName)?.transform.Find("Value/Value").GetComponent<Text>().text;
                if (earned)
                {
                    require(costText.text == LegacyTitleGameSettings.Localize("压力增加5。", "Stress +5.") &&
                        GameObject.Find(receiptName) == null, "The mentor's stress cost must come before stamina.");
                    PressStoryLine(press, costAdvance);
                    require(ValueCard() == "+5", "Acknowledge the paid stress once before displaying the stamina cost.");
                    yield return null;
                }
                require(career.Node.id == "calendar:train:stamina" && career.ActiveCareerTrainingPlan.stamina == 90 &&
                    costText.text == LegacyTitleGameSettings.Localize("行动值减少90", "Stamina -90"),
                    "The purchased or learned plan must display its own cost instead of the standard 40.");
                if (costSpeech.Printing) press(costAdvance);
                foreach (var step in Capture("Stamina")) yield return step;
                press(costAdvance);
                if (fanPlan)
                {
                    require(ValueCard() == "-90" && costText.text == LegacyTitleGameSettings.Localize(
                        $"本次训练消耗了 50 名粉丝，还剩 {fansAfter} 名。", $"This session cost 50 fans. You have {fansAfter} left.") &&
                        File.ReadAllText(save) == settledPlan, "The fan cost is a separate subtitle, not another charge.");
                    if (costSpeech.Printing) press(costAdvance);
                    foreach (var step in Capture("Fans")) yield return step;
                    require(costText.cachedTextGenerator.characterCountVisible >= costText.text.Length,
                        "The cost and remaining fan balance must be readable before the subtitle is dismissed.");
                    press(costAdvance);
                    Canvas.ForceUpdateCanvases();
                    var fanCard = GameObject.Find(receiptName)?.transform.Find("Value");
                    require(career.Node.id == "calendar:train:end03" && fanCard != null && fanCard.gameObject.activeInHierarchy &&
                        fanCard.Find("Title").GetComponent<Text>().text == LegacyTitleGameSettings.Localize("粉丝减少", "Fans lost") &&
                        ValueCard() == "-50" && fanCard.Find("Value").GetComponent<Text>().cachedTextGenerator.characterCountVisible >= 3 &&
                        career.CareerFans == fansAfter && career.HasPendingSettlementAllocation == expectsLevel,
                        "After stamina, show the signed fan cost over the level-up or training end.");
                    foreach (var step in Capture("FansSpent")) yield return step;
                    if (expectsLevel)
                    {
                        press("Advance Player Career Settlement Level Up");
                        foreach (var step in Capture("Points")) yield return step;
                        press("Confirm Player Career Qualifier Ability Points");
                        yield return null;
                    }
                    require(!career.HasPendingSettlementAllocation && career.Node.id == "calendar:train:end03" &&
                        costText.text == LegacyTitleGameSettings.Localize("战队日常训练结束了。", "Daily training is over."),
                        "Return to the original closing line after any earned level-up.");
                    if (costSpeech.Printing) press(costAdvance);
                    foreach (var step in Capture("End")) yield return step;
                    press(costAdvance);
                    for (int i = 0; i < 900 && career.Node.action == "CareerCalendarTransition"; i++) yield return null;
                    require(career.IsNoonFreeTime && career.CareerFans == fansAfter && GameObject.Find(receiptName) == null,
                        "Lunch must dismiss the result and retain the single charge.");
                    foreach (var step in Capture("Noon")) yield return step;
                }
                else
                {
                    string traitLabel = $"<color=#FFCF39>[{career.StatusTrait(0).Name}]</color>";
                    require(ValueCard() == "-90" && costText.supportRichText && costText.text == LegacyTitleGameSettings.Localize(
                        $"社会属性{traitLabel}减少：{cost}。", $"{traitLabel} decreased by {cost}.") &&
                        File.ReadAllText(save) == settledPlan, "Display the paid trait after stamina without writing a second receipt.");
                    if (costSpeech.Printing) press(costAdvance);
                    foreach (var step in Capture("Trait")) yield return step;
                    press(costAdvance);
                    var ability = GameObject.Find(receiptName)?.transform.Find("Ability");
                    var from = LegacyPlayerCareer.TraitBar(trait);
                    require(career.Node.id == "calendar:train:end03" && ability != null && ability.gameObject.activeInHierarchy &&
                        !ability.parent.Find("Value").gameObject.activeSelf &&
                        ability.Find("ProgressText").GetComponent<Text>().text == $"{from.Available}/{from.Span}",
                        "Start the original attribute animation from the pre-payment balance, even before a level-up.");
                    var balance = career.StatusTrait(0);
                    var progressText = ability.Find("ProgressText").GetComponent<Text>();
                    string finalBalance = $"{balance.Available}/{balance.Span}";
                    float timeout = Time.realtimeSinceStartup + 4f;
                    while (progressText.text != finalBalance && Time.realtimeSinceStartup < timeout)
                        yield return null;
                    require(ability.gameObject.activeInHierarchy && progressText.text == finalBalance,
                        "The attribute bar must decrease to the actual saved balance.");
                    foreach (var step in Capture("TraitSpent")) yield return step;
                }
                var file = LegacyPlayerCareerStore.Discover(Application.persistentDataPath)
                    .Single(entry => entry.Store.FileName == Path.GetFileName(save));
                var loaded = new LegacyPlayerCareer(file.Store, file.Store.Load());
                require(growth.All(pair => loaded.LadderMemberProgress(pair.Key) == pair.Value),
                    "Reload exactly the levels and remaining experience displayed on the training receipt.");
                require(loaded.HeroUnderstanding(1) == before + understanding && reward > 0 &&
                    Mathf.Approximately(loaded.AccumulatedExperience(0), xp + reward) &&
                    Mathf.Approximately(loaded.Stress, expectedStress) && loaded.OutingTrait(0) == trait - cost &&
                    loaded.Stamina == 0 && loaded.CareerFans == fansAfter && (!fanPlan || loaded.IsNoonFreeTime) &&
                    !loaded.SettleTraining(),
                    "The next morning's reward must survive reloading without a second payment or claim.");
                Debug.Log($"Standalone {phase} training {plan} passed: XP {xp} to {loaded.AccumulatedExperience(0)}, hero +{understanding}, fans {fansBefore} to {loaded.CareerFans}.");
                yield break;
            }
            if (phase is "LadderAuto" or "LadderResume" or "LadderTeam" or "LadderPlayer")
            {
                foreach (var step in InspectLadder(career, phase, save, press, button, Capture, require)) yield return step;
                yield break;
            }
            if (phase is "DayMap" or "NightMap")
            {
                foreach (var step in InspectCityMap(career, phase == "NightMap", save, press, button, Capture, require))
                    yield return step;
                yield break;
            }
            if (phase is "NightBed" or "NightPC" or "NightBedReload" or "NightPCReload")
            {
                foreach (var step in InspectDorm(career, phase, save, press, button, Capture, require)) yield return step;
                yield break;
            }
            if (phase is "ContactQueue" or "ContactReload")
            {
                foreach (var step in InspectContactQueue(career, save, phase == "ContactReload", press, button, Capture, require))
                    yield return step;
                yield break;
            }
            if (rank > 0)
            {
                foreach (var step in InspectRank(phase, career, save, press, button, Capture, require)) yield return step;
                yield break;
            }
            require(career != null && (quizResume ? career.InQuiz : career.CanVisitFreeTime && career.IsNoonFreeTime == noon) &&
                career.Date == (aprilResult ? new DateTime(2017, 4, 28) : results ? new DateTime(2017, 5, 29) :
                    phase == "AprilVote" ? new DateTime(2017, 4, 14) :
                    phase is "BarExact" or "BarBroke" ? new DateTime(2017, 5, 20) :
                    tour ? MentorDate(route) :
                    bookshop || phase is "PlanAprilFans" or "PlanJuneStore" ?
                        (phase is "MentorApril" or "PlanAprilFans" ? new DateTime(2017, 4, 30) : new DateTime(2017, 6, 11)) :
                    incoming || mentor || vote || quizStart || quizResume || phase is "FoodPressure" or "PlanStore" or "PlanFans" or "DormForum" ? new DateTime(2017, 5, 20) : new DateTime(2017, 4, 14)), "Incorrect free-time slot.");
            string Location() => GetComponentsInChildren<Text>().Single(t => t.name == "Free Time Location").text;
            IEnumerable Capture(string page)
            {
                yield return null;
                if (page != "Arriving")
                    while (playerCareer.EnteringScene) yield return null;
                Canvas.ForceUpdateCanvases();
                string file = snapshot(phase + page);
                foreach (var step in WaitForScreen(file)) yield return step;
                if (LegacyTitleGameSettings.English && phase is "MentorTrain" or "MentorLimit" or "MentorNear" or
                    "MentorOver" or "PlanTrain" or "PlanJune")
                {
                    var untranslated = GetComponentsInChildren<Text>().FirstOrDefault(t => t.isActiveAndEnabled &&
                        !t.canvasRenderer.cull && t.canvasRenderer.GetInheritedAlpha() > .01f &&
                        t.text.Any(ch => ch >= '一' && ch <= '鿿'));
                    require(untranslated == null, $"Unexpected Chinese label on {phase}/{page}: {untranslated?.name}");
                }
            }

            if (phase == "HeroCatalog")
            {
                foreach (var step in InspectHeroCatalog(career, save, press, button, Capture, require)) yield return step;
                yield break;
            }
            if (phase == "CareerRoster")
            {
                foreach (var step in InspectCareerRoster(career, save, press, button, Capture, require)) yield return step;
                yield break;
            }
            if (phase is "PlanStore" or "PlanFans" or "PlanAprilFans" or "PlanJuneStore")
            {
                foreach (var step in InspectPlanStore(career, save, press, button, Capture, require))
                    yield return step;
                yield break;
            }
            if (phase == "FoodPressure")
            {
                foreach (var step in InspectTeamMeal(career, save, press, button, Capture, require))
                    yield return step;
                yield break;
            }
            if (phase == "FoodReturn")
            {
                require(career.FoodCount(2) == 1 && career.FoodStock(2) == 0 && career.Money == 1950,
                    "Resume the previous shop session with its saved stock, bag and funds.");
                require(button("Finish Career Free Time") != null, "Open the original scene directly from the schedule.");
                yield return null;
                press("Open Career Menu");
                yield return null;
                press("Open Career Food Bag");
                foreach (var step in Capture("Bag")) yield return step;
                require(button("Use Career Food") != null, "The remaining serving must be usable after restart.");
                press("Close Career Goods");
                yield return null;
                require(File.ReadAllText(save) == original, "Reviewing the bag cannot settle another transaction.");
                yield break;
            }
            if (shopping)
            {
                foreach (var step in InspectShops(career, phase, save, press, button, Capture, require))
                    yield return step;
                yield break;
            }
            if (dorm)
            {
                foreach (var step in InspectDorm(career, phase, save, press, button, Capture, require))
                    yield return step;
                yield break;
            }
            if (quizStart || quizResume)
            {
                int finalQuestion = quizStart ? 1 : 3;
                if (quizStart)
                {
                    require(career.IsNoonFreeTime && !career.InQuiz, "Start in a fresh lunch break.");
                    require(button("Finish Career Free Time") != null, "Open the original scene directly from the schedule.");
                    yield return null;
                    press("Visit Career Mentor 2");
                    foreach (var step in Capture("Coach")) yield return step;
                    press("Advance Free Time Dialogue");
                    foreach (var step in Capture("Topics")) yield return step;
                    press("Career Outing Choice 0");
                    foreach (var step in Capture("Invitation")) yield return step;
                    press("Career Outing Choice 1");
                    yield return null;
                    require(File.ReadAllText(save) == original, "Declining the quiz must not spend lunch.");
                    press("Visit Career Mentor 2");
                    yield return null;
                    press("Advance Free Time Dialogue");
                    yield return null;
                    press("Career Outing Choice 0");
                    yield return null;
                    press("Career Outing Choice 0");
                }
                else
                {
                    require(career.InQuiz && career.LastQuiz.answered == 1 && career.LastQuiz.Correct == 1,
                        "Reopening should bring up question two with one correct answer.");
                }

                for (int number = quizStart ? 1 : 2; number <= finalQuestion; number++)
                {
                    foreach (var step in Capture("Question" + number)) yield return step;
                    var question = career.CurrentQuestion;
                    var title = GetComponentsInChildren<Text>().Single(t => t.name == "Free Time Dialogue");
                    require(title.text.Contains(question.Text) && !title.text.Contains("{") &&
                        title.cachedTextGenerator.characterCountVisible >= title.text.Length &&
                        button("Career Outing Choice 1") != null, "The question and both choices must be visible.");
                    press(question.yes ? "Career Outing Choice 0" : "Career Outing Choice 1");
                    foreach (var step in Capture("Answer" + number)) yield return step;
                    require(career.LastQuiz.Correct == number && career.InQuiz == (number < 3),
                        "The score must match the selected answers.");
                    if (quizResume)
                    {
                        press("Advance Free Time Dialogue");
                        yield return null;
                    }
                }

                require(File.ReadAllText(save) != original, "A submitted quiz reply must persist.");
                if (quizResume)
                {
                    foreach (var step in Capture("Return")) yield return step;
                    require(!career.IsNoonFreeTime && career.LastQuiz.Experience > 0 &&
                        career.LastQuiz.Stress == 0, "Three correct answers should award EXP and consume lunch.");
                }
                yield break;
            }

            if (incoming)
            {
                require(career.InNpcDialogue && !career.NpcDialoguePhone,
                    "The missed appointment should appear before the lunch menu.");
                foreach (var step in WaitForInvitation(require)) yield return step;
                foreach (var step in Capture("Notice")) yield return step;
                press("Advance Free Time Dialogue");
                foreach (var step in WaitForInvitation(require)) yield return step;
                foreach (var step in Capture("Message")) yield return step;
                string text = GetComponentsInChildren<Text>().Single(t => t.name == "Free Time Dialogue").text;
                var messages = GetComponentsInChildren<Image>()
                    .Where(i => i.name == "Icon" && i.transform.parent.name.StartsWith("Career Contact Message "))
                    .Select(i => i.transform.parent).ToArray();
                require(career.NpcDialoguePhone && text.Contains("IceSword") && !text.Contains("{") &&
                    messages.Length == 2 && messages.All(m => m.Find("Icon").GetComponent<Image>().sprite != null) &&
                    messages.Any(m => m.Find("Text").GetComponent<Text>().text.Contains(career.PlayerNickname)) &&
                    messages.Select(m => m.Find("Text").GetComponent<Text>()).All(label =>
                        !label.text.Contains("{") && label.cachedTextGenerator.characterCountVisible >= label.text.Length),
                    "The original chat must show two messages, the portrait and the player's nickname.");
                press("Advance Free Time Dialogue");
                foreach (var step in Capture("Reply")) yield return step;
                require(button("Career Outing Choice 1") != null, "The player should also be able to decline.");
                press("Career Outing Choice 0");
                foreach (var step in Capture("Arrival")) yield return step;
                require(!career.InNpcDialogue && career.NpcArrival == 6 &&
                    Location() == LegacyPlayerCareer.FreeTimeCopy("网吧") && File.ReadAllText(save) != original,
                    "Accepting should open the internet café and record delivery.");
                var visitor = GetComponentsInChildren<Button>().Single(b => b.name.StartsWith("Talk to Career NPC ") &&
                    b.GetComponentInChildren<Text>().text == career.NpcName(18));
                press(visitor.name);
                foreach (var step in Capture("Meeting")) yield return step;
                require(career.InNpcDialogue && career.NpcDialogueScene == 6 && !career.NpcDialoguePhone,
                    "The appointment must lead to a real conversation.");
                Debug.Log("Standalone invitation passed: new message, reply, arrival and conversation.");
                yield break;
            }

            require(button("Finish Career Free Time") != null, "Open the original scene directly from the schedule.");
            if (vote || bar)
            {
                foreach (var step in InspectCityActivity(career, phase, save, original, press, button, Capture, require))
                    yield return step;
                yield break;
            }
            if (mentor)
            {
                foreach (var step in InspectMentors(career, phase, save, original, press, button, Capture, require, route))
                    yield return step;
                yield break;
            }
            foreach (var step in Capture("Training")) yield return step;
            var card = button("Open Career Next Match").transform;
            var suffix = card.Find("Date/Text").GetComponent<Text>();
            var date = card.Find("Date/Date").GetComponent<Text>();
            var end = suffix.rectTransform.TransformPoint(suffix.rectTransform.rect.xMax, 0, 0);
            var begin = date.rectTransform.TransformPoint(date.rectTransform.rect.xMin, 0, 0);
            require(end.x < begin.x && suffix.cachedTextGenerator.characterCountVisible > 0 &&
                date.cachedTextGenerator.characterCountVisible > 0, "The date and countdown must both be visible and separated.");
            string start = Location();
            require(start == LegacyTitleGameSettings.Localize("训练室", "Training room"), "Training room caption.");
            press("Back to Free Time Map");
            yield return new WaitForSecondsRealtime(1.05f);
            foreach (var step in Capture("Base")) yield return step;
            require(button("Career Map Site 2") != null, "Training room pin.");
            press("Back to Free Time Map");
            yield return new WaitForSecondsRealtime(1.05f);
            foreach (var step in Capture("City")) yield return step;
            require((button("Career Map Site 9") != null) == noon && (button("Career Map Site 1") == null) == noon,
                "The map did not honor opening hours.");
            press("Career Map Site " + (noon ? 6 : 1));
            foreach (var step in Capture("Visit")) yield return step;
            string place = Location();
            require(place == (noon ? LegacyTitleGameSettings.Localize("网吧", "Internet café") :
                LegacyTitleGameSettings.Localize("深夜酒吧", "Late-night bar")), "Wrong place after map travel: " + place);
            press("Open Free Time Social");
            yield return null;
            var social = GetComponentsInChildren<LegacyPlayerCareerSocialSlide>().Single();
            float untilReady = Time.realtimeSinceStartup + 4f;
            while (!social.Ready && Time.realtimeSinceStartup < untilReady)
                yield return null;
            require(social.Ready && Mathf.Abs(((RectTransform)button("Close Player Career Social").transform)
                .anchoredPosition.x) < .1f, "The social feed did not finish sliding in.");
            foreach (var step in Capture("Social")) yield return step;
            press("Close Player Career Social");
            yield return null;
            press("Open Career Menu");
            yield return new WaitForSecondsRealtime(.6f);
            foreach (var step in Capture("Status")) yield return step;
            var status = GetComponentsInChildren<Transform>().Single(t => t.name == "Career Player Status");
            var level = status.Find("StatusPanel/Level").GetComponent<Text>();
            require(level.cachedTextGenerator.characterCountVisible > 0, "Career level is not visible.");
            CheckStatusTraits(status.Find("StatusPanel"), career, require);
            press("Open Career Status Details");
            foreach (var step in Capture("Member")) yield return step;
            var abilityTitle = GetComponentsInChildren<Text>().Single(t => t.name == "PlayerAbility");
            require(abilityTitle.cachedTextGenerator.characterCountVisible > 0, "Missing ability chart title.");
            var abilityPanel = abilityTitle.transform.parent.parent.Find("AbilityPanel");
            foreach (string meter in new[] { "Spirit", "Stress" })
            {
                var current = abilityPanel.Find(meter + "Limit/" + meter + "Limit").GetComponent<Text>();
                var limit = current.transform.Find(meter + "Current").GetComponent<Text>();
                require(current.text.EndsWith("/", StringComparison.Ordinal) &&
                    current.cachedTextGenerator.characterCountVisible >= current.text.Length &&
                    limit.cachedTextGenerator.characterCountVisible > 0, "Hidden current or maximum " + meter);
            }
            var slot = GetComponentsInChildren<Transform>().First(t =>
                t.name.StartsWith("Player Career Coach Scout Hero ", StringComparison.Ordinal));
            foreach (string field in new[] { "HeroIcon/Name", "Skill/Name", "Skill/Level" })
            {
                var text = slot.Find(field).GetComponent<Text>();
                require(text.gameObject.activeInHierarchy && text.cachedTextGenerator.characterCountVisible > 0,
                    "Missing hero or skill label " + field);
            }
            press("Close Player Career Coach Scout");
            yield return null;
            yield return null;
            press("Open Career Home Team");
            yield return new WaitForSecondsRealtime(.6f);
            foreach (var step in Capture("Team")) yield return step;
            press("Open Career Settings");
            foreach (var step in Capture("Settings")) yield return step;
            press("Open Career System Settings");
            for (int i = 0; i < 15; i++) yield return null;
            foreach (var step in Capture("SystemSettings")) yield return step;
            press("Button_Cancel");
            yield return null;
            press("Open Career Hero Catalog");
            yield return new WaitForSecondsRealtime(.6f);
            foreach (var step in Capture("Heroes")) yield return step;
            press("BtnRelation");
            yield return new WaitForSecondsRealtime(.6f);
            foreach (var step in Capture("Contacts")) yield return step;
            press("Back from Career Hero Catalog");
            yield return null;
            press("Open Career Menu");
            yield return null;
            press("Open Career Food Bag");
            foreach (var step in Capture("Bag")) yield return step;
            press("Close Career Goods");
            yield return null;
            require(Location() == place, "The navigation did not preserve the visited location.");
            press("Back to Free Time Map");
            yield return null;
            press("Career Map Site 13");
            yield return null;
            press("Career Map Site 2");
            yield return null;
            require(Location() == start, "Could not return to the training room.");
            var sceneImage = GetComponentsInChildren<RawImage>().Single(i => i.name == "Scene Artwork");
            var roomTexture = sceneImage.texture;
            var roomFrame = sceneImage.uvRect;
            press("Exit Career Free Time");
            yield return null;
            require(button("Open Player Career Free Time") != null && File.ReadAllText(save) == original,
                "Browsing changed the save or did not return to the schedule.");
            foreach (var step in Capture("Schedule")) yield return step;
            press("Open Career Schedule Squad");
            yield return new WaitForSecondsRealtime(.55f);
            foreach (var step in Capture("ScheduleTeam")) yield return step;
            press("Open Career Settings");
            yield return null;
            press("Open Career Home Team");
            yield return new WaitForSecondsRealtime(.55f);
            press("Close Career Team List");
            yield return null;
            press("Open Player Career Social");
            yield return new WaitForSecondsRealtime(.45f);
            var phoneArt = GetComponentsInChildren<RawImage>().Single(i => i.name == "Career Phone Location");
            require(roomTexture != null && phoneArt.texture == roomTexture && phoneArt.uvRect == roomFrame &&
                !phoneArt.raycastTarget && button("Open Career Schedule Squad") == null &&
                button("Open Free Time Social") == null, "Phone must show the uncropped room without schedule controls.");
            foreach (var step in Capture("ScheduleSocial")) yield return step;
            press("Close Player Career Social");
            require(!phoneArt.gameObject.activeInHierarchy && phoneArt.texture == null, "Phone kept stale scene art.");
            foreach (var step in Capture("ScheduleBack")) yield return step;
            require(button("Open Career Schedule Squad") != null && File.ReadAllText(save) == original,
                "The schedule and both linked views must return without charging a period or writing the slot.");
            if (noon)
                press("Open Player Career Free Time");
            else
                playerCareer.ExitPracticeMatch(); // Same handler as the schedule's Esc prompt.
            yield return null;
            require(Location() == start && File.ReadAllText(save) == original,
                "Return to the previous location without changing the save.");
            IEnumerable EndPeriod()
            {
                if (LegacyTitleGameSettings.English)
                {
                    press("Exit Career Free Time");
                    yield return null;
                    press("Advance Player Career Story");
                }
                else
                    press("Finish Career Free Time");
            }
            DateTime dateBefore = career.Date;
            if (noon)
            {
                foreach (var frame in EndPeriod()) yield return frame;
                foreach (var step in Capture("EveningTransition")) yield return step;
                for (int i = 0; i < 900 && career.Node.action == "CareerCalendarTransition"; i++) yield return null;
                foreach (var step in Capture("Evening")) yield return step;
                require(career.CanVisitEveningCoach && career.Date == dateBefore &&
                    button("Enter Free Time Activity") != null && Location() == start,
                    "Afternoon must advance to the training room on the same evening.");
            }
            foreach (var frame in EndPeriod()) yield return frame;
            foreach (var step in Capture("DayTransition")) yield return step;
            require(career.Date == dateBefore.AddDays(1), "Rest must advance exactly one date.");
            Debug.Log("Standalone career exploration passed: " + phase);
        }
    }

    internal sealed partial class LegacyCareerChessView
    {
        internal bool ReadyForChessInput => !stage.Striking && !ChargingTalent && !CommandsSliding;
    }

    internal sealed partial class LegacyPlayerCareerEveningLadderView
    {
        internal LegacyCareerChessView LadderCheckView => chess;
    }

    internal sealed partial class LegacyPlayerCareerView
    {
        internal LegacyCareerChessView LadderCheckView => eveningLadder.LadderCheckView;
    }

    internal sealed partial class LegacyPlayerCareer
    {
        internal Simulation.LegacyCareerChessBoard LadderCheckBoard => ladderBoard;


        // Test product only. Reproduce a full layout without editing the offer, save or participants.
        internal int FullTeamfightSample(int hero)
        {
            for (int i = 1; i <= 512; i++)
            {
                UnityEngine.Random.InitState(i);
                int seed = UnityEngine.Random.Range(1, int.MaxValue);
                if (BattleKind(seed) != LadderBattleKind.Teamfight)
                    continue;
                var sample = new LadderAttempt
                {
                    hero = hero, seed = seed, kind = LadderBattleKind.Teamfight,
                    control = LadderControl.Automatic, relationRules = RoleAttributeLadderRules
                };
                var board = BuildLadderBoard(sample, Array.Empty<Simulation.LegacyCareerChessBoard.Command>(), out _);
                if (board?.Capture().Pieces.Count == 10)
                    return i;
            }
            throw new InvalidOperationException("No ten-player teamfight in the test range.");
        }
    }
}
#endif
