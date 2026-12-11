using System;
using System.Collections.Generic;
using System.Linq;
using ESportsClub.Simulation;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace ESportsClub.Club
{
    internal sealed partial class LegacyOpeningFpsRoundTacticsView
    {
        private Button customPurchase;
        private LegacyFpsEquipmentDraft customDraft;
        private bool customChanged;

        private void BindCustomPurchase(Button entry, LegacyOpeningLeague.LeagueTeam team)
        {
            customPurchase = entry;
            entry.gameObject.SetActive(true);
            LegacyOpeningFpsPresentation.Label(entry.transform, "Label").text = "自定义";
            entry.onClick.AddListener(() =>
            {
                customDraft ??= CreateEquipmentDraft();
                if (customDraft == null)
                    return;
                SelectEconomy(LegacyFpsBuyMode.Custom);
                customChanged = true;
                new LegacyOpeningFpsBuyWeaponView(root.transform.parent, team, customDraft);
            });
            if (simulation.GetPendingRoundPlan(0, openingRound)?.BuyMode == LegacyFpsBuyMode.Custom)
                customDraft = CreateEquipmentDraft();
        }

        private LegacyFpsEquipmentDraft CreateEquipmentDraft() => openingRound
            ? simulation.CreateOpeningEquipmentDraft(0) : simulation.CreateNextRoundEquipmentDraft(0);

        private bool SubmitRoundPlan(int tactic) =>
            openingRound
                ? simulation.TrySetOpeningRoundPlan(0, tactic, buyMode, buyMode == LegacyFpsBuyMode.Custom ? customDraft?.Orders : null)
                : simulation.TrySetNextRoundPlan(0, tactic, buyMode, buyMode == LegacyFpsBuyMode.Custom ? customDraft?.Orders : null);
    }

    internal sealed class LegacyOpeningFpsBuyWeaponView
    {
        private static readonly string[] StoreCategories = { "Sniper", "Rifle", "SMG", "Pistol", "ShotGun", "LMG", "Item", "Grenade" };
        private static readonly string[] StoreLabels = { "狙击枪", "步枪", "冲锋枪", "手枪", "霰弹枪", "机枪", "装备", "投掷物" };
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
        private readonly Transform store, inventory;
        private readonly RectTransform dragGhost;
        private readonly RectTransform[] players = new RectTransform[5];
        private readonly string[] names;
        private readonly LegacyFpsEquipmentDraft draft;
        private readonly List<GameObject> rows = new();
        private int buyer;
        private int storeCategory = 3, inventoryCategory;
        private bool storeOpen = true;

        internal LegacyOpeningFpsBuyWeaponView(Transform parent, LegacyOpeningLeague.LeagueTeam team, LegacyFpsEquipmentDraft draft)
        {
            this.draft = draft;
            names = team.Members.Take(5).Select(member => member.Draft.PlayerIdentity.Nickname).ToArray();
            root = LegacyOpeningFpsPresentation.Load("fps_buy_weapon", parent);
            root.name = "FPS Custom Equipment";
            root.SetActive(true);
            root.transform.SetAsLastSibling();
            var backdrop = root.GetComponent<Image>() ?? root.AddComponent<Image>();
            backdrop.color = new Color(0, 0, 0, .65f);
            var panel = root.transform.Find("Panel");
            LegacyOpeningFpsPresentation.Label(panel, "Text").text = "自定义装备";
            dragGhost = (RectTransform)panel.Find("TempItem");
            foreach (var graphic in dragGhost.GetComponentsInChildren<Graphic>(includeInactive: true))
                graphic.raycastTarget = false;
            dragGhost.gameObject.SetActive(false);
            dragGhost.SetAsLastSibling();
            store = panel.Find("Store");
            inventory = panel.Find("Weapons");
            Bind(panel, "BtnReset", "重置", () => { draft.Reset(); Refresh(); });
            Bind(panel, "BtnConfirm", "确认", () =>
            {
                root.SetActive(false);
                UnityEngine.Object.Destroy(root);
            });
            Bind(panel, "Switcher/BtnStore", "武器商店", () => { storeOpen = true; Refresh(); });
            Bind(panel, "Switcher/BtnWeapon", "武器库存", () => { storeOpen = false; Refresh(); });
            for (int slot = 0; slot < players.Length; slot++)
            {
                int index = slot;
                players[slot] = (RectTransform)panel.Find($"Player/Player{slot + 1}");
                LegacyOpeningFpsPresentation.Label(players[slot], "name/nickName").text = names[slot];
                var button = players[slot].GetComponent<Button>() ?? players[slot].gameObject.AddComponent<Button>();
                button.onClick.AddListener(() => { buyer = index; Refresh(); });
            }
            for (int i = 0; i < StoreCategories.Length; i++)
            {
                int index = i;
                Bind(store, i == 0 ? "Group/Toggle" : $"Group/Toggle ({i})", StoreLabels[i],
                    () => { storeCategory = index; Refresh(); });
            }
            Bind(inventory, "Toggles/TogglePrimary", "主武器", () => { inventoryCategory = 0; Refresh(); });
            Bind(inventory, "Toggles/ToggleSecondary", "副武器", () => { inventoryCategory = 1; Refresh(); });
            Bind(inventory, "Toggles/ToggleItem", "装备", () => { inventoryCategory = 2; Refresh(); });
            Refresh();
        }

        private static void Bind(Transform parent, string path, string label, Action click)
        {
            var child = parent.Find(path);
            child.GetComponentInChildren<Text>(includeInactive: true).text = label;
            child.GetComponent<Button>().onClick.AddListener(() => click());
        }

        private void Refresh()
        {
            store.gameObject.SetActive(storeOpen);
            inventory.gameObject.SetActive(!storeOpen);
            for (int i = 0; i < players.Length; i++)
            {
                int slot = i;
                var node = players[slot];
                node.GetComponent<Button>().interactable = slot != buyer;
                var wallet = draft.Wallets[slot];
                LegacyOpeningFpsPresentation.Label(node, "money/money").text = $"${wallet.Money}";
                var armor = node.Find("Other/Armor/Armor").GetComponent<Image>();
                ShowItem(armor, wallet.Armor <= 0 ? 0 : wallet.Helmet ? LegacyFpsEquipmentDraft.Helmet : LegacyFpsEquipmentDraft.Vest);
                foreach (var (path, itemSlot, ordinal) in EquipmentPaths)
                {
                    var source = node.Find(path);
                    var entry = draft.Orders.Select((order, index) => (order, index))
                        .Where(item => item.order.to == slot && LegacyFpsEquipmentDraft.Item(item.order.itemId).Slot == itemSlot)
                        .Skip(ordinal).FirstOrDefault();
                    ShowItem(source.GetComponent<Image>(), entry.order.itemId);
                    BindItem(source, entry.order.itemId, entry.order.itemId == 0 ? null : target => draft.TryAssign(entry.index, target), drop: true);
                }
            }
            foreach (var old in rows)
            {
                old.SetActive(false);
                UnityEngine.Object.Destroy(old);
            }
            rows.Clear();
            if (storeOpen)
                RenderStore();
            else
                RenderInventory();
        }

        private void RenderStore()
        {
            int balance = draft.Wallets[buyer].Money;
            int start = draft.StartingMoney(buyer);
            LegacyOpeningFpsPresentation.Label(store, "Title").text = $"{names[buyer]}    预算 ${start}    花费 ${start - balance}    余额 ${balance}";
            var items = LegacyFpsEquipmentDraft.Store.Where(item => item.category == StoreCategories[storeCategory] && item.CanBuy(draft.Defense)).ToArray();
            for (int i = 0; i < items.Length; i++)
            {
                var item = items[i];
                var row = CreateRow(store, i, items.Length);
                row.name = $"Store {item.name}";
                ShowItem(row.Find("Image").GetComponent<Image>(), item.id);
                var price = LegacyOpeningFpsPresentation.Label(row, "Text");
                int cost = draft.StorePrice(item, buyer);
                price.text = $"${cost}";
                price.color = balance >= cost ? Color.white : new Color32(233, 102, 103, 255);
                LegacyOpeningFpsPresentation.Label(row, "Owner/Owner").text = item.name;
                BindItem(row, item.id, slot => draft.TryBuy(item.id, buyer, slot), drop: false);
            }
        }

        private void RenderInventory()
        {
            LegacyOpeningFpsPresentation.Label(inventory, "Title").text = "拖动装备分配给队友";
            var orders = draft.Orders.Select((order, index) => (order, index))
                .Where(item => !LegacyFpsEquipmentDraft.Item(item.order.itemId).IsArmor &&
                    Math.Min(2, LegacyFpsEquipmentDraft.Item(item.order.itemId).Slot) == inventoryCategory)
                .ToArray();
            for (int i = 0; i < orders.Length; i++)
            {
                var (order, index) = orders[i];
                var row = CreateRow(inventory, i, orders.Length);
                var item = LegacyFpsEquipmentDraft.Item(order.itemId);
                row.name = $"Inventory {item.name} {index}";
                ShowItem(row.Find("Image").GetComponent<Image>(), item.id);
                LegacyOpeningFpsPresentation.Label(row, "Text").text = order.purchase ? $"购自 {names[order.from]}" : names[order.from];
                LegacyOpeningFpsPresentation.Label(row, "Owner/Owner").text = order.to >= 0 ? names[order.to] : "未分配";
                BindItem(row, item.id, target => draft.TryAssign(index, target), drop: true);
            }
        }

        private Transform CreateRow(Transform group, int index, int count)
        {
            var sample = group.Find("LineItem");
            sample.gameObject.SetActive(false);
            var content = (RectTransform)group.Find("Scroll View/Viewport/Content");
            content.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, Mathf.Max(350, 135 * ((count + 4) / 5)));
            var row = (RectTransform)UnityEngine.Object.Instantiate(sample.GetChild(0), content, false);
            row.anchorMin = row.anchorMax = new Vector2(0, 1);
            row.pivot = new Vector2(0, 1);
            row.anchoredPosition = new Vector2(8 + index % 5 * 267, -index / 5 * 135);
            row.gameObject.SetActive(true);
            rows.Add(row.gameObject);
            return row;
        }

        private static void ShowItem(Image image, int itemId)
        {
            sprites ??= Resources.LoadAll<Sprite>("UI/fps").ToDictionary(sprite => sprite.name);
            string name = LegacyFpsEquipmentDraft.Item(itemId)?.name;
            image.sprite = name == null ? null : sprites.GetValueOrDefault(name);
            image.color = image.sprite == null ? new Color(1, 1, 1, .08f) : Color.white;
            image.preserveAspect = true;
        }

        private void BindItem(Transform source, int itemId, Func<int, bool> move, bool drop)
        {
            var trigger = source.GetComponent<EventTrigger>() ?? source.gameObject.AddComponent<EventTrigger>();
            trigger.triggers.Clear();
            if (move == null)
                return;
            void BindEvent(EventTriggerType type, Action<PointerEventData> handle)
            {
                var entry = new EventTrigger.Entry { eventID = type };
                entry.callback.AddListener(data => handle((PointerEventData)data));
                trigger.triggers.Add(entry);
            }
            void Drag(PointerEventData pointer)
            {
                if (RectTransformUtility.ScreenPointToWorldPointInRectangle((RectTransform)dragGhost.parent, pointer.position,
                    pointer.pressEventCamera, out var position))
                    dragGhost.position = position;
            }
            BindEvent(EventTriggerType.BeginDrag, pointer =>
            {
                ShowItem(dragGhost.Find("Image").GetComponent<Image>(), itemId);
                dragGhost.gameObject.SetActive(true);
                Drag(pointer);
            });
            BindEvent(EventTriggerType.Drag, Drag);
            BindEvent(EventTriggerType.EndDrag, pointer =>
            {
                dragGhost.gameObject.SetActive(false);
                for (int slot = 0; slot < players.Length; slot++)
                    if (RectTransformUtility.RectangleContainsScreenPoint(players[slot], pointer.position, pointer.pressEventCamera))
                    {
                        if (move(slot))
                            Refresh();
                        return;
                    }
                if (drop && pointer.position.y <= 0 && move(-1))
                    Refresh();
            });
            BindEvent(EventTriggerType.PointerClick, pointer =>
            {
                if (pointer.button == PointerEventData.InputButton.Right && drop ? move(-1) : move(buyer))
                    Refresh();
            });
        }
    }
}
