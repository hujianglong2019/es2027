using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using static ESportsClub.Club.LegacyOpeningScheduleView;
using static ESportsClub.Club.LegacyTitleGameSettings;
using Food = ESportsClub.Club.LegacyPlayerCareer.RestaurantFood;
using Trade = ESportsClub.Club.LegacyPlayerCareer.FoodTrade;
using Object = UnityEngine.Object;

namespace ESportsClub.Club
{
    internal sealed class LegacyPlayerCareerFoodView
    {
        private static readonly string[] Positions = { "上单", "打野", "中单", "射手", "辅助" };
        private readonly RectTransform root, store, bag, picker, storePanel, bagPanel, marker;
        private readonly Text feedback, prompt, forecast, storeName, bagName, storeDetail, bagDetail, count;
        private readonly Button buy, sell, openBag, back, less, more, confirm, use, foodTab, toolsTab;
        private readonly Button[] storeRows, bagRows, recipients, planRows;
        private LegacyPlayerCareer.TrainingShop merchant;
        private LegacyPlayerCareer.TrainingOffer offer;
        private bool BrowsingPlans => merchant != null && trade == Trade.Buy;
        private readonly Action refreshProfile;
        private LegacyPlayerCareer career;
        private Trade trade, previousTrade;
        private Food selected, previousFood;
        private int? fixedRecipient;
        private Action closeNavigation;
        private Transform defaultParent;
        internal bool IsOpen => root.gameObject.activeInHierarchy;
        internal bool InNavigation => closeNavigation != null;
        internal bool CanSwitchPage => !confirming && !picker.gameObject.activeSelf && !acknowledge.gameObject.activeSelf;

        internal void ShowNavigationBag(LegacyPlayerCareer state, Transform panels, Action close)
        {
            defaultParent = root.parent;
            root.SetParent(panels, false);
            closeNavigation = close;
            bag.Find("Bg").gameObject.SetActive(false);
            Open(state, 0, null);
        }
        // UICareerStoreItem keeps a quantity on each row. A sale and a purchase are separate orders.
        private readonly Dictionary<(Trade trade, int id), int> quantities = new();
        private int scene, quantity, recipient;
        private bool confirming, tools;
        private int[] slipMonths = Array.Empty<int>();
        private int selectedSlip = -1;
        private readonly GameObject transaction, optionsGroup, waitInput;
        private readonly Button acknowledge;
        private readonly int[] recipientIds;
        private readonly Text question, funds, date;
        private readonly Button approve, cancelTrade;

        internal LegacyPlayerCareerFoodView(Transform owner, Font font, Action refreshProfile)
        {
            this.refreshProfile = refreshProfile;
            root = Rect("Career Restaurant Shop and Bag", owner, Vector2.zero, Vector2.one);
            root.gameObject.AddComponent<Image>().color = new Color(.015f, .025f, .036f, .2f);
            store = Load("Store", root);
            storePanel = Load("StorePanel", store);
            bag = Load("Bag", root);
            bagPanel = Load("BagPanel", bag);
            picker = Load("TeamMemberSelect", root);

            store.Find("Bg/Title").name = bag.Find("Bg/Title").name = "Career Goods Title";
            storeDetail = At(storePanel, "detail/Text_Des");
            bagDetail = At(bagPanel, "Text/Text_Des");
            storeName = At(storePanel, "detail/Text");
            bagName = At(bagPanel, "Text");
            storeName.name = bagName.name = "Career Food Name";
            storeDetail.name = bagDetail.name = "Career Food Details";
            At(storePanel, "detail/CantBuy").color = new Color32(255, 133, 116, 255);
            count = At(storePanel, "detail/BuyItemPanel/Text (1)");
            count.name = "Career Goods Quantity";
            buy = Bind(store, "Btn/BtnBuy", "Career Goods Buy Tab", () => ChangePage(Trade.Buy));
            sell = Bind(store, "Btn/BtnSell", "Career Goods Sell Tab", () => ChangePage(Trade.Sell));
            openBag = Bind(store, "Btn/BtnUse", "Career Goods Bag Tab", () =>
            {
                previousTrade = trade;
                previousFood = selected;
                ChangePage(Trade.Gift);
            });
            less = Bind(storePanel, "detail/BuyItemPanel/btn_reduce", "Decrease Career Goods Quantity", () => ChangeQuantity(-1));
            more = Bind(storePanel, "detail/BuyItemPanel/btn_add", "Increase Career Goods Quantity", () => ChangeQuantity(1));
            confirm = Bind(store, "Btn/BtnConfirm", "Confirm Career Goods", Confirm);
            use = Bind(bagPanel, "Btn/BtnConfirm", "Use Career Food", Confirm);
            foodTab = Bind(bagPanel, "Panel/Food", "Career Bag Food Tab", () => ChangePage(Trade.Gift));
            toolsTab = Bind(bagPanel, "Panel/Tools", "Career Bag Tools Tab", () => ChangePage(Trade.Gift, true));
            marker = (RectTransform)bagPanel.Find("Panel/Selected");
            marker.GetComponent<Image>().raycastTarget = false;
            var item = storePanel.Find("detail/Items/Viewport/Content/Item");
            storeRows = Rows(item, LegacyPlayerCareer.RestaurantCatalogSize);
            planRows = Rows(item, LegacyPlayerCareer.TrainingCatalogSize, true);
            bagRows = Rows(bagPanel.Find("Items/Viewport/Content/Item"),
                Math.Max(LegacyPlayerCareer.RestaurantCatalogSize, LegacyPlayerCareer.BallotMonthCount));
            recipients = Enumerable.Range(0, LegacyPlayerCareer.Practice.squad.Length)
                .Select(index => Recipient(picker.Find("PlayerSelect/Item"), index)).ToArray();
            recipientIds = new int[recipients.Length];
            prompt = Label("Career Food Recipient Prompt", picker, font, "", 26,
                new Vector2(.22f, .79f), new Vector2(.78f, .85f));
            forecast = Label("Career Food Forecast", picker, font, "", 26,
                new Vector2(.12f, .105f), new Vector2(.88f, .21f));
            var footer = LegacyOpeningCareerMenu.Instantiate("PlayerCareer/FreeTime/scene_bottom", root,
                "Career Goods Footer", font).transform.Find("Content");
            footer.Find("BtnBack").gameObject.SetActive(false);
            foreach (var graphic in footer.GetComponentsInChildren<Graphic>(true))
                graphic.raycastTarget = false;
            funds = At(footer, "Money");
            funds.name = "Career Goods Funds";
            date = At(footer, "Date");
            date.name = "Career Goods Date";
            date.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, 364);
            date.rectTransform.anchoredPosition += new Vector2(54, 0);
            date.alignment = TextAnchor.MiddleLeft;
            foreach (var label in new[] { funds, date })
            {
                label.resizeTextMaxSize = label.fontSize;
                label.resizeTextMinSize = 15;
                label.resizeTextForBestFit = true;
            }
            feedback = Label("Career Goods Feedback", root, font, "", 22, new Vector2(.68f, .89f),
                new Vector2(.98f, .986f), TextAnchor.MiddleRight);

