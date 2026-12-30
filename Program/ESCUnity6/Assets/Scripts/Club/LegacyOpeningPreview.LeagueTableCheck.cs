#if ES2027_STANDALONE_CHECK && UNITY_STANDALONE_WIN && !UNITY_EDITOR
using System;
using System.Collections;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using System.Reflection;

namespace ESportsClub.Club
{
    public sealed partial class LegacyOpeningPreview
    {
        private IEnumerator InspectLeagueTable(string phase, Action<string> press, Func<string, Button> button,
            Func<string, string> snapshot, Action<bool, string> require)
        {
            while (button("Enter Career Game") == null) yield return null;
            yield return null;
            careerMenu.Hide();
            foreach (int level in new[] { 2, 3, 4 })
            {
                yield return InspectLeagueLevel(phase, level, press, button, snapshot, require);
                if (level == 4)
                    break;
                Destroy(home.gameObject);
                yield return null;
            }
        }

        private IEnumerator InspectLeagueLevel(string phase, int level, Action<string> press, Func<string, Button> button,
            Func<string, string> snapshot, Action<bool, string> require)
        {
            bool fps = phase == "FpsTable";
            phase += level == 3 ? "Middle" : level == 4 ? "Top" : "";
            var config = LegacyOpeningConfig.Load("CHN", fps ? LegacyOpeningConfig.Game.FPS : LegacyOpeningConfig.Game.MOBA,
                2, LegacyOpeningConfig.Finance.Normal);
            var club = new LegacyOpeningLeague.ClubIdentity("Season Test", "Manager", "1_1_1_1_1_1", "CHN", "Zhejiang");
            var source = new LegacyOpeningLeague(config, club, 17729, 1729);
            source.SelectLeague(config.LeagueOptions.Single(option => option.Level == level).Id);
            source.Settings.SetEmailEnabled(LegacyOpeningSettings.EmailType.Welcome, false);
            source.ConfirmTeam();
            var day = source.RegularFixtures.Min(match => match.Date).Date;
            source.AdvanceAiMatchesThrough(day);
            var table = source.GetStandings(day);
            var ranking = source.GetSeasonLeaders(table, out int missing);
            require(table.SettledAiMatches == 5 && missing == 0 && ranking[0][0].Rating > 0 &&
                ranking[1][0].Kills == ranking[0].Max(row => row.Kills) &&
                ranking[2][0].Assists == ranking[0].Max(row => row.Assists) &&
                ranking[3][0].Deaths == ranking[0].Max(row => row.Deaths),
                "The first five AI results supply all four season metrics.");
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
                foreach (var step in WaitForScreen(snapshot(phase + page))) yield return step;
            }
            var date = (Button)typeof(LegacyOpeningHomeView).GetField("dateButton",
                BindingFlags.NonPublic | BindingFlags.Instance).GetValue(home);
            ClickStandalone(date);
            yield return null;
            press("Toggle Standings");
            foreach (var step in Capture("Overview")) yield return step;
            var page = home.transform.Find("Club Schedule/Schedule Panel/League Standings");
            Text Field(string path) => page.Find(path).GetComponent<Text>();
            require(Field("Home/StatsKill/Stats/Viewport/Content/Top 1/value").text == ranking[1][0].Kills.ToString() &&
                page.Find("Home/TeamRank/Rank/Viewport/Content").childCount == table.Rows.Count,
                "All teams and the leading scorer must reach the overview.");
            press("Next League Round");
            foreach (var step in Capture("NextRound")) yield return step;
            require(button("Round Report") == null && button("Round Pregame") == null, "Future games cannot be opened.");
            press("Competition Schedule");
            foreach (var step in Capture("Schedule")) yield return step;
            var rounds = page.Find("Schedule/Dropdown_round").GetComponent<Dropdown>();
            require(rounds.value == 1 && rounds.options.Count == 22, "Follow the selected round into the schedule.");
            ClickStandalone(rounds);
            yield return new WaitForSecondsRealtime(.25f);
            foreach (var step in Capture("Rounds")) yield return step;
            var choices = rounds.GetComponentsInChildren<Toggle>().Where(t => t.name.StartsWith("Item ")).ToArray();
            require(choices.Length == 22, "The original dropdown must render all 22 rounds.");
            ClickStandalone(choices[0]);
            yield return new WaitForSecondsRealtime(.25f);
            require(rounds.value == 0, "Select the opening round.");
            foreach (var step in Capture("RoundOne")) yield return step;
            var stages = page.Find("Schedule/Dropdown_phase").GetComponent<Dropdown>();
            var title = page.parent.Find("Schedule Title").GetComponent<Text>();
            require(title.text == config.LeagueOptions.Single(option => option.Level == level).Abbreviation,
                "Use the current league abbreviation over the original schedule.");
            int count = level == 3 ? 3 : 2;
            require(stages.interactable && stages.options.Count == count, "Only the middle league has both playoff phases.");
            for (int i = 1; i <= count; i++)
            {
                int choice = i % count;
                ClickStandalone(stages);
                yield return new WaitForSecondsRealtime(.25f);
                if (i == 1)
                    foreach (var step in Capture("Stages")) yield return step;
                var options = stages.GetComponentsInChildren<Toggle>().Where(t => t.name.StartsWith("Item ")).ToArray();
                require(options.Length == count, "Open the original schedule stage picker.");
                ClickStandalone(options[choice]);
                yield return new WaitForSecondsRealtime(.25f);
                bool regular = choice == 0;
                bool relegation = level == 4 || choice == 2;
                foreach (var step in Capture(regular ? "RegularAgain" : relegation ? "Relegation" : "Promotion"))
                    yield return step;
                var games = page.Find("Schedule/Scroll View").GetComponent<ScrollRect>().content;
                var item = games.Find("League Fixture 1");
                require(stages.value == choice && rounds.options.Count == (regular ? 22 : 1) &&
                    rounds.interactable == regular && games.Cast<Transform>().Count(x => x.gameObject.activeSelf) == (regular ? 6 : 1),
                    "Switch between six regular fixtures and one playoff without stale rows.");
                foreach (string side in new[] { "Team", "Team2" })
                {
                    var slot = item.Find(side);
                    var badge = slot.Find(side == "Team" ? "clubicon" : "clubicon (1)");
                    var logo = badge.Find("logo").GetComponent<Image>();
                    bool pending = logo.gameObject.activeInHierarchy && logo.sprite != null && logo.sprite.name == "question";
                    var name = slot.Find("teamname").GetComponent<Text>();
                    var division = slot.Find("cpName").GetComponent<Text>();
                    require(badge.gameObject.activeInHierarchy && (name.text.Length > 0) == regular &&
                        pending != regular && (regular || badge.GetComponent<Image>().color == Color.black) &&
                        division.gameObject.activeInHierarchy != regular, "Restore the team badge and caption after leaving a playoff.");
                    if (!regular)
                    {
                        int upper = relegation ? level : level + 1;
                        var rule = config.LeagueOptions.Single(l => l.Level == (side == "Team" ? upper : upper - 1));
                        require(division.text == rule.DisplayName && division.cachedTextGenerator.characterCountVisible >= division.text.Length &&
                            slot.Find("rank").GetComponent<Text>().text.Length > 0, "Show both league names and pending ranks.");
                    }
                }
                if (!regular)
                    require(item.Find("VS/score").GetComponent<Text>().text == "–" &&
                        item.Find("Time/date").GetComponent<Text>().text.Length > 0, "A future playoff cannot have a result.");
            }
            press("Competition Stat");
            foreach (var step in Capture("Rating")) yield return step;
            for (int i = 1; i < 4; i++)
            {
                var target = page.Find("Stat/personalStat/League Metric " + i).GetComponent<Toggle>();
                ClickStandalone(target);
                yield return null;
                int total = i == 1 ? ranking[i][0].Kills : i == 2 ? ranking[i][0].Assists : ranking[i][0].Deaths;
                require(target.isOn && Field("Stat/personalStat/stat/bg/Scroll View/Viewport/Content/League Leader 1/value").text ==
                    total.ToString(), "Refresh the actual fifteen-player ranking after switching metric " + i);
                foreach (var step in Capture("Metric" + i)) yield return step;
            }
            press("Competition About");
            foreach (var step in Capture("Rules")) yield return step;
            press("Competition Home");
            yield return null;
            require(!button("Previous League Round").interactable, "The original arrows reflect the chosen schedule round.");
            press("StatsAssist");
            yield return null;
            require(page.Find("Stat/personalStat/League Metric 2").GetComponent<Toggle>().isOn, "Open assists from the overview.");
            press("Toggle Standings");
            yield return null;
            press("Close Schedule");
            yield return null;
            require(source.GetStandings(day).Rows.SequenceEqual(table.Rows), "Inspecting the competition must not settle games.");
            Debug.Log($"Standalone league table passed: {phase} AI {table.SettledAiMatches}, kills {ranking[1][0].Kills}, " +
                $"assists {ranking[2][0].Assists}, deaths {ranking[3][0].Deaths}, rating {ranking[0][0].Rating:0.00}.");
        }
    }
}
#endif
