#if ES2027_STANDALONE_CHECK && UNITY_STANDALONE_WIN && !UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine.EventSystems;
using Catalog = ESportsClub.Club.LegacyStarterDevelopmentRules.Catalog;
using UnityEngine;
using UnityEngine.UI;

namespace ESportsClub.Club
{
    public sealed partial class LegacyOpeningPreview
    {
        private IEnumerable InspectManagerDraft(LegacyOpeningMobaDraftBoard board, bool complete,
            Func<string, IEnumerable> capture, Action<bool, string> require)
        {
            var entry = board.transform.Find("UIBanPickNew/BtnDetail").GetComponent<Button>();
            float until = Time.realtimeSinceStartup + 8;
            while (!entry.IsInteractable() && Time.realtimeSinceStartup < until) yield return null;
            require(entry.IsInteractable() && board.IsComplete == complete, "Expected a player turn or completed draft.");
            foreach (var step in InspectManagerSkillGuide(board, entry, complete, capture, require)) yield return step;
            if (!complete)
            {
                foreach (var step in InspectBanAdvice(board, capture, require)) yield return step;
            }
            else
            {
                var red = board.transform.Find("UIBanPickNew/Red");
                var ban = red.Find("Ban3").GetComponentsInChildren<Image>().First(image => image.name == "productIcon");
                foreach (var step in InspectDraftHeroHint(board, ban, capture, require, "BannedHero")) yield return step;
                var rival = red.GetComponentInChildren<LegacyOpeningMobaDraftRow>().Hero.Portrait;
                foreach (var step in InspectDraftHeroHint(board, rival, capture, require, "RivalHero", leaveOpen: true))
                    yield return step;
            }
            ClickStandalone(entry);
            yield return null;
            require(!board.transform.Find("BP Hero Detail").gameObject.activeSelf, "Opening details must dismiss the hero hint.");
            var overlay = board.transform.Find("Draft Details");
            var frame = overlay.Find("Details Frame");
            var left = frame.Find("Blue Details");
            var right = frame.Find("Red Details");
            var confirm = frame.Find("Confirm Selection").GetComponent<Button>();
            Button[] Cards(Transform side) => side.Find("Hero Pool Viewport/Viewport/Hero Pool")
                .GetComponentsInChildren<Button>().Where(b => b.isActiveAndEnabled &&
                    b.name.StartsWith("Hero ", StringComparison.Ordinal)).ToArray();
            require(overlay.gameObject.activeInHierarchy && !entry.IsInteractable() && confirm.IsInteractable() == complete,
                "The detail view must exclusively own draft input.");
            foreach (var step in capture(complete ? "DraftDetails" : "DraftBan")) yield return step;
            foreach (var side in new[] { left, right })
            {
                var cards = Cards(side);
                require(cards.Length > 15 && side.Find("Club Badge").GetComponent<LegacyClubBadgeView>() != null,
                    "Both sides need a crest and a scrollable hero pool.");
                float pitch = cards[1].transform.position.x - cards[0].transform.position.x;
                require(pitch > 0 && cards.Take(5).All(card =>
                    Mathf.Abs(card.transform.position.y - cards[0].transform.position.y) < 1 &&
                    card.transform.Find("HeroIcon/Icon").GetComponent<Image>().sprite != null &&
                    card.transform.Find("HeroIcon/TextLevel").GetComponent<Text>().cachedTextGenerator.characterCountVisible > 0)
                    && cards[5].transform.position.y < cards[0].transform.position.y - pitch,
                    "The original hero grid must have five distinct portraits per row and visible levels.");
            }
            if (!complete)
            {
                ClickStandalone(Cards(right)[0]);
                yield return null;
                if (!confirm.IsInteractable())
                    ClickStandalone(Cards(right)[1]);
                require(confirm.IsInteractable() && right.Find("Hero Profile").gameObject.activeInHierarchy,
                    "Choosing an available hero for inspection should enable confirmation.");
                foreach (var step in capture("DraftPending")) yield return step;
                var header = right.Find("Hero Profile/Viewport/Content/BaseInfo");
                var hero = DisplayedChampion(header, board);
                foreach (var step in CheckHeroHint(header.Find("Tpye/Type1"), "DraftRole", hero.RoleRatings[0], capture, require)) yield return step;
                foreach (var step in CheckHeroHint(header.Find("StrongTime/StrongTime (1)"), "DraftPower", null, capture, require)) yield return step;
                foreach (var step in CheckHeroHint(header.Find("EquipmentReq/StrongTime (1)"), "DraftGold", null, capture, require)) yield return step;
                require(confirm.IsInteractable() && hero == DisplayedChampion(header, board),
                    "Reading the hero tags must preserve the pending ban.");
                var memberList = right.Find("Member List").GetComponent<Button>();
                ClickStandalone(memberList);
                yield return null;
                require(overlay.Find("Member List Layer") != null && board.TryDismissDraftOverlay() &&
                    overlay.Find("Member List Layer") == null && EventSystem.current.currentSelectedGameObject == memberList.gameObject,
                    "Escape should dismiss the lineup first and restore its button.");
                var filter = right.Find("Role Filter").GetComponent<Dropdown>();
                ClickStandalone(filter);
                yield return null;
                require(filter.transform.Find("Dropdown List") != null && board.TryDismissDraftOverlay(),
                    "An expanded filter must consume Escape before the draft does.");
                ExecuteEvents.ExecuteHierarchy(EventSystem.current.currentSelectedGameObject,
                    new BaseEventData(EventSystem.current), ExecuteEvents.cancelHandler);
                for (int i = 0; i < 60 && filter.transform.Find("Dropdown List") != null; i++) yield return null;
                require(filter.transform.Find("Dropdown List") == null && confirm.IsInteractable() &&
                    hero == DisplayedChampion(header, board), "Closing either picker must preserve the pending ban.");
                ClickStandalone(frame.Find("Compare Target").GetComponent<Button>());
                foreach (var step in capture("DraftCompare")) yield return step;
                require(board.TryDismissDraftOverlay() && EventSystem.current.currentSelectedGameObject == entry.gameObject &&
                    !board.TryDismissDraftOverlay(), "Escape must return to the BP button without committing or leaving the board.");
            }
            else
            {
                var profile = left.Find("Hero Profile/Viewport/Content");
                var skillPanel = (RectTransform)profile.Find("Skill");
                var pairs = profile.Find("Collocation/Title/Button").GetComponent<Button>();
                var heading = skillPanel.Find("Title/Button").GetComponent<Button>();
                ClickStandalone(pairs);
                yield return null;
                require(skillPanel.anchoredPosition.y > -350, "Collapsing matchups must lift the skill list.");
                ClickStandalone(heading);
                yield return null;
                require(skillPanel.Find("Skill Status").GetComponent<CanvasGroup>().alpha == 0,
                    "Collapsing skills must also disable their inputs.");
                foreach (var step in capture("DraftFolded")) yield return step;
                ClickStandalone(heading);
                ClickStandalone(pairs);
                yield return null;
                Button[] VisibleSkills() => skillPanel.GetComponentsInChildren<Button>().Where(b => b.isActiveAndEnabled &&
                    b.name.StartsWith("Hero Skill ") && b.IsInteractable()).ToArray();
                var optionsForLane = VisibleSkills();
                var lineup = board.CaptureCompletedDraft();
                int Available(int lane)
                {
                    var hero = league.DevelopmentRules.GetChampion(lineup.playerHeroes[lane]);
                    return league.PlayerTeam.Members[lane].Draft.Development.Skills.Count(skill => Catalog.AppliesTo(skill, hero));
                }
                // Autopick can finish with only one legal skill on top. Check the
                // actual list, then switch to a starter with a real alternative.
                for (int lane = 0; lane < lineup.playerHeroes.Length; lane++)
                {
                    int expected = Available(lane);
                    if (lane != 0)
                    {
                        if (expected < 2) continue;
                        ClickStandalone(left.Find("Member List").GetComponent<Button>());
                        yield return null;
                        ClickStandalone(overlay.Find($"Member List Layer/AllPanel/Starter {lane + 1}").GetComponent<Button>());
                        yield return null;
                        optionsForLane = VisibleSkills();
                    }
                    require(optionsForLane.Length == Math.Min(4, expected),
                        $"Show the compatible hero skills on lane {lane}, expected {expected}, found {optionsForLane.Length}.");
                    if (expected >= 2 && left.GetComponentsInChildren<Button>().Any(b =>
                        b.name == "Counter Skills" && b.IsInteractable())) break;
                    if (lane == 0) foreach (var step in capture("DraftStarterSkills")) yield return step;
                }
                string marker = LegacyTitleGameSettings.English ? "Equipped" : "已选";
                var replacement = optionsForLane.FirstOrDefault(b => !b.GetComponentInChildren<Text>().text.StartsWith(marker));
                require(replacement != null && optionsForLane.Length >= 2, "The draft needs a starter with a legal alternative skill.");
                ClickStandalone(replacement);
                yield return null;
                require(replacement.GetComponentInChildren<Text>().text.StartsWith(marker) &&
                    optionsForLane.Count(b => b.GetComponentInChildren<Text>().text.StartsWith(marker)) == 1,
                    "Only the replacement skill may be equipped in the selected lane.");
                foreach (var step in capture("DraftEquipped")) yield return step;
                var hover = new PointerEventData(EventSystem.current);
                ExecuteEvents.Execute(replacement.gameObject, hover, ExecuteEvents.pointerEnterHandler);
                foreach (var step in capture("SkillHint")) yield return step;
                var hint = board.transform.Find("Skill Detail");
                require(hint != null && hint.gameObject.activeInHierarchy, "Hover over an equipped skill to inspect counters.");
                ExecuteEvents.Execute(replacement.gameObject, hover, ExecuteEvents.pointerExitHandler);
                yield return null;
                require(!hint.gameObject.activeSelf, "The skill tooltip must dismiss without changing the draft.");
                var counters = left.GetComponentsInChildren<Button>().Single(b => b.name == "Counter Skills");
                require(counters.IsInteractable(), "The opposing lane should have a visible skill for filtering.");
                ClickStandalone(counters);
                foreach (var step in capture("Counters")) yield return step;
                require(counters.GetComponentInChildren<Text>().text == LegacyTitleGameSettings.Localize("显示全部技巧", "Show all skills") &&
                    skillPanel.GetComponentsInChildren<Button>().Count(b => b.name.StartsWith("Hero Skill ")) <= optionsForLane.Length,
                    "Limit the visible choices to counter skills.");
                ClickStandalone(counters);
                yield return null;
                require(optionsForLane.All(b => b.gameObject.activeInHierarchy) &&
                    replacement.GetComponentInChildren<Text>().text.StartsWith(marker), "Show all without changing the selected skill.");
                var beforeComparison = JsonUtility.ToJson(board.CaptureCompletedDraft());
                foreach (var side in new[] { left, right })
                {
                    ClickStandalone(side.Find("Member List").GetComponent<Button>());
                    foreach (var step in capture(side == left ? "DraftMembers" : "DraftRivals")) yield return step;
                    var list = overlay.Find("Member List Layer/AllPanel");
                    require(!confirm.IsInteractable() && list.GetComponentsInChildren<Button>().Count(b =>
                        b.isActiveAndEnabled && b.IsInteractable()) == 5, "Only the five visible starters may receive input.");
                    ClickStandalone(list.Find(side == left ? "Starter 4" : "Starter 5").GetComponent<Button>());
                    yield return null;
                    require(confirm.IsInteractable(), "Selecting a lane should restore draft controls.");
                }
                int ProfileHero(Transform side) => DisplayedChampion(side.Find("Hero Profile/Viewport/Content/BaseInfo"), board).Id;
                require(ProfileHero(left) == lineup.playerHeroes[3] && ProfileHero(right) == lineup.opponentHeroes[4],
                    "The two pools must allow inspecting different starters before comparing by lane.");
                foreach (var step in capture("DraftSplit")) yield return step;
                ClickStandalone(frame.Find("Compare Target").GetComponent<Button>());
                yield return null;
                require(ProfileHero(left) == lineup.playerHeroes[4] && ProfileHero(right) == lineup.opponentHeroes[4] &&
                    JsonUtility.ToJson(board.CaptureCompletedDraft()) == beforeComparison,
                    "Compare both supports without changing picks or the equipped skill.");
                foreach (var step in capture("DraftTarget")) yield return step;
                foreach (var side in new[] { left, right })
                    require(side.Find("Hero Profile").gameObject.activeInHierarchy &&
                        side.Find("Hero Profile/Viewport/Content/BaseInfo/HeroIcon/productIcon").GetComponent<Image>().sprite != null,
                        "The comparison should show both selected heroes.");
                var role = right.Find("Role Filter").GetComponent<Dropdown>();
                ClickStandalone(role);
                yield return new WaitForSecondsRealtime(.24f);
                foreach (var step in capture("DraftRoleOptions")) yield return step;
                var options = role.GetComponentsInChildren<Toggle>().Where(t => t.isActiveAndEnabled).ToArray();
                require(options.Length == 7, "The role list must offer All and six roles.");
                int count = Cards(right).Length;
                ClickStandalone(options[1]);
                yield return new WaitForSecondsRealtime(.26f);
                require(role.value == 1 && Cards(right).Length < count, "Selecting a role must filter that side.");
                foreach (var step in capture("DraftFilter")) yield return step;
                require(right.GetComponentsInChildren<Button>().Where(b => b.name.StartsWith("Hero Skill "))
                    .All(b => !b.IsInteractable()), "Opposing skills must stay read-only.");
                ClickStandalone(confirm);
            }
            yield return null;
            require(!overlay.gameObject.activeInHierarchy && entry.IsInteractable() && board.IsComplete == complete,
                "Closing details changed the draft or left the board blocked.");
            if (!complete)
            {
                var header = right.Find("Hero Profile/Viewport/Content/BaseInfo");
                var target = frame.Find("Target Hero").GetComponent<Image>();
                var compare = frame.Find("Compare Target").GetComponent<Button>();
                ClickStandalone(entry);
                yield return null;
                require(!confirm.IsInteractable() && board.CaptureCompletedDraft().awaitingFirstBan,
                    "Closing a ban preview must discard the unconfirmed hero.");
                ClickStandalone(Cards(right)[0]);
                int first = DisplayedChampion(header, board).Id;
                ClickStandalone(confirm);
                until = Time.realtimeSinceStartup + 8;
                while (!entry.IsInteractable() && Time.realtimeSinceStartup < until) yield return null;
                var bans = board.CaptureCompletedDraft();
                require(entry.IsInteractable() && bans.playerBans.Single() == first && bans.opponentBans.Length == 1,
                    "Wait for the opposing ban before inspecting a used hero.");
                ClickStandalone(entry);
                yield return null;
                var row = Cards(right).Take(5).ToArray();
                var locked = row.Single(card => card.name == "Hero " + first);
                ClickStandalone(locked);
                require(DisplayedChampion(header, board).Id == first && !confirm.IsInteractable() && !target.gameObject.activeSelf,
                    "A used hero can be inspected but cannot become a new ban.");
                var available = row.First(card => card != locked && card.name != "Hero " + bans.opponentBans[0]);
                ClickStandalone(available);
                var pending = DisplayedChampion(header, board);
                var highlight = available.image.color;
                ClickStandalone(locked);
                foreach (var step in capture("DraftInspectBan")) yield return step;
                var status = frame.Find("Selection Status").GetComponent<Text>();
                require(DisplayedChampion(header, board).Id == first && confirm.IsInteractable() && compare.IsInteractable() &&
                    target.gameObject.activeInHierarchy && target.sprite == LegacyRosterPortraits.ResolveHero(pending.Image) &&
                    available.image.color == highlight && status.text.Contains(board.Localize(pending.NameKey)) &&
                    status.cachedTextGenerator.characterCountVisible >= status.text.Length,
                    "Inspecting a used card must preserve the pending portrait, highlight, name and actions.");
                ClickStandalone(compare);
                require(DisplayedChampion(header, board) == pending &&
                    DisplayedChampion(left.Find("Hero Profile/Viewport/Content/BaseInfo"), board) == pending,
                    "Compare the pending ban in both pools, not the inspected card.");
                ClickStandalone(right.Find("Inspect Ban 1").GetComponent<Button>());
                require(DisplayedChampion(header, board).Id == bans.opponentBans[0] && confirm.IsInteractable(),
                    "Inspecting the opposing ban must also preserve the selection.");
                ClickStandalone(confirm);
                require(!overlay.gameObject.activeInHierarchy &&
                    board.CaptureCompletedDraft().playerBans.SequenceEqual(new[] { first, pending.Id }),
                    "Confirm must ban exactly the pending hero once.");
            }
            else
            {
                foreach (var step in capture("DraftReturn")) yield return step;
                foreach (var step in InspectHeroExchange(board, capture, require)) yield return step;
                var equipped = board.CaptureCompletedDraft().playerSkills;
                var browse = board.GetComponentsInChildren<Button>().Single(b => b.name == "Browse Skills");
                ClickStandalone(browse);
                foreach (var step in capture("BrowseSkills")) yield return step;
                require(overlay.gameObject.activeInHierarchy && confirm.IsInteractable(),
                    "The selected member's advice must open the same full skill details.");
                require(board.TryDismissDraftOverlay() && !overlay.gameObject.activeSelf &&
                    EventSystem.current.currentSelectedGameObject == browse.gameObject,
                    "Escape from advice should restore the same member's Browse Skills button.");
                ClickStandalone(browse);
                yield return null;
                ClickStandalone(frame.Find("Close Details").GetComponent<Button>());
                yield return null;
                require(!overlay.gameObject.activeSelf && board.CaptureCompletedDraft().playerSkills.SequenceEqual(equipped),
                    "Looking at all skills cannot change equipment.");
            }
        }

