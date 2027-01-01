#if ES2027_STANDALONE_CHECK && UNITY_STANDALONE_WIN && !UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace ESportsClub.Club
{
    public sealed partial class LegacyOpeningPreview
    {
        private IEnumerable InspectReportPlayers(IReadOnlyList<LegacyOpeningMobaResult> games, Action<string> press, Func<string, Button> button,
            Func<string, IEnumerable> capture, Action<bool, string> require, Action<Text> singleLine)
        {
            var game = games[^1];
            var panel = button("Close MOBA Result").transform.parent;
            var card = panel.Find("Game MVP/Game " + game.GameNumber);
            var common = panel.Find("MOBA Scoreboard/Common");
            require(card.Find("Head/head").GetComponent<Image>().sprite == common.Find("MVP/Head/head").GetComponent<Image>().sprite &&
                card.Find("nickName").GetComponent<Text>().text == common.Find("MVP/Head/name").GetComponent<Text>().text,
                "The game card must use the actual winning player's portrait and nickname.");
            for (int i = 0; i < games.Count; i++)
            {
                var result = games[i];
                var tile = panel.Find("Game MVP/Game " + (i + 1));
                var stats = result.Statistics;
                int side = result.WinnerSide;
                var winner = (side == 0 ? stats.Player : stats.Opponent)[stats.MvpSlot(side)];
                require(tile.gameObject.activeInHierarchy && tile.GetComponent<Button>().IsInteractable() &&
                    tile.Find("nickName").GetComponent<Text>().text == winner.Nickname &&
                    tile.Find("Head/head").GetComponent<Image>().sprite != null, "Show every game's winning starter.");
                var corners = new Vector3[4];
                ((RectTransform)tile).GetWorldCorners(corners);
                require(corners[0].x >= 0 && corners[0].y >= 0 && corners[2].x <= Screen.width && corners[2].y <= Screen.height,
                    "Keep every MVP card inside the Player window.");
                foreach (var field in new[] { "dk/MVP", "nickName", "Team", "Hero", "MvpKDA/Rating/Value" })
                    singleLine(tile.Find(field).GetComponent<Text>());
            }
            if (games.Count == 5)
            {
                var left = panel.Find("Game MVP/Game 1/nickName").GetComponent<Text>();
                var right = card.Find("nickName").GetComponent<Text>();
                string first = left.text, last = right.text;
                try
                {
                    left.text = "MidnightChampion";
                    right.text = "挑战者联盟首发选手";
                    foreach (var step in capture("LongNames")) yield return step;
                    singleLine(left);
                    singleLine(right);
                }
                finally
                {
                    left.text = first;
                    right.text = last;
                }
                foreach (var step in InspectSupportChange(games, panel, press, capture, require)) yield return step;
            }
            ClickStandalone(card.GetComponent<Button>());
            foreach (var step in capture("CardStats")) yield return step;
            require(panel.Find("Game Performance").gameObject.activeInHierarchy,
                "Clicking an MVP card should select the same game's detailed numbers.");
            press("Show Game Performance");
            yield return null;
            var data = common.Find("Statistics");
            ClickStandalone(data.Find("team1/player1/name").GetComponent<Button>());
            yield return null;
            var own = panel.parent.Find("MOBA Report Player/Profiles/Current Player");
            ClickStandalone(own.GetComponentInChildren<LegacyOpeningPlayerDetail>().TutorialAbilityTab);
            yield return null;
            Canvas.ForceUpdateCanvases();
            var pool = own.GetComponentInChildren<LegacyOpeningHeroPool>();
            require(pool != null, "The ability tab must include the starter's hero pool.");
            var scroll = pool.GetComponentInParent<ScrollRect>();
            scroll.StopMovement();
            scroll.verticalNormalizedPosition = 0;
            foreach (var step in capture("ProfileBottom")) yield return step;
            ClickStandalone(pool.transform.Find("DetailBtn").GetComponent<Button>());
            foreach (var step in capture("HeroPool")) yield return step;
            var picker = home.GetComponentInChildren<LegacyOpeningMobaPickSelector>();
            require(picker != null && picker.name == "Report Hero Pool", "Open this starter's full hero pool.");
            ClickStandalone(picker.GetComponentsInChildren<Button>().Single(b => b.name == "btnOK"));
            yield return null;
            require(own.gameObject.activeInHierarchy && !picker.gameObject.activeSelf, "Return to the selected starter.");
            press("Close Player Report");
            yield return null;
            ClickStandalone(data.Find("team2/player2/name").GetComponent<Button>());
            yield return null;
            int rivalId = game.Statistics.Opponent[1].MemberId;
            bool followed = league.ContractMarket.IsFollowed(rivalId);
            press("Follow Match Player");
            foreach (var step in capture("Followed")) yield return step;
            require(league.ContractMarket.IsFollowed(rivalId) != followed, "Follow the actual opposing jungler.");
            press("Follow Match Player");
            yield return null;
            require(league.ContractMarket.IsFollowed(rivalId) == followed, "Restore the prior follow preference.");
            press("Watch Player Replay");
        }

        private IEnumerable InspectSupportChange(IReadOnlyList<LegacyOpeningMobaResult> games, Transform panel,
            Action<string> press, Func<string, IEnumerable> capture, Action<bool, string> require)
        {
            var support = panel.Find("MOBA Scoreboard/Common/Statistics/team1/player5/name");
            int substitute = games[2].Statistics.Player[4].MemberId;
            int starter = games[3].Statistics.Player[4].MemberId;
            require(starter != substitute && games[4].Statistics.Player[4].MemberId == starter,
                "The BO5 sample must rotate Support for game three only.");
            void CheckAppearance(int game)
            {
                var page = panel.parent.Find("MOBA Report Player/Profiles/Game Player");
                var player = games[game - 1].Statistics.Player[4];
                require(page.Find("Appearance/nickName").GetComponent<Text>().text == player.Nickname &&
                    page.Find("Watch Player Replay").GetComponent<Button>().IsInteractable() == games[game - 1].CanReplay,
                    "Use the selected game's actual Support and replay.");
                for (int i = 0; i < games.Count; i++)
                {
                    bool played = games[i].Statistics.Player.Any(p => p.MemberId == player.MemberId);
                    require(page.Find("Appearance " + (i + 1)).GetComponent<Button>().IsInteractable() ==
                        (played && i + 1 != game), "A player cannot jump to a game they sat out.");
                }
            }

            ClickStandalone(panel.Find("Game MVP/Game 3").GetComponent<Button>());
            yield return null;
            press("Show Game Performance");
            yield return null;
            ClickStandalone(support.GetComponent<Button>());
            foreach (var step in capture("BenchAppearance")) yield return step;
            CheckAppearance(3);
            press("Close Player Report");
            yield return null;
            press("Next Game");
            yield return null;
            ClickStandalone(support.GetComponent<Button>());
            yield return null;
            CheckAppearance(4);
            press("Appearance 5");
            foreach (var step in capture("StarterReturn")) yield return step;
            CheckAppearance(5);
            press("Close Player Report");
            yield return null;
            press("Show Match Morale");
            foreach (var step in capture("Morale")) yield return step;
            var rows = panel.Find("Match Morale").GetComponentsInChildren<Button>();
            var receipt = league.MobaMoraleRows(games[^1].Fixture).ToArray();
            require(rows.Length == receipt.Length && receipt.Length == 6,
                "The five starters and the reserve must each have one morale row.");
            for (int i = 0; i < receipt.Length; i++)
            {
                var row = rows[i].transform;
                var change = receipt[i].Change;
                var mood = row.Find("morale");
                require(row.Find("Label").GetComponent<Text>().text == receipt[i].Name && change.hasMood &&
                    mood.gameObject.activeInHierarchy &&
                    mood.Find("Org").GetComponent<Image>().sprite == LegacyOpeningPlayerCardArt.EmotionIcon(change.beforeMood, false, false) &&
                    mood.GetComponent<Image>().sprite == LegacyOpeningPlayerCardArt.EmotionIcon(change.afterMood, false, false) &&
                    mood.Find("EmotionOrg/Type").GetComponent<Text>().text == LegacyOpeningTeamRelations.MoodName(change.beforeMood) &&
                    mood.Find("EmotionNow/Type").GetComponent<Text>().text == LegacyOpeningTeamRelations.MoodName(change.afterMood),
                    "Use the recorded participant and the two historical moods, even if the lineup changed.");
            }
            var reserve = rows.Single(item =>
            {
                string label = item.transform.Find("First appearance").GetComponent<Text>().text;
                return label.StartsWith("Game 3", StringComparison.Ordinal) || label.StartsWith("第3局", StringComparison.Ordinal);
            });
            ClickStandalone(reserve);
            yield return null;
            press("Show Match Morale");
            foreach (var step in capture("ReserveScore")) yield return step;
            require(support.GetComponent<Text>().text == games[2].Statistics.Player[4].Nickname,
                "A benched player's morale row must lead to the first game they played.");
            press("Show Game MVP");
            yield return null;
        }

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
                CheckScoreboard(games[^2]);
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
            var performance = panel.Find("Game Performance");
            for (int side = 1; side <= 2; side++)
                for (int slot = 1; slot <= 5; slot++)
                    singleLine(performance.Find($"team{side}/player{slot}/name").GetComponent<Text>());
            press("Show Game Performance");
            yield return null;
        }
    }
}
#endif
