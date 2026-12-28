using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using ESportsClub.Simulation;
using UnityEngine;
using UnityEngine.UI;
using static ESportsClub.Club.LegacyTitleGameSettings;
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

        private enum Page { Summary, Performance, Morale, Mvp }
        internal enum Review { Replay, Economy, Statistics }

        private readonly GameObject root, tables;
        private readonly CanvasGroup panelInput;
        private readonly RectTransform finalReview;
        private readonly Transform reviewControls;
        private readonly Button economy, damage, goldTab, damageTab, reportTab;
        private readonly Text reviewTime;
        private LegacyOpeningMobaSpectatorDetails finalDetails;
        private Button reviewSource;
        private readonly Button performanceToggle;
        private readonly Text performanceCaption;
        private readonly RectTransform performance;
        private readonly Text performanceLegend;
        private readonly RectTransform[] performanceTeams = new RectTransform[2];
        private readonly LegacyOpeningMobaDraftBoard heroNames;
        private Page page;
        private readonly Button mvpToggle;
        private readonly Text mvpCaption, mvpHint;
        private readonly RectTransform mvpPanel;
        private readonly List<RectTransform> mvpCards = new();
        private readonly RectTransform moralePanel;
        private readonly Button moraleToggle;
        private readonly Text moraleCaption, moraleHeading;
        private readonly List<(Button Button, Text Name, Text First, Text Change)> moraleRows = new();
        private readonly Button closeButton, backButton, previousGame, nextGame, replay;
        private readonly Text outcome, details, score, oldSave, closeLabel;
        private readonly Text replayError, upcoming;
        private readonly Text[] teamNames = new Text[2];
        private readonly Text[] teamTotals = new Text[2];
        private readonly PlayerRow[][] rows = new PlayerRow[2][];
        private LegacyOpeningLeague league;
        private IReadOnlyList<LegacyOpeningMobaResult> games;
        private int selectedGame;
        private readonly Action refreshCaptions;
        private Action continueSeries;
        private readonly Action<LegacyOpeningMobaResult, Review> play;
        private DateTime profileDate;
        private Action saveFollows;
        private RectTransform playerOverlay;
        private Button playerReplay, playerSource;
        internal int ReplayPlayer { get; private set; } = -1;

        internal void BindProfiles(DateTime day, Action save)
        {
            profileDate = day;
            saveFollows = save;
        }

        internal LegacyOpeningMobaResultView(Transform parent, Font font, Action close,
            Action<LegacyOpeningMobaResult, Review> openReplay)
        {
            play = openReplay;
            var overlay = Rect("MOBA Result", parent, 0, 1, 0, 1);
            root = overlay.gameObject;
            overlay.gameObject.AddComponent<Image>().color = new Color(0.02f, 0.03f, 0.06f, 0.91f);
            // Enable the page controls while the club's other controls are locked.
            overlay.gameObject.AddComponent<CanvasGroup>().ignoreParentGroups = true;
            var content = Rect("Result Panel", overlay, 0.048f, 0.952f, 0.096f, 0.914f);
            panelInput = content.gameObject.AddComponent<CanvasGroup>();
            content.gameObject.AddComponent<Image>().color = Panel;
            var backdrop = Rect("Match Background", content, 0, 1, 0, 1).gameObject.AddComponent<Image>();
            backdrop.sprite = Resources.Load<Sprite>("UI/BG Match");
            backdrop.color = new Color(0.54f, 0.64f, 0.83f, 0.24f);
            backdrop.raycastTarget = false;
            backdrop.enabled = backdrop.sprite != null;

            outcome = Label("Outcome", content, font, "", 34, 0.33f, 0.67f, 0.85f, 0.99f);
            details = Label("Match Details", content, font, "", 19, 0.317f, 0.717f, 0.78f, 0.855f);
            details.color = Muted;
            score = Label("Match Score", content, font, "", 29, 0.43f, 0.57f, 0.64f, 0.78f);
            (closeButton, closeLabel) = AddButton("Close MOBA Result", content, font, Localize("返回", "Back"),
                0.85f, 0.978f, 0.886f, 0.964f, () => (continueSeries ?? close)());
            (backButton, _) = AddButton("Leave MOBA Result", content, font, "返回",
                0.025f, 0.145f, 0.886f, 0.964f, () => close());
            upcoming = Label("Upcoming MOBA Game", content, font, "", 16, 0.675f, 0.845f, 0.862f, 0.995f);
            (previousGame, _) = AddButton("Previous Game", content, font, "上一局战报",
                0.025f, 0.145f, 0.78f, 0.855f, () => SelectGame(selectedGame - 1));
            (nextGame, _) = AddButton("Next Game", content, font, "下一局战报",
                0.855f, 0.975f, 0.78f, 0.855f, () => SelectGame(selectedGame + 1));

            (replay, _) = AddButton("Watch MOBA Replay", content, font, "观看录像",
                0.44f, 0.56f, 0.586f, 0.65f, () => openReplay(games[selectedGame], Review.Replay));
            // MobaUIController.GameEnd keeps the chart buttons and enables Btn_GameResult.
            finalReview = Rect("Final Review", overlay, 0, 1, 0, 1);
            finalReview.gameObject.SetActive(false);
            reviewControls = UnityEngine.Object.Instantiate(Resources.Load<GameObject>("UI/Club/moba_spectator_controls"),
                finalReview, false).transform;
            reviewControls.name = "UIMobaGameController";
            var bar = reviewControls.Find("bg");
            // GameEndCover blocks the original tactic/play/speed area only. Also block keyboard submission.
            bar.Find("GameEndCover").gameObject.SetActive(true);
            foreach (string path in new[] { "Btn_Play", "Btn_PlaySpeed", "BTN/Btn_Tactic" })
            {
                var locked = bar.Find(path).GetComponent<Button>();
                locked.transition = Selectable.Transition.None;
                locked.interactable = false;
            }
            bar.Find("Btn_Finish").gameObject.SetActive(false);
            bar.Find("PauseText").gameObject.SetActive(false);
            goldTab = bar.Find("BTN/Btn_Economic").GetComponent<Button>();
            damageTab = bar.Find("BTN/Btn_Statistic").GetComponent<Button>();
            reportTab = bar.Find("BTN/Btn_GameResult").GetComponent<Button>();
            reportTab.gameObject.SetActive(true);
            economy = ChartButton(goldTab, Review.Economy, 0.363f, 0.435f);
            damage = ChartButton(damageTab, Review.Statistics, 0.565f, 0.637f);
            goldTab.onClick.AddListener(() => SwitchChart(Review.Economy));
            damageTab.onClick.AddListener(() => SwitchChart(Review.Statistics));
            reportTab.onClick.AddListener(CloseFinalReview);
            reviewTime = Label("Game Time", bar, font, "", 24, 0.865f, 0.99f, 0, 1, TextAnchor.MiddleRight);

            Button ChartButton(Button source, Review chart, float left, float right)
            {
                var button = UnityEngine.Object.Instantiate(source, content, false);
                button.name = source.name;
                var rect = (RectTransform)button.transform;
                rect.anchorMin = new Vector2(left, 0.586f);
                rect.anchorMax = new Vector2(right, 0.65f);
                rect.offsetMin = rect.offsetMax = Vector2.zero;
                var text = (RectTransform)rect.Find("Text");
                text.anchorMin = Vector2.zero;
                text.anchorMax = Vector2.one;
                text.offsetMin = text.offsetMax = Vector2.zero;
                button.onClick.AddListener(() => openReplay(games[selectedGame], chart));
                return button;
            }
            replayError = Label("MOBA Replay Error", content, font, "", 16, 0.365f, 0.635f, 0.586f, 0.65f);
            replayError.color = Red;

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
                    isBlue ? left : 0.64f, isBlue ? 0.36f : right, 0.587f, 0.665f);
                rows[side] = AddPlayerTable(tableRoot, font, isBlue, left, right);
                for (int slot = 0; slot < rows[side].Length; slot++)
                    BindPlayer(rows[side][slot].Name, side, slot);
            }
            performance = Rect("Game Performance", content, 0.025f, 0.975f, 0.01f, 0.58f);
            performanceLegend = Label("Legend", performance, font, "", 15, 0, 1, 0, 0.062f);
            heroNames = Resources.Load<LegacyOpeningMobaDraftBoard>("UI/Club/moba_active_draft");
            (performanceToggle, performanceCaption) = AddButton("Show Game Performance", content, font, "",
                0.157f, 0.31f, 0.78f, 0.855f, () => ShowPage(page == Page.Performance ? Page.Summary : Page.Performance));
            (moraleToggle, moraleCaption) = AddButton("Show Match Morale", content, font, "",
                0.157f, 0.315f, 0.886f, 0.964f, () => ShowPage(page == Page.Morale ? Page.Summary : Page.Morale));
            moralePanel = Rect("Match Morale", content, 0.025f, 0.975f, 0.035f, 0.58f);
            moraleHeading = Label("Rule", moralePanel, font, "", 18, 0, 1, 0.83f, 1);
            (mvpToggle, mvpCaption) = AddButton("Show Game MVP", content, font, "",
                0.725f, 0.845f, 0.78f, 0.855f, () => ShowPage(page == Page.Mvp ? Page.Summary : Page.Mvp));
            mvpPanel = Rect("Game MVP", content, 0.02f, 0.98f, 0.02f, 0.57f);
            mvpHint = Label("Hint", mvpPanel, font, "", 16, 0, 1, 0, 0.105f);
            refreshCaptions = BindCaptions(root);
            Close();
        }

        internal bool IsOpen => root.activeSelf;
        internal bool Displays(LegacyOpeningMobaResult result) =>
            IsOpen && games != null && (uint)selectedGame < games.Count && games[selectedGame] == result;

        internal bool ReviewOpen => finalReview.gameObject.activeSelf;

        internal void SetWatchingReplay(bool watching, bool finalOnly = false)
        {
            root.GetComponent<CanvasGroup>().interactable = !watching;
            if (playerOverlay != null)
                playerOverlay.gameObject.SetActive(!watching);
            if (watching && finalOnly)
            {
                SetReviewButtons(false);
                replayError.color = Light;
                replayError.text = Localize("正在核验本局录像…", "Checking this game's replay…");
                replayError.gameObject.SetActive(true);
            }
            else if (!watching && IsOpen && replayError.gameObject.activeSelf)
            {
                replayError.gameObject.SetActive(false);
                SetReviewButtons(games[selectedGame].CanReplay);
            }
            if (!watching && IsOpen && playerOverlay != null)
                playerReplay.Select();
            else if (!watching && IsOpen && replay.gameObject.activeSelf)
                replay.Select();
        }

        private void SetReviewButtons(bool visible)
        {
            replay.gameObject.SetActive(visible);
            economy.gameObject.SetActive(visible);
            damage.gameObject.SetActive(visible);
        }

        internal void ShowFinalReview(Review chart, LegacyOpeningMobaMatchInput input, LegacyMobaLiveFrame final)
        {
            reviewSource = chart == Review.Economy ? economy : damage;
            panelInput.interactable = false;
            panelInput.alpha = 0;
            finalReview.gameObject.SetActive(true);
            reviewControls.localScale = new Vector3(finalReview.rect.width / 1920, finalReview.rect.height / 1080, 1);
            string time = FormattableString.Invariant($"{final.GameSeconds / 60:00}:{final.GameSeconds % 60:00}");
            reviewTime.text = Localize($"第 {input.GameNumber} 局 · 终场 {time}", $"Game {input.GameNumber} · Final {time}");
            finalDetails = new LegacyOpeningMobaSpectatorDetails(finalReview, score.font, league, input, final);
            finalDetails.Closed += CloseFinalReview;
            SwitchChart(chart);
        }

        private void SwitchChart(Review chart)
        {
            if (!ReviewOpen || finalDetails == null)
                return;
            bool gold = chart == Review.Economy;
            if (gold)
                finalDetails.ShowEconomy();
            else
                finalDetails.ShowStatistics();
            goldTab.interactable = !gold;
            damageTab.interactable = gold;
            reviewControls.SetAsLastSibling();
        }

        private void CloseFinalReview()
        {
            if (!ReviewOpen)
                return;
            finalDetails?.CloseOverlay();
            finalDetails = null;
            finalReview.gameObject.SetActive(false);
            panelInput.interactable = true;
            panelInput.alpha = 1;
            if (IsOpen)
                reviewSource.Select();
        }

        internal void ShowReplayResult(LegacyOpeningMobaResult result)
        {
            if (Displays(result) && playerOverlay == null)
                ShowPage(result.Statistics == null ? Page.Summary : Page.Performance);
        }

        internal void Close()
        {
            root.SetActive(false);
            ClosePlayer();
            CloseFinalReview();
            continueSeries = null;
        }

        internal void Show(LegacyOpeningLeague league, LegacyOpeningMobaResult result,
            Action continueMatchDay, string continueCaption)
        {
            ClosePlayer();
            refreshCaptions();
            Caption(economy, Localize("经济", "Gold"));
            Caption(damage, Localize("伤害", "Damage"));
            Caption(goldTab, Localize("经济", "Gold"));
            Caption(damageTab, Localize("伤害统计", "Damage stats"));
            Caption(reportTab, Localize("比赛结果", "Game result"));
            Caption(reviewControls.Find("bg/BTN/Btn_Tactic").GetComponent<Button>(), Localize("战术暂停", "Tactical pause"));

            void Caption(Button button, string value)
            {
                var label = button.transform.Find("Text").GetComponent<Text>();
                label.font = score.font;
                label.resizeTextForBestFit = true;
                label.resizeTextMinSize = 12;
                label.resizeTextMaxSize = button.transform.parent == panelInput.transform ? 19 : 24;
                label.text = value;
            }
            this.league = league;
            continueSeries = continueMatchDay;
            backButton.gameObject.SetActive(continueSeries != null);
            upcoming.text = string.Empty;
            games = league.GetMobaGames(result.Fixture);
            closeLabel.text = continueCaption ?? Localize("返回", "Back");
            var player = league.GetMatchTeam(result.Fixture.Team1Id);
            var opponent = league.GetMatchTeam(result.Fixture.Team2Id);
            teamNames[0].text = player.Name;
            teamNames[1].text = opponent.Name;
            previousGame.gameObject.SetActive(games.Count > 1);
            nextGame.gameObject.SetActive(games.Count > 1);
            page = Page.Summary;
            SelectGame(result.GameNumber - 1);
            root.transform.SetAsLastSibling();
            root.SetActive(true);
            closeButton.Select();
        }

        internal void ShowUpcoming(LegacyOpeningLeague.PlayerFixture fixture, string requirement)
        {
            int game = league.GetNextMobaGameNumber(fixture);
            string opponent = league.GetMatchTeam(fixture.Team2Id).Name;
            string progress = fixture.BestOf == 1 ? fixture.Date.ToString("HH:mm", CultureInfo.InvariantCulture) :
                Localize($"第{game}/{fixture.BestOf}局", $"Game {game}/{fixture.BestOf}");
            upcoming.text = opponent + "\n" + progress + (requirement == null ? "" : "\n" + requirement);
        }

        internal void ReportReplayFailure(LegacyOpeningMobaResult result)
        {
            if (!Displays(result))
                return;
            ClosePlayer();
            CloseFinalReview();
            SetReviewButtons(false);
            replayError.color = Red;
            replayError.text = Localize("录像无法复现本局，已保留战报。", "Replay unavailable. The scorecard is unchanged.");
            replayError.gameObject.SetActive(true);
            closeButton.Select();
        }

        private void SelectGame(int index)
        {
            if ((uint)index >= games.Count)
                return;
            CloseFinalReview();
            selectedGame = index;
            previousGame.interactable = index > 0;
            nextGame.interactable = index + 1 < games.Count;
            var result = games[index];
            replayError.gameObject.SetActive(false);
            SetReviewButtons(result.CanReplay);
            string gameOutcome = result.WinnerSide == 0 ? Localize("胜利", "Victory") : Localize("失败", "Defeat");
            bool isSeries = result.Fixture.BestOf > 1;
            var (blue, red) = league.GetMobaScoreThrough(result.Fixture, result.GameNumber);
            score.text = FormattableString.Invariant($"{blue} : {red}");
            outcome.text = isSeries ? Localize("本局", "Game · ") + gameOutcome : gameOutcome;
            if (isSeries && league.GetMobaResult(result.Fixture) == result)
                outcome.text += result.WinnerSide == 0 ? Localize(" · 系列赛获胜", " · Series won")
                    : Localize(" · 系列赛失利", " · Series lost");
            outcome.color = result.WinnerSide == 0 ? Blue : Red;
            int seconds = result.FinishedTick * LegacyMobaMatchClock.SecondsPerTick;
            string matchType = result.Fixture.IsCup ? league.GetCupMatchLabels(result.Fixture).Round :
                result.Fixture.IsPromotionPlayoff ? result.Fixture.PlayoffName : result.Fixture.IsFriendly ? Localize("友谊赛", "Friendly") : Localize("联赛", "League");
            bool imported = result.Reason == LegacyMobaMatchClock.EndReason.OriginalRecord;
            string reason = imported ? Localize("原版战绩", "Original result") :
                result.Reason == LegacyMobaMatchClock.EndReason.NexusDestroyed ? Localize("基地摧毁", "Nexus destroyed") : Localize("时间结束", "Time limit");
            string game = isSeries ? Localize($" 第 {result.GameNumber} 局", $" Game {result.GameNumber}") : string.Empty;
            details.text = FormattableString.Invariant(
                $"{FormatDate(result.Fixture.Date)}   ·   {matchType} BO{result.Fixture.BestOf}{game}   ·   {seconds / 60:00}:{seconds % 60:00}   ·   {reason}");
            string Totals(LegacyOpeningMobaResult.TeamTotals team) => imported
                ? Localize($"击杀 {team.Kills}", $"Kills {team.Kills}") : FormatTotals(team);
            teamTotals[0].text = Totals(result.Player);
            teamTotals[1].text = Totals(result.Opponent);

            bool hasPlayers = result.Statistics != null;
            moraleToggle.gameObject.SetActive(games[^1].MatchMorale.Length > 0);
            performanceToggle.gameObject.SetActive(hasPlayers);
            mvpToggle.gameObject.SetActive(games.Any(g => g.Statistics != null));
            ShowPage(page == Page.Mvp || hasPlayers && page == Page.Performance ? page : Page.Summary);
            if (hasPlayers)
            {
                ShowRows(league, rows[0], result.Statistics.Player);
                ShowRows(league, rows[1], result.Statistics.Opponent);
            }
        }

        // UIMobaGameEndResult/Common/Statistics. The template retains the original column anchors
        // as fractions of the 1241-unit row so that both teams fit the resizable report.
        private RectTransform PerformanceTeam(int side)
        {
            if (performanceTeams[side] != null)
                return performanceTeams[side];

            var template = Resources.Load<GameObject>("UI/Club/moba_result_team");
            var team = (RectTransform)UnityEngine.Object.Instantiate(template, performance, false).transform;
            team.name = side == 0 ? "team1" : "team2";
            float bottom = side == 0 ? 0.54f : 0.065f;
            team.anchorMin = new Vector2(0, bottom);
            team.anchorMax = new Vector2(1, bottom + 0.46f);
            foreach (var text in team.GetComponentsInChildren<Text>(true))
                text.font = performanceLegend.font;
            var first = (RectTransform)team.Find("player1");
            for (int i = 1; i < LegacyOpeningMobaTactics.StarterCount; i++)
            {
                var row = UnityEngine.Object.Instantiate(first, team, false);
                row.name = $"player{i + 1}";
                var offset = new Vector2(0, i / 6f);
                row.anchorMin = first.anchorMin - offset;
                row.anchorMax = first.anchorMax - offset;
            }
            performanceTeams[side] = team;
            for (int slot = 0; slot < LegacyOpeningMobaTactics.StarterCount; slot++)
                BindPlayer(team.Find($"player{slot + 1}/name").GetComponent<Text>(), side, slot);
            return team;
        }

        private void ShowPerformance(LegacyOpeningMobaResult game)
        {
            var stats = game.Statistics;
            var players = stats.Player.Concat(stats.Opponent).ToArray();
            int perTeam = stats.Player.Count;
            int mvp = game.WinnerSide * perTeam + stats.MvpSlot(game.WinnerSide);
            int gold = Leader(p => p.Gold), lastHits = Leader(p => p.LastHits), rating = Leader(p => p.Rating);
            int dealt = Leader(p => p.DamageDealt), taken = Leader(p => p.DamageTaken);
            // UIEmailContentGameEndResultStat includes every tie for K/D/A, unlike the other columns.
            int kills = players.Max(p => p.Kills), deaths = players.Min(p => p.Deaths), assists = players.Max(p => p.Assists);
            performanceLegend.text = Localize("点姓名查看选手 · 黄色为最高值，死亡取最低 · MVP 来自胜方",
                "Select a name for details · Yellow marks highs or fewest deaths · MVP from winning team") +
                (players[0].HasDamage ? "" : Localize(" · — 表示未记录伤害", " · — means damage was not recorded"));

            for (int side = 0; side < 2; side++)
            {
                var team = PerformanceTeam(side);
                var header = team.Find("title");
                Text Heading(string key) => header.Find(key).GetComponent<Text>();
                var club = league.GetMatchTeam(side == 0 ? game.Fixture.Team1Id : game.Fixture.Team2Id);
                var icon = team.Find("clubicon1");
                LegacyClubBadgeView.BindOriginal(icon).ShowNamedBadge(club.Name, club.BadgeFigure, league.IdentityEditConfig.Colors);
                icon.Find("name").GetComponent<Text>().color = side == 0 ? Blue : Red;
                Heading("Kill").text = Localize("击杀", "K");
                Heading("Death").text = Localize("死亡", "D");
                Heading("A").text = Localize("助攻", "A");
                Heading("Chamption").text = Localize("英雄", "Hero");
                Heading("Eco").text = Localize("金币", "Gold");
                Heading("LastHit").text = Localize("补刀", "Last hits");
                Heading("Output").text = Localize("伤害输出", "Damage dealt");
                Heading("Sufferdamage").text = Localize("承受伤害", "Damage taken");
                Heading("Rating").text = Localize("评分", "Rating");

                for (int slot = 0; slot < perTeam; slot++)
                {
                    int index = side * perTeam + slot;
                    var player = players[index];
                    var row = team.Find($"player{slot + 1}");
                    var champion = league.DevelopmentRules.GetChampion(player.HeroId);
                    row.Find("HeroIcon").GetComponent<Image>().sprite = LegacyRosterPortraits.ResolveHero(champion.Image);
                    string nickname = string.IsNullOrWhiteSpace(player.Nickname)
                        ? LegacyMobaEnglish.LaneNames(PositionNames)[slot] : player.Nickname;
                    Cell("name", index == mvp ? "MVP · " + nickname : nickname);
                    Cell("k", Number(player.Kills), player.Kills == kills ? index : -1);
                    Cell("d", Number(player.Deaths), player.Deaths == deaths ? index : -1);
                    Cell("a", Number(player.Assists), player.Assists == assists ? index : -1);
                    Cell("HeroName", heroNames.Localize(champion.NameKey));
                    Cell("Eco", Number(player.Gold), gold);
                    Cell("LastHit", Number(player.LastHits), lastHits);
                    Cell("OutPut", player.HasDamage ? Number(player.DamageDealt) : "—", player.HasDamage ? dealt : -1);
                    Cell("Suffer", player.HasDamage ? Number(player.DamageTaken) : "—", player.HasDamage ? taken : -1);
                    Cell("Rating", player.Rating.ToString("0.00", CultureInfo.InvariantCulture), rating);

                    void Cell(string column, string value, int leader = -1)
                    {
                        var text = row.Find(column).GetComponent<Text>();
                        text.text = value;
                        text.color = column == "name" ? Blue : index == leader ? Color.yellow : Color.white;
                    }
                }
            }

            static string Number(float value) => ((int)value).ToString("N0", CultureInfo.InvariantCulture);

            // SimUIMobaGameEndResultStat compares unrounded values in blue then red lane order.
            int Leader(Func<Starter, float> value)
            {
                int best = 0;
                for (int i = 1; i < players.Length; i++)
                    if (value(players[i]) > value(players[best]))
                        best = i;
                return best;
            }
        }

        // UIEmailContentGameEndResultStatItem links to TeamMember by ID, never by today's starting slot.
        private void BindPlayer(Text name, int side, int slot)
        {
            name.raycastTarget = true;
            name.supportRichText = false;
            name.color = Blue;
            var button = name.gameObject.AddComponent<Button>();
            button.targetGraphic = name;
            button.onClick.AddListener(() => OpenPlayer(side, slot, button));
        }

        private void ClosePlayer()
        {
            if (playerOverlay == null)
                return;
            playerOverlay.gameObject.SetActive(false);
            playerOverlay.name = "Closing Report Player";
            UnityEngine.Object.Destroy(playerOverlay.gameObject);
            playerOverlay = null;
            ReplayPlayer = -1;
            panelInput.interactable = true;
            if (IsOpen && playerSource != null)
                playerSource.Select();
            playerSource = playerReplay = null;
        }

        private void OpenPlayer(int side, int slot, Button source)
        {
            if (playerOverlay != null || !source.IsInteractable() || !source.isActiveAndEnabled ||
                games[selectedGame].Statistics == null)
                return;
            IReadOnlyList<Starter> Lineup(LegacyOpeningMobaResult game) =>
                side == 0 ? game.Statistics?.Player : game.Statistics?.Opponent;
            int id = Lineup(games[selectedGame])[slot].MemberId;
            var day = profileDate == default ? games[selectedGame].Fixture.Date.Date : profileDate;
            var own = id > 0 ? league.AllPlayerMembers.FirstOrDefault(member => member.Id == id) : null;
            var rival = own == null && id > 0 ? league.FindScoutingRival(id, day) : null;
            var overlay = playerOverlay = Rect("MOBA Report Player", root.transform, 0, 1, 0, 1);
            overlay.gameObject.AddComponent<Image>().color = new Color(0, 0, 0, .85f);
            panelInput.interactable = false;
            playerSource = source;
            var body = Rect("Profiles", overlay, 0, 1, 0, 1);
            body.gameObject.AddComponent<CanvasGroup>();
            var font = score.font;
            var template = Resources.Load<GameObject>("UI/Club/fps_lineup_profile_frame");
            var snapshot = (RectTransform)UnityEngine.Object.Instantiate(template, body, false).transform;
            snapshot.name = "Game Player";
            snapshot.gameObject.SetActive(true);
            var title = snapshot.Find("Title/Text").GetComponent<Text>();
            title.resizeTextForBestFit = true;
            title.resizeTextMinSize = 14;
            title.resizeTextMaxSize = title.fontSize;
            title.text = Localize("逐局表现", "Game performance");
            var close = LegacyOpeningCareerMenu.Bind(snapshot, "Btn_Close", "Close Player Report", ClosePlayer);
            var card = (RectTransform)UnityEngine.Object.Instantiate(Resources.Load<GameObject>("UI/Club/moba_result_mvp"),
                snapshot, false).transform;
            card.name = "Appearance";
            card.anchorMin = new Vector2(.055f, .546f);
            card.anchorMax = new Vector2(.945f, .916f);
            foreach (var text in card.GetComponentsInChildren<Text>(true))
                text.font = font;
            var totals = Label("Farm", snapshot, font, "", 22, .03f, .97f, .477f, .547f);
            var history = new Button[games.Count];
            var slots = new int[games.Count];
            for (int i = 0; i < games.Count; i++)
            {
                int index = i;
                var lineup = Lineup(games[i]);
                // Keep old records with no identity local to the row that was actually clicked.
                int lane = i == selectedGame ? slot : -1;
                if (i != selectedGame && id > 0 && lineup != null)
                    for (int pos = 0; pos < lineup.Count; pos++)
                        if (lineup[pos].MemberId == id)
                        {
                            lane = pos;
                            break;
                        }
                slots[i] = lane;
                string game = Localize($"第 {i + 1} 局", $"Game {i + 1}");
                string result = lineup == null ? Localize("仅队伍统计", "Team totals only") :
                    lane < 0 ? Localize("未出场", "Did not play") :
                    LegacyMobaEnglish.LaneNames(PositionNames)[lane] + " · " +
                    heroNames.Localize(league.DevelopmentRules.GetChampion(lineup[lane].HeroId).NameKey);
                float top = .475f - .068f * i;
                history[i] = AddButton($"Appearance {i + 1}", snapshot, font, game + " · " + result,
                    .055f, .945f, top - .061f, top, () => Inspect(index)).Item1;
            }
            playerReplay = AddButton("Watch Player Replay", snapshot, font, "", .055f, .945f, .035f, .119f,
                () => play(games[selectedGame], Review.Replay)).Item1;

            void Inspect(int index)
            {
                int lane = slots[index];
                if (lane < 0 || playerOverlay != overlay)
                    return;
                if (index != selectedGame)
                {
                    SelectGame(index);
                    playerSource = page == Page.Performance
                        ? performanceTeams[side].Find($"player{lane + 1}/name").GetComponent<Button>()
                        : rows[side][lane].Name.GetComponent<Button>();
                }
                var game = games[index];
                var player = Lineup(game)[lane];
                ReplayPlayer = side * LegacyOpeningMobaTactics.StarterCount + lane;
                bool won = game.WinnerSide == side;
                string outcome = won ? Localize("胜利", "Victory") : Localize("失败", "Defeat");
                if (won && game.Statistics.MvpSlot(side) == lane)
                    outcome += " · MVP";
                card.Find("dk/MVP").GetComponent<Text>().text =
                    Localize($"第 {index + 1} 局 · {outcome}", $"Game {index + 1} · {outcome}");
                FillPlayerCard(card, player, side, lane);
                string gold = ((int)player.Gold).ToString("N0", CultureInfo.InvariantCulture);
                totals.text = Localize($"补刀 {player.LastHits} · 金币 {gold}", $"Last hits {player.LastHits} · Gold {gold}");
                for (int i = 0; i < history.Length; i++)
                {
                    history[i].interactable = i != index && slots[i] >= 0;
                    history[i].image.color = i == index ? Blue : new Color(.20f, .33f, .48f);
                }
                playerReplay.interactable = play != null && game.CanReplay;
                playerReplay.GetComponentInChildren<Text>().text = playerReplay.interactable
                    ? Localize("在录像中查看此选手", "Watch this player in replay")
                    : Localize("本局无可用录像", "No replay for this game");
                if (playerReplay.interactable)
                    playerReplay.Select();
                else
                    close.Select();
            }

            var current = rival != null ? ShowRivalProfile(body, overlay, rival, day) :
                own != null ? ShowOwnProfile(body, overlay, template, own, day) : null;
            float width = current == null ? 0 : current.rect.width + 18f;
            float scale = Mathf.Min(1, overlay.rect.width / (width + 500), overlay.rect.height / 920);
            snapshot.localScale = Vector3.one * scale;
            snapshot.anchoredPosition = Vector2.left * (width * .5f * scale);
            if (current != null)
            {
                current.localScale = Vector3.one * scale;
                current.anchoredPosition = Vector2.right * (244 * scale);
            }
            Inspect(selectedGame);
            if (current == null)
                title.text = Localize("仅有比赛记录", "Match records only");
        }

        private RectTransform ShowRivalProfile(RectTransform body, RectTransform overlay,
            LegacyOpeningLeague.LeagueMember rival, DateTime day)
        {
            int id = rival.Id;
            var font = score.font;
            var current = LegacyOpeningFreeMarketView.ComparisonShell("Scouting Profile", body, overlay, font);
            current.Find("TabsBg").gameObject.SetActive(false);
            current.Find("Title/Text").GetComponent<Text>().text = Localize("考察资料", "Scouting profile");
            LegacyOpeningCareerMenu.Bind(current, "Btn_Close", "Close Scouting Profile", ClosePlayer);
            var report = league.Scouting.GetSpectatorReport(id, day);
            var draft = league.ContractMarket.PlayerAfterAgingOn(rival, day).Draft;
            LegacyOpeningFreeMarketView.FillInvestigationProfile(current, font, league, day, draft, id, report, rival);
            Label("Current Club", current, font, FormatDate(day) + " · " + league.GetMatchTeam(rival.TeamId).Name,
                21, .04f, .96f, .85f, .92f);
            var follow = (RectTransform)LegacyOpeningCareerMenu.Instantiate("UI/Club/market_favourites",
                current, "Follow Match Player", font).transform;
            follow.anchorMin = new Vector2(.37f, .082f);
            follow.anchorMax = new Vector2(.63f, .16f);
            follow.offsetMin = follow.offsetMax = Vector2.zero;
            void ShowFollow(bool active)
            {
                follow.Find("Background/Checkmark").gameObject.SetActive(active);
                follow.GetComponentInChildren<Text>(true).text = active ? Localize("取消关注", "Unfollow") : Localize("关注", "Follow");
            }
            ShowFollow(league.ContractMarket.IsFollowed(id));
            var button = follow.GetComponent<Button>();
            button.onClick.AddListener(() =>
            {
                if (playerOverlay != overlay || !button.IsInteractable() || league.FindScoutingRival(id, day) == null)
                    return;
                ShowFollow(league.ContractMarket.ToggleFollow(id));
                saveFollows?.Invoke();
            });
            return current;
        }

        private RectTransform ShowOwnProfile(RectTransform body, RectTransform overlay, GameObject template,
            LegacyOpeningLeague.LeagueMember own, DateTime day)
        {
            var controls = body.GetComponent<CanvasGroup>();
            Button more = null;
            var current = (RectTransform)UnityEngine.Object.Instantiate(template, body, false).transform;
            current.name = "Current Player";
            current.gameObject.SetActive(true);
            LegacyOpeningMobaPickSelector pool = null;
            var refresh = LegacyOpeningMobaTacticsPanel.BindMemberProfile(current, ClosePlayer, OpenPool, ClosePlayer,
                out var detail, out var viewport, out more, out var back);
            refresh();
            LegacyOpeningCareerMenu.Bind(current, "Btn_Close", "Close Current Player", ClosePlayer).transform.SetAsLastSibling();
            current.Find("Title/Text").GetComponent<Text>().text = Localize("当前资料", "Current profile");
            back.GetComponentInChildren<Text>(true).text = Localize("返回战报", "Back to report");
            viewport.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, current.rect.height - 120f);
            viewport.anchoredPosition = new Vector2(0f, 1f);
            detail.SetVisible(true);
            detail.SetClubAndLeague(league.PlayerClub, league.GetDomesticLeagueName(league.GetEnrolledLeagueId(day)),
                league.IdentityEditConfig.Colors);
            var lanes = LegacyMobaEnglish.LaneNames(PositionNames);
            detail.Show(own, league, position => lanes[LegacyOpeningMobaTactics.PositionIndex(position)], day);

            return current;

            void OpenPool()
            {
                if (pool == null)
                {
                    pool = UnityEngine.Object.Instantiate(Resources.Load<LegacyOpeningMobaPickSelector>(
                        "UI/Club/moba_pick_preferences"), overlay, false);
                    pool.name = "Report Hero Pool";
                    pool.GetComponent<Image>().raycastTarget = true;
                    pool.Closed += () => { controls.interactable = true; more.Select(); };
                }
                pool.InspectPool(league, own);
                controls.interactable = false;
                UnityEngine.EventSystems.EventSystem.current?.SetSelectedGameObject(null);
            }
        }

        // Common/MVP and MvpKDA from UIMobaGameEndResult. Use match snapshots even after transfers.
        private void ShowMvpCards()
        {
            mvpHint.text = Localize("点击胜方 MVP 卡片查看该局详细数据", "Select a winning team's MVP card to see that game's stats.");
            float width = Mathf.Min(0.29f, 1f / games.Count);
            for (int i = 0; i < games.Count; i++)
            {
                if (i == mvpCards.Count)
                {
                    var template = Resources.Load<GameObject>("UI/Club/moba_result_mvp");
                    var view = UnityEngine.Object.Instantiate(template, mvpPanel, false);
                    view.name = $"Game {i + 1}";
                    foreach (var text in view.GetComponentsInChildren<Text>(true))
                        text.font = mvpHint.font;
                    var button = view.AddComponent<Button>();
                    button.targetGraphic = view.GetComponent<Image>();
                    button.targetGraphic.raycastTarget = true;
                    int index = i;
                    button.onClick.AddListener(() =>
                    {
                        if (index >= games.Count || games[index].Statistics == null)
                            return;
                        page = Page.Performance;
                        SelectGame(index);
                        performanceToggle.Select();
                    });
                    mvpCards.Add((RectTransform)view.transform);
                }

                var card = mvpCards[i];
                card.gameObject.SetActive(true);
                float left = 0.5f + width * (i - games.Count * 0.5f);
                card.anchorMin = new Vector2(left + 0.006f, 0.115f);
                card.anchorMax = new Vector2(left + width - 0.006f, 1);
                var result = games[i];
                var stats = result.Statistics;
                card.GetComponent<Button>().interactable = stats != null;
                card.Find("dk").GetComponent<Image>().color = i == selectedGame
                    ? new Color(0.337f, 0.506f, 0.737f) : new Color(0.17f, 0.24f, 0.34f);
                Text Field(string path) => card.Find(path).GetComponent<Text>();
                Field("dk/MVP").text = Localize($"第 {result.GameNumber} 局", $"Game {result.GameNumber}") +
                    (stats == null ? "" : " · MVP");
                foreach (Transform child in card)
                    if (child.name != "dk")
                        child.gameObject.SetActive(stats != null || child.name == "Team");
                if (stats == null)
                {
                    Field("Team").text = Localize("仅队伍统计", "Team totals only");
                    continue;
                }

                int side = result.WinnerSide;
                int slot = stats.MvpSlot(side);
                FillPlayerCard(card, (side == 0 ? stats.Player : stats.Opponent)[slot], side, slot);
            }
            for (int i = games.Count; i < mvpCards.Count; i++)
                mvpCards[i].gameObject.SetActive(false);
        }

        private void FillPlayerCard(RectTransform card, Starter player, int side, int slot)
        {
            Text Field(string path) => card.Find(path).GetComponent<Text>();
            var hero = league.DevelopmentRules.GetChampion(player.HeroId);
            card.Find("Head").GetComponent<Image>().sprite = LegacyRosterPortraits.ResolveHero(hero.Image);
            Field("nickName").text = string.IsNullOrWhiteSpace(player.Nickname)
                ? LegacyMobaEnglish.LaneNames(PositionNames)[slot] : player.Nickname;
            Field("Team").text = teamNames[side].text;
            Field("Hero").text = heroNames.Localize(hero.NameKey);
            Stat("Kill", Localize("击杀", "Kills"), player.Kills.ToString(CultureInfo.InvariantCulture));
            Stat("Assist", Localize("助攻", "Assists"), player.Assists.ToString(CultureInfo.InvariantCulture));
            Stat("Death", Localize("死亡", "Deaths"), player.Deaths.ToString(CultureInfo.InvariantCulture));
            Stat("Rating", Localize("评分", "Rating"), player.Rating.ToString("0.00", CultureInfo.InvariantCulture));

            void Stat(string key, string caption, string value)
            {
                Field("MvpKDA/" + key).text = caption;
                Field("MvpKDA/" + key + "/Value").text = value;
            }
        }

        private void ShowPage(Page target)
        {
            page = target;
            var game = games[selectedGame];
            bool show = target == Page.Morale;
            mvpPanel.gameObject.SetActive(target == Page.Mvp);
            mvpCaption.text = target == Page.Mvp ? Localize("本局概览", "Overview") : "MVP";
            if (target == Page.Mvp)
                ShowMvpCards();
            tables.SetActive(target == Page.Summary && game.Statistics != null);
            oldSave.gameObject.SetActive(target == Page.Summary && game.Statistics == null);
            performance.gameObject.SetActive(target == Page.Performance);
            performanceCaption.text = target == Page.Performance
                ? Localize("本局概览", "Overview") : Localize("详细数据", "Detailed stats");
            if (target == Page.Performance)
                ShowPerformance(game);
            moralePanel.gameObject.SetActive(show);
            moraleCaption.text = show ? Localize("本局数据", "Game stats") : Localize("赛后士气", "Match morale");
            if (!show)
                return;

            var (blue, red) = league.GetMobaSeriesScore(games[^1].Fixture);
            moraleHeading.text = (blue > red
                ? Localize($"整场获胜 {blue}–{red}，每名出场选手只结算一次。", $"Match won {blue}–{red}. Each participant is counted once.")
                : Localize($"整场失利 {blue}–{red}，仅首次出场时队内评分排名第 3 或更低者可能扣士气。",
                    $"Match lost {blue}–{red}. Only players ranked 3rd or lower on their team in their first game can lose morale.")) +
                (games[^1].MatchMorale[0].hasMood
                    ? Localize("\n基础士气变化与赛后情绪 · 点击选手查看首次出场战报", "\nBase morale changes and post-match mood · Select a player to see their first game")
                    : Localize("\n基础士气变化 · 点击选手查看首次出场战报", "\nBase morale changes · Select a player to see their first game"));
            foreach (var control in moraleRows)
                control.Button.gameObject.SetActive(false);
            int index = 0;
            int rowCount = Math.Max(5, (games[^1].MatchMorale.Length + 1) / 2);
            foreach (var row in league.MobaMoraleRows(games[^1].Fixture))
            {
                if (index == moraleRows.Count)
                {
                    var (button, name) = AddButton($"Morale Player {index + 1}", moralePanel, moraleHeading.font,
                        "", 0, 1, 0, 1, null);
                    name.rectTransform.anchorMin = new Vector2(0.025f, 0);
                    name.rectTransform.anchorMax = new Vector2(0.36f, 1);
                    name.alignment = TextAnchor.MiddleLeft;
                    var first = Label("First appearance", button.transform, moraleHeading.font, "", 17, 0.37f, 0.80f, 0, 1);
                    var delta = Label("Change", button.transform, moraleHeading.font, "", 19, 0.81f, 0.99f, 0, 1);
                    moraleRows.Add((button, name, first, delta));
                }
                var (item, nickname, appearance, change) = moraleRows[index];
                var rect = (RectTransform)item.transform;
                float left = index / rowCount * 0.51f;
                float top = 0.82f * (1f - (index % rowCount) / (float)rowCount);
                rect.anchorMin = new Vector2(left, top - 0.76f / rowCount);
                rect.anchorMax = new Vector2(left + 0.49f, top);
                item.gameObject.SetActive(true);
                item.onClick.RemoveAllListeners();
                item.onClick.AddListener(() =>
                {
                    SelectGame(row.Game - 1);
                    moraleToggle.Select();
                });
                nickname.text = row.Name;
                appearance.text = Localize($"第{row.Game}局 · 队内第{row.Rank}名", $"Game {row.Game} · Team rank {row.Rank}");
                if (row.Mood.Length > 0)
                    appearance.text += "\n" + row.Mood;
                change.text = row.Amount.ToString("+0.00;-0.00;0", CultureInfo.InvariantCulture);
                change.color = row.Amount > 0 ? Blue : row.Amount < 0 ? Red : Light;
                index++;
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
            if (action != null)
                button.onClick.AddListener(action);
            return (button, Label("Label", rect, font, caption, 19, 0, 1, 0, 1));
        }

        private static string FormatTotals(LegacyOpeningMobaResult.TeamTotals totals) =>
            Localize($"击杀 {totals.Kills}    塔 {totals.Towers}    龙 {totals.Dragons}",
                $"Kills {totals.Kills}    Towers {totals.Towers}    Dragons {totals.Dragons}");

        private static void ShowRows(LegacyOpeningLeague league, PlayerRow[] rows, IReadOnlyList<Starter> stats)
        {
            for (int slot = 0; slot < rows.Length; slot++)
            {
                var player = stats[slot];
                string image = league.DevelopmentRules.GetChampion(player.HeroId).Image;
                rows[slot].Portrait.sprite = LegacyRosterPortraits.ResolveHero(image);
                rows[slot].Name.text = string.IsNullOrWhiteSpace(player.Nickname) ? LegacyMobaEnglish.LaneNames(PositionNames)[slot] : player.Nickname;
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
