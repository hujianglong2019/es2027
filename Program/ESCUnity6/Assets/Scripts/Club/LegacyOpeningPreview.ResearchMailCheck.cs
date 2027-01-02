#if ES2027_STANDALONE_CHECK && UNITY_STANDALONE_WIN && !UNITY_EDITOR
using System;
using System.Collections;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using Moba = ESportsClub.Club.LegacyOpeningMobaResearch;
using Fps = ESportsClub.Club.LegacyOpeningFpsResearch;
using Mail = ESportsClub.Club.LegacyOpeningSettings.EmailType;

namespace ESportsClub.Club
{
    public sealed partial class LegacyOpeningMailbox
    {
        internal RectTransform ResultRow(bool fps, int id) =>
            socialGroups[(fps ? Mail.PlayerFpsMapResearch : Mail.PlayerResearch, id)].Row;
    }

    public sealed partial class LegacyOpeningPreview
    {
        private static PointerEventData LetterPointer<T>(T hint, Action<bool, string> require) where T : Component
        {
            var pointer = new PointerEventData(EventSystem.current);
            var area = (RectTransform)hint.transform;
            pointer.position = RectTransformUtility.WorldToScreenPoint(area.GetComponentInParent<Canvas>().worldCamera,
                area.TransformPoint(area.rect.center));
            var hits = new System.Collections.Generic.List<RaycastResult>();
            EventSystem.current.RaycastAll(pointer, hits);
            require(hits.Count > 0 && hits[0].gameObject.GetComponentInParent<T>() == hint,
                $"Cannot hover {hint.transform.parent.name} at {pointer.position} through the letter. " +
                $"Hit {hits.FirstOrDefault().gameObject?.name ?? "nothing"}.");
            return pointer;
        }

        private IEnumerable InspectMasteryPair(Transform progress, int id, Func<string, IEnumerable> capture,
            Action<bool, string> require)
        {
            var hints = progress.GetComponentsInChildren<LegacyOpeningMobaDraftHeroHint>();
            var changes = league.MobaResearch.Projects[id - 1].Progress;
            require(hints.Length > 0 && hints.Length == changes.Length * 2,
                "Both portraits should open details for every mastery change.");
            // Include a late row in the scrolling class report, as well as both sides of a single gain.
            foreach (int index in new[] { 0, hints.Length - 1 })
            {
                var hint = hints[index];
                ScrollTo((RectTransform)hint.transform);
                yield return null;
                var pointer = LetterPointer(hint, require);
                ExecuteEvents.Execute(hint.gameObject, pointer, ExecuteEvents.pointerEnterHandler);
                foreach (var step in capture((index == 0 ? "PreviousHero" : "CurrentHero") + id)) yield return step;
                var detail = (RectTransform)home.GetComponentsInChildren<Transform>().Single(t => t.name == "Mail Hero Detail");
                var expected = league.DevelopmentRules.GetChampion(changes[index / 2].hero);
                require(detail.Find("BaseInfo/HeroIcon/productIcon").GetComponent<Image>().sprite ==
                    LegacyRosterPortraits.ResolveHero(expected.Image), "Show the hero from this mastery pair.");
                foreach (var path in new[] { "BaseInfo/HeroIcon/productname", "Collocation/Collocation/text",
                    "Collocation/Restraint/text", "Collocation/BeRestraint/text" })
                {
                    var text = detail.Find(path).GetComponent<Text>();
                    require(text.text.Length > 0 && text.cachedTextGenerator.characterCountVisible >= text.text.Length,
                        "Complete hero information for " + path);
                }
                var camera = hint.GetComponentInParent<Canvas>().worldCamera;
                var corners = new Vector3[4];
                detail.GetWorldCorners(corners);
                require(corners.Select(c => RectTransformUtility.WorldToScreenPoint(camera, c)).All(p =>
                    p.x >= 0 && p.x <= Screen.width && p.y >= 0 && p.y <= Screen.height) &&
                    !RectTransformUtility.RectangleContainsScreenPoint(detail, pointer.position, camera) &&
                    !detail.GetComponentsInChildren<Graphic>().Any(g => g.raycastTarget),
                    "Keep the hero detail on screen, clear of the portrait and transparent to clicks.");
                ExecuteEvents.Execute(hint.gameObject, pointer, ExecuteEvents.pointerExitHandler);
                require(!detail.gameObject.activeInHierarchy, "Close the mastery detail on exit.");
            }
        }