            // Keep the original rightmost action available above the picker as well.
            back = Bind(store, "Btn/BtnBack", "Close Career Goods", () => TryClose());
            var rect = (RectTransform)back.transform;
            rect.SetParent(root, false);
            rect.anchorMin = rect.anchorMax = new Vector2(1, 0);
            rect.pivot = new Vector2(1, .5f);
            rect.anchoredPosition = new Vector2(-12, 50);
            back.gameObject.SetActive(true);

            var overlay = Rect("Career Store Confirmation", root, Vector2.zero, Vector2.one);
            transaction = overlay.gameObject;
            transaction.AddComponent<Image>().color = new Color(0, 0, 0, .17f);
            var dialogue = LegacyOpeningCareerMenu.Instantiate("PlayerCareer/FreeTime/store_dialogue", overlay,
                "Career Store Dialogue", font).transform;
            var subtitles = dialogue.Find("SubtitlesGroup");
            subtitles.Find("NameBG").gameObject.SetActive(false);
            waitInput = subtitles.Find("WaitInput").gameObject;
            waitInput.SetActive(false);
            subtitles.Find("Portrait").gameObject.SetActive(false);
            question = At(subtitles, "Speech");
            question.name = "Career Store Question";
            question.supportRichText = false;
            question.verticalOverflow = VerticalWrapMode.Truncate;
            question.resizeTextMaxSize = question.fontSize;
            question.resizeTextMinSize = 17;
            question.resizeTextForBestFit = true;
            var options = dialogue.Find("DialogueOptionsGroup/Options");
            optionsGroup = options.parent.gameObject;
            optionsGroup.SetActive(true);
            var first = options.Find("Option");
            var second = Object.Instantiate(first, options, false);
            approve = LegacyPlayerCareerTrainingShopView.Choice(first, "Confirm Career Goods", Confirm);
            cancelTrade = LegacyPlayerCareerTrainingShopView.Choice(second, "Cancel Career Goods Confirmation", () => TryClose());
            foreach (var graphic in dialogue.GetComponentsInChildren<Graphic>(true))
                graphic.raycastTarget = graphic == approve.targetGraphic || graphic == cancelTrade.targetGraphic;
            approve.navigation = new Navigation { mode = Navigation.Mode.Explicit, selectOnDown = cancelTrade };
            cancelTrade.navigation = new Navigation { mode = Navigation.Mode.Explicit, selectOnUp = approve };
            var advance = Rect("Continue Career Food Result", overlay, Vector2.zero, Vector2.one);
            var hit = advance.gameObject.AddComponent<Image>();
            hit.color = Color.clear;
            hit.canvasRenderer.cullTransparentMesh = false;
            acknowledge = advance.gameObject.AddComponent<Button>();
            acknowledge.targetGraphic = hit;
            acknowledge.navigation = new Navigation { mode = Navigation.Mode.None };
            acknowledge.onClick.AddListener(() => TryClose());
            advance.gameObject.SetActive(false);
            transaction.SetActive(false);
            Hide();

