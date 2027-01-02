#if ES2027_STANDALONE_CHECK && UNITY_STANDALONE_WIN && !UNITY_EDITOR
using System;
using System.Collections;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using KillSequence = ESportsClub.Simulation.LegacyMobaSpectatorTimeline.KillSequence;
using MatchClock = ESportsClub.Simulation.LegacyMobaMatchClock;

namespace ESportsClub.Club
{
    public sealed partial class LegacyOpeningPreview
    {
        private static void CheckMapBadges(Transform map, string page, Action<bool, string> require)
        {
            var corners = new Vector3[4];
            Rect Bounds(Transform item)
            {
                ((RectTransform)item).GetWorldCorners(corners);
                return Rect.MinMaxRect(corners[0].x, corners[0].y, corners[2].x, corners[2].y);
            }
            var area = Bounds(map);
            var heroes = map.Find("Heroes");
            var badges = new Rect[heroes.childCount];
            for (int i = 0; i < heroes.childCount; ++i)
            {
                var hero = heroes.GetChild(i);
                var cross = hero.Find("Fallen Hero").GetComponent<Image>();
                var role = hero.Find("img_position").GetComponent<Image>();
                var bar = hero.Find("HPBar");
                bool alive = hero.GetComponent<Image>().enabled;
                require(cross.enabled != alive && role.enabled == alive && bar.gameObject.activeSelf == alive &&
                    hero.Find("Portrait").GetComponent<Image>().enabled == alive,
                    $"Wrong map visibility at {page}, slot {i}.");
                var box = Bounds(alive ? hero : cross.transform);
                if (alive)
                {
                    var hp = Bounds(bar);
                    box.xMin = hp.xMin;
                    box.xMax = hp.xMax;
                    box.yMax = Bounds(role.transform).yMax;
                }
                require(box.width > 0 && box.height > 0 && box.xMin >= area.xMin - .01f &&
                    box.yMin >= area.yMin - .01f && box.xMax <= area.xMax + .01f && box.yMax <= area.yMax + .01f,
                    $"Map badge outside the battlefield at {page}, slot {i}.");
                for (int j = 0; j < i; ++j)
                    require(!badges[j].Overlaps(box), $"Map badges overlap at {page}, slots {j} and {i}.");
                badges[i] = box;
            }
        }

        private static IEnumerable InspectMapMovement(Transform hud, string page, Action<string> press,
            Func<string, IEnumerable> capture, Action<bool, string> require)
        {
            var time = hud.Find("GameScoreBoard/stat/Time").GetComponent<Text>();
            var map = hud.Find("Map Area/Battlefield");
            var selected = (RectTransform)map.Find("Selected Hero");
            var heroes = map.Find("Heroes").Cast<RectTransform>().ToArray();
            var waves = map.Find("Creep Waves");
            string[] positions = { "top", "jungle", "mid", "adc", "support" };
            require(heroes.Length == positions.Length * 2, "Expected two complete lineups.");
            void CheckPositions()
            {
                CheckMapBadges(map, page, require);
                for (int i = 0; i < heroes.Length; i++)
                {
                    var hero = heroes[i];
                    var label = hero.Find("img_position").GetComponent<Image>();
                    require(label.sprite.name == positions[i % positions.Length] && !label.raycastTarget &&
                        label.enabled == hero.GetComponent<Image>().enabled && label.enabled == hero.Find("HPBar").gameObject.activeSelf,
                        $"Wrong role or visibility at {page}, slot {i}.");
                    var bar = hero.Find("HPBar/hp").GetComponent<Image>();
                    require(bar.sprite != null && !bar.raycastTarget && (i < positions.Length
                        ? bar.color.b > .88f && bar.color.r < .09f
                        : bar.color.r > .92f && bar.color.g < .31f && bar.color.b == 0f),
                        $"Missing team health color at {page}, slot {i}.");
                    if (!label.enabled) continue;
                    float top = Mathf.LerpUnclamped(hero.anchorMin.y, hero.anchorMax.y, label.rectTransform.anchorMax.y);
                    require(top <= 1.0001f && hero.anchorMin.x >= -.0001f && hero.anchorMax.x <= 1.0001f,
                        $"A role badge would leave the map at {page}, slot {i}.");
                }
            }
            CheckPositions();
            Vector2 Center(RectTransform icon) => (icon.anchorMin + icon.anchorMax) * .5f;
            void Follow()
            {
                require(!selected.gameObject.activeSelf || heroes.Any(icon =>
                    icon.anchorMin == selected.anchorMin && icon.anchorMax == selected.anchorMax),
                    "The focus ring must stay on a hero between ticks.");
            }

            // Measure the rendered anchors without calling the interpolation helper.
            // A tick-only teleport cannot produce two positions at the same scoreboard time.
            bool playersMoved = false, wavesMoved = false;
            float end = Time.realtimeSinceStartup + 12;
            while (Time.realtimeSinceStartup < end && !(playersMoved && wavesMoved))
            {
                string before = time.text;
                var units = heroes.Concat(waves.Cast<RectTransform>().Where(t => t.gameObject.activeSelf)).ToArray();
                var at = units.Select(Center).ToArray();
                yield return null;
                if (before != time.text) continue;
                Follow();
                for (int i = 0; i < units.Length; i++)
                {
                    if ((Center(units[i]) - at[i]).sqrMagnitude < 1e-10f) continue;
                    if (i < heroes.Length) playersMoved = true;
                    else wavesMoved = true;
                }
            }
            require(playersMoved && wavesMoved, $"Missing map motion in {page}: heroes {playersMoved}, waves {wavesMoved}.");
            press("Btn_Play");
            yield return null;
            string paused = time.text;
            var markers = heroes.Concat(waves.Cast<RectTransform>()).ToArray();
            var frozen = markers.Select(Center).ToArray();
            CheckPositions();
            foreach (var step in capture(page)) yield return step;
            yield return new WaitForSecondsRealtime(.25f);
            require(time.text == paused && markers.Select(Center).SequenceEqual(frozen),
                "Pausing must hold the displayed hero and creep positions.");
            Follow();
            press("Btn_Play");
            yield return null;
        }

        private static IEnumerable InspectLaneTrade(Transform hud, Scrollbar bar, int ticks, Action<string> press,
            Func<string, IEnumerable> capture, Action<bool, string> require)
        {
            var map = hud.Find("Map Area/Battlefield");
            var rings = map.Find("Lane Trades").GetComponentsInChildren<Image>(true);
            require(rings.Length == 10 && rings.All(r => !r.enabled && !r.raycastTarget),
                "A fresh replay has no active lane trade.");
            int tick = 1, index = -1;
            for (; tick < ticks; tick++)
            {
                bar.value = tick / (float)ticks;
                index = Array.FindIndex(rings, r => r.enabled);
                if (index >= 0) break;
                if (tick % 24 == 0) yield return null;
            }
            require(index >= 0, "Expected a close-range trade in this cup match.");
            var ring = rings[index];
            var icon = (RectTransform)map.Find("Heroes").GetChild(index);
            bool Aligned() => ((icon.anchorMin + icon.anchorMax) -
                (ring.rectTransform.anchorMin + ring.rectTransform.anchorMax)).sqrMagnitude < 1e-9f;
            require(Aligned() && icon.GetComponent<Image>().enabled && ring.sprite.name == "cirle" &&
                ring.color == Color.red, "Show the original red trade ring on the living attacker after seeking.");
            CheckMapBadges(map, "ReplayTrade", require);
            foreach (var step in capture("ReplayTrade")) yield return step;
            press("Btn_Play");
            float until = Time.realtimeSinceStartup + 2;
            while (ring.enabled && ring.color.a > .84f && Time.realtimeSinceStartup < until) yield return null;
            press("Btn_Play");
            float held = ring.color.a;
            require(ring.enabled && held < .85f && Aligned(), "The red ring must follow the attacker and pulse.");
            yield return new WaitForSecondsRealtime(.2f);
            require(ring.enabled && ring.color.a == held && Aligned(), "Pause must hold the trade effect.");
            for (tick++; tick < ticks && ring.enabled; tick++)
            {
                bar.value = tick / (float)ticks;
                if (tick % 24 == 0) yield return null;
            }
            require(!ring.enabled, "An ended trade must lose its marker.");
            bar.value = 0f;
            require(rings.All(r => !r.enabled), "Rewind must clear all trade markers.");
        }

