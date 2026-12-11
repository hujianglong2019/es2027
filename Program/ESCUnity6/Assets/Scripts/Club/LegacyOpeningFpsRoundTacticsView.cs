using System;
using System.Globalization;
using System.Linq;
using ESportsClub.Simulation;
using UnityEngine;
using UnityEngine.UI;

namespace ESportsClub.Club
{
    internal sealed partial class LegacyOpeningFpsRoundTacticsView
    {
        private static readonly Color DefenseTint = new Color32(82, 125, 202, 255);
        private static readonly Color AttackTint = new Color32(214, 83, 71, 255);
        private static readonly Color RowNormal = new Color32(79, 85, 113, 46);
        private static readonly Color RowSelected = new Color32(63, 159, 171, 255);
        private static readonly string[] BuyButtons = { "Auto", "ECO", "HalfForceBuy", "ForceBuy", "FullBuy" };

        private readonly GameObject root;
        private readonly LegacyFpsMatchSimulation simulation;
        private readonly Button[] economy;
        private readonly Button[] tactics;
        private readonly Action<bool> closed;
        private readonly bool openingRound;
        private LegacyFpsBuyMode buyMode;
        private int selected;

        internal LegacyOpeningFpsRoundTacticsView(Transform parent, LegacyOpeningLeague league,
            LegacyOpeningLeague.LeagueTeam first, LegacyOpeningLeague.LeagueTeam second,
            LegacyFpsMatchSimulation simulation, bool fromReview, Action<bool> closed)
            : this(parent, league, first, second, simulation, fromReview, closed, openingRound: false)
        {
        }

