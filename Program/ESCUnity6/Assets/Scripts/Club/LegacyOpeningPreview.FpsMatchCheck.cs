#if ES2027_STANDALONE_CHECK && UNITY_STANDALONE_WIN && !UNITY_EDITOR
using System;
using System.Collections;
using System.Linq;
using ESportsClub.Simulation;
using UnityEngine;
using UnityEngine.UI;

namespace ESportsClub.Club
{
    public sealed partial class LegacyOpeningPreview
    {
        private IEnumerator InspectFpsMatch(Action<string> press, Func<string, Button> button,
            Func<string, string> snapshot, Action<bool, string> require)
        {
            while (button("Enter Career Game") == null) yield return null;
            yield return null;
            careerMenu.Hide();
            var config = LegacyOpeningConfig.Load("CHN", LegacyOpeningConfig.Game.FPS,
                2, LegacyOpeningConfig.Finance.Normal);
            var club = new LegacyOpeningLeague.ClubIdentity("Season Test", "Manager", "1_1_1_1_1_1", "CHN", "Zhejiang");
            var source = new LegacyOpeningLeague(config, club, 17729, 1729);
            source.SelectLeague(config.LeagueId);
            source.Settings.SetEmailEnabled(LegacyOpeningSettings.EmailType.Welcome, false);
            source.ConfirmTeam();
            var fixture = source.GetNextPlayerFixture(source.OpeningDate, _ => false);
            var day = fixture.Date;
            league = source;
            source.ManagerTutorial.SetEnabled(false);
            home = Instantiate(homePrefab, transform, false);
            home.Show(source, day);
            RefreshFacilityRooms();
            yield return null;
            if (button("Close Mailbox") != null)
                press("Close Mailbox");
            yield return null;
            IEnumerable Capture(string page)
            {
                yield return null;
                Canvas.ForceUpdateCanvases();
                foreach (var step in WaitForScreen(snapshot("FpsMatch" + page))) yield return step;
            }
            require(home.TryShowMatchDay(day, _ => false), "Open the regular match from the FPS calendar.");
            foreach (var step in Capture("Overview")) yield return step;
            var starters = source.GetFpsLineups(fixture).Player;
            var original = starters[0].Id;
            var alternate = starters[1].Id;
            press("Btn_StartMatch");
            foreach (var step in Capture("Tactics")) yield return step;
            void CheckLabel(Transform parent, string path, string expected = null)
            {
                var number = parent.Find(path).GetComponent<Text>();
                require(number.isActiveAndEnabled && !string.IsNullOrEmpty(number.text) &&
                    (expected == null || number.text == expected) &&
                    number.cachedTextGenerator.vertexCount >= number.text.Count(c => !char.IsWhiteSpace(c)) * 4,
                    $"Missing glyphs in {parent.name}/{path} for {number.text}.");
            }

            for (int slot = 0; slot < 5; slot++)
                CheckLabel(button($"Fps Lineup Slot {slot}").transform.parent, "t1/index", (slot + 1).ToString());
            var manager = home.GetComponentsInChildren<Transform>().Single(t => t.name == "FPS Tactic Manager");
            var rows = manager.GetComponentsInChildren<Transform>().Where(t => t.name.StartsWith("Tactic Rating ")).ToArray();
            require(rows.Length == 10, "Show five defensive and five attacking tactics.");
            CheckLabel(manager, "LineUp/title");
            CheckLabel(manager, "Tactic/TacticExp/Title");
            CheckLabel(manager, "Tactic/T_Overall/Image/Text");
            CheckLabel(manager, "Tactic/CT_Overall/Image/Text");
            foreach (var row in rows)
            {
                CheckLabel(row, "Image/Text");
                CheckLabel(row, "Btn_Levelup/Text", "+1");
            }
            require(source.PendingFpsVeto(fixture) == null, "Viewing tactics must not open the veto.");
            press("Fps Lineup Slot 0");
            yield return null;
            press("Fps Lineup Candidate 1");
            foreach (var step in Capture("Starter")) yield return step;
            var profile = home.GetComponentsInChildren<Transform>().Single(t => t.name == "FPS Lineup Profile");
            if (LegacyTitleGameSettings.English)
            {
                var captions = profile.GetComponentsInChildren<Text>().Select(label => label.text).ToArray();
                require(new[] { "Potential", "Current rating", "Potential rating", "Condition", "Traits" }
                    .All(captions.Contains) && captions.All(s => !s.Any(c => c >= '一' && c <= '鿿')),
                    "The English FPS profile must localize all visible labels.");
            }
            foreach (string section in new[] { "status", "characteristic" })
            {
                var header = profile.GetComponentsInChildren<Transform>().Single(t =>
                    t.name == section && t.Find("Title") != null);
                CheckLabel(header, "Title");
            }
            require(source.GetFpsLineups(fixture).Player[0].Id == alternate, "Swap two starters.");
            press("Fps Lineup Candidate 1");
            require(source.GetFpsLineups(fixture).Player[0].Id == original, "Restore the original starter.");
            press("Btn_StartMatch");
            foreach (var step in Capture("Veto")) yield return step;

            Transform Cards() => transform.Find("FPS Map Draft/MapSelect/Content");
            var cards = Cards();
            Button Available() => cards.Cast<Transform>().Select(card => card.Find("btnBan").GetComponent<Button>())
                .FirstOrDefault(b => b.isActiveAndEnabled && b.IsInteractable());
            float deadline = Time.realtimeSinceStartup + 10;
            while (Available() == null && Time.realtimeSinceStartup < deadline) yield return null;
            var ban = Available();
            require(ban != null, "The local club must be able to ban a map.");
            string banned = ban.transform.parent.name;
            ClickStandalone(ban);
            yield return null;
            press("Pause FPS Veto");
            foreach (var step in Capture("Paused")) yield return step;
            var veto = source.PendingFpsVeto(fixture);
            require(veto != null && veto.Turn > 0, "Return to preparation with a saved ban.");
            int turns = veto.Turn;
            press("Btn_StartMatch");
            yield return null;
            require(Cards().Find(banned + "/Ban").gameObject.activeInHierarchy && turns == veto.Turn,
                "Resuming must go directly to the same veto.");
            ClickStandalone(Cards().GetChild(0).Find("btnVS").GetComponent<Button>());
            foreach (var step in Capture("Comparison")) yield return step;
            ClickStandalone(transform.Find("FPS Tactic Comparison/Btn_Finish").GetComponent<Button>());
            yield return null;
            press("BtnPass");
            foreach (var step in Capture("Selection")) yield return step;
            require(Cards().Cast<Transform>().Count(c => c.Find("Ban").gameObject.activeInHierarchy) == 3,
                "A BO1 map selection requires exactly three bans.");
            press("Confirm FPS Maps and Prepare");
            foreach (var step in Capture("Locked")) yield return step;
            var picked = source.NextFpsSeriesMap(fixture);
            require(picked.HasValue, "Confirming a map must lock its order before entering the knife round.");
            press("Btn_StartMatch");
            yield return null;
            var knife = transform.Find("FPS Knife Round");
            require(knife != null, "A locked map must go directly to the knife round.");
            yield return new WaitForSecondsRealtime(2.8f);
            foreach (var step in Capture("Knife")) yield return step;
            var play = knife.Find("ChooseSidePanel/Start").GetComponent<Button>();
            deadline = Time.realtimeSinceStartup + 30;
            while (!(play.isActiveAndEnabled && play.IsInteractable()) && Time.realtimeSinceStartup < deadline) yield return null;
            foreach (var step in Capture("Sides")) yield return step;
            ClickStandalone(play);
            deadline = Time.realtimeSinceStartup + 10;
            while (transform.Find("FPS Spectator") == null && Time.realtimeSinceStartup < deadline) yield return null;
            foreach (var step in Capture("Live")) yield return step;
            var map = LegacyFpsBattlefield.AvailableMaps.Single(m => m.MapId == picked.Value);
            require(transform.Find("FPS Spectator/Battlefield").GetComponent<Image>().sprite ==
                Resources.Load<Sprite>(map.TextureResourcePath), "The observer must run the confirmed map.");
            Debug.Log($"Standalone FPS fixture passed: {day:yyyy-MM-dd}, {banned} banned, veto resumed after {turns}, {map.Name} live.");
        }
    }
}
#endif