        private static IEnumerable InspectMobaRecall(Transform hud, Scrollbar bar, int ticks, Action<string> press,
            Func<string, IEnumerable> capture, Action<bool, string> require)
        {
            var map = hud.Find("Map Area/Battlefield");
            var rings = map.Find("Recall Rings").GetComponentsInChildren<Image>(true);
            Vector2 Center(RectTransform icon) => (icon.anchorMin + icon.anchorMax) * .5f;
            require(rings.Length == 10 && rings.All(r => !r.enabled && !r.raycastTarget),
                "A fresh replay has no active recall or pointer targets.");
            int index = -1, start = 0;
            for (int tick = 1; tick < ticks - 2; tick++)
            {
                bar.value = tick / (float)ticks;
                index = Array.FindIndex(rings, ring => ring.enabled);
                if (index >= 0)
                {
                    start = tick;
                    break;
                }
                if (tick % 24 == 0) yield return null;
            }
            require(index >= 0, "Expected a recall in this cup match.");
            var ring = rings[index];
            var icon = (RectTransform)map.Find("Heroes").GetChild(index);
            require(ring.sprite.name == "moba_backbase7" && Center(icon) == Center(ring.rectTransform),
                "Seeking into a recall shows its largest ring at the actual champion.");
            bar.value = (start - 1) / (float)ticks;
            require(!ring.enabled, "Rewind before the channel clears its ring.");
            press("Btn_Play");
            float end = Time.realtimeSinceStartup + 4f;
            bool grew = false;
            while (Time.realtimeSinceStartup < end)
            {
                yield return null;
                if (!ring.enabled) continue;
                require(Center(icon) == Center(ring.rectTransform), "Keep the recall centered.");
                if (ring.sprite.name != "moba_backbase1") grew = true;
                if (ring.sprite.name == "moba_backbase7") break;
            }
            require(grew && ring.enabled && ring.sprite.name == "moba_backbase7",
                "Animate the original recall before returning to the fountain.");
            press("Btn_Play");
            foreach (var step in capture("ReplayRecall")) yield return step;
            require(ring.enabled && ring.sprite.name == "moba_backbase7", "Pause holds the current recall frame.");
            press("Btn_Play");
            end = Time.realtimeSinceStartup + 3f;
            while (ring.enabled && Time.realtimeSinceStartup < end) yield return null;
            press("Btn_Play");
            yield return null;
            require(!ring.enabled && icon.GetComponent<Image>().enabled &&
                Vector2.Distance(Center(icon), index < 5 ? Vector2.zero : Vector2.one) < .17f,
                "Backbase resets the hero at its fountain without a cross-map glide.");
            require(icon.Find("img_position").GetComponent<Image>().enabled &&
                icon.anchorMin.x > 0f && icon.anchorMax.x < 1f && icon.anchorMax.y < 1f,
                "A returned champion must retain its role at the visible fountain.");
            CheckMapBadges(map, "ReplayFountain", require);
            foreach (var step in capture("ReplayFountain")) yield return step;
            bar.value = 0f;
            require(rings.All(r => !r.enabled), "A second rewind must clear every ring.");
        }

        private IEnumerable InspectSpectatorHints(Transform hud, string prefix, Func<string, IEnumerable> capture,
            Action<bool, string> require)
        {
            var ability = hud.Find("Spectator Ability");
            var hero = ability.Find("HeroAbility/Image");
            var hint = hud.Find("Spectator Ability Hint");
            var description = hint.Find("content/content").GetComponent<Text>();
            var names = LegacyTitleGameSettings.English
                ? new[] { "Solo Kill", "Teamfight", "Farm", "Awareness", "Judgement" }
                : new[] { "单杀", "团战", "发育", "意识", "判断" };
            var keywords = LegacyTitleGameSettings.English
                ? new[] { "duels", "teamfights", "gold", "retreating", "supports" }
                : new[] { "一对一", "团战", "金币", "撤退", "辅助" };
            foreach (string side in new[] { "Red", "" })
            {
                ClickStandalone(hud.Find("PlayerInfo" + side).GetComponent<Button>());
                yield return null;
                var team = prefix + (side == "" ? "Blue" : side);
                for (int i = 0; i < names.Length; ++i)
                {
                    var title = ability.Find($"attribute/ability/txt_abilityName{i + 1}").GetComponent<Text>();
                    var value = title.transform.Find($"txt_ability{i + 1}").GetComponent<Text>();
                    var pointer = DraftPointerAt(title.transform);
                    var shot = team + "Ability" + (i + 1);
                    require(title.text == names[i] && pointer.pointerCurrentRaycast.gameObject == title.gameObject &&
                        !value.raycastTarget && title.cachedTextGenerator.characterCountVisible >= title.text.Length,
                        $"{shot} must show the complete title and receive hover.");
                    ExecuteEvents.Execute(title.gameObject, pointer, ExecuteEvents.pointerEnterHandler);
                    if (side == "Red" ? i == 4 : i == 0)
                        foreach (var step in capture(shot)) yield return step;
                    require(hint.gameObject.activeInHierarchy && description.text.Contains(keywords[i]) &&
                        description.preferredHeight <= description.rectTransform.rect.height + 1 &&
                        hint.GetComponentsInChildren<Graphic>().All(g => !g.raycastTarget),
                        $"{shot} should explain only the selected attribute and pass clicks through.");
                    if (side == "" && i == names.Length - 1)
                        break; // Leave the last hint open while clicking through to hero stats.
                    ExecuteEvents.Execute(title.gameObject, pointer, ExecuteEvents.pointerExitHandler);
                    require(!hint.gameObject.activeSelf, $"{shot} must close on pointer exit.");
                }
            }
            var board = Resources.Load<LegacyOpeningMobaDraftBoard>("UI/Club/moba_active_draft");
            ClickStandalone(ability.Find("ToggleGroup/hero").GetComponent<Toggle>());
            yield return null;
            require(!hint.gameObject.activeSelf && hero.gameObject.activeSelf, "Hero stats dismiss the player hint.");
            foreach (string side in new[] { "Red", "" })
            {
                ClickStandalone(hud.Find("PlayerInfo" + side).GetComponent<Button>());
                yield return null;
                var shown = DisplayedChampion(hero, board);
                for (int i = 0; i < shown.RoleRatings.Length; ++i)
                {
                    var tag = hero.Find(i == 0 ? "Type1" : $"Type1 ({i})");
                    var label = prefix + (side == "" ? "Blue" : side) + "Role" + i;
                    foreach (var step in CheckHeroHint(tag, label, shown.RoleRatings[i], capture, require)) yield return step;
                }
            }
            ClickStandalone(ability.Find("ToggleGroup/player").GetComponent<Toggle>());
            yield return null;
            require(!hero.gameObject.activeSelf, "Switch back to player attributes after hero inspection.");
        }

        private static void CheckMobaKillLabels(Action<bool, string> require)
        {
            var first = new KillSequence(default, 100, 0, true);
            var second = new KillSequence(first, 110, 0, false);
            var third = new KillSequence(second, 110, 0, false);
            var later = new KillSequence(third, 121, 0, false);
            var respawn = new KillSequence(later, 122, 1, false);
            require(LegacyOpeningMobaSpectatorView.KillLabels(second).Multi == LegacyTitleGameSettings.Localize("双杀", "Double Kill") &&
                LegacyOpeningMobaSpectatorView.KillLabels(third) == (LegacyTitleGameSettings.Localize("三杀", "Triple Kill"),
                    LegacyTitleGameSettings.Localize("大杀特杀", "Killing Spree")),
                "Include the tenth tick and count two kills at the same tick in order.");
            require(later.Multi == 1 && later.Streak == 4 && respawn.Multi == 2 && respawn.Streak == 1,
                "A gap over ten ticks resets the multi-kill. Respawning resets the streak independently.");
        }

        private static TMPro.TMP_Text MobaMatchLog(Transform hud) =>
            hud.Find("GameLogger/Scroll View").GetComponent<ScrollRect>().content.Find("TextMeshPro Text").GetComponent<TMPro.TMP_Text>();

        private static Text[] MobaKillTips(Transform hud) => hud.GetComponentsInChildren<Text>()
            .Where(t => t.name == "txt_tip" && t.transform.parent.name == "tip").ToArray();

