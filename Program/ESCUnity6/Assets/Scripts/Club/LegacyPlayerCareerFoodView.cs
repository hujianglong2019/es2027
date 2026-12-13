using System;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using static ESportsClub.Club.LegacyOpeningBusinessView;
using static ESportsClub.Club.LegacyOpeningScheduleView;

namespace ESportsClub.Club
{
    internal sealed class LegacyPlayerCareerFoodView
    {
        private readonly RectTransform root;
        private readonly Text title, detail, amount, feedback;
        private readonly Button buy, sell, bag, less, more, confirm, cancel;
        private readonly Button[] foods = new Button[3], recipients = new Button[6];
        private readonly Action refreshProfile;
        private LegacyPlayerCareer career;
        private LegacyPlayerCareer.FoodTrade trade;
        private LegacyPlayerCareer.RestaurantFood selected;
        private int scene, quantity, recipient;
        private bool confirming;

        internal LegacyPlayerCareerFoodView(Transform owner, Font font, Action refreshProfile)
        {
            this.refreshProfile = refreshProfile;
            root = Rect("Career Restaurant Shop and Bag", owner, Vector2.zero, Vector2.one);
            root.gameObject.AddComponent<Image>().color = new Color(.015f, .025f, .036f, .86f);
            var window = Rect("Career Goods Window", root, new Vector2(.20f, .14f), new Vector2(.84f, .86f));
            window.gameObject.AddComponent<Image>().color = new Color(.045f, .067f, .086f);
            title = Label("Career Goods Title", window, font, "", 28, new Vector2(.04f, .87f), new Vector2(.75f, .98f), TextAnchor.MiddleLeft);
            AddButton("Close Career Goods", window, font, "关闭", new Vector2(.82f, .885f), new Vector2(.96f, .96f), Hide);
            buy = AddButton("Career Goods Buy Tab", window, font, "购买", new Vector2(.04f, .77f), new Vector2(.20f, .85f),
                () => SetTrade(LegacyPlayerCareer.FoodTrade.Buy));
            sell = AddButton("Career Goods Sell Tab", window, font, "出售", new Vector2(.21f, .77f), new Vector2(.37f, .85f),
                () => SetTrade(LegacyPlayerCareer.FoodTrade.Sell));
            bag = AddButton("Career Goods Bag Tab", window, font, "背包", new Vector2(.38f, .77f), new Vector2(.54f, .85f),
                () => SetTrade(LegacyPlayerCareer.FoodTrade.Gift));
            for (int index = 0; index < foods.Length; index++)
            {
                int item = index;
                float bottom = .58f - index * .15f;
                foods[item] = AddButton($"Career Food Row {item}", window, font, "", new Vector2(.04f, bottom), new Vector2(.40f, bottom + .11f),
                    () => Select(VisibleFoods()[item]));
            }
            var icon = Rect("Original Restaurant Item Icon", window, new Vector2(.46f, .58f), new Vector2(.56f, .71f));
            var texture = icon.gameObject.AddComponent<RawImage>();
            texture.texture = Resources.Load<Texture2D>("PlayerCareer/FreeTime/restaurant-item");
            texture.raycastTarget = false;
            var fit = icon.gameObject.AddComponent<AspectRatioFitter>();
            fit.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
            fit.aspectRatio = 44f / 52f;
            detail = Label("Career Food Details", window, font, "", 22, new Vector2(.59f, .49f), new Vector2(.95f, .73f), TextAnchor.UpperLeft);
            for (int index = 0; index < recipients.Length; index++)
            {
                int slot = index;
                float x = .46f + (index % 3) * .165f;
                float y = .32f - (index / 3) * .10f;
                recipients[index] = AddButton($"Career Food Recipient {index}", window, font, "", new Vector2(x, y), new Vector2(x + .15f, y + .075f),
                    () =>
                    {
                        recipient = career.TeamMembers()[slot];
                        confirming = true;
                        Refresh();
                    });
            }
            less = AddButton("Decrease Career Goods Quantity", window, font, "−", new Vector2(.46f, .34f), new Vector2(.54f, .43f), () => ChangeQuantity(-1));
            amount = Label("Career Goods Quantity", window, font, "", 23, new Vector2(.56f, .34f), new Vector2(.65f, .43f), TextAnchor.MiddleCenter);
            more = AddButton("Increase Career Goods Quantity", window, font, "+", new Vector2(.67f, .34f), new Vector2(.75f, .43f), () => ChangeQuantity(1));
            confirm = AddButton("Confirm Career Goods", window, font, "", new Vector2(.76f, .06f), new Vector2(.96f, .16f), Confirm);
            cancel = AddButton("Cancel Career Goods Confirmation", window, font, "取消", new Vector2(.59f, .06f), new Vector2(.73f, .16f),
                () => { confirming = false; Refresh(); });
            feedback = Label("Career Goods Feedback", window, font, "", 19, new Vector2(.04f, .045f), new Vector2(.57f, .19f), TextAnchor.MiddleLeft);
            Hide();
        }

        internal void Show(LegacyPlayerCareer state, int restaurant = 0)
        {
            career = state;
            scene = restaurant;
            root.SetAsLastSibling();
            root.gameObject.SetActive(true);
            SetTrade(scene == 0 ? LegacyPlayerCareer.FoodTrade.Gift : LegacyPlayerCareer.FoodTrade.Buy);
        }

