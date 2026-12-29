#if ES2027_STANDALONE_CHECK && UNITY_STANDALONE_WIN && !UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using ESportsClub.Simulation;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace ESportsClub.Club
{
    public sealed partial class LegacyOpeningPreview
    {
        private static void DragEquipment(Transform source, Transform target)
        {
            Canvas.ForceUpdateCanvases();
            var camera = source.GetComponentInParent<Canvas>().worldCamera;
            Vector2 Center(Transform node) =>
                RectTransformUtility.WorldToScreenPoint(camera, node.TransformPoint(((RectTransform)node).rect.center));
            var input = new PointerEventData(EventSystem.current)
            {
                position = Center(source), pressPosition = Center(source), button = PointerEventData.InputButton.Left
            };
            var hits = new List<RaycastResult>();
            EventSystem.current.RaycastAll(input, hits);
            if (hits.Count == 0 || ExecuteEvents.GetEventHandler<IDragHandler>(hits[0].gameObject) != source.gameObject)
                throw new InvalidOperationException($"Cannot drag {source.name}, hit {hits.FirstOrDefault().gameObject?.name}.");
            input.pointerCurrentRaycast = input.pointerPressRaycast = hits[0];
            input.pointerDrag = source.gameObject;
            ExecuteEvents.Execute(source.gameObject, input, ExecuteEvents.beginDragHandler);
            input.dragging = true;
            input.position = Center(target);
            EventSystem.current.RaycastAll(input, hits);
            if (hits.Count == 0 || !hits[0].gameObject.transform.IsChildOf(target))
                throw new InvalidOperationException($"Cannot drop onto {target.name}, hit {hits.FirstOrDefault().gameObject?.name}.");
            input.pointerCurrentRaycast = hits[0];
            ExecuteEvents.Execute(source.gameObject, input, ExecuteEvents.dragHandler);
            ExecuteEvents.Execute(source.gameObject, input, ExecuteEvents.endDragHandler);
            Debug.Log($"Standalone pointer drag {source.name} to {target.name}");
        }

        private static IEnumerable ConfirmEquipmentOrder(Transform live, Transform tactics,
            Func<string, IEnumerable> capture, Action<bool, string> require)
        {
            ClickStandalone(tactics.Find("BuyTendency_Setting/Custom").GetComponent<Button>());
            yield return null;
            var shop = live.Find("FPS Custom Equipment/Panel");
            ClickStandalone(shop.Find("Switcher/BtnStore").GetComponent<Button>());
            yield return null;
            ClickStandalone(shop.Find("Player/Player5").GetComponent<Button>());
            ClickStandalone(shop.Find("Store/Group/Toggle (7)").GetComponent<Button>());
            yield return null;
            Transform Card(int n) => shop.Find("Player/Player" + n);
            string Name(int n) => Card(n).Find("name/nickName").GetComponent<Text>().text;
            int receiver = Enumerable.Range(1, 4).First(index =>
                !Card(index).Find("Other/Grenade/Flashbang1").GetComponent<EventTrigger>().enabled);
            string payer = Name(5), recipient = Name(receiver);
            int before = int.Parse(Card(5).Find("money/money").GetComponent<Text>().text.TrimStart('$'));
            var flash = shop.Find("Store/Scroll View/Viewport/Content/Store Flashbang");
            DragEquipment(flash, Card(receiver));
            yield return null;
            ClickStandalone(shop.Find("BtnConfirm").GetComponent<Button>());
            foreach (var step in capture("ShopAccepted")) yield return step;
            int price = LegacyFpsEquipmentDraft.Item(LegacyFpsEquipmentDraft.Flash).price;
            var preview = tactics.Find("Plan Preview").GetComponent<Text>();
            require(preview.text.Contains("$" + price) && preview.text.Contains(
                LegacyOpeningFpsRoundTacticsView.BuyPlanLabel(LegacyFpsBuyMode.Custom)),
                "Custom plan must include precisely the accepted order.");
            ClickStandalone(tactics.Find("Btn_Finish").GetComponent<Button>());
            var wallet = live.Find("Player 1-5/stat/M");
            var orders = wallet.Find("View purchases").GetComponent<Button>();
            float until = Time.realtimeSinceStartup + 8;
            while ((!orders.isActiveAndEnabled || !orders.IsInteractable() ||
                wallet.Find("txt_moneySpend").GetComponent<Text>().text != "-$" + price) &&
                Time.realtimeSinceStartup < until) yield return null;
            require(orders.isActiveAndEnabled && wallet.Find("txt_moneySpend").GetComponent<Text>().text == "-$" + price,
                "Live wallet must record the confirmed spend before opening the receipt.");
            foreach (var step in capture("ShopIssued")) yield return step;
            ClickStandalone(orders);
            foreach (var step in capture("ShopReceipt")) yield return step;
            var sheet = live.Find("FPS Purchase Receipt/Panel");
            require(sheet != null, "Open round 2 purchases from the live scoreboard.");
            string Read(string path) => sheet.Find(path).GetComponent<Text>().text;
            require(Read("Text").Contains(LegacyTitleGameSettings.Localize("第 2 回合", "Round 2")) &&
                Read("Lines/Buyer 0") == "5 · " + payer && Read("Lines/Cost 0") == "$" + price &&
                Read("Lines/Recipient 0") == receiver + " · " + recipient &&
                Read("Player/Player5/money/money") == "$" + (before - price),
                "Round receipt must preserve the buyer, recipient, price and remaining cash.");
            ClickStandalone(sheet.Find("BtnConfirm").GetComponent<Button>());
            yield return null;
            require(!live.Find("FPS Purchase Receipt"), "Return to the running match from purchases.");
        }

        private static IEnumerable InspectEquipmentShop(Transform shop, Func<string, IEnumerable> capture,
            Action<bool, string> require)
        {
            var panel = shop.Find("Panel");
            Transform Player(int slot) => panel.Find($"Player/Player{slot}");
            int Money(int slot) => int.Parse(Player(slot).Find("money/money").GetComponent<Text>().text.TrimStart('$'));
            int[] Balances() => Enumerable.Range(1, 5).Select(Money).ToArray();
            Button ButtonAt(string path) => panel.Find(path).GetComponent<Button>();
            void Click(string path) => ClickStandalone(ButtonAt(path));
            Transform[] Items(string tab) => panel.Find(tab + "/Scroll View/Viewport/Content").Cast<Transform>()
                .Where(row => row.gameObject.activeInHierarchy).ToArray();
            var start = Balances();
            Click("Switcher/BtnStore");
            yield return null;
            Click("Player/Player5");
            foreach (var step in capture("Store")) yield return step;
            bool defense = Player(5).Find("Other/Grenade/DefuseKit").gameObject.activeInHierarchy;
            string[] groups = { "Sniper", "Rifle", "SMG", "Pistol", "ShotGun", "LMG", "Item", "Grenade" };
            for (int i = 0; i < groups.Length; i++)
            {
                string path = i == 0 ? "Store/Group/Toggle" : $"Store/Group/Toggle ({i})";
                if (ButtonAt(path).IsInteractable()) Click(path);
                yield return null;
                var rows = Items("Store");
                var offered = LegacyFpsEquipmentDraft.Store.Where(item => item.category == groups[i] && item.CanBuy(defense));
                require(rows.Select(row => row.name).OrderBy(name => name)
                    .SequenceEqual(offered.Select(item => "Store " + item.name).OrderBy(name => name)) &&
                    rows.Length > 0 && !ButtonAt(path).IsInteractable(), "Wrong store category or side for " + groups[i]);
                if (i == 7)
                    require(rows.Select(row => row.name).SequenceEqual(new[]
                        { "Store HighExplosiveGrenade", "Store SmokeGrenade", "Store Flashbang" }),
                        "Keep the original grenade order.");
                if (i == 6)
                {
                    require(rows[0].name == (defense ? "Store DefuseKit" : "Store KevlarVest") &&
                        rows.Any(row => row.name == "Store DefuseKit") == defense, "Only CT can buy a kit.");
                    DragEquipment(rows.Single(row => row.name == "Store KevlarVest"), Player(1));
                    require(start.SequenceEqual(Balances()) && panel.Find("Text").GetComponent<Text>().text ==
                        LegacyTitleGameSettings.Localize("护甲只能为自己购买", "Armor must be bought by the wearer."),
                        "Armor must not transfer to a teammate.");
                }
                foreach (var step in capture("Store" + i)) yield return step;
            }

            const string flash = "Other/Grenade/Flashbang1";
            bool Equipped(int slot) => Player(slot).Find(flash).GetComponent<EventTrigger>().enabled;
            var empty = Enumerable.Range(1, 4).Where(slot => !Equipped(slot)).Take(2).ToArray();
            require(empty.Length == 2, "Two free utility slots required for a transfer.");
            int first = empty[0], next = empty[1];
            DragEquipment(Items("Store").Single(row => row.name == "Store Flashbang"), Player(first));
            int[] paid = start.ToArray();
            paid[4] -= LegacyFpsEquipmentDraft.Item(LegacyFpsEquipmentDraft.Flash).price;
            require(Equipped(first) && paid.SequenceEqual(Balances()), "Charge just the selected buyer.");
            foreach (var step in capture("Purchased")) yield return step;
            Click("Switcher/BtnWeapon");
            yield return null;
            foreach (var category in new[] { "TogglePrimary", "ToggleSecondary", "ToggleItem" })
            {
                string path = "Weapons/Toggles/" + category;
                if (ButtonAt(path).IsInteractable()) Click(path);
                foreach (var step in capture("Stock" + category)) yield return step;
            }
            Transform Purchased() => Items("Weapons").Last(row => row.name.StartsWith("Inventory Flashbang "));
            DragEquipment(Purchased(), Player(next));
            require(!Equipped(first) && Equipped(next) && paid.SequenceEqual(Balances()), "Reassign without repaying.");
            foreach (var step in capture("Transferred")) yield return step;
            DragEquipment(Player(next).Find(flash), panel.Find("Weapons"));
            require(!Equipped(next) && paid.SequenceEqual(Balances()) &&
                Purchased().Find("Text").GetComponent<Text>().text == LegacyTitleGameSettings.Localize("未分配", "Unassigned"),
                "Dragging equipment back to inventory must retain its cost.");
            foreach (var step in capture("Unassigned")) yield return step;
            Click("BtnReset");
            foreach (var step in capture("ShopReset")) yield return step;
            ClickStandalone(shop.Find("Equipment confirmation/Animation/btn/Accept").GetComponent<Button>());
            yield return null;
            require(start.SequenceEqual(Balances()) && !Equipped(first) && !Equipped(next) &&
                !ButtonAt("Weapons/Toggles/TogglePrimary").IsInteractable(), "Reset must restore wallets and filters.");
            foreach (var step in capture("ShopRestored")) yield return step;
        }
    }
}
#endif