        private static DateTime PrepareMobaResults(LegacyOpeningLeague state, Action<bool, string> require)
        {
            var start = state.OpeningDate;
            var model = state.MobaResearch;
            var players = state.PlayerTeam.Members.OrderByDescending(member => member.Draft.GetOverallAbility())
                .Where(m => m.Draft.Development.Capacity >= 5).Take(3).ToArray();
            int hero = state.DevelopmentRules.Champions.First(h => model.SkillTypes(h.Id).Count > 0).Id;
            for (int i = 0; i < 3; i++)
            {
                int target = i == 0 ? -1 : hero;
                state.Communication.AddMatchUnderstanding(players[i].Id, target, Moba.Cost(1) + 1);
                require(model.TryStart(players[i].Id, target, model.SkillTypes(target)[0], 1, start, out var reason),
                    "Start research: " + reason);
            }
            var day = model.Projects.Max(project => project.DueOn);
            var saved = model.Capture();
            int count = Mathf.FloorToInt(players[1].Draft.Development.Capacity / model.SkillPoints(model.Projects[1].Skill));
            saved.roster = new[]
            {
                new Moba.SavedRoster { member = players[0].Id, skills = Array.Empty<Moba.SavedSkill>() },
                new Moba.SavedRoster { member = players[1].Id, skills = Enumerable.Repeat(saved.projects[1].skill, count).ToArray() },
                new Moba.SavedRoster { member = players[2].Id, skills = Array.Empty<Moba.SavedSkill>() }
            };
            model.Restore(saved, start);
            model.AdvanceThrough(day);
            require(model.Projects[0].Progress.Length > 1 && model.Projects[1].Progress.Length == 0 &&
                model.Projects[2].Progress.Length == 1, "Capture only actual mastery improvements.");
            require(model.LearnBlocker(1).Length == 0 && model.CanMakeRoom(model.Projects[1]) &&
                !model.TryReplaceAndLearn(2, Array.Empty<LegacyStarterRoster.HeroSkill>(), new[] { 0 }),
                "Keep the original results untouched on stale inventory.");
            return day;
        }

        private static DateTime PrepareFpsResults(LegacyOpeningLeague state, Action<bool, string> require)
        {
            var start = state.OpeningDate;
            var model = state.FpsResearch;
            var people = state.AllPlayerMembers.Select(member => member.Id).Take(3).ToArray();
            int owner = people[2];
            model.Restore(new Fps.Saved
            {
                knowledge = new[]
                {
                    new Fps.Knowledge { memberId = people[0], level = 1, mapId = 4, count = 16 },
                    new Fps.Knowledge { memberId = people[0], level = 1, mapId = 2, count = Fps.MaterialCost },
                    new Fps.Knowledge { memberId = people[1], level = 1, mapId = 4, count = 15 + Fps.Capacity },
                    new Fps.Knowledge { memberId = owner, level = 1, mapId = 4, count = 1 }
                },
                techniqueKnowledge = new[]
                {
                    new Fps.TechniqueKnowledge { memberId = owner, knowledgeId = Fps.M4Knowledge, count = 1 },
                    new Fps.TechniqueKnowledge { memberId = owner, knowledgeId = Fps.PeekKnowledge, count = 2 }
                },
                learnedSkills = Enumerable.Repeat(new Fps.LearnedSkill { memberId = owner, mapId = 3, skillId = 1 },
                    model.SkillCapacity(owner) / Fps.SkillCost(1)).ToArray()
            }, start);
            require(model.TryStart(people[0], 4, 2, start) && model.TryStart(people[1], 4, 2, start) &&
                model.TryStartSkill(owner, 4, 1, state.CoachesOn(start).First().Staff.Id, start), "Start all three FPS projects.");
            var day = model.CurrentProjects.Max(p => p.DueOn);
            model.AdvanceThrough(day);
            // Leave the first result unclaimed while the same player completes and collects a second map.
            require(model.TryStart(people[0], 2, 2, day), "Research another map without claiming the first one.");
            day = model.Find(4).DueOn;
            model.AdvanceThrough(day);
            require(model.TryClaim(4), "Collect the second map only.");
            require(model.ClaimBlocker(model.Find(1)).Length == 0 && model.CanMakeRoom(model.Find(2)) &&
                model.CanMakeRoom(model.Find(3)), "One direct map, one full inventory and one full skill list.");
            var stale = model.MapMaterials(people[1]).ToArray();
            stale[0].count--;
            var pair = stale[0];
            pair.count = 2;
            require(!model.TryReplaceAndClaim(2, Array.Empty<Fps.LearnedSkill>(), Array.Empty<int>(), new[] { pair }, stale) &&
                model.KnowledgeCount(people[1]) == Fps.Capacity && model.CanMakeRoom(model.Find(2)),
                "Reject a batch from an outdated inventory without removing maps or claiming the result.");
            return day;
        }

