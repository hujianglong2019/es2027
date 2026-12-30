using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using ESportsClub.Simulation;
using UnityEngine;
using UnityEngine.UI;
using static ESportsClub.Club.LegacyTitleGameSettings;

namespace ESportsClub.Club
{
    internal sealed class LegacyOpeningFpsRoundReviewView
    {
        private static readonly Color Defense = new Color32(82, 125, 202, 255);
        private static readonly Color Attack = new Color32(214, 83, 71, 255);
        private static readonly Color Lower = new Color32(166, 175, 191, 255);
        private static string Next => Localize("开始下一局", "Next round");

        private readonly GameObject root;
        private readonly Text finishText;
        private readonly Text planText, countdownTip;
        private readonly LegacyFpsMatchSimulation simulation;
        private readonly Button restoreAuto, resume;
        private readonly Action finish;
        private readonly bool finalRound;
        private float remaining = 5f;
        private bool countdownPaused;

        internal LegacyOpeningFpsRoundReviewView(Transform parent, LegacyOpeningLeague league,
            LegacyOpeningLeague.LeagueTeam[] teams, IReadOnlyList<LegacyOpeningLeague.LeagueMember>[] members,
            LegacyFpsMatchFrame frame, LegacyFpsMatchSimulation simulation, Func<string, Sprite> sprite,
            Action setting, Action finish, Action history, Action<int> watch)
        {
            this.finish = finish;
            this.simulation = simulation;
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
            LegacyOpeningFpsPresentation.Label(scoreboard, "txt_round").text = Localize($"第{round.Round}回合", $"Round {round.Round}");
            LegacyOpeningFpsPresentation.Label(panel, "txt_win").text = SideName(round.WinnerSide, round) + Localize("获得胜利", " wins");
            planText = LegacyOpeningFpsPresentation.Label(panel, "txt_roundDesc");
            planText.text = "";
            planText.supportRichText = false;
            planText.alignment = TextAnchor.MiddleCenter;
            planText.resizeTextForBestFit = true;
            planText.resizeTextMinSize = 16;
            planText.resizeTextMaxSize = 24;
            countdownTip = LegacyOpeningFpsPresentation.Label(panel, "txt_tip");
            var tip = countdownTip.rectTransform;
            tip.anchorMin = tip.anchorMax = Vector2.zero;
            tip.pivot = new Vector2(0, .5f);
            tip.anchoredPosition = new Vector2(24, 45);
            countdownTip.alignment = TextAnchor.MiddleCenter;
            countdownTip.resizeTextForBestFit = true;
            countdownTip.resizeTextMinSize = 16;
            countdownTip.resizeTextMaxSize = 24;

            var scorePanel = panel.Find("Score");
            LegacyOpeningFpsPresentation.Label(scorePanel, "TextMeshPro Text (2)").text =
                Localize("开局人均装备价值", "Avg. starting\ngear value");
            LegacyOpeningFpsPresentation.Label(scorePanel, "TextMeshPro Text (4)").text =
                Localize("本局总评", "Round rating");
            float firstRating = AverageRating(members[0], league);
            float secondRating = AverageRating(members[1], league);
            ShowComparison(scorePanel, 1, round.FirstTacticPower * 100, round.SecondTacticPower * 100, 100, colors);
            ShowComparison(scorePanel, 2, round.FirstStartingEquipment, round.SecondStartingEquipment, 16000, colors);
            ShowComparison(scorePanel, 3, firstRating, secondRating, 100, colors);
            ShowComparison(scorePanel, 4, Overall(firstRating, round.FirstStartingEquipment, round.FirstTacticPower),
                Overall(secondRating, round.SecondStartingEquipment, round.SecondTacticPower), 100, colors);
            ShowMvp(panel.Find("Mvp"), league, teams, members, round);
            panel.Find("Tutoria").gameObject.SetActive(false);

            var next = panel.Find("Btn_Finish").GetComponent<Button>();
            finishText = LegacyOpeningFpsPresentation.Label(next.transform, "Text");
            next.onClick.AddListener(finish.Invoke);
            var tactics = panel.Find("Btn_Setting").GetComponent<Button>();
            var replay = UnityEngine.Object.Instantiate(tactics, panel, false);
            replay.name = "Watch round";
            ((RectTransform)replay.transform).anchoredPosition += Vector2.left * 1184f;
            LegacyOpeningFpsPresentation.FitCaption(LegacyOpeningFpsPresentation.Label(replay.transform, "Text"),
                Localize("回看本回合", "Watch round"), 24);
            void Watch(int number)
            {
                Pause();
                watch(number);
            }
            replay.onClick.AddListener(() => Watch(round.Round));
            var rounds = UnityEngine.Object.Instantiate(tactics, panel, false);
            rounds.name = "Round history";
            ((RectTransform)rounds.transform).anchoredPosition += Vector2.left * 888f;
            LegacyOpeningFpsPresentation.Label(rounds.transform, "Text").text = Localize("回合记录", "Round history");
            rounds.onClick.AddListener(() =>
            {
                Pause();
                history();
            });
            resume = UnityEngine.Object.Instantiate(tactics, panel, false);
            resume.name = "Resume countdown";
            var resumeRect = (RectTransform)resume.transform;
            resumeRect.anchorMin = resumeRect.anchorMax = Vector2.zero;
            resumeRect.anchoredPosition = new Vector2(316, 45);
            resumeRect.sizeDelta = new Vector2(212, 57);
            resume.onClick.AddListener(() =>
            {
                if (finalRound || !countdownPaused)
                    return;
                countdownPaused = false;
                RefreshCountdown();
            });
            restoreAuto = UnityEngine.Object.Instantiate(tactics, panel, false);
            restoreAuto.name = "Restore Auto";
            ((RectTransform)restoreAuto.transform).anchoredPosition += Vector2.left * 592f;
            LegacyOpeningFpsPresentation.FitCaption(LegacyOpeningFpsPresentation.Label(restoreAuto.transform, "Text"),
                Localize("战术和采购全自动", "Reset both to auto"), 23);
            restoreAuto.onClick.AddListener(() =>
            {
                Pause();
                // Keep the earlier instructions for replay. Only the last one takes effect.
                if (simulation.TrySetNextRoundPlan(0, null, LegacyFpsBuyMode.Auto))
                    ShowNextPlan();
                else
                    planText.text = Localize("未能恢复自动安排。", "Could not restore the automatic plan.");
            });
            tactics.interactable = !finalRound;
            tactics.onClick.AddListener(setting.Invoke);
            var pause = panel.Find("btn_pause").GetComponent<Button>();
            // The full-screen transparent pause target must sit behind the round icons.
            pause.transform.SetAsFirstSibling();
            pause.onClick.AddListener(Pause);
            foreach (var graphic in panel.GetComponentsInChildren<Graphic>(true))
                graphic.raycastTarget = graphic == next.targetGraphic || graphic == tactics.targetGraphic ||
                    graphic == restoreAuto.targetGraphic || graphic == rounds.targetGraphic || graphic == pause.targetGraphic ||
                    graphic == replay.targetGraphic || graphic == resume.targetGraphic;
            ShowHistory(panel.Find("RoundHistory"), simulation.Rounds, sprite, Watch);
            ShowNextPlan();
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

        private void ShowNextPlan()
        {
            var plan = simulation.GetPendingNextRoundPlan(0);
            bool manual = plan != null && (plan.TacticId.HasValue || plan.BuyMode != LegacyFpsBuyMode.Auto);
            restoreAuto.gameObject.SetActive(!finalRound && manual);
            if (finalRound)
                return;
            bool defense = simulation.IsNextRoundDefense(0);
            string side = LegacyOpeningFpsPresentation.SideName(defense);
            string phase = LegacyOpeningFpsRoundTacticsView.EconomyResetLabel(simulation,
                simulation.Rounds[simulation.Rounds.Count - 1].FirstOnDefense);
            string label = manual ? Localize("已安排", "Scheduled") : Localize("自动安排", "Automatic");
            string buy = LegacyOpeningFpsRoundTacticsView.BuyPlanLabel(plan?.BuyMode ?? LegacyFpsBuyMode.Auto);
            if (plan?.BuyMode == LegacyFpsBuyMode.Custom)
            {
                var draft = simulation.CreateNextRoundEquipmentDraft(0);
                buy += $" · {LegacyOpeningFpsRoundTacticsView.CustomPlanCost(draft)}";
            }
            else if ((plan == null || plan.BuyMode == LegacyFpsBuyMode.Auto) &&
                simulation.GetPredictedPurchase(0, false) is { } predicted)
                buy += $" ({LegacyOpeningFpsRoundTacticsView.PurchaseLabel(predicted)})";
            int round = simulation.NextRound;
            string title = Localize($"第 {round} 回合", $"Round {round}");
            string tactic = LegacyOpeningFpsRoundTacticsView.TacticLabel(simulation.GetNextRoundTactic(0).Name,
                plan?.TacticId == null);
            planText.text = $"{title} · {label} · {side}" + (phase.Length == 0 ? "" : $" · {phase}") +
                $"\n{tactic} · {buy}";
        }

        internal void SetVisible(bool visible)
        {
            Pause();
            if (visible)
                ShowNextPlan();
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
            // Pausing via the background stays idempotent. Only an explicit resume
            // continues the remaining time after tactics, orders or instant replay.
            bool canResume = !finalRound && countdownPaused;
            resume.gameObject.SetActive(canResume);
            countdownTip.rectTransform.sizeDelta = new Vector2(canResume ? 172 : 394, 54);
            if (canResume)
            {
                int seconds = Mathf.CeilToInt(remaining);
                LegacyOpeningFpsPresentation.FitCaption(LegacyOpeningFpsPresentation.Label(resume.transform, "Text"),
                    Localize($"继续倒计时 ({seconds})", $"Resume ({seconds}s)"), 22);
            }
            countdownTip.text = finalRound ? "" : countdownPaused
                ? Localize("倒计时已暂停", "Countdown paused")
                : Localize("点击空白处暂停倒计时", "Click the background to pause the countdown");
            finishText.text = finalRound ? Localize("确定", "Confirm") : countdownPaused ? Next : $"{Next}({Mathf.CeilToInt(remaining)})";
        }

        private static string SideName(int side, LegacyFpsRoundResult round) =>
            LegacyOpeningFpsPresentation.SideName((side == 0) == round.FirstOnDefense);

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
                LegacyFpsMatchEventKind.BombDefused => person.Name + Localize("成功拆除了炸药包！", " defused the bomb!"),
                LegacyFpsMatchEventKind.BombPlanted => person.Name + Localize("成功安放了炸药包！", " planted the bomb!"),
                _ => Localize($"{person.Name}成功击杀了{round.MvpKills}名敌人！", $"{person.Name} · Kills {round.MvpKills}")
            };
        }

        private static void ShowHistory(Transform panel, IReadOnlyList<LegacyFpsRoundResult> history,
            Func<string, Sprite> sprite, Action<int> watch)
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
                    if (icon.enabled)
                    {
                        icon.raycastTarget = true;
                        var button = icon.gameObject.AddComponent<Button>();
                        button.targetGraphic = icon;
                        button.onClick.AddListener(() => watch(result.Round));
                    }
                }
            }
        }

        internal static string WinSprite(LegacyFpsRoundResult round) => round.Reason switch
        {
            LegacyFpsRoundReason.BombDefused => "win_ct_defuse",
            LegacyFpsRoundReason.BombExploded => "win_t_bomb",
            LegacyFpsRoundReason.TimeExpired => "win_ct_time",
            _ => (round.WinnerSide == 0) == round.FirstOnDefense ? "win_ct_kill" : "win_t_kill"
        };
    }
}