        private IEnumerable InspectReceiptTeams(Transform receipt, LegacyOpeningLeague.PlayerFixture fixture,
            Action<string> press, Func<string, Button> button, Func<string, IEnumerable> capture, Action<bool, string> require)
        {
            var mailbox = receipt.GetComponentInParent<LegacyOpeningMailbox>();
            var items = receipt.Find("GameResult/Mask0/Items");
            var rows = items.Cast<Transform>().Where(row => row.gameObject.activeInHierarchy).ToArray();
            int unread = league.UnreadMailCount;
            long balance = league.Balance;
            int credit = league.MatchMail.EarnedCredit;
            foreach (var (row, side, id) in new[] { (rows[0], 1, fixture.Team1Id), (rows[^1], 2, fixture.Team2Id) })
            {
                var label = row.Find($"GameObject/clubicon{side}/name").GetComponent<Text>();
                var scroll = label.GetComponentInParent<ScrollRect>();
                ScrollTo(label.rectTransform);
                yield return null;
                float y = scroll.verticalNormalizedPosition;
                foreach (var step in InspectClubLink(label, id, press, button, capture, require,
                    side == 1 ? "ReceiptOwnClub" : "ReceiptRivalClub", mailbox)) yield return step;
                require(Mathf.Abs(scroll.verticalNormalizedPosition - y) < .01f && label.GetComponent<Button>().IsInteractable() &&
                    league.UnreadMailCount == unread && league.Balance == balance && league.MatchMail.EarnedCredit == credit,
                    "Return to the same receipt without settling or changing the result.");
            }
            foreach (var step in capture("ReceiptClubsBack")) yield return step;
        }

        private static void CheckMatchReceiptActions(Transform receipt, Action<bool, string> require)
        {
            foreach (var action in receipt.Find("GameResult/Mask0").GetComponentsInChildren<Button>())
            {
                if (action.name is not ("GameStat" or "GameVideo")) continue;
                var text = action.transform.Find("Text").GetComponent<Text>();
                require(text.cachedTextGenerator.lineCount == 1 &&
                    text.cachedTextGenerator.characterCountVisible >= text.text.Length,
                    "The result letter must show the complete link: " + text.text);
            }
        }

        private IEnumerable InspectReceiptPlayers(Transform receipt, Action<string> press,
            Func<string, Button> button, Func<string, IEnumerable> capture, Action<bool, string> require,
            params (Transform Label, int Id, string Page)[] rows)
        {
            var scroll = receipt.GetComponentInParent<ScrollRect>();
            foreach (var (label, id, page) in rows)
            {
                ScrollTo((RectTransform)label);
                yield return null;
                float offset = scroll.verticalNormalizedPosition;
                ClickStandalone(label.GetComponent<Button>());
                yield return null;
                var member = league.AllPlayerMembers.Single(m => m.Id == id);
                require(receipt.gameObject.activeInHierarchy && button("Close Letter Sidebar") != null &&
                    home.GetComponentsInChildren<Text>().Single(t => t.name == "Letter Member Name").text ==
                        LegacyOpeningCommunicationView.MemberName(member) &&
                    Mathf.Abs(scroll.verticalNormalizedPosition - offset) < .005f,
                    "Open the recorded participant in place: " + page);
                foreach (var step in capture(page)) yield return step;
            }
            float beforeClose = scroll.verticalNormalizedPosition;
            press("Close Letter Sidebar");
            yield return null;
            require(receipt.gameObject.activeInHierarchy && button("Close Letter Sidebar") == null &&
                Mathf.Abs(scroll.verticalNormalizedPosition - beforeClose) < .005f, "Return to the same receipt row.");
            foreach (var step in capture("ProfileBack")) yield return step;
        }

        private IEnumerable InspectMobaReceipt(LegacyOpeningLeague.PlayerFixture fixture, Action<string> press,
            Func<string, Button> button, Func<string, IEnumerable> capture, Action<bool, string> require)
        {
            LegacyOpeningMatchMail.Notice Letter(LegacyOpeningLeague state) => state.MatchMail.Visible(home.CurrentDate)
                .Single(mail => mail.type == LegacyOpeningSettings.EmailType.MatchResult && mail.matchId == fixture.MatchId &&
                    mail.seasonId == fixture.SeasonId && mail.fixtureTicks == fixture.Date.Ticks);
            var mail = Letter(league);
            var games = league.GetMobaGames(fixture);
            require(games.Count == 5 && mail.Pending && mail.finance.credit == 5 &&
                games[^1].MatchMorale.Length >= 5, "The fifth game issues one complete match mail.");
            long balance = league.Balance;
            int credit = league.MatchMail.EarnedCredit;
            if (button("Close Mailbox") == null)
            {
                var nav = home.GetComponentsInChildren<LegacyOpeningHomeNav>().Single(n => n.name == "email");
                ClickStandalone(nav.GetComponentInChildren<Button>());
                yield return null;
            }
            var group = home.GetComponentsInChildren<LegacyOpeningMailGroup>(true).Single(item =>
                item.name == "Match Result Mail Row" && item.Row != null && item.Row.gameObject.activeInHierarchy);
            ScrollTo(group.Row);
            yield return null;
            ClickStandalone(group.Row.GetComponent<Button>());
            yield return null;
            var receipt = home.GetComponentsInChildren<Transform>().Single(t => t.name == "Content_GameEndResult");
            var scroll = receipt.GetComponentInParent<ScrollRect>();
            foreach (var frame in capture("Receipt")) yield return frame;
            var body = receipt.Find("GameResult/Mask0");
            require(body.GetComponentsInChildren<Button>().Count(b => b.name == "GameStat") == 5,
                "The letter should keep five map links.");
            CheckMatchReceiptActions(receipt, require);
            foreach (var step in InspectReceiptTeams(receipt, fixture, press, button, capture, require)) yield return step;
            require(mail.Pending, "Viewing both teams must not claim the five-game receipt.");
            var lastGame = body.GetComponentsInChildren<Button>().Last(b => b.name == "GameStat");
            ClickStandalone(lastGame);
            yield return null;
            require(button("Close MOBA Result") != null && mail.Pending, "Open the archived fifth map.");
            press("Close MOBA Result");
            yield return null;
            require(receipt.gameObject.activeInHierarchy && mail.Pending && league.Balance == balance,
                "Return to the same letter without settling.");
            ClickStandalone(receipt.Find("GameResult/title0/Button").GetComponent<Button>());
            yield return null;
            require(!body.gameObject.activeSelf, "Collapse the match reports independently.");
            foreach (var frame in capture("Growth")) yield return frame;
            foreach (var change in games[^1].Development)
            {
                var all = games.SelectMany(game => game.Development).Where(d => d.MemberId == change.MemberId).ToArray();
                var xp = receipt.Find("Exp/Mask0/Match XP " + change.MemberId);
                var stamina = receipt.Find("Endurance/Mask0/Match Stamina " + change.MemberId);
                require(xp.Find("tip").GetComponent<Text>().text ==
                    FormattableString.Invariant($"{all[0].ExperienceBefore:0.##} → {change.ExperienceAfter:0.##}") &&
                    stamina.Find("Change").GetComponent<Text>().text == $"{all[0].EnduranceBefore} → {change.EnduranceAfter}",
                    "Use the first and last recorded values across the series.");
            }
            scroll.StopMovement();
            scroll.verticalNormalizedPosition = .57f;
            foreach (var frame in capture("Knowledge")) yield return frame;
            var rewards = receipt.Find("SkillItem/Mask0").GetComponentsInChildren<Transform>()
                .Where(t => t.name.StartsWith("Match Knowledge Gain ", StringComparison.Ordinal)).ToArray();
            int recorded = games.Count(g => g.Development.Any(d => d.ExperienceLimit > 0));
            string caption = receipt.Find("SkillItem/title0/Text").GetComponent<Text>().text;
            require(recorded == games.Count || caption.Contains(LegacyTitleGameSettings.Localize(
                $"{recorded}/{games.Count} 局", $"{recorded} of {games.Count} games")), "Mark incomplete older recordings.");
            require(rewards.Length > 0 && rewards.All(t => t.Find("Hero").GetComponent<Image>().sprite != null) &&
                rewards.Sum(t => int.Parse(t.Find("Number").GetComponent<Text>().text)) ==
                games.SelectMany(g => g.Development).Sum(d => d.HeroGain + d.RoleGain),
                "Use actual capped hero and class knowledge awards.");
            scroll.verticalNormalizedPosition = .31f;
            foreach (var frame in capture("ReceiptMorale")) yield return frame;
            int used = games[^1].Development.First().MemberId;
            var fan = mail.followers.First(x => x.memberId != used);
            var name = receipt.Find("FansChange/Mask2").GetComponentsInChildren<Text>()
                .Single(t => t.text == fan.name && t.TryGetComponent<Button>(out _));
            foreach (var frame in InspectReceiptPlayers(receipt, press, button, capture, require,
                (receipt.Find($"SkillItem/Mask0/Match Knowledge {used}/name"), used, "HeroPlayer"),
                (name.transform, fan.memberId, "FanPlayer"))) yield return frame;
            require(!body.gameObject.activeSelf && mail.Pending && league.Balance == balance,
                "Looking up players should not unfold the reports or settle the letter.");
            scroll.verticalNormalizedPosition = 0;
            foreach (var frame in capture("Amount")) yield return frame;
            var toggle = receipt.Find("Credit/title1/Button").GetComponent<Button>();
            ClickStandalone(toggle);
            yield return null;
            require(!receipt.Find("Credit/Content").gameObject.activeSelf && mail.Pending && league.Balance == balance,
                "Reading the breakdown never settles it.");
            ClickStandalone(toggle);
            yield return null;
            press("Confirm Match Result Mail");
            yield return null;
            foreach (var frame in capture("Paid")) yield return frame;
            var restored = recoverySave.Load().Restore().League;
            var saved = Letter(restored);
            require(!mail.Pending && !saved.Pending && !restored.MatchMail.TryAcknowledgeOn(saved, home.CurrentDate) &&
                restored.MatchMail.EarnedCredit == credit + 5 && restored.Balance == balance + mail.finance.Net &&
                restored.GetMobaGames(restored.MatchMail.FindFixture(saved)).SelectMany(g => g.Development)
                    .Sum(d => d.HeroGain + d.RoleGain) == games.SelectMany(g => g.Development).Sum(d => d.HeroGain + d.RoleGain),
                "The five-game receipt, growth and amount persist once.");
            foreach (var step in InspectFormerParticipants(restored, saved, press, button, capture, require))
                yield return step;
            Debug.Log($"MOBA result mail settled once: 5 games, {rewards.Length} knowledge rewards, net {mail.finance.Net}.");
        }

