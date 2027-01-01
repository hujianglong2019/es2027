using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using Fixture = ESportsClub.Club.LegacyOpeningLeague.PlayerFixture;
using static ESportsClub.Club.LegacyOpeningScheduleView;
using static ESportsClub.Club.LegacyOpeningBusinessView;
using static ESportsClub.Club.LegacyTitleGameSettings;

namespace ESportsClub.Club
{
    public sealed partial class LegacyOpeningLeague
    {
        internal (LeagueTeam Club, LeagueMember Member) CurrentMatchParticipant(PlayerFixture fixture, int id, DateTime day)
        {
            var own = AllPlayerMembers.FirstOrDefault(member => member.Id == id);
            if (own != null)
                return (PlayerTeam, own);

            // Transfers to a third club are recorded in its roster timeline. Do not generate
            // extra leagues or substitute today's occupant of the recorded starting slot.
            var clubs = aiRosterTimelines.Values.Select(history => history.Initial);
            if (fixture != null) clubs = clubs.Prepend(GetMatchTeam(fixture.Team2Id));
            foreach (var club in clubs)
            {
                var roster = GetAiRosterOn(club, day);
                var player = roster.Members.FirstOrDefault(member => member.Id == id);
                if (player != null)
                    return (roster, GetAiAgedMember(player, day));
            }
            return default;
        }

        // A letter and its finance record must resolve the same person, even after a transfer.
        internal (LeagueMember Player, bool Owned, RetirementNotice Retired) FindPlayerForRecord(
            int id, DateTime day, PlayerFixture fixture = null)
        {
            var (club, player) = CurrentMatchParticipant(fixture, id, day);
            if (player != null)
                return (player, club == PlayerTeam, null);
            var retired = RetirementHistory.FirstOrDefault(item => item.Member.Id == id && item.Day <= day.Date);
            if (retired != null)
                return (retired.Member, false, retired);
            var released = ReleasedFreeAgents(day).Where(item => item.Member.Id == id)
                .OrderByDescending(item => item.Day).FirstOrDefault();
            return (released?.Member, false, null);
        }

        [Serializable]
        internal struct RecordedClub
        {
            public int teamId;
            public string name, badge;

            internal RecordedClub(LeagueTeam team) : this(team.Id, team.Name, team.BadgeFigure) { }

            internal RecordedClub(int id, string title, string figure) =>
                (teamId, name, badge) = (id, title, figure);

            internal RecordedClub ForTeam(LegacyOpeningLeague league, int id) =>
                teamId == id && !string.IsNullOrWhiteSpace(name) && !name.Any(char.IsControl) &&
                LegacyClubBadgeView.IsBadgeFigure(badge) ? this : new RecordedClub(league.GetMatchTeam(id));
        }

        internal enum ArchiveCategory { All, League, Cup, Friendly }

        internal sealed class ArchivedGame
        {
            internal readonly LegacyOpeningMobaResult Moba;
            internal readonly LegacyOpeningFpsMatchResult Fps;
            internal Fixture Match => Moba?.Fixture ?? Fps.Fixture;
            internal bool HasReplay => Moba != null ? Moba.CanReplay : Fps.Replay != null;
            internal ArchiveCategory Category => Match.IsCup ? ArchiveCategory.Cup :
                Match.IsFriendly ? ArchiveCategory.Friendly : ArchiveCategory.League;

            internal ArchivedGame(LegacyOpeningMobaResult moba) => Moba = moba;
            internal ArchivedGame(LegacyOpeningFpsMatchResult fps) => Fps = fps;

            internal int Number => Moba?.GameNumber ?? Fps.GameNumber;

            internal RecordedClub Club(LegacyOpeningLeague league, int side) =>
                Moba != null ? Moba.Club(league, side) : Fps.Club(league, side);

            // A historical row ends at this game, even after the rest of the series has been played.
            internal (int Blue, int Red) ScoreAfterGame(LegacyOpeningLeague league)
            {
                if (Moba != null)
                    return league.GetMobaScoreThrough(Match, Number);
                int wins = league.GetFpsGames(Match).Count(game => game.GameNumber <= Number && game.WinnerTeamId == Match.Team1Id);
                return (wins, Number - wins);
            }

            internal string Competition(LegacyOpeningLeague league)
            {
                var fixture = Match;
                return fixture.IsCup ? league.GetCupMatchLabels(fixture).Name :
                    fixture.IsFriendly ? Localize("友谊赛", "Friendly") :
                    fixture.IsPromotionPlayoff ? Localize(fixture.PlayoffName, fixture.IsRelegationPlayoff ? "Relegation playoff" : "Promotion playoff") :
                    English ? league.LeagueOptions.FirstOrDefault(option => option.Id == fixture.CompetitionId)?.Abbreviation ?? "League" :
                    league.GetDomesticLeagueName(fixture.CompetitionId);
            }