        private static IEnumerable InspectManagerSkillGuide(LegacyOpeningMobaDraftBoard board, Button detail,
            bool complete, Func<string, IEnumerable> capture, Action<bool, string> require)
        {
            var open = board.transform.Find("UIBanPickNew/BtnRestraint").GetComponent<Button>();
            var label = complete ? "PickGuide" : "BanGuide";
            var before = JsonUtility.ToJson(board.CaptureCompletedDraft());
            ClickStandalone(open);
            foreach (var step in capture(label)) yield return step;
            var guide = board.GetComponentInChildren<LegacyOpeningMobaSkillGuide>();
            var backdrop = board.transform.Find("Modal Background");
            if (!Application.isBatchMode && SystemInfo.graphicsDeviceType != UnityEngine.Rendering.GraphicsDeviceType.Null)
                require(backdrop != null && backdrop.gameObject.activeInHierarchy && backdrop.GetComponent<RawImage>().texture != null &&
                    backdrop.GetSiblingIndex() + 1 == guide.transform.GetSiblingIndex(),
                    "Filter the board, bans and advice beneath the skill counters.");
            var examples = guide.GetComponentsInChildren<LegacyOpeningMobaDraftHero>();
            var notes = guide.GetComponentsInChildren<ScrollRect>();
            require(!detail.IsInteractable() && !open.IsInteractable() && examples.Length == 3 &&
                examples.All(hero => hero.Portrait.sprite != null) && notes.Length == 4 &&
                notes.All(note => note.content.GetComponentInChildren<TMPro.TextMeshProUGUI>().textInfo.characterCount > 0),
                "Block the draft behind the original three champions and four readable counter explanations.");
            var levels = examples.Select(hero => hero.GetComponentsInChildren<Text>().Single(t => t.name == "TextLevel").text);
            require(levels.Distinct().Count() == 3 && levels.All(value => value.Length > 0),
                "Display the three different mastery levels.");
            var longNote = notes.FirstOrDefault(note => note.content.rect.height > note.viewport.rect.height + 1);
            if (longNote != null)
            {
                longNote.verticalNormalizedPosition = 0;
                foreach (var step in capture(label + "End")) yield return step;
            }
            if (complete)
                require(board.TryDismissDraftOverlay() && EventSystem.current.currentSelectedGameObject == open.gameObject,
                    "Escape must return from the skill guide to the button that opened it.");
            else
                ClickStandalone(guide.transform.Find("UICenter/Btn_Close").GetComponent<Button>());
            foreach (var step in capture(label + "Return")) yield return step;
            require(!guide.gameObject.activeSelf && (backdrop == null || !backdrop.gameObject.activeSelf) &&
                detail.IsInteractable() && open.IsInteractable() &&
                board.IsComplete == complete && before == JsonUtility.ToJson(board.CaptureCompletedDraft()),
                "Return to the same manual choice, bans, heroes, skills and seed.");
        }

