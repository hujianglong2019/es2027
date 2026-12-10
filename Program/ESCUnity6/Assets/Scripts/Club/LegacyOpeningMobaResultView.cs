using System;
using System.Collections.Generic;
using System.Globalization;
using ESportsClub.Simulation;
using UnityEngine;
using UnityEngine.UI;
using Starter = ESportsClub.Club.LegacyOpeningMobaResult.PlayerStatistics;

namespace ESportsClub.Club
{
    internal sealed class LegacyOpeningMobaResultView
    {
        private static readonly Color Light = new(0.94f, 0.96f, 1f);
        private static readonly Color Muted = new(0.71f, 0.79f, 0.87f);
        private static readonly Color Panel = new(0.06f, 0.10f, 0.16f, 0.94f);
        private static readonly Color Blue = new(0.39f, 0.76f, 1f);
        private static readonly Color Red = new(1f, 0.53f, 0.47f);
        private static readonly string[] PositionNames = { "上单", "打野", "中单", "下路", "辅助" };

        private readonly GameObject root, tables;
        private readonly Button closeButton, previousGame, nextGame, replay;
        private readonly Text outcome, details, score, oldSave, closeLabel;
        private readonly Text[] teamNames = new Text[2];
        private readonly Text[] teamTotals = new Text[2];
        private readonly PlayerRow[][] rows = new PlayerRow[2][];
        private LegacyOpeningLeague league;
        private IReadOnlyList<LegacyOpeningMobaResult> games;
        private int selectedGame;
        private Action continueSeries;

        internal LegacyOpeningMobaResultView(Transform parent, Font font, Action close,
            Action<LegacyOpeningMobaResult> openReplay)
        {
            var overlay = Rect("MOBA Result", parent, 0, 1, 0, 1);
            root = overlay.gameObject;
            overlay.gameObject.AddComponent<Image>().color = new Color(0.02f, 0.03f, 0.06f, 0.91f);
            // Enable the page controls while the club's other controls are locked.
            overlay.gameObject.AddComponent<CanvasGroup>().ignoreParentGroups = true;
            var content = Rect("Result Panel", overlay, 0.048f, 0.952f, 0.096f, 0.914f);
            content.gameObject.AddComponent<Image>().color = Panel;
            var backdrop = Rect("Match Background", content, 0, 1, 0, 1).gameObject.AddComponent<Image>();
            backdrop.sprite = Resources.Load<Sprite>("UI/BG Match");
            backdrop.color = new Color(0.54f, 0.64f, 0.83f, 0.24f);
            backdrop.raycastTarget = false;
            backdrop.enabled = backdrop.sprite != null;

            outcome = Label("Outcome", content, font, "", 34, 0.33f, 0.67f, 0.85f, 0.99f);
            details = Label("Match Details", content, font, "", 19, 0.18f, 0.82f, 0.78f, 0.86f);
            details.color = Muted;
            score = Label("Match Score", content, font, "", 29, 0.43f, 0.57f, 0.64f, 0.78f);
            (closeButton, closeLabel) = AddButton("Close MOBA Result", content, font, "返回",
                0.89f, 0.978f, 0.886f, 0.964f, () => (continueSeries ?? close)());
            (previousGame, _) = AddButton("Previous Game", content, font, "上一局战报",
                0.025f, 0.145f, 0.78f, 0.855f, () => SelectGame(selectedGame - 1));
            (nextGame, _) = AddButton("Next Game", content, font, "下一局战报",
                0.855f, 0.975f, 0.78f, 0.855f, () => SelectGame(selectedGame + 1));

            (replay, _) = AddButton("Watch MOBA Replay", content, font, "观看录像",
                0.425f, 0.575f, 0.586f, 0.65f, () => openReplay(games[selectedGame]));

            var tableRoot = Rect("Player Statistics", content, 0, 1, 0.035f, 0.58f);
            tables = tableRoot.gameObject;
            oldSave = Label("Team Totals Only", content, font, "旧版赛果仅含队伍统计", 20, 0.05f, 0.95f, 0.28f, 0.47f);
            oldSave.color = Muted;
            for (int side = 0; side < rows.Length; side++)
            {
                bool isBlue = side == 0;
                float left = isBlue ? 0.025f : 0.51f;
                float right = isBlue ? 0.49f : 0.975f;
                teamNames[side] = Label(isBlue ? "Blue Team" : "Red Team", content, font, "", 24,
                    isBlue ? 0.04f : 0.58f, isBlue ? 0.42f : 0.96f, 0.665f, 0.776f);
                teamNames[side].color = isBlue ? Blue : Red;
                teamTotals[side] = Label(isBlue ? "Blue Totals" : "Red Totals", content, font, "", 18,
                    left, right, 0.587f, 0.665f);
                rows[side] = AddPlayerTable(tableRoot, font, isBlue, left, right);
            }
            Close();
        }