            internal string Score => Moba != null ? $"{Moba.Player.Kills} : {Moba.Opponent.Kills}" :
                $"{Fps.PlayerRounds} : {Fps.OpponentRounds}";

            internal string Describe(LegacyOpeningLeague league)
            {
                var fixture = Match;
                string opponent = Club(league, 1).name;
                string kind = fixture.IsCup ? Localize("杯赛", "Cup") :
                    fixture.IsFriendly ? Localize("友谊赛", "Friendly") :
                    fixture.IsPromotionPlayoff ? Localize("附加赛", "Playoff") : Localize("联赛", "League");
                string statistic = Moba != null ? Localize("击杀", "Kills") : LegacyOpeningFpsResearch.MapName(Fps.MapId);
                string outcome = (Moba?.WinnerTeamId ?? Fps.WinnerTeamId) == league.PlayerTeam.Id ?
                    Localize("胜", "Win") : Localize("负", "Loss");
                string number = fixture.BestOf > 1 ? Localize($"第 {Number} 局   ", $"Game {Number}   ") : "";
                return $"{FormatDate(fixture.Date)}   {kind}   {opponent}\n{number}{statistic}   {Score}    {outcome}";
            }
        }

        internal IReadOnlyList<ArchivedGame> GetMatchArchive(DateTime day)
        {
            var games = GameType == LegacyOpeningConfig.Game.MOBA
                ? CaptureMobaResults().Select(game => new ArchivedGame(game))
                : AllFpsGames().Select(game => new ArchivedGame(game));
            return games.Where(game => game.Match.Date.Date <= day.Date)
                .OrderByDescending(game => game.Match.Date).ThenBy(game => game.Match.SeasonId)
                .ThenBy(game => game.Match.MatchId).ThenBy(game => game.Number).ToArray();
        }
    }

    internal sealed class LegacyOpeningMatchArchiveView
    {
        private const int PageSize = 10;
        private static readonly string[] CategoryNames = { "全部赛事", "联赛及附加赛", "杯赛", "友谊赛" };
        private static readonly string[] EnglishCategories = { "All events", "League & playoffs", "Cups", "Friendlies" };
        private readonly Text heading, back;
        private readonly RectTransform root;
        private readonly Text yearLabel, categoryLabel, replayLabel, pageLabel;
        private readonly Button previous, next;
        private readonly (Button Select, Text Label, Button Result, Button Watch)[] rows =
            new (Button, Text, Button, Button)[PageSize];
        private readonly Transform details;
        private readonly Text infoTitle, competition, when, gameType, metric, score, series, playback, empty;
        private readonly LegacyClubBadgeView leftBadge, rightBadge;
        private readonly Button playSelected;
        private int selected;
        private readonly Action<LegacyOpeningLeague.ArchivedGame, bool> open;
        private LegacyOpeningLeague league;
        private IReadOnlyList<LegacyOpeningLeague.ArchivedGame> games;
        private LegacyOpeningLeague.ArchivedGame[] visible = Array.Empty<LegacyOpeningLeague.ArchivedGame>();
        private int[] years;
        private int year, category, page;
        private bool replayOnly;