        private static IEnumerable InspectDraftMoraleHints(LegacyOpeningMobaDraftBoard board,
            Func<string, IEnumerable> capture, Action<bool, string> require)
        {
            foreach (bool own in new[] { true, false })
            {
                var side = board.transform.Find(own ? "UIBanPickNew/Blue" : "UIBanPickNew/Red");
                var row = side.GetComponentsInChildren<LegacyOpeningMobaDraftRow>()[0];
                var pointer = DraftPointerAt(row.transform.Find("Member/Head/Morale"));
                var hit = pointer.pointerCurrentRaycast.gameObject;
                var target = hit?.GetComponentInParent<LegacyTeamMoodTarget>();
                require(target != null && (!own || ExecuteEvents.GetEventHandler<IPointerClickHandler>(hit) ==
                    row.transform.Find("Member/HintBtn").gameObject),
                    $"Hover the morale icon without taking over the advice button. Hit {hit?.name}.");
                ExecuteEvents.Execute(target.gameObject, pointer, ExecuteEvents.pointerEnterHandler);
                foreach (var step in capture(own ? "DraftMorale" : "RivalMorale")) yield return step;
                var panel = board.transform.Find("Team Morale Hint");
                require(panel != null && panel.gameObject.activeInHierarchy &&
                    panel.Find("Self").gameObject.activeSelf == own && panel.Find("Other").gameObject.activeSelf != own &&
                    panel.Find("CurrentMorale/State").GetComponent<Text>().text ==
                        LegacyOpeningTeamRelations.MoraleName(LegacyOpeningTeamRelations.ClassifyMorale(row.Morale)) &&
                    panel.GetComponentsInChildren<Graphic>().All(g => !g.raycastTarget),
                    "Show the correct morale grade and expose details only on the manager's team.");
                var label = panel.Find(own ? "Self/CurrentMoraleValue/Value" : "Other/Text").GetComponent<Text>();
                require(own ? label.text == "-4.0" : !string.IsNullOrWhiteSpace(label.text) &&
                    label.text.Any(ch => ch >= 0x4E00 && ch <= 0x9FFF) != LegacyTitleGameSettings.English &&
                    label.cachedTextGenerator.characterCountVisible >= label.text.Length,
                    "Show the reserve's exact morale or the complete localized opponent restriction.");
                ExecuteEvents.Execute(target.gameObject, pointer, ExecuteEvents.pointerExitHandler);
                require(!panel.gameObject.activeSelf, "Dismiss the morale panel on pointer exit.");
            }
        }