        internal bool IsOpen => root.activeSelf;
        internal void Close()
        {
            root.SetActive(false);
            continueSeries = null;
        }

        internal void Show(LegacyOpeningLeague league, LegacyOpeningMobaResult result,
            Action continueMatchDay = null, bool nextFixture = false)
        {
            this.league = league;
            continueSeries = continueMatchDay;
            games = league.GetMobaGames(result.Fixture);
            closeLabel.text = continueMatchDay == null ? "返回" : nextFixture ? "下一场" : "下一局";
            var player = league.GetMatchTeam(result.Fixture.Team1Id);
            var opponent = league.GetMatchTeam(result.Fixture.Team2Id);
            var (blue, red) = league.GetMobaSeriesScore(result.Fixture);
            score.text = FormattableString.Invariant($"{blue} : {red}");
            teamNames[0].text = player.Name;
            teamNames[1].text = opponent.Name;
            previousGame.gameObject.SetActive(games.Count > 1);
            nextGame.gameObject.SetActive(games.Count > 1);
            SelectGame(result.GameNumber - 1);
            root.transform.SetAsLastSibling();
            root.SetActive(true);
            closeButton.Select();
        }

        private void SelectGame(int index)
        {
            if ((uint)index >= games.Count)
                return;
            selectedGame = index;
            previousGame.interactable = index > 0;
            nextGame.interactable = index + 1 < games.Count;
            var result = games[index];
            replay.gameObject.SetActive(result.Replay != null);
            string gameOutcome = result.WinnerSide == 0 ? "胜利" : "失败";
            bool isSeries = result.Fixture.BestOf > 1;
            outcome.text = isSeries ? "本局" + gameOutcome : gameOutcome;
            outcome.color = result.WinnerSide == 0 ? Blue : Red;
            int seconds = result.FinishedTick * LegacyMobaMatchClock.SecondsPerTick;
            string matchType = result.Fixture.IsCup ? league.GetCupMatchLabels(result.Fixture).Round :
                result.Fixture.IsPromotionPlayoff ? result.Fixture.PlayoffName : result.Fixture.IsFriendly ? "友谊赛" : "联赛";
            string reason = result.Reason == LegacyMobaMatchClock.EndReason.NexusDestroyed ? "基地摧毁" : "时间结束";
            string game = isSeries ? FormattableString.Invariant($" 第 {result.GameNumber} 局") : string.Empty;
            details.text = FormattableString.Invariant(
                $"{result.Fixture.Date:yyyy-MM-dd}   ·   {matchType} BO{result.Fixture.BestOf}{game}   ·   {seconds / 60:00}:{seconds % 60:00}   ·   {reason}");
            teamTotals[0].text = FormatTotals(result.Player);
            teamTotals[1].text = FormatTotals(result.Opponent);

            bool hasPlayers = result.Statistics != null;
            tables.SetActive(hasPlayers);
            oldSave.gameObject.SetActive(!hasPlayers);
            if (hasPlayers)
            {
                ShowRows(league, rows[0], result.Statistics.Player);
                ShowRows(league, rows[1], result.Statistics.Opponent);
            }
        }

        private static (Button, Text) AddButton(string name, Transform parent, Font font, string caption,
            float left, float right, float bottom, float top, UnityEngine.Events.UnityAction action)
        {
            var rect = Rect(name, parent, left, right, bottom, top);
            var image = rect.gameObject.AddComponent<Image>();
            image.color = new Color(0.20f, 0.33f, 0.48f);
            var button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            button.onClick.AddListener(action);
            return (button, Label("Label", rect, font, caption, 19, 0, 1, 0, 1));
        }

        private static string FormatTotals(LegacyOpeningMobaResult.TeamTotals totals) =>
            FormattableString.Invariant($"击杀 {totals.Kills}    塔 {totals.Towers}    龙 {totals.Dragons}");

