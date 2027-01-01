using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using ESportsClub.Simulation;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using static ESportsClub.Club.LegacyTitleGameSettings;

namespace ESportsClub.Club
{
    internal sealed partial class LegacyOpeningFpsRoundTacticsView
    {
        private static readonly Color DefenseTint = new Color32(82, 125, 202, 255);
        private static readonly Color AttackTint = new Color32(214, 83, 71, 255);
        internal static readonly Color RowNormal = new Color32(79, 85, 113, 46);
        internal static readonly Color RowSelected = new Color32(63, 159, 171, 255);
        private static readonly string[] BuyButtons = { "Auto", "ECO", "HalfForceBuy", "ForceBuy", "FullBuy" };

        private readonly GameObject root;
        private readonly LegacyFpsMatchSimulation simulation;
        private readonly Button[] economy;
        private readonly Button[] tactics;
        private readonly IReadOnlyList<LegacyFpsTacticOption> options;
        private readonly Text preview;
        private readonly string phase;
        private readonly Action<bool> closed;
        private readonly bool openingRound;
        private LegacyFpsBuyMode buyMode;
        private readonly Button autoTactic, lastTactic;
        private readonly int lastTacticIndex = -1;
        private bool automatic;
        private int presetSourceRound;
        private int selected;
        private bool canQueueShop, queueEdited;
        private RectTransform buyHint;
        private BuyHover hoveredBuy;
        internal bool ShopQueued { get; private set; }

        internal void EnableShopQueue(bool queued)
        {
            canQueueShop = true;
            ShopQueued = queued;
            SelectEconomy(buyMode);
        }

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
            var shade = root.GetComponent<Image>();
            shade.color = new Color(shade.color.r, shade.color.g, shade.color.b, 1f);
            root.SetActive(true);
            root.transform.SetAsLastSibling();
            var panel = root.transform;
            var scoreboard = panel.Find("GameScoreBoard");
            var frame = simulation.Capture();
            phase = openingRound ? "" : EconomyResetLabel(simulation, frame.FirstOnDefense);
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
                sideLabel.text = LegacyOpeningFpsPresentation.SideName(defense);
                sideLabel.color = score.color = defense ? DefenseTint : AttackTint;
                score.text = (side == 0 ? frame.FirstScore : frame.SecondScore).ToString(CultureInfo.InvariantCulture);
                float available = openingRound || simulation.NextRoundResetsEconomy ? 800 :
                    frame.Players.Where(player => player.Side == side).Average(player => (float)(player.Money + player.EquipmentValue));
                float strength = team.Members.Take(5).Average(member => member.Draft.GetOverallRating(league.RatingMagnification));
                ShowValue(panel.Find("Eco"), number, available, 16000);
                ShowValue(panel.Find("Player"), number, strength, 100);
            }
            LegacyOpeningFpsPresentation.Label(scoreboard, "txt_roundTip").text =
                Localize($"设置第 {(openingRound ? 1 : simulation.NextRound)} 回合的战术和经济",
                    $"Round {(openingRound ? 1 : simulation.NextRound)} tactics and economy");
            LegacyOpeningFpsPresentation.Label(panel, "Eco").text = openingRound || simulation.NextRoundResetsEconomy
                ? Localize("每人起始资金", "Cash per player") : Localize("人均资金与装备", "Avg. cash + gear");
            if (openingRound)
            {
                LegacyOpeningFpsPresentation.Label(panel, "My_Tactic/Title").text = Localize("选择首局战术", "Opening tactics");
                LegacyOpeningFpsPresentation.Label(panel, "BuyTendency_Title").text = Localize("选择首局经济方案", "Opening buy plan");
            }