        private IEnumerable InspectMoraleAdvice(LegacyOpeningMobaDraftBoard board, int lane,
            Func<string, IEnumerable> capture, Action<bool, string> require)
        {
            var draft = league.PreparedMobaDraft;
            int memberId = draft.PlayerPicks[lane].Value.MemberId;
            int mastery = draft.GetPlayerSkillSuggestions(lane).Select(option => option.Skill.Stars).DefaultIfEmpty().Max();
            var relations = league.TeamRelations;
            var before = JsonUtility.ToJson(board.CaptureCompletedDraft());
            float original = relations.GetBaseMorale(memberId);
            var row = board.transform.Find("UIBanPickNew/Blue").GetComponentsInChildren<LegacyOpeningMobaDraftRow>()[lane];
            ClickStandalone(row.transform.Find("HintBtn").GetComponent<Button>());
            yield return new WaitForSecondsRealtime(.5f);
            var speech = board.transform.Find("UIBanPickNew/Dialog/Dialog/Content").GetComponent<Text>();
            // Exercise both thresholds on the actual lineup, then put the fixture back before kickoff.
            try
            {
                foreach (bool poor in new[] { false, true })
                {
                    relations.GrantCupMorale(memberId, (poor ? -5f : -4f) - relations.GetMorale(memberId));
                    board.RefreshAfterClub();
                    foreach (var step in capture((lane == 0 ? "Reserve" : "Skilled") + (poor ? "Poor" : "Bad"))) yield return step;
                    if (lane == 0 && !poor)
                        foreach (var step in InspectDraftMoraleHints(board, capture, require)) yield return step;
                    string warning = board.Localize("STRINGS.UI.MOBA_BP.MORALEEFFECT_" + (poor ? "POOR" : "BAD"));
                    require(speech.gameObject.activeInHierarchy && speech.text.StartsWith(warning + "\n", StringComparison.Ordinal) &&
                        speech.text.Length > warning.Length + 1 && speech.cachedTextGenerator.lineCount >= 2 &&
                        speech.cachedTextGenerator.characterCountVisible >= speech.text.Replace("\n", "").Length,
                        "Show the morale warning and the complete lane assessment in the original speech box.");
                    var starter = draft.CreateMatchInput(1729).Player.Starters[lane];
                    require(starter.MemberId == memberId && starter.ActiveSkillEffectId == (poor ? starter.SelectedSkillEffectId : 0) &&
                        starter.HeroSkillLevel == (poor ? Math.Max(0, mastery - 1) : mastery),
                        "Only Bad suppresses the skill. Only Poor reduces the new starter's mastery.");
                }
            }
            finally
            {
                relations.GrantCupMorale(memberId, original - relations.GetBaseMorale(memberId));
                board.RefreshAfterClub();
            }
            require(Mathf.Approximately(relations.GetBaseMorale(memberId), original) &&
                JsonUtility.ToJson(board.CaptureCompletedDraft()) == before, "Restore the actual draft and morale before kickoff.");
        }