            RectTransform Load(string asset, Transform parent)
            {
                var view = Object.Instantiate(Resources.Load<GameObject>("PlayerCareer/FreeTime/UICareer" + asset), parent, false);
                foreach (var text in view.GetComponentsInChildren<Text>(true))
                {
                    text.font = font;
                    text.supportRichText = false;
                    text.resizeTextMaxSize = text.fontSize;
                    text.resizeTextMinSize = 15;
                    text.resizeTextForBestFit = true;
                }
                return (RectTransform)view.transform;
            }
        }

        private static Text At(Transform panel, string path) => panel.Find(path).GetComponent<Text>();
        private static void Caption(Button button, string text) => At(button.transform, "Text").text = text;

        private static Button Bind(Transform panel, string path, string name, Action click)
        {
            var button = panel.Find(path).GetComponent<Button>();
            button.name = name;
            button.onClick.AddListener(() => click());
            return button;
        }

        private Button[] Rows(Transform template, int count, bool plans = false)
        {
            return Enumerable.Range(0, count).Select(index =>
            {
                var row = Object.Instantiate(template, template.parent, false);
                row.name = plans ? $"Select Career Training Offer {index}" : $"Career Food Row {index}";
                var button = row.gameObject.AddComponent<Button>();
                button.targetGraphic = row.Find("bg").GetComponent<Image>();
                button.onClick.AddListener(() =>
                {
                    if (plans)
                    {
                        offer = merchant.goods[index];
                        Select(null);
                    }
                    else if (tools)
                    {
                        selectedSlip = index;
                        Refresh();
                    }
                    else
                        Select(VisibleFoods()[index]);
                });
                return button;
            }).ToArray();
        }

        private Button Recipient(Transform template, int index)
        {
            var row = Object.Instantiate(template, template.parent, false);
            row.name = $"Career Food Recipient {index}";
            // Keep two lines inside the original name plate, above the position badge.
            var name = At(row, "Name");
            name.resizeTextMinSize = 13;
            name.lineSpacing = .9f;
            var highlight = row.Find("Selected").gameObject;
            highlight.SetActive(false);
            var trigger = row.gameObject.AddComponent<EventTrigger>();
            var button = row.GetComponent<Button>();
            BindSelection(EventTriggerType.PointerEnter, () => button.Select());
            BindSelection(EventTriggerType.Select, () =>
            {
                highlight.SetActive(true);
                int member = recipientIds[index];
                forecast.text = At(row, "Name").text + "\n" + FoodForecast(member);
            });
            BindSelection(EventTriggerType.Deselect, () =>
            {
                highlight.SetActive(false);
                forecast.text = "";
            });
            button.onClick.AddListener(() =>
            {
                recipient = recipientIds[index];
                confirming = true;
                picker.gameObject.SetActive(false);
                Refresh();
            });
            return button;

            void BindSelection(EventTriggerType type, Action update)
            {
                var entry = new EventTrigger.Entry { eventID = type };
                entry.callback.AddListener(_ => update());
                trigger.triggers.Add(entry);
            }
        }

        internal void Show(LegacyPlayerCareer state, int restaurant = 0)
        {
            Open(state, restaurant, null);
        }

        internal void ShowForMember(LegacyPlayerCareer state, int member)
        {
            if (state.CanOpenFoodBag && state.TeamMembers().Contains(member))
                Open(state, 0, null, member);
        }

        internal void ShowTrainingShop(LegacyPlayerCareer state, LegacyPlayerCareer.TrainingShop shop)
        {
            if (state.TrainingShopAt(shop.scene) == shop && state.CanTradeForTraining(shop))
                Open(state, shop.scene, shop);
        }

        private void Open(LegacyPlayerCareer state, int location, LegacyPlayerCareer.TrainingShop shop, int? target = null)
        {
            quantities.Clear();
            fixedRecipient = target;
            if (target.HasValue && EventSystem.current is { } events && !events.alreadySelecting)
                events.SetSelectedGameObject(null);
            career = state;
            merchant = shop;
            offer = null;
            scene = location;
            acknowledge.gameObject.SetActive(false);
            root.SetAsLastSibling();
            root.gameObject.SetActive(true);
            if (!InNavigation) LegacyOpeningModalBackdrop.Show(root, .88f, location != 0 ? .5f : 0f);
            ChangePage(scene == 0 ? Trade.Gift : Trade.Buy);
        }

        internal void Hide()
        {
            root.gameObject.SetActive(false);
            if (!InNavigation) return;
            closeNavigation = null;
            bag.Find("Bg").gameObject.SetActive(true);
            root.SetParent(defaultParent, false);
            defaultParent = null;
        }

        internal void UpdateStoreShortcuts()
        {
            // A blank click clears uGUI selection on the stock, quote and receipt too.
            // Restore Submit without overriding the player's selection (especially Cancel).
            if (IsOpen && EventSystem.current != null && EventSystem.current.currentSelectedGameObject == null)
                FocusConfirm();
            if (!store.gameObject.activeInHierarchy || confirming || acknowledge.gameObject.activeSelf)
                return;
            if (Input.GetKeyDown(KeyCode.U))
                StoreShortcut(KeyCode.U);
            else if (Input.GetKeyDown(KeyCode.S))
                StoreShortcut(KeyCode.S);
            else if (Input.GetKeyDown(KeyCode.B))
                StoreShortcut(KeyCode.B);
        }

