using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using ESportsClub.Simulation;
using UnityEngine;
using UnityEngine.UI;

namespace ESportsClub.Club
{
    internal sealed class LegacyOpeningFpsRoundReviewView
    {
        private static readonly Color Defense = new Color32(82, 125, 202, 255);
        private static readonly Color Attack = new Color32(214, 83, 71, 255);
        private static readonly Color Lower = new Color32(166, 175, 191, 255);
        private const string Next = "开始下一局";

        private readonly GameObject root;
        private readonly Text finishText;
        private readonly Action finish;
        private readonly bool finalRound;
        private float remaining = 5f;
        private bool countdownPaused;

        internal LegacyOpeningFpsRoundReviewView(Transform parent, LegacyOpeningLeague league,
            LegacyOpeningLeague.LeagueTeam[] teams, IReadOnlyList<LegacyOpeningLeague.LeagueMember>[] members,
            LegacyFpsMatchFrame frame, IReadOnlyList<LegacyFpsRoundResult> history, Func<string, Sprite> sprite,
            Action setting, Action finish)
        {
            this.finish = finish;
            finalRound = frame.WinnerSide.HasValue;
            root = LegacyOpeningFpsPresentation.Load("fps_round_end", parent);
            root.name = "FPS Round Review";
            var panel = root.transform;
            var scoreboard = panel.Find("GameScoreBoard");
            var round = frame.LastRound;
            var colors = new[] { round.FirstOnDefense ? Defense : Attack, round.FirstOnDefense ? Attack : Defense };
            for (int side = 0; side < teams.Length; side++)
            {
                int number = side + 1;
                var header = scoreboard.Find($"Team{number}");
                LegacyOpeningFpsPresentation.Badge(header, "clubicon1", teams[side], league);
                var sideLabel = LegacyOpeningFpsPresentation.Label(header, "txt_team1Side");
                var score = LegacyOpeningFpsPresentation.Label(header, "txt_team1Score");
                sideLabel.text = SideName(side, round);
                sideLabel.color = score.color = colors[side];
                score.text = (side == 0 ? round.FirstScore : round.SecondScore).ToString(CultureInfo.InvariantCulture);
                LegacyOpeningFpsPresentation.Label(panel,
                    $"Score/TextMeshPro Text/TextMeshPro Text team{number}").text = side == 0 ? frame.FirstTactic : frame.SecondTactic;
            }
            scoreboard.Find("win").gameObject.SetActive(round.WinnerSide == 0);
            scoreboard.Find("lose").gameObject.SetActive(round.WinnerSide == 1);
            LegacyOpeningFpsPresentation.Label(scoreboard, "txt_round").text = $"第{round.Round}回合";
            LegacyOpeningFpsPresentation.Label(panel, "txt_win").text = $"{SideName(round.WinnerSide, round)}获得胜利";
            LegacyOpeningFpsPresentation.Label(panel, "txt_roundDesc").text = "";

            var scorePanel = panel.Find("Score");
            float firstRating = AverageRating(members[0], league);
            float secondRating = AverageRating(members[1], league);
            ShowComparison(scorePanel, 1, round.FirstTacticPower * 100, round.SecondTacticPower * 100, 100, colors);
            ShowComparison(scorePanel, 2, round.FirstStartingEquipment, round.SecondStartingEquipment, 16000, colors);
            ShowComparison(scorePanel, 3, firstRating, secondRating, 100, colors);
            ShowComparison(scorePanel, 4, Overall(firstRating, round.FirstStartingEquipment, round.FirstTacticPower),
                Overall(secondRating, round.SecondStartingEquipment, round.SecondTacticPower), 100, colors);
            ShowMvp(panel.Find("Mvp"), league, teams, members, round);
            ShowHistory(panel.Find("RoundHistory"), history, sprite);
            panel.Find("Tutoria").gameObject.SetActive(false);

            var next = panel.Find("Btn_Finish").GetComponent<Button>();
            finishText = LegacyOpeningFpsPresentation.Label(next.transform, "Text");
            next.onClick.AddListener(finish.Invoke);
            var tactics = panel.Find("Btn_Setting").GetComponent<Button>();
            tactics.interactable = !finalRound;
            tactics.onClick.AddListener(setting.Invoke);
            var pause = panel.Find("btn_pause").GetComponent<Button>();
            pause.onClick.AddListener(Pause);
            foreach (var graphic in panel.GetComponentsInChildren<Graphic>(true))
                graphic.raycastTarget = graphic == next.targetGraphic || graphic == tactics.targetGraphic || graphic == pause.targetGraphic;
            RefreshCountdown();
        }

        internal void Advance(float delta)
        {
            if (countdownPaused || finalRound)
                return;
            remaining -= delta;
            if (remaining <= 0)
                finish();
            else
                RefreshCountdown();
        }

        internal void SetVisible(bool visible)
        {
            Pause();
            root.SetActive(visible);
        }

        internal void Dispose()
        {
            root.SetActive(false);
            UnityEngine.Object.Destroy(root);
        }

