using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using static ESportsClub.Club.LegacyTitleGameSettings;
using static ESportsClub.Club.LegacyOpeningScheduleView;
using Cup = ESportsClub.Club.LegacyOpeningLeague.OpeningCup;
using Team = ESportsClub.Club.LegacyOpeningLeague.LeagueTeam;

namespace ESportsClub.Club
{
    internal sealed partial class LegacyOpeningCupView
    {
        private RectTransform draw;
        private Dropdown phases, groups;
        private Text drawTitle;
        private Button drawList, drawGroup, drawPrizes;
        private bool selectingDraw;

        private void PrepareSchedule(Font font)
        {
            draw = (RectTransform)LegacyOpeningCareerMenu.Instantiate("UI/Club/cup_schedule", shell, "Schedule", font).transform;
            draw.Find("Tips").gameObject.SetActive(false);
            draw.Find("Elements").gameObject.SetActive(false);
            phases = draw.Find("Phase").GetComponent<Dropdown>();
            groups = draw.Find("Group").GetComponent<Dropdown>();
            foreach (var picker in new[] { phases, groups })
            {
                // The old dropdown used a disabled background and a raycastable text label.
                var option = picker.template.Find("Viewport/Content/Item/Item Background").GetComponent<Image>();
                option.enabled = option.raycastTarget = true;
                option.color = picker.image.color;
                picker.alphaFadeSpeed = 0;
                picker.itemText.fontSize = 19;
            }
            phases.onValueChanged.AddListener(index =>
            {
                if (selectingDraw) return;
                if (world != null)
                {
                    SelectSchedule(index == 0 ? ScheduleMode.Table : ScheduleMode.Knockout, Math.Max(group, 0));
                    return;
                }
                var cup = cups[selection];
                var mode = cup.HasGroups && index == 0 ? ScheduleMode.Table : ScheduleMode.Knockout;
                SelectSchedule(mode, cup.Definition.ReseedSemifinals ? index : Math.Max(group, 0));
            });
            groups.onValueChanged.AddListener(index =>
            {
                if (!selectingDraw) SelectSchedule(ScheduleMode.Table, index);
            });
            drawTitle = Label("Cup Schedule Name", draw, font, "", 19, new Vector2(.375f, .94f), new Vector2(.595f, .984f));
            drawList = AddButton("Cup Schedule All", draw, font, "", .60f, .724f, () => SelectSchedule(ScheduleMode.All), .94f, .984f);
            drawGroup = AddButton("Cup Schedule Records", draw, font, "", .73f, .861f,
                () => SelectSchedule(world == null ? ScheduleMode.GroupFixtures : ScheduleMode.Table, group), .94f, .984f);
            drawPrizes = AddButton("Cup Schedule Prizes", draw, font, "", .867f, .98f, () =>
            {
                showingPrizes = true;
                ShowOverview(false);
            }, .94f, .984f);
            foreach (var text in draw.GetComponentsInChildren<Text>(true))
            {
                text.supportRichText = false;
                text.resizeTextForBestFit = true;
                text.resizeTextMinSize = 12;
                text.resizeTextMaxSize = Mathf.Clamp(text.fontSize, 18, 23);
                text.raycastTarget = false;
            }
        }

        private void SetScheduleVisible(bool visible)
        {
            bool original = !showingPrizes && mode is ScheduleMode.Table or ScheduleMode.Knockout;
            draw.gameObject.SetActive(visible && original);
            schedule.gameObject.SetActive(visible && !original);
        }

        private void OpenDraw(Cup cup)
        {
            bool inPlayoffs = cup.Matches.Any(match => match.GroupIndex < 0);
            if (cup.HasGroups && !inPlayoffs)
            {
                int index = cup.Draw.Where(row => row.Team.Id == league.PlayerTeam.Id)
                    .Select(row => row.Group).FirstOrDefault();
                SelectSchedule(ScheduleMode.Table, index);
                return;
            }
            bool reseeded = cup.Definition.ReseedSemifinals && cup.Matches.Any(match => match.Fixture.RoundIndex > 0);
            SelectSchedule(ScheduleMode.Knockout, reseeded ? 1 : 0);
        }

        private void ShowDraw(Cup cup)
        {
            var definition = cup.Definition;
            bool table = mode == ScheduleMode.Table;
            int count = definition.GroupStage?.Groups.Length ?? 0;
            bool mixed = count > 0 && definition.PlayoffRoundCount > 0;
            bool split = definition.ReseedSemifinals;
            group = Mathf.Clamp(group, 0, split ? 1 : Math.Max(0, count - 1));
            drawTitle.text = title.text;
            drawList.gameObject.SetActive(true);
            drawList.GetComponentInChildren<Text>(true).text = Localize("全部赛程", "All fixtures");
            drawGroup.gameObject.SetActive(table && cup.HasDraw);
            drawGroup.GetComponentInChildren<Text>(true).text = Localize("小组赛程", "Group fixtures");
            drawPrizes.gameObject.SetActive(cup.Rewards != null);
            drawPrizes.GetComponentInChildren<Text>(true).text = Localize("名次奖励", "Prizes");
            var page = DrawPage(table, count, mixed, split);
            if (table) ShowTable(page, cup);
            else ShowBracket(page, cup);
        }