        internal void StoreShortcut(KeyCode key)
        {
            if (confirming || acknowledge.gameObject.activeSelf)
                return;
            var action = key switch
            {
                KeyCode.U => openBag,
                KeyCode.S => sell,
                KeyCode.B => buy,
                _ => null
            };
            if (action != null && action.isActiveAndEnabled && action.IsInteractable())
                action.onClick.Invoke();
        }

        private void FocusConfirm()
        {
            // StandaloneInputModule submits Return to the selected button. Do not submit it again in Update.
            var target = confirming ? approve : confirm;
            if (acknowledge.gameObject.activeSelf)
                target = acknowledge;
            else if (trade == Trade.Gift && !confirming)
            {
                if (picker.gameObject.activeSelf)
                    target = recipients[0];
                else
                    target = selectedSlip >= 0 ? bagRows[selectedSlip] : selected != null ? use : tools ? foodTab : back;
            }
            var events = EventSystem.current;
            if (events != null && !events.alreadySelecting)
                events.SetSelectedGameObject(target.isActiveAndEnabled && target.IsInteractable() ? target.gameObject : null);
        }

        internal bool TryClose()
        {
            if (!root.gameObject.activeInHierarchy)
                return false;
            if (acknowledge.gameObject.activeSelf)
            {
                acknowledge.gameObject.SetActive(false);
                feedback.text = "";
                Refresh();
            }
            else if (picker.gameObject.activeSelf || confirming)
            {
                picker.gameObject.SetActive(false);
                confirming = false;
                feedback.text = "";
                Refresh();
            }
            else if (trade == Trade.Gift && scene != 0)
            {
                ChangePage(previousTrade);
                if (previousFood != null && VisibleFoods().Contains(previousFood))
                    Select(previousFood);
            }
            else if (InNavigation)
                closeNavigation();
            else
                Hide();
            return true;
        }

        private Food[] VisibleFoods() => career.Foods.Where(food => trade == Trade.Buy
            ? food.scene == scene && career.FoodStock(food.id) > 0 : !tools && career.FoodCount(food.id) > 0).ToArray();

        private void ChangePage(Trade page, bool showTools = false)
        {
            trade = page;
            tools = showTools;
            slipMonths = tools ? career.BallotSlipMonths : Array.Empty<int>();
            selectedSlip = slipMonths.Length == 0 ? -1 : 0;
            picker.gameObject.SetActive(false);
            Select(BrowsingPlans ? null : VisibleFoods().FirstOrDefault());
        }

        private void Select(Food food)
        {
            selected = food;
            quantity = 1;
            if (food != null && trade != Trade.Gift && quantities.TryGetValue((trade, food.id), out int count))
            {
                // Using a serving from the bag can leave too few items for the old order.
                if (count <= MaximumQuantity)
                    quantity = count;
                else
                    quantities.Remove((trade, food.id));
            }
            confirming = false;
            feedback.text = "";
            Refresh();
        }

        private int MaximumQuantity => selected == null ? 0 : trade == Trade.Buy
            ? career.BuyableFoodCount(selected.id) : career.FoodCount(selected.id);

        private void ChangeQuantity(int change)
        {
            if (selected == null || confirming || trade == Trade.Gift)
                return;
            quantity = Mathf.Clamp(quantity + change, 1, Math.Max(1, MaximumQuantity));
            quantities[(trade, selected.id)] = quantity;
            Refresh();
        }

        private string MemberName(int id) => id == 0 ? Localize("自己", "Self") : career.PracticeMember(id).nickname;

        // Automatic navigation can otherwise move to the team sheet or the map behind the bag.
        private void BagNavigation(int length, int index)
        {
            var tab = tools ? foodTab : toolsTab;
            var item = index < 0 ? tab : bagRows[index];
            var action = tools ? back : use;
            tab.navigation = Links(null, length == 0 ? back : bagRows[0], null, back);
            for (int i = 0; i < length; i++)
                bagRows[i].navigation = Links(i == 0 ? tab : bagRows[i - 1],
                    i + 1 < length ? bagRows[i + 1] : action, null, action);
            use.navigation = Links(item, null, item, back);
            back.navigation = Links(item, null, tools || index < 0 ? item : use, null);

            static Navigation Links(Button up, Button down, Button left, Button right) => new Navigation
            {
                mode = Navigation.Mode.Explicit, selectOnUp = up, selectOnDown = down,
                selectOnLeft = left, selectOnRight = right
            };
        }