        private static IEnumerable InspectBanAdvice(LegacyOpeningMobaDraftBoard board, Func<string, IEnumerable> capture,
            Action<bool, string> require)
        {
            var side = board.transform.Find("UIBanPickNew/Blue");
            var rows = side.GetComponentsInChildren<LegacyOpeningMobaDraftRow>();
            var slots = side.Find("Ban3").GetComponentsInChildren<Button>().Where(b => b.IsInteractable()).ToArray();
            int Adviser() => Array.FindIndex(rows, row => row.transform.Find("Arrow").gameObject.activeInHierarchy);
            int first = Adviser();
            require(rows.Length == 5 && slots.Length == 3 && first >= 0, "Show three empty bans and five advisers.");
            var labels = board.GetComponentsInChildren<LegacyOpeningMobaDraftRow>()
                .Select(row => row.transform.Find("Member/Head/name").GetComponent<Text>()).ToArray();
            var actualNames = labels.Select(label => label.text).ToArray();
            try
            {
                labels[0].text = "MidnightChampion";
                labels[5].text = "挑战者联盟首发选手";
                foreach (var step in capture("DraftNames")) yield return step;
                require(labels.All(t => t.cachedTextGenerator.characterCountVisible >= t.text.Length &&
                    t.cachedTextGenerator.lineCount == 1 && !t.supportRichText),
                    "Fit both starting lineups and long names on one line.");
            }
            finally
            {
                for (int i = 0; i < labels.Length; i++) labels[i].text = actualNames[i];
            }
            for (int i = 1; i <= rows.Length; i++)
            {
                ClickStandalone(slots[(i - 1) % slots.Length]);
                yield return null;
                require(Adviser() == (first + i) % rows.Length && board.CaptureCompletedDraft().awaitingFirstBan,
                    "Clicking an empty slot must rotate advice without banning a hero.");
                if (i == 1 || i == 5)
                    foreach (var step in capture(i == 1 ? "CycleAdvice" : "CycleReturn")) yield return step;
            }
            var suggestion = board.transform.Find("UIBanPickNew/Dialog/Select/PanelHero")
                .GetComponentInChildren<LegacyOpeningMobaDraftHero>();
            foreach (var step in InspectDraftHeroHint(board, suggestion.Portrait, capture, require, "AdviceHero", leaveOpen: true))
                yield return step;
            var card = suggestion.transform;
            var hint = card.Find("Hint").gameObject;
            foreach (string part in new[] { "Name", "Bg" })
                require(DraftPointerAt(card.Find(part)).pointerCurrentRaycast.gameObject == hint,
                    "Both the suggestion name and mastery bar must reach the portrait's hint.");
            var ban = card.Find("BP/Ban").GetComponent<Button>();
            var hit = DraftPointerAt(ban.transform).pointerCurrentRaycast.gameObject;
            require(hit != null && ExecuteEvents.GetEventHandler<IPointerClickHandler>(hit) == ban.gameObject &&
                hit.GetComponentInParent<LegacyOpeningMobaDraftHeroHint>() == null && ban.IsInteractable(),
                "Keep the ban button separate from the suggestion's hover target.");
            require(Adviser() == first && board.CaptureCompletedDraft().awaitingFirstBan,
                "Inspecting a suggestion must keep the adviser and the pending ban.");
        }

