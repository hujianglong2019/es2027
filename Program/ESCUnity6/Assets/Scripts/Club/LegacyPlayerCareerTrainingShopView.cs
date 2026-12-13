using System;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using static ESportsClub.Club.LegacyOpeningBusinessView;
using static ESportsClub.Club.LegacyOpeningScheduleView;

namespace ESportsClub.Club
{
    internal sealed class LegacyPlayerCareerTrainingShopView
    {
        private readonly RectTransform root, dialogue, stock;
        private readonly Text title, copy, balance, detail;
        private readonly Button forward, accept, decline, buy, cancel;
        private readonly Button[] rows = new Button[6];
        private readonly Action refreshProfile;
        private LegacyPlayerCareer career;
        private LegacyPlayerCareer.TrainingShop shop;
        private LegacyPlayerCareer.TrainingOffer selected;
        private string[] lines;
        private Action afterDialogue;
        private int line;
        private bool confirming;

        internal LegacyPlayerCareerTrainingShopView(Transform parent, Font font, Action refreshProfile)
        {
            this.refreshProfile = refreshProfile;
            root = Rect("Career Training Plan Merchant", parent, Vector2.zero, Vector2.one);
            root.gameObject.AddComponent<Image>().color = new Color(.015f, .025f, .036f, .86f);
            var window = Rect("Career Training Plan Shop Window", root, new Vector2(.22f, .12f), new Vector2(.91f, .85f));
            window.gameObject.AddComponent<Image>().color = new Color(.045f, .067f, .086f);
            title = Label("Career Training Plan Shop Title", window, font, "", 28, new Vector2(.05f, .85f),
                new Vector2(.75f, .97f), TextAnchor.MiddleLeft);
            AddButton("Close Career Training Shop", window, font, "关闭", new Vector2(.83f, .87f), new Vector2(.96f, .96f), Hide);
            dialogue = Rect("Career Training Merchant Dialogue", window, Vector2.zero, Vector2.one);
            copy = Label("Career Training Merchant Copy", dialogue, font, "", 24, new Vector2(.05f, .30f),
                new Vector2(.95f, .77f), TextAnchor.MiddleLeft);
            forward = AddButton("Advance Career Training Merchant", dialogue, font, "继续", new Vector2(.76f, .09f),
                new Vector2(.96f, .20f), ShowDialogueLine);
            accept = AddButton("Accept Career Training Merchant", dialogue, font, "", new Vector2(.52f, .09f),
                new Vector2(.72f, .20f), VisitShop);
            decline = AddButton("Decline Career Training Merchant", dialogue, font, "", new Vector2(.76f, .09f),
                new Vector2(.96f, .20f), () => StartDialogue(new[] { shop.decline }, Hide));

            stock = Rect("Career Training Plan Stock", window, Vector2.zero, Vector2.one);
            balance = Label("Career Training Shop Balance", stock, font, "", 22, new Vector2(.05f, .74f),
                new Vector2(.95f, .83f), TextAnchor.MiddleLeft);
            for (int index = 0; index < rows.Length; index++)
            {
                int row = index;
                float y = .62f - row * .093f;
                rows[row] = AddButton($"Select Career Training Offer {row}", stock, font, "", new Vector2(.05f, y),
                    new Vector2(.50f, y + .078f), () => { selected = shop.goods[row]; confirming = false; RefreshStock(); });
            }
            var icon = Rect("Original Career Training Plan Icon", stock, new Vector2(.54f, .54f), new Vector2(.64f, .71f));
            var image = icon.gameObject.AddComponent<Image>();
            image.sprite = Resources.Load<Sprite>("PlayerCareer/FreeTime/training-shop-plan");
            image.preserveAspect = true;
            image.raycastTarget = false;
            detail = Label("Career Training Offer Details", stock, font, "", 21, new Vector2(.66f, .24f),
                new Vector2(.96f, .71f), TextAnchor.UpperLeft);
            buy = AddButton("Buy Career Training Plan", stock, font, "", new Vector2(.76f, .09f),
                new Vector2(.96f, .20f), Buy);
            cancel = AddButton("Cancel Career Training Purchase", stock, font, "取消", new Vector2(.58f, .09f),
                new Vector2(.73f, .20f), () => { confirming = false; RefreshStock(); });
            Hide();
        }

