using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using static ESportsClub.Club.LegacyOpeningCareerMenu;
using Member = ESportsClub.Club.LegacyOpeningLeague.LeagueMember;
using Product = ESportsClub.Club.LegacyOpeningEndorsements.Product;

namespace ESportsClub.Club
{
    internal sealed class LegacyOpeningEndorsementView
    {
        private const string Path = "UI/Club/";
        private static readonly Lazy<Dictionary<int, Sprite>> Icons = new(() =>
            Resources.LoadAll<Sprite>("UI/UIPeripheralProduct/PeripheralProduct")
                .Where(sprite => int.TryParse(sprite.name, out _))
                .ToDictionary(sprite => int.Parse(sprite.name, CultureInfo.InvariantCulture)));
        private readonly Transform root, overview, overviewShell, unlock, assign, credit, creditEntry;
        private readonly ProductList unlockProducts, assignedProducts;
        private readonly Rows slots;
        private readonly Transform players;
        private readonly List<Transform> playerCards = new();
        private readonly Action changed;
        private readonly Action<Member> openPlayer;
        private readonly Button start, spend;
        private readonly Font font;
        private LegacyOpeningLeague league;
        private DateTime day;
        private Product selected, toUnlock;
        private int slot, member;

        internal bool IsOpen => root.gameObject.activeInHierarchy;

        internal LegacyOpeningEndorsementView(Transform parent, Font font, Action change, Action sponsors, Action publicity, Action close, Action<Member> openPlayer)
        {
            this.font = font;
            changed = change;
            this.openPlayer = openPlayer;
            var overlay = new GameObject("Original Business Endorsements", typeof(RectTransform), typeof(Image));
            root = overlay.transform;
            root.SetParent(parent, false);
            Stretch((RectTransform)root);
            overlay.GetComponent<Image>().color = Color.clear;
            Transform shell = overviewShell = Shell(root, "商业经营", true);
            Button sponsorTab = Bind(shell, "TabsBg/1 (0)", "Endorsement Sponsors Tab", () => sponsors());
            TextLabel(sponsorTab.transform, "Text", "赞助商");
            TextLabel(shell, "TabsBg/1 (1)/Text", "投资代言");
            Button publicityTab = Bind(shell, "TabsBg/1 (2)", "Endorsement Publicity Tab", () => publicity());
            TextLabel(publicityTab.transform, "Text", "公关推广");
            Bind(shell, "Btn_Close", "Close Business Endorsements", () => close());
            overview = Instantiate(Path + "business_endorsements", shell, "Peripheral", font).transform;
            overview.gameObject.SetActive(true);
            Button unlockButton = Bind(overview, "BtnUnLockPlan", "Open Business Plan Unlock", OpenUnlock);
            unlockButton.GetComponentInChildren<Text>(true).text = "解锁商业方案";
            slots = new Rows(overview, "Scroll View", "Item");

            unlock = Instantiate(Path + "business_endorsement_unlock", root, "UIFacilityPeripheralBuy", font).transform;
            Shell(unlock, "解锁商业方案", false);
            unlockProducts = new ProductList(unlock.Find("bg"), "Scroll View", RefreshUnlock);
            Button unlockBack = Bind(unlock, "bg/Btn/btnConfirm", "Close Business Plan Unlock", () => Activate(overview));
            unlockBack.GetComponentInChildren<Text>(true).text = "确认";

            assign = Instantiate(Path + "business_endorsement_assign", root, "UIFacilityPeripheralAdd", font).transform;
            Shell(assign, "商业方案", false);
            assignedProducts = new ProductList(assign.Find("bg"), "SelectPlan/Scroll View", RefreshAssign);
            players = assign.Find("bg/SelectPlan/Player/Row");
            players.GetChild(0).gameObject.SetActive(false);
            start = Bind(assign, "bg/Btn/btnConfirm", "Start Business Plan", StartPlan);
            start.GetComponentInChildren<Text>(true).text = "确认";
            var cancel = Bind(assign, "bg/Btn/btnCancel", "Cancel Business Plan", () => Activate(overview));
            cancel.GetComponentInChildren<Text>(true).text = "取消";

            credit = Instantiate(Path + "business_endorsement_credit", root, "UIFinanceExpenseCredit", font).transform;
            spend = Bind(credit, "bg/btnConfirm", "Confirm Business Plan Unlock", SpendCredit);
            var creditBack = Bind(credit, "bg/btnCancel", "Cancel Business Plan Unlock", () => credit.gameObject.SetActive(false));
            spend.GetComponentInChildren<Text>(true).text = "确认";
            var creditPanel = spend.transform.parent;
            var creditScroll = creditPanel.Find("detailMultiple/Scroll View").GetComponent<ScrollRect>();
            Stretch(creditScroll.viewport);
            creditPanel.Find("detailSingle").gameObject.SetActive(false);
            creditPanel.Find("detailDouble").gameObject.SetActive(false);
            creditPanel.Find("detailMultiple").gameObject.SetActive(true);
            var creditTemplate = creditPanel.Find("detailMultiple/detailDouble");
            creditEntry = UnityEngine.Object.Instantiate(creditTemplate, creditScroll.content, false);
            creditTemplate.gameObject.SetActive(false);
            creditEntry.gameObject.SetActive(true);
            var row = (RectTransform)creditEntry;
            row.anchorMin = row.anchorMax = new Vector2(0.5f, 1f);
            row.pivot = new Vector2(0.5f, 1f);
            row.anchoredPosition = Vector2.zero;
            creditScroll.content.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, row.rect.height);
            creditBack.GetComponentInChildren<Text>(true).text = "取消";
            Close();
        }