        private Catalog.Champion DisplayedChampion(Transform panel, LegacyOpeningMobaDraftBoard board)
        {
            var name = panel.Find("HeroIcon/productname").GetComponent<Text>().text;
            // BP adds a mastery suffix. The live ability panel shows only the name.
            var portrait = panel.Find("HeroIcon/productIcon").GetComponent<Image>().sprite;
            return league.DevelopmentRules.Champions.Single(hero =>
            {
                string expected = board.Localize(hero.NameKey);
                return (name == expected || name.StartsWith(expected + " · ", StringComparison.Ordinal)) &&
                    LegacyRosterPortraits.ResolveHero(hero.Image) == portrait;
            });
        }

        private static IEnumerable CheckHeroHint(Transform tag, string shot, int? rating,
            Func<string, IEnumerable> capture, Action<bool, string> require)
        {
            Canvas.ForceUpdateCanvases();
            var pointer = DraftPointerAt(tag);
            var hit = pointer.pointerCurrentRaycast.gameObject;
            var source = tag.GetComponentInParent<LegacyOpeningTrainingHint>();
            require(hit != null && source != null && hit.transform.IsChildOf(source.transform),
                $"Hit the visible {shot} tag, got {hit?.name}.");
            ExecuteEvents.Execute(source.gameObject, pointer, ExecuteEvents.pointerEnterHandler);
            foreach (var step in capture(shot)) yield return step;
            var pop = GameObject.Find(shot.StartsWith("Draft", StringComparison.Ordinal)
                ? "Hero Attribute Hint" : "Spectator Role Hint");
            require(pop != null, $"Show {shot} on pointer enter.");
            var text = pop.transform.Find("content/content").GetComponent<Text>();
            string expected = LegacyTitleGameSettings.Localize("评分 ", "Rating ") + rating + "\n";
            require(!string.IsNullOrEmpty(text.text) && (!rating.HasValue || text.text.StartsWith(expected, StringComparison.Ordinal)) &&
                text.text.Any(ch => ch >= 0x4E00 && ch <= 0x9FFF) != LegacyTitleGameSettings.English &&
                text.preferredHeight <= text.rectTransform.rect.height + 1 &&
                pop.GetComponentsInChildren<Graphic>().All(g => !g.raycastTarget), $"Check {shot} text and pointer pass-through: {text.text}");
            ExecuteEvents.Execute(source.gameObject, pointer, ExecuteEvents.pointerExitHandler);
            require(!pop.activeSelf, "Dismiss the description on exit.");
        }

        private static PointerEventData DraftPointerAt(Transform target)
        {
            var camera = target.GetComponentInParent<Canvas>().worldCamera;
            var center = target.TransformPoint(((RectTransform)target).rect.center);
            var pointer = new PointerEventData(EventSystem.current) { pointerId = -1,
                position = RectTransformUtility.WorldToScreenPoint(camera, center) };
            var hits = new List<RaycastResult>();
            EventSystem.current.RaycastAll(pointer, hits);
            pointer.pointerCurrentRaycast = hits.FirstOrDefault();
            return pointer;
        }

