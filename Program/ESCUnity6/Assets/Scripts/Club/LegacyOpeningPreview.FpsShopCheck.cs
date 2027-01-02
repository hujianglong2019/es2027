#if ES2027_STANDALONE_CHECK && UNITY_STANDALONE_WIN && !UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using ESportsClub.Simulation;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace ESportsClub.Club
{
    public sealed partial class LegacyOpeningPreview
    {
        private IEnumerator InspectFpsSpareShop(Func<string, Button> button, Func<string, string> snapshot,
            Action<bool, string> require)
        {
            while (button("Enter Career Game") == null) yield return null;
            yield return null;
            careerMenu.Hide();
            var source = CreateShopClub();
            var roster = source.AllPlayerMembers.ToArray();
            var edits = roster.Select(member => new LegacyOpeningLeague.PlayerEdit(member.Draft.PlayerIdentity)).ToArray();
            for (int slot = 0; slot < 5; slot++)
            {
                var old = edits[slot];
                string nick = LegacyTitleGameSettings.Localize("东部精英联赛第一支战队突击手", "NorthernChampionshipSquadWinger") + (slot + 1);
                edits[slot] = new LegacyOpeningLeague.PlayerEdit(nick, old.FirstName, old.LastName, old.Nation, old.CustomFigure);
            }
            require(source.ApplyCurrentPlayerEdits(roster, edits, out _) == LegacyOpeningLeague.PlayerEditRejection.None,
                "Apply distinct player names with the same prefix.");
            var cash = Enumerable.Repeat(new LegacyFpsEquipmentDraft.Wallet { Money = 800 }, 5).ToArray();
            var last = new LegacyFpsEquipmentDraft(false, cash, Array.Empty<LegacyFpsEquipmentOrder>());
            require(last.TryBuy(402, 3, 4), "Previous round P250 bought by #4 for #5.");
            var receipt = new LegacyFpsPurchaseReceipt(2, last);
            var draft = new LegacyFpsEquipmentDraft(false, cash, new[]
            {
                new LegacyFpsEquipmentOrder(402, 2, 2, false),
                new LegacyFpsEquipmentOrder(405, 4, 4, false)
            });
            require(draft.TryAssign(0, -1) && draft.TryBuy(402, 0, 0) && draft.TryBuy(401, 1, 1),
                "Start with a spare P250, a kept Glock and two new pistols.");
            bool accepted = false;
            _ = new LegacyOpeningFpsBuyWeaponView(transform, source.PlayerTeam, draft, false,
                saved => accepted = saved, receipt, default, false, null);
            yield return null;
            var shop = transform.Find("FPS Custom Equipment");
            var panel = shop.Find("Panel");
            void Click(Transform root, string path) => ClickStandalone(root.Find(path).GetComponent<Button>());
            Transform Orders() => shop.Find("Purchase review/Orders");
            Transform Lines() => shop.Find("FPS Purchase Receipt/Panel/Lines");
            IEnumerable Page(string page)
            {
                yield return null;
                Canvas.ForceUpdateCanvases();
                foreach (var step in WaitForScreen(snapshot("FpsSpareShop" + page))) yield return step;
            }
            bool Balances(params int[] balances) => draft.Wallets.Select(w => w.Money).SequenceEqual(balances);
            int Gun(int holder) => draft.Orders[draft.AssignedGun(holder, 1)].itemId;
            Click(panel, "Weapons/Toggles/ToggleSecondary");
            IEnumerable CheckNames(Transform sheet, string page)
            {
                string[] labels = new string[5];
                for (int i = 0; i < 5; i++)
                {
                    var name = sheet.Find($"Player/Player{i + 1}/name/nickName").GetComponent<Text>();
                    labels[i] = name.text;
                    require(name.text.EndsWith((i + 1).ToString()) &&
                        name.cachedTextGenerator.characterCountVisible >= name.text.Length,
                        $"The distinguishing suffix must fit. {page} #{i + 1} {name.text}");
                }
                require(labels.Distinct().Count() == 5, "Identify all five abbreviated players.");
                var title = sheet.Find("Text").GetComponent<Text>();
                string original = title.text;
                var card = sheet.Find("Player/Player5");
                var pointer = DraftPointerAt(card.Find("name/nickName"));
                var hit = pointer.pointerCurrentRaycast.gameObject;
                require(hit != null && ExecuteEvents.GetEventHandler<IPointerEnterHandler>(hit) == card.gameObject,
                    "Hover the fifth player's card to reveal the full name.");
                ExecuteEvents.Execute(card.gameObject, pointer, ExecuteEvents.pointerEnterHandler);
                foreach (var step in Page(page)) yield return step;
                require(title.text.Contains(edits[4].Nickname) &&
                    title.cachedTextGenerator.characterCountVisible >= title.text.Length,
                    "Read the whole name in the heading.");
                ExecuteEvents.Execute(card.gameObject, pointer, ExecuteEvents.pointerExitHandler);
                require(title.text == original, "Restore shop instructions on pointer exit.");
            }
            foreach (var step in Page("Loadout")) yield return step;
            var weapon = panel.Find("Player/Player1/Other/Secondary/Weapon");
            var ordersBefore = draft.Orders.ToArray();
            int purchase = draft.AssignedGun(0, 1);
            DragEquipment(weapon, panel.Find("BtnReset"));
            require(draft.Orders.SequenceEqual(ordersBefore), "Dropping above the cards must not remove the pistol.");
            // The five original 266-wide cards have 14-unit gaps. Use real blank panel hits,
            // both inside one receiver's radius and beyond the reach of either adjacent card.
            Vector2 Gap(int player, int edge, float height)
            {
                var card = (RectTransform)panel.Find($"Player/Player{player}");
                var point = new Vector2(edge * (card.rect.width * .5f + 4), height);
                return RectTransformUtility.WorldToScreenPoint(card.GetComponentInParent<Canvas>().worldCamera,
                    card.TransformPoint(point));
            }
            DragEquipment(weapon, panel, Gap(3, -1, 100));
            require(draft.Orders.SequenceEqual(ordersBefore), "A distant gap must not transfer or unassign the gun.");
            DragEquipment(weapon, panel, Gap(3, -1, 54), () =>
            {
                var receiver = panel.Find("Player/Player3/name/nickName").GetComponent<Text>().text;
                require(panel.Find("TempItem").gameObject.activeSelf && panel.Find("Text").GetComponent<Text>().text ==
                    LegacyTitleGameSettings.Localize($"目标 · {receiver}", $"Target · {receiver}") &&
                    draft.Orders.SequenceEqual(ordersBefore), "Preview the gap recipient before releasing the gun.");
            }, PointerEventData.InputButton.Right);
            foreach (var step in Page("GapTransfer")) yield return step;
            require(draft.AssignedGun(0, 1) < 0 && draft.AssignedGun(2, 1) == purchase &&
                draft.Orders[purchase].from == 0 && Balances(500, 100, 800, 800, 800),
                "Give the pistol to the adjacent player without changing who pays.");
            DragEquipment(panel.Find($"Weapons/Scroll View/Viewport/Content/Inventory P250 {purchase}"),
                panel, Gap(1, 1, 54), button: PointerEventData.InputButton.Middle);
            yield return null;
            require(draft.Orders.SequenceEqual(ordersBefore) && Balances(500, 100, 800, 800, 800),
                "Return the assigned inventory item through the opposite edge.");
            var footer = panel.Find("BtnConfirm");
            var drop = DraftPointerAt(footer);
            require(!RectTransformUtility.RectangleContainsScreenPoint((RectTransform)panel.Find("Weapons"),
                drop.position, drop.enterEventCamera), "Exercise the lower drop zone outside the inventory.");
            DragEquipment(weapon, footer);
            foreach (var step in Page("FooterDrop")) yield return step;
            require(!accepted && draft.AssignedGun(0, 1) < 0 && draft.Orders[purchase].to == -1 &&
                draft.UnassignedSpend == 300 && Balances(500, 100, 800, 800, 800) &&
                panel.Find("Review orders/Text").GetComponent<Text>().text.Contains("$300"),
                "Dropping on the footer must unassign the P250 without confirming or refunding it.");
            DragEquipment(panel.Find($"Weapons/Scroll View/Viewport/Content/Inventory P250 {purchase}"),
                panel.Find("Player/Player1"));
            yield return null;
            require(draft.Orders.SequenceEqual(ordersBefore) && draft.UnassignedSpend == 0 &&
                Balances(500, 100, 800, 800, 800), "Return the same pistol to its owner without a second charge.");
            ClickFpsStoreItem(weapon, require, PointerEventData.InputButton.Right);
            yield return null;
            require(draft.Orders[purchase].to == -1 && draft.UnassignedSpend == 300 && !panel.Find("TempItem").gameObject.activeSelf,
                "A right-click without dragging must still unassign the purchased pistol.");
            DragEquipment(panel.Find($"Weapons/Scroll View/Viewport/Content/Inventory P250 {purchase}"),
                panel.Find("Player/Player1"), button: PointerEventData.InputButton.Right);
            yield return null;
            require(draft.Orders.SequenceEqual(ordersBefore) && Balances(500, 100, 800, 800, 800),
                "Right-dragging inventory assigns once and does not fire the unassign shortcut.");
            foreach (var step in CheckNames(panel, "FullName")) yield return step;
            Click(panel, "Swap guns");
            foreach (var step in Page("Partners")) yield return step;
            CheckOrderCards(shop, require, "Swap");
            foreach (var step in CheckNames(Orders().parent, "OrderName")) yield return step;
            require(!Orders().Find("Swap 0").GetComponent<Button>().interactable &&
                !Orders().Find("Swap 2").GetComponent<Button>().interactable, "Do not swap with self or empty slot.");
            Click(Orders(), "Swap 1");
            foreach (var step in Page("Swapped")) yield return step;
            require(Gun(0) == 401 && Gun(1) == 402 && Balances(500, 100, 800, 800, 800),
                "Swap guns without swapping the charges.");
            // Use the cards for payment and assignment, then restore the exact
            // draft through the order buttons before continuing to the frozen receipt.
            var swapped = draft.Orders.ToArray();
            Click(Orders(), "Change buyer 0");
            foreach (var step in Page("CardBuyer")) yield return step;
            CheckOrderCards(shop, require, "Pay");
            Click(Orders().parent, "Player/Player4");
            yield return null;
            require(Balances(800, 100, 800, 500, 800) && Gun(1) == 402 && draft.Orders[draft.AssignedGun(1, 1)].from == 3,
                "A new buyer pays for the same P250 without taking it.");
            Click(Orders(), "Assign 0");
            foreach (var step in Page("CardRecipient")) yield return step;
            CheckOrderCards(shop, require, "Give");
            Click(Orders().parent, "Player/Player3");
            foreach (var step in Page("CardAssigned")) yield return step;
            CheckOrderCards(shop, require);
            require(Balances(800, 100, 800, 500, 800) && Gun(2) == 402 && draft.AssignedGun(1, 1) < 0 &&
                draft.Orders[draft.AssignedGun(2, 1)].from == 3, "Giving the paid pistol must leave both balances untouched.");
            Click(Orders(), "Assign 0");
            yield return null;
            Click(Orders(), "Give 1");
            yield return null;
            Click(Orders(), "Change buyer 0");
            yield return null;
            Click(Orders(), "Pay 0");
            yield return null;
            Click(Orders().parent, "Player/Player5");
            yield return null;
            require(!Orders().parent.Find("Player/Player5").GetComponent<Button>().interactable &&
                !panel.Find("Player/Player5").GetComponent<Button>().interactable && swapped.SequenceEqual(draft.Orders),
                "Outside an assignment a card selects the shop player without moving a gun.");
            Click(Orders().parent, "Player/Player1");
            yield return null;
            require(swapped.SequenceEqual(draft.Orders) && Balances(500, 100, 800, 800, 800),
                "The cards and the existing action buttons must operate on one draft.");
            Click(Orders(), "Back");
            yield return null;
            require(panel.Find("BtnReset").GetComponent<Button>().IsInteractable() &&
                !panel.Find("Player/Player1").GetComponent<Button>().interactable, "Restore the selected player and shop input.");
            Click(panel, "Previous purchases");
            foreach (var step in Page("Previous")) yield return step;
            foreach (var step in CheckNames(Lines().parent, "ReceiptName")) yield return step;
            Click(Lines(), "Spares 0");
            foreach (var step in Page("Spare")) yield return step;
            Click(Lines(), "Assign spare 0");
            foreach (var step in Page("Issued")) yield return step;
            require(Gun(4) == 402 && draft.Orders[1].to == -1 && Balances(500, 100, 800, 800, 800) &&
                receipt.Orders.Count == 1 && receipt.Spent(3) == 300 && receipt.Orders[0].to == 4,
                "Use unassigned stock. Return the displaced gun and preserve last round's charge.");
            Click(Orders(), "Back");
            yield return null;
            Click(panel, "Switcher/BtnStore");
            yield return null;
            Click(panel, "Store/Group/Toggle (6)");
            yield return null;
            var vest = panel.Find("Store/Scroll View/Viewport/Content/Store KevlarVest");
            Transform Dialog() => shop.Find("Equipment confirmation/Animation");
            ClickFpsStoreItem(vest, require);
            foreach (var step in Page("Budget")) yield return step;
            Click(Dialog(), "btn/Cancel");
            yield return null;
            require(Balances(500, 100, 800, 800, 800) && draft.Wallets[0].Armor == 0, "Discard both changes.");
            ClickFpsStoreItem(vest, require);
            yield return null;
            Click(Dialog(), "btn/Next buyer");
            foreach (var step in Page("Alternate")) yield return step;
            Click(Dialog(), "btn/Accept");
            foreach (var step in Page("Armored")) yield return step;
            require(Balances(150, 100, 800, 500, 800) && draft.Wallets[0].Armor == 100 &&
                draft.Wallets.Skip(1).All(w => w.Armor == 0) && draft.Orders[draft.AssignedGun(1, 1)].from == 3 &&
                Gun(0) == 401 && Gun(1) == 402 && Gun(4) == 402, "Only move the P250 payment. Wearer buys vest.");
            Click(panel, "Review orders");
            foreach (var step in Page("Final")) yield return step;
            Click(Orders(), "Accept");
            yield return null;
            require(!accepted && Dialog() != null, "Warn before leaving the original P250 owner unarmed.");
            foreach (var step in Page("Empty")) yield return step;
            Click(Dialog(), "btn/Accept");
            yield return null;
            require(accepted && Balances(150, 100, 800, 500, 800), "Apply the draft only once.");
            CheckSpareShopMatch(source, draft, require);
            foreach (var step in InspectResumedShop(source, Page, require)) yield return step;
            foreach (var step in InspectReviewShop(source, Page, require)) yield return step;
            Debug.Log("Checked FPS swap, spare, armor transfer and buyer switch. Spend 1650.");
        }

        private IEnumerable InspectReviewShop(LegacyOpeningLeague source, Func<string, IEnumerable> capture,
            Action<bool, string> require)
        {
            const int seed = 102729, map = LegacyFpsBattlefield.DefaultMapId;
            var fixture = source.GetNextPlayerFixture(source.OpeningDate, _ => false);
            var (first, second) = source.GetFpsLineups(fixture);
            LegacyFpsMatchFrame final = null;
            var viewer = new LegacyOpeningFpsSpectatorView(transform, source, fixture, first, second,
                seed, map, frame => final = frame, () => { });
            var hud = transform.Find("FPS Spectator");
            const string review = "FPS Round Review/", tactics = "FPS Round Tactics/";
            Transform Shop() => hud.Find("FPS Custom Equipment/Panel");
            void Click(string path) => ClickStandalone(hud.Find(path).GetComponent<Button>());
            Button Control(string path) => Shop().Find(path).GetComponent<Button>();
            void Press(string path) => ClickStandalone(Control(path));
            ScrollRect Inventory() => Shop().Find("Weapons/Scroll View").GetComponent<ScrollRect>();
            int Cash(int index) => int.Parse(Shop().Find($"Player/Player{index}/money/money").GetComponent<Text>().text.TrimStart('$'));
            void FinishRound(int round)
            {
                for (int step = 0; step < 64 && !viewer.ReviewingRound; step++)
                    viewer.Advance(3f);
                require(viewer.ReviewingRound && viewer.DisplayedRound.Round == round, "Reach review " + round);
            }
            try
            {
                yield return null;
                foreach (var step in InspectFastCombat(viewer, hud, capture, require)) yield return step;
                FinishRound(1);
                yield return null;
                Click(review + "Btn_Setting");
                yield return null;
                Click(tactics + "BuyTendency_Setting/Custom");
                yield return null;
                Press("Switcher/BtnStore");
                yield return null;
                Press("Store/Group/Toggle (7)");
                yield return null;
                // Fill three rows with real orders so a wheel event over an item can move the inventory.
                var before = Enumerable.Range(1, 5).Select(Cash).ToArray();
                for (int number = 1; number <= 5; number++)
                {
                    if (number > 1)
                    {
                        Press($"Player/Player{number}");
                        yield return null;
                    }
                    var card = Shop().Find($"Player/Player{number}");
                    foreach (var (item, slot) in new[] { ("Flashbang", "Flashbang1"), ("SmokeGrenade", "Smoke"),
                        ("HighExplosiveGrenade", "HighExplosiveGrenade") })
                    {
                        if (card.Find("Other/Grenade/" + slot).GetComponent<EventTrigger>().enabled)
                            continue;
                        DragEquipment(Shop().Find("Store/Scroll View/Viewport/Content/Store " + item), card);
                        yield return null;
                    }
                }
                var after = Enumerable.Range(1, 5).Select(Cash).ToArray();
                Press("Switcher/BtnWeapon");
                yield return null;
                Press("Weapons/Toggles/ToggleItem");
                yield return null;
                var list = Inventory();
                var items = list.content.Cast<Transform>().Where(row => row.gameObject.activeInHierarchy).ToArray();
                require(items.Length >= 15 && list.verticalScrollbar.gameObject.activeInHierarchy, "Build a scrollable utility list.");
                var wheel = DraftPointerAt(items[0]);
                var hit = wheel.pointerCurrentRaycast.gameObject;
                require(hit && ExecuteEvents.GetEventHandler<IScrollHandler>(hit) == items[0].gameObject,
                    "Reach a utility card through the inventory viewport.");
                wheel.scrollDelta = Vector2.down;
                ExecuteEvents.ExecuteHierarchy(hit, wheel, ExecuteEvents.scrollHandler);
                yield return null;
                float offset = list.content.anchoredPosition.y;
                require(offset > 1, "Scroll the list before saving.");
                Press("BtnConfirm");
                yield return null;
                Click(tactics + "Btn_Back");
                yield return null;
                Click(review + "Btn_Setting");
                foreach (var step in capture("ReviewShop")) yield return step;
                require(Shop().gameObject.activeInHierarchy && !hud.Find("FPS Round Tactics").gameObject.activeSelf &&
                    !Control("Player/Player5").interactable && !Control("Weapons/Toggles/ToggleItem").interactable &&
                    !Control("Store/Group/Toggle (7)").interactable && Mathf.Abs(Inventory().content.anchoredPosition.y - offset) < .1f &&
                    Enumerable.Range(1, 5).Select(Cash).SequenceEqual(after),
                    "One settings click must recover the saved buyer, filters, scrolled inventory and balances.");
                Press("Back to tactics");
                yield return null;
                Click(tactics + "Btn_Finish");
                yield return null;
                viewer.Advance(.25f);
                var receipt = viewer.DisplayedRound.RoundReceipt(0);
                require(viewer.DisplayedRound.Round == 2 && receipt != null && Enumerable.Range(0, 5).All(slot =>
                    receipt.Spent(slot) == before[slot] - after[slot] && receipt.Wallet(slot).Money == after[slot]),
                    "Apply the reopened buy exactly once when round two starts.");
                FinishRound(2);
                yield return null;
                Click(review + "Btn_Setting");
                yield return null;
                require(!Shop() && hud.Find("FPS Round Tactics").gameObject.activeInHierarchy,
                    "The next review must open tactics without reusing the previous custom order.");
                Click(tactics + "BuyTendency_Setting/Custom");
                foreach (var step in capture("FreshShop")) yield return step;
                require(!Control("Player/Player1").interactable && !Control("Switcher/BtnWeapon").interactable &&
                    !Control("Weapons/Toggles/TogglePrimary").interactable && !Control("Store/Group/Toggle (1)").interactable &&
                    Mathf.Abs(Inventory().content.anchoredPosition.y) < .1f, "Reset buyer, filters and scroll position next round.");
                foreach (var step in InspectArmorRepricing(viewer, hud, capture, require)) yield return step;
                var armorReceipt = viewer.DisplayedRound.RoundReceipt(0);
                Click("Btn_Finish");
                for (int step = 0; step < 220 && final == null; step++)
                    viewer.Advance(2f);
                require(final?.WinnerSide != null, "Finish the live match with the two manually purchased loadouts.");
                var team = source.GetMatchTeam(fixture.Team1Id);
                var opponent = source.GetMatchTeam(fixture.Team2Id);
                var recording = viewer.CaptureReplay(team, opponent);
                require(source.TryRecordFpsMatch(fixture, seed, final.FirstScore, final.SecondScore, map, recording,
                    LegacyOpeningFpsScorecard.Capture(final, team, opponent)), "Settle the shop fixture with its replay.");
                CheckShopManagerRestart(source, fixture, recording, armorReceipt, require);
            }
            finally
            {
                viewer.Dispose();
            }
        }

        // One FpsSpareShop phase per test process. Keep this slot outside the manager's slot list.
        private static readonly string ShopProcess = Guid.NewGuid().ToString("N");

        private static void CheckShopManagerRestart(LegacyOpeningLeague source, LegacyOpeningLeague.PlayerFixture fixture,
            LegacyOpeningFpsReplay recording, LegacyFpsPurchaseReceipt armor, Action<bool, string> require)
        {
            const string file = "manager.json", label = "FpsSpareShop-";
            require(Application.productName.StartsWith("ESCUnity6-Test-", StringComparison.Ordinal) &&
                Guid.TryParse(Application.buildGUID, out var build) && build != Guid.Empty, "Require an isolated Win64 build.");
            string directory = Path.Combine(Application.persistentDataPath, label + Application.buildGUID);
            string path = Path.Combine(directory, file);
            require(!Directory.Exists(directory) || (File.GetAttributes(directory) & FileAttributes.ReparsePoint) == 0,
                "The private shop fixture must stay in the test profile.");
            bool reopening = File.Exists(path);
            if (!reopening)
                new LegacyOpeningSave(directory, file).WriteNamed(source.CaptureCheckpoint(fixture.Date), label + ShopProcess);
            require((File.GetAttributes(path) & FileAttributes.ReparsePoint) == 0, "Reject redirected shop slots.");
            byte[] original = File.ReadAllBytes(path);
            var checkpoint = new LegacyOpeningSave(directory, file).Load();
            require(checkpoint?.saveName != null && checkpoint.saveName.StartsWith(label, StringComparison.Ordinal) &&
                Guid.TryParseExact(checkpoint.saveName.Substring(label.Length), "N", out _) &&
                (checkpoint.saveName != label + ShopProcess) == reopening, "Verify the private slot's originating process.");
            var (league, day) = checkpoint.Restore();
            // Manager checkpoints store whole calendar days. The friendly itself kicks off at 08:00.
            require(day == fixture.Date.Date, "Restore the manager's exact calendar day.");
            var restored = league.FindScheduledPlayerFixture(fixture.Date, fixture.SeasonId, fixture.MatchId);
            require(restored != null && restored.Date == fixture.Date && restored.Team1Id == fixture.Team1Id &&
                restored.Team2Id == fixture.Team2Id, "Restore the original fixture kickoff and both clubs.");
            var result = league.GetFpsMatchResult(restored);
            var expected = source.GetFpsMatchResult(fixture);
            require(result?.Replay != null && result.Statistics?.Players.Count == 10 &&
                result.Seed == expected.Seed && result.MapId == expected.MapId && result.PlayerRounds == expected.PlayerRounds &&
                result.OpponentRounds == expected.OpponentRounds && result.Replay.FinishedTick == recording.FinishedTick,
                "Restore the same settled manager fixture, scorecard and full recording.");
            var commands = result.Replay.Commands;
            require(commands.Count == recording.Commands.Count && commands.Select((command, index) =>
            {
                var live = recording.Commands[index];
                return command.Tick == live.Tick && command.Round == live.Round && command.Side == live.Side &&
                    command.IsDefense == live.IsDefense && command.TacticId == live.TacticId &&
                    command.BuyMode == live.BuyMode && command.Equipment.SequenceEqual(live.Equipment);
            }).All(ok => ok) && commands.Select(c => c.Round).SequenceEqual(new[] { 2, 3 }),
                "Restore both manual orders at the exact recorded ticks without an extra order on reopening.");
            var playback = result.Replay.CreatePlayback(result.PlayerRounds, result.OpponentRounds);
            for (int tick = 0; tick <= commands[1].Tick; tick++)
                playback.AdvanceTick();
            var frame = playback.Capture();
            var receipt = frame.RoundReceipt(0);
            require(frame.Round == 3 && frame.RoundTick == 1 && receipt != null && receipt.Orders.SequenceEqual(armor.Orders) &&
                Enumerable.Range(0, receipt.Orders.Count).All(i => receipt.Cost(i) == armor.Cost(i)) &&
                Enumerable.Range(0, 5).All(i => receipt.Spent(i) == armor.Spent(i) && receipt.Wallet(i).Money == armor.Wallet(i).Money &&
                    frame.Players[i].RoundSpend == armor.Spent(i) && frame.Players[i].HasHelmet == armor.Wallet(i).Helmet),
                "The saved third-round receipt must preserve repricing, recipients, armor and all five balances.");
            for (int tick = playback.ElapsedTicks; tick < result.Replay.FinishedTick; tick++)
                playback.AdvanceTick();
            var end = playback.Capture();
            require(end.WinnerSide.HasValue && end.FirstScore == result.PlayerRounds && end.SecondScore == result.OpponentRounds &&
                File.ReadAllBytes(path).SequenceEqual(original), "Finish the recording without rewriting the manager slot.");
            Debug.Log($"FpsSpareShop manager {(reopening ? "restart" : "seed")} PASS: R2 and R3 orders, " +
                $"$1000/$650/$350, {end.FirstScore}-{end.SecondScore}, {playback.ElapsedTicks} ticks, unchanged slot.");
        }

        private static void ClickFpsStoreItem(Transform item, Action<bool, string> require,
            PointerEventData.InputButton button = PointerEventData.InputButton.Left)
        {
            Canvas.ForceUpdateCanvases();
            var pointer = DraftPointerAt(item);
            pointer.button = button;
            pointer.pointerId = -1 - (int)button;
            var hit = pointer.pointerCurrentRaycast.gameObject;
            require(hit != null && ExecuteEvents.GetEventHandler<IPointerClickHandler>(hit) == item.gameObject,
                "The shop pointer must reach " + item.name);
            ExecuteEvents.Execute(item.gameObject, pointer, ExecuteEvents.pointerClickHandler);
        }

        private static void CheckOrderCards(Transform shop, Action<bool, string> require, string action = null)
        {
            var sheet = shop.Find("Purchase review");
            var orders = sheet.Find("Orders");
            var panel = shop.Find("Panel");
            require(!panel.Find("BtnReset").GetComponent<Button>().IsInteractable() &&
                orders.Find("Back").GetComponent<Button>().IsInteractable(), "Only the review sheet may take shop input.");
            foreach (var label in orders.GetComponentsInChildren<Text>().Append(sheet.Find("Text").GetComponent<Text>()))
                require(label.cachedTextGenerator.characterCountVisible >= label.text.Replace("\n", "").Length,
                    $"Show the complete purchase caption {label.name}: {label.text}");
            for (int i = 0; i < 5; i++)
            {
                string path = "Player/Player" + (i + 1);
                var card = sheet.Find(path);
                var original = panel.Find(path);
                require(card.Find("money/money").GetComponent<Text>().text == original.Find("money/money").GetComponent<Text>().text &&
                    card.Find("name/nickName").GetComponent<Text>().text.EndsWith(original.Find("name/nickName").GetComponent<Text>().text),
                    "The review shows the current draft balances and players, never the previous receipt.");
                foreach (string key in new[] { "Primary/Weapon", "Other/Secondary/Weapon", "Other/Armor/Armor" })
                {
                    var icon = card.Find(key).GetComponent<Image>();
                    var expected = original.Find(key).GetComponent<Image>();
                    require(icon.sprite == expected.sprite && icon.color == expected.color,
                        $"Refresh {path} {key} on every order change.");
                }
                if (action != null)
                    require(card.GetComponent<Button>().IsInteractable() == orders.Find($"{action} {i}").GetComponent<Button>().IsInteractable(),
                        "The player card cannot bypass affordability or equipment restrictions.");
            }
        }

        private static IEnumerable InspectFastCombat(LegacyOpeningFpsSpectatorView viewer, Transform hud,
            Func<string, IEnumerable> capture, Action<bool, string> require)
        {
            var controller = hud.Find("GameController");
            var speed = controller.Find("Btn_PlaySpeed").GetComponent<Button>();
            var label = speed.transform.Find("Text").GetComponent<Text>();
            var play = controller.Find("Btn_Play").GetComponent<Button>();
            var effects = hud.Find("Battlefield/FPS Map Effects");
            var sounds = hud.Find("FPS Match Sounds");
            ClickStandalone(speed);
            require(label.text.Split(' ')[0] == "X2", "Select double speed before the opening tick.");
            Image line = null;
            for (int tick = 0; tick < 160 && line == null && !viewer.ReviewingRound; tick++)
            {
                viewer.Advance(.125f);
                var frame = viewer.DisplayedRound;
                foreach (var shot in frame.Events)
                {
                    if (shot.Kind != LegacyFpsMatchEventKind.Shot || shot.X == shot.TargetX && shot.Y == shot.TargetY)
                        continue;
                    line = effects.Find($"Trajectory {shot.Side}-{shot.Slot}")?.GetComponent<Image>();
                    bool defense = (shot.Side == 0) == frame.FirstOnDefense;
                    require(line != null && line.isActiveAndEnabled && line.sprite.name == "trajectory" &&
                        !line.raycastTarget && line.rectTransform.sizeDelta.x > 0f &&
                        line.color == (defense ? new Color(0f, .04827571f, 1f, 1f) : Color.red),
                        "A real opening shot at X2 must draw its side's trajectory on the map.");
                }
            }
            var shotFrame = viewer.DisplayedRound;
            require(line != null && shotFrame.Round == 1 && sounds.childCount == 0,
                "Reach the first live firefight at X2 without creating match voices.");
            ClickStandalone(play);
            viewer.Advance(.5f);
            require(viewer.DisplayedRound == shotFrame && line.isActiveAndEnabled,
                "Pause must freeze both the shot and its original 0.05-second lifetime.");
            foreach (var step in capture("FastFight")) yield return step;
            foreach (var expected in new[] { "X3", "X4", "X1" })
            {
                ClickStandalone(speed);
                require(label.text.Split(' ')[0] == expected && line.isActiveAndEnabled && sounds.childCount == 0,
                    $"Keep the paused trajectory without replaying its sound at {expected}.");
            }
            ClickStandalone(play);
            viewer.Advance(.0625f);
            require(viewer.DisplayedRound == shotFrame && !line.isActiveAndEnabled && sounds.childCount == 0,
                "At X1 expire the shot without replaying a skipped sound before the next tick.");
        }

        private static IEnumerable InspectArmorRepricing(LegacyOpeningFpsSpectatorView viewer, Transform hud,
            Func<string, IEnumerable> capture, Action<bool, string> require)
        {
            var shop = hud.Find("FPS Custom Equipment");
            var panel = shop.Find("Panel");
            Transform Item(string name) => panel.Find("Store/Scroll View/Viewport/Content/Store " + name);
            Transform Review() => shop.Find("Purchase review/Orders");
            void Click(Transform parent, string path) => ClickStandalone(parent.Find(path).GetComponent<Button>());
            string Read(Transform parent, string path) => parent.Find(path).GetComponent<Text>().text;
            int Cash(int slot) => int.Parse(Read(panel, $"Player/Player{slot + 1}/money/money").TrimStart('$'));
            var before = Enumerable.Range(0, 5).Select(Cash).ToArray();
            var wearers = Enumerable.Range(0, 5).Where(slot => before[slot] >= 1000 &&
                viewer.DisplayedRound.Players[slot].Armor < 100).Take(2).ToArray();
            require(wearers.Length == 2, "Two real buyers must be able to upgrade their armor.");
            Click(panel, "Switcher/BtnStore");
            yield return null;
            Click(panel, "Store/Group/Toggle (6)");
            yield return null;
            // Both players buy a vest and then a helmet. Cancel only the first player's vest.
            foreach (int slot in wearers)
            {
                var payer = panel.Find($"Player/Player{slot + 1}").GetComponent<Button>();
                if (payer.interactable)
                {
                    ClickStandalone(payer);
                    yield return null;
                }
                require(Read(Item("KevlarVest"), "Text") == "$650" && Read(Item("KevlarVestHelmet"), "Text") == "$1000",
                    "Quote the undiscounted armor prices for each buyer.");
                ClickFpsStoreItem(Item("KevlarVest"), require);
                yield return null;
                require(Cash(slot) == before[slot] - 650 && Read(Item("KevlarVestHelmet"), "Text") == "$350",
                    "A full vest must reduce the helmet bundle to $350.");
                if (slot == wearers[0])
                    foreach (var step in capture("HelmetQuote")) yield return step;
                ClickFpsStoreItem(Item("KevlarVestHelmet"), require);
                yield return null;
                require(Cash(slot) == before[slot] - 1000, "Only charge the $350 difference.");
            }
            Click(panel, "Review orders");
            foreach (var step in capture("HelmetOrders")) yield return step;
            CheckOrderCards(shop, require);
            string[] Prices(Transform table) => table.Cast<Transform>().Where(row => row.name.StartsWith("Cost ", StringComparison.Ordinal))
                .Select(row => row.GetComponent<Text>().text).ToArray();
            require(Prices(Review()).SequenceEqual(new[] { "$650", "$350", "$650", "$350" }),
                "Show both original purchases and both upgrades before removal.");
            Click(Review(), "Remove 0");
            foreach (var step in capture("HelmetRepriced")) yield return step;
            CheckOrderCards(shop, require);
            var paid = new[] { "$1000", "$650", "$350" };
            require(Prices(Review()).SequenceEqual(paid) && Read(Review(), "Total").Contains("$2000") &&
                wearers.All(slot => Cash(slot) == before[slot] - 1000) && !Review().Find("Change buyer 0") &&
                !Review().Find("Assign 0"), "Removing one vest reprices only its owner's bundle and keeps armor personal.");
            Click(Review(), "Accept");
            yield return null;
            Click(hud, "FPS Round Tactics/Btn_Finish");
            yield return null;
            viewer.Advance(.25f);
            var frame = viewer.DisplayedRound;
            var receipt = frame.RoundReceipt(0);
            require(frame.Round == 3 && receipt != null && Enumerable.Range(0, 5).All(slot =>
            {
                bool bought = wearers.Contains(slot);
                int spend = bought ? 1000 : 0;
                return receipt.Spent(slot) == spend && receipt.Wallet(slot).Money == before[slot] - spend &&
                    frame.Players[slot].RoundSpend == spend && (!bought || frame.Players[slot].HasHelmet && frame.Players[slot].Armor == 100);
            }), "Apply the two personal orders once when round three starts.");
            yield return null;
            Click(hud, $"Player 1-{wearers[0] + 1}/stat/M/View purchases");
            yield return null;
            var sheet = hud.Find("FPS Purchase Receipt/Panel");
            Click(sheet, "BtnReset");
            foreach (var step in capture("HelmetReceipt")) yield return step;
            var lines = sheet.Find("Lines");
            require(Prices(lines).SequenceEqual(paid) && Read(lines, "Spend").Contains("$2000") &&
                Enumerable.Range(0, 3).All(index => Read(lines, $"Buyer {index}") == Read(lines, $"Recipient {index}") &&
                    Read(lines, $"Buyer {index}").StartsWith($"{wearers[index == 0 ? 0 : 1] + 1} · ", StringComparison.Ordinal)),
                "The live receipt must show the repriced bundle and the other player's $350 upgrade.");
            Click(sheet, "BtnConfirm");
            yield return null;
        }

        private IEnumerable InspectResumedShop(LegacyOpeningLeague source, Func<string, IEnumerable> capture,
            Action<bool, string> require)
        {
            var fixture = source.GetNextPlayerFixture(source.OpeningDate, _ => false);
            var (first, second) = source.GetFpsLineups(fixture);
            var game = new LegacyFpsMatchSimulation(source.CreateFpsMatchInput(fixture, first, second,
                102729, LegacyFpsBattlefield.DefaultMapId, false));
            void Tactics(bool opening) => _ = new LegacyOpeningFpsRoundTacticsView(transform, source,
                source.GetMatchTeam(fixture.Team1Id), source.GetMatchTeam(fixture.Team2Id), game, !opening, _ => { }, opening);
            void Plan(string path) => ClickStandalone(transform.Find("FPS Round Tactics/" + path).GetComponent<Button>());
            Transform Panel() => transform.Find("FPS Custom Equipment/Panel");
            Button Control(string path) => Panel().Find(path).GetComponent<Button>();
            void Press(string path) => ClickStandalone(Control(path));
            void BuyFlash(int recipient, PointerEventData.InputButton button = PointerEventData.InputButton.Left) =>
                DragEquipment(Panel().Find("Store/Scroll View/Viewport/Content/Store Flashbang"),
                    Panel().Find($"Player/Player{recipient}"), button: button);
            string Cash(int player) => Panel().Find($"Player/Player{player}/money/money").GetComponent<Text>().text;

            IEnumerable OpenSnipers()
            {
                Plan("BuyTendency_Setting/Custom");
                yield return null;
                Press("Switcher/BtnStore");
                yield return null;
                Press("Store/Group/Toggle");
                yield return null;
            }
            Transform Awp() => Panel().Find("Store/Scroll View/Viewport/Content/Store AWP");
            Tactics(true);
            yield return null;
            foreach (var step in OpenSnipers()) yield return step;
            var price = Awp().Find("Text").GetComponent<Text>();
            var originalPrice = price.color;
            DragEquipment(Awp(), Panel().Find("Player/Player2"), button: PointerEventData.InputButton.Right);
            float deadline = Time.realtimeSinceStartup + 1f;
            while (price.color.g > originalPrice.g * .6f && Time.realtimeSinceStartup < deadline)
                yield return null;
            string warning = Panel().Find("Text").GetComponent<Text>().text;
            bool transferred = Panel().Find("TempItem").gameObject.activeSelf;
            Color flashed = price.color;
            foreach (var step in capture("PriceWarning")) yield return step;
            require(price.text == "$4750" && flashed.r > originalPrice.r && flashed.g <= originalPrice.g * .6f &&
                Cash(1) == "$800" && Cash(2) == "$800" && !transferred && warning.Contains("$3950"),
                $"Rejected AWP drag: {price.text} {originalPrice} -> {flashed}, " +
                $"balances {Cash(1)} / {Cash(2)}, drag active {transferred}, notice '{warning}'.");
            yield return new WaitForSecondsRealtime(.55f);
            require(price.color == originalPrice, "Restore the unaffordable price after the half-second pulse.");
            DragEquipment(Awp(), Panel().Find("Player/Player2"));
            Press("Back to tactics");
            yield return null;
            foreach (var step in OpenSnipers()) yield return step;
            require(price == null && Awp().Find("Text").GetComponent<Text>().color == originalPrice &&
                Cash(1) == "$800" && Cash(2) == "$800", "Reopening the store must not replay an earlier price warning.");
            Press("Switcher/BtnWeapon");
            yield return null;
            Press("Player/Player5");
            Press("Weapons/Toggles/ToggleItem");
            Press("Switcher/BtnStore");
            // Let the newly enabled tab render before raycasting its category buttons.
            yield return null;
            Press("Store/Group/Toggle (7)");
            yield return null;
            ClickFpsStoreItem(Panel().Find("Store/Scroll View/Viewport/Content/Store Flashbang"), require,
                PointerEventData.InputButton.Right);
            yield return null;
            var offer = Panel().parent.Find("Equipment confirmation/Animation");
            require(offer != null && offer.Find("btn/Next buyer") != null && Cash(5) == "$800",
                "A store right-click should offer team purchase without paying yet.");
            ClickStandalone(offer.Find("btn/Cancel").GetComponent<Button>());
            yield return null;
            BuyFlash(1, PointerEventData.InputButton.Right);
            yield return null;
            require(Panel().parent.Find("Equipment confirmation") == null && Cash(1) == "$800" && Cash(5) == "$600",
                "Right-dragging from the same row must give the flash without opening team purchase.");
            Press("BtnConfirm");
            yield return null;
            Plan("BuyTendency_Setting/ECO");
            yield return null;
            Plan("BuyTendency_Setting/Custom");
            foreach (var step in capture("Resumed")) yield return step;
            require(!Control("Player/Player5").interactable && Cash(5) == "$600" &&
                !Control("Switcher/BtnStore").interactable && !Control("Store/Group/Toggle (7)").interactable &&
                !Control("Weapons/Toggles/ToggleItem").interactable,
                "Reopen the accepted draft with its buyer and both filters after selecting ECO.");

            Press("Player/Player1");
            yield return null;
            BuyFlash(2, PointerEventData.InputButton.Middle);
            yield return null;
            require(Cash(1) == "$600" && Cash(2) == "$800" && Cash(5) == "$600",
                "A middle-button gift charges the active buyer exactly once.");
            Press("Switcher/BtnWeapon");
            yield return null;
            Press("Weapons/Toggles/ToggleSecondary");
            Press("Back to tactics");
            yield return null;
            ClickStandalone(Panel().parent.Find("Equipment confirmation/Animation/btn/Accept").GetComponent<Button>());
            yield return null;
            Plan("BuyTendency_Setting/Custom");
            yield return null;
            require(!Control("Player/Player5").interactable && Cash(1) == "$800" && Cash(5) == "$600" &&
                !Control("Weapons/Toggles/ToggleItem").interactable,
                "Discard the second purchase and its changed buyer and filters.");
            BuyFlash(2);
            foreach (var step in capture("Appended")) yield return step;
            require(Cash(1) == "$800" && Cash(5) == "$400", "Charge the additional flash to the restored buyer.");
            Press("BtnConfirm");
            yield return null;
            Plan("Btn_Finish");
            yield return null;
            game.AdvanceTick();
            var frame = game.Capture();
            var receipt = frame.RoundReceipt(0);
            require(receipt != null && receipt.Spent(4) == 400 && receipt.Wallet(4).Money == 400 &&
                receipt.Orders.Where(o => o.purchase).SequenceEqual(new[]
                {
                    new LegacyFpsEquipmentOrder(LegacyFpsEquipmentDraft.Flash, 4, 0, true),
                    new LegacyFpsEquipmentOrder(LegacyFpsEquipmentDraft.Flash, 4, 1, true)
                }), "Issue both accepted orders once with the same payer and distinct recipients.");
            var players = frame.Players.Where(player => player.Side == 0).OrderBy(player => player.Slot).ToArray();
            require(players.Select(player => player.RoundSpend).SequenceEqual(new[] { 0, 0, 0, 0, 400 }) &&
                players[4].Money == 400 && players[0].Flashbangs == 1 && players[1].Flashbangs == 1,
                "On spawn only the fifth player pays and both teammates receive a flash.");
            while (game.Rounds.Count == 0) game.AdvanceTick();
            Tactics(false);
            yield return null;
            Plan("BuyTendency_Setting/Custom");
            yield return null;
            require(!Control("Player/Player1").interactable && !Control("Switcher/BtnWeapon").interactable &&
                !Control("Weapons/Toggles/TogglePrimary").interactable && !Control("Store/Group/Toggle (1)").interactable,
                "Start a new round with the first buyer and ordinary inventory and rifle filters.");
            Press("Back to tactics");
            yield return null;
            Plan("Discard Changes");
            yield return null;
        }

        private static void CheckSpareShopMatch(LegacyOpeningLeague source, LegacyFpsEquipmentDraft draft,
            Action<bool, string> require)
        {
            var fixture = source.GetNextPlayerFixture(source.OpeningDate, _ => false);
            var (first, second) = source.GetFpsLineups(fixture);
            const int map = LegacyFpsBattlefield.DefaultMapId;
            // In this match #3 and #5 both keep their pistols for the live shop example.
            const int seed = 102729;
            var input = source.CreateFpsMatchInput(fixture, first, second, seed, map, false);
            var game = new LegacyFpsMatchSimulation(input);
            var opening = game.CreateOpeningEquipmentDraft(0);
            require(opening.TryBuy(402, 2, 2) &&
                game.TrySetOpeningRoundPlan(0, null, LegacyFpsBuyMode.Custom, opening.Orders),
                "Buy the P250 for the previous owner in round one.");
            while (game.Rounds.Count == 0)
                game.AdvanceTick();
            var next = game.CreateNextRoundEquipmentDraft(0);
            require(next.Orders.Any(line => line.from == 2 && line.itemId == 402) &&
                next.Orders.Any(line => line.from == 4 && line.itemId == 405),
                "Both the P250 and Glock18 must survive the first round with their original owners.");
            var orders = draft.Orders.ToList();
            foreach (var owned in next.Orders)
                if (!orders.Any(order => !order.purchase && order.from == owned.from && order.itemId == owned.itemId))
                    orders.Add(new LegacyFpsEquipmentOrder(owned.itemId, owned.from, -1, false));
            require(game.TrySetNextRoundPlan(0, null, LegacyFpsBuyMode.Custom, orders),
                "Keep the additional surviving guns in unassigned inventory.");
            var spent = new[] { 650, 700, 0, 300, 0 };
            var pistols = new[] { 401, 402, 405, 405, 402 };
            void Check(LegacyFpsMatchFrame frame)
            {
                var detail = frame.RoundReceipt(0);
                require(frame.Round == 2 && frame.RoundTick == 1 && detail != null &&
                    detail.Orders.SequenceEqual(orders), "Restore the exact round two draft in the receipt.");
                for (int i = 0; i < 5; i++)
                {
                    var player = frame.Players.Single(p => p.Side == 0 && p.Slot == i);
                    require(player.RoundSpend == spent[i] && player.Money == next.StartingMoney(i) - spent[i] &&
                        detail.Spent(i) == spent[i] && detail.Wallet(i).Money == player.Money &&
                        player.Armor == (i == 0 ? 100 : 0) && player.SecondaryWeapon == LegacyFpsEquipmentDraft.Item(pistols[i]).name,
                        $"Round two slot {i}: {player.SecondaryWeapon}, {player.Armor}, {player.Money}, {player.RoundSpend}.");
                }
            }
            game.AdvanceTick();
            int issued = game.ElapsedTicks;
            Check(game.Capture());
            while (game.CanSetNextRoundPlan && game.ElapsedTicks < 40000)
                game.AdvanceTick();
            var result = game.Capture();
            require(result.WinnerSide.HasValue && result.FirstScore == 16 && result.SecondScore == 7 &&
                issued == 73 && game.ElapsedTicks == 1889, "Play the fixed 16-7 equipment match to completion.");
            var replay = LegacyOpeningFpsReplay.Capture(input, source.GetMatchTeam(fixture.Team1Id),
                source.GetMatchTeam(fixture.Team2Id), game.TacticCommands, game.ElapsedTicks);
            var restored = JsonUtility.FromJson<LegacyOpeningFpsReplay.Saved>(
                JsonUtility.ToJson(replay.CaptureCheckpoint())).Restore(seed, map);
            var playback = restored.CreatePlayback(result.FirstScore, result.SecondScore);
            while (playback.ElapsedTicks < game.ElapsedTicks)
            {
                playback.AdvanceTick();
                if (playback.ElapsedTicks == issued)
                    Check(playback.Capture());
            }
            require(playback.Capture().WinnerSide == result.WinnerSide, "Replay the same map result.");
            Debug.Log($"Spare shop match and replay verified: seed {seed}, round two at {issued}, " +
                $"{game.ElapsedTicks} ticks, {result.FirstScore}-{result.SecondScore}.");
        }

        private static void DragEquipment(Transform source, Transform target, Vector2? blank = null, Action preview = null,
            PointerEventData.InputButton button = PointerEventData.InputButton.Left)
        {
            Canvas.ForceUpdateCanvases();
            var camera = source.GetComponentInParent<Canvas>().worldCamera;
            Vector2 Center(Transform node) =>
                RectTransformUtility.WorldToScreenPoint(camera, node.TransformPoint(((RectTransform)node).rect.center));
            var input = new PointerEventData(EventSystem.current)
            {
                position = Center(source), pressPosition = Center(source), button = button,
                pointerId = -1 - (int)button, eligibleForClick = true
            };
            var hits = new List<RaycastResult>();
            EventSystem.current.RaycastAll(input, hits);
            if (hits.Count == 0 || ExecuteEvents.GetEventHandler<IDragHandler>(hits[0].gameObject) != source.gameObject)
                throw new InvalidOperationException($"Cannot drag {source.name}, hit {hits.FirstOrDefault().gameObject?.name}.");
            input.pointerCurrentRaycast = input.pointerPressRaycast = hits[0];
            input.pointerDrag = source.gameObject;
            ExecuteEvents.Execute(source.gameObject, input, ExecuteEvents.beginDragHandler);
            if (input.eligibleForClick)
                throw new InvalidOperationException($"{button} drag must consume the click on {source.name}.");
            input.dragging = true;
            input.position = blank ?? Center(target);
            EventSystem.current.RaycastAll(input, hits);
            if (hits.Count == 0 || !hits[0].gameObject.transform.IsChildOf(target) ||
                (blank.HasValue && hits[0].gameObject != target.gameObject))
                throw new InvalidOperationException($"Cannot drop onto {target.name}, hit {hits.FirstOrDefault().gameObject?.name}.");
            input.pointerCurrentRaycast = hits[0];
            ExecuteEvents.Execute(source.gameObject, input, ExecuteEvents.dragHandler);
            if (button == PointerEventData.InputButton.Right && preview != null)
            {
                // A second button released while the right button is held cannot drop the shared icon.
                var other = new PointerEventData(EventSystem.current)
                {
                    position = input.position, pointerCurrentRaycast = hits[0], pointerPressRaycast = input.pointerPressRaycast,
                    button = PointerEventData.InputButton.Left, pointerId = -1, dragging = true
                };
                ExecuteEvents.Execute(source.gameObject, other, ExecuteEvents.endDragHandler);
            }
            preview?.Invoke();
            ExecuteEvents.Execute(source.gameObject, input, ExecuteEvents.endDragHandler);
            Debug.Log($"Standalone pointer drag {source.name} to {target.name}");
        }

        private static IEnumerable InspectOpeningReceipt(Transform live, int[] balances,
            Func<string, IEnumerable> capture, Action<bool, string> require)
        {
            var play = live.Find("GameController/Btn_Play").GetComponent<Button>();
            ClickStandalone(play);
            yield return null;
            var orders = live.Find("Player 1-1/stat/M/View purchases").GetComponent<Button>();
            require(orders.isActiveAndEnabled && play.image.sprite.name == "btn_play",
                "Opening preset purchases must be inspectable while paused.");
            ClickStandalone(orders);
            yield return null;
            var receipt = live.Find("FPS Purchase Receipt/Panel");
            string Read(string path) => receipt.Find(path).GetComponent<Text>().text;
            require(!play.IsInteractable() && receipt.Find("Lines/Repeat 0") == null &&
                Read("Text").Contains(LegacyOpeningFpsRoundTacticsView.PurchaseLabel(LegacyFpsBuyMode.Auto)),
                "Live pistol-round orders must be read-only.");
            ClickStandalone(receipt.Find("BtnReset").GetComponent<Button>());
            foreach (var step in capture("OpeningReceipt")) yield return step;
            int[] paid = new int[5];
            for (int page = 0; page < 10; page++)
            {
                for (int row = 0; row < 5 && receipt.Find($"Lines/Cost {row}") != null; row++)
                {
                    string cost = Read($"Lines/Cost {row}");
                    if (!cost.StartsWith("$", StringComparison.Ordinal))
                        continue;
                    int from = Read($"Lines/Buyer {row}")[0] - '1';
                    paid[from] += int.Parse(cost.Substring(1));
                }
                var next = receipt.Find("Lines/Next").GetComponent<Button>();
                if (!next.IsInteractable())
                    break;
                ClickStandalone(next);
                yield return null;
            }
            for (int slot = 0; slot < paid.Length; slot++)
            {
                balances[slot] = int.Parse(Read($"Player/Player{slot + 1}/money/money").TrimStart('$'));
                require(balances[slot] + paid[slot] == 800, "Opening charges must reconcile by payer.");
            }
            require(paid.Sum() > 0 && Read("Lines/Spend").Contains("$" + paid.Sum()),
                "Opening purchases must include the actual team spend.");
            ClickStandalone(receipt.Find("BtnConfirm").GetComponent<Button>());
            yield return null;
            require(play.IsInteractable() && play.image.sprite.name == "btn_play",
                "Closing an order sheet must not resume a manually paused match.");
            ClickStandalone(play);
        }

        private static IEnumerable InspectRoundSpending(Transform live, Transform review, int[] balances,
            Func<string, IEnumerable> capture, Action<bool, string> require)
        {
            void Press(Transform root, string path) => ClickStandalone(root.Find(path).GetComponent<Button>());
            string TextAt(Transform root, string path) => root.Find(path).GetComponent<Text>().text;
            bool selectedBefore = live.Find("Player 1-2/selected").gameObject.activeSelf;
            Press(review, "Round history");
            yield return null;
            var history = live.Find("FPS Round History/Rounds");
            Press(history, "Page/Player spending");
            yield return null;
            var roster = history.Find("Spending roster");
            require(roster != null && roster.Find("Team 1/Player 1").gameObject.activeInHierarchy,
                "No prior pin is required to inspect a settled player's purchases.");
            Press(roster, "Team 1/Player 1");
            foreach (var step in capture("RoundSpending")) yield return step;
            var ledger = history.Find("Spending");
            require(TextAt(ledger, "Round 1/After buy") == "$" + balances[0] &&
                TextAt(ledger, "Round 1/Spend") == "$" + (800 - balances[0]) &&
                TextAt(ledger, "Round 1/Receipt/Text") == LegacyOpeningFpsRoundTacticsView.PurchaseLabel(LegacyFpsBuyMode.Auto),
                "The live ledger must agree with the opening receipt before round rewards.");
            Press(ledger, "Round 1/Receipt");
            yield return null;
            var sheet = history.parent.Find("FPS Purchase Receipt/Panel");
            Press(sheet, "Player/Player2");
            foreach (var step in capture("FollowBuyer")) yield return step;
            require(TextAt(sheet, "Watch opening/Text").Contains("2") && sheet.Find("Lines/Repeat 0") == null &&
                !history.Find("Return").GetComponent<Button>().IsInteractable(),
                "A settled receipt must be read-only and offer the selected player's opening.");
            Press(sheet, "Watch opening");
            float until = Time.realtimeSinceStartup + 8;
            while (!live.parent.Find("FPS Instant Replay") && Time.realtimeSinceStartup < until)
                yield return null;
            var clip = live.parent.Find("FPS Instant Replay");
            require(clip && clip.Find("Player 1-2/selected").gameObject.activeSelf &&
                clip.Find("GameController/Btn_Play").GetComponent<Button>().image.sprite.name == "btn_play",
                "Open a paused clip following the receipt filter.");
            // The clip is instantiated during the receipt click. Check its rendered HUD before leaving.
            foreach (var step in capture("BuyerOpening")) yield return step;
            Press(clip, "Btn_Finish");
            yield return null;
            require(ledger.gameObject.activeInHierarchy && live.Find("Player 1-2/selected").gameObject.activeSelf == selectedBefore &&
                TextAt(ledger, "Round 1/After buy") == "$" + balances[0],
                "Return to the original ledger without changing the live pin.");
            Press(history, "Return");
            yield return null;
        }

        private static IEnumerable InspectLastRoundOrders(Transform live, Transform tactics, int[] balances,
            Func<string, IEnumerable> capture, Action<bool, string> require)
        {
            void Press(string path) => ClickStandalone(tactics.Find(path).GetComponent<Button>());
            var preview = tactics.Find("Plan Preview").GetComponent<Text>();
            Press("Reuse last tactic");
            yield return null;
            var selected = tactics.Find("My_Tactic/Scroll View/Viewport/Content").Cast<Transform>()
                .Single(row => row.gameObject.activeSelf && row.Find("select").gameObject.activeSelf);
            var review = live.Find("FPS Round Review");
            string last = review.Find("Score/TextMeshPro Text/TextMeshPro Text team1").GetComponent<Text>().text;
            require(selected.Find("Text").GetComponent<Text>().text == last, "Select the actual round-one tactic.");
            string tactic = LegacyOpeningFpsRoundTacticsView.TacticLabel(last, false);
            string buy = LegacyOpeningFpsRoundTacticsView.BuyPlanLabel(LegacyFpsBuyMode.HalfForceBuy);
            string plan = preview.text;
            require(plan.Contains(tactic) && plan.Contains(buy) && !tactics.Find("Reuse last tactic").GetComponent<Button>().IsInteractable(),
                "Reuse must select last round's actual route and keep the proposed economy.");
            Press("Last round orders");
            foreach (var step in capture("LastOrders")) yield return step;
            var panel = live.Find("FPS Custom Equipment/FPS Purchase Receipt/Panel");
            require(panel.Find("Lines/Draft side") != null && !tactics.gameObject.activeSelf,
                "Open the previous receipt with the next side's draft.");
            for (int slot = 0; slot < balances.Length; slot++)
                require(panel.Find($"Player/Player{slot + 1}/money/money").GetComponent<Text>().text == "$" + balances[slot],
                    "Round rewards must not change the opening receipt.");
            int payer = panel.Find("Lines/Buyer 0").GetComponent<Text>().text[0] - '0';
            var shop = live.Find("FPS Custom Equipment/Panel");
            string available = shop.Find($"Player/Player{payer}/money/money").GetComponent<Text>().text;
            require(panel.Find("Lines/Budget 0").GetComponent<Text>().text.Contains(available),
                "Rebuy must quote the original buyer's next-round funds, not the frozen receipt.");
            // A surviving team can have every item covered. Exercise the first eligible
            // rebuy if there is one, then discard it before the fixed flashbang order.
            int repeat = Enumerable.Range(0, 5).Where(i => panel.Find($"Lines/Repeat {i}") != null)
                .DefaultIfEmpty(-1).First();
            ClickStandalone(panel.Find("BtnConfirm").GetComponent<Button>());
            yield return null;
            require(!live.Find("FPS Custom Equipment") && tactics.gameObject.activeInHierarchy && preview.text == plan,
                "Back from a direct receipt must preserve the unsaved plan.");
            if (repeat >= 0)
            {
                Press("Last round orders");
                yield return null;
                shop = live.Find("FPS Custom Equipment/Panel");
                panel = shop.parent.Find("FPS Purchase Receipt/Panel");
                string Read(string key) => panel.Find($"Lines/{key} {repeat}").GetComponent<Text>().text;
                int from = Read("Buyer")[0] - '0', to = Read("Recipient")[0] - '0';
                string Name(int slot) => shop.Find($"Player/Player{slot}/name/nickName").GetComponent<Text>().text;
                int Cash() => int.Parse(shop.Find($"Player/Player{from}/money/money").GetComponent<Text>().text.TrimStart('$'));
                int before = Cash();
                string quote = Read("Budget");
                ClickStandalone(panel.Find($"Lines/Repeat {repeat}").GetComponent<Button>());
                foreach (var step in capture("RebuyDraft")) yield return step;
                var draft = shop.parent.Find("Purchase review/Orders");
                int cost = int.Parse(draft.Find("Cost 0").GetComponent<Text>().text.TrimStart('$'));
                require(draft.Find("Buyer 0").GetComponent<Text>().text == Name(from) &&
                    draft.Find("Owner 0").GetComponent<Text>().text == Name(to) &&
                    Cash() == before - cost && quote.Contains($"→ ${Cash()}"),
                    "A rebuy must keep both endpoints and charge exactly the previewed amount.");
                ClickStandalone(draft.Find("Back").GetComponent<Button>());
                yield return null;
                ClickStandalone(shop.Find("Back to tactics").GetComponent<Button>());
                yield return null;
                ClickStandalone(shop.parent.Find("Equipment confirmation/Animation/btn/Accept").GetComponent<Button>());
                yield return null;
                require(tactics.gameObject.activeInHierarchy && preview.text == plan, "Discard must restore the preset.");
            }
            Press("Btn_Back");
            foreach (var step in capture("SavedPause")) yield return step;
            var summary = review.Find("txt_roundDesc").GetComponent<Text>();
            var resume = review.Find("Resume countdown").GetComponent<Button>();
            var next = review.Find("Btn_Finish/Text").GetComponent<Text>();
            require(summary.text.Contains(tactic) && summary.text.Contains(buy) && resume.gameObject.activeInHierarchy,
                "Save and return must keep the review paused.");
            foreach (var step in InspectRoundSpending(live, review, balances, capture, require)) yield return step;
            require(summary.text.Contains(tactic) && summary.text.Contains(buy) && resume.gameObject.activeInHierarchy,
                "Inspecting spending must leave the saved next-round plan and paused countdown intact.");
            ClickStandalone(resume);
            require(!resume.gameObject.activeSelf && next.text.Contains("(5)"), "Resume the suspended countdown.");
            float deadline = Time.realtimeSinceStartup + 3;
            while (next.text.Contains("(5)") && Time.realtimeSinceStartup < deadline)
                yield return null;
            string beforePause = next.text;
            ClickStandalone(review.Find("btn_pause").GetComponent<Button>());
            require(resume.gameObject.activeSelf && !beforePause.Contains("(5)") && !next.text.Contains("("),
                "Pause again with fewer than five seconds left.");
            ClickStandalone(resume);
            require(next.text == beforePause && next.text.Contains("("), "Resume from the remaining time.");
            ClickStandalone(review.Find("Btn_Setting").GetComponent<Button>());
            yield return null;
            var reopened = live.Find("FPS Round Tactics");
            require(reopened.Find("Plan Preview").GetComponent<Text>().text == plan, "Reopen the saved route and preset.");
            ClickStandalone(reopened.Find("Auto Tactic").GetComponent<Button>());
            yield return null;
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
            CheckShopScreen((RectTransform)live.Find("FPS Purchase Receipt/Panel"), require);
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

        private static void CheckShopScreen(RectTransform panel, Action<bool, string> require, bool dialog = false)
        {
            var corners = new Vector3[4];
            panel.GetWorldCorners(corners);
            var camera = panel.GetComponentInParent<Canvas>().worldCamera;
            var min = RectTransformUtility.WorldToScreenPoint(camera, corners[0]);
            var max = RectTransformUtility.WorldToScreenPoint(camera, corners[2]);
            require(min.x >= -.5f && min.y >= -.5f && max.x <= Screen.width + .5f && max.y <= Screen.height + .5f,
                $"{panel.name} out of bounds at {min} to {max}.");
            if (Screen.width == 640 && Screen.height == 480)
                require(max.x - min.x >= (dialog ? .52f : .93f) * Screen.width,
                    $"Keep {panel.name} readable at 640x480. Measured {max - min}.");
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
            CheckShopScreen((RectTransform)panel, require);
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
            CheckShopScreen((RectTransform)shop.Find("Equipment confirmation/Animation"), require, dialog: true);
            ClickStandalone(shop.Find("Equipment confirmation/Animation/btn/Accept").GetComponent<Button>());
            yield return null;
            require(start.SequenceEqual(Balances()) && !Equipped(first) && !Equipped(next) &&
                !ButtonAt("Weapons/Toggles/TogglePrimary").IsInteractable(), "Reset must restore wallets and filters.");
            foreach (var step in capture("ShopRestored")) yield return step;
        }
    }
}
#endif