        private void Refresh()
        {
            bool gifting = trade == Trade.Gift;
            bool buying = trade == Trade.Buy;
            store.gameObject.SetActive(!gifting);
            bag.gameObject.SetActive(gifting);
            string title = gifting ? Localize("背包", "Bag") : merchant?.DisplayName ??
                LegacyPlayerCareer.FreeTime.locations.Single(location => location.id == scene).DisplayName;
            At(gifting ? bag : store, "Bg/Career Goods Title").text = title;
            funds.text = career.Money.ToString("N0", CultureInfo.InvariantCulture);
            date.text = FormatDate(career.Date) + "    " + (career.IsNoonFreeTime
                ? Localize("自由时间", "Free time") : Localize("晚上", "Evening"));
            bool result = acknowledge.gameObject.activeSelf;
            bool modal = confirming || result;
            question.supportRichText = storeDetail.supportRichText = BrowsingPlans;
            acknowledge.name = BrowsingPlans ? "Continue Career Plan Result" : "Continue Career Food Result";
            bag.GetComponent<CanvasGroup>().interactable = !modal && !picker.gameObject.activeSelf;
            feedback.enabled = !modal;
            transaction.SetActive(modal);
            if (modal)
                LegacyOpeningModalBackdrop.Show(transaction.transform, .94f);
            back.gameObject.SetActive(!modal);
            optionsGroup.SetActive(!result);
            waitInput.SetActive(modal);
            if (result)
                question.text = feedback.text;
            else if (confirming)
                ShowTransaction(buying);
            bool cancel = confirming || picker.gameObject.activeSelf;
            back.name = cancel ? "Cancel Career Goods Confirmation" :
                BrowsingPlans ? "Close Career Training Shop" : "Close Career Goods";
            Caption(back, cancel ? Localize("取消", "Cancel") : Localize("返回", "Back"));
            storePanel.name = BrowsingPlans ? "Career Training Plan Stock" : "UICareerStorePanel";
            confirm.name = BrowsingPlans ? "Buy Career Training Plan" : "Confirm Career Goods";
            less.gameObject.SetActive(true);
            more.gameObject.SetActive(true);
            if (!gifting)
            {
                back.navigation = Navigation.defaultNavigation;
                buy.gameObject.SetActive(!buying && !confirming);
                sell.gameObject.SetActive(buying && !confirming);
                openBag.gameObject.SetActive(!confirming);
                Caption(buy, merchant == null ? Localize("购买", "Buy") : Localize("训练计划", "Plans"));
                Caption(sell, Localize("出售", "Sell"));
                Caption(openBag, Localize("背包", "Bag"));
            }
            if (BrowsingPlans)
            {
                foreach (var row in storeRows)
                    row.gameObject.SetActive(false);
                RefreshPlans();
                FocusConfirm();
                return;
            }
            foreach (var row in planRows)
                row.gameObject.SetActive(false);

            var visible = VisibleFoods();
            var rows = gifting ? bagRows : storeRows;
            int length = tools ? slipMonths.Length : visible.Length;
            int index = tools ? selectedSlip : Array.IndexOf(visible, selected);
            var bagIcon = gifting ? (tools ? toolsTab : foodTab).transform.Find("Image").GetComponent<Image>().sprite : null;
            for (int i = 0; i < rows.Length; i++)
            {
                var row = rows[i];
                row.gameObject.SetActive(i < length);
                if (i >= length)
                    continue;
                row.interactable = !confirming;
                row.transform.Find("Selected").gameObject.SetActive(i == index);
                At(row.transform, "Text").text = tools ? SlipName(slipMonths[i]) : visible[i].DisplayName;
                if (gifting)
                {
                    row.name = tools ? $"Career Ballot Slip {slipMonths[i]}" : $"Career Food Row {i}";
                    row.transform.Find("Image").GetComponent<Image>().sprite = bagIcon;
                    At(row.transform, "Text_Count").text = tools ? "×1" : $"×{career.FoodCount(visible[i].id)}";
                }
                else
                    At(row.transform, "Text_cost").text = $"{(buying ? visible[i].cost : visible[i].cost / 2)}G";
            }

            if (gifting)
            {
                Caption(foodTab, Localize("食品", "Food"));
                Caption(toolsTab, Localize("道具", "Tools"));
                foodTab.interactable = tools && !confirming;
                toolsTab.interactable = !tools && !confirming;
                marker.anchoredPosition = new Vector2(tools ? 370 : 260, marker.anchoredPosition.y);
                var empty = At(bagPanel, "Text_NoGood");
                empty.gameObject.SetActive(length == 0);
                empty.text = tools ? Localize("没有道具。", "No tools.") : Localize("没有食品。", "No food.");
                bagName.gameObject.SetActive(length > 0);
                bagName.text = selected?.DisplayName ?? "";
                use.gameObject.SetActive(selected != null && !modal && !picker.gameObject.activeSelf);
                Caption(use, Localize("使用", "Use"));
                if (!modal && !picker.gameObject.activeSelf)
                    BagNavigation(length, index);
                FocusConfirm();
                if (selectedSlip >= 0)
                {
                    int month = slipMonths[selectedSlip];
                    bagName.text = SlipName(month);
                    bagDetail.text = Localize($"登记参加“本市{month}月最受欢迎电竞选手票选”活动的登记表，每月28至月底揭晓结果，当选的人可以获得奖金！",
                        $"Registration for the city's most popular esports player vote in {MonthName(month)}. Check the results from the 28th through the end of the month. The winner receives a cash prize!");
                    return;
                }
            }
            else
            {
                Caption(confirm, buying ? Localize("购买", "Buy") : Localize("出售", "Sell"));
                ShowStock(selected != null);
                confirm.interactable = quantity <= MaximumQuantity;
                storeName.text = selected?.DisplayName ?? "";
                At(storePanel, "detail/CurrentHave/Text (1)").text = Localize("已拥有", "Owned");
                At(storePanel, "detail/CurrentHave/Text").text = selected == null ? "—" : career.FoodCount(selected.id).ToString();
                At(storePanel, "detail/BuyItemPanel/Text").text = buying ? Localize("数量 / 库存", "Quantity / Stock")
                    : Localize("数量 / 持有", "Quantity / Owned");
                count.text = selected == null ? "—" : $"{quantity}/{(buying ? career.FoodStock(selected.id) : career.FoodCount(selected.id))}";
                less.interactable = !confirming && quantity > 1;
                more.interactable = !confirming && quantity < MaximumQuantity;
                var warning = At(storePanel, "detail/CantBuy");
                warning.text = Localize("购买后须至少剩余 1G。", "You must have at least 1G left after buying.");
                warning.gameObject.SetActive(buying && selected != null && MaximumQuantity == 0);
                FocusConfirm();
            }

            var detail = gifting ? bagDetail : storeDetail;
            if (selected == null)
            {
                detail.text = "";
                return;
            }

            detail.text = selected.DisplayDescription;
            if (selected.stress != 0)
                detail.text += $"\n{Localize("压力", "Stress")} {selected.stress:+0;-0;0}";
            if (selected.spirit != 0)
                detail.text += $"\n{Localize("精神", "Spirit")} {selected.spirit:+0;-0;0}";
            if (!gifting)
            {
                int price = quantity * (buying ? selected.cost : selected.cost / 2);
                detail.text += $"\n{(buying ? Localize("总价", "Total") : Localize("回收价", "Sell for"))} {price}G";
            }
            else if (confirming || fixedRecipient.HasValue)
            {
                int member = fixedRecipient ?? recipient;
                var before = career.FoodRecipientStats(member);
                string target = member == 0 ? Localize("自己食用", "Use on yourself") :
                    Localize($"赠送给 {MemberName(member)}", $"Give to {MemberName(member)}");
                detail.text += $"\n\n{target} ×1" +
                    $"\n{Localize("当前压力", "Current stress")} {before.Stress:0.#}    {Localize("当前精神", "Current spirit")} {before.Spirit:0.#}";
            }
        }

