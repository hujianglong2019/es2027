using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using ESportsClub.Simulation;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ESportsClub.Club
{
    internal static class LegacyOpeningFpsPresentation
    {
        [Serializable]
        private sealed class MediaCopy
        {
            public MediaLine[] lines;
        }

        [Serializable]
        private sealed class MediaLine
        {
            public string key, text;
        }

        private static Dictionary<string, string> mediaCopy;
        internal static GameObject Load(string resource, Transform parent) =>
            UnityEngine.Object.Instantiate(Resources.Load<GameObject>($"UI/Club/{resource}"), parent, false);

        internal static Text Label(Transform parent, string path) => parent.Find(path).GetComponent<Text>();

        internal static string RoleLabel(string role) => role switch
        {
            "EntryFragger" => "突破手",
            "Support" => "辅助",
            "Lurker" => "自由人",
            "IGL" => "指挥",
            "Sniper" => "狙击手",
            _ => role
        };

        internal static void Badge(Transform parent, string path, LegacyOpeningLeague.LeagueTeam team,
            LegacyOpeningLeague league, bool named = true)
        {
            Badge(parent, path, team.Name, team.BadgeFigure, league, named);
        }

        private static void Badge(Transform parent, string path, string name, string figure,
            LegacyOpeningLeague league, bool named)
        {
            var badge = parent.Find(path).GetComponent<LegacyClubBadgeView>();
            if (named)
                badge.ShowNamedBadge(name, figure, league.IdentityEditConfig.Colors);
            else
                badge.ShowFigure(figure, league.IdentityEditConfig.Colors);
        }

        internal static GameObject ShowPregame(Transform parent, LegacyOpeningLeague league,
            LegacyOpeningLeague.PlayerFixture fixture, Action start, Action changed, DateTime viewDay)
        {
            var page = Load("fps_pregame", parent);
            page.name = "FPS Match Preparation";
            var overview = Load("fps_overview", page.transform.Find("content")).transform;
            overview.name = "FPS Overview";
            overview.localPosition = Vector3.zero;
            BindTacticTabs(page.transform, overview, league, changed, viewDay, fixture == null ? null : () =>
                BindLineup(overview.Find("TeamMembers"), league.GetFpsLineups(fixture).Player));
            var button = page.transform.Find("Btn_StartMatch").GetComponent<Button>();
            button.gameObject.SetActive(start != null);
            if (start != null)
                button.onClick.AddListener(() => start());
            foreach (Transform section in overview)
                section.gameObject.SetActive(fixture == null ? section.name == "NoMatch" : section.name != "NoMatch");
            if (fixture == null)
                return page;

            var title = overview.Find("overview");
            var first = league.GetMatchTeam(fixture.Team1Id);
            var second = league.GetMatchTeam(fixture.Team2Id);
            var (player, opponent) = league.GetFpsLineups(fixture);
            Badge(title, "clubicon1", first, league);
            Badge(title, "clubicon2", second, league);
            Label(title, "competitionName").text = fixture.IsFriendly
                ? "友谊赛" : league.GetDomesticLeagueName(fixture.CompetitionId);
            Label(title, "competitionPhase").text = fixture.IsPromotionPlayoff ? "升降级附加赛" :
                fixture.RegularFixture.HasValue ? "常规赛" : "";
            Label(title, "competitionRound").text = fixture.RegularFixture is { } regular
                ? $"第 {regular.RoundIndex + 1} 轮" : "";
            Label(title, "timeDay").text = fixture.Date.ToString("yyyy.M.d", CultureInfo.InvariantCulture);
            Label(title, "timeHour").text = fixture.Date.ToString("HH:mm", CultureInfo.InvariantCulture);
            Label(title, "MatchCount").text = $"BO{fixture.BestOf}";
            Label(title, "score").text = "";
            title.Find("cupScore1").gameObject.SetActive(false);
            title.Find("cupScore2").gameObject.SetActive(false);
            var standings = fixture.RegularFixture.HasValue ? league.GetStandings(fixture.Date).Rows : null;
            Label(title, "team1Rank").text = Rank(standings, first.Id);
            Label(title, "team2Rank").text = Rank(standings, second.Id);
            BindLineup(overview.Find("TeamMembers"), player);
            BindLineup(overview.Find("TeamMembers2"), opponent);
            Label(overview, "Map/title").text = "地图";
            Label(overview, "MediaPrediction/title").text = "媒体预测";
            Label(overview, "PastRecords/pastRecords").text = "历史战绩";
            BindMedia(overview.Find("MediaPrediction/MediaPrediction"), league.GetFpsMediaPrediction(fixture), first.Name, second.Name);
            BindHistory(overview.Find("PastRecords/PastRecord"), league, fixture);
            BindMaps(overview.Find("Map/maps/Scroll View/Viewport/Content"));
            return page;
        }

        private static void BindTacticTabs(Transform page, Transform overview, LegacyOpeningLeague league, Action changed,
            DateTime viewDay, Action lineupChanged)
        {
            var tabs = (RectTransform)Load("fps_pregame_tabs", page).transform;
            var selected = (RectTransform)tabs.Find("Btn_Select");
            for (int index = 2; index < 5; index++)
                tabs.Find($"1 ({index})").gameObject.SetActive(false);
            var overviewButton = tabs.Find("1 (0)").GetComponent<Button>();
            var tacticsButton = tabs.Find("1 (1)").GetComponent<Button>();
            overviewButton.name = "FPS Overview Tab";
            tacticsButton.name = "FPS Tactic Tab";
            Label(overviewButton.transform, "Text").text = "总览";
            Label(tacticsButton.transform, "Text").text = "战术";
            if (selected.GetComponent<LayoutElement>() is not { } layout)
                layout = selected.gameObject.AddComponent<LayoutElement>();
            layout.ignoreLayout = true;
            LayoutRebuilder.ForceRebuildLayoutImmediate(tabs);
            LegacyOpeningFpsTacticManagerView manager = null;
            overviewButton.onClick.AddListener(() => ShowTactics(false));
            tacticsButton.onClick.AddListener(() => ShowTactics(true));
            ShowTactics(false);

            void ShowTactics(bool show)
            {
                if (show)
                    manager ??= new LegacyOpeningFpsTacticManagerView(overview.parent, league, changed, lineupChanged, viewDay);
                overview.gameObject.SetActive(!show);
                if (manager != null)
                {
                    manager.Root.SetActive(show);
                    if (show)
                        manager.Refresh();
                    else
                        manager.HideOverlays();
                }
                var active = (RectTransform)(show ? tacticsButton.transform : overviewButton.transform);
                selected.anchoredPosition = active.anchoredPosition;
                selected.sizeDelta = active.sizeDelta;
            }
        }

        private static void BindMedia(Transform root, (string MediaKey, string DescriptionKey, bool PrefersPlayer) prediction,
            string player, string opponent)
        {
            mediaCopy ??= JsonUtility.FromJson<MediaCopy>(Resources.Load<TextAsset>("UI/Club/fps_media_copy").text)
                .lines.ToDictionary(line => line.key, line => line.text);
            var scroll = root.GetComponent<ScrollRect>();
            var item = (RectTransform)root.Find("Item");
            item.SetParent(scroll.content, false);
            PlaceScrollRow(item, 0);
            Label(item, "media").text = mediaCopy[prediction.MediaKey];
            string favorite = prediction.PrefersPlayer ? player : opponent;
            string other = prediction.PrefersPlayer ? opponent : player;
            Label(item, "mediaContent").text = string.Format(CultureInfo.InvariantCulture, mediaCopy[prediction.DescriptionKey], favorite, other);
            item.gameObject.SetActive(true);
            scroll.content.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, item.rect.height);
        }

        private static void BindHistory(Transform root, LegacyOpeningLeague league, LegacyOpeningLeague.PlayerFixture fixture)
        {
            var scroll = root.GetComponent<ScrollRect>();
            var template = (RectTransform)root.Find("Item");
            var meetings = league.GetFpsPastMeetings(fixture);
            float rowHeight = template.rect.height;
            scroll.content.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, rowHeight * meetings.Length);
            for (int index = 0; index < meetings.Length; index++)
            {
                var result = meetings[index];
                var meeting = result.Fixture;
                var item = UnityEngine.Object.Instantiate(template, scroll.content, false);
                PlaceScrollRow(item, index * rowHeight);
                Label(item, "date").text = LegacyTitleGameSettings.FormatShortDate(meeting.Date);
                Label(item, "cp").text = meeting.IsFriendly ? "友谊赛" : league.GetDomesticLeagueName(meeting.CompetitionId);
                Label(item, "t1").text = league.GetMatchTeam(meeting.Team1Id).Name;
                Label(item, "t2").text = league.GetMatchTeam(meeting.Team2Id).Name;
                Label(item, "vs").text = result.WinnerTeamId == meeting.Team1Id ? "1 : 0" : "0 : 1";
                item.gameObject.SetActive(true);
            }
        }

        private static void PlaceScrollRow(RectTransform row, float offset)
        {
            row.anchorMin = row.anchorMax = row.pivot = Vector2.up;
            row.anchoredPosition = new Vector2(0, -offset);
        }

        private static void BindMaps(Transform mapContent)
        {
            var mapCard = (RectTransform)mapContent.Find("MapItem");
            foreach (var map in LegacyFpsBattlefield.AvailableMaps)
            {
                var card = UnityEngine.Object.Instantiate(mapCard, mapContent, false);
                card.name = $"Map {map.MapId}";
                card.Find("Map").GetComponent<Image>().sprite = Resources.Load<Sprite>(map.TextureResourcePath);
                var mapLabel = card.Find("Text");
                if (mapLabel.TryGetComponent<Text>(out var mapText))
                    mapText.text = map.Name;
                else
                    mapLabel.GetComponent<TMP_Text>().text = map.Name;
                card.gameObject.SetActive(true);
            }

            var grid = mapContent.GetComponent<GridLayoutGroup>();
            int columns = Mathf.Max(1, Mathf.FloorToInt((((RectTransform)mapContent).rect.width - grid.padding.horizontal +
                grid.spacing.x) / (grid.cellSize.x + grid.spacing.x)));
            int rows = Mathf.CeilToInt(LegacyFpsBattlefield.AvailableMaps.Count / (float)columns);
            ((RectTransform)mapContent).SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical,
                grid.padding.vertical + rows * grid.cellSize.y + (rows - 1) * grid.spacing.y);
        }

        private static string Rank(IReadOnlyList<LegacyOpeningStandings.Entry> rows, int team) =>
            rows?.Where(row => row.TeamId == team).Select(row => row.Rank.ToString()).FirstOrDefault() ?? "";

        private static void BindLineup(Transform side, IReadOnlyList<LegacyOpeningLeague.LeagueMember> members)
        {
            var list = side.Find("Scroll View").GetComponent<ScrollRect>();
            var template = (RectTransform)list.transform.Find("Item");
            float step = template.rect.height + 4;
            list.content.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, step * members.Count);
            for (int slot = 0; slot < members.Count; slot++)
            {
                string rowName = $"FPS Overview Starter {slot}";
                var row = list.content.Find(rowName) as RectTransform;
                if (row == null)
                {
                    row = UnityEngine.Object.Instantiate(template, list.content, false);
                    row.name = rowName;
                }
                row.anchorMin = row.anchorMax = new Vector2(.5f, 1);
                row.anchoredPosition = new Vector2(0, -row.rect.height * .5f - slot * step);
                row.gameObject.SetActive(true);
                var person = members[slot].Draft.PlayerIdentity;
                var nickname = Label(row, "person/Name");
                nickname.text = person.Nickname;
                nickname.gameObject.SetActive(true);
                row.Find("person/Head").GetComponent<LegacyRosterFaceView>().Show(person.Figure, person.CustomFigure);
            }

            for (int slot = members.Count; slot < list.content.childCount; slot++)
                list.content.GetChild(slot).gameObject.SetActive(false);
            var keyPlayer = side.Find("KeyPlayer");
            keyPlayer.gameObject.SetActive(members.Count > 0);
            if (members.Count == 0)
                return;
            var keyMember = members.OrderByDescending(member => member.Draft.Abilities.Average()).First();
            var identity = keyMember.Draft.PlayerIdentity;
            Label(keyPlayer, "Title").text = "关键选手";
            keyPlayer.Find("Name").GetComponent<TMP_Text>().text = identity.Nickname;
            keyPlayer.Find("Head").GetComponent<LegacyRosterFaceView>().Show(identity.Figure, identity.CustomFigure);
            Label(keyPlayer, "KeyPlayerDescription").text = "";
        }

        internal static GameObject ShowResult(Transform parent, LegacyOpeningLeague league,
            LegacyOpeningFpsMatchResult result, Action finish, Action replay = null)
        {
            var fixture = result.Fixture;
            var page = Load("fps_result", parent);
            page.name = "FPS Match Result";
            page.AddComponent<CanvasGroup>().ignoreParentGroups = true;
            var root = page.transform;
            var teams = root.Find("Team");
            var statistics = root.Find("Common/Statistics");
            var scorecard = result.DisplayStatistics();
            Label(root, "Score1").text = result.PlayerRounds.ToString();
            Label(root, "Score2").text = result.OpponentRounds.ToString();
            teams.Find("ResultWin").gameObject.SetActive(result.WinnerTeamId == fixture.Team1Id);
            teams.Find("ResultLose").gameObject.SetActive(result.WinnerTeamId == fixture.Team2Id);
            for (int side = 0; side < 2; side++)
            {
                int number = side + 1;
                var team = league.GetMatchTeam(side == 0 ? fixture.Team1Id : fixture.Team2Id);
                var snapshot = side == 0 ? scorecard?.FirstTeam : scorecard?.SecondTeam;
                var replayTeam = side == 0 ? result.Replay?.FirstTeam : result.Replay?.SecondTeam;
                string name = snapshot?.Name ?? replayTeam?.Name ?? team.Name;
                string figure = snapshot?.BadgeFigure ?? replayTeam?.BadgeFigure ?? team.BadgeFigure;
                Label(teams, $"txt_team{number}").text = name;
                Badge(teams, $"clubicon{number}", name, figure, league, named: false);
                Badge(statistics, $"clubicon{number}", name, figure, league, named: true);
                var column = statistics.Find($"team{number}");
                column.gameObject.SetActive(scorecard != null);
                foreach (var item in column.GetComponentsInChildren<Text>(true))
                    if (item.name.StartsWith("Accuracy (", StringComparison.Ordinal))
                        item.gameObject.SetActive(false);
            }
            var players = scorecard?.Players ?? Array.Empty<LegacyOpeningFpsScorecard.Player>();
            ShowMvp(statistics.parent, scorecard);
            var damageLeader = StatLeader(players, player => player.Damage);
            var spendingLeader = StatLeader(players, player => player.TotalSpend);
            var headshotLeader = StatLeader(players, player => Fraction(player.HeadshotKills, player.Kills));
            var accuracyLeader = StatLeader(players, player => Fraction(player.Hits, player.Shots));
            var ratingLeader = StatLeader(players, player => player.Rating);
            foreach (var player in players)
            {
                var row = statistics.Find($"team{player.Side + 1}/player{player.Slot + 1}");
                row.Find("name").GetComponent<TMP_Text>().text = player.Nickname;
                Label(row, "k").text = player.Kills.ToString();
                Label(row, "d").text = player.Deaths.ToString();
                Label(row, "a").text = player.Assists.ToString();
                ResultStat(row, "AllDamage", ((int)player.Damage).ToString("N0", CultureInfo.InvariantCulture), player == damageLeader);
                ResultStat(row, "AvgDamage", player.TotalSpend.ToString("N0", CultureInfo.InvariantCulture), player == spendingLeader);
                ResultStat(row, "Accuracy", Percent(player.Hits, player.Shots), player == accuracyLeader);
                ResultStat(row, "HeadShot", Percent(player.HeadshotKills, player.Kills), player == headshotLeader);
                ResultStat(row, "Rating", player.Rating.ToString("0.00", CultureInfo.InvariantCulture), player == ratingLeader);
            }
            var finishButton = root.Find("Btn_Finish").GetComponent<Button>();
            if (replay != null)
            {
                var video = UnityEngine.Object.Instantiate(finishButton, root, false);
                video.name = "Watch FPS Replay";
                var rect = (RectTransform)video.transform;
                rect.anchoredPosition -= new Vector2(rect.rect.width + 12, 0);
                Label(video.transform, "txt_timer").text = "观看回放";
                video.onClick.AddListener(() => replay());
            }
            finishButton.onClick.AddListener(() => finish());
            return page;
        }

        private static void ShowMvp(Transform common, LegacyOpeningFpsScorecard scorecard)
        {
            var person = common.Find("MVP");
            var kda = common.Find("MvpKDA");
            person.gameObject.SetActive(scorecard != null);
            kda.gameObject.SetActive(scorecard != null);
            if (scorecard == null)
                return;

            var winner = scorecard.Players.Where(player => player.Side == scorecard.WinnerSide)
                .OrderByDescending(player => player.Rating).ThenByDescending(player => player.Kills)
                .ThenByDescending(player => player.Damage).First();
            person.GetComponentInChildren<LegacyRosterFaceView>(true)?.Show(winner.Figure, winner.CustomFigure);
            person.Find("Head/name").GetComponent<TMP_Text>().text = winner.Nickname;
            foreach (string field in new[] { "id", "nation", "Position", "start" })
                person.Find(field).gameObject.SetActive(false);
            Label(kda, "Kill/Value").text = winner.Kills.ToString();
            Label(kda, "Death/Value").text = winner.Deaths.ToString();
            Label(kda, "Assist/Value").text = winner.Assists.ToString();
            Label(kda, "Rating/Value").text = winner.Rating.ToString("0.00", CultureInfo.InvariantCulture);
        }

        private static LegacyOpeningFpsScorecard.Player StatLeader(IReadOnlyList<LegacyOpeningFpsScorecard.Player> players,
            Func<LegacyOpeningFpsScorecard.Player, float> select) => players.OrderByDescending(select).FirstOrDefault();

        private static void ResultStat(Transform row, string name, string value, bool highlighted)
        {
            var label = Label(row, name);
            label.text = value;
            label.color = highlighted ? Color.yellow : Color.white;
        }

        private static float Fraction(int count, int total) => total == 0 ? 0f : count / (float)total;

        private static string Percent(int count, int total) =>
            (Fraction(count, total) * 100).ToString("0.00", CultureInfo.InvariantCulture) + "%";
    }
}