        private IEnumerable InspectFpsExchanges(LegacyOpeningMailbox mail, Action<string> press, Func<string, Button> button,
            Func<string, IEnumerable> capture, Action<bool, string> require)
        {
            // The mail's own replacement form is covered by FpsResult. Take the other route here.
            foreach (int id in new[] { 2, 3 })
            {
                bool skills = id == 3;
                var row = mail.ResultRow(true, id);
                ScrollTo(row);
                yield return null;
                ClickStandalone(row.GetComponent<Button>());
                yield return null;
                press("View FPS Research From Mail");
                yield return null;
                string card = "Inspect FPS Project " + id;
                ScrollTo((RectTransform)button(card).transform);
                yield return null;
                press(card);
                yield return null;
                string claim = skills ? "Claim FPS Skill Research" : "Claim FPS Map Research";
                press(claim);
                foreach (var step in capture("Replacement" + id)) yield return step;
                var tile = button("FPS Replacement Row 0").transform;
                require(tile.Find(skills ? "Map" : "Icon/Icon").GetComponent<Image>().sprite != null &&
                    !tile.Find("Select").gameObject.activeSelf && !button("Apply FPS Replacement").interactable &&
                    (skills || home.GetComponentsInChildren<Button>().Count(b =>
                        b.name.StartsWith("FPS Replacement Row ", StringComparison.Ordinal)) == Fps.Capacity),
                    "Show the original inventory tile with its map, amount and idle state.");
                if (skills)
                {
                    press("Next Replacement Page");
                    yield return null;
                    press("FPS Replacement Row 1");
                    yield return null;
                    press("Previous Replacement Page");
                    yield return null;
                    require(!button("FPS Replacement Row 1").transform.Find("Select").gameObject.activeSelf &&
                        button("Apply FPS Replacement").interactable, "A choice belongs to its page.");
                    press("Next Replacement Page");
                    yield return null;
                }
                else
                {
                    press("FPS Replacement Row 0");
                    yield return null;
                    press("FPS Replacement Row 1");
                    yield return null;
                    require(!tile.Find("Select").gameObject.activeSelf &&
                        button("FPS Replacement Row 1").transform.Find("Select").gameObject.activeSelf,
                        "Change the single material choice without an extra deselect action.");
                    press("Close FPS Replacement");
                    yield return null;
                    require(league.FpsResearch.KnowledgeCount(league.FpsResearch.Find(id).memberId) == Fps.Capacity,
                        "Closing a draft must retain map knowledge.");
                    press(claim);
                    yield return null;
                    require(!button("Apply FPS Replacement").interactable, "Reopen with no stale selection.");
                    press("FPS Replacement Row 0");
                }
                foreach (var step in capture("Selected" + id)) yield return step;
                var pick = button(skills ? "FPS Replacement Row 1" : "FPS Replacement Row 0").transform;
                var preview = home.GetComponentsInChildren<Text>().Single(t => t.name == "Capacity Preview");
                require(pick.Find("Select").gameObject.activeSelf &&
                    preview.cachedTextGenerator.characterCountVisible >= preview.text.Length &&
                    preview.text.Contains(skills ? " + 2 − 2 " : "45 + 1 − 1 = 45 / 45"),
                    "Preview the selected quantity and the resulting capacity before exchange.");
                press("Apply FPS Replacement");
                foreach (var step in capture("Confirm" + id)) yield return step;
                press("Cancel FPS Research Action");
                yield return null;
                require(league.FpsResearch.Find(id).state == Fps.State.Ready && pick.Find("Select").gameObject.activeInHierarchy,
                    "Cancelling the warning keeps this draft and pending reward.");
                press("Apply FPS Replacement");
                yield return null;
                press("Confirm FPS Research Action");
                foreach (var step in capture("Claimed" + id)) yield return step;
                var restored = recoverySave.Load().Restore().League.FpsResearch;
                int owner = restored.Find(id).memberId;
                require(restored.Find(id).state == Fps.State.Claimed && !restored.TryClaim(id) &&
                    (skills ? restored.Learned(owner).Count(skill => skill.mapId == 4) == 1 &&
                        restored.UsedSkillCapacity(owner) <= restored.SkillCapacity(owner) :
                        restored.Count(owner, 4, 1) == Fps.Capacity - 1 && restored.Count(owner, 4, 2) == 1),
                    "Persist only the selected exchange once.");
                press("Close FPS Map Research");
                yield return null;
            }
        }