        private static string MonthName(int month) => CultureInfo.InvariantCulture.DateTimeFormat.GetMonthName(month);
        private static string SlipName(int month) => Localize($"{month}月参加登记", $"{MonthName(month)} registration");

        private static string ConditionChange((float Stress, float Spirit) before, (float Stress, float Spirit) after) =>
            $"{Localize("压力", "Stress")} {before.Stress:0.#} → {after.Stress:0.#}    " +
            $"{Localize("精神", "Spirit")} {before.Spirit:0.#} → {after.Spirit:0.#}";

        private string FoodForecast(int member)
        {
            if (career.PreviewFoodUse(selected.id, member) is not { } after)
                return Localize("无法使用该食品。", "This food is unavailable.");
            var before = career.FoodRecipientStats(member);
            return (before == after ? Localize("无变化，仍消耗 1 份", "No change. Uses 1 serving.") : Localize("预计", "Preview")) +
                "    " + ConditionChange(before, after);
        }

        private void ShowTransaction(bool buying)
        {
            LegacyPlayerCareerTrainingShopView.Highlight(approve, true);
            LegacyPlayerCareerTrainingShopView.Highlight(cancelTrade, false);
            approve.name = BrowsingPlans ? "Buy Career Training Plan" : "Confirm Career Goods";
            Caption(approve, trade == Trade.Gift ? Localize("确认使用", "Confirm use") :
                buying ? Localize("确认支付", "Pay") : Localize("确认出售", "Sell"));
            Caption(cancelTrade, Localize("取消", "Cancel"));
            if (trade == Trade.Gift)
            {
                string food = selected.DisplayName;
                question.text = (recipient == 0
                    ? Localize($"自己食用「{food}」×1？", $"Eat this yourself?    {food} ×1")
                    : Localize($"将「{food}」×1 给 {MemberName(recipient)} 食用？", $"Give this to {MemberName(recipient)}?    {food} ×1")) +
                    "\n" + FoodForecast(recipient);
            }
            else if (BrowsingPlans)
                question.text = Localize($"支付 {PlanPrice(offer.price)} 解锁「{offer.plan.DisplayName}」？",
                    $"Spend {PlanPrice(offer.price)} to unlock {offer.plan.DisplayName}?") +
                    "\n" + TrainingBalance(offer);
            else
            {
                int total = quantity * (buying ? selected.cost : selected.cost / 2);
                question.text = buying
                    ? Localize($"支付 {total}G 购买「{selected.DisplayName}」×{quantity}？", $"Buy {selected.DisplayName} ×{quantity} for {total}G?")
                    : Localize($"出售「{selected.DisplayName}」×{quantity}，获得 {total}G？", $"Sell {selected.DisplayName} ×{quantity} for {total}G?");
            }
        }

        private string PlanPrice(int price) => merchant.CostsFans ? Localize($"{price} 粉丝", price == 1 ? "1 fan" : $"{price} fans") : $"{price}G";