        private static IEnumerable InspectDraftHeroHint(LegacyOpeningMobaDraftBoard board, Image portrait,
            Func<string, IEnumerable> capture, Action<bool, string> require, string label, bool leaveOpen = false)
        {
            var before = JsonUtility.ToJson(board.CaptureCompletedDraft());
            var pointer = DraftPointerAt(portrait.transform);
            var target = pointer.pointerCurrentRaycast.gameObject;
            var source = target == null ? null : target.GetComponentInParent<LegacyOpeningMobaDraftHeroHint>();
            require(source != null, $"{label} must receive hover through the top graphic ({target?.name}).");
            ExecuteEvents.Execute(source.gameObject, pointer, ExecuteEvents.pointerEnterHandler);
            foreach (var step in capture(label)) yield return step;
            var panel = (RectTransform)board.transform.Find("BP Hero Detail");
            require(panel != null && panel.gameObject.activeInHierarchy && panel.Find("Skill") == null &&
                panel.Find("BaseInfo/HeroIcon/productIcon").GetComponent<Image>().sprite == portrait.sprite,
                $"{label} must show the hovered hero without a player's skills.");
            Text Copy(string path) => panel.Find(path).GetComponent<Text>();
            require(Copy("BaseInfo/HeroIcon/productname").cachedTextGenerator.characterCountVisible > 0 &&
                Copy("BaseInfo/ATT1").text == LegacyTitleGameSettings.Localize("生存能力", "Survival") &&
                Copy("BaseInfo/EquipmentReq/StrongTime (1)").cachedTextGenerator.characterCountVisible > 0 &&
                Copy("Collocation/Restraint/text").text == LegacyTitleGameSettings.Localize("优势英雄", "Strong against"),
                $"{label} needs localized hero data and matchups.");
            var corners = new Vector3[4];
            panel.GetWorldCorners(corners);
            var frame = (RectTransform)board.transform;
            require(corners.All(p => frame.rect.Contains(frame.InverseTransformPoint(p))) &&
                !RectTransformUtility.RectangleContainsScreenPoint(panel, pointer.position, pointer.enterEventCamera) &&
                !panel.GetComponentsInChildren<Graphic>(true).Any(g => g.raycastTarget),
                $"{label} must fit on the board without covering the portrait or intercepting input.");
            require(JsonUtility.ToJson(board.CaptureCompletedDraft()) == before, $"{label} changed the draft.");
            if (leaveOpen) yield break;
            ExecuteEvents.Execute(source.gameObject, pointer, ExecuteEvents.pointerExitHandler);
            require(!panel.gameObject.activeSelf, "Leaving the portrait must close the hero hint.");
        }

        // The manual pick can be on any lane, and a hero-specific skill cannot survive a swap.
        // On a detached copy, find two legal heroes sharing a non-default skill for the same starter.
        private void VerifyCompatibleExchange(LegacyOpeningSave.CompletedDraft copy, Action<bool, string> require)
        {
            var taken = copy.playerHeroes.Concat(copy.opponentHeroes).Concat(copy.playerBans).Concat(copy.opponentBans).ToHashSet();
            var available = league.DevelopmentRules.Champions.Where(hero => !taken.Contains(hero.Id)).ToArray();
            (int Lane, int Hero, int Manual, Catalog.Champion Alternative) FindPair()
            {
                for (int lane = 0; lane < copy.playerHeroes.Length; lane++)
                {
                    var skills = league.PlayerTeam.Members[lane].Draft.Development.Skills;
                    var current = league.DevelopmentRules.GetChampion(copy.playerHeroes[lane]);
                    foreach (var hero in available.Prepend(current))
                    {
                        var options = Enumerable.Range(1, skills.Count).Where(i => Catalog.AppliesTo(skills[i - 1], hero)).ToList();
                        Catalog.SortOriginal(options, (a, b) => skills[b - 1].Stars.CompareTo(skills[a - 1].Stars));
                        foreach (int index in options.Skip(1).OrderByDescending(i => i == copy.playerSkills[lane]))
                        {
                            var alternative = available.FirstOrDefault(h => h.Id != hero.Id && Catalog.AppliesTo(skills[index - 1], h));
                            if (alternative != null)
                                return (lane, hero.Id, index, alternative);
                        }
                    }
                }
                throw new InvalidOperationException("No starter has a non-default skill shared by two available champions for the menu and drag check.");
            }
            var (lane, original, manual, alternative) = FindPair();
            int donor = lane == 4 ? 0 : 4;
            var member = league.PlayerTeam.Members[lane].Draft.Development;
            var other = league.PlayerTeam.Members[donor].Draft.Development;
            copy.playerHeroes[lane] = original;
            copy.playerSkills[lane] = manual;
            copy.playerHeroes[donor] = alternative.Id;
            copy.playerSkills[donor] = Enumerable.Range(1, other.Skills.Count)
                .FirstOrDefault(index => Catalog.AppliesTo(other.Skills[index - 1], alternative));
            var sample = LegacyOpeningMobaDraft.RestoreCompleted(league, home.CurrentDate, copy);
            var top = sample.GetPlayerSkillSuggestions(lane).First();
            require(top.Index != manual, "The shared manual skill must differ from the original hero's automatic selection.");
            sample.ExchangeHeroes(donor, lane, preserveSkills: true);
            var saved = sample.CaptureCompleted();
            var resumed = LegacyOpeningMobaDraft.RestoreCompleted(league, home.CurrentDate, saved);
            var pick = resumed.PlayerPicks[lane].Value;
            require(pick.HeroId == alternative.Id && pick.SkillIndex == manual &&
                pick.SkillEffectId == member.Skills[manual - 1].EffectId, "A compatible manual skill must survive the swap and reload.");
            resumed.SwapPlayerHeroes(donor, lane);
            var returned = resumed.PlayerPicks[lane].Value;
            require(returned.HeroId == original && returned.SkillIndex == top.Index && returned.SkillIndex != manual &&
                returned.SkillEffectId == top.Skill.EffectId, "A drag must auto-equip the top skill instead.");
        }

