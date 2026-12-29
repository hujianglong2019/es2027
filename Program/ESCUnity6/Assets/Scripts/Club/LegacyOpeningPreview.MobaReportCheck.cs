#if ES2027_STANDALONE_CHECK && UNITY_STANDALONE_WIN && !UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace ESportsClub.Club
{
    public sealed partial class LegacyOpeningPreview
    {
        private IEnumerable InspectMobaReport(IReadOnlyList<LegacyOpeningMobaResult> games, Action<string> press,
            Func<string, Button> button, Func<string, IEnumerable> capture, Action<bool, string> require,
            Action<Text> singleLine)
        {
            var fixture = games[^1].Fixture;
            var panel = button("Close MOBA Result").transform.parent;
            var board = panel.Find("MOBA Scoreboard");
            var common = board.Find("Common");
            var data = common.Find("Statistics");
            void CheckScoreboard(LegacyOpeningMobaResult result)
            {
                var expected = league.GetMobaScoreThrough(fixture, result.GameNumber);
                string Read(Transform view, string path)
                {
                    var text = view.Find(path).GetComponent<Text>();
                    require(text.isActiveAndEnabled, "Missing visible result field " + path);
                    singleLine(text);
                    return text.text;
                }
                require(common.gameObject.activeInHierarchy && Read(board, "Score1") == expected.Blue.ToString() &&
                    Read(board, "Score2") == expected.Red.ToString() &&
                    board.Find("GameScoreBoard/ResultWin").gameObject.activeInHierarchy == (result.WinnerSide == 0) &&
                    board.Find("GameScoreBoard/ResultLose").gameObject.activeInHierarchy == (result.WinnerSide == 1),
                    "Use this game's winner and score through this game.");
                require(common.Find("CupDetail").gameObject.activeInHierarchy &&
                    Read(common, "CupDetail/dk2/leagueIcon/Text") == league.GetCupMatchLabels(fixture).Name,
                    "Display the original cup title for the selected edition.");
                var stats = result.Statistics;
                for (int side = 0; side < 2; side++)
                {
                    var team = data.Find($"team{side + 1}");
                    var club = league.GetMatchTeam(side == 0 ? fixture.Team1Id : fixture.Team2Id);
                    require(Read(board, $"GameScoreBoard/clubicon{side + 1}/name") == club.Name &&
                        Read(data, $"clubicon{side + 1}/name") == club.Name, "The two badges must show the correct club.");
                    foreach (Text heading in team.Find("title").GetComponentsInChildren<Text>())
                        singleLine(heading);
                    for (int i = 0; i < 5; i++)
                    {
                        var player = (side == 0 ? stats.Player : stats.Opponent)[i];
                        var row = team.Find($"player{i + 1}");
                        string name = Read(row, "name");
                        require((string.IsNullOrWhiteSpace(player.Nickname) || name == player.Nickname) &&
                            row.Find("HeroIcon").GetComponent<Image>().sprite != null &&
                            Read(row, "k") == player.Kills.ToString() && Read(row, "d") == player.Deaths.ToString() &&
                            Read(row, "a") == player.Assists.ToString() &&
                            Read(row, "Rating") == player.Rating.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture),
                            "The native statistics row must represent the actual starter.");
                    }
                }
                var mvp = (result.WinnerSide == 0 ? stats.Player : stats.Opponent)[stats.MvpSlot(result.WinnerSide)];
                var nickname = Read(common, "MVP/Head/name");
                require((string.IsNullOrWhiteSpace(mvp.Nickname) || nickname == mvp.Nickname) &&
                    Read(common, "MvpKDA/Rating/Value") == mvp.Rating.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture),
                    "The left card must display the winning MVP from this game.");
            }
            CheckScoreboard(games[^1]);
            if (games.Count > 1)
            {
                press("Previous Game");
                foreach (var step in capture("Earlier")) yield return step;
                CheckScoreboard(games[0]);
                press("Next Game");
                yield return null;
            }
            ClickStandalone(common.Find("MVP").GetComponent<Button>());
            foreach (var step in capture("Winner")) yield return step;
            var profile = panel.parent.Find("MOBA Report Player/Profiles/Game Player/Appearance/nickName");
            require(profile != null && profile.GetComponent<Text>().text == common.Find("MVP/Head/name").GetComponent<Text>().text,
                "MVP card and player report must refer to the same starter.");
            press("Close Player Report");
            yield return null;
            ClickStandalone(data.Find("team2/player2/name").GetComponent<Button>());
            foreach (var step in capture("Rival")) yield return step;
            press("Close Player Report");
            yield return null;
            press("Show Game Performance");
            foreach (var step in capture("Performance")) yield return step;
            require(!common.gameObject.activeInHierarchy && panel.Find("Game Performance").gameObject.activeInHierarchy,
                "Show detailed stats without covering the native summary.");
            press("Show Game Performance");
            yield return null;
        }
    }
}
#endif