        private string TrainingBalance(LegacyPlayerCareer.TrainingOffer item)
        {
            // The merchant charges the unlock price now. A morning session draws from the new balance.
            var plan = item.plan;
            int remaining = (merchant.CostsFans ? career.CareerFans : career.Money) - item.price;
            string balance = Localize($"解锁后剩余 {PlanPrice(remaining)}", $"{PlanPrice(remaining)} left after unlock");
            if (merchant.CostsFans)
            {
                int gap = plan.fans - remaining;
                return balance + " · " + (gap > 0
                    ? Localize($"晨训还差 {gap} 名粉丝", gap == 1 ? "Training needs 1 more fan" : $"Training needs {gap} more fans")
                    : Localize($"晨训每次消耗 {plan.fans} 名粉丝", $"Training costs {plan.fans} fans per session"));
            }
            var trait = career.StatusTrait(plan.roleCharacter);
            int missing = plan.roleCharacterAbility - trait.Available;
            return balance + " · " + (missing > 0
                ? Localize($"晨训还差 {missing} 点{trait.Name}进度", $"Training needs {missing} more {trait.Name}")
                : Localize($"晨训每次消耗 {plan.roleCharacterAbility} 点{trait.Name}进度",
                    $"Training costs {plan.roleCharacterAbility} {trait.Name} per session"));
        }

        // UICareerStorePanel.Show keeps the title and the trade tabs outside _showPanel (detail).
        private void ShowStock(bool available)
        {
            storePanel.Find("detail").gameObject.SetActive(available);
            confirm.gameObject.SetActive(available && !confirming && !acknowledge.gameObject.activeSelf);
            At(storePanel, "Title/Text").text = (trade, available) switch
            {
                (Trade.Sell, false) => Localize("没有可出售的食品。", "No food to sell."),
                (Trade.Sell, true) => Localize("想要卖点什么？", "What will you sell?"),
                (_, false) when BrowsingPlans => Localize("本月计划已全部解锁。", "All plans unlocked this month."),
                (_, false) => Localize("本店商品已售罄。", "Sold out."),
                _ => Localize("想要买点什么？", "What will you buy?")
            };
        }

        private void RefreshPlans()
        {
            if (merchant.CostsFans)
                At(store, "Bg/Career Goods Title").text = Localize($"{merchant.DisplayName}　粉丝 {career.CareerFans}",
                    $"{merchant.DisplayName}    Fans {career.CareerFans}");
            if (offer == null || career.IsTrainingOfferSold(offer.id))
                offer = merchant.goods.FirstOrDefault(item => !career.IsTrainingOfferSold(item.id));
            ShowStock(offer != null);
            if (offer == null)
                return;
            for (int i = 0; i < planRows.Length; i++)
            {
                var row = planRows[i];
                bool stocked = i < merchant.goods.Length && !career.IsTrainingOfferSold(merchant.goods[i].id);
                row.gameObject.SetActive(stocked);
                if (!stocked)
                    continue;
                var item = merchant.goods[i];
                row.interactable = !confirming;
                row.transform.Find("Selected").gameObject.SetActive(item == offer);
                var icon = row.transform.Find("Image").GetComponent<Image>();
                icon.sprite = Resources.Load<Sprite>("PlayerCareer/FreeTime/training-shop-good");
                icon.preserveAspect = true;
                At(row.transform, "Text").text = item.plan.DisplayName;
                At(row.transform, "Text_cost").text = PlanPrice(item.price);
            }

            var warning = At(storePanel, "detail/CantBuy");
            At(storePanel, "detail/CurrentHave/Text (1)").text = Localize("已拥有", "Owned");
            At(storePanel, "detail/BuyItemPanel/Text").text = Localize("数量 / 库存", "Quantity / Stock");
            At(storePanel, "detail/CurrentHave/Text").text = "0";
            count.text = "1/1";
            less.interactable = more.interactable = false;
            var plan = offer.plan;
            bool available = career.CanBuyTraining(merchant, offer);
            string cost = career.TrainingUseCost(offer);
            string role = career.TrainingPlanClass(plan);
            storeName.text = plan.DisplayName;
            storeDetail.text = Localize(
                $"解锁 <color=#ffc600>{plan.DisplayName}</color> 训练计划\n" +
                $"选手经验    <color=#64df74>+{plan.exp}</color>\n最多训练英雄数量    {plan.heroCount}\n" +
                $"专用{role}英雄理解    <color=#64df74>+{plan.understand}</color>\n" +
                $"行动力    <color=#ff6e68>-{plan.stamina}</color>\n每次训练    <color=#ff6e68>-{cost}</color>\n次日起可在晨练中反复使用。",
                $"Unlock <color=#ffc600>{plan.DisplayName}</color>\n" +
                $"Player XP    <color=#64df74>+{plan.exp}</color>\nHeroes per session    {plan.heroCount}\n" +
                $"{role} knowledge    <color=#64df74>+{plan.understand}</color>\n" +
                $"Stamina    <color=#ff6e68>-{plan.stamina}</color>\nPer session    <color=#ff6e68>-{cost}</color>\nReusable in morning training from tomorrow.");
            warning.gameObject.SetActive(!available);
            warning.text = merchant.CostsFans
                ? Localize("兑换后须至少剩余 1 名粉丝。", "You must have at least 1 fan left after the exchange.")
                : Localize("购买后须至少剩余 1G。", "You must have at least 1G left after buying.");
            confirm.interactable = available;
            Caption(confirm, merchant.CostsFans ? Localize("兑换", "Exchange") : Localize("购买", "Buy"));
        }