        internal LegacyOpeningFpsRoundTacticsView(Transform parent, LegacyOpeningLeague league,
            LegacyOpeningLeague.LeagueTeam first, LegacyOpeningLeague.LeagueTeam second,
            LegacyFpsMatchSimulation simulation, bool fromReview, Action<bool> closed, bool openingRound)
        {
            this.simulation = simulation;
            this.closed = closed;
            this.openingRound = openingRound;
            root = LegacyOpeningFpsPresentation.Load("fps_round_tactics", parent);
            root.name = "FPS Round Tactics";
            root.SetActive(true);
            root.transform.SetAsLastSibling();
            var panel = root.transform;
            var scoreboard = panel.Find("GameScoreBoard");
            var frame = simulation.Capture();
            var teams = new[] { first, second };
            for (int side = 0; side < teams.Length; side++)
            {
                var team = teams[side];
                int number = side + 1;
                var header = scoreboard.Find($"Team{number}");
                LegacyOpeningFpsPresentation.Badge(header, "clubicon1", team, league, named: false);
                LegacyOpeningFpsPresentation.Label(header, "name").text = team.Name;
                var sideLabel = LegacyOpeningFpsPresentation.Label(header, "txt_team1Side");
                var score = LegacyOpeningFpsPresentation.Label(header, "txt_team1Score");
                bool defense = simulation.IsRoundDefense(side, openingRound);
                sideLabel.text = defense ? "反恐精英" : "恐怖分子";
                sideLabel.color = score.color = defense ? DefenseTint : AttackTint;
                score.text = (side == 0 ? frame.FirstScore : frame.SecondScore).ToString(CultureInfo.InvariantCulture);
                float available = openingRound || simulation.NextRoundResetsEconomy ? 800 :
                    frame.Players.Where(player => player.Side == side).Average(player => (float)(player.Money + player.EquipmentValue));
                float strength = team.Members.Take(5).Average(member => member.Draft.GetOverallRating(league.RatingMagnification));
                ShowValue(panel.Find("Eco"), number, available, 16000);
                ShowValue(panel.Find("Player"), number, strength, 100);
            }
            LegacyOpeningFpsPresentation.Label(scoreboard, "txt_roundTip").text =
                $"设置第 {(openingRound ? 1 : simulation.NextRound)} 回合的战术和经济";

            var options = simulation.GetRoundTactics(0, openingRound);
            var current = simulation.GetRoundTactic(0, openingRound);
            var copy = panel.Find("My_Tactic/Scroll View/Viewport/Content/Item_Tactic");
            var list = copy.parent;
            copy.gameObject.SetActive(false);
            tactics = new Button[options.Count];
            for (int i = 0; i < options.Count; i++)
            {
                int index = i;
                var row = UnityEngine.Object.Instantiate(copy, list, false);
                row.gameObject.SetActive(true);
                row.name = $"Tactic {options[i].Id}";
                LegacyOpeningFpsPresentation.Label(row, "Text").text = options[i].Name;
                ShowTacticRating(row, first, 0, options[i]);
                tactics[i] = row.GetComponent<Button>();
                tactics[i].onClick.AddListener(() => SelectTactic(index));
                if (options[i].Id == current.Id)
                    selected = i;
            }
            SelectTactic(selected);
            int initialTactic = selected;

            var opposing = panel.Find("AI_Tactic/Scroll View/Viewport/Content/Item_ChooseTactic");
            var predicted = simulation.GetRoundTactic(1, openingRound);
            opposing.gameObject.SetActive(true);
            ShowTacticRating(opposing.Find("Item_Tactic"), second, 1, predicted);
            opposing.Find("EcoChoose").gameObject.SetActive(false);
            LegacyOpeningFpsPresentation.Label(opposing, "Item_Tactic/Text").text = predicted.Name;
            LegacyOpeningFpsPresentation.Label(panel, "AI_Tactic/Title").text = openingRound ? "对手首局战术" : "对手下一局战术";

            void ShowTacticRating(Transform row, LegacyOpeningLeague.LeagueTeam team, int side, LegacyFpsTacticOption option)
            {
                var effect = row.Find("Effect");
                float? available = simulation.GetCurrentTacticPower(side, option.Id);
                effect.gameObject.SetActive(available.HasValue);
                if (available.HasValue)
                    LegacyOpeningFpsTacticControls.ShowEffect(effect, option.IsDefense,
                        league.FpsTacticPower(team, simulation.Battlefield.MapId, option.Id), available.Value);
            }

            var buys = panel.Find("BuyTendency_Setting");
            economy = new Button[BuyButtons.Length];
            for (int i = 0; i < economy.Length; i++)
            {
                var option = (LegacyFpsBuyMode)i;
                economy[i] = buys.Find(BuyButtons[i]).GetComponent<Button>();
                economy[i].onClick.AddListener(() => SelectEconomy(option));
            }
            BindCustomPurchase(buys.Find("Custom").GetComponent<Button>(), first);
            var comparison = panel.Find("Button_Yellow").GetComponent<Button>();
            comparison.gameObject.SetActive(true);
            LegacyOpeningFpsPresentation.Label(comparison.transform, "Text").text = "战术对比";
            comparison.onClick.AddListener(() =>
            {
                root.SetActive(false);
                LegacyOpeningFpsTacticComparison.Show(parent, league, first, second, simulation, () => root.SetActive(true));
            });
            var initialBuyMode = simulation.GetPendingRoundPlan(0, openingRound)?.BuyMode ?? LegacyFpsBuyMode.Auto;
            SelectEconomy(initialBuyMode);

            var confirm = panel.Find("Btn_Finish").GetComponent<Button>();
            confirm.onClick.AddListener(() =>
            {
                if (SubmitRoundPlan(options[selected].Id))
                    Close(true);
            });
            var cancel = panel.Find("Btn_Back").GetComponent<Button>();
            cancel.gameObject.SetActive(!openingRound);
            LegacyOpeningFpsPresentation.Label(cancel.transform, "Text").text = fromReview ? "返回" : "取消";
            cancel.onClick.AddListener(() =>
            {
                if (!fromReview || selected == initialTactic && buyMode == initialBuyMode && !customChanged ||
                    SubmitRoundPlan(options[selected].Id))
                    Close(false);
            });
        }

        private static void ShowValue(Transform group, int number, float amount, float limit)
        {
            group.Find($"team{number}").localScale = new Vector3(Mathf.Clamp01(amount / limit), 1, 1);
            LegacyOpeningFpsPresentation.Label(group, $"team{number}_value").text = amount.ToString("F0", CultureInfo.InvariantCulture);
        }

        private void SelectTactic(int index)
        {
            selected = index;
            for (int i = 0; i < tactics.Length; i++)
            {
                tactics[i].image.color = i == selected ? RowSelected : RowNormal;
                tactics[i].transform.Find("select").gameObject.SetActive(i == selected);
            }
        }

        private void SelectEconomy(LegacyFpsBuyMode option)
        {
            buyMode = option;
            for (int i = 0; i < economy.Length; i++)
                economy[i].interactable = i != (int)option;
            customPurchase.interactable = (openingRound ? simulation.CanSetOpeningRoundPlan : simulation.CanEditNextRoundEquipment) &&
                option != LegacyFpsBuyMode.Custom;
        }

        private void Close(bool confirmed)
        {
            root.SetActive(false);
            UnityEngine.Object.Destroy(root);
            closed(confirmed);
        }
    }
}