        internal void Show(LegacyOpeningLeague state, DateTime date)
        {
            (league, day) = (state, date.Date);
            root.SetAsLastSibling();
            root.gameObject.SetActive(true);
            Activate(overview);
        }

        internal void Close() => root.gameObject.SetActive(false);

        private Transform Shell(Transform parent, string title, bool tabs)
        {
            var shell = Instantiate(Path + "business_publicity_shell", parent, "UICenter", font).transform;
            shell.SetAsFirstSibling();
            shell.gameObject.SetActive(true);
            shell.Find("Time").gameObject.SetActive(false);
            shell.Find("TabsBg").gameObject.SetActive(tabs);
            shell.Find("Btn_Close").gameObject.SetActive(tabs);
            TextLabel(shell, "Title/Text", title);
            if (tabs)
            {
                var tabBar = (RectTransform)shell.Find("TabsBg");
                tabBar.Find("1 (3)").gameObject.SetActive(false);
                tabBar.Find("1 (4)").gameObject.SetActive(false);
                LayoutRebuilder.ForceRebuildLayoutImmediate(tabBar);
                var highlight = (RectTransform)tabBar.Find("Btn_Select");
                var selectedTab = (RectTransform)tabBar.Find("1 (1)");
                highlight.anchoredPosition = selectedTab.anchoredPosition;
                highlight.sizeDelta = selectedTab.sizeDelta;
            }
            else
                ((RectTransform)shell).anchoredPosition = Vector2.zero;
            return shell;
        }

        private void Activate(Transform pane)
        {
            overviewShell.gameObject.SetActive(pane == overview);
            unlock.gameObject.SetActive(pane == unlock);
            assign.gameObject.SetActive(pane == assign);
            credit.gameObject.SetActive(false);
            if (pane == overview)
                RefreshOverview();
        }