        private IEnumerator InspectResearchLetters(string phase, Action<string> press, Func<string, Button> button,
            Func<string, string> snapshot, Action<bool, string> require)
        {
            bool fps = phase is "FpsResult" or "FpsDiscard";
            bool discard = phase is "FpsDiscard" or "MobaDiscard";
            var game = fps ? LegacyOpeningConfig.Game.FPS : LegacyOpeningConfig.Game.MOBA;
            var config = LegacyOpeningConfig.Load("CHN", game, 2, LegacyOpeningConfig.Finance.Normal);
            var club = new LegacyOpeningLeague.ClubIdentity("Season Test", "Manager", "1_1_1_1_1_1", "CHN", "Zhejiang");
            var source = new LegacyOpeningLeague(config, club, 17729, 38467);
            source.SelectLeague(config.LeagueId);
            source.Settings.SetEmailEnabled(Mail.Welcome, false);
            source.ManagerTutorial.SetEnabled(false);
            source.ConfirmTeam();
            var day = fps ? PrepareFpsResults(source, require) : PrepareMobaResults(source, require);
            string path = Path.Combine(Application.persistentDataPath, $"legacy-opening.{Guid.NewGuid():N}.json");
            File.WriteAllText(path, JsonUtility.ToJson(source.CaptureCheckpoint(day)));
            while (button("Enter Career Game") == null) yield return null;
            yield return null;
            press("Enter Career Game");
            yield return null;
            press("Open Career Manager Mode");
            yield return null;
            press("Continue Latest Career");
            yield return null;
            while (loadingProfile) yield return null;
            require(home != null && league?.GameType == game && home.CurrentDate == day, "Load research mail.");
            if (button("Close Mailbox") == null)
            {
                var nav = home.GetComponentsInChildren<LegacyOpeningHomeNav>().Single(item => item.name == "email");
                ClickStandalone(nav.GetComponentInChildren<Button>());
                yield return null;
            }
            var mail = home.GetComponentInChildren<LegacyOpeningMailbox>();
            IEnumerable Capture(string title)
            {
                yield return null;
                Canvas.ForceUpdateCanvases();
                foreach (var step in WaitForScreen(snapshot(phase + title))) yield return step;
            }
            bool Pending(int id) => fps ? league.FpsResearch.Find(id).state == Fps.State.Ready
                : league.MobaResearch.Projects[id - 1].Status == Moba.State.Ready;
            IEnumerable InspectOwner(int id, bool pending)
            {
                int owner = fps ? league.FpsResearch.Find(id).memberId : league.MobaResearch.Projects[id - 1].MemberId;
                int index = Array.FindIndex(league.AllPlayerMembers.ToArray(), m => m.Id == owner);
                var face = button((fps ? "FPS Research Player " : "Skill Player ") + index);
                var row = button((fps ? "Inspect FPS Project " : "Review Research Project ") + id);
                require(button("Close Mailbox") == null && face != null && face.transform.Find("Image").gameObject.activeInHierarchy &&
                    (row != null) == pending, "Focus the report owner in the original research window.");
                foreach (var step in Capture((pending ? "Pending" : "Overview") + id)) yield return step;
                if (!fps)
                {
                    var depth = league.AllPlayerMembers.ElementAt(index).Draft.Development;
                    var usage = home.GetComponentsInChildren<Text>().Single(t => t.name == "Skill Capacity Usage");
                    require(usage.text == $"{depth.SkillCost:0.##} / {depth.Capacity:0.##}" &&
                        usage.cachedTextGenerator.characterCountVisible == usage.text.Length,
                        "Show current skill capacity and limit for the selected player.");
                    var group = usage.transform.parent;
                    var countBounds = RectTransformUtility.CalculateRelativeRectTransformBounds(group, usage.transform);
                    // The prefab's empty layout grid extends well beyond its visible cells.
                    var ticks = group.Find("CurrentBar/UIbarBG").Cast<Transform>()
                        .Where(cell => cell.gameObject.activeInHierarchy).ToArray();
                    require(ticks.Length == Mathf.CeilToInt(depth.Capacity / 10f) &&
                        ticks.All(cell => countBounds.min.x > RectTransformUtility.CalculateRelativeRectTransformBounds(
                            group, cell).max.x), "The numeric limit must not cover any skill bar segment.");
                    if (id != 2)
                        foreach (var step in InspectLearnedSkill(button("Review Skill 0"), Capture, require, "Skill" + id))
                            yield return step;
                    if (id == 3)
                    {
                        press("Review Skill 0");
                        yield return null;
                        require(button("Selected Skill Action")?.IsInteractable() == true &&
                            button("Equip Research Skill") == null, "Only offer comparison outside a parked game.");
                        press("Selected Skill Action");
                        yield return null;
                        require(button("Return to Research Overview") != null && button("Equip Research Skill") == null,
                            "Keep the optional comparison route without an equip action.");
                        press("Return to Research Overview");
                        yield return null;
                    }
                }
                press(fps ? "Leave FPS Research" : "Close MOBA Research");
                yield return null;
                require(button("Close Mailbox") != null && mail.ResultRow(fps, id).gameObject.activeInHierarchy &&
                    Pending(id) == pending, "Restore the mailbox without changing the reward.");
            }
            for (int id = 1; id <= 3; id++)
            {
                var row = mail.ResultRow(fps, id);
                ScrollTo(row);
                yield return null;
                ClickStandalone(row.GetComponent<Button>());
                foreach (var step in Capture("Letter" + id)) yield return step;
                string review = fps ? "View FPS Research From Mail" : "View MOBA Research From Mail";
                var paper = mail.GetComponentsInChildren<Transform>().Single(t => t.name ==
                    (fps ? "Original FPS Research Result" : "Original MOBA Research Result"));
                var body = paper.Find(fps ? "ContentText" : "Top/ContentText").GetComponent<Text>();
                require(button(review) != null && body.text.Length > 0 && body.cachedTextGenerator.characterCountVisible >= body.text.Length,
                    "Full visible research report.");
                IEnumerable InspectPortrait(bool pending)
                {
                    int playerId = fps ? league.FpsResearch.Find(id).memberId : league.MobaResearch.Projects[id - 1].MemberId;
                    var player = league.AllPlayerMembers.Single(m => m.Id == playerId);
                    var portrait = paper.Find(fps ? "Player/Member" : "Content/Member");
                    ScrollTo((RectTransform)portrait);
                    yield return null;
                    ClickStandalone(portrait.GetComponent<Button>());
                    foreach (var step in Capture((pending ? "Profile" : "LearnedProfile") + id)) yield return step;
                    var close = button("Close Letter Sidebar");
                    require(close != null && close.transform.parent.Find("Title/Letter Member Name").GetComponent<Text>().text ==
                        LegacyOpeningCommunicationView.MemberName(player) && Pending(id) == pending,
                        "Show the actual researcher without collecting the skill or changing its status.");
                    press("Close Letter Sidebar");
                    yield return null;
                    require(button("Close Letter Sidebar") == null && button(review) != null &&
                        paper.gameObject.activeInHierarchy && Pending(id) == pending, "Return to the same result.");
                }
                foreach (var step in InspectPortrait(true)) yield return step;
                var progress = paper.Find(fps ? "Levelup" : "Content/Skill/Levelup");
                bool improved = fps ? id == 3 : id != 2;
                require(progress.gameObject.activeInHierarchy == improved, "Original proficiency row follows recorded changes.");
                var scroll = paper.GetComponentInParent<ScrollRect>();
                if (!fps)
                    foreach (var step in InspectLearnedSkill(paper.Find("Content/Skill/Result/Item/Hint"),
                        Capture, require, "ResultSkill" + id)) yield return step;
                if (improved)
                {
                    scroll.verticalNormalizedPosition = .52f;
                    foreach (var step in Capture("Progress" + id)) yield return step;
                    if (!fps)
                        foreach (var step in InspectMasteryPair(progress, id, Capture, require)) yield return step;
                }
                scroll.verticalNormalizedPosition = 0;
                foreach (var step in Capture("Materials" + id)) yield return step;
                if (!fps && id == 1)
                    require(paper.GetComponentInChildren<LegacyOpeningHeroUnderstandingHint>() == null,
                        "Class knowledge must not show a specific hero.");
                else if (!fps)
                    foreach (var step in InspectHeroKnowledge("Knowledge" + id, Capture, require)) yield return step;
                require(Pending(id), "Viewing a letter cannot collect a result.");
                if (id == 1)
                {
                    string gameName = fps ? "FPS" : "MOBA";
                    string project = fps ? "Inspect FPS Project 1" : "Review Research Project 1";
                    string action = fps ? "Discard FPS Map Research" : "Discard MOBA Research";
                    string decision = gameName + " Research Action";
                    string member = fps ? league.FpsResearch.Find(id).memberName : league.MobaResearch.Projects[0].MemberName;
                    press(review);
                    yield return null;
                    ScrollTo((RectTransform)button(project).transform);
                    yield return null;
                    press(project);
                    foreach (var step in Capture("Compare")) yield return step;
                    require(button(action)?.IsInteractable() == true, "The ready item must open on the selected player.");
                    var projectCard = home.GetComponentsInChildren<Transform>().Single(t => t.name == gameName + " Project Summary");
                    require(projectCard.Find("Member/nickname").GetComponent<Text>().text == member &&
                        projectCard.Find("Progress/Progress").GetComponent<RectTransform>().anchorMax.x == 1f,
                        "Use the selected player's completed project on the comparison page.");
                    if (fps)
                    {
                        press("Previous FPS Research Project");
                        foreach (var step in Capture("History")) yield return step;
                        require(button(action) == null && button("Claim FPS Map Research") == null &&
                            projectCard.Find("Map/Name").GetComponent<Text>().text == Fps.MapName(2) &&
                            league.FpsResearch.Find(4).state == Fps.State.Claimed && Pending(1),
                            "Inspect the other map without reissuing or losing either result.");
                        press("Next FPS Research Project");
                        yield return null;
                        require(button(action)?.IsInteractable() == true &&
                            projectCard.Find("Map/Name").GetComponent<Text>().text == Fps.MapName(4) &&
                            league.FpsResearch.Count(league.FpsResearch.Find(4).memberId, 2, 2) == 1,
                            "Restore the pending map with the claimed inventory unchanged.");
                        press("FPS Skill Research Tab");
                        yield return null;
                        var planSkill = home.GetComponentsInChildren<Text>().Single(t => t.name == "FPS Selected Skill");
                        string initialSkill = planSkill.text;
                        press("Next FPS Skill");
                        foreach (var step in Capture("SkillPlan")) yield return step;
                        var materials = home.GetComponentsInChildren<Text>().Single(t => t.name == "FPS Research Materials");
                        require(planSkill.text != initialSkill && materials.text.Length > 0 &&
                            materials.cachedTextGenerator.characterCountVisible >= materials.text.Length &&
                            home.GetComponentsInChildren<Image>().Single(i => i.name == "Selected skill icon").sprite != null &&
                            button(action)?.IsInteractable() == true && Pending(id),
                            "Compare skill cost, art and coach while retaining the unclaimed map result.");
                        press("Previous FPS Skill");
                        yield return null;
                        require(planSkill.text == initialSkill, "Restore the selected skill.");
                        press("FPS Map Research Tab");
                        yield return null;
                        require(button(action)?.IsInteractable() == true && Pending(id) &&
                            league.FpsResearch.Count(league.FpsResearch.Find(4).memberId, 2, 2) == 1,
                            "Changing plans must not spend or claim map knowledge.");
                    }
                    else
                    {
                        press("Research New Project Tab");
                        yield return null;
                        press("Research Target 0");
                        yield return null;
                        press("Research Type 0");
                        foreach (var step in Capture("Plan")) yield return step;
                        var role = button("Research Target 0").transform;
                        var selected = button("Research New Project Tab").transform.Find("Selected").GetComponent<RectTransform>();
                        require(role.Find("Hero").GetComponent<Image>().sprite != null &&
                            role.Find("Knowledge").GetComponent<Text>().text.Length > 0 &&
                            button("Research Type 0").transform.Find("Type").GetComponent<Image>().sprite != null &&
                            selected.gameObject.activeInHierarchy && selected.rect.height <= 4 &&
                            !button("Previous Mastered Skills").IsInteractable() && !button("Next Mastered Skills").IsInteractable(),
                            "Use the role and skill art, show knowledge and keep the active tab readable.");
                        press("Next Research Targets");
                        yield return null;
                        press("Research Target 0");
                        foreach (var step in Capture("HeroPlan")) yield return step;
                        require(role.Find("Hero").GetComponent<Image>().sprite != null && Pending(id),
                            "Preview another hero without spending or discarding the pending project.");
                        press("Research Outcomes Tab");
                        yield return null;
                        require(button(action)?.IsInteractable() == true && Pending(id), "Restore the same pending result.");
                        var effect = home.GetComponentsInChildren<Text>().Single(t => t.name == "Research Project Effect");
                        require(effect.text.Length > 0 && effect.cachedTextGenerator.characterCountVisible >= effect.text.Length,
                            "Show the completed skill's full base effect on the research page.");
                    }
                    press(action);
                    foreach (var step in Capture("Warning")) yield return step;
                    var dialog = button("Confirm " + decision).transform.parent.parent;
                    var message = dialog.Find("content").GetComponent<Text>();
                    require(dialog.Find("title").GetComponent<Text>().text == member &&
                        message.text.Contains(LegacyTitleGameSettings.Localize("退还", "refunded")) &&
                        message.cachedTextGenerator.characterCountVisible >= message.text.Length &&
                        Pending(id), "Show the result owner and the full non-refundable cost before committing.");
                    press("Cancel " + decision);
                    yield return null;
                    require(button("Confirm " + decision) == null && button(action)?.IsInteractable() == true &&
                        Pending(id), "Cancel must preserve this project and its claim.");
                    if (discard)
                    {
                        press(action);
                        yield return null;
                        press("Confirm " + decision);
                        foreach (var step in Capture("Discarded")) yield return step;
                        require(!Pending(id) && button("Confirm " + decision) == null && Pending(2) && Pending(3),
                            "Consume only the selected result, exactly once.");
                    }
                    press(fps ? "Close FPS Map Research" : "Close MOBA Research");
                    foreach (var step in Capture("Returned")) yield return step;
                    require(paper.gameObject.activeInHierarchy && button(review) != null &&
                        (button("Acknowledge Social Mail") != null) == !discard, "Return to the same letter with the correct claim state.");
                    if (discard)
                    {
                        var restored = recoverySave.Load().Restore().League;
                        require(fps ? restored.FpsResearch.Find(id).state == Fps.State.Discarded &&
                                !restored.FpsResearch.TryClaim(id) && !restored.FpsResearch.TryDiscard(id) :
                            restored.MobaResearch.Projects[0].Status == Moba.State.Discarded &&
                                !restored.MobaResearch.TryLearn(id, out _) && !restored.MobaResearch.TryDiscard(id),
                            "A discarded result cannot be claimed or discarded again after reload.");
                        if (fps)
                            foreach (var step in InspectFpsExchanges(mail, press, button, Capture, require)) yield return step;
                        press("Close Mailbox");
                        yield break;
                    }
                }
                if (id == 2)
                {
                    press(review);
                    yield return null;
                    foreach (var step in InspectOwner(id, true)) yield return step;
                    require(paper.gameObject.activeInHierarchy && button("Make Room From Research Mail") != null,
                        "Reopen the same pending report.");
                }
                if (id == 1 || !fps && id == 3)
                    press("Acknowledge Social Mail");
                else
                {
                    string form = fps ? "FPS Skill Removal" : "Original Skill Removal";
                    string mark = fps ? "FPS Forget Entry " + (id == 2 ? "0" : "2") + " 0" : "Mark Skill 0";
                    bool maps = fps && id == 2;
                    bool MapsUnchanged() => league.FpsResearch.Count(league.FpsResearch.Find(id).memberId, 4, 1) == Fps.Capacity;
                    bool ShowsBatch(int count)
                    {
                        var note = button(form + " Accept").transform.parent.parent.Find(form + " Note").GetComponent<Text>();
                        string amount = LegacyTitleGameSettings.Localize($"遗忘 {count} 份", $"forget {count} and");
                        return note.text.Contains(amount) && note.text.Contains($"{Fps.Capacity - count + 1}/{Fps.Capacity}") &&
                            note.cachedTextGenerator.characterCountVisible >= note.text.Length;
                    }
                    press("Make Room From Research Mail");
                    foreach (var step in Capture("Capacity" + id)) yield return step;
                    var warning = button("Confirm Mail Research Action").transform.parent.parent.Find("content").GetComponent<Text>();
                    string unit = maps ? LegacyTitleGameSettings.Localize("地图理解", "Map knowledge") :
                        LegacyTitleGameSettings.Localize("技巧容量", "skill point");
                    require(Pending(id) && button(form + " Accept") == null && warning.text.Contains(unit) &&
                        warning.cachedTextGenerator.characterCountVisible >= warning.text.Length,
                        "Explain the correct limit without leaving the letter or losing the result.");
                    press("Cancel Mail Research Action");
                    yield return null;
                    require(Pending(id) && paper.gameObject.activeInHierarchy && button("Confirm Mail Research Action") == null &&
                        button("Make Room From Research Mail") != null, "Cancel the capacity question without leaving this letter.");
                    press("Make Room From Research Mail");
                    yield return null;
                    press("Confirm Mail Research Action");
                    foreach (var step in Capture("Choose" + id)) yield return step;
                    require(!button(form + " Accept").IsInteractable(), "Cannot confirm without freeing enough capacity.");
                    if (!fps)
                        foreach (var step in InspectLearnedSkill(button(mark), Capture, require, "ForgetHint"))
                            yield return step;
                    if (maps)
                    {
                        var first = button(mark).transform;
                        var all = first.GetComponentInParent<ScrollRect>().content.Find("Map/Toggle").GetComponent<Toggle>();
                        require(all.isActiveAndEnabled && all.IsInteractable() && !all.isOn, "Offer the original map selection toggle.");
                        ClickStandalone(all);
                        yield return null;
                        require(all.isOn && first.parent.Cast<Transform>().Count(t => t.gameObject.activeSelf &&
                            t.Find("Select").gameObject.activeSelf) == Fps.Capacity, "Select every visible map entry.");
                        press(mark);
                        require(!all.isOn && !first.Find("Select").gameObject.activeSelf &&
                            first.parent.GetChild(1).Find("Select").gameObject.activeSelf && button(form + " Accept").IsInteractable(),
                            "Deselect one map without clearing the rest.");
                        press(mark);
                        require(all.isOn, "Selecting the last map restores the check mark.");
                    }
                    else
                        press(mark);
                    press(form + " Accept");
                    foreach (var step in Capture("Confirm" + id)) yield return step;
                    if (maps)
                        require(ShowsBatch(Fps.Capacity) && MapsUnchanged() && Pending(id),
                            "Review the full removal count and remaining inventory before any changes.");
                    press(form + " Cancel");
                    foreach (var step in Capture("Cancel" + id)) yield return step;
                    require(Pending(id) && (!maps || MapsUnchanged()) && button("Make Room From Research Mail") != null &&
                        paper.gameObject.activeInHierarchy, "Cancel without consuming maps, skills or mail.");
                    press("Make Room From Research Mail");
                    yield return null;
                    press("Confirm Mail Research Action");
                    yield return null;
                    if (maps)
                        require(!button(form + " Accept").IsInteractable(), "Reopen with no maps selected.");
                    press(mark);
                    if (maps)
                        press("FPS Forget Entry 0 1");
                    press(form + " Accept");
                    if (maps)
                    {
                        foreach (var step in Capture("ConfirmMapPair")) yield return step;
                        require(button(mark).transform.Find("Select").gameObject.activeSelf &&
                            button("FPS Forget Entry 0 1").transform.Find("Select").gameObject.activeSelf &&
                            ShowsBatch(2) && MapsUnchanged() && Pending(id), "Review both selected maps before claiming.");
                    }
                    press(form + " Accept");
                }
                foreach (var step in Capture("Collected" + id)) yield return step;
                require(!Pending(id) && button("Make Room From Research Mail") == null &&
                    button("Acknowledge Social Mail") == null && button(review) != null && paper.gameObject.activeInHierarchy,
                    "Claim once and return to the same result letter.");
                foreach (var step in InspectPortrait(false)) yield return step;
                press(review);
                yield return null;
                foreach (var step in InspectOwner(id, false)) yield return step;
                require(paper.gameObject.activeInHierarchy && button(review) != null,
                    "Reopen the collected report.");
            }
            var reload = recoverySave.Load().Restore().League;
            if (fps)
            {
                var model = reload.FpsResearch;
                int map = model.Find(2).memberId, owner = model.Find(3).memberId;
                require(!model.HasPending && !model.TryClaim(2) && !model.TryClaim(3) &&
                    model.Count(map, 4, 1) == Fps.Capacity - 2 && model.Count(map, 4, 2) == 1 &&
                    model.KnowledgeCount(map) == Fps.Capacity - 1 &&
                    model.Learned(owner).Count(entry => entry.mapId == 4) == 1 && model.Find(3).mapImproved &&
                    model.Find(3).previousMapLevel == 0 &&
                    model.UsedSkillCapacity(owner) <= model.SkillCapacity(owner), "Persist both FPS replacements without duplicates.");
            }
            else
                require(!reload.MobaResearch.HasPending && !reload.MobaResearch.TryLearn(2, out _) &&
                    reload.MobaResearch.Projects[0].Progress.Length > 1 && reload.MobaResearch.Projects[2].Progress.Length == 1 &&
                    reload.MobaResearch.Projects.All(project => project.Status == Moba.State.Learned),
                    "Persist both learned MOBA skills.");
            press("Close Mailbox");
            foreach (var step in Capture("Home")) yield return step;
        }
    }
}
#endif