        private static void PrepareTreatedReserve(string sample, string path, Action<bool, string> require)
        {
            // The Youth Cup predates a normal clinic build. Only the disposable copy starts with
            // a paid, unhealed case. InjuryLineup exercises TryTreat with a preinstalled clinic.
            var (club, day) = JsonUtility.FromJson<LegacyOpeningSave.Checkpoint>(File.ReadAllText(sample)).Restore();
            var reserve = club.Reserves.Single();
            club.TeamRelations.GrantCupMorale(reserve.Id, -4f - club.TeamRelations.GetMorale(reserve.Id));
            club.Injuries.AdvanceTo(day);
            var injury = new LegacyOpeningInjuries.PlayerState(reserve.Id)
            {
                mental = 20f, channel = LegacyOpeningInjuries.InjuryChannel.Mental, injuryId = 1, treatedTicks = day.Date.Ticks
            };
            var paid = new LegacyOpeningInjuries.Treatment(reserve.Id, day.Date, injury.channel, injury.injuryId,
                club.PlayerTreatmentFee(reserve, day), "治疗 " + reserve.Draft.PlayerIdentity.Nickname);
            require(club.TrySpend(paid.cost, paid.Day, LegacyOpeningFinanceLedger.Kind.Treatment, paid.title),
                "The controlled reserve treatment must be funded.");
            var copy = club.CaptureCheckpoint(day);
            copy.injuries.players = copy.injuries.players.Where(p => p.memberId != reserve.Id).Append(injury).ToArray();
            copy.injuries.treatments = copy.injuries.treatments.Append(paid).ToArray();
            File.WriteAllText(path, JsonUtility.ToJson(copy));
        }