        private void RefreshOverview()
        {
            var business = league.Endorsements;
            int unlockedCount = LegacyOpeningEndorsements.Products.Count(business.CanUnlock);
            overview.Find("Num").gameObject.SetActive(unlockedCount != 0);
            TextLabel(overview, "Num/Text", unlockedCount.ToString());
            bool ready = business.ReadyProducts.Any();
            slots.Show(LegacyOpeningEndorsements.SlotLevels.Count, (row, index) =>
            {
                var plan = business.ActiveIn(index);
                bool open = business.UnlockedSlot(index, day);
                var add = (row.Find("BtnAdd") ?? row.Find("Business Slot " + index)).GetComponent<Button>();
                add.gameObject.SetActive(open && plan == null);
                add.interactable = ready;
                add.gameObject.name = "Business Slot " + index;
                TextLabel(add.transform, "Text", "无可用的商业方案");
                add.transform.Find("Text").gameObject.SetActive(!ready);
                SetClick(add, () => OpenAssign(index));
                row.Find("BtnLock").gameObject.SetActive(!open);
                TextLabel(row, "BtnLock/Text", $"周边室{LegacyOpeningEndorsements.SlotLevels[index]}级解锁");
                row.Find("Active").gameObject.SetActive(plan != null);
                if (plan == null)
                    return;
                PaintProduct(row.Find("Active"), plan.Product);
                var progress = row.Find("Active/days/Slider");
                var fill = (RectTransform)progress.Find("sVlue");
                float elapsed = Mathf.Clamp01((day - plan.Start).Days / (float)plan.Product.Days);
                fill.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal,
                    ((RectTransform)progress.Find("slider (1)")).rect.width * elapsed);
                TextLabel(progress, "Text", $"{Math.Max(0, (plan.End - day).Days)}天");
                progress.gameObject.SetActive(true);
                row.Find("Active/days/Panel").gameObject.SetActive(false);
                FillPlayer(row.Find("Active/head"), league.AllPlayerMembers.FirstOrDefault(player => player.Id == plan.member), font);
            });
        }

        private void OpenUnlock()
        {
            unlockProducts.Reset();
            Activate(unlock);
            RefreshUnlock();
        }

        private void RefreshUnlock()
        {
            unlockProducts.Show(LegacyOpeningEndorsements.Products, (row, product) =>
            {
                var buy = row.Find("Active/Buy");
                buy.gameObject.SetActive(true);
                TextLabel(buy, "Cost/Name (4)", product.Credit.ToString());
                var button = buy.Find("BtnBuy").GetComponent<Button>();
                bool unlocked = league.Endorsements.IsUnlocked(product);
                button.interactable = league.Endorsements.CanUnlock(product);
                TextLabel(button.transform, "Text", unlocked ? "已解锁" : "解锁");
                buy.Find("NoEnough").gameObject.SetActive(!unlocked && !button.interactable);
                row.name = $"Unlock Product {product.Id}";
                SetClick(button, () => ReviewCredit(product));
            });
        }

        private void ReviewCredit(Product product)
        {
            if (!league.Endorsements.CanUnlock(product))
                return;
            toUnlock = product;
            var pane = spend.transform.parent;
            TextLabel(creditEntry, "name", "解锁商业方案");
            TextLabel(creditEntry, "cost", $"-{product.Credit}");
            TextLabel(pane, "total/cost", LegacyTitleGameSettings.FormatMoney(-product.Credit));
            TextLabel(pane, "title", "确认支出");
            TextLabel(pane, "current/text", "当前信用币");
            TextLabel(pane, "current/finance", league.Communication.AvailableCredit.ToString());
            credit.SetAsLastSibling();
            credit.gameObject.SetActive(true);
        }

        private void SpendCredit()
        {
            if (!credit.gameObject.activeSelf || !league.Endorsements.TryUnlock(toUnlock, day))
                return;
            credit.gameObject.SetActive(false);
            RefreshUnlock();
            changed();
        }

        private void OpenAssign(int index)
        {
            slot = index;
            selected = null;
            member = 0;
            assignedProducts.Reset();
            Activate(assign);
            RefreshAssign();
        }

        private void RefreshAssign()
        {
            var catalog = league.Endorsements.ReadyProducts;
            if (selected != null && (!catalog.Contains(selected) || !assignedProducts.Matches(selected)))
                selected = null;
            assignedProducts.Show(catalog, (row, product) =>
            {
                row.Find("Active/Buy").gameObject.SetActive(false);
                row.Find("Active/select").gameObject.SetActive(selected == product);
                row.name = $"Assign Product {product.Id}";
                SetClick(row.GetComponent<Button>(), () => { selected = product; RefreshAssign(); });
            });
            players.parent.gameObject.SetActive(selected?.RequiresPlayer == true);
            if (selected?.RequiresPlayer == true)
                RefreshPlayers();
            string warning = selected == null ? "" : league.Endorsements.StartBlock(slot, selected, member, day);
            TextLabel(assign, "bg/warning", warning);
            assign.Find("bg/warning").gameObject.SetActive(warning.Length > 0);
            start.interactable = selected != null && warning.Length == 0;
        }

        private void RefreshPlayers()
        {
            var roster = league.AllPlayerMembers.ToArray();
            while (playerCards.Count < roster.Length)
                playerCards.Add(UnityEngine.Object.Instantiate(players.GetChild(0), players, false));
            for (int i = 0; i < playerCards.Count; i++)
            {
                var row = playerCards[i];
                row.gameObject.SetActive(i < roster.Length);
                if (i >= roster.Length)
                    continue;
                var player = roster[i];
                FillPlayer(row.Find("head"), player, font);
                row.Find("Bg/select").gameObject.SetActive(member == player.Id);
                row.name = $"Endorser {player.Id}";
                SetClick(row.GetComponent<Button>(), () =>
                {
                    member = player.Id;
                    RefreshAssign();
                    openPlayer(player);
                });
            }
        }

        private void StartPlan()
        {
            if (!assign.gameObject.activeSelf || !league.Endorsements.TryStart(slot, selected, member, day))
                return;
            Activate(overview);
            changed();
        }

        internal static void PaintProduct(Transform card, Product product)
        {
            TextLabel(card, "type", product.RequiresPlayer ? "产品代言" : "投资");
            TextLabel(card, "product", product.Name);
            card.Find("product/Icon").GetComponent<Image>().sprite = Icons.Value[product.Icon];
            TextLabel(card, "level", $"等级{product.Level}");
            TextLabel(card, "require", "要求");
            TextLabel(card, "require/text", product.MinFans == 0 ? "-" : $"选手粉丝数大于{product.MinFans}");
            TextLabel(card, "returncycle", "回报周期");
            TextLabel(card, "returncycle/Panel/Text", product.Periods.ToString());
            TextLabel(card, "days", product.RequiresPlayer ? "代言时间" : "投资时间");
            TextLabel(card, "days/Panel/Text", $"{product.Days}天");
            card.Find("days/Panel").gameObject.SetActive(true);
            TextLabel(card, "Income", "回报");
            TextLabel(card, "Income/CostMoney/value", LegacyTitleGameSettings.FormatMoney(product.Revenue));
            TextLabel(card, "cost", "花费");
            var costRoot = card.Find("cost");
            foreach (Transform cost in costRoot)
                if (cost.name.StartsWith("Cost", StringComparison.Ordinal))
                    cost.gameObject.SetActive(string.Equals(cost.name,
                        product.CostType == LegacyOpeningEndorsements.Input.CostMoral ? "CostMorale" : product.CostType.ToString(),
                        StringComparison.Ordinal));
            var costText = costRoot.GetComponentsInChildren<Text>()
                .FirstOrDefault(label => label.name == "value");
            if (costText != null)
                costText.text = product.CostType switch
                {
                    LegacyOpeningEndorsements.Input.CostMoney => LegacyTitleGameSettings.FormatMoney(product.Cost),
                    LegacyOpeningEndorsements.Input.CostLowEmotion => $"低落{product.Cost}天",
                    _ => product.Cost.ToString()
                };
        }

        internal static void FillPlayer(Transform portrait, Member player, Font font)
        {
            if (portrait == null)
                return;
            portrait.gameObject.SetActive(player != null);
            if (player == null)
                return;
            var person = player.Draft.PlayerIdentity;
            var bespoke = string.IsNullOrEmpty(person.CustomFigure) ? null : LegacyRosterPortraits.ResolvePlayer(person.CustomFigure);
            var face = bespoke != null ? default : LegacyRosterPortraits.ResolveFace(person.Figure);
            FillPart("head", bespoke != null ? bespoke : face.Head);
            FillPart("hair", bespoke != null ? null : face.Hair);
            FillPart("bread", bespoke != null ? null : face.Beard);
            FillPart("glass", bespoke != null ? null : face.Glasses);
            var name = portrait.GetComponentsInChildren<Text>(true).FirstOrDefault(label => label.name == "name");
            if (name == null)
            {
                var anchor = (RectTransform)portrait.Find("name");
                name = anchor.gameObject.AddComponent<Text>();
                name.font = font;
                name.fontSize = 18;
                name.color = Color.white;
                name.alignment = TextAnchor.MiddleCenter;
                name.verticalOverflow = VerticalWrapMode.Overflow;
                name.raycastTarget = false;
            }
            name.text = person.Nickname;
            void FillPart(string name, Sprite sprite)
            {
                var image = portrait.Find(name).GetComponent<Image>();
                image.sprite = sprite;
                image.enabled = sprite != null;
            }
        }

        internal static void TextLabel(Transform owner, string path, string value)
        {
            var text = owner.Find(path)?.GetComponent<Text>();
            if (text == null)
                return;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            text.text = value;
        }

        private static void SetClick(Button button, UnityEngine.Events.UnityAction action)
        {
            button.onClick.RemoveAllListeners();
            button.onClick.AddListener(() => { LegacyTitleSettingsView.PlayClick(); action(); });
        }

        internal static void Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
        }

        private sealed class ProductList
        {
            private readonly Toggle[] types, levels;
            private readonly Transform empty;
            private readonly Rows rows;
            private int type, level;

            internal ProductList(Transform parent, string scroll, Action refresh)
            {
                rows = new Rows(parent, scroll, "Item");
                empty = parent.Find(scroll + "/noBussinessplan");
                TextLabel(parent, scroll + "/noBussinessplan", "无可用的商业方案");
                types = BindFilters(parent, "Type", new[] { "全部", "产品代言", "投资" }, index => type = index, refresh);
                levels = BindFilters(parent, "Level", new[] { "全部", "等级1", "等级2", "等级3" }, index => level = index, refresh);
            }

            internal bool Matches(Product product) =>
                (type == 0 || product.Type == type) && (level == 0 || product.Level == level);

            internal void Reset()
            {
                type = level = 0;
                Select(types, type);
                Select(levels, level);
                rows.ScrollToTop();
            }

            internal void Show(IEnumerable<Product> products, Action<Transform, Product> paint)
            {
                var visible = products.Where(Matches).ToArray();
                empty.gameObject.SetActive(visible.Length == 0);
                rows.Show(visible.Length, (row, index) =>
                {
                    PaintProduct(row.Find("Active"), visible[index]);
                    paint(row, visible[index]);
                });
            }

            private static Toggle[] BindFilters(Transform parent, string prefix, string[] captions, Action<int> set, Action refresh)
            {
                var toggles = new Toggle[captions.Length];
                for (int i = 0; i < toggles.Length; i++)
                {
                    int index = i;
                    var node = parent.Find(i == 0 ? prefix + "All" : $"{prefix}_{i}");
                    var toggle = toggles[i] = node.GetComponent<Toggle>();
                    toggle.group = null;
                    node.GetComponentInChildren<Text>(true).text = captions[i];
                    toggle.onValueChanged.AddListener(_ => { Select(toggles, index); set(index); refresh(); });
                }
                return toggles;
            }

            private static void Select(Toggle[] toggles, int index)
            {
                for (int i = 0; i < toggles.Length; i++)
                    toggles[i].SetIsOnWithoutNotify(i == index);
            }
        }

        private sealed class Rows
        {
            private readonly ScrollRect scroll;
            private readonly RectTransform template;
            private readonly List<RectTransform> items = new();
            private readonly float spacing;

            internal Rows(Transform parent, string scrollPath, string itemPath)
            {
                scroll = parent.Find(scrollPath).GetComponent<ScrollRect>();
                scroll.horizontal = false;
                scroll.movementType = ScrollRect.MovementType.Clamped;
                Stretch(scroll.viewport);
                template = (RectTransform)(parent.Find(itemPath) ?? parent.Find("bg/" + itemPath)
                    ?? parent.parent.Find(itemPath));
                template.gameObject.SetActive(false);
                spacing = template.rect.height + 4;
                var layout = scroll.content.GetComponent<LayoutGroup>();
                if (layout != null)
                    layout.enabled = false;
                var fitter = scroll.content.GetComponent<ContentSizeFitter>();
                if (fitter != null)
                    fitter.enabled = false;
            }

            internal void ScrollToTop()
            {
                scroll.StopMovement();
                scroll.verticalNormalizedPosition = 1f;
            }

            internal void Show(int count, Action<Transform, int> paint)
            {
                var size = template.rect.size;
                while (items.Count < count)
                {
                    var row = UnityEngine.Object.Instantiate(template, scroll.content, false);
                    row.anchorMin = row.anchorMax = new Vector2(0.5f, 1f);
                    row.pivot = new Vector2(0.5f, 1f);
                    row.anchoredPosition = new Vector2(0f, -items.Count * spacing);
                    row.sizeDelta = size;
                    items.Add(row);
                }
                scroll.content.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, spacing * count);
                for (int i = 0; i < items.Count; i++)
                {
                    items[i].gameObject.SetActive(i < count);
                    if (i < count)
                        paint(items[i], i);
                }
            }
        }
    }
}