        private static void ShowRows(LegacyOpeningLeague league, PlayerRow[] rows, IReadOnlyList<Starter> stats)
        {
            for (int slot = 0; slot < rows.Length; slot++)
            {
                var player = stats[slot];
                string image = league.DevelopmentRules.GetChampion(player.HeroId).Image;
                rows[slot].Portrait.sprite = LegacyRosterPortraits.ResolveHero(image);
                rows[slot].Name.text = string.IsNullOrWhiteSpace(player.Nickname) ? PositionNames[slot] : player.Nickname;
                rows[slot].Kda.text = FormattableString.Invariant($"{player.Kills}/{player.Deaths}/{player.Assists}");
                rows[slot].LastHits.text = player.LastHits.ToString(CultureInfo.InvariantCulture);
                rows[slot].Gold.text = ((int)player.Gold).ToString("N0", CultureInfo.InvariantCulture);
            }
        }

        private static PlayerRow[] AddPlayerTable(Transform parent, Font font, bool isBlue, float left, float right)
        {
            var table = Rect(isBlue ? "Blue Players" : "Red Players", parent, left, right, 0, 1);
            var header = Rect("Columns", table, 0, 1, 0.855f, 1);
            header.gameObject.AddComponent<Image>().color = isBlue
                ? new Color(0.12f, 0.25f, 0.38f) : new Color(0.37f, 0.17f, 0.20f);
            Label("Hero", header, font, "英雄", 17, 0.01f, 0.17f, 0, 1);
            Label("Player", header, font, "选手", 17, 0.18f, 0.48f, 0, 1, TextAnchor.MiddleLeft);
            Label("KDA", header, font, "K/D/A", 17, 0.49f, 0.66f, 0, 1);
            Label("Last Hits", header, font, "补刀", 17, 0.67f, 0.80f, 0, 1);
            Label("Gold", header, font, "金币", 17, 0.81f, 0.98f, 0, 1);
            var players = new PlayerRow[LegacyOpeningMobaTactics.StarterCount];
            for (int i = 0; i < players.Length; i++)
            {
                const float rowHeight = 0.17f;
                float top = 0.85f - i * rowHeight;
                var rect = Rect($"Player {i + 1}", table, 0, 1, top - rowHeight + 0.006f, top);
                rect.gameObject.AddComponent<Image>().color = i % 2 == 0
                    ? new Color(0.09f, 0.15f, 0.22f) : new Color(0.13f, 0.19f, 0.27f);
                players[i] = new PlayerRow(rect, font);
            }
            return players;
        }

        private readonly struct PlayerRow
        {
            internal readonly Image Portrait;
            internal readonly Text Name, Kda, LastHits, Gold;

            internal PlayerRow(Transform parent, Font font)
            {
                Portrait = Rect("Hero Portrait", parent, 0.017f, 0.164f, 0.1f, 0.9f).gameObject.AddComponent<Image>();
                Portrait.preserveAspect = true;
                Portrait.raycastTarget = false;
                Name = Label("Name", parent, font, "", 18, 0.18f, 0.48f, 0, 1, TextAnchor.MiddleLeft);
                Kda = Label("KDA", parent, font, "", 18, 0.49f, 0.66f, 0, 1);
                LastHits = Label("Last Hits", parent, font, "", 18, 0.67f, 0.80f, 0, 1);
                Gold = Label("Gold", parent, font, "", 18, 0.81f, 0.98f, 0, 1);
            }
        }

        private static RectTransform Rect(string name, Transform parent, float left, float right, float bottom, float top)
        {
            var rect = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
            rect.SetParent(parent, false);
            rect.anchorMin = new Vector2(left, bottom);
            rect.anchorMax = new Vector2(right, top);
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            return rect;
        }

        private static Text Label(string name, Transform parent, Font font, string text, int size, float left, float right,
            float bottom, float top, TextAnchor alignment = TextAnchor.MiddleCenter)
        {
            var label = Rect(name, parent, left, right, bottom, top).gameObject.AddComponent<Text>();
            label.font = font;
            label.fontSize = size;
            label.color = Light;
            label.alignment = alignment;
            label.supportRichText = false;
            label.resizeTextForBestFit = true;
            label.resizeTextMinSize = 12;
            label.resizeTextMaxSize = size;
            label.raycastTarget = false;
            label.text = text;
            return label;
        }
    }
}