        internal LegacyOpeningMatchArchiveView(Transform parent, Font font, Action<LegacyOpeningLeague.ArchivedGame, bool> open)
        {
            this.open = open;
            root = Rect("Club Match Archive", parent, Vector2.zero, Vector2.one);
            root.gameObject.AddComponent<Image>().color = new Color(0, 0, 0, .73f);
            var original = LegacyOpeningCareerMenu.Instantiate("UI/Club/match_records", root,
                "Original Match Records", font).transform;
            var list = original.Find("Save");
            var info = original.Find("Info");
            info.gameObject.SetActive(true);
            foreach (var pane in new[] { list, info })
                pane.Find("bg").GetComponent<Image>().color = new Color32(16, 18, 28, 255);
            // Centre the two original panes together. A season result belongs to the save and cannot be deleted here.
            Place(list, -184, 0, 592, 780);
            Place(info, 306, 0, 350, 780);
            heading = Caption(list.Find("Title/Text_Name"), 27);
            infoTitle = Caption(info.Find("title"), 25);
            var footer = list.Find("Button_Cancel").GetComponent<Button>();
            var action = list.Find("Button_Load").GetComponent<Button>();
            var filters = list.Find("InputFieldName");
            filters.Find("Text Area").gameObject.SetActive(false);
            yearLabel = Small(footer, filters, "Archive Year", -192, 0, 142, 42,
                () => { year = (year + 1) % years.Length; Refresh(); }).GetComponentInChildren<Text>();
            categoryLabel = Small(footer, filters, "Archive Competition", -11, 0, 208, 42,
                () => { category = (category + 1) % CategoryNames.Length; Refresh(); }).GetComponentInChildren<Text>();
            replayLabel = Small(footer, filters, "Archive Filter Replays", 183, 0, 158, 42,
                () => { replayOnly = !replayOnly; Refresh(); }).GetComponentInChildren<Text>();
            previous = Small(footer, list, "Previous Archive Page", -206, -351, 119, 40, () => { page--; Draw(); });
            next = Small(footer, list, "Next Archive Page", 39, -351, 115, 40, () => { page++; Draw(); });
            pageLabel = Label("Archive Page", list, font, "", 19, Vector2.zero, Vector2.one);
            Place(pageLabel.transform, -82, -351, 124, 44);
            FitCaption(pageLabel);

            var scroll = list.Find("Scroll View").GetComponent<ScrollRect>();
            scroll.enabled = false;
            scroll.transform.Find("Scrollbar Vertical").gameObject.SetActive(false);
            var template = scroll.transform.Find("Item");
            template.gameObject.SetActive(false);
            empty = Label("Archive Empty", scroll.viewport, font, "", 22, Vector2.zero, Vector2.one);
            empty.raycastTarget = false;
            template.Find("BtnDelete").gameObject.SetActive(false);
            for (int index = 0; index < rows.Length; index++)
            {
                int slot = index;
                var item = UnityEngine.Object.Instantiate(template, scroll.viewport, false);
                Place(item, 0, 248 - 55 * index, 529, 52);
                var pick = item.GetComponent<Button>();
                pick.name = "Select Archive Game " + slot;
                var bg = item.Find("bg").GetComponent<Image>();
                pick.targetGraphic = bg;
                // The original file list fades the entire idle row to transparent, including the selection mark.
                var colors = ColorBlock.defaultColorBlock;
                colors.highlightedColor = new Color(1.16f, 1.16f, 1.16f);
                pick.colors = colors;
                bg.raycastTarget = true;
                pick.onClick.AddListener(() => Select(slot));
                var label = Caption(item.Find("Text"), 18, TextAnchor.MiddleLeft);
                label.color = new Color32(230, 237, 244, 255);
                label.name = "Archive Game " + slot;
                label.supportRichText = false;
                Place(label.transform, -83, 0, 346, 51);
                rows[slot] = (pick, label,
                    Small(footer, item, "Archive Result " + slot, 136, 0, 75, 37, () => Open(slot, false)),
                    Small(action, item, "Archive Watch " + slot, 220, 0, 75, 37, () => Open(slot, true)));
            }
            back = Setup(footer, "Close Match Archive", 188, -351, 158, 40, Close);
            details = info.Find("info");
            foreach (Transform child in details)
                child.gameObject.SetActive(child.name == "clubicon");
            var badge = details.Find("clubicon");
            Place(badge, -95, 86, 103, 103);
            Place(badge.Find("name"), 0, -88, 142, 59);
            Caption(badge.Find("name"), 20).supportRichText = false;
            leftBadge = LegacyClubBadgeView.BindOriginal(badge);
            var away = UnityEngine.Object.Instantiate(badge, details, false);
            Place(away, 95, 86, 103, 103);
            rightBadge = LegacyClubBadgeView.BindOriginal(away);
            competition = Line("Archive Event", 258, 26);
            when = Line("Archive Date", 304, 20);
            gameType = Line("Archive Game Type", 189, 20);
            metric = Line("Archive Score Type", -62, 18);
            score = Line("Archive Score", -109, 39);
            series = Line("Archive Series", -167, 21);
            playback = Line("Archive Replay State", -217, 18);
            playSelected = action;
            action.transform.SetParent(details, false);
            Setup(action, "Watch Selected Match", 0, -278, 227, 44, () => Open(selected, true));
            Close();

            Text Line(string name, float y, int size)
            {
                var text = Label(name, details, font, "", size, Vector2.zero, Vector2.one);
                Place(text.transform, 0, y, 301, size > 20 ? 56 : 38);
                FitCaption(text);
                return text;
            }
        }

        private static void Place(Transform item, float x, float y, float width, float height)
        {
            var rect = (RectTransform)item;
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(.5f, .5f);
            rect.anchoredPosition = new Vector2(x, y);
            rect.sizeDelta = new Vector2(width, height);
        }

        private static Text Caption(Transform item, int size, TextAnchor alignment = TextAnchor.MiddleCenter)
        {
            var label = item.GetComponent<Text>();
            label.alignment = alignment;
            label.fontSize = size;
            label.raycastTarget = false;
            FitCaption(label);
            return label;
        }

        private static Text Setup(Button button, string name, float x, float y, float width, float height, Action click)
        {
            button.name = name;
            button.gameObject.SetActive(true);
            Place(button.transform, x, y, width, height);
            button.onClick.AddListener(() => click());
            var label = Caption(button.transform.Find("Text"), 19);
            label.transform.gameObject.SetActive(true);
            return label;
        }

