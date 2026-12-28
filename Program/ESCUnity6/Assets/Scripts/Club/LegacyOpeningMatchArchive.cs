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

            // A historical row ends at this game, even after the rest of the series has been played.
            internal (int Blue, int Red) ScoreAfterGame(LegacyOpeningLeague league)
            {
                if (Moba != null)
                    return league.GetMobaScoreThrough(Match, Number);
                int wins = league.GetFpsGames(Match).Count(game => game.GameNumber <= Number && game.WinnerTeamId == Match.Team1Id);
                return (wins, Number - wins);
            }

            internal string Describe(LegacyOpeningLeague league)
            {
                var fixture = Match;
                string competition = fixture.IsCup ? league.GetCupMatchLabels(fixture).Name :
                    fixture.IsFriendly ? Localize("友谊赛", "Friendly") :
                    fixture.IsPromotionPlayoff ? Localize(fixture.PlayoffName, fixture.IsRelegationPlayoff ? "Relegation playoff" : "Promotion playoff") :
                    English ? league.LeagueOptions.FirstOrDefault(option => option.Id == fixture.CompetitionId)?.Abbreviation ?? "League" :
                    league.GetDomesticLeagueName(fixture.CompetitionId);
                string opponent = league.GetMatchTeam(fixture.Team2Id).Name;
                string score = Moba != null ? $"{Moba.Player.Kills} : {Moba.Opponent.Kills}" :
                    $"{LegacyOpeningFpsResearch.MapName(Fps.MapId)}   {Fps.PlayerRounds} : {Fps.OpponentRounds}";
                string outcome = (Moba?.WinnerTeamId ?? Fps.WinnerTeamId) == league.PlayerTeam.Id ?
                    Localize("胜", "Win") : Localize("负", "Loss");
                string series = "";
                if (fixture.BestOf > 1)
                {
                    var (blue, red) = ScoreAfterGame(league);
                    series = Localize($" 第 {Number} 局 · 大比分 {blue}-{red}", $" Game {Number} · Series {blue}-{red}");
                }
                return $"{FormatDate(fixture.Date)}   {competition}{series}   {opponent}   {score}   {outcome}";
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
        private readonly (Text Label, Button Result, Button Watch)[] rows = new (Text, Button, Button)[PageSize];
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
            root.gameObject.AddComponent<Image>().color = new Color(.035f, .05f, .08f, .94f);
            var panel = Rect("Archive Panel", root, new Vector2(.09f, .09f), new Vector2(.91f, .91f));
            panel.gameObject.AddComponent<Image>().color = new Color(.10f, .15f, .23f);
            heading = Label("Archive Heading", panel, font, "", 25, new Vector2(.035f, .85f), new Vector2(.23f, .97f), TextAnchor.MiddleLeft);
            yearLabel = Control("Archive Year", "全部年份", .25f, .363f, () => { year = (year + 1) % years.Length; Refresh(); });
            categoryLabel = Control("Archive Competition", "全部赛事", .375f, .53f,
                () => { category = (category + 1) % CategoryNames.Length; Refresh(); });
            replayLabel = Control("Archive Filter Replays", "仅有录像", .545f, .68f,
                () => { replayOnly = !replayOnly; Refresh(); });
            back = Control("Close Match Archive", "返回赛程", .82f, .965f, Close);
            previous = AddButton("Previous Archive Page", panel, font, "上一页", new Vector2(.31f, .03f), new Vector2(.44f, .095f),
                () => { page--; Draw(); });
            next = AddButton("Next Archive Page", panel, font, "下一页", new Vector2(.56f, .03f), new Vector2(.69f, .095f),
                () => { page++; Draw(); });
            pageLabel = Label("Archive Page", panel, font, "", 17, new Vector2(.435f, .03f), new Vector2(.565f, .095f));
            for (int index = 0; index < PageSize; index++)
            {
                int slot = index;
                float top = .83f - index * .072f, bottom = top - .063f;
                var label = Label("Archive Game " + slot, panel, font, "", 17, new Vector2(.04f, bottom),
                    new Vector2(.695f, top), TextAnchor.MiddleLeft);
                label.resizeTextForBestFit = true;
                label.resizeTextMinSize = 12;
                var result = AddButton("Archive Result " + slot, panel, font, "赛果", new Vector2(.715f, bottom), new Vector2(.82f, top),
                    () => open(visible[page * PageSize + slot], false));
                var watch = AddButton("Archive Watch " + slot, panel, font, "录像", new Vector2(.845f, bottom), new Vector2(.95f, top),
                    () => open(visible[page * PageSize + slot], true));
                rows[index] = (label, result, watch);
            }
            Close();

            Text Control(string name, string caption, float left, float right, Action callback) =>
                AddButton(name, panel, font, caption, new Vector2(left, .875f), new Vector2(right, .95f), () => callback())
                    .GetComponentInChildren<Text>();
        }

        internal void Show(LegacyOpeningLeague state, DateTime date)
        {
            league = state;
            heading.text = Localize("比赛历史", "Match history");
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
                row.Label.gameObject.SetActive(active);
                row.Result.gameObject.SetActive(active);
                row.Watch.gameObject.SetActive(active && visible[offset].HasReplay);
                if (active)
                    row.Label.text = visible[offset].Describe(league);
            }
        }

    }
}
