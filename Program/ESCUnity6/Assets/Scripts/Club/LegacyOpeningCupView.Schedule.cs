using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Events;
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
        private Text drawTitle, reportHint;
        private LegacyOpeningTrainingHint rules;
        private RectTransform rulePopup;
        private Button drawList, drawGroup, drawPrizes;
        private bool selectingDraw;

        private void PrepareSchedule(Font font)
        {
            draw = (RectTransform)LegacyOpeningCareerMenu.Instantiate("UI/Club/cup_schedule", shell, "Schedule", font).transform;
            // UICupSchedule's original rule icon would overlap the extra Prizes button.
            var tip = (RectTransform)draw.Find("Tips");
            tip.SetParent(shell, false);
            tip.anchorMin = tip.anchorMax = new Vector2(.86f, .962f);
            tip.pivot = Vector2.one * .5f;
            tip.anchoredPosition = Vector2.zero;
            tip.sizeDelta = new Vector2(32, 32);
            var icon = tip.GetComponent<Image>();
            icon.color = Color.white;
            icon.raycastTarget = true;
            rules = tip.gameObject.AddComponent<LegacyOpeningTrainingHint>();
            rulePopup = LegacyOpeningTrainingHint.Create(shell, font);
            rulePopup.name = "Cup Rule Hint";
            reportHint = Label("Cup Report Hint", shell, font, "", 18, new Vector2(.525f, .938f), new Vector2(.831f, .985f));
            reportHint.color = new Color32(252, 210, 131, 255);
            reportHint.raycastTarget = false;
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
            rules.gameObject.SetActive(visible && original);
            reportHint.gameObject.SetActive(visible && original);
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

        private void SetReportHint(bool available)
        {
            reportHint.text = available ? Localize("点金色比分查看战报", "Select a gold score for the report") : "";
            rules.BindText(rulePopup, world != null ? WorldRules(world.Definition) :
                CompetitionRules(cups[selection]), null);
        }

        private void DrawScore(Transform row, string value, bool hasReport)
        {
            var score = row.Find("Score").GetComponent<Text>();
            score.text = value;
            score.color = hasReport ? reportHint.color : Color.white;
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
            internal readonly UnityAction Report;

            internal DrawGame(DateTime day, int format, Team first = null, Team second = null,
                (int First, int Second) score = default, Team winner = null, UnityAction report = null)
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
        // Archive and pregame links open the latest completed map. The report owns navigation within the series.
        private UnityAction SavedReport(LegacyOpeningFpsMatchResult fps, LegacyOpeningMobaResult moba)
        {
            if (fps != null && OpenReport != null)
                return () => OpenReport(fps);
            if (moba != null && OpenMobaReport != null)
                return () => OpenMobaReport(moba);
            return null;
        }

        private (int First, int Second) Score(Cup.Match match, out UnityAction report)
        {
            report = null;
            if (match?.AiResult is { } ai)
            {
                int wins = match.Fixture.MatchType / 2 + 1;
                return ai.WinnerSide == 0 ? (wins, ai.LosingWins) : (ai.LosingWins, wins);
            }
            if (match?.Player is not { } player) return default;
            var fpsGames = league.GetFpsGames(player);
            var moba = fpsGames.Count == 0 ? league.GetLatestMobaGame(player) : null;
            if (fpsGames.Count == 0 && moba == null) return default;
            report = SavedReport(fpsGames.LastOrDefault(), moba);
            var (blue, red) = fpsGames.Count == 0 ? league.GetMobaSeriesScore(player) :
                player.BestOf == 1 ? (fpsGames[0].PlayerRounds, fpsGames[0].OpponentRounds) : league.GetFpsSeriesScore(player);
            return match.First.Id == player.Team1Id ? (blue, red) : (red, blue);
        }

        private void ShowSide(Transform row, Team team, string badge, string missing)
        {
            var icon = row.Find(badge);
            var pending = row.Find(missing);
            var name = icon.Find("name").GetComponent<Text>();
            var link = name.GetComponent<Button>() ?? name.gameObject.AddComponent<Button>();
            // Round-robin and knockout rows are recycled across groups, rounds and editions.
            link.onClick.RemoveAllListeners();
            link.interactable = name.raycastTarget = team != null;
            icon.gameObject.SetActive(team != null);
            pending.gameObject.SetActive(team == null);
            if (team == null)
            {
                name.text = "";
                pending.GetComponentInChildren<Text>(true).text = Localize("待定", "TBD");
                return;
            }
            LegacyClubBadgeView.BindOriginal(icon).ShowNamedBadge(team.Name, team.BadgeFigure, league.IdentityEditConfig.Colors);
            if (badge == "Club1Icon")
            {
                // The original first label extends 30 units into the score. Keep its left edge and the gold score separate.
                var rect = name.rectTransform;
                rect.anchoredPosition = new Vector2(104.3f, rect.anchoredPosition.y);
                rect.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, 140);
            }
            // The winner's highlight sits in front of the link in the original template.
            if (row.Find("IsPlayer") is { } highlight)
                highlight.GetComponent<Image>().raycastTarget = false;
            name.color = new Color32(110, 235, 255, 255);
            link.targetGraphic = name;
            link.onClick.AddListener(() =>
            {
                if (closeEntrant != null || !link.isActiveAndEnabled || !link.IsInteractable()) return;
                LegacyTitleSettingsView.PlayClick();
                closeEntrant = OpenClubLink(link, shell, "Cup Team", league, today, team.Id, onRegistered, () => closeEntrant = null);
                if (closeEntrant == null)
                    reportHint.text = Localize("该战队当前未注册。", "This team is not currently registered.");
            });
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