        internal void Show(LegacyPlayerCareer state, LegacyPlayerCareer.TrainingShop merchant)
        {
            career = state;
            shop = merchant;
            root.SetAsLastSibling();
            root.gameObject.SetActive(true);
            StartDialogue(shop.greeting, ShowChoices);
        }

        internal void Hide() => root.gameObject.SetActive(false);

        internal bool TryClose()
        {
            if (!root.gameObject.activeSelf)
                return false;
            Hide();
            return true;
        }

        private void StartDialogue(string[] text, Action next)
        {
            lines = text;
            afterDialogue = next;
            line = 0;
            dialogue.gameObject.SetActive(true);
            stock.gameObject.SetActive(false);
            title.text = shop.merchant;
            accept.gameObject.SetActive(false);
            decline.gameObject.SetActive(false);
            forward.gameObject.SetActive(true);
            ShowDialogueLine();
        }

        private void ShowDialogueLine()
        {
            if (line == lines.Length)
                afterDialogue();
            else
                copy.text = career.Substitute(lines[line++]);
        }

        private void ShowChoices()
        {
            forward.gameObject.SetActive(false);
            accept.gameObject.SetActive(true);
            decline.gameObject.SetActive(true);
            accept.GetComponentInChildren<Text>().text = shop.choices[0];
            decline.GetComponentInChildren<Text>().text = shop.choices[1];
        }

        private void VisitShop()
        {
            if (!career.CanTradeForTraining(shop))
                StartDialogue(shop.refused, Hide);
            else
                StartDialogue(shop.approved, OpenStock);
        }

        private string Price(int amount) => shop.CostsFans ? $"{amount} 粉丝" : $"{amount}G";

        private void OpenStock()
        {
            title.text = shop.name;
            dialogue.gameObject.SetActive(false);
            stock.gameObject.SetActive(true);
            selected = shop.goods[0];
            confirming = false;
            RefreshStock();
        }

        private void RefreshStock()
        {
            balance.text = shop.CostsFans ? $"当前粉丝 {career.CareerFans}" : $"当前资金 {career.Money}G";
            foreach (var (row, index) in rows.Select((row, index) => (row, index)))
            {
                row.gameObject.SetActive(index < shop.goods.Length);
                if (index >= shop.goods.Length)
                    continue;
                var offer = shop.goods[index];
                string cost = career.IsTrainingOfferSold(offer.id) ? "已购" : Price(offer.price);
                row.GetComponentInChildren<Text>().text = $"{offer.plan.name}　{cost}";
            }
            var plan = selected.plan;
            string trait = career.TrainingPlanTraitCost(plan);
            string fans = plan.fans == 0 ? "" : $"\n每次消耗 {plan.fans} 粉丝";
            detail.text = $"{plan.name}\nLv. {plan.level}　{career.TrainingPlanClass(plan)}\n经验 +{plan.exp}　理解 +{plan.understand}\n体力 -{plan.stamina}" +
                (trait.Length == 0 ? "" : $"\n{trait}") + fans;
            buy.interactable = career.CanBuyTraining(shop, selected);
            buy.GetComponentInChildren<Text>().text = confirming ? $"确认支付 {Price(selected.price)}" :
                career.IsTrainingOfferSold(selected.id) ? "已购" : buy.interactable ? "购买" : "余额不足";
            cancel.gameObject.SetActive(confirming);
        }

        private void Buy()
        {
            if (!confirming)
                confirming = true;
            else
            {
                confirming = false;
                if (career.TryBuyTraining(shop.scene, selected.id))
                    refreshProfile();
            }
            RefreshStock();
        }
    }
}