        private Transform DrawPage(bool table, int count, bool mixed, bool split)
        {
            selectingDraw = true;
            try
            {
                var choices = new List<string>();
                if (mixed || split)
                {
                    choices.Add(split ? Localize("资格赛", "Qualifiers") : Localize("小组赛", "Group stage"));
                    choices.Add(Localize("淘汰赛", "Knockout"));
                }
                else choices.Add(table ? Localize("循环赛", "Round robin") : Localize("淘汰赛", "Knockout"));
                phases.ClearOptions();
                phases.AddOptions(choices);
                phases.SetValueWithoutNotify(split ? group : mixed && !table ? 1 : 0);
                phases.interactable = choices.Count > 1;
                groups.gameObject.SetActive(table && count > 1);
                groups.ClearOptions();
                if (table && count > 1)
                {
                    groups.AddOptions(Enumerable.Range(0, count).Select(i =>
                        Localize($"{(char)('A' + i)} 组", $"Group {(char)('A' + i)}")).ToList());
                    groups.SetValueWithoutNotify(group);
                }
            }
            finally { selectingDraw = false; }
            var robin = draw.Find("RoundRobin");
            var knockoutPage = draw.Find("KnockOut");
            robin.gameObject.SetActive(table);
            knockoutPage.gameObject.SetActive(!table);
            return table ? robin : knockoutPage;
        }

        private readonly struct DrawGame
        {
            internal readonly Team First, Second, Winner;
            internal readonly DateTime Date;
            internal readonly int Format;
            internal readonly (int First, int Second) Score;
            internal readonly LegacyOpeningFpsMatchResult Report;

            internal DrawGame(DateTime day, int format, Team first = null, Team second = null,
                (int First, int Second) score = default, Team winner = null, LegacyOpeningFpsMatchResult report = null)
            {
                Date = day;
                Format = format;
                First = first;
                Second = second;
                Score = score;
                Winner = winner;
                Report = report;
            }
        }

        private DrawGame DrawFixture(Cup.Match match)
        {
            var score = Score(match, out var report);
            return new DrawGame(match.Fixture.Date, match.Fixture.MatchType, match.First, match.Second,
                score, match.Winner(league), report);
        }

        private void ShowTeamFixtures(Team team)
        {
            showingPrizes = false;
            if (world != null)
            {
                int pool = world.Groups.ToList().FindIndex(set => set.Any(entry => entry.Id == team.Id));
                if (pool >= 0) SelectSchedule(ScheduleMode.Table, pool, team);
            }
            else SelectSchedule(ScheduleMode.Club, team: team);
        }
        private (int First, int Second) Score(Cup.Match match, out LegacyOpeningFpsMatchResult report)
        {
            report = null;
            if (match?.AiResult is { } ai)
            {
                int wins = match.Fixture.MatchType / 2 + 1;
                return ai.WinnerSide == 0 ? (wins, ai.LosingWins) : (ai.LosingWins, wins);
            }
            if (match?.Player is not { } player) return default;
            var fpsGames = league.GetFpsGames(player);
            report = fpsGames.LastOrDefault();
            if (fpsGames.Count == 0 && league.GetMobaGames(player).Count == 0) return default;
            var (blue, red) = fpsGames.Count == 0 ? league.GetMobaSeriesScore(player) :
                player.BestOf == 1 ? (fpsGames[0].PlayerRounds, fpsGames[0].OpponentRounds) : league.GetFpsSeriesScore(player);
            return match.First.Id == player.Team1Id ? (blue, red) : (red, blue);
        }

        private void ShowSide(Transform row, Team team, string badge, string missing)
        {
            var icon = row.Find(badge);
            var pending = row.Find(missing);
            icon.gameObject.SetActive(team != null);
            pending.gameObject.SetActive(team == null);
            if (team == null)
            {
                pending.GetComponentInChildren<Text>(true).text = Localize("待定", "TBD");
                return;
            }
            LegacyClubBadgeView.BindOriginal(icon).ShowNamedBadge(team.Name, team.BadgeFigure, league.IdentityEditConfig.Colors);
        }

        private static void ScheduleText(Transform parent, string path, string text) =>
            parent.Find(path).GetComponent<Text>().text = text;

        private static RectTransform ScheduleRow(Transform parent, Transform original, int index, string name)
        {
            var row = (RectTransform)(index < parent.childCount ? parent.GetChild(index) :
                UnityEngine.Object.Instantiate(original, parent, false));
            row.name = name;
            row.gameObject.SetActive(true);
            return row;
        }

        private static void HideRows(Transform parent, int from)
        {
            for (int i = from; i < parent.childCount; i++)
                parent.GetChild(i).gameObject.SetActive(false);
        }
    }
}