        private void ConfirmPlan()
        {
            if (offer == null)
                return;
            if (!confirming)
            {
                confirming = true;
                feedback.text = "";
                Refresh();
                return;
            }

            string purchased = offer.plan.DisplayName;
            string balance = TrainingBalance(offer);
            bool applied = career.TryBuyTraining(scene, offer.id);
            confirming = false;
            feedback.text = applied ? Localize($"解锁 <color=#ffc600>{purchased}</color> 训练计划",
                $"Unlocked <color=#ffc600>{purchased}</color>.") + "\n" + balance :
                Localize("商品或余额已变化。", "The offer or balance has changed.");
            acknowledge.gameObject.SetActive(true);
            Refresh();
            if (applied)
                refreshProfile();
        }

        private void ChooseRecipient()
        {
            var members = career.TeamMembers();
            var lanes = LegacyMobaEnglish.LaneNames(Positions);
            prompt.text = Localize($"选择食用者 · {selected.DisplayName}", $"Choose a recipient · {selected.DisplayName}");
            for (int i = 0; i < recipients.Length; i++)
            {
                var row = recipients[i].transform;
                row.gameObject.SetActive(i < members.Count);
                if (i >= members.Count)
                    continue;
                int id = recipientIds[i] = members[i];
                recipients[i].navigation = new Navigation
                {
                    mode = Navigation.Mode.Explicit,
                    selectOnUp = i > 0 ? recipients[i - 1] : back,
                    selectOnDown = i + 1 < members.Count ? recipients[i + 1] : back
                };
                var member = career.PracticeMember(id);
                row.Find("Selected").gameObject.SetActive(false);
                row.Find("Role").GetComponent<Image>().sprite = Resources.Load<Sprite>(member.portrait);
                At(row, "Name").text = id == 0 ? $"{career.PlayerNickname} ({MemberName(id)})" : member.nickname;
                At(row, "Position/Text").text = lanes[id == 0 ? career.PlayerRole.position : member.position];
            }
            forecast.text = "";
            back.navigation = new Navigation
            {
                mode = Navigation.Mode.Explicit, selectOnUp = recipients[members.Count - 1], selectOnDown = recipients[0]
            };
            picker.gameObject.SetActive(true);
            Refresh();
        }

        private void Confirm()
        {
            try
            {
                if (acknowledge.gameObject.activeSelf)
                    return;
                if (BrowsingPlans)
                    ConfirmPlan();
                else
                    ConfirmFood();
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException)
            {
                feedback.text = Localize("保存失败，请重试。", "Save failed. Please try again.");
                if (transaction.activeSelf)
                {
                    ShowTransaction(trade == Trade.Buy);
                    question.text += "\n" + feedback.text;
                    Caption(approve, Localize("重试", "Retry"));
                }
            }
        }

        private void ConfirmFood()
        {
            if (selected == null || picker.gameObject.activeSelf || acknowledge.gameObject.activeSelf)
                return;
            if (quantity > MaximumQuantity)
            {
                if (trade == Trade.Gift)
                {
                    ChangePage(Trade.Gift);
                    feedback.text = Localize("无法使用该食品。", "This food is unavailable.");
                }
                return;
            }
            if (!confirming)
            {
                feedback.text = "";
                if (trade == Trade.Gift && !fixedRecipient.HasValue)
                    ChooseRecipient();
                else
                {
                    if (fixedRecipient.HasValue)
                        recipient = fixedRecipient.Value;
                    confirming = true;
                    Refresh();
                }
                return;
            }
            (float Stress, float Spirit) before = trade == Trade.Gift ? career.FoodRecipientStats(recipient) : default;
            bool applied = trade switch
            {
                Trade.Buy => career.TryBuyFood(scene, selected.id, quantity),
                Trade.Sell => career.TrySellFood(scene, selected.id, quantity),
                _ => career.TryGiftFood(selected.id, recipient)
            };

            quantities.Remove((trade, selected.id));
            var remaining = VisibleFoods();
            var next = remaining.Contains(selected) ? selected : remaining.FirstOrDefault();
            if (!applied)
            {
                Select(next);
                feedback.text = trade == Trade.Gift ? Localize("无法使用该食品。", "This food is unavailable.") :
                    Localize("商品或资金已变化。", "Stock or funds have changed.");
                return;
            }
            if (trade == Trade.Gift)
            {
                var after = career.FoodRecipientStats(recipient);
                string serving = selected.EnglishServing;
                feedback.text = (recipient == 0
                    ? Localize($"你已食用「{selected.DisplayName}」。", $"You ate {serving}.")
                    : Localize($"{MemberName(recipient)} 已食用「{selected.DisplayName}」。", $"{MemberName(recipient)} ate {serving}.")) +
                    "\n" + ConditionChange(before, after);
                selected = next;
                confirming = false;
                acknowledge.gameObject.SetActive(true);
                Refresh();
            }
            else
            {
                Select(next);
                feedback.text = trade == Trade.Buy ? Localize("已放入背包。", "Added to your bag.") : Localize("已出售。", "Sold.");
            }
            refreshProfile();
        }
    }
}
