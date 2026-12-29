#if ES2027_STANDALONE_CHECK && UNITY_STANDALONE_WIN && !UNITY_EDITOR
using System;
using System.Collections;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace ESportsClub.Club
{
    public sealed partial class LegacyOpeningHomeView
    {
        internal void ShowCheckEdition(LegacyOpeningLeague.OpeningCup cup) =>
            CupBrowser.ShowEdition(league, currentDate, cup);
    }

    public sealed partial class LegacyOpeningPreview
    {
        private IEnumerator InspectCupSchedule(string phase, Action<string> press, Func<string, Button> button,
            Func<string, string> snapshot, Action<bool, string> require)
        {
            var game = phase == "FpsDraw" ? LegacyOpeningConfig.Game.FPS : LegacyOpeningConfig.Game.MOBA;
            var config = LegacyOpeningConfig.Load("CHN", game, 2, LegacyOpeningConfig.Finance.Normal);
            var identity = new LegacyOpeningLeague.ClubIdentity("Season Test", "Manager", "1_1_1_1_1_1", "CHN", "Zhejiang");
            var source = new LegacyOpeningLeague(config, identity, 1729, 1729);
            source.SelectLeague(config.LeagueId);
            source.Settings.SetEmailEnabled(LegacyOpeningSettings.EmailType.Welcome, false);
            source.ConfirmTeam();
            var day = source.OpeningDate;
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
            require(home != null && league?.GameType == game && home.CurrentDate == day, "Load the test roster.");
            if (button("Close Mailbox") != null) press("Close Mailbox");
            yield return null;
            IEnumerable Capture(string stage)
            {
                yield return null;
                Canvas.ForceUpdateCanvases();
                foreach (var step in WaitForScreen(snapshot(phase + stage))) yield return step;
            }
            IEnumerable Set(string name, int value, string prefix = "")
            {
                var field = home.GetComponentsInChildren<Dropdown>().Single(item => item.name == name);
                if (field.value == value) yield break;
                ClickStandalone(field);
                yield return null;
                foreach (var step in Capture(prefix + name + value)) yield return step;
                ClickStandalone(field.GetComponentsInChildren<Toggle>().ElementAt(value));
                for (int i = 0; i < 60 && field.transform.Find("Dropdown List") != null; i++) yield return null;
                require(field.value == value, "Could not change draw " + name);
            }
            Transform[] Rows(string prefix) => home.GetComponentsInChildren<Transform>()
                .Where(row => row.name.StartsWith(prefix, StringComparison.Ordinal)).ToArray();
            int id = game == LegacyOpeningConfig.Game.FPS ? 1000 : 0;
            var cup = league.GetOpeningCup(id + 23);
            home.ShowCheckEdition(cup);
            foreach (var step in Capture("Overview")) yield return step;
            var ratings = Rows("Ratings").Single(row => row.name == "Ratings");
            require(Mathf.Abs(((RectTransform)ratings.Find("Fans/Star/starMask")).rect.width -
                    cup.Definition.FansLevel * 16) < .05f &&
                    ratings.Find("Value/Icon").GetComponent<Image>().sprite.name == "cup_mini",
                "Load the original city tier and decimal prestige from CfgCup.");
            press("Cup Schedule Tab");
            foreach (var step in Capture("PoolPreview")) yield return step;
            require(Rows("Cup Standing ").Length == 4 && Rows("Cup Pool Match ").Length == 6 &&
                Rows("Cup Pool Match ").All(row => row.Find("No1").gameObject.activeInHierarchy) && !cup.HasDraw,
                "Preview all six games without drawing clubs.");
            press("Cup Schedule Prizes");
            foreach (var step in Capture("Prizes")) yield return step;
            press("Cup Prizes");
            yield return null;
            require(Rows("Cup Standing ").Length == 4, "Return from prizes to the same table.");
            press("Close Club Cup");
            yield return null;

            var youth = league.GetOpeningCup(id + 501);
            require(youth.Register(youth.FirstDay.AddDays(-1)), "Enter the youth qualifier.");
            home.ShowCheckEdition(youth);
            foreach (var step in Capture("Youth")) yield return step;
            press("Cup Schedule Tab");
            foreach (var step in Capture("Qualifiers")) yield return step;
            require(Rows("Cup Pair ").Length == 4 && Rows("Cup Winner ").Length == 4,
                "There are four separate qualifying winners before reseeding.");
            foreach (var step in Set("Phase", 1)) yield return step;
            foreach (var step in Capture("Reseed")) yield return step;
            require(Rows("Cup Pair ").Length == 3 && Rows("Cup Winner ").Length == 1 &&
                Rows("Cup Pair ").All(row => row.Find("Team1/Text").gameObject.activeInHierarchy),
                "Never draw fixed connections into the reseeded semifinals.");
            foreach (var step in Set("Phase", 0)) yield return step;
            yield return null;
            var seed = Rows("Cup Pair ").First().Find("Team2").GetComponent<Button>();
            ClickStandalone(seed);
            foreach (var step in Capture("TeamGames")) yield return step;
            require(Rows("Cup Record ").Length == 1, "The qualifier seed opens that team's fixtures.");
            press("Close Club Cup");
            yield return null;

            var shanghai = league.GetOpeningCup(id + 18);
            require(shanghai.Register(shanghai.FirstDay.AddDays(-1)), "Draw the Shanghai cup.");
            home.ShowCheckEdition(shanghai);
            foreach (var step in Capture("Clubs")) yield return step;
            press("Cup Schedule Tab");
            foreach (var step in Capture("ClubPool")) yield return step;
            var standings = Rows("Cup Standing ");
            require(standings.Length == 8 && Rows("Cup Pool Match ").Length == 28 &&
                standings.Count(row => row.Find("IsPlayer").gameObject.activeInHierarchy) == 1,
                "The draw must open our own group and include every match.");
            int selected = home.GetComponentsInChildren<Dropdown>().Single(d => d.name == "Group").value;
            foreach (var step in Set("Group", 1 - selected)) yield return step;
            foreach (var step in Capture("OtherPool")) yield return step;
            require(!Rows("Cup Standing ").Any(row => row.Find("IsPlayer").gameObject.activeInHierarchy),
                "Do not retain our highlight on another group.");
            press("Cup Schedule Records");
            foreach (var step in Capture("PoolList")) yield return step;
            press("Cup Next Page");
            yield return null;
            press("Cup Group Fixtures");
            yield return null;
            require(home.GetComponentsInChildren<Dropdown>().Single(d => d.name == "Group").value == 1 - selected,
                "The fixture list must return to its own group.");
            foreach (var step in Set("Phase", 1)) yield return step;
            foreach (var step in Capture("PlayoffPreview")) yield return step;
            require(Rows("Cup Pair ").Length == 7 && Rows("Cup Winner ").Length == 1,
                "Four quarterfinals, two semifinals and a final.");
            press("Close Club Cup");
            yield return null;

            var london = league.GetOpeningCup(id + 7);
            london.DrawWithReplacement(london.FirstDay.AddDays(-1));
            for (var time = london.FirstDay; time <= london.LastDay; time = time.AddDays(1))
            {
                london.AdvanceThrough(time);
                yield return null;
            }
            require(london.Completed, "All spectator fixtures have real results.");
            home.ShowCheckEdition(london);
            foreach (var step in Capture("International")) yield return step;
            press("Cup Schedule Tab");
            foreach (var step in Capture("Champion")) yield return step;
            var final = london.Matches.Last();
            var champion = final.Winner(league);
            var winner = Rows("Cup Winner ").Single().Find("Team/ClubIcon");
            require(champion != null && winner.gameObject.activeInHierarchy &&
                winner.Find("name").GetComponent<Text>().text == champion.Name &&
                Rows("Cup Pair ").All(row => row.Find("Team1/Score").GetComponent<Text>().text != "0" ||
                    row.Find("Team2/Score").GetComponent<Text>().text != "0"),
                "The bracket follows all completed scores to the actual champion.");
            foreach (var step in Set("Phase", 0)) yield return step;
            foreach (var step in Capture("Standing")) yield return step;
            var results = london.GetGroupStandings(0);
            var rows = Rows("Cup Standing ");
            require(rows.Length == results.Count && rows.Select((row, i) =>
                row.Find("Point").GetComponent<Text>().text == results[i].Wins.ToString() &&
                row.Find("Record").GetComponent<Text>().text == $"{results[i].Wins}-{results[i].Losses}").All(x => x),
                "Points and records must match the completed group.");
            ClickStandalone(rows[0].GetComponent<Button>());
            foreach (var step in Capture("Leader")) yield return step;
            require(Rows("Cup Record ").Length >= results.Count - 1, "List the leader's games.");
            press("Cup Player Matches");
            yield return null;
            press("Cup Knockout");
            foreach (var step in Capture("Return")) yield return step;
            press("Close Club Cup");
            yield return null;
            ClickStandalone(home.transform.Find("Btn_Date/bg").GetComponent<Button>());
            yield return null;
            press("Open World Cups");
            yield return null;
            press("World Cup Finals");
            yield return null;
            press("World Cup Details");
            foreach (var step in Capture("WorldFinals")) yield return step;
            require(Rows("Cup Entrant ").Length == 16 && button("Cup Entrant 1")?.IsInteractable() == false,
                "Do not generate the finals draw before the qualification date.");
            press("Cup Schedule Tab");
            foreach (var step in Capture("WorldPools")) yield return step;
            foreach (var step in Set("Group", 3, "Finals")) yield return step;
            foreach (var step in Capture("WorldLastPool")) yield return step;
            require(Rows("Cup Standing ").Length == 4 && Rows("Cup Pool Match ").Length == 12 &&
                Rows("Cup Pool Match ").All(row => row.Find("No1").gameObject.activeInHierarchy),
                "Preview both cycles of Group D without revealing a team.");
            foreach (var step in Set("Phase", 1, "Finals")) yield return step;
            foreach (var step in Capture("WorldPlayoff")) yield return step;
            require(Rows("Cup Pair ").Length == 7, "World Championship knockout has seven matches.");
            press("Close Club Cup");
            yield return null;
            require(button("World Cup Finals")?.IsInteractable() == false, "Return to the selected edition.");
            press("Close Schedule");
            yield return null;
            Debug.Log($"Standalone cup draw verified: {phase}, {london.Matches.Count()} games, champion {champion.Name}.");
        }
    }
}
#endif