        private IEnumerator InspectMobaSeries(string phase, Action<string> press, Func<string, Button> button,
            Func<string, string> snapshot, Action<bool, string> require)
        {
            string sample = Path.Combine(Application.dataPath, "..", "Samples", phase + ".json");
            string path = Path.Combine(Application.persistentDataPath, "legacy-opening." +
                Guid.NewGuid().ToString("N") + ".json");
            bool rotate = phase == "MobaBenchNext";
            // Install the save before the title reads its initial list of continuations.
            if (rotate) PrepareTreatedReserve(sample, path, require);
            else File.Copy(sample, path);
            File.SetLastWriteTimeUtc(path, DateTime.UtcNow);
            if (phase == "MobaCup")
            {
                while (button("Enter Career Game") == null) yield return null;
                foreach (var step in InspectMobaPregameRenewal(press, button, Capture, require)) yield return step;
            }
            while (button("Enter Career Game") == null) yield return null;
            yield return null;
            press("Enter Career Game");
            yield return null;
            press("Open Career Manager Mode");
            yield return null;
            press("Continue Latest Career");
            yield return null;
            while (loadingProfile) yield return null;
            require(home != null && league != null && save != null && save.FileName == Path.GetFileName(path),
                "The MOBA series did not load through the title.");
            if (button("Close Mailbox") != null)
                press("Close Mailbox");
            yield return null;
            var fixture = league.GetDuePlayerFixture(home.CurrentDate, _ => false);
            int bestOf = phase == "MobaSponsorStart" ? 1 : phase.StartsWith("MobaWorld", StringComparison.Ordinal) ? 5 : 3;
            int previous = phase is "MobaWorldDecider" or "MobaWorldNews" ? 4 :
                phase == "MobaCupReports" || phase.EndsWith("Next", StringComparison.Ordinal) ? 1 : 0;
            require(fixture != null && fixture.BestOf == bestOf && league.GetMobaGames(fixture).Count == previous &&
                league.GetMobaResult(fixture) == null, "Resume the correct incomplete series.");
            if (phase == "MobaWorldDecider")
            {
                const LegacyOpeningSettings.EmailType type = LegacyOpeningSettings.EmailType.MatchResult;
                league.Settings.SetEmailEnabled(type, true);
                league.Settings.SetEmailAutoConfirmed(type, false);
            }
            if (phase == "MobaBattle")
            {
                // The isolated series must take the same edited names into orders, combat and replays.
                Rename(null);
                Rename(fixture.Team1Id == league.PlayerTeam.Id ? fixture.Team2Id : fixture.Team1Id);
                void Rename(int? rival)
                {
                    var members = league.EditableRoster(rival, null).ToArray();
                    var edits = members.Select((member, i) =>
                    {
                        var old = member.Draft.PlayerIdentity;
                        string prefix = rival.HasValue ? "B" : "A";
                        string name = prefix + (i + 1) + LegacyTitleGameSettings.Localize("海岸职业竞技俱乐部训练队长", "NorthWindTrainingCaptain");
                        return new LegacyOpeningLeague.PlayerEdit(name, old.FirstName, old.LastName, old.Nation, old.CustomFigure);
                    }).ToArray();
                    require(league.ApplyCurrentPlayerEdits(members, edits, out _, rival) == LegacyOpeningLeague.PlayerEditRejection.None,
                        "Apply the long player names before the series.");
                }
            }
            IEnumerable Capture(string scene)
            {
                yield return null;
                Canvas.ForceUpdateCanvases();
                foreach (var step in WaitForScreen(snapshot(phase + scene))) yield return step;
            }
            if (phase == "MobaWorldNews")
            {
                foreach (var step in InspectWorldNews(fixture, press, button, Capture, require)) yield return step;
                yield break;
            }
            if (phase is "MobaStatsResume" or "MobaGoldResume" or "MobaOrdersResume")
            {
                foreach (var step in InspectRestoredCharts(phase, button, Capture, require)) yield return step;
                yield break;
            }
            if (phase == "MobaTacticResumeNext")
            {
                foreach (var step in InspectPreparationSave(true, press, Capture, require)) yield return step;
                yield break;
            }
            if (phase == "MobaCup")
            {
                foreach (var step in EnterCalendarCup(fixture, press, button, Capture, require)) yield return step;
            }
            else if (button("Btn_StartMatch") == null)
                ClickStandalone(home.CheckContinueButton);
            yield return null;
            float limit = Time.realtimeSinceStartup + 15;
            while (button("Btn_StartMatch") == null && Time.realtimeSinceStartup < limit) yield return null;
            foreach (var step in Capture("Pregame")) yield return step;
            require(button("Btn_StartMatch")?.IsInteractable() == true, "Open the live pregame via Continue.");
            void SingleLine(Text label)
            {
                var layout = label.cachedTextGenerator;
                require(layout.lineCount == 1 && layout.characterCountVisible >= label.text.Length,
                    $"Clipped match caption {label.text} ({layout.lineCount} lines, {layout.characterCountVisible} visible).");
            }
            var pregame = home.GetComponentInChildren<LegacyOpeningMobaOverview>();
            SingleLine(pregame.transform.Find("UICenter/Title/Text").GetComponent<Text>());
            if (phase == "MobaCupReports")
            {
                foreach (var step in InspectPregameCupReport(fixture, press, button, Capture, require)) yield return step;
                press("1 (0)");
                foreach (var step in InspectMobaMeeting(fixture, league.GetLatestMobaGame(fixture),
                    press, button, Capture, require)) yield return step;
                yield break;
            }
            if (phase is "MobaSponsorStart" or "MobaSponsorNext")
            {
                foreach (var step in InspectCupPreparation(pregame, fixture, press, button, Capture, require)) yield return step;
                if (phase == "MobaSponsorStart") yield break;
            }
            if (fixture.IsWorldCup)
            {
                press("BtnDetail");
                foreach (var step in Capture("Cup")) yield return step;
                press("Cup Schedule Tab");
                foreach (var step in Capture("Tree")) yield return step;
                var tree = button("Close Club Cup").transform.parent.Find("Schedule/KnockOut");
                var pair = tree.GetComponentsInChildren<RectTransform>()
                    .Single(row => row.name.StartsWith("Cup Pair ", StringComparison.Ordinal) &&
                        (row.Find("Team1/IsPlayer").gameObject.activeInHierarchy ||
                         row.Find("Team2/IsPlayer").gameObject.activeInHierarchy));
                bool first = pair.Find("Team1/IsPlayer").gameObject.activeInHierarchy;
                var (ours, theirs) = league.GetMobaSeriesScore(fixture);
                require(pair.Find("Team1/Score").GetComponent<Text>().text == (first ? ours : theirs).ToString() &&
                    pair.Find("Team2/Score").GetComponent<Text>().text == (first ? theirs : ours).ToString(),
                    "Semifinal scores must follow the draw, including a partial series.");
                press("Close Club Cup");
                yield return null;
                require(button("Btn_StartMatch")?.IsInteractable() == true && league.GetMobaGames(fixture).Count == previous,
                    "Return to the same pregame without advancing.");
            }
            press("Btn_StartMatch");
            foreach (var step in Capture("Tactics")) yield return step;
            var tactics = home.GetComponentInChildren<LegacyOpeningMobaTacticsPanel>();
            int formerStarter = league.PlayerTeam.Members[0].Id;
            int newStarter = formerStarter;
            LegacyOpeningMobaMatchInput.Starter expectedReserve = null;
            bool InTreatment() => league.Injuries.GetHealth(newStarter).Treated &&
                league.Injuries.QuoteTreatment(newStarter, fixture.Date) == null &&
                league.Injuries.TreatmentHistory.Count(t => t.memberId == newStarter) == 1;
            if (rotate)
            {
                var before = league.Balance;
                newStarter = league.Reserves.Single().Id;
                require(InTreatment() && Mathf.Approximately(league.TeamRelations.GetMorale(newStarter), -4f),
                    "Load the low-morale reserve with a single paid course of treatment.");
                var member = league.PlayerTeam.Members[1];
                var priorScore = league.GetMobaSeriesScore(fixture);
                var second = tactics.GetComponentsInChildren<LegacyOpeningMobaTacticsRow>()[1].transform.Find("person");
                var mood = second.Find("Emotion").GetComponent<Button>();
                var morale = second.Find("Morale");
                foreach (var icon in new[] { mood.transform, morale })
                {
                    Canvas.ForceUpdateCanvases();
                    bool emotion = icon == mood.transform;
                    var cursor = new PointerEventData(EventSystem.current)
                    {
                        position = RectTransformUtility.WorldToScreenPoint(icon.GetComponentInParent<Canvas>().worldCamera, icon.position)
                    };
                    var hits = new System.Collections.Generic.List<RaycastResult>();
                    EventSystem.current.RaycastAll(cursor, hits);
                    require(hits.Count > 0 && hits[0].gameObject.transform.IsChildOf(icon),
                        "Tactics must allow pointer entry on " + icon.name);
                    ExecuteEvents.Execute(icon.gameObject, cursor, ExecuteEvents.pointerEnterHandler);
                    foreach (var step in Capture(emotion ? "TacticMood" : "TacticMorale")) yield return step;
                    var popup = home.transform.Find(emotion ? "Team Mood Hint" : "Team Morale Hint");
                    require(popup != null && popup.gameObject.activeInHierarchy &&
                        popup.GetComponentsInChildren<Graphic>().All(g => !g.raycastTarget) &&
                        (emotion ? popup.Find("Title/Image").GetComponent<Image>().sprite == mood.image.sprite :
                        popup.Find("Self/CurrentMoraleValue/Value").GetComponent<Text>().text ==
                            league.TeamRelations.GetMorale(member.Id).ToString("0.0", System.Globalization.CultureInfo.InvariantCulture)),
                        "Use the selected starter's actual mood and morale.");
                    ExecuteEvents.Execute(icon.gameObject, cursor, ExecuteEvents.pointerExitHandler);
                    require(!popup.gameObject.activeSelf, "Dismiss the tactics hint on exit.");
                }
                ClickStandalone(mood);
                foreach (var step in Capture("TacticRelation")) yield return step;
                require(button("Team Relation Member 1")?.transform.Find("Relation Portrait/select").gameObject.activeInHierarchy == true,
                    "Open team relations on the selected starter.");
                var behind = tactics.GetComponentInParent<LegacyOpeningMobaOverview>().GetComponent<CanvasGroup>();
                require(behind.alpha == 0 && !behind.blocksRaycasts && !behind.interactable &&
                    button("Btn_StartMatch")?.IsInteractable() != true, "Hide and block the covered pregame.");
                press("Close Team Relations");
                foreach (var step in Capture("TacticReturn")) yield return step;
                require(behind.alpha == 1 && behind.blocksRaycasts && behind.interactable &&
                    button("Btn_StartMatch")?.IsInteractable() == true, "Restore the previous pregame controls.");
                require(tactics.isActiveAndEnabled && league.PlayerTeam.Members[1].Id == member.Id &&
                    league.Balance == before && league.GetMobaResult(fixture) == null &&
                    league.GetMobaSeriesScore(fixture) == priorScore,
                    "Return to tactics without changing the previous game, lineup or balance.");
                foreach (var step in InspectBenchPool(tactics, Capture, require, SingleLine))
                    yield return step;
                var row = tactics.GetComponentsInChildren<LegacyOpeningMobaTacticsRow>().First();
                var firstGame = league.GetMobaGames(fixture).Single();
                var firstIds = firstGame.Statistics.Player.Select(p => p.MemberId).ToArray();
                var originalOrder = league.AllPlayerMembers.Select(p => p.Id).ToArray();
                var originalPicks = league.PlayerTeam.MobaTactics.GetPickPreferences(0).ToArray();
                ClickStandalone(row.Change);
                yield return null;
                var substitute = tactics.GetComponentsInChildren<Button>().Single(b =>
                    b.GetComponentsInChildren<Text>().Any(text => text.text.StartsWith("Bench · ", StringComparison.Ordinal) ||
                        text.text.StartsWith("替补 · ", StringComparison.Ordinal)));
                var pointer = new UnityEngine.EventSystems.PointerEventData(UnityEngine.EventSystems.EventSystem.current);
                UnityEngine.EventSystems.ExecuteEvents.Execute(substitute.gameObject, pointer,
                    UnityEngine.EventSystems.ExecuteEvents.pointerEnterHandler);
                foreach (var step in Capture("Compare")) yield return step;
                require(tactics.transform.Find("MOBA Swap Comparison").gameObject.activeInHierarchy &&
                    league.PlayerTeam.Members[0].Id == formerStarter && league.Balance == before,
                    "Inspecting the replacement must not change the starter or the balance.");
                ClickStandalone(substitute);
                foreach (var step in Capture("Substitute")) yield return step;
                require(InTreatment() && league.Balance == before &&
                    league.PlayerTeam.Members[0].Id == newStarter && league.Reserves.Single().Id == formerStarter &&
                    league.GetMobaGames(fixture).Single().Statistics.Player[0].MemberId == formerStarter,
                    "Changing the second lineup must not overwrite the first game's top laner.");
                var frame = tactics.transform.Find("MOBA Lineup Profile");
                var menu = substitute.transform.parent;
                var preparation = pregame.CapturePreparation();
                var rotatedOrder = league.AllPlayerMembers.Select(p => p.Id).ToArray();
                var rotatedPicks = league.PlayerTeam.MobaTactics.GetPickPreferences(0).ToArray();
                int edits = 0;
                void CountChange() => edits++;
                tactics.Changed += CountChange;
                void CheckRotation(bool rotated, int expectedEdits)
                {
                    require(edits == expectedEdits && InTreatment() && league.Balance == before &&
                        Mathf.Approximately(league.TeamRelations.GetMorale(newStarter), -4f) &&
                        league.AllPlayerMembers.Select(p => p.Id).SequenceEqual(rotated ? rotatedOrder : originalOrder) &&
                        league.PlayerTeam.MobaTactics.GetPickPreferences(0).SequenceEqual(rotated ? rotatedPicks : originalPicks) &&
                        pregame.CapturePreparation().Equals(preparation) && league.GetMobaSeriesScore(fixture) == priorScore &&
                        league.GetMobaGames(fixture).Single() == firstGame && league.GetMobaResult(fixture) == null &&
                        firstGame.Statistics.Player.Select(p => p.MemberId).SequenceEqual(firstIds),
                        "Checking or rotating Top must preserve treatment, morale, funds, the first game and the draft step.");
                }
                ClickStandalone(frame.Find("Btn_Close").GetComponent<Button>());
                yield return null;
                ClickStandalone(row.Change);
                yield return null;
                ClickStandalone(menu.GetChild(0).GetComponent<Button>());
                foreach (var step in Capture("CurrentStarter")) yield return step;
                require(frame.gameObject.activeInHierarchy && menu.gameObject.activeInHierarchy &&
                    frame.Find("Title/Text").GetComponent<Text>().text == league.PlayerTeam.Members[0].Draft.PlayerIdentity.Nickname,
                    "Selecting the highlighted starter opens his card without consuming the list.");
                CheckRotation(true, 0);
                void LeaveFor(GameObject next)
                {
                    pointer.pointerCurrentRaycast = new RaycastResult { gameObject = next };
                    ExecuteEvents.Execute(menu.gameObject, pointer, ExecuteEvents.pointerExitHandler);
                }
                LeaveFor(substitute.gameObject);
                require(menu.gameObject.activeInHierarchy, "Moving between candidates must keep the list open.");
                LeaveFor(frame.gameObject);
                require(!menu.gameObject.activeSelf && frame.gameObject.activeInHierarchy,
                    "Moving to the profile must dismiss only the candidate list.");
                foreach (var step in OpenMobaProfileContract(frame, require)) yield return step;
                require(!pregame.TryCloseLineupLayer(), "The contract must block dismissal of the underlying profile.");
                press("Cancel Player Contract");
                yield return null;
                ClickStandalone(frame.Find("Profile Lineup Action").GetComponent<Button>());
                yield return null;
                HandleEscape();
                yield return null;
                require(!home.PauseOpen && !menu.gameObject.activeSelf && frame.gameObject.activeInHierarchy,
                    "Escape after contract review must first close only the list.");
                HandleEscape();
                yield return null;
                require(!home.PauseOpen && !frame.gameObject.activeSelf && row.Change.IsInteractable(),
                    "The next Escape must return from the profile to tactics.");
                CheckRotation(true, 0);
                foreach (bool rotated in new[] { false, true })
                {
                    ClickStandalone(row.Change);
                    yield return null;
                    ClickStandalone(substitute);
                    foreach (var step in Capture(rotated ? "RestoreTreated" : "UndoSubstitute")) yield return step;
                    CheckRotation(rotated, rotated ? 2 : 1);
                    ClickStandalone(frame.Find("Btn_Close").GetComponent<Button>());
                    yield return null;
                }
                tactics.Changed -= CountChange;
                ClickStandalone(tactics.transform.Find("Attitude/Button").GetComponent<Button>());
                foreach (var step in InspectPreparationSave(false, press, Capture, require)) yield return step;
            }
            SingleLine(tactics.GetComponentsInChildren<Text>().First(label => label.text is "射手和辅助" or "ADC & Support"));
            press("Btn_StartMatch");
            foreach (var step in Capture("Settings")) yield return step;
            if (rotate)
                foreach (var step in InspectPickPriority(Capture, require)) yield return step;
            press("Btn_StartMatch");
            foreach (var step in Capture("Draft")) yield return step;
            var board = home.GetComponentInChildren<LegacyOpeningMobaDraftBoard>();
            require(board != null && board.Fixture == fixture, "Expected the same competition and opponent.");
            if (phase == "MobaCup")
                foreach (var step in InspectManagerDraft(board, false, Capture, require)) yield return step;
            if (!board.IsComplete && previous > 0)
            {
                if (button("BtnHand")?.IsInteractable() == true)
                {
                    press("BtnHand");
                    yield return null;
                }
                float until = Time.realtimeSinceStartup + 12;
                Button Choice() => board.GetComponentsInChildren<LegacyOpeningMobaDraftHero>()
                    .SelectMany(item => item.GetComponentsInChildren<Button>())
                    .FirstOrDefault(b => b.IsInteractable() && b.name is "Pick" or "Ban");
                while (!board.IsComplete && Choice() == null && Time.realtimeSinceStartup < until) yield return null;
                require(Choice() != null, "Manual draft needs a selectable hero.");
                ClickStandalone(Choice());
                foreach (var step in Capture("Manual")) yield return step;
            }
            if (!board.IsComplete)
            {
                press("BtnPass");
                foreach (var step in Capture("Complete")) yield return step;
            }
            require(board.IsComplete && button("BtnPass")?.IsInteractable() == true, "The draft must be ready to play.");
            var swapTip = board.GetComponentsInChildren<Text>().Single(text => text.name == "tip");
            require(swapTip.cachedTextGenerator.lineCount == 1 &&
                swapTip.cachedTextGenerator.characterCountVisible >= swapTip.text.Length &&
                swapTip.preferredWidth <= swapTip.rectTransform.rect.width + 1f,
                "Keep the swap instructions between the bans and the first row of heroes: " + swapTip.text);
            if (phase == "MobaCup")
                foreach (var step in InspectManagerDraft(board, true, Capture, require)) yield return step;
            if (rotate)
            {
                var picks = league.PreparedMobaDraft.PlayerPicks;
                require(picks[0]?.MemberId == newStarter, "The substitute must draft in the outgoing starter's lane.");
                foreach (var step in InspectMoraleAdvice(board, 0, Capture, require)) yield return step;
                if (picks[0]?.SkillEffectId == 0)
                {
                    int skilled = Enumerable.Range(1, picks.Count - 1).First(i => picks[i]?.SkillEffectId > 0);
                    foreach (var step in InspectMoraleAdvice(board, skilled, Capture, require)) yield return step;
                }
                expectedReserve = league.PreparedMobaDraft.CreateMatchInput(1729).Player.Starters[0];
                var starter = expectedReserve;
                float position = string.Equals(starter.MainPosition, starter.Lane.ToString(), StringComparison.OrdinalIgnoreCase)
                    ? 1f : league.MobaMatchRules.PositionDebuff;
                require(InTreatment() && starter.MemberId == newStarter && starter.MoraleBonuses.Any(v => v < 0f) &&
                    starter.Abilities.SequenceEqual(starter.BaseAbilities.Select((value, index) =>
                        (value + starter.MoraleBonuses[index]) * position)),
                    "The treated starter keeps morale and lane modifiers without an extra injury penalty.");
            }
            if (phase == "MobaSkills")
                foreach (var step in InspectParkedResearch(press, button, Capture, require)) yield return step;
            press("BtnPass");
            foreach (var step in InspectManagerMatchLoading(fixture, false, Capture, require)) yield return step;
            limit = Time.realtimeSinceStartup + 40;
            while (button("Btn_Finish") == null && Time.realtimeSinceStartup < limit) yield return null;
            foreach (var step in Capture("Live")) yield return step;
            require(home.IsMobaMatchRunning, "Use the production spectator.");
            var hud = home.GetComponentsInChildren<RectTransform>().Single(t => t.name == "MOBA Spectator");
            var title = hud.Find("GameLogger/Panel/Title").GetComponent<Text>();
            require(title.text == LegacyTitleGameSettings.Localize("比赛战报", "Match log"), "Translate the live match log.");
            SingleLine(title);
            var roles = hud.GetComponentsInChildren<Text>().Where(t => t.name == "position" && t.transform.parent.name == "lv").ToArray();
            require(roles.Length == 10, "Show all ten player positions.");
            foreach (var role in roles) SingleLine(role);
            foreach (string key in new[] { "Btn_Battle", "Btn_Economic", "Btn_Statistic", "Btn_Tactic", "Btn_Finish" })
                SingleLine(button(key).transform.Find("Text").GetComponent<Text>());
            if (phase == "MobaCup")
                foreach (var step in InspectMapMovement(hud, "LiveMovement", press, Capture, require)) yield return step;
            press("Btn_PlaySpeed");
            yield return null;
            press("Btn_Play");
            foreach (var step in Capture("Pause")) yield return step;
            require(home.IsMobaMatchRunning && league.GetMobaGames(fixture).Count == previous, "Pause cannot settle a partial game.");
            if (phase == "MobaCup")
                foreach (var step in InspectSpectatorHints(hud, "Live", Capture, require)) yield return step;
            bool charts = phase is "MobaCup" or "MobaCupNext" or "MobaChartsNext";
            if (charts)
            {
                foreach (var step in InspectLiveCharts(phase == "MobaCup", press, button, Capture, require)) yield return step;
            }
            else if (phase == "MobaBattle")
            {
                foreach (var step in InspectManualBattle(press, button, Capture, require)) yield return step;
            }
            else press("Btn_Play");
            yield return null;
            string firstBlood = null;
            string award = " · " + LegacyTitleGameSettings.Localize("第一滴血", "First Blood");
            if (phase is "MobaCup" or "MobaCupNext")
            {
                CheckMobaKillLabels(require);
                var log = MobaMatchLog(hud);
                for (int i = 0; i < 3 && button("Btn_PlaySpeed").GetComponentInChildren<Text>().text != "X4"; i++)
                    press("Btn_PlaySpeed");
                limit = Time.realtimeSinceStartup + 60;
                while (home.IsMobaMatchRunning && !log.text.Contains(award) && Time.realtimeSinceStartup < limit)
                    yield return null;
                require(home.IsMobaMatchRunning && log.text.Contains(award), "Announce first blood during live play.");
                press("Btn_Play");
                foreach (var step in Capture("FirstBlood")) yield return step;
                firstBlood = log.text.Split('\n').Select(line => line.TrimEnd('\r')).Single(line => line.EndsWith(award, StringComparison.Ordinal));
                var tips = MobaKillTips(hud);
                require(tips.Length == 10 && tips.Any(t => t.text.Length > 0),
                    "Display the award on a player row even if several kills occurred at once.");
                foreach (var tip in tips.Where(t => t.text.Length > 0))
                {
                    SingleLine(tip);
                    var row = tip.transform.parent.parent;
                    require(row.Find("stat/K/txt_kill").GetComponent<Text>().text != "0" &&
                        log.text.Contains(" · " + tip.text), "Only a credited killer may display the corresponding award.");
                }
                press("Btn_Play");
            }
            press("Btn_Finish");
            var transition = home.GetComponentInChildren<LegacyOpeningMobaFinishView>();
            if (transition != null)
            {
                var card = (RectTransform)transition.transform.Find("GameBoard");
                limit = Time.realtimeSinceStartup + 3;
                while (card != null && card.anchoredPosition.y > -card.rect.height / 2 &&
                    Time.realtimeSinceStartup < limit) yield return null;
            }
            foreach (var step in Capture("Finish")) yield return step;
            if (transition != null)
            {
                SingleLine(transition.transform.Find("GameBoard/txt_vs").GetComponent<Text>());
                var names = transition.GetComponentsInChildren<Text>().Where(t => t.name == "name" && t.transform.parent.name == "Head").ToArray();
                require(names.Length == 10 && names.All(t => t.cachedTextGenerator.characterCountVisible >= t.text.Length),
                    "Show all ten starter names under their portraits while simulating.");
            }
            limit = Time.realtimeSinceStartup + 120;
            while (home.IsMobaMatchRunning && Time.realtimeSinceStartup < limit) yield return null;
            foreach (var step in Capture("Score")) yield return step;
            var games = league.GetMobaGames(fixture);
            require(!home.IsMobaMatchRunning && games.Count == previous + 1 && games[^1].Statistics != null &&
                games[^1].CanReplay, "A native game must save its statistics and replay.");
            if (rotate)
            {
                require(games[0].Statistics.Player[0].MemberId == formerStarter &&
                    games[1].Statistics.Player[0].MemberId == newStarter,
                    "Game reports must keep both starting lineups after the substitution.");
                var recorded = games[1].Replay.CreateInput(games[1]).Player.Starters[0];
                require(InTreatment() && recorded.MemberId == newStarter && recorded.HeroId == expectedReserve.HeroId &&
                    recorded.ActiveSkillEffectId == expectedReserve.ActiveSkillEffectId &&
                    recorded.Abilities.SequenceEqual(expectedReserve.Abilities),
                    "Game two must replay the exact lineup and penalties previewed before kickoff.");
            }
            var score = league.GetMobaSeriesScore(fixture);
            require(score.Blue + score.Red == games.Count && (league.GetMobaResult(fixture) != null) ==
                (Math.Max(score.Blue, score.Red) > bestOf / 2), "End a series only at the winning threshold.");
            if (button("Btn_GameResult") != null) press("Btn_GameResult");
            foreach (var step in Capture("Report")) yield return step;
            if (charts)
                foreach (var step in InspectFinalCharts(games, press, button, Capture, require)) yield return step;
            foreach (var step in InspectMobaReport(games, press, button, Capture, require, SingleLine))
                yield return step;
            press("Show Game MVP");
            foreach (var step in Capture("Mvp")) yield return step;
            bool usePlayer = phase is "MobaCup" or "MobaChartsNext" or "MobaWorldDecider";
            if (usePlayer)
            {
                foreach (var step in InspectReportPlayers(games, press, button, Capture, require, SingleLine)) yield return step;
            }
            else
            {
                press("Show Game MVP");
                yield return null;
                press("Watch MOBA Replay");
            }
            limit = Time.realtimeSinceStartup + 25;
            while (button("Btn_Finish") == null && Time.realtimeSinceStartup < limit) yield return null;
            foreach (var step in Capture("Replay")) yield return step;
            if (phase == "MobaCupNext")
            {
                var viewed = home.GetComponentsInChildren<RectTransform>().Single(t => t.name == "MOBA Spectator");
                foreach (var step in InspectSpectatorHints(viewed, "Replay", Capture, require)) yield return step;
            }
            if (firstBlood != null)
            {
                var replayHud = home.GetComponentsInChildren<RectTransform>().Single(t => t.name == "MOBA Spectator");
                limit = Time.realtimeSinceStartup + 25;
                while (replayHud.Find("Progress/Slider") == null && Time.realtimeSinceStartup < limit) yield return null;
                var bar = replayHud.Find("Progress/Slider").GetComponent<Scrollbar>();
                var log = MobaMatchLog(replayHud);
                if (phase == "MobaCup")
                    foreach (var step in InspectMapMovement(replayHud, "ReplayMovement", press, Capture, require)) yield return step;
                bar.value = 1;
                string fullLog = log.text;
                require(fullLog.Contains(firstBlood) && fullLog.Split('\n').Count(line => line.Contains(award)) == 1,
                    "Replay first blood once, with the same time and credited starter as in the live game.");
                bar.value = 0;
                require(!log.text.Contains(award) && MobaKillTips(replayHud).All(t => t.text.Length == 0),
                    "Rewinding to the start must remove later awards from both the roster and the log.");
                if (phase == "MobaCup")
                {
                    int ticks = games[^1].FinishedTick - MatchClock.StartingTick;
                    CheckMapBadges(replayHud.Find("Map Area/Battlefield"), "ReplaySpawn", require);
                    foreach (var step in Capture("ReplaySpawn")) yield return step;
                    string marker = LegacyTitleGameSettings.Localize("（助攻：", " (assisted by ");
                    string assisted = fullLog.Split('\n').First(line => line.Contains(marker)).TrimEnd('\r');
                    int atKill = int.Parse(assisted.Substring(0, 2)) * 60 + int.Parse(assisted.Substring(3, 2));
                    bar.value = (atKill / MatchClock.SecondsPerTick - MatchClock.StartingTick) / (float)ticks;
                    require(log.text.Contains(assisted) &&
                            assisted.Contains(LegacyTitleGameSettings.Localize(" · 击杀对象 ", " · Defeated ")),
                        "Seeking to an assisted kill must restore the helpers next to that victim.");
                    foreach (var step in Capture("ReplayAssist")) yield return step;
                    bar.value = 0;
                    require(!log.text.Contains(marker), "Rewinding must clear all later assists.");
                    foreach (var step in InspectLaneTrade(replayHud, bar, ticks, press, Capture, require)) yield return step;
                    foreach (var step in InspectMobaRecall(replayHud, bar, ticks, press, Capture, require)) yield return step;
                }
                int seconds = int.Parse(firstBlood.Substring(0, 2)) * 60 + int.Parse(firstBlood.Substring(3, 2));
                bar.value = (seconds / MatchClock.SecondsPerTick - MatchClock.StartingTick) /
                    (float)(games[^1].FinishedTick - MatchClock.StartingTick);
                if (phase == "MobaCup")
                    CheckMapBadges(replayHud.Find("Map Area/Battlefield"), "FirstBloodReplay", require);
                foreach (var step in Capture("FirstBloodReplay")) yield return step;
                require(log.text.Contains(firstBlood) && MobaKillTips(replayHud).Any(t => t.text.Length > 0),
                    "Seeking to the first kill must restore the player tip and log entry.");
                bar.value = 1;
                require(log.text == fullLog, "Replaying from the first kill must neither repeat nor omit announcements.");
            }
            if (phase == "MobaBattle")
                foreach (var step in InspectRetreatReplay(games[^1], press, button, Capture, require)) yield return step;
            if (usePlayer)
            {
                var selected = home.GetComponentsInChildren<Transform>().Single(t =>
                    t.name == "selected" && t.parent.name.StartsWith("PlayerInfo", StringComparison.Ordinal));
                require(selected.parent.name == "PlayerInfoRed (1)", "Replay must focus on the actual opposing starter.");
            }
            press("Btn_Finish");
            yield return null;
            if (usePlayer)
            {
                foreach (var step in Capture("ReplayReturn")) yield return step;
                require(button("Watch Player Replay") != null, "Return to the same player report.");
                press("Close Player Report");
                yield return null;
            }
            if (league.GetMobaResult(fixture) == null)
            {
                press("Close MOBA Result");
                foreach (var step in Capture("NextGame")) yield return step;
                require(button("Btn_StartMatch") != null && league.GetNextMobaGameNumber(fixture) == games.Count + 1,
                    "Continue to the correct next game.");
            }
            if (phase == "MobaWorldDecider")
            {
                press("Close MOBA Result");
                yield return null;
                foreach (var frame in InspectMobaReceipt(fixture, press, button, Capture, require)) yield return frame;
            }
            if (phase == "MobaCup") SaveChartSample("MobaChartsNext");
            if (phase is "MobaCup" or "MobaWorld")
                foreach (var step in InspectPregameCupReport(fixture, press, button, Capture, require)) yield return step;
            require(league.GetMobaSeriesScore(fixture) == score, "Reviewing a game must never score twice.");
            Debug.Log($"Standalone MOBA series verified: {phase}, BO{bestOf}, {score.Blue}-{score.Red}.");
        }