        internal void Hide() => root.gameObject.SetActive(false);

        internal bool TryClose()
        {
            if (!root.gameObject.activeInHierarchy)
                return false;
            Hide();
            return true;
        }

        private LegacyPlayerCareer.RestaurantFood[] VisibleFoods() => career.Foods.Where(food =>
            trade == LegacyPlayerCareer.FoodTrade.Buy ? food.scene == scene : career.FoodCount(food.id) > 0).ToArray();

        private void SetTrade(LegacyPlayerCareer.FoodTrade value)
        {
            trade = value;
            Select(VisibleFoods().FirstOrDefault());
        }

        private void Select(LegacyPlayerCareer.RestaurantFood food)
        {
            selected = food;
            quantity = 1;
            confirming = false;
            feedback.text = "";
            Refresh();
        }

        private int MaximumQuantity => selected == null ? 0 : trade == LegacyPlayerCareer.FoodTrade.Buy
            ? career.BuyableFoodCount(selected.id) : career.FoodCount(selected.id);

        private void ChangeQuantity(int change)
        {
            quantity = Mathf.Clamp(quantity + change, 1, Math.Max(1, MaximumQuantity));
            Refresh();
        }

        private string MemberName(int id) => id == 0 ? "自己" : career.ActorName(id);

        private void Refresh()
        {
            bool gifting = trade == LegacyPlayerCareer.FoodTrade.Gift;
            title.text = $"{(gifting ? "背包" : "餐厅商店")}　资金 {career.Money}G";
            buy.gameObject.SetActive(scene != 0);
            sell.gameObject.SetActive(scene != 0);
            bag.gameObject.SetActive(scene != 0);
            var visible = VisibleFoods();
            for (int index = 0; index < foods.Length; index++)
            {
                foods[index].gameObject.SetActive(index < visible.Length);
                if (index >= visible.Length)
                    continue;
                var food = visible[index];
                int count = trade == LegacyPlayerCareer.FoodTrade.Buy ? career.FoodStock(food.id) : career.FoodCount(food.id);
                foods[index].GetComponentInChildren<Text>().text = $"{food.name} ×{count}";
            }
            detail.text = selected == null ? "背包里没有商品。" : $"{selected.name}\n{selected.description}";
            int price = selected == null ? 0 : quantity * (trade == LegacyPlayerCareer.FoodTrade.Buy ? selected.cost : selected.cost / 2);
            if (selected != null && !gifting)
                detail.text += $"\n{(trade == LegacyPlayerCareer.FoodTrade.Buy ? "总价" : "回收价")} {price}G";
            if (confirming && gifting)
                detail.text += $"\n赠送给 {MemberName(recipient)}";
            var members = career.TeamMembers();
            for (int index = 0; index < recipients.Length; index++)
            {
                bool active = gifting && selected != null && !confirming && index < members.Count;
                recipients[index].gameObject.SetActive(active);
                if (active)
                    recipients[index].GetComponentInChildren<Text>().text = MemberName(members[index]);
            }
            bool showQuantity = !gifting && selected != null && !confirming;
            less.gameObject.SetActive(showQuantity);
            more.gameObject.SetActive(showQuantity);
            amount.gameObject.SetActive(showQuantity);
            less.interactable = quantity > 1;
            more.interactable = quantity < MaximumQuantity;
            amount.text = quantity.ToString();
            cancel.gameObject.SetActive(confirming);
            confirm.gameObject.SetActive(selected != null && (!gifting || confirming));
            confirm.interactable = quantity <= MaximumQuantity;
            confirm.GetComponentInChildren<Text>().text = trade switch
            {
                LegacyPlayerCareer.FoodTrade.Buy => confirming ? "确认购买" : "购买",
                LegacyPlayerCareer.FoodTrade.Sell => confirming ? "确认出售" : "出售",
                _ => "确认赠送"
            };
        }

        private void Confirm()
        {
            if (selected == null || quantity > MaximumQuantity)
                return;
            if (!confirming)
            {
                confirming = true;
                Refresh();
                return;
            }
            bool applied;
            try
            {
                applied = trade switch
                {
                    LegacyPlayerCareer.FoodTrade.Buy => career.TryBuyFood(scene, selected.id, quantity),
                    LegacyPlayerCareer.FoodTrade.Sell => career.TrySellFood(scene, selected.id, quantity),
                    _ => career.TryGiftFood(selected.id, recipient)
                };
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException)
            {
                feedback.text = "保存失败，请重试。";
                return;
            }
            if (applied)
            {
                if (trade != LegacyPlayerCareer.FoodTrade.Buy && career.FoodCount(selected.id) == 0)
                    selected = VisibleFoods().FirstOrDefault();
                feedback.text = trade switch
                {
                    LegacyPlayerCareer.FoodTrade.Buy => "已放入背包。",
                    LegacyPlayerCareer.FoodTrade.Sell => "已出售。",
                    _ => $"已赠送给 {MemberName(recipient)}。"
                };
                refreshProfile();
            }
            else
                feedback.text = "商品或资金已变化。";
            confirming = false;
            quantity = 1;
            Refresh();
        }
    }
}