            options = simulation.GetRoundTactics(0, openingRound);
            var pending = simulation.GetPendingRoundPlan(0, openingRound);
            var automaticRoute = simulation.PreviewRoundTactic(0, openingRound, automatic: true);
            int automaticIndex = 0;
            int? initialTactic = pending?.TacticId;
            preview = UnityEngine.Object.Instantiate(LegacyOpeningFpsPresentation.Label(panel, "BuyTendency_Title"), panel, false);
            preview.name = "Plan Preview";
            preview.raycastTarget = false;
            preview.supportRichText = false;
            preview.alignment = TextAnchor.MiddleCenter;
            preview.resizeTextForBestFit = true;
            preview.resizeTextMinSize = 16;
            preview.resizeTextMaxSize = 24;
            preview.rectTransform.anchorMin = preview.rectTransform.anchorMax = new Vector2(.5f, 0);
            preview.rectTransform.pivot = new Vector2(.5f, .5f);
            preview.rectTransform.anchoredPosition = new Vector2(0, 155);
            preview.rectTransform.sizeDelta = new Vector2(1500, 90);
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
                var name = LegacyOpeningFpsPresentation.Label(row, "Text");
                name.text = options[i].Name;
                name.resizeTextForBestFit = true;
                name.resizeTextMinSize = 14;
                name.resizeTextMaxSize = 22;
                ShowTacticRating(row, first, 0, options[i]);
                tactics[i] = row.GetComponent<Button>();
                tactics[i].onClick.AddListener(() => SelectTactic(index, reveal: false));
                if (fromReview && options[i].Id == simulation.CurrentFirstTeamTacticId)
                    lastTacticIndex = i;
                if (options[i].Id == automaticRoute.Id)
                    automaticIndex = i;
                if (options[i].Id == initialTactic)
                    selected = i;
            }

            // Use the gap below the original comparison button, outside both scroll views.
            autoTactic = UnityEngine.Object.Instantiate(panel.Find("Btn_Back").GetComponent<Button>(), panel, false);
            autoTactic.name = "Auto Tactic";
            var rect = (RectTransform)autoTactic.transform;
            rect.anchorMin = rect.anchorMax = new Vector2(.5f, .5f);
            rect.anchoredPosition = new Vector2(0, 118);
            rect.sizeDelta = new Vector2(184, 54);
            autoTactic.gameObject.SetActive(true);
            if (openingRound || simulation.CanEditNextRoundEquipment)
            {
                var utility = UnityEngine.Object.Instantiate(autoTactic, panel, false);
                utility.name = "Plan utility";
                ((RectTransform)utility.transform).anchoredPosition = new Vector2(0, 41);
                LegacyOpeningFpsPresentation.FitCaption(LegacyOpeningFpsPresentation.Label(utility.transform, "Text"),
                    Localize("按战术备货", "Plan utility"), 21);
                utility.onClick.AddListener(() => OpenShop(first, planUtility: true));
            }
            if (fromReview && simulation.CanEditNextRoundEquipment)
            {
                // Select the route actually used, even if last round's choice was automatic.
                // Only the existing save/start actions commit it, along with the current draft.
                if (!simulation.CanReuseFirstTeamTactic(frame.LastRound, simulation.CurrentFirstTeamTacticId))
                    lastTacticIndex = -1;
                lastTactic = UnityEngine.Object.Instantiate(autoTactic, panel, false);
                lastTactic.name = "Reuse last tactic";
                ((RectTransform)lastTactic.transform).anchoredPosition = new Vector2(0, -36);
                if (lastTacticIndex >= 0)
                    lastTactic.onClick.AddListener(() => SelectTactic(lastTacticIndex));
                if (simulation.RoundReceipt(0) != null)
                {
                    var orders = UnityEngine.Object.Instantiate(autoTactic, panel, false);
                    orders.name = "Last round orders";
                    ((RectTransform)orders.transform).anchoredPosition = new Vector2(0, -113);
                    LegacyOpeningFpsPresentation.FitCaption(LegacyOpeningFpsPresentation.Label(orders.transform, "Text"),
                        Localize("上局采购", "Last round's orders"), 21);
                    orders.onClick.AddListener(() => OpenShop(first, reviewPrevious: true));
                }
            }
            autoTactic.onClick.AddListener(() => SelectTactic(automaticIndex, useAuto: true));
            SelectTactic(initialTactic.HasValue ? selected : automaticIndex, useAuto: !initialTactic.HasValue);

            var opponentTemplate = panel.Find("AI_Tactic/Scroll View/Viewport/Content/Item_ChooseTactic");
            var opponentTitle = LegacyOpeningFpsPresentation.Label(panel, "AI_Tactic/Title");
            opponentTitle.text = Localize("对手候选战术 · 点击对比", "Opponent tactics · Click to compare");
            opponentTitle.resizeTextForBestFit = true;
            opponentTitle.resizeTextMinSize = 16;
            opponentTitle.resizeTextMaxSize = 28;
            var predictedPurchase = simulation.GetPredictedPurchase(1, openingRound);
            // OrderTactic ranks the incoming side by remaining power. Preserve map order for ties.
            var ranked = simulation.GetRoundTactics(1, openingRound)
                .OrderByDescending(option => simulation.PlanningPower(1, option.Id, openingRound))
                .Take(3).ToArray();
            if (ranked.Length == 0 || !simulation.PlanningPower(1, ranked[0].Id, openingRound).HasValue)
                ranked = new[] { simulation.GetRoundTactic(1, openingRound) };
            // Clone before binding so each card has exactly one runtime button.
            var cards = new Transform[ranked.Length];
            cards[0] = opponentTemplate;
            for (int i = 1; i < cards.Length; i++)
            {
                cards[i] = UnityEngine.Object.Instantiate(opponentTemplate, opponentTemplate.parent, false);
                cards[i].name = $"Opponent {ranked[i].Id}";
            }
            for (int i = 0; i < cards.Length; i++)
            {
                var option = ranked[i];
                var card = cards[i];
                card.gameObject.SetActive(true);
                var item = card.Find("Item_Tactic");
                ShowTacticRating(item, second, 1, option);
                var label = LegacyOpeningFpsPresentation.Label(item, "Text");
                label.text = option.Name;
                label.resizeTextForBestFit = true;
                label.resizeTextMinSize = 13;
                label.resizeTextMaxSize = 20;
                var economyPreview = card.Find("EcoChoose");
                economyPreview.gameObject.SetActive(predictedPurchase.HasValue);
                if (predictedPurchase.HasValue)
                    LegacyOpeningFpsPresentation.Label(economyPreview, "Label").text = PurchaseLabel(predictedPurchase.Value);
                var inspect = card.gameObject.AddComponent<Button>();
                inspect.targetGraphic = item.GetComponent<Image>();
                inspect.onClick.AddListener(() => Compare(option.Id));
            }

            void ShowTacticRating(Transform row, LegacyOpeningLeague.LeagueTeam team, int side, LegacyFpsTacticOption option)
            {
                var effect = row.Find("Effect");
                float? available = simulation.PlanningPower(side, option.Id, openingRound);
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
                LegacyOpeningFpsPresentation.FitCaption(economy[i].GetComponentInChildren<Text>(true),
                    BuyPlanLabel(option), 22);
                economy[i].onClick.AddListener(() => SelectEconomy(option));
                BindBuyHint(economy[i], option);
            }
            BindCustomPurchase(buys.Find("Custom").GetComponent<Button>(), first);
            BindBuyHint(customPurchase, LegacyFpsBuyMode.Custom);
            var comparison = panel.Find("Button_Yellow").GetComponent<Button>();
            comparison.gameObject.SetActive(true);
            LegacyOpeningFpsPresentation.FitCaption(LegacyOpeningFpsPresentation.Label(comparison.transform, "Text"),
                Localize("战术对比", "Compare tactics"), 20);
            comparison.onClick.AddListener(() => Compare(null));
            void Compare(int? opponentId)
            {
                if (!root.activeSelf)
                    return;
                if (opponentId.HasValue)
                    for (int i = 0; i < cards.Length; i++)
                        cards[i].Find("Item_Tactic").GetComponent<Image>().color =
                            ranked[i].Id == opponentId ? RowSelected : RowNormal;
                root.SetActive(false);
                LegacyOpeningFpsTacticComparison.Show(parent, league, first, second, simulation, openingRound,
                    options, selected, automatic, index =>
                    {
                        root.SetActive(true);
                        if (index.HasValue)
                            SelectTactic(index.Value);
                    }, opponentId);
            }
            int? DraftTactic() => automatic ? null : options[selected].Id;
            var initialBuyMode = pending?.BuyMode ?? LegacyFpsBuyMode.Auto;
            SelectEconomy(initialBuyMode);

            bool Unchanged() => DraftTactic() == initialTactic && buyMode == initialBuyMode &&
                (buyMode != LegacyFpsBuyMode.Custom || pending?.Equipment != null && customDraft.Orders.SequenceEqual(pending.Equipment));

            bool SavePlan()
            {
                if (SubmitRoundPlan(DraftTactic()))
                    return true;
                preview.text = Localize("未能保存，请检查战术和清单。", "Plan not saved. Check your tactic and orders.");
                return false;
            }

            var confirm = panel.Find("Btn_Finish").GetComponent<Button>();
            confirm.GetComponentInChildren<Text>(true).text = openingRound ? Localize("开始首局", "Start round 1") :
                fromReview ? Localize("开始下一局", "Start next round") : Localize("安排下一局", "Set next round");
            confirm.onClick.AddListener(() =>
            {
                bool keepPlan = pending != null || queueEdited || ShopQueued;
                if ((keepPlan && Unchanged()) || SavePlan())
                    Close(true);
            });
            var cancel = panel.Find("Btn_Back").GetComponent<Button>();
            cancel.gameObject.SetActive(!openingRound);
            if (fromReview)
            {
                var discard = UnityEngine.Object.Instantiate(cancel, panel, false);
                discard.name = "Discard Changes";
                ((RectTransform)discard.transform).anchoredPosition += Vector2.left * 282f;
                LegacyOpeningFpsPresentation.Label(discard.transform, "Text").text = Localize("放弃修改", "Discard changes");
                discard.onClick.AddListener(() => Close(false));
            }
            LegacyOpeningFpsPresentation.Label(cancel.transform, "Text").text = fromReview
                ? Localize("保存并返回", "Save and return") : Localize("取消", "Cancel");
            cancel.onClick.AddListener(() =>
            {
                if (!fromReview || Unchanged() || SavePlan())
                {
                    reviewShop?.CopyFrom(shopSelection);
                    Close(false);
                }
            });
        }

        internal static string TacticLabel(string name, bool automatic) =>
            (automatic ? Localize("自动战术 · ", "Auto tactic · ") : Localize("指定战术 · ", "Manual tactic · ")) + name;

        internal static string BuyPlanLabel(LegacyFpsBuyMode mode) =>
            mode == LegacyFpsBuyMode.Auto ? Localize("自动采购", "Auto buy") : PurchaseLabel(mode);

        // The six UIFpsRoundTacticSetting labels had UIHintCustom, including the selected
        // (non-interactable) preset. Leave the click on the original Button.
        private sealed class BuyHover : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
        {
            internal LegacyOpeningFpsRoundTacticsView View;
            internal LegacyFpsBuyMode Mode;
            public void OnPointerEnter(PointerEventData data) => View.ShowBuyHint(this);
            public void OnPointerExit(PointerEventData data) => View.HideBuyHint(this);
            private void OnDisable() => View?.HideBuyHint(this);
        }

        private void BindBuyHint(Button button, LegacyFpsBuyMode mode)
        {
            var hover = button.gameObject.AddComponent<BuyHover>();
            hover.View = this;
            hover.Mode = mode;
        }

        private string BuyDescription(LegacyFpsBuyMode mode) => mode switch
        {
            LegacyFpsBuyMode.Auto => Localize("根据场上局势自动选择采购方案。", "Choose a buy plan based on the match situation."),
            // CSPlayerEconomic.GetCanUseMoney reserves next round's cash only for Eco.
            LegacyFpsBuyMode.Eco => Localize("为下局长枪留钱，只用余款补装备。", "Save for a full buy next round. Spend only the surplus."),
            LegacyFpsBuyMode.HalfForceBuy => Localize("酌情购买手枪、半甲和投掷物。", "Consider pistols, Kevlar vests and grenades."),
            LegacyFpsBuyMode.ForceBuy => Localize("尽量起枪，余款再买半甲和道具。", "Prioritize guns, then spend any cash left on armor and utility."),
            LegacyFpsBuyMode.FullBuy => Localize("尽量买齐主武器、全甲和道具。", "Aim for a primary weapon, full armor and utility."),
            _ when canQueueShop => ShopQueued
                ? Localize("取消本局结束后自动打开采购的预约。", "Cancel the scheduled shop visit.")
                : Localize("若有下一局，本局结束后自动打开采购。", "Open the shop after this round if play continues."),
            _ when !customPurchase.interactable => Localize("本回合结束后可自定义清单。", "Custom orders open at the end of this round."),
            _ when customDraft != null => Localize("打开已有清单，调整每名选手的装备。", "Reopen the orders to change each player's gear."),
            _ => Localize("为每名选手选购和分配枪械、装备。", "Choose and assign weapons and gear for each player.")
        };

        private void ShowBuyHint(BuyHover source)
        {
            if (!buyHint)
            {
                buyHint = (RectTransform)LegacyOpeningCareerMenu.Instantiate("UI/Club/SponsorMail/UIHint",
                    root.transform, "FPS Buy Hint", preview.font).transform;
                // UIHint normally stretches over the whole canvas and moves a fixed-size child.
                // Here the positioned root and the painted background must have the same bounds.
                buyHint.anchorMin = buyHint.anchorMax = new Vector2(.5f, .5f);
                buyHint.sizeDelta = new Vector2(476, 86);
                var background = (RectTransform)buyHint.Find("content");
                background.anchorMin = Vector2.zero;
                background.anchorMax = Vector2.one;
                background.offsetMin = background.offsetMax = Vector2.zero;
            }
            hoveredBuy = source;
            LegacyOpeningFpsPresentation.FitCaption(LegacyOpeningFpsPresentation.Label(buyHint, "content/content"),
                BuyDescription(source.Mode), 22);
            var button = (RectTransform)source.transform;
            var panel = (RectTransform)root.transform;
            Vector2 center = panel.InverseTransformPoint(button.TransformPoint(button.rect.center));
            float margin = buyHint.rect.width * .5f + 12;
            center.x = Mathf.Clamp(center.x, panel.rect.xMin + margin, panel.rect.xMax - margin);
            center.y += button.rect.height * .5f + 54 + buyHint.rect.height * .5f;
            buyHint.localPosition = center;
            buyHint.SetAsLastSibling();
            buyHint.gameObject.SetActive(true);
        }

        private void HideBuyHint(BuyHover source = null)
        {
            if (source && source != hoveredBuy)
                return;
            hoveredBuy = null;
            if (buyHint)
                buyHint.gameObject.SetActive(false);
        }

        internal static string CustomPlanCost(LegacyFpsEquipmentDraft draft)
        {
            int spend = draft.Wallets.Select((wallet, slot) => draft.StartingMoney(slot) - wallet.Money).Sum();
            string total = Localize($"全队预计花费 ${spend}", $"Planned team spend ${spend}");
            int unused = draft.UnassignedSpend;
            return unused > 0 ? total + Localize($"（含未分配 ${unused}）", $" (includes ${unused} unassigned)") : total;
        }

        internal static string EconomyResetLabel(LegacyFpsMatchSimulation match, bool wasOnDefense)
        {
            if (!match.NextRoundResetsEconomy)
                return "";
            return wasOnDefense != match.IsNextRoundDefense(0)
                ? Localize("换边 · 每人 $800", "Side switch · $800 each")
                : Localize("加时 · 每人 $800", "Overtime · $800 each");
        }

        internal static string PurchaseLabel(LegacyFpsBuyMode mode) => mode switch
        {
            LegacyFpsBuyMode.Eco => Localize("经济局", "Eco"),
            LegacyFpsBuyMode.HalfForceBuy => Localize("半强起", "Half buy"),
            LegacyFpsBuyMode.ForceBuy => Localize("钢枪局", "Force buy"),
            LegacyFpsBuyMode.FullBuy => Localize("长枪局", "Full buy"),
            LegacyFpsBuyMode.Custom => Localize("自定义", "Custom"),
            _ => Localize("手枪局", "Pistol round")
        };

        private static void ShowValue(Transform group, int number, float amount, float limit)
        {
            var bar = (RectTransform)group.Find($"team{number}");
            bar.localScale = new Vector3(Mathf.Clamp01(amount / limit), 1, 1);
            var value = LegacyOpeningFpsPresentation.Label(group, $"team{number}_value");
            value.text = amount.ToString("F0", CultureInfo.InvariantCulture);
            // A short bar cannot back the whole number. Keep its true scale and move the value outside.
            float length = bar.rect.width * bar.localScale.x;
            if (length < value.preferredWidth + 14)
            {
                value.color = Color.white;
                value.rectTransform.anchoredPosition += new Vector2((number == 1 ? -1 : 1) * (length + 6), 0);
            }
        }

        private void SelectTactic(int index, bool useAuto = false, bool reveal = true)
        {
            selected = index;
            automatic = useAuto;
            autoTactic.interactable = !automatic;
            if (lastTactic != null)
            {
                bool reused = !automatic && selected == lastTacticIndex;
                lastTactic.interactable = lastTacticIndex >= 0 && !reused;
                string caption = lastTacticIndex < 0 ? Localize("上局战术不可用", "Last tactic unavailable") :
                    reused ? Localize("已沿用上局", "Last tactic selected") : Localize("沿用上局战术", "Reuse last tactic");
                LegacyOpeningFpsPresentation.FitCaption(LegacyOpeningFpsPresentation.Label(lastTactic.transform, "Text"),
                    caption, 21);
            }
            LegacyOpeningFpsPresentation.FitCaption(LegacyOpeningFpsPresentation.Label(autoTactic.transform, "Text"),
                automatic ? Localize("已自动选战术", "Auto tactic on") : Localize("自动选战术", "Use auto tactic"), 21);
            for (int i = 0; i < tactics.Length; i++)
            {
                tactics[i].image.color = i == selected ? RowSelected : RowNormal;
                tactics[i].transform.Find("select").gameObject.SetActive(i == selected);
            }
            // The list may be taller than its viewport. Reveal a restored or reused row.
            if (reveal && options.Count > 1 && tactics[selected].GetComponentInParent<ScrollRect>() is { } scroll)
            {
                LayoutRebuilder.ForceRebuildLayoutImmediate(scroll.content);
                if (scroll.content.rect.height > scroll.viewport.rect.height)
                {
                    scroll.StopMovement();
                    scroll.verticalNormalizedPosition = 1f - (float)selected / (options.Count - 1);
                }
            }
            RefreshPreview();
        }

        internal void PreviewOpeningTactic(int tacticId)
        {
            if (!openingRound || !simulation.CanSetOpeningRoundPlan)
                return;
            for (int i = 0; i < options.Count; i++)
                if (options[i].Id == tacticId)
                {
                    SelectTactic(i);
                    return;
                }
        }

        internal void PreviewPreset(int round, LegacyFpsBuyMode mode)
        {
            if (mode != LegacyFpsBuyMode.Custom)
                SelectEconomy(mode, round);
        }

        private void SelectEconomy(LegacyFpsBuyMode option, int sourceRound = 0)
        {
            HideBuyHint();
            presetSourceRound = sourceRound;
            buyMode = option;
            for (int i = 0; i < economy.Length; i++)
                economy[i].interactable = i != (int)option;
            customPurchase.interactable = canQueueShop || (openingRound ? simulation.CanSetOpeningRoundPlan : simulation.CanEditNextRoundEquipment);
            var caption = LegacyOpeningFpsPresentation.Label(customPurchase.transform, "Label");
            if (canQueueShop)
            {
                caption.resizeTextForBestFit = true;
                caption.resizeTextMinSize = 13;
                caption.resizeTextMaxSize = Math.Max(16, caption.fontSize);
                caption.text = ShopQueued ? Localize("取消预约", "Unqueue") : Localize("预约采购", "Queue buy");
                RefreshPreview();
                return;
            }
            LegacyOpeningFpsPresentation.FitCaption(caption, option == LegacyFpsBuyMode.Custom
                ? Localize("编辑清单", "Edit plan") : customDraft != null
                    ? Localize("取回清单", "Reopen orders") : Localize("自定义", "Custom"), 22);
            RefreshPreview();
        }

        private void RefreshPreview()
        {
            string name = LegacyOpeningFpsPresentation.Label(tactics[selected].transform, "Text").text;
            string buy = BuyPlanLabel(buyMode);
            if (buyMode == LegacyFpsBuyMode.Custom)
            {
                buy += $" · {CustomPlanCost(customDraft)}";
                var plan = new LegacyFpsUtilityPlan(SelectedRoute, customDraft);
                if (plan.Required > 0)
                {
                    string count = $"{plan.Required - plan.Missing}/{plan.Required}";
                    buy += Localize($" · 战术投掷物 {count}", $" · Utility {count}");
                    if (plan.Limited)
                        buy += Localize("（受携带上限限制）", " (carry limit)");
                }
            }
            else if (buyMode == LegacyFpsBuyMode.Auto && simulation.PreviewAutomaticPurchase(0, openingRound) is { } preset)
                buy += $" ({PurchaseLabel(preset)})";
            string side = LegacyOpeningFpsPresentation.SideName(simulation.IsRoundDefense(0, openingRound));
            preview.text = $"{side} · {TacticLabel(name, automatic)} · {buy}";
            if (presetSourceRound > 0)
                preview.text += Localize($" · 沿用第 {presetSourceRound} 回合采购预设", $" · Buy preset from round {presetSourceRound}");
            if (phase.Length > 0)
                preview.text += $"\n{phase}";
            if (buyMode != LegacyFpsBuyMode.Custom &&
                simulation.GetPendingRoundPlan(0, openingRound)?.BuyMode == LegacyFpsBuyMode.Custom)
                preview.text += Localize("\n保存后将替换自定义清单。", "\nSaving will replace the custom orders.");
            if (canQueueShop)
                preview.text += ShopQueued
                    ? Localize("\n确认后，若有下一回合，结算时自动打开采购。", "\nConfirm to open the shop after this round if play continues.")
                    : Localize("\n可预约在本回合结算后采购。", "\nQueue a buy to open the shop after this round.");
            else if (!openingRound && !simulation.CanEditNextRoundEquipment)
                preview.text += Localize("\n本回合结束后可自定义清单", "\nCustom orders open at the end of this round");
        }

        private void Close(bool confirmed)
        {
            root.SetActive(false);
            UnityEngine.Object.Destroy(root);
            closed(confirmed);
        }
    }
}