        private void Pause()
        {
            countdownPaused = true;
            RefreshCountdown();
        }

        private void RefreshCountdown()
        {
            finishText.text = finalRound ? "确定" : countdownPaused ? Next : $"{Next}({Mathf.CeilToInt(remaining)})";
        }

        private static string SideName(int side, LegacyFpsRoundResult round) =>
            (side == 0) == round.FirstOnDefense ? "反恐精英" : "恐怖分子";

        private static float AverageRating(IReadOnlyList<LegacyOpeningLeague.LeagueMember> members, LegacyOpeningLeague league) =>
            members.Take(5).Average(member => member.Draft.GetOverallRating(league.RatingMagnification));

        private static float? Overall(float rating, float equipment, float? power) =>
            (rating / 100 + equipment / 16000 + power) / 3f * 100;

        private static void ShowComparison(Transform panel, int row, float? first, float? second, int scale, Color[] colors)
        {
            var group = panel.Find($"TextMeshPro Text ({row})");
            for (int side = 0; side < colors.Length; side++)
            {
                int number = side + 1;
                float? value = side == 0 ? first : second;
                var bar = group.Find($"team{number}").GetComponent<Image>();
                bar.transform.localScale = new Vector3(Mathf.Clamp01((value ?? 0) / scale), 1, 1);
                bar.color = (side == 0 ? first > second : second >= first) ? colors[side] : Lower;
                LegacyOpeningFpsPresentation.Label(group, $"TextMeshPro Text team{number} ({row})").text =
                    value?.ToString("F0", CultureInfo.InvariantCulture) ?? "—";
            }
        }

        private static void ShowMvp(Transform panel, LegacyOpeningLeague league, LegacyOpeningLeague.LeagueTeam[] teams,
            IReadOnlyList<LegacyOpeningLeague.LeagueMember>[] members, LegacyFpsRoundResult round)
        {
            panel.gameObject.SetActive(round.MvpSlot >= 0);
            if (round.MvpSlot < 0)
                return;
            LegacyOpeningFpsPresentation.Badge(panel, "clubicon1", teams[round.WinnerSide], league, named: false);
            var member = members[round.WinnerSide][round.MvpSlot].Draft;
            var person = member.PlayerIdentity;
            var card = panel.Find("Player");
            card.Find("Head").GetComponent<LegacyRosterFaceView>().Show(person.Figure, person.CustomFigure);
            LegacyOpeningFpsPresentation.Label(card, "name").text = person.Nickname;
            LegacyOpeningFpsPresentation.Label(card, "position").text = LegacyOpeningFpsPresentation.RoleLabel(member.Positions[0]);
            card.Find("Overall").GetComponent<LegacyRosterStars>().Show(member.GetPotentialRating(league.RatingMagnification),
                member.GetOverallRating(league.RatingMagnification));
            LegacyOpeningFpsPresentation.Label(panel, "txt_mvpDesc").text = round.MvpObjective switch
            {
                LegacyFpsMatchEventKind.BombDefused => $"{person.Name}成功拆除了炸药包！",
                LegacyFpsMatchEventKind.BombPlanted => $"{person.Name}成功引爆了炸药包！",
                _ => $"{person.Name}成功击杀了{round.MvpKills}名敌人！"
            };
        }

        private static void ShowHistory(Transform panel, IReadOnlyList<LegacyFpsRoundResult> history, Func<string, Sprite> sprite)
        {
            var round = history[history.Count - 1];
            int overtimeSize = LegacyFpsMatchSimulation.OvertimeRounds;
            int regulationSize = LegacyFpsMatchSimulation.RegulationRounds;
            int stageStart = round.Overtime == 0 ? 0 : regulationSize + (round.Overtime - 1) * overtimeSize;
            int half = (round.Overtime == 0 ? regulationSize : overtimeSize) / 2;
            var divider = (RectTransform)panel.Find("history_bg");
            divider.anchoredPosition = new Vector2(half * 40 - 5, divider.anchoredPosition.y);
            for (int side = 0; side < 2; side++)
            {
                var row = panel.Find($"Team{side + 1}");
                var template = row.Find("Image").GetComponent<Image>();
                template.gameObject.SetActive(false);
                for (int i = stageStart; i < history.Count; i++)
                {
                    var result = history[i];
                    var icon = UnityEngine.Object.Instantiate(template, row, false);
                    icon.name = $"Round {result.Round}";
                    icon.enabled = result.WinnerSide == side;
                    icon.sprite = sprite(WinSprite(result));
                    icon.gameObject.SetActive(true);
                }
            }
        }

        private static string WinSprite(LegacyFpsRoundResult round) => round.Reason switch
        {
            LegacyFpsRoundReason.BombDefused => "win_ct_defuse",
            LegacyFpsRoundReason.BombExploded => "win_t_bomb",
            LegacyFpsRoundReason.TimeExpired => "win_ct_time",
            _ => (round.WinnerSide == 0) == round.FirstOnDefense ? "win_ct_kill" : "win_t_kill"
        };
    }
}
