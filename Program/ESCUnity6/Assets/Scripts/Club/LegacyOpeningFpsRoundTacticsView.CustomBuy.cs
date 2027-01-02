using System;
using System.Collections;
using System.Collections.Generic;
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
        private Button customPurchase;
        private LegacyFpsEquipmentDraft customDraft;
        // CSUIBuyWeapon keeps the current buyer and filters until the next ShowTacticSetting.
        private readonly LegacyOpeningFpsBuyWeaponView.ShopSelection shopSelection = new();
        private LegacyOpeningFpsBuyWeaponView.ShopSelection reviewShop;

        internal void RestoreReviewShop(LegacyOpeningLeague.LeagueTeam team,
            LegacyOpeningFpsBuyWeaponView.ShopSelection saved, bool fromSettings)
        {
            reviewShop = saved;
            if (buyMode != LegacyFpsBuyMode.Custom)
                return;
            shopSelection.CopyFrom(saved);
            // ShowTacticSetting(true) reopens a saved custom buy. History and queued
            // purchases choose their own destination after opening the tactics panel.
            if (fromSettings)
                OpenShop(team);
        }

        private void BindCustomPurchase(Button entry, LegacyOpeningLeague.LeagueTeam team)
        {
            customPurchase = entry;
            entry.gameObject.SetActive(true);
            entry.onClick.AddListener(() =>
            {
                if (canQueueShop)
                {
                    queueEdited = true;
                    ShopQueued = !ShopQueued;
                    SelectEconomy(buyMode);
                    return;
                }
                OpenShop(team);
            });
            if (simulation.GetPendingRoundPlan(0, openingRound)?.BuyMode == LegacyFpsBuyMode.Custom)
                customDraft = CreateEquipmentDraft();
        }

        private LegacyFpsBattlefield.Tactic SelectedRoute =>
            simulation.Battlefield.GetTactic(options[selected].IsDefense, options[selected].Id);

        internal void OpenShop(LegacyOpeningLeague.LeagueTeam team, int owner = -1, int itemId = 0, bool planUtility = false,
            (LegacyFpsRoundResult Round, int Slot)? previousUtility = null, bool reviewPrevious = false)
        {
            // A queued visit is not a decision to replace the current buy preset.
            // Start from the local orders, which can differ from the saved round plan.
            var editing = CreateEquipmentDraft();
            if (editing == null || customDraft != null && !editing.TryReplace(customDraft.Orders))
            {
                preview.text = Localize("无法打开采购，原安排未变。", "Cannot open the shop. Your plan is unchanged.");
                return;
            }
            var item = LegacyFpsEquipmentDraft.Item(itemId);
            bool restock = item?.category == "Grenade";
            int selected = owner < 0 || restock ? -1 : editing.Orders.FindIndex(order =>
                !order.purchase && order.from == owner && order.itemId == itemId);
            if (owner >= 0 && !restock && selected < 0)
            {
                preview.text = Localize("下局库存中没有这把枪，原安排未变。", "Gun unavailable next round. Your plan is unchanged.");
                return;
            }
            root.SetActive(false);
            var shop = new LegacyOpeningFpsBuyWeaponView(root.transform.parent, team, editing,
                openingRound || simulation.NextRoundResetsEconomy, accepted =>
                {
                    if (accepted)
                    {
                        customDraft = editing;
                        SelectEconomy(LegacyFpsBuyMode.Custom);
                    }
                    root.SetActive(true);
                }, simulation.RoundReceipt(0), SelectedRoute, planUtility, previousUtility,
                owner < 0 && !planUtility && !previousUtility.HasValue && !reviewPrevious ? shopSelection : null);
            if (reviewPrevious)
                shop.ReviewPrevious(returnToTactics: true);
            else if (restock && owner >= 0)
                shop.OfferRestock(owner, item);
            else if (selected >= 0)
                shop.SelectCarriedGun(selected);
        }

        private LegacyFpsEquipmentDraft CreateEquipmentDraft() => openingRound
            ? simulation.CreateOpeningEquipmentDraft(0) : simulation.CreateNextRoundEquipmentDraft(0);

        private bool SubmitRoundPlan(int? tactic) =>
            openingRound
                ? simulation.TrySetOpeningRoundPlan(0, tactic, buyMode, buyMode == LegacyFpsBuyMode.Custom ? customDraft?.Orders : null)
                : simulation.TrySetNextRoundPlan(0, tactic, buyMode, buyMode == LegacyFpsBuyMode.Custom ? customDraft?.Orders : null);
    }

    internal sealed class LegacyOpeningFpsBuyWeaponView
    {
        internal sealed class ShopSelection
        {
            internal int Buyer = -1;
            internal int StoreCategory, InventoryCategory;
            internal bool StoreOpen, UtilityOpen;
            internal Vector2 StoreOffset, InventoryOffset;

            internal void CopyFrom(ShopSelection source)
            {
                Buyer = source.Buyer;
                StoreCategory = source.StoreCategory;
                InventoryCategory = source.InventoryCategory;
                StoreOpen = source.StoreOpen;
                UtilityOpen = source.UtilityOpen;
                StoreOffset = source.StoreOffset;
                InventoryOffset = source.InventoryOffset;
            }
        }

        private readonly ShopSelection selection;
        private static readonly string[] StoreCategories = { "Sniper", "Rifle", "SMG", "Pistol", "ShotGun", "LMG", "Item", "Grenade" };
        // CSUIBuyWeapon enumerates CSWeapon.GetAllWeaponData, not numeric weapon IDs.
        // Keep this display order out of simulation and inventory serialization.
        private static readonly int[] StoreOrder =
        {
            103, 102, 101, 104, 202, 206, 204, 203, 201, 205,
            303, 304, 306, 305, 301, 302, 402, 407, 401, 408, 409, 404, 406, 410, 405, 403,
            504, 502, 501, 503, 602, 601, 1003, 1001, 1002, 10002, 10003, 10001
        };

        private static int StorePosition(LegacyFpsEquipmentItem item)
        {
            int index = Array.IndexOf(StoreOrder, item.id);
            return index >= 0 ? index : StoreOrder.Length;
        }

        private readonly string[] storeLabels = English
            ? new[] { "Snipers", "Rifles", "SMGs", "Pistols", "Shotguns", "Machine guns", "Gear", "Utility" }
            : new[] { "狙击枪", "步枪", "冲锋枪", "手枪", "霰弹枪", "机枪", "装备", "投掷物" };
        private static readonly (string Path, int Slot, int Index)[] EquipmentPaths =
        {
            ("Primary/Weapon", 0, 0), ("Other/Secondary/Weapon", 1, 0),
            ("Other/Grenade/DefuseKit", LegacyFpsEquipmentDraft.Kit, 0),
            ("Other/Grenade/Flashbang1", LegacyFpsEquipmentDraft.Flash, 0),
            ("Other/Grenade/Flashbang2", LegacyFpsEquipmentDraft.Flash, 1),
            ("Other/Grenade/HighExplosiveGrenade", LegacyFpsEquipmentDraft.Grenade, 0),
            ("Other/Grenade/Smoke", LegacyFpsEquipmentDraft.Smoke, 0)
        };

        private static Dictionary<string, Sprite> sprites;
        private readonly GameObject root;
        private readonly RectTransform panel;
        private readonly Transform store, inventory;
        private readonly Font font;
        private readonly Action<bool> closed;
        private readonly LegacyFpsEquipmentOrder[] initialOrders;
        private readonly Text reviewLabel, confirmLabel, title;
        private RectTransform ordersPanel;
        private Text orderHeading;
        private readonly Button[] orderPlayers = new Button[5];
        private readonly RectTransform dragGhost;
        private (int Pointer, PointerEventData.InputButton Button)? dragOwner;
        private readonly RectTransform[] players = new RectTransform[5];
        private readonly string[] names, fullNames;
        private readonly LegacyFpsEquipmentDraft draft;
        private readonly List<GameObject> rows = new();
        private int buyer;
        private readonly Button storeTab, inventoryTab, utilityTab, swapGuns;
        private readonly LegacyFpsBattlefield.Tactic route;
        private readonly (LegacyFpsRoundResult Round, int Slot)? previousUtility;
        private bool UnchangedLoadout => previousUtility.HasValue && initialOrders.SequenceEqual(draft.Orders);
        private readonly Text utilityHint, utilityPolicy;
        private readonly Button fillUtility;
        private readonly Button[] storeTabs = new Button[StoreCategories.Length], inventoryTabs = new Button[3];
        private readonly bool pistolRound;
        private int storeCategory, inventoryCategory;
        private bool storeOpen, utilityOpen;

        private readonly LegacyFpsPurchaseReceipt previousBuy;
        private (int Owner, int Item)? focusedGun;

        private static bool SmallDisplay => Screen.width < 1152 || Screen.height < 648;

        // At 640 x 480 the width-scaled HUD leaves over a quarter of the screen empty.
        // Scale the original panel as one unit to preserve the drag targets, toggles and scroll masks.
        private static void FitEquipmentWindow(RectTransform root, RectTransform panel, float maxZoom)
        {
            var available = root.rect.size;
            if (available.x <= 0 || available.y <= 0)
                return;
            float fit = Mathf.Min(available.x / panel.rect.width, available.y / panel.rect.height);
            float zoom = SmallDisplay ? Mathf.Lerp(maxZoom, 1f,
                Mathf.InverseLerp(640, 1152, Mathf.Min(Screen.width, Screen.height * (16f / 9f)))) : 1f;
            panel.localScale = Vector3.one * Mathf.Min(zoom, SmallDisplay ? fit * .97f : fit);
        }

        // In the editor a missing native component can be a Unity null placeholder.
        // TryGetComponent also keeps the same controls when reopening the order sheet.
        private static T GetOrAdd<T>(GameObject target) where T : Component =>
            target.TryGetComponent<T>(out var existing) ? existing : target.AddComponent<T>();

        private static RectTransform PreparePanel(GameObject root)
        {
            root.SetActive(true);
            root.transform.SetAsLastSibling();
            var backdrop = GetOrAdd<Image>(root);
            backdrop.color = new Color(0, 0, 0, .65f);
            var panel = (RectTransform)root.transform.Find("Panel");
            // The switcher and confirm button use centre anchors, but the two lists use top-left.
            // Keep their authored 1920 x 1080 offsets together on taller canvases.
            panel.anchorMin = panel.anchorMax = new Vector2(.5f, .5f);
            panel.sizeDelta = new Vector2(1435, 880);
            panel.anchoredPosition = Vector2.zero;
            FitEquipmentWindow((RectTransform)root.transform, panel, 1.32f);
            if (SmallDisplay)
            {
                foreach (var label in panel.GetComponentsInChildren<Text>(true))
                {
                    if (label.fontSize >= 24) continue;
                    label.resizeTextForBestFit = true;
                    label.resizeTextMinSize = Mathf.Min(14, label.fontSize);
                    label.fontSize = label.resizeTextMaxSize = 24;
                }
            }
            return panel;
        }

        // Keep both ends of a long nickname so teammates with a clan prefix can be distinguished.
        private static string[] PurchaseNames(string[] roster)
        {
            string Short(string name, int slot)
            {
                if (string.IsNullOrWhiteSpace(name))
                    return $"#{slot + 1}";
                if (name.Length <= 12 && name.Sum(c => c <= 0xff ? 1 : 2) <= 14)
                    return name;
                var parts = new System.Globalization.StringInfo(name);
                int count = parts.LengthInTextElements;
                if (count < 6) return name;
                int take = Math.Min(count - 3, name.Take(5).All(c => c <= 0xff) ? 5 : 3);
                return parts.SubstringByTextElements(0, take) + "…" + parts.SubstringByTextElements(count - 2);
            }

            var labels = roster.Select(Short).ToArray();
            foreach (var group in Enumerable.Range(0, labels.Length).GroupBy(i => labels[i]).Where(g => g.Count() > 1))
                foreach (int slot in group)
                    labels[slot] = $"{labels[slot]} #{slot + 1}";
            return labels;
        }

        private static void BindPlayerName(Transform card, int slot, string full, string shown, Text heading)
        {
            var label = LegacyOpeningFpsPresentation.Label(card, "name/nickName");
            label.supportRichText = false;
            label.resizeTextForBestFit = true;
            label.resizeTextMinSize = 12;
            label.resizeTextMaxSize = 22;
            label.text = shown;
            if (string.IsNullOrWhiteSpace(full) || shown.Contains(full))
                return;

            var hover = GetOrAdd<EventTrigger>(card.gameObject);
            var enter = new EventTrigger.Entry { eventID = EventTriggerType.PointerEnter };
            var exit = new EventTrigger.Entry { eventID = EventTriggerType.PointerExit };
            string previous = null;
            string complete = $"{slot + 1} · {full}";
            enter.callback.AddListener(_ =>
            {
                previous = heading.text;
                heading.text = complete;
            });
            exit.callback.AddListener(_ =>
            {
                if (previous != null && heading.text == complete)
                    heading.text = previous;
                previous = null;
            });
            hover.triggers.Add(enter);
            hover.triggers.Add(exit);
        }

        internal LegacyOpeningFpsBuyWeaponView(Transform parent, LegacyOpeningLeague.LeagueTeam team,
            LegacyFpsEquipmentDraft draft, bool pistolRound, Action<bool> closed, LegacyFpsPurchaseReceipt previousBuy,
            LegacyFpsBattlefield.Tactic route, bool planUtility, (LegacyFpsRoundResult Round, int Slot)? previousUtility,
            ShopSelection selection = null)
        {
            this.route = route;
            this.previousUtility = previousUtility;
            this.selection = selection;
            buyer = previousUtility?.Slot ?? 0;
            storeOpen = utilityOpen = planUtility || previousUtility.HasValue;
            this.previousBuy = previousBuy;
            this.pistolRound = pistolRound;
            this.draft = draft;
            this.closed = closed;
            initialOrders = draft.Orders.ToArray();
            fullNames = team.Members.Take(5).Select(member => member.Draft.PlayerIdentity)
                .Select(id => string.IsNullOrWhiteSpace(id.Nickname) ? id.Name : id.Nickname).ToArray();
            names = PurchaseNames(fullNames);
            root = LegacyOpeningFpsPresentation.Load("fps_buy_weapon", parent);
            root.name = "FPS Custom Equipment";
            panel = PreparePanel(root);
            title = LegacyOpeningFpsPresentation.Label(panel, "Text");
            title.supportRichText = false;
            title.resizeTextForBestFit = true;
            title.resizeTextMinSize = 15;
            title.resizeTextMaxSize = 26;
            font = title.font;
            var review = OrderButton(panel, "Review orders", "", 1, 1, 1, 1, () => ShowOrders());
            var reviewRect = (RectTransform)review.transform;
            reviewRect.sizeDelta = new Vector2(410, 38);
            reviewRect.anchoredPosition = new Vector2(-380, -34);
            reviewLabel = LegacyOpeningFpsPresentation.Label(reviewRect, "Text");
            dragGhost = (RectTransform)panel.Find("TempItem");
            foreach (var graphic in dragGhost.GetComponentsInChildren<Graphic>(includeInactive: true))
                graphic.raycastTarget = false;
            dragGhost.gameObject.SetActive(false);
            dragGhost.SetAsLastSibling();
            store = panel.Find("Store");
            inventory = panel.Find("Weapons");
            ConnectScroll(store);
            ConnectScroll(inventory);
            OrderButton(panel, "Back to tactics", Localize("返回战术", "Back to tactics"),
                .025f, .013f, .195f, .056f, RequestBack);
            swapGuns = OrderButton(panel, "Swap guns", "", .21f, .013f, .40f, .056f, () =>
            {
                int index = draft.AssignedGun(buyer, inventoryCategory);
                if (index >= 0)
                    ShowOrders(selected: index, swapping: true);
            });
            Bind(panel, "BtnReset", Localize("重置", "Reset"), RequestReset);
            confirmLabel = Bind(panel, "BtnConfirm", "", () =>
            {
                if (UnchangedLoadout)
                    CloseShop(false);
                else if (draft.UnassignedSpend > 0)
                    ShowOrders();
                else
                    ConfirmDraft();
            }).GetComponentInChildren<Text>(true);
            storeTab = Bind(panel, "Switcher/BtnStore", Localize("武器商店", "Store"), () => SwitchTab(true));
            inventoryTab = Bind(panel, "Switcher/BtnWeapon", Localize("武器库存", "Inventory"), () => SwitchTab(false));
            utilityTab = UnityEngine.Object.Instantiate(storeTab, storeTab.transform.parent, false);
            utilityTab.name = "Tactic utility";
            ((RectTransform)utilityTab.transform).anchoredPosition += Vector2.right * 182;
            utilityTab.onClick = new Button.ButtonClickedEvent();
            utilityTab.onClick.AddListener(() => SwitchTab(true, true));
            LegacyOpeningFpsPresentation.FitCaption(utilityTab.GetComponentInChildren<Text>(true),
                previousUtility.HasValue ? Localize("往局投掷物", "Past loadout") : Localize("战术投掷物", "Planned utility"), 21);
            utilityPolicy = LegacyOpeningScheduleView.Label("Custom orders only", panel, font,
                Localize("采用清单后只执行自定义采购。需要枪械或护甲，请在商店一并选购。",
                    "Custom orders replace preset buys. Add any guns or armor you need in the store."),
                21, new Vector2(.21f, .013f), new Vector2(.85f, .056f));
            utilityHint = LegacyOpeningScheduleView.Label("Utility instructions", store, font, "", 21,
                new Vector2(.015f, .81f), new Vector2(.765f, .905f), TextAnchor.MiddleLeft);
            fillUtility = OrderButton(store, "Fill utility", "", .78f, .81f, .985f, .905f, ConfirmUtility);
            for (int slot = 0; slot < players.Length; slot++)
            {
                int index = slot;
                players[slot] = (RectTransform)panel.Find($"Player/Player{slot + 1}");
                BindPlayerName(players[slot], slot, fullNames[slot], names[slot], title);
                var button = GetOrAdd<Button>(players[slot].gameObject);
                button.onClick.AddListener(() => SelectBuyer(index));
            }
            for (int i = 0; i < StoreCategories.Length; i++)
            {
                int index = i;
                storeTabs[i] = Bind(store, i == 0 ? "Group/Toggle" : $"Group/Toggle ({i})", storeLabels[i],
                    () => SelectCategory(index));
            }
            inventoryTabs[0] = Bind(inventory, "Toggles/TogglePrimary", Localize("主武器", "Primary"), () => SelectCategory(0));
            inventoryTabs[1] = Bind(inventory, "Toggles/ToggleSecondary", Localize("副武器", "Secondary"), () => SelectCategory(1));
            inventoryTabs[2] = Bind(inventory, "Toggles/ToggleItem", Localize("投掷物与工具", "Grenades & kit"), () => SelectCategory(2));
            if (previousBuy != null)
                OrderButton(panel, "Previous purchases", Localize("上局采购", "Last round's orders"),
                    .778f, .587f, .973f, .631f, ReviewPrevious);
            if (selection is { Buyer: >= 0 })
            {
                buyer = selection.Buyer;
                storeOpen = selection.StoreOpen;
                utilityOpen = selection.UtilityOpen;
                storeCategory = selection.StoreCategory;
                inventoryCategory = selection.InventoryCategory;
                // PrepareRows clamps each offset when the corresponding tab is rendered.
                ScrollContent(store).anchoredPosition = selection.StoreOffset;
                ScrollContent(inventory).anchoredPosition = selection.InventoryOffset;
                Refresh();
            }
            else
                ResetCategories();
        }

        private static RectTransform ScrollContent(Transform group) =>
            group.Find("Scroll View").GetComponent<ScrollRect>().content;

        private void SwitchTab(bool showStore, bool utility = false)
        {
            if (utilityOpen != utility)
                ScrollToTop(store);
            storeOpen = showStore;
            utilityOpen = utility;
            Refresh();
        }

        private void ReviewPrevious() => ReviewPrevious(returnToTactics: false);

        internal void ReviewPrevious(bool returnToTactics)
        {
            ShowReceipt(root.transform, previousBuy, fullNames, -1, draft, message =>
            {
                if (message == null)
                {
                    if (returnToTactics)
                        CloseShop(false);
                    return;
                }
                Refresh();
                ShowOrders(0, -1, message);
            });
        }

        // CSUIBuyWeapon.ResetContent keeps the current panel on reset and restores both filters.
        private void ResetCategories()
        {
            storeCategory = pistolRound ? 3 : 1;
            inventoryCategory = pistolRound ? 1 : 0;
            ScrollToTop(store);
            ScrollToTop(inventory);
            Refresh();
        }

        private static void ConnectScroll(Transform group)
        {
            var scroll = group.Find("Scroll View").GetComponent<ScrollRect>();
            var bar = scroll.transform.Find("Scrollbar Vertical").GetComponent<Scrollbar>();
            // Use the gutter to the right of the five original item cards.
            var rect = (RectTransform)bar.transform;
            rect.sizeDelta = new Vector2(20, 0);
            rect.anchoredPosition = new Vector2(22, 0);
            scroll.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHide;
            scroll.verticalScrollbar = bar;
        }

        private static void ScrollToTop(Transform panel)
        {
            var scroll = panel.Find("Scroll View").GetComponent<ScrollRect>();
            scroll.StopMovement();
            scroll.verticalNormalizedPosition = 1;
        }

        private void SelectCategory(int category)
        {
            if (storeOpen)
                storeCategory = category;
            else
                inventoryCategory = category;
            ScrollToTop(storeOpen ? store : inventory);
            Refresh();
        }

        private Button OrderButton(Transform parent, string key, string caption, float left, float bottom,
            float right, float top, Action clicked)
        {
            return PanelButton(panel, parent, key, caption, left, bottom, right, top, clicked);
        }

        private static Button PanelButton(Transform panel, Transform parent, string key, string caption,
            float left, float bottom, float right, float top, Action clicked)
        {
            var template = panel.Find(key == "Accept" ? "BtnConfirm" : "BtnReset").GetComponent<Button>();
            var button = UnityEngine.Object.Instantiate(template, parent, false);
            button.name = key;
            // The receipt reuses BtnReset as the selected team filter. Its clones
            // must not inherit that filter's disabled state.
            button.interactable = true;
            button.gameObject.SetActive(true);
            button.onClick = new Button.ButtonClickedEvent();
            button.onClick.AddListener(clicked.Invoke);
            var rect = (RectTransform)button.transform;
            rect.anchorMin = new Vector2(left, bottom);
            rect.anchorMax = new Vector2(right, top);
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            var text = LegacyOpeningFpsPresentation.Label(rect, "Text");
            text.rectTransform.anchorMin = new Vector2(.025f, .04f);
            text.rectTransform.anchorMax = new Vector2(.975f, .96f);
            text.rectTransform.offsetMin = text.rectTransform.offsetMax = Vector2.zero;
            text.resizeTextForBestFit = true;
            text.resizeTextMinSize = 12;
            text.resizeTextMaxSize = 22;
            text.supportRichText = false;
            text.raycastTarget = false;
            text.text = caption;
            return button;
        }

        private void CloseOrders()
        {
            if (ordersPanel == null)
                return;
            var controls = panel.GetComponent<CanvasGroup>();
            controls.blocksRaycasts = controls.interactable = true;
            ordersPanel.gameObject.SetActive(false);
            ordersPanel.name = "Closed orders";
            UnityEngine.Object.Destroy(ordersPanel.gameObject);
            ordersPanel = null;
        }

        private RectTransform PrepareOrders()
        {
            if (ordersPanel == null)
            {
                // Keep the shop's scroll positions and filters underneath this sheet. Copy
                // the authored cards, not the live drag targets and their pending callbacks.
                var controls = GetOrAdd<CanvasGroup>(panel.gameObject);
                controls.blocksRaycasts = controls.interactable = false;
                ordersPanel = LegacyOpeningScheduleView.Rect("Purchase review", root.transform, panel.anchorMin, panel.anchorMax);
                ordersPanel.sizeDelta = panel.sizeDelta;
                ordersPanel.anchoredPosition = panel.anchoredPosition;
                ordersPanel.localScale = panel.localScale;
                ordersPanel.gameObject.AddComponent<Image>().color = panel.GetComponent<Image>().color;
                var original = Resources.Load<GameObject>("UI/Club/fps_buy_weapon").transform.Find("Panel/Player");
                var team = UnityEngine.Object.Instantiate(original, ordersPanel, false);
                team.name = "Player";
                orderHeading = UnityEngine.Object.Instantiate(title, ordersPanel, false);
                orderHeading.name = "Text";
                orderHeading.rectTransform.sizeDelta = new Vector2(663, 40);
                orderHeading.rectTransform.anchoredPosition = new Vector2(358, -33);
                for (int slot = 0; slot < orderPlayers.Length; slot++)
                {
                    var player = team.Find($"Player{slot + 1}");
                    BindPlayerName(player, slot, fullNames[slot], $"{slot + 1} · {names[slot]}", orderHeading);
                    orderPlayers[slot] = player.GetComponent<Button>();
                }
            }
            else
            {
                var old = ordersPanel.Find("Orders");
                old.gameObject.SetActive(false);
                old.name = "Closed lines";
                UnityEngine.Object.Destroy(old.gameObject);
            }
            return LegacyOpeningScheduleView.Rect("Orders", ordersPanel, new Vector2(.018f, .012f), new Vector2(.982f, .64f));
        }

        private void BindOrderPlayers(RectTransform card, int page, string action, int spareRecipient)
        {
            var spare = card.Find("Use spare")?.GetComponent<Button>();
            orderHeading.text = action switch
            {
                "Swap" => Localize("点击队员互换枪械", "Select a teammate to swap guns"),
                "Give" => Localize("点击队员分配装备", "Select a player to receive the item"),
                "Pay" => Localize("点击队员更换付款人", "Select a new buyer"),
                "Restock" when spare != null => Localize("从库存分配给指定选手", "Give the spare to the selected player"),
                "Restock" => Localize("核对补购与余额", "Review restock and balances"),
                _ => storeOpen ? Localize($"核对采购 · 付款人 {names[buyer]}", $"Review orders · Buyer {names[buyer]}")
                    : Localize($"核对采购 · 接收人 {names[buyer]}", $"Review orders · Recipient {names[buyer]}")
            };
            for (int i = 0; i < orderPlayers.Length; i++)
            {
                int slot = i;
                var player = orderPlayers[slot];
                ShowLoadout(player.transform, slot, draft.Wallets[slot], draft.Defense, draft.Orders, false);
                var colors = players[slot].GetComponent<Button>().colors;
                if (action == null)
                {
                    player.interactable = slot != buyer;
                    player.onClick = new Button.ButtonClickedEvent();
                    player.onClick.AddListener(() =>
                    {
                        SelectBuyer(slot);
                        ShowOrders(page);
                    });
                }
                else
                {
                    // Use the very same transaction and eligibility as the visible
                    // choice below. A carried gun and an armor purchase have different rules.
                    var choice = spare != null && slot == spareRecipient ? spare :
                        card.Find($"{action} {slot}")?.GetComponent<Button>();
                    player.interactable = choice != null && choice.interactable;
                    player.onClick = choice != null ? choice.onClick : new Button.ButtonClickedEvent();
                    (colors.normalColor, colors.disabledColor) = (colors.disabledColor, colors.normalColor);
                }
                player.colors = colors;
            }
        }

        internal void SelectCarriedGun(int index)
        {
            var order = draft.Orders[index];
            focusedGun = (order.from, order.itemId);
            buyer = order.from;
            SelectCategory(LegacyFpsEquipmentDraft.Item(order.itemId).Slot);
            ShowOrders(selected: index);
        }

        internal void OfferRestock(int recipient, LegacyFpsEquipmentItem item)
        {
            buyer = recipient;
            storeOpen = true;
            SelectCategory(Array.IndexOf(StoreCategories, item.category));
            ShowOrders(restock: (recipient, item));
        }

        private void ShowRestockChoices(RectTransform card, int recipient, LegacyFpsEquipmentItem item)
        {
            // Use next round's draft, including resets, pending orders and carried grenades.
            int held = draft.Orders.Count(order => order.itemId == item.id && order.to == recipient);
            string label = ItemLabel(item);
            string target = $"{(draft.Defense ? "CT" : "T")} #{recipient + 1} {names[recipient]} · {label} {held}/{item.Capacity}";
            int spare = draft.Orders.FindIndex(order => order.itemId == item.id && order.to < 0);
            if (held >= item.Capacity)
                target += Localize(" · 携带已满，无需补购。", " · Already at capacity.");
            else if (spare >= 0)
            {
                target += Localize(" · 库存有未分配装备，可直接分配，不增加费用。", " · Assign a spare at no extra cost.");
                OrderButton(card, "Use spare", Localize("分配库存", "Use spare"), .32f, .2f, .68f, .28f, () =>
                {
                    if (!draft.TryAssign(spare, recipient))
                    {
                        ShowOrders(message: Localize("无法分配，清单未变。", "Cannot assign. Orders unchanged."));
                        return;
                    }
                    Refresh();
                    ShowOrders(message: Localize($"已分配库存 · {names[recipient]} 将获得一枚{label}，不增加费用。",
                        $"Assigned spare · {label} ×1 → {names[recipient]} at no extra cost."));
                });
            }
            else
            {
                target += draft.Wallets.Any(wallet => wallet.Money >= item.price)
                    ? Localize($" · 补购一枚 ${item.price}，请选择付款人。", $" · Choose a buyer for one more (${item.price}).")
                    : Localize($" · 无人能支付 ${item.price}，请先调整清单。", $" · No one can pay ${item.price}. Adjust the orders first.");
                for (int slot = 0; slot < players.Length; slot++)
                {
                    int payer = slot;
                    int left = draft.Wallets[payer].Money - item.price;
                    string balance = left < 0 ? Localize($"还差 ${-left}", $"${-left} short") :
                        Localize($"付款后 ${left}", $"${left} left");
                    OrderButton(card, $"Restock {slot}", $"#{slot + 1} {names[payer]}\n{balance}",
                        .01f + slot * .2f, .2f, .19f + slot * .2f, .28f, () =>
                    {
                        if (!draft.TryBuy(item.id, payer, recipient))
                        {
                            ShowOrders(message: Localize("无法补购，清单未变。", "Cannot restock. Orders unchanged."));
                            return;
                        }
                        buyer = payer;
                        Refresh();
                        ShowOrders(message: Localize($"已加入草稿 · {label} ×1 → {names[recipient]}，{names[payer]} 付款后余额 ${left}。",
                            $"Added to draft · {label} ×1 → {names[recipient]}. {names[payer]} will have ${left} left."));
                    }).interactable = left >= 0;
                }
            }
            LegacyOpeningScheduleView.Label("Prompt", card, font, target, 23,
                new Vector2(.02f, .285f), new Vector2(.78f, .365f));
            OrderButton(card, "Cancel restock", Localize("取消补购", "Cancel restock"), .8f, .29f, .99f, .36f,
                utilityOpen ? CloseOrders : RequestBack);
        }

        private void ShowOrders(int page = 0, int selected = -1, string message = null, bool changingBuyer = false,
            (int Recipient, LegacyFpsEquipmentItem Item)? restock = null, bool swapping = false)
        {
            const int pageSize = 5;
            // Keep displaced equipment available for reassignment, but never offer a refund for owned gear.
            // Keep the same row on page one after paging or removing a paid order, even if not yet moved.
            int focus = focusedGun is { } gun ? draft.Orders.FindIndex(order =>
                !order.purchase && order.from == gun.Owner && order.itemId == gun.Item) : -1;
            if (swapping)
                focus = selected;
            bool carried = selected >= 0 && selected == focus;
            var entries = draft.Orders.Select((order, index) => (order, index))
                .Where(row => row.order.purchase || row.order.to != row.order.from || row.index == focus)
                .OrderBy(row => row.index == focus ? -1 : !row.order.purchase ? 2 : row.order.to < 0 ? 0 : 1).ToArray();
            int lastPage = Math.Max(0, (entries.Length - 1) / pageSize);
            page = Mathf.Clamp(page, 0, lastPage);
            var card = PrepareOrders();
            Text Line(string key, string value, float bottom, float top, int size = 24) =>
                LegacyOpeningScheduleView.Label(key, card, font, value, size, new Vector2(.02f, bottom), new Vector2(.98f, top));
            // Keep the total and last-round navigation in the original header above the five cards.
            var total = Line("Total", LegacyOpeningFpsRoundTacticsView.CustomPlanCost(draft), 1, 1, 25);
            total.rectTransform.anchorMin = new Vector2(.49f, 1.474f);
            total.rectTransform.anchorMax = new Vector2(previousBuy != null ? .757f : .99f, 1.55f);
            total.color = new Color32(255, 209, 106, 255);
            if (previousBuy != null)
                OrderButton(card, "Previous purchases", Localize("上局采购", "Last round's orders"),
                    .765f, 1.474f, .99f, 1.55f, ReviewPrevious);
            int unused = draft.UnassignedSpend;
            Line("Warning", unused > 0
                ? Localize($"未分配的采购仍会扣除 ${unused}，无人获得这些装备。", $"Unassigned purchases cost ${unused}. No player receives them.")
                : Localize("开局只按清单采购，替换自动或预设方案。撤单会重算护甲差价。",
                    "These orders replace automatic or preset buys at round start. Removing an order reprices armor upgrades."), .92f, 1, 22)
                .color = new Color32(255, 209, 106, 255);
            void Band(string key, float y, Color color)
            {
                var strip = LegacyOpeningScheduleView.Rect(key, card, new Vector2(.005f, y), new Vector2(.995f, y + .08f))
                    .gameObject.AddComponent<Image>();
                strip.raycastTarget = false;
                strip.color = color;
            }
            void Cell(string key, string value, float left, float right, float y) =>
                LegacyOpeningScheduleView.Label(key, card, font, value, 22, new Vector2(left, y), new Vector2(right, y + .08f));
            var band = players[0].Find("name").GetComponent<Image>().color;
            Band("Columns", .834f, band);
            Cell("Item", Localize("装备", "Item"), .01f, .21f, .834f);
            Cell("Payer", Localize("付款人 / 原主", "Buyer / original owner"), .22f, .38f, .834f);
            Cell("Cost", Localize("花费", "Cost"), .39f, .47f, .834f);
            Cell("Recipient", Localize("持有人", "Recipient"), .48f, .64f, .834f);
            Cell("Actions", Localize("操作", "Actions"), .65f, .99f, .834f);
            for (int row = 0; row < pageSize && page * pageSize + row < entries.Length; row++)
            {
                var (order, index) = entries[page * pageSize + row];
                var item = LegacyFpsEquipmentDraft.Item(order.itemId);
                float y = .744f - row * .09f;
                Band($"Order {row}", y, index == selected ? new Color32(40, 78, 97, 255) :
                    row % 2 == 0 ? band * .65f : band);
                var icon = LegacyOpeningScheduleView.Rect($"Equipment {row}", card,
                    new Vector2(.01f, y), new Vector2(.085f, y + .08f)).gameObject.AddComponent<Image>();
                icon.raycastTarget = false;
                ShowItem(icon, item.id);
                Cell($"Item {row}", ItemLabel(item), .09f, .21f, y);
                Cell($"Buyer {row}", names[order.from], .22f, .38f, y);
                Cell($"Cost {row}", order.purchase ? $"${draft.PurchasePrice(index)}" : Localize("已有", "Owned"), .39f, .47f, y);
                Cell($"Owner {row}", order.to < 0 ? Localize("未分配", "Unassigned") : names[order.to], .48f, .64f, y);
                if (order.purchase && !item.IsArmor)
                    OrderButton(card, $"Change buyer {row}", Localize("换付款人", "Change buyer"), .65f, y, .77f, y + .08f,
                        () => ShowOrders(page, index, changingBuyer: true)).interactable = !changingBuyer || selected != index;
                if (!item.IsArmor)
                    OrderButton(card, $"Assign {row}", Localize("分配", "Assign"), .78f, y, .875f, y + .08f,
                        () => ShowOrders(page, index)).interactable = swapping || !carried || index != selected;
                if (!order.purchase)
                    continue;
                OrderButton(card, $"Remove {row}", Localize("撤单", "Remove"), .885f, y, .99f, y + .08f, () =>
                {
                    if (!draft.TryCancelPurchase(index))
                    {
                        ShowOrders(page, -1, Localize("无法撤单，清单未变。", "Cannot remove this order. No changes made."));
                        return;
                    }
                    Refresh();
                    int left = draft.Wallets[order.from].Money;
                    ShowOrders(page, -1, Localize($"已撤单 · {ItemLabel(item)} · {names[order.from]} 余额 ${left}",
                        $"Removed {ItemLabel(item)} · {names[order.from]} has ${left} left"));
                });
            }
            if (restock is { } offer)
                ShowRestockChoices(card, offer.Recipient, offer.Item);
            else if (changingBuyer)
                ShowBuyerChoices(card, page, selected);
            else if (swapping)
                ShowSwapChoices(card, page, selected);
            else if (selected >= 0)
            {
                var order = draft.Orders[selected];
                var item = LegacyFpsEquipmentDraft.Item(order.itemId);
                string prompt = carried
                    ? Localize($"分配 {order.from + 1} 号 {names[order.from]} 保留的 {ItemLabel(item)}。同栏旧枪移回库存。\n同栏有新购枪械时，请先撤单或改派。",
                        $"Assign {ItemLabel(item)} from #{order.from + 1} {names[order.from]}. Replaced guns return to inventory.\nCancel or reassign any new gun in that slot first.")
                    : Localize($"将 {ItemLabel(item)} 分配给谁？", $"Who gets {ItemLabel(item)}?");
                if (!carried && item.Slot <= 1)
                    prompt += Localize("同栏枪械会移回库存。", " Replaced guns return to inventory.");
                if (order.purchase)
                    prompt += Localize("付款人不变。", " The buyer stays the same.");
                bool canSwap = order.to >= 0 && item.Slot <= 1 && !carried && HasSwapPartner(selected);
                LegacyOpeningScheduleView.Label("Prompt", card, font, message ?? prompt, 23,
                    new Vector2(.02f, .285f), new Vector2(canSwap ? .59f : order.to < 0 ? .98f : .78f, .365f));
                if (canSwap)
                    OrderButton(card, "Swap guns", Localize("互换枪械", "Swap guns"), .60f, .29f, .79f, .36f,
                        () => ShowOrders(selected: selected, swapping: true));
                if (order.to >= 0)
                    OrderButton(card, "Unassign", Localize("移回库存", "Unassign"), .8f, .29f, .99f, .36f, () =>
                    {
                        if (!draft.TryAssign(selected, -1))
                        {
                            ShowOrders(page, selected, Localize("无法移回库存，清单未变。", "Cannot unassign. No changes made."));
                            return;
                        }
                        Refresh();
                        ShowOrders(0, -1, Localize($"{ItemLabel(item)} 已移回库存", $"{ItemLabel(item)} returned to inventory"));
                    });
                for (int slot = 0; slot < players.Length; slot++)
                {
                    int target = slot;
                    var held = draft.Orders.Where(entry => entry.to == target)
                        .Select(entry => LegacyFpsEquipmentDraft.Item(entry.itemId)).Where(gear => gear.Slot == item.Slot).ToArray();
                    string current = held.Length == 0 ? Localize("空位", "Free slot") :
                        item.Slot <= 1 ? ItemLabel(held[0]) : $"{held.Length} / {item.Capacity}";
                    bool reserved = carried && draft.Orders.Any(entry => entry.purchase && entry.to == target &&
                        LegacyFpsEquipmentDraft.Item(entry.itemId).Slot == item.Slot);
                    if (reserved)
                        current = Localize("已购 · ", "Ordered · ") + current;
                    string recipient = carried ? $"{slot + 1} · {names[slot]}" : names[slot];
                    OrderButton(card, $"Give {slot}", $"{recipient}\n{current}", .01f + slot * .2f, .2f, .19f + slot * .2f, .28f, () =>
                    {
                        if (!draft.TryAssign(selected, target))
                        {
                            ShowOrders(page, selected, Localize("装备栏已满，请选择其他队员。", "No space for this item. Choose another player."));
                            return;
                        }
                        Refresh();
                        ShowOrders(0, -1, Localize($"{names[target]} 将获得 {ItemLabel(item)}", $"{names[target]} will receive {ItemLabel(item)}"));
                    }).interactable = order.to != slot && !reserved;
                }
            }
            else if (message != null || entries.Length == 0)
                Line("Feedback", message ?? Localize("暂无采购或装备调动", "No purchases or equipment changes"), .2f, .36f);
            OrderButton(card, "Back", utilityOpen ? Localize("返回备货", "Back to utility") :
                storeOpen ? Localize("返回商店", "Back to store") : Localize("返回库存", "Back to inventory"),
                .01f, .03f, .215f, .125f, CloseOrders);
            OrderButton(card, "Previous", Localize("上一页", "Previous"), .235f, .03f, .365f, .125f,
                () => ShowOrders(page - 1, restock: restock)).interactable = page > 0;
            Cell("Page", $"{page + 1} / {lastPage + 1}", .37f, .49f, .0375f);
            OrderButton(card, "Next", Localize("下一页", "Next"), .495f, .03f, .625f, .125f,
                () => ShowOrders(page + 1, restock: restock)).interactable = page < lastPage;
            OrderButton(card, "Accept", unused > 0
                ? Localize($"确认含未分配费用 ${unused}", $"Accept ${unused} in unassigned costs")
                : Localize("确认清单", "Confirm orders"), .65f, .03f, .99f, .125f, ConfirmDraft).interactable =
                !changingBuyer && !swapping && !restock.HasValue && !UnchangedLoadout;
            BindOrderPlayers(card, page, restock.HasValue ? "Restock" : changingBuyer ? "Pay" :
                swapping ? "Swap" : selected >= 0 ? "Give" : null, restock?.Recipient ?? -1);
        }

        private bool HasSwapPartner(int index)
        {
            if (index < 0)
                return false;
            var source = draft.Orders[index];
            int slot = LegacyFpsEquipmentDraft.Item(source.itemId).Slot;
            return draft.Orders.Any(other => other.to >= 0 && other.to != source.to &&
                other.itemId != source.itemId && LegacyFpsEquipmentDraft.Item(other.itemId).Slot == slot);
        }

        private void ShowSwapChoices(Transform card, int page, int index)
        {
            var source = draft.Orders[index];
            var gun = LegacyFpsEquipmentDraft.Item(source.itemId);
            string owner = names[source.to];
            LegacyOpeningScheduleView.Label("Prompt", card, font,
                Localize($"用 {owner} 的 {ItemLabel(gun)} 和谁互换？付款人和花费不变。",
                    $"Swap {owner}’s {ItemLabel(gun)} with whom? Buyers and costs stay the same."), 23,
                new Vector2(.02f, .285f), new Vector2(.78f, .365f));
            OrderButton(card, "Cancel swap", Localize("取消互换", "Cancel swap"), .8f, .29f, .99f, .36f,
                () => ShowOrders(page));
            for (int slot = 0; slot < players.Length; slot++)
            {
                int target = slot;
                int other = draft.AssignedGun(target, gun.Slot);
                string current = other < 0 ? Localize("空位", "Free slot") :
                    ItemLabel(LegacyFpsEquipmentDraft.Item(draft.Orders[other].itemId));
                OrderButton(card, $"Swap {target}", $"{target + 1} · {names[target]}\n{current}",
                    .01f + slot * .2f, .2f, .19f + slot * .2f, .28f, () =>
                    {
                        if (!draft.TrySwapGuns(index, target))
                        {
                            ShowOrders(page, -1, Localize("无法互换，清单未变。", "Cannot swap guns. Orders unchanged."));
                            return;
                        }
                        Refresh();
                        ShowOrders(0, -1, Localize($"已互换 · {owner} 获得 {current}，{names[target]} 获得 {ItemLabel(gun)}",
                            $"Swapped · {owner} gets {current}, {names[target]} gets {ItemLabel(gun)}"));
                    }).interactable = other >= 0 && draft.Orders[other].itemId != source.itemId;
            }
        }

        // Use the same five original player cards for the issued loadout. Never bind
        // their drag targets to a live draft while looking at a completed purchase.
        internal static void ShowReceipt(Transform parent, LegacyFpsPurchaseReceipt receipt, string[] names,
            int selected, LegacyFpsEquipmentDraft next, Action<string> closed, Action<int> watchStart = null)
        {
            var shortNames = PurchaseNames(names);
            var window = LegacyOpeningFpsPresentation.Load("fps_buy_weapon", parent);
            var controls = GetOrAdd<CanvasGroup>(parent.gameObject);
            bool enabled = controls.interactable;
            controls.interactable = false;
            window.name = "FPS Purchase Receipt";
            var sheet = PreparePanel(window);
            window.GetComponent<Image>().raycastTarget = true;
            GetOrAdd<CanvasGroup>(window).ignoreParentGroups = true;
            foreach (string key in new[] { "Store", "Weapons", "Switcher", "TempItem" })
                sheet.Find(key).gameObject.SetActive(false);
            var heading = LegacyOpeningFpsPresentation.Label(sheet, "Text");
            heading.supportRichText = false;
            heading.resizeTextForBestFit = true;
            heading.resizeTextMinSize = 15;
            heading.resizeTextMaxSize = 26;
            string side = receipt.Defense ? "CT" : "T";
            string mode = LegacyOpeningFpsRoundTacticsView.PurchaseLabel(receipt.Mode);
            heading.text = Localize($"第 {receipt.Round} 回合 · {side} · {mode} · 开局装备与采购后余额",
                $"Round {receipt.Round} · {side} · {mode} · Starting gear and cash after purchases");

            void Close(string message)
            {
                window.SetActive(false);
                controls.interactable = enabled;
                window.name = "Closed receipt";
                UnityEngine.Object.Destroy(window);
                closed?.Invoke(message);
            }

            // Keep the original team filter and Back button. The spare header space
            // belongs to the read-only history action, never to the next-round shop.
            Button watch = null;
            int watching = selected;
            if (next == null && watchStart != null)
                watch = PanelButton(sheet, sheet, "Watch opening", "", .57f, .94f, .86f, .986f, () =>
                {
                    if (!window.activeSelf)
                        return;
                    Close(null);
                    watchStart(watching);
                });
            var cards = new Button[5];
            RectTransform table = null;
            var all = sheet.Find("BtnReset").GetComponent<Button>();
            Bind(sheet, "BtnReset", Localize("全队", "All players"), () => Show(-1, 0));
            Bind(sheet, "BtnConfirm", Localize("返回", "Back"), () => Close(null));
            string Player(int slot) => $"{slot + 1} · {shortNames[slot]}";
            for (int i = 0; i < cards.Length; i++)
            {
                int slot = i;
                var card = sheet.Find($"Player/Player{slot + 1}");
                BindPlayerName(card, slot, names[slot], Player(slot), heading);
                ShowLoadout(card, slot, receipt.Wallet(slot), receipt.Defense, receipt.Orders, true);
                cards[slot] = GetOrAdd<Button>(card.gameObject);
                cards[slot].targetGraphic = card.GetComponent<Image>();
                cards[slot].onClick.AddListener(() => Show(slot, 0));
            }
            Show(selected, 0);

            void Show(int slot, int page, int request = -1, int returnPage = 0, int rebuy = -1)
            {
                if (table != null)
                {
                    table.gameObject.SetActive(false);
                    table.name = "Closed lines";
                    UnityEngine.Object.Destroy(table.gameObject);
                }
                table = LegacyOpeningScheduleView.Rect("Lines", sheet, new Vector2(.02f, .012f), new Vector2(.98f, .635f));
                var currentTable = table;
                all.interactable = slot >= 0;
                if (watch != null)
                {
                    watching = slot;
                    LegacyOpeningFpsPresentation.Label(watch.transform, "Text").text = slot < 0
                        ? Localize("回看全队开局", "Watch team start")
                        : Localize($"跟随 {slot + 1} 号回看开局", $"Watch start with #{slot + 1}");
                }
                for (int i = 0; i < cards.Length; i++)
                    cards[i].interactable = i != slot;
                // The top cards always show the frozen receipt. Only the picker below uses the editable inventory.
                bool picking = request >= 0;
                var wanted = picking ? receipt.Orders[request] : default;
                var lines = picking
                    ? next.Orders.Select((order, index) => (order, index))
                        .Where(line => line.order.itemId == wanted.itemId && line.order.to < 0)
                        .OrderByDescending(line => line.order.purchase).ToArray()
                    : receipt.Orders.Select((order, index) => (order, index))
                        .Where(line => (line.order.purchase || line.order.from != line.order.to) &&
                            (slot < 0 || line.order.from == slot || line.order.to == slot))
                        .OrderByDescending(line => line.order.purchase).ToArray();
                const int size = 5;
                int pages = Math.Max(1, (lines.Length + size - 1) / size);
                Text Cell(string key, string value, float left, float right, float y) =>
                    LegacyOpeningScheduleView.Label(key, table, heading.font, value, 22,
                        new Vector2(left, y), new Vector2(right, y + .095f));
                if (rebuy >= 0)
                {
                    var gift = receipt.Orders[rebuy];
                    var gear = LegacyFpsEquipmentDraft.Item(gift.itemId);
                    string target = Player(gift.to);
                    Cell("Spend", Localize($"下局代买 · {ItemLabel(gear)} → {target} · 选择付款人",
                        $"Buy for next round · {ItemLabel(gear)} → {target} · Choose a buyer"), 0, 1, .89f);
                    for (int i = 0; i < cards.Length; i++)
                    {
                        int payer = i;
                        float bottom = .74f - i * .14f;
                        int balance = next.Wallets[payer].Money;
                        var (quote, purchase) = RepeatOrder(next, gift, gear, payer);
                        Cell($"Payer {payer}", Player(payer), .02f, .32f, bottom);
                        string budget = purchase == null ? Localize($"可用 ${balance}", $"Available ${balance}") :
                            $"${balance} → ${balance - next.StorePrice(gear, payer)}";
                        Cell($"Balance {payer}", budget, .33f, .55f, bottom);
                        PanelButton(sheet, table, $"Buy as {payer}", quote, .56f, bottom, .98f, bottom + .095f, () =>
                        {
                            if (!window.activeSelf || currentTable != table || purchase == null)
                                return;
                            var (_, confirm) = RepeatOrder(next, gift, gear, payer);
                            if (confirm == null || !confirm())
                            {
                                Show(slot, page, rebuy: rebuy);
                                return;
                            }
                            int left = next.Wallets[payer].Money;
                            Close(Localize($"已加入草稿 · {Player(payer)} → {target} · {ItemLabel(gear)} · 付款人余额 ${left}",
                                $"Added to draft · {Player(payer)} → {target} · {ItemLabel(gear)} · Buyer has ${left} left"));
                        }).interactable = purchase != null;
                    }
                    PanelButton(sheet, table, "Cancel buyer", Localize("返回上局采购", "Back to last round's orders"),
                        .32f, .01f, .68f, .11f, () => Show(slot, page));
                    return;
                }
                if (picking)
                    PanelButton(sheet, table, "Cancel spare", Localize("返回上局采购", "Back to last round's orders"),
                        .005f, .01f, .26f, .1f, () => Show(slot, returnPage));
                else if (lines.Any(line => line.order.purchase && line.order.to < 0))
                    Cell("Unassigned", Localize("未分配的采购已扣款", "Unassigned purchases were charged"), 0, .27f, .01f);
                if (!picking && Enumerable.Range(0, cards.Length).Any(i => (slot < 0 || slot == i) &&
                    !receipt.Orders.Any(order => order.to == i && LegacyFpsEquipmentDraft.Item(order.itemId).Slot == 1)))
                {
                    string pistol = receipt.Defense ? "USP" : "Glock18";
                    Cell("Free pistol", Localize($"空副武器栏补发 {pistol}", $"Empty pistol slots get a free {pistol}"), .73f, .88f, .01f);
                }
                string who = slot < 0 ? Localize("全队", "Team") : Player(slot);
                int spent = slot < 0 ? Enumerable.Range(0, cards.Length).Sum(receipt.Spent) : receipt.Spent(slot);
                var summary = Cell("Spend", Localize($"{who} · 实付 ${spent} · 点击队员查看采购与调配",
                    $"{who} · Paid ${spent} · Select a player to see purchases and transfers"), 0, 1, .90f);
                if (picking)
                {
                    string target = Player(wanted.to);
                    summary.text = Localize($"下局库存 → {target} · 不增加费用，原订单照常计费。",
                        $"Next round's inventory → {target} · No extra cost. Existing charges still apply.");
                    int held = next.AssignedGun(wanted.to, LegacyFpsEquipmentDraft.Item(wanted.itemId).Slot);
                    if (held >= 0)
                    {
                        string old = ItemLabel(LegacyFpsEquipmentDraft.Item(next.Orders[held].itemId));
                        summary.text += Localize($" {old} 将移回库存。", $" {old} will return to inventory.");
                    }
                }
                summary.color = new Color32(255, 209, 106, 255);
                Cell("Item", Localize("装备", "Item"), .01f, .22f, .795f);
                Cell("Buyer", Localize("付款人 / 原主", "Buyer / original owner"), .23f, .43f, .795f);
                Cell("Cost", picking ? Localize("原费用", "Order cost") : Localize("实付", "Paid"), .44f, .54f, .795f);
                Cell("Recipient", picking ? Localize("下局接收人", "Next recipient") : Localize("开局接收人", "Recipient at start"), .55f, .75f, .795f);
                if (next != null)
                    Cell("Draft side", Localize($"下局草稿 · {(next.Defense ? "CT" : "T")}",
                        $"Next round draft · {(next.Defense ? "CT" : "T")}"), .76f, 1, .795f);
                if (lines.Length == 0)
                    Cell("Empty", Localize("无采购或装备调动", "No purchases or transfers"), 0, 1, .47f);
                for (int row = 0; row < size && page * size + row < lines.Length; row++)
                {
                    var (order, index) = lines[page * size + row];
                    var item = LegacyFpsEquipmentDraft.Item(order.itemId);
                    float y = .67f - row * .128f;
                    var icon = LegacyOpeningScheduleView.Rect($"Icon {row}", table,
                        new Vector2(.01f, y), new Vector2(.08f, y + .095f)).gameObject.AddComponent<Image>();
                    ShowItem(icon, order.itemId);
                    icon.raycastTarget = false;
                    Cell($"Item {row}", ItemLabel(item), .085f, .22f, y);
                    bool chooseBuyer = !picking && next != null && order.purchase && order.to >= 0 &&
                        !item.IsArmor && item.CanBuy(next.Defense);
                    float buyerRight = chooseBuyer ? .35f : .43f;
                    var buyerName = Cell($"Buyer {row}", Player(order.from), .23f, buyerRight, y);
                    if (chooseBuyer)
                        PanelButton(sheet, table, $"Pick buyer {row}", Localize("代买", "Buyer"), .35f, y, .43f, y + .095f,
                            () => Show(slot, page, rebuy: index));
                    if (picking)
                    {
                        Cell($"Cost {row}", order.purchase ? $"${next.PurchasePrice(index)}" : Localize("已有", "Owned"), .44f, .54f, y);
                        Cell($"Recipient {row}", Player(wanted.to), .55f, .75f, y);
                        PanelButton(sheet, table, $"Assign spare {row}", Localize("分配库存", "Use spare"), .76f, y, .995f, y + .095f, () =>
                        {
                            if (!window.activeSelf || currentTable != table)
                                return;
                            if (index >= next.Orders.Count || !next.Orders[index].Equals(order) ||
                                !CanUseSpare(next, wanted.to, item) || !next.TryAssign(index, wanted.to))
                            {
                                summary.text = Localize("无法分配，清单未变。", "Cannot assign. Orders unchanged.");
                                return;
                            }
                            string source = order.purchase
                                ? Localize($"付款人 {Player(order.from)} · 原费用 ${next.PurchasePrice(index)}",
                                    $"Buyer {Player(order.from)} · Order cost ${next.PurchasePrice(index)}")
                                : Localize($"原主 {Player(order.from)}", $"Original owner {Player(order.from)}");
                            Close(Localize($"已分配库存 · {ItemLabel(item)} → {Player(wanted.to)} · {source} · 不增加费用。",
                                $"Assigned spare · {ItemLabel(item)} → {Player(wanted.to)} · {source} · No extra cost."));
                        });
                        continue;
                    }
                    Cell($"Cost {row}", order.purchase ? $"${receipt.Cost(index)}" : Localize("已有", "Owned"), .44f, .54f, y);
                    Cell($"Recipient {row}", order.to < 0 ? Localize("未分配", "Unassigned") : Player(order.to), .55f, .75f, y);
                    if (next == null || order.to < 0)
                        continue;
                    var (label, apply) = RepeatOrder(next, order, item);
                    if (order.purchase)
                    {
                        // The cards and Paid column belong to the previous round. Quote
                        // each rebuy independently against this buyer's editable balance.
                        int cash = next.Wallets[order.from].Money;
                        string budget = Localize($"下局可用 ${cash}", $"Next ${cash}");
                        if (apply != null)
                            budget += $" → ${cash - next.StorePrice(item, order.from)}";
                        buyerName.rectTransform.anchorMin = new Vector2(.23f, y + .044f);
                        LegacyOpeningScheduleView.Label($"Budget {row}", table, heading.font, budget, 17,
                            new Vector2(.23f, y), new Vector2(buyerRight, y + .044f)).color = new Color32(255, 209, 106, 255);
                    }
                    bool spare = CanUseSpare(next, order.to, item) &&
                        next.Orders.Any(other => other.itemId == item.id && other.to < 0);
                    float repeatLeft = spare ? .87f : .76f;
                    if (spare)
                        PanelButton(sheet, table, $"Spares {row}", Localize("选库存", "Pick spare"), .76f, y, .865f, y + .095f,
                            () => Show(slot, 0, index, page));
                    if (apply == null)
                    {
                        Cell($"Unavailable {row}", label, repeatLeft, 1, y);
                        continue;
                    }
                    PanelButton(sheet, table, $"Repeat {row}", label, repeatLeft, y, .995f, y + .095f, () =>
                    {
                        if (!window.activeSelf || currentTable != table)
                            return;
                        if (!apply())
                        {
                            summary.text = Localize("无法沿用，清单未变。", "Cannot reuse this order. No changes made.");
                            return;
                        }
                        string target = Player(order.to);
                        string source = Player(order.from);
                        int left = next.Wallets[order.from].Money;
                        Close(Localize($"已加入草稿 · {source} → {target} · {ItemLabel(item)} · {source} 余额 ${left}",
                            $"Added to draft · {source} → {target} · {ItemLabel(item)} · {source} has ${left} left"));
                    });
                }
                PanelButton(sheet, table, "Previous", Localize("上一页", "Previous"), .28f, .01f, .43f, .1f,
                    () => Show(slot, page - 1, request, returnPage)).interactable = page > 0;
                Cell("Page", $"{page + 1} / {pages}", .44f, .56f, .01f);
                PanelButton(sheet, table, "Next", Localize("下一页", "Next"), .57f, .01f, .72f, .1f,
                    () => Show(slot, page + 1, request, returnPage)).interactable = page + 1 < pages;
            }
        }

        private static bool CanUseSpare(LegacyFpsEquipmentDraft draft, int recipient, LegacyFpsEquipmentItem item)
        {
            if (item.IsArmor)
                return false;
            if (item.Slot > 1)
                return draft.Orders.Count(order => order.to == recipient && order.itemId == item.id) < item.Capacity;
            // Like RepeatOrder, never displace a paid gun or replace an identical one.
            int held = draft.AssignedGun(recipient, item.Slot);
            return held < 0 || !draft.Orders[held].purchase && draft.Orders[held].itemId != item.id;
        }

        private static (string Label, Func<bool> Apply) RepeatOrder(LegacyFpsEquipmentDraft draft,
            LegacyFpsEquipmentOrder order, LegacyFpsEquipmentItem item, int? buyer = null)
        {
            int from = buyer ?? order.from, to = order.to;
            if (order.purchase && !item.CanBuy(draft.Defense))
                return (Localize("下局阵营不可购买", "Unavailable on this side"), null);
            if (item.IsArmor && !draft.CanEquipArmor(item, from))
                return (Localize("护甲无需补购", "Armor already covered"), null);
            var held = draft.Orders.Where(other => other.to == to &&
                LegacyFpsEquipmentDraft.Item(other.itemId).Slot == item.Slot).ToArray();
            bool replaces = item.Slot <= 1 && held.Length > 0;
            if (replaces && held[0].itemId == item.id)
                return (Localize("已持有", "Already equipped"), null);
            if (replaces && held[0].purchase)
                return (Localize("请先处理同栏订单", "Review existing order first"), null);
            if (!item.IsArmor && !replaces && held.Length >= item.Capacity)
                return (Localize("装备栏已满", "Slot full"), null);
            string warning = replaces ? Localize(" · 旧枪移回库存", " · Unassign old gun") : "";
            if (!order.purchase)
            {
                int index = draft.Orders.FindIndex(other => !other.purchase && other.itemId == item.id &&
                    other.from == from && (other.to == from || other.to < 0));
                if (index < 0)
                    return (Localize("原主无可转交库存", "No stock with original owner"), null);
                return (Localize("再次转交", "Transfer again") + warning, () => draft.TryAssign(index, to));
            }
            int price = draft.StorePrice(item, from);
            int missing = price - draft.Wallets[from].Money;
            if (missing > 0)
                return (Localize($"付款人还差 ${missing}", $"Buyer is ${missing} short"), null);
            return (Localize($"再次购买 ${price}", $"Buy again for ${price}") + warning, () => draft.TryBuy(item.id, from, to));
        }

        private void ShowBuyerChoices(Transform card, int page, int index)
        {
            var order = draft.Orders[index];
            int cost = draft.PurchasePrice(index);
            string item = ItemLabel(LegacyFpsEquipmentDraft.Item(order.itemId));
            string recipient = order.to < 0 ? Localize("未分配，仍计费", "Unassigned, still charged")
                : Localize($"持有人 {names[order.to]}", $"Recipient: {names[order.to]}");
            int restored = draft.Wallets[order.from].Money + cost;
            string prompt = $"{item} · ${cost} · {recipient}    " + (AvailableBuyers(order.from, cost).Length == 0
                ? Localize("没有队友能支付这笔费用。", "No teammate can afford this purchase.")
                : Localize($"选择新付款人，{names[order.from]} 的余额将恢复到 ${restored}。",
                    $"Pick a new buyer. {names[order.from]} will have ${restored} left."));
            for (int slot = 0; slot < players.Length; slot++)
            {
                int payer = slot;
                int left = draft.Wallets[payer].Money - cost;
                string balance = payer == order.from ? Localize("当前付款人", "Current buyer")
                    : left < 0 ? Localize($"还差 ${-left}", $"${-left} short") : Localize($"付款后 ${left}", $"${left} left");
                OrderButton(card, $"Pay {slot}", $"{names[payer]}\n{balance}", .01f + slot * .2f, .2f, .19f + slot * .2f, .28f, () =>
                {
                    if (!draft.TryChangeBuyer(index, payer))
                    {
                        ShowOrders(page, -1, Localize("无法更换付款人，清单未变。", "Cannot change buyer. Orders unchanged."));
                        return;
                    }
                    Refresh();
                    ShowOrders(page, -1, Localize($"{item} · {recipient}    {names[payer]} 改付 ${cost}，余额 ${left}。{names[order.from]} 余额 ${restored}。",
                        $"{item} · {recipient}    {names[payer]} now pays ${cost} and has ${left} left. {names[order.from]} has ${restored} left."));
                }).interactable = payer != order.from && left >= 0;
            }
            LegacyOpeningScheduleView.Label("Prompt", card, font, prompt, 23,
                new Vector2(.02f, .285f), new Vector2(.78f, .365f));
            OrderButton(card, "Cancel buyer", Localize("取消更换", "Cancel change"), .8f, .29f, .99f, .36f, () => ShowOrders(page));
        }

        internal static string ItemLabel(LegacyFpsEquipmentItem item) => item.id switch
        {
            LegacyFpsEquipmentDraft.Vest => Localize("防弹衣", "Kevlar vest"),
            LegacyFpsEquipmentDraft.Helmet => Localize("防弹衣和头盔", "Vest and helmet"),
            LegacyFpsEquipmentDraft.Kit => Localize("拆弹器", "Defuse kit"),
            LegacyFpsEquipmentDraft.Flash => Localize("闪光弹", "Flashbang"),
            LegacyFpsEquipmentDraft.Grenade => Localize("高爆手雷", "HE grenade"),
            LegacyFpsEquipmentDraft.Smoke => Localize("烟雾弹", "Smoke grenade"),
            _ => item.name
        };

        private void Ask(string heading, string message, string accept, Action proceed, Func<string> nextPayer = null,
            Action reclaim = null)
        {
            var dialog = LegacyOpeningCareerMenu.Instantiate("Title/dialog", root.transform, "Equipment confirmation", font);
            dialog.GetComponent<Image>().color = new Color(0, 0, 0, .55f);
            dialog.GetComponent<Image>().enabled = true;
            var box = (RectTransform)dialog.transform.Find("Animation");
            FitEquipmentWindow((RectTransform)root.transform, box, 1.7f);
            void Caption(string path, string value)
            {
                var text = box.Find(path).GetComponent<Text>();
                text.supportRichText = false;
                text.resizeTextForBestFit = true;
                text.resizeTextMinSize = 14;
                text.resizeTextMaxSize = text.fontSize;
                text.text = value;
            }
            Caption("title", heading);
            Caption("content", message);
            Caption("btn/btnCancel/Text", Localize("返回编辑", "Back to editing"));
            Caption("btn/btnConfirm/Text", accept);
            if (nextPayer != null || reclaim != null)
            {
                var buttons = box.Find("btn");
                var cancel = (RectTransform)buttons.Find("btnCancel");
                var confirm = (RectTransform)buttons.Find("btnConfirm");
                var cycle = UnityEngine.Object.Instantiate(cancel, buttons, false);
                cycle.name = "Cycle";
                cancel.anchoredPosition = Vector2.left * 210;
                confirm.anchoredPosition = Vector2.right * 210;
                cycle.anchoredPosition = Vector2.zero;
                if (reclaim != null)
                {
                    Caption("btn/Cycle/Text", Localize("取回闲置枪械", "Reclaim guns"));
                    LegacyOpeningCareerMenu.Bind(buttons, "Cycle", "Reclaim", () => { Close(); reclaim(); });
                }
                else
                {
                    Caption("btn/Cycle/Text", Localize("切换付款人", "Change buyer"));
                    LegacyOpeningCareerMenu.Bind(buttons, "Cycle", "Next buyer", () => Caption("content", nextPayer()));
                }
            }
            void Close()
            {
                dialog.SetActive(false);
                dialog.name = "Closed confirmation";
                UnityEngine.Object.Destroy(dialog);
            }
            LegacyOpeningCareerMenu.Bind(box, "btn/btnCancel", "Cancel", Close);
            LegacyOpeningCareerMenu.Bind(box, "btn/btnConfirm", "Accept", () => { Close(); proceed(); });
        }

        private void RequestBack()
        {
            if (initialOrders.SequenceEqual(draft.Orders))
            {
                CloseShop(false);
                return;
            }
            Ask(Localize("放弃本次采购修改？", "Discard these changes?"),
                Localize("将返回战术页，保留进入本次采购前的战术和采购安排。",
                    "Return to tactics with the tactic and buy plan you had when you opened this screen."),
                Localize("放弃并返回", "Discard and return"), () => CloseShop(false));
        }

        private void RequestReset()
        {
            Ask(Localize("重置采购", "Reset orders"),
                Localize("取消本次清单中的全部采购，并恢复原有装备分配和预算？",
                    "Cancel all purchases in this draft and restore the original equipment assignments and budgets?"),
                Localize("确认重置", "Reset orders"), () =>
                {
                    draft.Reset();
                    ResetCategories();
                    title.text = Localize("已恢复原有装备和预算", "Original equipment and budgets restored");
                });
        }

        private void ConfirmDraft()
        {
            // Respawns and economy resets have no carried orders. Warn only about vacated loadouts.
            var guns = draft.Orders.Where(order => LegacyFpsEquipmentDraft.Item(order.itemId).Slot <= 1).ToArray();
            var empty = Enumerable.Range(0, players.Length)
                .Where(slot => guns.Any(gun => !gun.purchase && gun.from == slot) && !guns.Any(gun => gun.to == slot))
                .ToArray();
            if (empty.Length == 0)
            {
                CloseShop(true);
                return;
            }
            string pistol = draft.Defense ? "USP" : "Glock18";
            var recoverable = guns.Where(gun => !gun.purchase && gun.to < 0 && empty.Contains(gun.from)).ToArray();
            var missing = empty.Select(slot => names[slot]);
            string message = Localize($"以下队员未分配主副武器，开局将自动配发 {pistol}：\n{string.Join("、", missing)}",
                $"Players without an assigned gun will start with a {pistol}:\n{string.Join(", ", missing)}");
            if (recoverable.Length > 0)
                message += Localize("\n可为上述队员取回本人未分配的原有枪械。", "\nReclaim only their own unassigned guns.");

            void Reclaim()
            {
                // Validate all returns together. Never recall a transfer or change a paid order.
                var next = draft.Orders.ToArray();
                for (int i = 0; i < next.Length; i++)
                    if (recoverable.Contains(next[i]))
                        next[i].to = next[i].from;
                bool applied = draft.TryReplace(next);
                Refresh();
                var first = recoverable[0];
                string feedback = !applied ? Localize("无法取回，清单未变。", "Cannot reclaim guns. Orders unchanged.")
                    : recoverable.Length == 1 ? Localize("已取回 · ", "Reclaimed · ") +
                        $"{names[first.from]} / {ItemLabel(LegacyFpsEquipmentDraft.Item(first.itemId))}"
                    : Localize($"已取回 {recoverable.Length} 把枪", $"Reclaimed {recoverable.Length} guns");
                if (ordersPanel != null)
                    ShowOrders(0, -1, feedback);
                else
                    title.text = feedback;
            }
            Ask(Localize("检查武器分配", "Check weapon assignments"),
                message, Localize("继续", "Continue"), () => CloseShop(true), reclaim: recoverable.Length > 0 ? Reclaim : null);
        }

        private void CloseShop(bool accepted)
        {
            if (accepted && selection != null)
            {
                selection.Buyer = buyer;
                selection.StoreOpen = storeOpen;
                selection.UtilityOpen = utilityOpen;
                selection.StoreCategory = storeCategory;
                selection.InventoryCategory = inventoryCategory;
                selection.StoreOffset = ScrollContent(store).anchoredPosition;
                selection.InventoryOffset = ScrollContent(inventory).anchoredPosition;
            }
            root.SetActive(false);
            root.name = "Closed equipment";
            UnityEngine.Object.Destroy(root);
            closed(accepted);
        }

        private static Button Bind(Transform parent, string path, string label, Action click)
        {
            var child = parent.Find(path);
            var caption = child.GetComponentInChildren<Text>(includeInactive: true);
            caption.resizeTextForBestFit = true;
            caption.resizeTextMinSize = 14;
            caption.resizeTextMaxSize = caption.fontSize;
            caption.text = label;
            var button = child.GetComponent<Button>();
            button.onClick.AddListener(() => click());
            return button;
        }

        private void SelectBuyer(int slot)
        {
            buyer = slot;
            Refresh();
        }

        private void Refresh()
        {
            // Rebuilding a store tab can remove the original drag target before its release.
            dragOwner = null;
            dragGhost.gameObject.SetActive(false);
            int unused = draft.UnassignedSpend;
            title.text = storeOpen
                ? Localize($"付款人 · {names[buyer]}", $"Buyer · {names[buyer]}")
                : Localize($"点击装备分配给 {names[buyer]}", $"Click an item to give it to {names[buyer]}");
            reviewLabel.text = unused > 0
                ? Localize($"核对采购 · 未分配 ${unused}", $"Review orders · ${unused} unassigned")
                : Localize("核对采购", "Review orders");
            reviewLabel.color = unused > 0 ? new Color32(255, 209, 106, 255) : Color.white;
            confirmLabel.text = UnchangedLoadout ? Localize("保留原安排", "Keep current plan") :
                unused > 0 ? Localize("核对费用", "Review costs") : Localize("采用清单", "Use orders");
            store.gameObject.SetActive(storeOpen);
            inventory.gameObject.SetActive(!storeOpen);
            storeTab.interactable = !storeOpen || utilityOpen;
            inventoryTab.interactable = storeOpen;
            int gunIndex = storeOpen ? -1 : draft.AssignedGun(buyer, inventoryCategory);
            swapGuns.gameObject.SetActive(HasSwapPartner(gunIndex));
            if (swapGuns.gameObject.activeSelf)
                LegacyOpeningFpsPresentation.Label(swapGuns.transform, "Text").text = inventoryCategory == 0
                    ? Localize("互换主武器", "Swap primary weapons") : Localize("互换副武器", "Swap sidearms");
            utilityTab.interactable = !utilityOpen;
            utilityHint.gameObject.SetActive(utilityOpen);
            utilityPolicy.gameObject.SetActive(utilityOpen);
            fillUtility.gameObject.SetActive(utilityOpen);
            store.Find("Group").gameObject.SetActive(!utilityOpen);
            for (int i = 0; i < storeTabs.Length; i++)
                storeTabs[i].interactable = i != storeCategory;
            for (int i = 0; i < inventoryTabs.Length; i++)
                inventoryTabs[i].interactable = i != inventoryCategory;
            for (int i = 0; i < players.Length; i++)
            {
                int slot = i;
                var node = players[slot];
                node.GetComponent<Button>().interactable = slot != buyer;
                ShowLoadout(node, slot, draft.Wallets[slot], draft.Defense, draft.Orders, false,
                    (source, order, index) => BindItem(source, order.itemId,
                        order.itemId == 0 ? null : target => draft.TryAssign(index, target),
                        ItemSource.Equipment, slot, order.purchase));
            }
            foreach (var old in rows)
            {
                old.SetActive(false);
                UnityEngine.Object.Destroy(old);
            }
            rows.Clear();
            if (utilityOpen)
                RenderUtility();
            else if (storeOpen)
                RenderStore();
            else
                RenderInventory();
        }

        private static void ShowLoadout(Transform node, int slot, LegacyFpsEquipmentDraft.Wallet wallet,
            bool defense, IReadOnlyList<LegacyFpsEquipmentOrder> orders, bool issued,
            Action<Transform, LegacyFpsEquipmentOrder, int> bind = null)
        {
            LegacyOpeningFpsPresentation.Label(node, "money/money").text = $"${wallet.Money}";
            var armor = node.Find("Other/Armor/Armor").GetComponent<Image>();
            ShowItem(armor, wallet.Armor <= 0 || wallet.Helmet ? LegacyFpsEquipmentDraft.Helmet : LegacyFpsEquipmentDraft.Vest);
            armor.color = wallet.Armor <= 0 ? EmptySlot : wallet.Armor >= 100 ? Equipped :
                wallet.Armor >= 50 ? new Color(1, .6f, .6f) : new Color(1, .3f, .3f);
            foreach (var (path, itemSlot, ordinal) in EquipmentPaths)
            {
                var source = node.Find(path);
                if (itemSlot == LegacyFpsEquipmentDraft.Kit)
                    source.gameObject.SetActive(defense);
                var entry = orders.Select((order, index) => (order, index))
                    .Where(item => item.order.to == slot && LegacyFpsEquipmentDraft.Item(item.order.itemId).Slot == itemSlot)
                    .Skip(ordinal).FirstOrDefault();
                var icon = source.GetComponent<Image>();
                int fallback = itemSlot switch
                {
                    0 => LegacyFpsEquipmentDraft.Id(LegacyStarterRoster.FpsSlots[slot] == "Sniper" ? "AWP" : defense ? "M4A1" : "AK47"),
                    1 => LegacyFpsEquipmentDraft.Id(defense ? "USP" : "Glock18"),
                    _ => itemSlot
                };
                ShowItem(icon, entry.order.itemId == 0 ? fallback : entry.order.itemId);
                icon.color = entry.order.itemId == 0 && !(issued && itemSlot == 1) ? EmptySlot : Equipped;
                bind?.Invoke(source, entry.order, entry.index);
            }
        }

        private LegacyFpsUtilityPlan UtilityQuote() => previousUtility is { } source
            ? new LegacyFpsUtilityPlan(source.Slot, source.Round.StartingUtility(0, source.Slot), draft)
            : new LegacyFpsUtilityPlan(route, draft);

        private string UtilitySource => previousUtility is { } source
            ? Localize($"第 {source.Round.Round} 回合开局 · #{source.Slot + 1} {names[source.Slot]}",
                $"Round {source.Round.Round} start · #{source.Slot + 1} {names[source.Slot]}")
            : route.name;

        private void RenderUtility()
        {
            var plan = UtilityQuote();
            string side = draft.Defense ? "CT" : "T";
            string destination = previousUtility.HasValue ? Localize($"下回合 {side}", $"Next round {side}") : side;
            title.text = $"{destination} · {UtilitySource} · {LegacyOpeningFpsRoundTacticsView.CustomPlanCost(draft)}";
            var summary = LegacyOpeningFpsPresentation.Label(store, "Title");
            summary.supportRichText = false;
            string count = $"{plan.Required - plan.Missing}/{plan.Required}";
            string status = plan.Required == 0
                ? Localize("此战术没有投掷指令。", "This tactic has no planned throws.")
                : Localize($"按携带上限已备 {count} · 选手到达投掷点才会使用。",
                    $"Ready: {count} within carry limits. Players must reach the throw point to use utility.");
            if (previousUtility.HasValue)
                status = Localize($"下回合已备 {count} · 只补齐该选手当时的投掷物，保留清单中的其他装备和当前战术。",
                    $"Ready for next round: {count}. Fill only adds missing utility for this player. Other orders and tactics stay unchanged.");
            if (plan.Limited)
                status += Localize(" 部分指令超出携带上限。", " Some throws exceed carry limits.");
            LegacyOpeningFpsPresentation.FitCaption(summary, status, 22);
            int shortSlot = -1;
            for (int i = 0; i < plan.ExtraCost.Length; i++)
                if (plan.ExtraCost[i] > draft.Wallets[i].Money)
                {
                    shortSlot = i;
                    break;
                }
            int cost = plan.ExtraCost.Sum();
            string caption = Localize($"一键补齐 +${cost}", $"Fill orders +${cost}");
            utilityHint.text = Localize("优先使用未分配库存，其余由各自付款。点击缺少的装备可指定付款人。",
                "Use spares first. Each player pays the rest. Select a missing item to choose a buyer.");
            if (plan.Missing == 0)
            {
                caption = Localize("无需补购", "Nothing to add");
                utilityHint.text = Localize("可返回战术，或切换到商店继续编辑。", "Return to tactics or open the store to keep editing.");
            }
            else if (shortSlot >= 0)
            {
                int shortage = plan.ExtraCost[shortSlot] - draft.Wallets[shortSlot].Money;
                caption = Localize("自购预算不足", "Insufficient funds");
                utilityHint.text = Localize($"#{shortSlot + 1} {names[shortSlot]} 自购还差 ${shortage}。点击缺少的装备，分配库存或选择队友付款。",
                    $"#{shortSlot + 1} {names[shortSlot]} is ${shortage} short. Select a missing item to use a spare or choose another buyer.");
            }
            fillUtility.interactable = plan.Missing > 0 && shortSlot < 0;
            LegacyOpeningFpsPresentation.Label(fillUtility.transform, "Text").text = caption;

            PrepareRows(store, plan.Needs.Count);
            for (int i = 0; i < plan.Needs.Count; i++)
            {
                var need = plan.Needs[i];
                var row = CreateRow(store, i);
                row.name = $"Utility {need.Slot} {need.Item.id}";
                ShowListItem(row, need.Item);
                var owner = LegacyOpeningFpsPresentation.Label(row, "Owner/Owner");
                owner.supportRichText = false;
                owner.rectTransform.sizeDelta = new Vector2(238, 28);
                owner.text = $"#{need.Slot + 1} {names[need.Slot]} · {ItemLabel(need.Item)}";
                var detail = LegacyOpeningFpsPresentation.Label(row, "Text");
                string action = need.Missing > 0 ? Localize("补充", "Add") : Localize("已分配", "Assigned");
                string limit = need.Throws > need.Target
                    ? Localize($" · 指令 ×{need.Throws}", $" · Throws ×{need.Throws}") : "";
                detail.rectTransform.sizeDelta = new Vector2(250, 32);
                LegacyOpeningFpsPresentation.FitCaption(detail, $"{action} · {need.Target - need.Missing}/{need.Target}{limit}", 20);
                var image = row.GetComponent<Image>();
                image.raycastTarget = true;
                image.color = need.Missing == 0 ? LegacyOpeningFpsRoundTacticsView.RowNormal : LegacyOpeningFpsRoundTacticsView.RowSelected;
                if (need.Missing == 0)
                    continue;
                var button = row.gameObject.AddComponent<Button>();
                button.targetGraphic = image;
                button.onClick.AddListener(() => ShowOrders(restock: (need.Slot, need.Item)));
            }
        }

        private void ConfirmUtility()
        {
            var plan = UtilityQuote();
            if (!utilityOpen || plan.Missing == 0 || !fillUtility.interactable)
                return;
            string charges = string.Join("   ", plan.ExtraCost.Select((cost, slot) => $"#{slot + 1} ${cost}"));
            int total = plan.ExtraCost.Sum();
            Ask(previousUtility.HasValue ? UtilitySource : Localize($"战术投掷物 · {route.name}", $"Utility · {route.name}"),
                Localize($"分配库存 ×{plan.FromInventory}，其余由各自付款，新增花费 ${total}。\n{charges}\n仅加入草稿，开局时按最终清单扣款。",
                    $"Spares ×{plan.FromInventory}. Each player pays for the rest. Extra cost: ${total}.\n{charges}\nDraft only. Final orders are charged at round start."),
                Localize("加入草稿", "Add to draft"), () =>
                {
                    bool applied = plan.TryApply();
                    Refresh();
                    utilityHint.text = applied
                        ? Localize($"已加入草稿 · 新增花费 ${total}。采用清单后返回战术。", $"Added to draft · Extra cost ${total}. Use orders to return to tactics.")
                        : Localize("无法补齐，清单未变。", "Could not fill orders. Draft unchanged.");
                });
        }

        private void RenderStore()
        {
            int balance = draft.Wallets[buyer].Money;
            int start = draft.StartingMoney(buyer);
            var budget = LegacyOpeningFpsPresentation.Label(store, "Title");
            budget.supportRichText = true;
            budget.resizeTextForBestFit = true;
            budget.resizeTextMinSize = 14;
            budget.resizeTextMaxSize = 22;
            // Only the amounts carry markup. Nicknames can contain custom angle brackets.
            string buyerLabel = names[buyer]?.Replace('<', '＜').Replace('>', '＞');
            string funds = $"<color=#FDCE39>${start}</color>";
            string spent = $"<color=#E96667>${start - balance}</color>";
            string left = $"<color=#91C76B>${balance}</color>";
            budget.text = Localize(
                $"{buyerLabel}    预算 {funds}    花费 {spent}    余额 {left}",
                $"{buyerLabel}    Budget {funds}    Spent {spent}    Left {left}");
            var items = LegacyFpsEquipmentDraft.Store
                .Where(item => item.category == StoreCategories[storeCategory] && item.CanBuy(draft.Defense))
                .OrderBy(StorePosition).ToArray();
            if (items.Any(item => item.IsArmor && draft.CanEquipArmor(item, buyer) && draft.StorePrice(item, buyer) > balance))
                budget.text += Localize("    买不起护甲？点护甲查看哪笔订单可换人付", "    Short on armor funds? Click armor to see who can cover another order.");
            else if (items.Any(item => item.IsArmor))
                budget.text += Localize("    护甲仅限自购，其余装备可拖给队友", "    Buy your own armor. Drag other items to teammates.");
            else
                budget.text += Localize("    点击自购，拖给队友，右键代购", "    Click to buy, drag to give, right-click for team purchase.");
            PrepareRows(store, items.Length);
            for (int i = 0; i < items.Length; i++)
            {
                var item = items[i];
                var row = CreateRow(store, i);
                row.name = $"Store {item.name}";
                ShowListItem(row, item);
                var price = LegacyOpeningFpsPresentation.Label(row, "Text");
                int cost = draft.StorePrice(item, buyer);
                bool equipped = item.IsArmor && !draft.CanEquipArmor(item, buyer);
                row.GetComponent<Image>().color = equipped || balance >= cost
                    ? LegacyOpeningFpsRoundTacticsView.RowNormal : Unaffordable;
                price.text = equipped ? Localize("已穿戴", "Equipped") : $"${cost}";
                price.color = equipped ? new Color32(145, 199, 107, 255) :
                    balance >= cost ? new Color32(253, 206, 57, 255) : ShortPrice;
                BindItem(row, item.id, slot => draft.TryBuy(item.id, buyer, slot), ItemSource.Store);
            }
        }

        private void RenderInventory()
        {
            var hint = LegacyOpeningFpsPresentation.Label(inventory, "Title");
            hint.resizeTextForBestFit = true;
            hint.resizeTextMinSize = 14;
            hint.resizeTextMaxSize = 22;
            var orders = draft.Orders.Select((order, index) => (order, index))
                .Where(item => !LegacyFpsEquipmentDraft.Item(item.order.itemId).IsArmor &&
                    Math.Min(2, LegacyFpsEquipmentDraft.Item(item.order.itemId).Slot) == inventoryCategory)
                .ToArray();
            PrepareRows(inventory, orders.Length);
            hint.text = orders.Length == 0
                ? Localize("此分类暂无库存，可前往武器商店购买。", "No items in this category. Visit the store to buy equipment.")
                : Localize("拖给队友 · 右键取消分配，采购仍计费", "Drag to give · Right-click to unassign. Purchases still cost money.");
            for (int i = 0; i < orders.Length; i++)
            {
                var (order, index) = orders[i];
                var row = CreateRow(inventory, i);
                var item = LegacyFpsEquipmentDraft.Item(order.itemId);
                row.name = $"Inventory {item.name} {index}";
                ShowListItem(row, item);
                var holder = LegacyOpeningFpsPresentation.Label(row, "Text");
                holder.resizeTextForBestFit = true;
                holder.resizeTextMinSize = 12;
                holder.resizeTextMaxSize = 20;
                holder.supportRichText = false;
                holder.text = order.to >= 0 ? names[order.to] : Localize("未分配", "Unassigned");
                string origin = order.purchase
                    ? Localize($"付款人 {names[order.from]} · ${draft.PurchasePrice(index)}", $"Buyer: {names[order.from]} · ${draft.PurchasePrice(index)}")
                    : Localize($"原主 {names[order.from]}", $"Original owner: {names[order.from]}");
                BindItem(row, item.id, target => draft.TryAssign(index, target), ItemSource.Inventory,
                    purchased: order.purchase, sourceInfo: origin);
            }
        }

        private const int Columns = 5;
        private const int RowSpacing = 4;

        private static void PrepareRows(Transform group, int count)
        {
            var sample = group.Find("LineItem");
            sample.gameObject.SetActive(false);
            var scroll = group.Find("Scroll View").GetComponent<ScrollRect>();
            float stride = ((RectTransform)sample.GetChild(0)).rect.height + RowSpacing;
            float visible = scroll.viewport.rect.height;
            float height = Mathf.Max(visible, stride * ((count + Columns - 1) / Columns));
            scroll.StopMovement();
            scroll.content.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, height);
            // Keep the visible row on reassignment, including after removing the last item on it.
            var position = scroll.content.anchoredPosition;
            position.y = Mathf.Clamp(position.y, 0, height - visible);
            scroll.content.anchoredPosition = position;
        }

        private Transform CreateRow(Transform group, int index)
        {
            var content = group.Find("Scroll View/Viewport/Content");
            var row = (RectTransform)UnityEngine.Object.Instantiate(group.Find("LineItem").GetChild(0), content, false);
            row.anchorMin = row.anchorMax = new Vector2(0, 1);
            row.pivot = new Vector2(0, 1);
            row.anchoredPosition = new Vector2(8 + index % Columns * 267, -(index / Columns) * (row.rect.height + RowSpacing));
            row.gameObject.SetActive(true);
            rows.Add(row.gameObject);
            return row;
        }

        // CSUIBuyWeaponPlayerItem.Show uses silhouettes for empty slots, never draggable items.
        private static readonly Color EmptySlot = new(0, 0, 0, .349f);
        private static readonly Color Equipped = new(1, 1, 1, .349f);
        private static readonly Color Unaffordable = new(.788f, .18f, .137f, .302f);
        private static readonly Color32 ShortPrice = new(233, 102, 103, 255);

        // CSUIWeaponStoreItem._redTween uses a half-second 0 -> 1 -> 0 colour curve.
        // Run on the price itself so closing the shop or changing buyer stops it with the row.
        private static IEnumerator FlashShortfall(Text price)
        {
            double start = Time.unscaledTimeAsDouble;
            bool reachedPeak = false;
            while (true)
            {
                float elapsed = (float)(Time.unscaledTimeAsDouble - start);
                // A slow frame can cross the entire peak. Keep it visible for at least one frame.
                if (!reachedPeak && elapsed >= .25f)
                {
                    price.color = Color.red;
                    reachedPeak = true;
                }
                else if (elapsed >= .5f)
                    break;
                else
                {
                    float pulse = 1f - Mathf.Abs(elapsed * 4f - 1f);
                    price.color = Color.Lerp(ShortPrice, Color.red, Mathf.SmoothStep(0f, 1f, pulse));
                }
                yield return null;
            }
            price.color = ShortPrice;
        }

        private static Vector2 IconSize(LegacyFpsEquipmentItem item) =>
            new(item.Slot == 0 ? 246 : item.Slot == 1 ? 61 : 33, 46);

        private static void ShowListItem(Transform row, LegacyFpsEquipmentItem item)
        {
            var image = row.Find("Image").GetComponent<Image>();
            ShowItem(image, item.id);
            image.rectTransform.sizeDelta = IconSize(item);
            image.color = Equipped;
            var label = LegacyOpeningFpsPresentation.Label(row, "Owner/Owner");
            label.transform.parent.gameObject.SetActive(true);
            label.resizeTextForBestFit = true;
            label.resizeTextMinSize = 12;
            label.resizeTextMaxSize = SmallDisplay ? 24 : 20;
            label.text = ItemLabel(item);
        }

        private int[] AvailableBuyers(int current, int cost) => Enumerable.Range(0, players.Length)
            .Where(slot => slot != current && draft.Wallets[slot].Money >= cost)
            .OrderByDescending(slot => draft.Wallets[slot].Money).ToArray();

        private void ChooseBuyer(int[] payers, string heading, string accept, Func<int, string> quote, Action<int> apply)
        {
            int choice = 0;
            string NextPayer()
            {
                choice = (choice + 1) % payers.Length;
                return quote(payers[choice]);
            }
            Ask(heading, quote(payers[0]), accept, () => apply(payers[choice]), payers.Length > 1 ? NextPayer : null);
        }

        private void OfferArmorBudget(LegacyFpsEquipmentItem armor, int wearer, int cost, int missing, string heading)
        {
            if (!draft.CanEquipArmor(armor, wearer))
            {
                title.text = Localize("已有同级或更好的满值护甲", "Already wearing full armor of this tier or better.");
                return;
            }
            // Offer the smallest assigned purchase that frees enough cash. Never move the armor itself.
            int index = Enumerable.Range(0, draft.Orders.Count)
                .Where(i => draft.Orders[i].purchase && draft.Orders[i].from == wearer && draft.Orders[i].to >= 0 &&
                    !LegacyFpsEquipmentDraft.Item(draft.Orders[i].itemId).IsArmor && draft.PurchasePrice(i) >= missing)
                .OrderBy(i => draft.PurchasePrice(i)).DefaultIfEmpty(-1).First();
            int transfer = index < 0 ? 0 : draft.PurchasePrice(index);
            var payers = index < 0 ? Array.Empty<int>() : AvailableBuyers(wearer, transfer);
            if (payers.Length == 0)
            {
                title.text = heading + Localize(" · 护甲须自购，请核对采购或调整预算。",
                    " · Only the wearer can buy armor. Review orders or adjust your budget.");
                return;
            }
            var order = draft.Orders[index];
            string gear = ItemLabel(LegacyFpsEquipmentDraft.Item(order.itemId));
            int balance = draft.Wallets[wearer].Money + transfer - cost;
            string Quote(int payer)
            {
                int left = draft.Wallets[payer].Money - transfer;
                return Localize($"{names[payer]} 改付 {gear} 的 ${transfer}，余额 ${left}。装备仍归 {names[order.to]}。\n" +
                    $"{names[wearer]} 自购{ItemLabel(armor)}（${cost}），余额 ${balance}。确认两项变更？",
                    $"{names[payer]} pays ${transfer} for {gear} and has ${left} left. {names[order.to]} keeps it.\n" +
                    $"{names[wearer]} buys {ItemLabel(armor)} for ${cost} and has ${balance} left. Apply both changes?");
            }
            ChooseBuyer(payers, heading, Localize("改付并买甲", "Switch and buy armor"), Quote, payer =>
            {
                if (!draft.TryChangeBuyer(index, payer, armor.id))
                {
                    title.text = Localize("无法调整预算，清单未变。", "Cannot adjust the budget. Orders unchanged.");
                    return;
                }
                Refresh();
                title.text = Localize($"{names[payer]} 改付 {gear} · {names[wearer]} 自购{ItemLabel(armor)}，余额 ${balance}",
                    $"{names[payer]} pays for {gear} · {names[wearer]} buys {ItemLabel(armor)} and has ${balance} left");
            });
        }

        private void OfferTeamPurchase(LegacyFpsEquipmentItem item)
        {
            int recipient = buyer;
            int cost = draft.StorePrice(item, recipient);
            int missing = cost - draft.Wallets[recipient].Money;
            string heading = missing > 0
                ? Localize($"{names[recipient]} 还差 ${missing}", $"{names[recipient]} is ${missing} short")
                : Localize("队友代购", "Team purchase");
            if (item.IsArmor)
            {
                if (missing > 0)
                    OfferArmorBudget(item, recipient, cost, missing, heading);
                else
                    title.text = Localize("护甲只能为自己购买", "Armor must be bought by the wearer.");
                return;
            }
            string label = ItemLabel(item);
            if (item.Slot > 1 && draft.Orders.Count(order => order.to == recipient && order.itemId == item.id) >= item.Capacity)
            {
                title.text = Localize($"{names[recipient]} 的{label}已达携带上限（{item.Capacity}）",
                    $"{names[recipient]} · {label} limit reached ({item.Capacity})");
                return;
            }
            var payers = AvailableBuyers(recipient, cost);
            if (payers.Length == 0)
            {
                title.text = heading + Localize(" · 没有队友能支付这笔费用", " · No teammate can afford this purchase.");
                return;
            }
            string warning = "";
            for (int i = 0; item.Slot <= 1 && i < draft.Orders.Count; i++)
            {
                var order = draft.Orders[i];
                if (order.to != recipient || LegacyFpsEquipmentDraft.Item(order.itemId).Slot != item.Slot)
                    continue;
                warning = order.purchase
                    ? Localize($"\n原枪移回库存，仍计费 ${draft.PurchasePrice(i)}。", $"\nThe previous gun returns to inventory and still costs ${draft.PurchasePrice(i)}.")
                    : Localize("\n原枪将移回库存。", "\nThe previous gun returns to inventory.");
                break;
            }
            string Quote(int slot)
            {
                int left = draft.Wallets[slot].Money - cost;
                return Localize($"由 {names[slot]} 花 ${cost} 为 {names[recipient]} 购买 {label}？付款后余额 ${left}。",
                    $"Have {names[slot]} spend ${cost} on {label} for {names[recipient]}? Balance after purchase: ${left}.") + warning;
            }
            ChooseBuyer(payers, heading, Localize("确认代购", "Confirm purchase"), Quote,
                payer =>
                {
                    if (!draft.TryBuy(item.id, payer, recipient))
                    {
                        title.text = Localize("代购失败，清单未变", "Purchase failed. Orders unchanged.");
                        return;
                    }
                    Refresh();
                    title.text = Localize($"{names[payer]} 付款 ${cost} · {names[recipient]} 将获得 {label}",
                        $"{names[payer]} pays ${cost} · {names[recipient]} gets {label}");
                });
        }

        private static void ShowItem(Image image, int itemId)
        {
            sprites ??= Resources.LoadAll<Sprite>("UI/fps").ToDictionary(sprite => sprite.name);
            string name = LegacyFpsEquipmentDraft.Item(itemId)?.name;
            image.sprite = name == null ? null : sprites.GetValueOrDefault(name);
            image.color = image.sprite == null ? new Color(1, 1, 1, .08f) : Color.white;
            image.preserveAspect = true;
        }

        private enum ItemSource { Store, Inventory, Equipment }

        private int? DropRecipient(PointerEventData pointer)
        {
            var camera = pointer.pressEventCamera;
            for (int slot = 0; slot < players.Length; slot++)
                if (RectTransformUtility.RectangleContainsScreenPoint(players[slot], pointer.position, camera))
                    return slot;

            // CSUIBuyWeapon.EndDrag accepted a 6.5-unit radius with SimFPS's 23.1 orthographic
            // half-height. Measure in the original 1080p layout so the tolerance scales with the cards.
            var strip = (RectTransform)players[0].parent;
            var hit = pointer.pointerCurrentRaycast.gameObject;
            if ((hit != panel.gameObject && hit != strip.gameObject) ||
                !RectTransformUtility.ScreenPointToLocalPointInRectangle(strip, pointer.position, camera, out var point) ||
                point.y < strip.rect.yMin || point.y > strip.rect.yMax)
                return null;
            const float radius = 1080f * 6.5f / (2 * 23.1f);
            float closest = radius * radius;
            int? recipient = null;
            for (int slot = players.Length - 1; slot >= 0; slot--)
            {
                float distance = (point - (Vector2)players[slot].localPosition).sqrMagnitude;
                if (distance >= closest) continue;
                closest = distance;
                recipient = slot;
            }
            return recipient;
        }

        private void BindItem(Transform source, int itemId, Func<int, bool> move, ItemSource origin,
            int wearer = -1, bool purchased = false, string sourceInfo = null)
        {
            var trigger = GetOrAdd<EventTrigger>(source.gameObject);
            trigger.triggers.Clear();
            if (move == null)
            {
                // Empty equipment slots must not swallow clicks on the player's buyer card.
                trigger.enabled = false;
                return;
            }
            trigger.enabled = true;
            var item = LegacyFpsEquipmentDraft.Item(itemId);
            var listIcon = origin == ItemSource.Equipment ? null : source.Find("Image").GetComponent<Image>();
            bool AlreadyEquipped() => origin == ItemSource.Store && item.IsArmor && !draft.CanEquipArmor(item, buyer);
            int Shortfall() => origin == ItemSource.Store && !AlreadyEquipped()
                ? draft.StorePrice(item, buyer) - draft.Wallets[buyer].Money : 0;
            var background = origin == ItemSource.Equipment ? source.Find("Bg").GetComponent<Image>() : null;
            if (background != null)
            {
                background.sprite = source.GetComponent<Image>().sprite;
                background.raycastTarget = false;
                background.gameObject.SetActive(false);
            }
            void BindEvent(EventTriggerType type, Action<PointerEventData> handle)
            {
                var entry = new EventTrigger.Entry { eventID = type };
                entry.callback.AddListener(data => handle((PointerEventData)data));
                trigger.triggers.Add(entry);
            }
            int? Destination(PointerEventData pointer)
            {
                if (DropRecipient(pointer) is int recipient)
                    return recipient;
                if (origin != ItemSource.Equipment)
                    return null;
                var camera = pointer.pressEventCamera;
                if (RectTransformUtility.RectangleContainsScreenPoint(
                    (RectTransform)(storeOpen ? store : inventory), pointer.position, camera))
                    return -1;
                // CSUIBuyWeapon.EndDrag unassigned equipped gear below world Y = 0.
                // The original orthographic UI cameras centre that plane on their viewport.
                var viewport = camera != null ? camera.pixelRect : new Rect(0, 0, Screen.width, Screen.height);
                return viewport.Contains(pointer.position) && pointer.position.y <= viewport.center.y ? -1 : null;
            }
            Coroutine priceWarning = null;
            string previousTitle = null;
            // EventTrigger consumes wheel events before they reach the parent ScrollRect.
            if (origin != ItemSource.Equipment)
            {
                var scroll = source.GetComponentInParent<ScrollRect>();
                BindEvent(EventTriggerType.Scroll, pointer =>
                {
                    if (!pointer.dragging && !dragGhost.gameObject.activeSelf)
                        scroll.OnScroll(pointer);
                });
            }
            if (sourceInfo != null)
            {
                var hint = LegacyOpeningFpsPresentation.Label(inventory, "Title");
                string instructions = hint.text;
                BindEvent(EventTriggerType.PointerEnter, _ => hint.text = sourceInfo);
                BindEvent(EventTriggerType.PointerExit, _ =>
                {
                    if (source.gameObject.activeInHierarchy && hint.text == sourceInfo)
                        hint.text = instructions;
                });
            }
            bool OwnsDrag(PointerEventData pointer) =>
                previousTitle != null && dragOwner == (pointer.pointerId, pointer.button);
            void Drag(PointerEventData pointer)
            {
                if (!OwnsDrag(pointer))
                    return;
                if (RectTransformUtility.ScreenPointToWorldPointInRectangle((RectTransform)dragGhost.parent, pointer.position,
                    pointer.pressEventCamera, out var position))
                    dragGhost.position = position;
                var target = Destination(pointer);
                if (target == -1)
                    title.text = purchased
                        ? Localize("松开移回库存 · 仍计费", "Release to unassign · You still pay for this item")
                        : Localize("松开移回库存", "Release to unassign");
                else if (target is int slot && slot != wearer)
                    title.text = item.IsArmor && slot != buyer
                        ? Localize("护甲只能为自己购买", "Armor must be bought by the wearer.")
                        : Localize($"目标 · {names[slot]}", $"Target · {names[slot]}");
                else
                    title.text = origin == ItemSource.Equipment
                        ? Localize("拖给队友，或拖到屏幕下半部移回库存", "Drag to a teammate or drop in the lower half to unassign")
                        : previousTitle;
            }
            void Apply(int target)
            {
                if (move(target))
                {
                    Refresh();
                    string label = ItemLabel(item);
                    title.text = target < 0
                        ? purchased ? Localize($"{label} 已移回库存，仍计费", $"{label} unassigned. You still pay for it.")
                            : Localize($"{label} 已移回库存", $"{label} returned to inventory")
                        : Localize($"{names[target]} 将获得 {label}", $"{names[target]} will receive {label}");
                    return;
                }
                if (origin == ItemSource.Store && item.IsArmor && target != buyer)
                    title.text = Localize("护甲只能为自己购买", "Armor must be bought by the wearer.");
                else if (Shortfall() > 0)
                    title.text = Localize("付款人余额不足", "The buyer has insufficient funds.");
                else if (item.IsArmor)
                    title.text = Localize("已有同级或更好的满值护甲", "Already wearing full armor of this tier or better.");
                else
                    title.text = Localize("无法分配，请检查装备容量或采购清单", "Cannot assign. Check capacity and orders.");
            }
            BindEvent(EventTriggerType.BeginDrag, pointer =>
            {
                // The original shop accepts all three mouse buttons. Only the initiating
                // button may move or release the shared icon, and a drag is never a click.
                pointer.eligibleForClick = false;
                if (dragOwner.HasValue)
                    return;
                if (Shortfall() > 0)
                {
                    var price = source.Find("Text").GetComponent<Text>();
                    if (priceWarning != null)
                        price.StopCoroutine(priceWarning);
                    priceWarning = price.StartCoroutine(FlashShortfall(price));
                    title.text = Localize($"付款人还差 ${Shortfall()}", $"Buyer is ${Shortfall()} short");
                    title.text += item.IsArmor
                        ? Localize(" · 点击护甲查看哪笔订单可换人付", " · Click armor to check other orders")
                        : Localize(" · 点击查看代购", " · Click to check team funds");
                    return;
                }
                dragOwner = (pointer.pointerId, pointer.button);
                previousTitle = title.text;
                if (listIcon != null)
                    listIcon.color = EmptySlot;
                background?.gameObject.SetActive(true);
                var ghost = dragGhost.Find("Image").GetComponent<Image>();
                ghost.rectTransform.sizeDelta = IconSize(item);
                ShowItem(ghost, itemId);
                dragGhost.gameObject.SetActive(true);
                Drag(pointer);
            });
            BindEvent(EventTriggerType.Drag, Drag);
            BindEvent(EventTriggerType.EndDrag, pointer =>
            {
                if (!OwnsDrag(pointer))
                    return;
                dragOwner = null;
                dragGhost.gameObject.SetActive(false);
                if (listIcon != null)
                    listIcon.color = Equipped;
                background?.gameObject.SetActive(false);
                title.text = previousTitle;
                previousTitle = null;
                if (Destination(pointer) is int target && (origin != ItemSource.Equipment || target != wearer))
                    Apply(target);
            });
            BindEvent(EventTriggerType.PointerClick, pointer =>
            {
                if (pointer.dragging || dragOwner.HasValue)
                    return;
                if (AlreadyEquipped())
                {
                    title.text = Localize("已有同级或更好的满值护甲", "Already wearing full armor of this tier or better.");
                    return;
                }
                if (pointer.button == PointerEventData.InputButton.Right)
                {
                    if (origin == ItemSource.Store)
                        OfferTeamPurchase(item);
                    else
                        Apply(-1);
                }
                else if (pointer.button == PointerEventData.InputButton.Left && origin == ItemSource.Equipment)
                    SelectBuyer(wearer);
                else if (pointer.button == PointerEventData.InputButton.Left && Shortfall() > 0)
                    OfferTeamPurchase(item);
                else if (pointer.button == PointerEventData.InputButton.Left)
                    Apply(buyer);
            });
        }
    }
}