        private IEnumerable InspectMobaMeeting(LegacyOpeningLeague.PlayerFixture fixture, LegacyOpeningMobaResult game,
            Action<string> press, Func<string, Button> button, Func<string, IEnumerable> capture, Action<bool, string> require)
        {
            foreach (var step in capture("Meeting")) yield return step;
            var row = button("Pregame Report 0");
            var overview = row.GetComponentInParent<LegacyOpeningMobaOverview>();
            var discs = overview.GetComponentsInChildren<Text>().Where(t => t.name == "Text" &&
                t.transform.parent.parent?.parent?.name == "Map").ToArray();
            require(discs.Length == 10 && discs.All(t => t.cachedTextGenerator.lineCount == 1 &&
                t.cachedTextGenerator.characterCountVisible >= t.text.Length && t.canvasRenderer.GetInheritedAlpha() > .9f) &&
                discs.Count(t => t.text == LegacyTitleGameSettings.Localize("打野", "JGL")) == 2 &&
                discs.Count(t => t.text == LegacyTitleGameSettings.Localize("辅助", "SUP")) == 2,
                "Both teams need five visible single-line minimap positions each.");
            var match = game.Fixture;
            string Cell(string path)
            {
                var label = row.transform.Find(path).GetComponent<Text>();
                var layout = label.cachedTextGenerator;
                require(layout.lineCount == 1 && layout.characterCountVisible >= label.text.Length,
                    $"Clipped {path} on the native meeting row: {label.text}");
                return label.text;
            }
            var (blue, red) = league.GetMobaScoreThrough(match, game.GameNumber);
            string series = match == fixture ? LegacyTitleGameSettings.Localize("总比分 ", "Series ") : $"BO{match.BestOf} ";
            require(row != null && row.IsInteractable() && Cell("date") == LegacyTitleGameSettings.FormatDate(match.Date) &&
                Cell("t1") == league.GetMatchTeam(match.Team1Id).Name && Cell("t2") == league.GetMatchTeam(match.Team2Id).Name &&
                Cell("vs") == $"{series}{blue} : {red}" && Cell("cp").Contains(match == fixture
                    ? LegacyTitleGameSettings.Localize($"本场第{game.GameNumber}局", $"This series · Game {game.GameNumber}")
                    : league.GetDomesticLeagueName(match.CompetitionId)) && Cell("View Report") == LegacyTitleGameSettings.Localize("查看战报", "View report"),
                "Show the saved game and both clubs on the original two-line meeting row.");
            var list = row.GetComponentInParent<ScrollRect>();
            var position = list.content.anchoredPosition;
            var balance = league.Balance;
            int count = league.GetMobaGames(fixture).Count;
            ClickStandalone(row);
            foreach (var step in capture("MeetingReport")) yield return step;
            require(button("Close MOBA Result") != null && !row.IsInteractable() && button("Leave MOBA Result") == null,
                "Open a read-only meeting report without leaking input to pregame.");
            press("Close MOBA Result");
            foreach (var step in capture("MeetingBack")) yield return step;
            require(row.isActiveAndEnabled && row.IsInteractable() && league.Balance == balance &&
                league.GetMobaGames(fixture).Count == count && league.GetMobaResult(fixture) == null &&
                Vector2.Distance(list.content.anchoredPosition, position) < 1f,
                "Return to the same meeting without settling a match.");
            if (!fixture.IsCup) yield break;
            var sponsor = button("Open Match Cup Sponsors");
            require(sponsor.GetComponentInChildren<Text>().text == LegacyTitleGameSettings.Localize("杯赛赞助", "Cup sponsors"),
                "Label the overview sponsor shortcut in the active language.");
            var before = overview.CapturePreparation();
            void CheckCovered()
            {
                var group = overview.GetComponent<CanvasGroup>();
                var current = overview.CapturePreparation();
                require(overview.isActiveAndEnabled && !row.IsInteractable() && !sponsor.IsInteractable() &&
                    !group.blocksRaycasts && discs.All(t => t.canvasRenderer.GetInheritedAlpha() == 0) &&
                    current.gameNumber == before.gameNumber && current.page == before.page && current.step == before.step,
                    "Hide and suspend the live pregame without losing its checkpoint on a business tab.");
            }
            ClickStandalone(sponsor);
            foreach (var step in capture("OverviewSponsors")) yield return step;
            CheckCovered();
            press("Open Business Endorsements");
            foreach (var step in capture("OverviewEndorsements")) yield return step;
            CheckCovered();
            press("Endorsement Publicity Tab");
            foreach (var step in capture("OverviewPublicity")) yield return step;
            CheckCovered();
            press("Return to Business Sponsors");
            yield return null;
            CheckCovered();
            press("Close Business");
            foreach (var step in capture("OverviewBack")) yield return step;
            require(row.isActiveAndEnabled && row.IsInteractable() && sponsor.IsInteractable() &&
                overview.GetComponent<CanvasGroup>().blocksRaycasts && discs.All(t => t.canvasRenderer.GetInheritedAlpha() > .9f) &&
                league.Balance == balance && league.GetMobaGames(fixture).Count == count,
                "Closing sponsors must keep the overview, its report and the incomplete series.");
        }
    }
}
#endif