        private IEnumerable InspectHeroExchange(LegacyOpeningMobaDraftBoard board, Func<string, IEnumerable> capture,
            Action<bool, string> require)
        {
            var side = board.transform.Find("UIBanPickNew/Blue");
            var team = side.GetComponentsInChildren<LegacyOpeningMobaDraftRow>();
            var menu = side.Find("BlueMembers/Scroll View/HeroSelect");
            var before = board.CaptureCompletedDraft();
            var portraits = team.Select(row => row.Hero.Portrait).ToArray();
            var original = portraits.Select(p => p.sprite).ToArray();
            ClickStandalone(portraits[0].GetComponent<Button>());
            foreach (var step in capture("FirstRow")) yield return step;
            require(menu.gameObject.activeInHierarchy && menu.GetComponentsInChildren<Button>().Length == 4,
                "The first row should offer the other four champions.");
            ExecuteEvents.Execute(menu.gameObject, new PointerEventData(EventSystem.current), ExecuteEvents.pointerExitHandler);
            yield return null;
            require(!menu.gameObject.activeSelf, "Leaving the selector must cancel the exchange.");
            ClickStandalone(portraits[4].GetComponent<Button>());
            foreach (var step in capture("Support")) yield return step;
            var choices = menu.GetComponentsInChildren<Button>();
            var menuCorners = new Vector3[4];
            ((RectTransform)menu).GetWorldCorners(menuCorners);
            var frame = (RectTransform)board.transform;
            require(menuCorners.All(p => frame.InverseTransformPoint(p).y >= frame.rect.yMin - 1f) &&
                menuCorners[1].y < portraits[4].transform.position.y, "The support selector must fit beneath its source.");
            require(choices.Length == 4 && choices.Select(b => b.transform.Find("HeroIcon/Icon").GetComponent<Image>().sprite)
                .SequenceEqual(original.Take(4)), "Show the other four champions in lane order.");
            var option = choices[0].transform.Find("HeroIcon/Icon").GetComponent<Image>();
            foreach (var step in InspectDraftHeroHint(board, option, capture, require, "SwapHero", leaveOpen: true))
                yield return step;
            var hint = board.transform.Find("BP Hero Detail");
            ClickStandalone(choices[0]);
            foreach (var step in capture("Exchanged")) yield return step;
            var exchanged = board.CaptureCompletedDraft();
            require(!menu.gameObject.activeSelf && !hint.gameObject.activeSelf && exchanged.playerHeroes[4] == before.playerHeroes[0] &&
                exchanged.playerHeroes[0] == before.playerHeroes[4] && portraits[0].sprite == original[4] &&
                portraits[4].sprite == original[0], "Swap both champions and close the menu.");
            foreach (int lane in new[] { 0, 4 })
            {
                var skills = league.PlayerTeam.Members[lane].Draft.Development.Skills;
                var hero = league.DevelopmentRules.GetChampion(exchanged.playerHeroes[lane]);
                bool Valid(int index) => index > 0 && index <= skills.Count && Catalog.AppliesTo(skills[index - 1], hero);
                int equipped = exchanged.playerSkills[lane];
                bool kept = Valid(before.playerSkills[lane]);
                require(kept ? equipped == before.playerSkills[lane] :
                    equipped == 0 ? !skills.Any(skill => Catalog.AppliesTo(skill, hero)) : Valid(equipped),
                    "Keep a compatible equipped skill, otherwise use a valid skill for the new hero.");
                Debug.Log($"Standalone pick swap {lane} kept {kept} skill {before.playerSkills[lane]} -> {equipped}");
            }

            var reloaded = LegacyOpeningMobaDraft.RestoreCompleted(league, home.CurrentDate, exchanged);
            require(reloaded.PlayerPicks.Select(p => p.Value.SkillIndex).SequenceEqual(exchanged.playerSkills),
                "The exchanged skills must survive draft restoration.");
            var source = portraits[4];
            foreach (var step in InspectDraftHeroHint(board, source, capture, require, "ExchangedHero", leaveOpen: true))
                yield return step;
            var pointer = DraftPointerAt(source.transform);
            var hit = pointer.pointerCurrentRaycast;
            require(hit.gameObject != null && ExecuteEvents.GetEventHandler<IDragHandler>(hit.gameObject) == source.gameObject,
                "The hero portrait must receive the drag.");
            pointer.eligibleForClick = true;
            pointer.pointerPressRaycast = hit;
            ExecuteEvents.Execute(source.gameObject, pointer, ExecuteEvents.beginDragHandler);
            require(!hint.gameObject.activeSelf, "Beginning a drag must dismiss the exchanged hero's hint.");
            pointer.position = RectTransformUtility.WorldToScreenPoint(pointer.pressEventCamera, portraits[0].transform.position);
            ExecuteEvents.Execute(source.gameObject, pointer, ExecuteEvents.dragHandler);
            yield return null;
            ExecuteEvents.Execute(source.gameObject, pointer, ExecuteEvents.endDragHandler);
            foreach (var step in capture("DragReturn")) yield return step;
            var restored = board.CaptureCompletedDraft();
            require(!pointer.eligibleForClick && !menu.gameObject.activeSelf && restored.playerHeroes.SequenceEqual(before.playerHeroes)
                && restored.opponentHeroes.SequenceEqual(before.opponentHeroes) && restored.playerBans.SequenceEqual(before.playerBans),
                "Dragging back must restore the lineup without opening the selector or changing bans.");
            VerifyCompatibleExchange(before, require);
        }
    }
}
#endif