        private static Button Small(Button source, Transform parent, string name, float x, float y, float width,
            float height, Action click)
        {
            var button = UnityEngine.Object.Instantiate(source, parent, false);
            Setup(button, name, x, y, width, height, click);
            return button;
        }

        private void Open(int slot, bool watch)
        {
            Select(slot);
            var game = visible[page * PageSize + slot];
            if (!watch || game.HasReplay)
                open(game, watch);
        }

        private void Select(int slot)
        {
            selected = slot;
            for (int index = 0; index < rows.Length; index++)
                rows[index].Select.targetGraphic.color = index == slot ?
                    new Color32(59, 83, 106, 255) : new Color32(46, 48, 57, 255);
            empty.gameObject.SetActive(visible.Length == 0);
            details.gameObject.SetActive(visible.Length > 0);
            if (visible.Length == 0)
                return;

            var game = visible[page * PageSize + slot];
            var match = game.Match;
            competition.text = game.Competition(league);
            when.text = FormatDate(match.Date);
            string map = game.Moba != null ? "MOBA" : LegacyOpeningFpsResearch.MapName(game.Fps.MapId);
            gameType.text = map + $"   ·   BO{match.BestOf}" + Localize($"   第 {game.Number} 局", $"   Game {game.Number}");
            ShowTeam(leftBadge, 0);
            ShowTeam(rightBadge, 1);
            metric.text = game.Moba != null ? Localize("本局击杀", "Kills") : Localize("本图回合", "Rounds won");
            score.text = game.Score;
            var (blue, red) = game.ScoreAfterGame(league);
            series.text = Localize($"本局后大比分   {blue} : {red}", $"Series after game   {blue} : {red}");
            playback.text = game.HasReplay ? Localize("可回放", "Replay available") : Localize("仅有赛果", "Result only");
            playSelected.interactable = game.HasReplay;

            void ShowTeam(LegacyClubBadgeView badge, int side)
            {
                var team = game.Club(league, side);
                badge.ShowNamedBadge(team.name, team.badge, league.IdentityEditConfig.Colors);
            }
        }
        internal void Show(LegacyOpeningLeague state, DateTime date)
        {
            league = state;
            empty.text = Localize("没有符合条件的比赛", "No matching games");
            heading.text = Localize("比赛历史", "Match history");
            infoTitle.text = Localize("本场详情", "Match details");
            playSelected.GetComponentInChildren<Text>(true).text = Localize("观看录像", "Watch replay");
            back.text = Localize("返回赛程", "Schedule");
            previous.GetComponentInChildren<Text>(true).text = Localize("上一页", "Previous");
            next.GetComponentInChildren<Text>(true).text = Localize("下一页", "Next");
            foreach (var row in rows)
            {
                row.Result.GetComponentInChildren<Text>(true).text = Localize("赛果", "Result");
                row.Watch.GetComponentInChildren<Text>(true).text = Localize("录像", "Replay");
            }
            games = state.GetMatchArchive(date);
            years = new[] { 0 }.Concat(games.Select(game => game.Match.Date.Year).Distinct()).ToArray();
            year = category = 0;
            replayOnly = false;
            Refresh();
            root.SetAsLastSibling();
            root.gameObject.SetActive(true);
        }

        internal void Close() => root.gameObject.SetActive(false);

        private void Refresh()
        {
            yearLabel.text = year == 0 ? Localize("全部年份", "All years") : years[year] + Localize(" 年", "");
            categoryLabel.text = (English ? EnglishCategories : CategoryNames)[category];
            replayLabel.text = replayOnly ? Localize("显示全部", "Show all") : Localize("仅有录像", "Replays only");
            visible = games.Where(game => (year == 0 || game.Match.Date.Year == years[year]) &&
                (category == 0 || (int)game.Category == category) && (!replayOnly || game.HasReplay)).ToArray();
            page = 0;
            Draw();
        }

        private void Draw()
        {
            int pages = Math.Max(1, (visible.Length + PageSize - 1) / PageSize);
            pageLabel.text = visible.Length == 0 ? Localize("无比赛记录", "No matches") : $"{page + 1} / {pages}";
            previous.interactable = page > 0;
            next.interactable = page + 1 < pages;
            for (int index = 0; index < rows.Length; index++)
            {
                var row = rows[index];
                int offset = page * PageSize + index;
                bool active = offset < visible.Length;
                row.Select.gameObject.SetActive(active);
                row.Result.gameObject.SetActive(active);
                row.Watch.gameObject.SetActive(active && visible[offset].HasReplay);
                if (active)
                    row.Label.text = visible[offset].Describe(league);
            }
            Select(0);
        }

    }
}
