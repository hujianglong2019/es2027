using System;
using System.Linq;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using static ESportsClub.Club.LegacyOpeningCareerMenu;
using Campaign = ESportsClub.Club.LegacyOpeningPublicity.Campaign;
using Platform = ESportsClub.Club.LegacyOpeningPublicity.Platform;

namespace ESportsClub.Club
{
    internal sealed class LegacyOpeningPublicityView
    {
        [Serializable]
        private sealed class Labels
        {
            public string[] names, descriptions, levels, attitudes;
        }

        private const string Ui = "UI/Club/";
        private static readonly Lazy<Labels> Texts = new(() =>
            JsonUtility.FromJson<Labels>(Resources.Load<TextAsset>(Ui + "BusinessPublicityLabels").text));
        private static readonly Lazy<Sprite[]> Logos = new(() => Resources.LoadAll<Sprite>("UI/UIMediaLogo/UIMediaLogo"));
        private static readonly Lazy<Sprite[]> Shared = new(() =>
            Resources.Load<GameObject>(Ui + "mail_content_publicity_result").GetComponentsInChildren<Image>(true)
                .Select(image => image.sprite).Where(sprite => sprite != null).Distinct().ToArray());
        private static readonly string[] Audiences = { "赞助商", "选手", "俱乐部", "观众" };

        private readonly RectTransform root;
        private readonly Transform page, plan, detail, expense;
        private readonly Transform signedPlatform, progress, status, noPlan;
        private readonly Button openPlan, submit, confirm;
        private readonly Button[] weeks = new Button[3];
        private readonly Transform[] cards = new Transform[LegacyOpeningPublicity.Platforms.Count];
        private readonly Slider intensity;
        private readonly ScrollRect platformScroll;
        private readonly Action changed;
        private LegacyOpeningLeague league;
        private DateTime day;
        private Platform selected;
        private int duration;
        private float strength;
        private readonly RectTransform chartHint;

        internal bool IsOpen => root.gameObject.activeInHierarchy;
        internal static string PlatformName(Platform platform) => Texts.Value.names[platform.Id - 1];

        internal LegacyOpeningPublicityView(Transform parent, Font font, Action changed, Action back, Action endorsements, Action close)
        {
            this.changed = changed;
            root = new GameObject("Original Business Publicity", typeof(RectTransform), typeof(Image)).GetComponent<RectTransform>();
            root.SetParent(parent, false);
            root.anchorMin = Vector2.zero;
            root.anchorMax = Vector2.one;
            root.offsetMin = root.offsetMax = Vector2.zero;
            root.GetComponent<Image>().color = Color.clear;

            var shell = Instantiate(Ui + "business_publicity_shell", root, "UICenter", font).transform;
            shell.gameObject.SetActive(true);
            Label(shell, "Title/Text", "商业经营");
            shell.Find("Time").gameObject.SetActive(false);
            Bind(shell, "Btn_Close", "Close Business Publicity", () =>
            {
                if (expense.parent.gameObject.activeSelf)
                    expense.parent.gameObject.SetActive(false);
                else if (plan.gameObject.activeSelf)
                    HidePlan();
                else
                    close();
            });
            var nav = shell.Find("TabsBg");
            Label(nav, "1 (0)/Text", "赞助商");
            Label(nav, "1 (1)/Text", "投资代言");
            Label(nav, "1 (2)/Text", "公关推广");
            Bind(nav, "1 (0)", "Return to Business Sponsors", () => back());
            Bind(nav, "1 (1)", "Open Endorsements from Publicity", () => endorsements());
            nav.Find("1 (3)").gameObject.SetActive(false);
            nav.Find("1 (4)").gameObject.SetActive(false);
            var selectedTab = (RectTransform)nav.Find("Btn_Select");
            LayoutRebuilder.ForceRebuildLayoutImmediate((RectTransform)nav);
            var activeTab = (RectTransform)nav.Find("1 (2)");
            selectedTab.anchoredPosition = activeTab.anchoredPosition;
            selectedTab.sizeDelta = activeTab.sizeDelta;

            page = Instantiate(Ui + "business_publicity", shell, "Publicity", font).transform;
            page.gameObject.SetActive(true);
            openPlan = Bind(page, "btnOK", "Set Publicity Plan", OpenPlan);
            openPlan.GetComponentInChildren<Text>().text = "制定宣传计划";
            Label(page, "Title", "本次宣传计划");
            Label(page, "Content", "当前各方对俱乐部的好感度");
            noPlan = page.Find("Publicity/media/nomedia");
            noPlan.GetComponent<Text>().text = "无宣传计划";
            signedPlatform = page.Find("Publicity/media/Item");
            status = page.Find("Publicity/media/mediaTitle");
            status.GetComponent<Text>().text = "投放平台";
            Label(status, "processText", "宣传进度");
            Label(status, "WeeksTitle", "宣传周期");
            Label(status, "StrengthTitle", "宣传力度");
            Label(status, "FeeTitle", "花费");
            progress = page.Find("Publicity/process/slider");
            page.Find("detail").gameObject.SetActive(false);
            chartHint = BindChartHints(root, page.Find("Impression"), font, false,
                audience => league.Publicity.Impression((LegacyOpeningPublicity.Audience)audience, day));

            plan = Instantiate(Ui + "business_publicity_plan", root, "UISetPublicity", font).transform;
            Label(plan, "Title", "本次宣传计划");
            Label(plan, "Choose", "选择投放平台");
            Label(plan, "Weeks", "宣传周期");
            Label(plan, "Strength", "宣传力度");
            Label(plan, "Fee", "花费");
            intensity = plan.Find("Strength/Slider").GetComponent<Slider>();
            intensity.onValueChanged.AddListener(value =>
            {
                strength = Mathf.Max(0.05f, value) * 2f;
                RefreshPlan();
            });
            for (int i = 0; i < weeks.Length; i++)
            {
                int count = i + 1;
                string path = i == 0 ? "Weeks/time" : $"Weeks/time ({i})";
                weeks[i] = Bind(plan, path, $"Publicity {count} Weeks", () => SetDuration(count));
                weeks[i].GetComponentInChildren<Text>().text = $"{count}周";
            }
            submit = Bind(plan, "BtnOk", "Review Publicity Expense", OpenExpense);
            Label(submit.transform, "Text", "确认");
            var cancel = Bind(plan, "BtnCancel", "Cancel Publicity Plan", HidePlan);
            Label(cancel.transform, "Text", "取消");
            detail = plan.Find("detail");
            detail.gameObject.AddComponent<CanvasGroup>().blocksRaycasts = false;
            platformScroll = plan.Find("Scroll View").GetComponent<ScrollRect>();
            var rowTemplate = (RectTransform)plan.Find("BigItem");
            float height = rowTemplate.rect.height;
            for (int offset = 0; offset < cards.Length; offset += rowTemplate.childCount)
            {
                var row = UnityEngine.Object.Instantiate(rowTemplate, platformScroll.content, false);
                row.gameObject.SetActive(true);
                row.anchorMin = row.anchorMax = new Vector2(0.5f, 1f);
                row.pivot = new Vector2(0.5f, 1f);
                row.anchoredPosition = new Vector2(0f, -height * (offset / rowTemplate.childCount));
                for (int col = 0; col < row.childCount; col++)
                {
                    var platform = LegacyOpeningPublicity.Platforms[offset + col];
                    Transform card = cards[offset + col] = row.GetChild(col);
                    Card(card, platform);
                    card.name = $"Publicity Platform {platform.Id}";
                    card.GetComponent<Button>().onClick.AddListener(() =>
                    {
                        LegacyTitleSettingsView.PlayClick();
                        selected = platform;
                        RefreshPlan();
                    });
                    Hover(card, () => ShowDetails(card, platform), () => detail.gameObject.SetActive(false));
                }
            }
            rowTemplate.gameObject.SetActive(false);
            platformScroll.content.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, height * 2f);
            platformScroll.horizontal = false;
            platformScroll.movementType = ScrollRect.MovementType.Clamped;
            platformScroll.viewport.anchorMin = Vector2.zero;
            platformScroll.viewport.anchorMax = Vector2.one;
            platformScroll.viewport.offsetMin = platformScroll.viewport.offsetMax = Vector2.zero;

            expense = Instantiate(Ui + "health_treatment_expense", root, "Publicity Expense", font).transform.Find("Panel");
            Bind(expense, "btnCancel", "Cancel Publicity Expense", () => expense.parent.gameObject.SetActive(false));
            confirm = Bind(expense, "btnConfirm", "Confirm Publicity Expense", ConfirmExpense);
            Close();
        }

        internal void Show(LegacyOpeningLeague state, DateTime date)
        {
            league = state;
            day = date.Date;
            root.SetAsLastSibling();
            root.gameObject.SetActive(true);
            Refresh();
        }

        internal void Close()
        {
            HidePlan();
            chartHint.gameObject.SetActive(false);
            expense.parent.gameObject.SetActive(false);
            root.gameObject.SetActive(false);
        }

        private void Refresh()
        {
            var active = league.Publicity.Active;
            openPlan.interactable = active == null;
            noPlan.gameObject.SetActive(active == null);
            signedPlatform.gameObject.SetActive(active != null);
            status.gameObject.SetActive(active != null);
            progress.gameObject.SetActive(active != null);
            if (active != null)
            {
                Card(signedPlatform, active.Platform);
                Label(status, "WeeksTitle/weeks", $"{active.Data.weeks}周");
                Label(status, "StrengthTitle/strength", Percent(active.Data.strength));
                Label(status, "FeeTitle/fee", LegacyTitleGameSettings.FormatMoney(-active.Expense));
                int total = active.Data.weeks * 7;
                int elapsed = (day - active.Start).Days;
                Label(progress, "Text", $"{total - elapsed}天");
                var fill = (RectTransform)progress.Find("sVlue");
                Vector2 size = fill.sizeDelta;
                size.x = ((RectTransform)progress.Find("slider (1)")).sizeDelta.x * elapsed / total;
                fill.sizeDelta = size;
            }
            var graph = page.Find("Impression");
            for (int i = 0; i < Audiences.Length; i++)
                DrawColumn(graph, i, league.Publicity.Impression((LegacyOpeningPublicity.Audience)i, day), false, 0);
        }

        private void OpenPlan()
        {
            chartHint.gameObject.SetActive(false);
            selected = null;
            duration = 1;
            strength = 0.1f;
            intensity.SetValueWithoutNotify(0.05f);
            for (int i = 0; i < cards.Length; i++)
            {
                var platform = LegacyOpeningPublicity.Platforms[i];
                var card = cards[i];
                var warning = Enumerable.Range(0, card.childCount).Select(card.GetChild)
                    .Single(child => child.name.StartsWith("Lock", StringComparison.Ordinal));
                bool unlocked = league.Construction.LevelOn("Media", day) >= platform.RequiredLevel;
                warning.gameObject.SetActive(!unlocked);
                Label(warning, "Text", $"媒体室{platform.RequiredLevel}级解锁");
                card.GetComponent<Button>().interactable = unlocked;
            }
            detail.gameObject.SetActive(false);
            plan.SetAsLastSibling();
            plan.gameObject.SetActive(true);
            platformScroll.verticalNormalizedPosition = 1f;
            RefreshPlan();
        }

        private void HidePlan()
        {
            detail.gameObject.SetActive(false);
            plan.gameObject.SetActive(false);
        }

        private void SetDuration(int n)
        {
            if (selected == null)
                return;
            duration = n;
            RefreshPlan();
        }

        private void RefreshPlan()
        {
            intensity.interactable = selected != null;
            for (int i = 0; i < weeks.Length; i++)
                weeks[i].interactable = i + 1 != duration;
            foreach (var card in cards)
                card.Find("select").gameObject.SetActive(selected != null && cards[selected.Id - 1] == card);
            Label(plan, "Strength/num", Percent(strength));
            Label(plan, "Fee/FeeNum", selected == null ? "0" : LegacyTitleGameSettings.FormatMoney(
                -LegacyOpeningPublicity.Quote(selected, duration, strength)));
            submit.interactable = league.Publicity.CanStart(selected, duration, strength, day);
        }

        private void ShowDetails(Transform source, Platform platform)
        {
            var box = detail.Find("bg");
            box.Find("competition/mediaIcon").GetComponent<Image>().sprite = Logo(platform);
            Label(box, "competition/mediaIcon/name", PlatformName(platform));
            Label(box, "fighthistory/Text", Texts.Value.descriptions[platform.Id - 1]);
            var graph = box.GetComponentsInChildren<RectTransform>(true).First(item => item.name == "Impression");
            for (int i = 0; i < Audiences.Length; i++)
            {
                var column = graph.Find((i + 1).ToString());
                Label(column, $"{i + 1}{i + 1}", Audiences[i]);
                column.Find("value").localScale = new Vector3(1, platform.Factors[i], 1);
            }
            var rect = (RectTransform)detail;
            var parent = (RectTransform)rect.parent;
            var card = (RectTransform)source;
            Vector3 position = parent.InverseTransformPoint(card.TransformPoint(new Vector3(card.rect.xMax, card.rect.yMax)));
            position.x = Mathf.Clamp(position.x, parent.rect.xMin + rect.rect.width, parent.rect.xMax - rect.rect.width);
            position.y = Mathf.Clamp(position.y, parent.rect.yMin + rect.rect.height, parent.rect.yMax);
            rect.localPosition = position;
            detail.SetAsLastSibling();
            detail.gameObject.SetActive(true);
        }

        private void OpenExpense()
        {
            if (!league.Publicity.CanStart(selected, duration, strength, day))
                return;
            string amount = LegacyTitleGameSettings.FormatMoney(-LegacyOpeningPublicity.Quote(selected, duration, strength));
            var row = expense.Find("detailMultiple/Scroll View/Viewport/Content/detailDouble");
            Label(row, "name", "本次宣传花费");
            Label(row, "cost", amount);
            Label(expense, "total/cost", amount);
            Label(expense, "current/finance", LegacyTitleGameSettings.FormatMoney(league.Balance));
            confirm.interactable = true;
            expense.parent.SetAsLastSibling();
            expense.parent.gameObject.SetActive(true);
        }

        private void ConfirmExpense()
        {
            if (!expense.parent.gameObject.activeSelf || !league.Publicity.TryStart(selected, duration, strength, day))
                return;
            expense.parent.gameObject.SetActive(false);
            HidePlan();
            Refresh();
            changed();
        }

        internal static void DrawResult(Transform graph, Campaign result, float progress)
        {
            for (int i = 0; i < Audiences.Length; i++)
                DrawColumn(graph, i, Mathf.Lerp(result.Before[i], result.After[i], progress), true,
                    result.Data.confirmed ? result.Gains[i] : 0);
        }

        private static void DrawColumn(Transform graph, int index, float value, bool receipt, int gain)
        {
            int n = index + 1;
            var column = graph.Find(n.ToString());
            var bar = (RectTransform)column.Find("value");
            var face = (RectTransform)column.Find(receipt ? "value (1)" : $"1 ({n})");
            var caption = (RectTransform)column.Find($"{n}{n}");
            int level = LegacyOpeningPublicity.Level((int)value);
            bar.gameObject.SetActive(true);
            bar.localScale = new Vector3(1, value / 125f, 1);
            ApplySprite(bar.GetComponent<Image>(), value < 0f ? "bg_title12" : "bg_title13");
            ApplySprite(face.GetChild(0).GetComponent<Image>(), level < 2 ? "face_3" : level < 5 ? "face_2" : "face_1");
            var facePosition = bar.localPosition + new Vector3(bar.rect.width / 2f, bar.rect.height * bar.localScale.y);
            if (receipt)
                ((RectTransform)face.GetChild(0)).anchoredPosition =
                    bar.anchoredPosition + new Vector2(bar.rect.width / 2f, bar.rect.height * bar.localScale.y);
            else
                face.GetChild(0).localPosition = facePosition;
            caption.GetComponent<Text>().text = Audiences[index];
            caption.pivot = new Vector2(0.5f, value > 0f ? 1f : 0f);
            caption.localPosition = bar.localPosition;
            if (!receipt)
                return;
            var arrow = (RectTransform)column.Find($"arrow{n}");
            arrow.gameObject.SetActive(gain != 0);
            arrow.anchoredPosition = bar.anchoredPosition + Vector2.up * bar.rect.height * bar.localScale.y;
            arrow.pivot = new Vector2(0.5f, value > 0f ? 0f : 1f);
            ApplySprite(arrow.GetComponent<Image>(), gain > 0 ? "btn_arrow9" : "btn_arrow10");
            for (int i = 0; i < arrow.childCount; i++)
            {
                var extra = arrow.GetChild(i);
                extra.gameObject.SetActive(gain >= LegacyOpeningPublicity.StrongGain);
                ApplySprite(extra.GetComponent<Image>(), "btn_arrow9");
            }
        }

        private static void Card(Transform card, Platform platform)
        {
            Label(card, "productname", PlatformName(platform));
            card.Find("productIcon").GetComponent<Image>().sprite = Logo(platform);
        }

        private static void Hover(Transform target, Action enter, Action exit)
        {
            var trigger = target.gameObject.AddComponent<EventTrigger>();
            var onEnter = new EventTrigger.Entry { eventID = EventTriggerType.PointerEnter };
            onEnter.callback.AddListener(_ => enter());
            trigger.triggers.Add(onEnter);
            var onExit = new EventTrigger.Entry { eventID = EventTriggerType.PointerExit };
            onExit.callback.AddListener(_ => exit());
            trigger.triggers.Add(onExit);
        }

        internal static RectTransform BindChartHints(RectTransform parent, Transform graph, Font font,
            bool receipt, Func<int, int> impression)
        {
            var hint = (RectTransform)Instantiate(Ui + "business_publicity_hint", parent, "Publicity Attitude Hint", font).transform;
            hint.gameObject.AddComponent<CanvasGroup>().blocksRaycasts = false;
            var background = (RectTransform)hint.Find("content");
            var message = background.Find("content").GetComponent<Text>();
            for (int i = 0; i < Audiences.Length; i++)
            {
                int index = i;
                int n = i + 1;
                var row = graph.Find(n.ToString());
                var face = row.Find(receipt ? "value (1)" : $"1 ({n})").GetChild(0);
                foreach (Transform target in new[] { row.Find("value"), face })
                {
                    target.GetComponent<Image>().raycastTarget = true;
                    Hover(target, () =>
                    {
                        int level = LegacyOpeningPublicity.Level(impression(index));
                        message.text = Texts.Value.levels[level] + "\n" + Texts.Value.attitudes[index * 7 + level];
                        hint.SetAsLastSibling();
                        hint.gameObject.SetActive(true);
                        LayoutRebuilder.ForceRebuildLayoutImmediate((RectTransform)message.transform);
                        var size = ((RectTransform)message.transform).sizeDelta + new Vector2(50, 50);
                        background.sizeDelta = size;
                        var position = (Vector2)hint.InverseTransformPoint(target.position);
                        position.x = Mathf.Min(position.x + size.x / 2, hint.rect.xMax - size.x / 2);
                        position.y += position.y - size.y < hint.rect.yMin ? size.y / 2 : -size.y / 2;
                        background.localPosition = position;
                    }, () => hint.gameObject.SetActive(false));
                }
            }
            hint.gameObject.SetActive(false);
            return hint;
        }

        private static void ApplySprite(Image image, string sprite)
        {
            // These sprites are already referenced by the original chart prefab and share one atlas.
            if (image == null || image.sprite?.name == sprite)
                return;
            var replacement = Shared.Value.FirstOrDefault(item => item.name == sprite);
            if (replacement != null)
                image.sprite = replacement;
        }

        private static Sprite Logo(Platform platform) => Logos.Value.Single(sprite => sprite.name == platform.Icon);
        private static string Percent(float value) => $"{(int)(value * 100)}%";
        private static void Label(Transform owner, string path, string text)
        {
            var label = owner.Find(path).GetComponent<Text>();
            label.verticalOverflow = VerticalWrapMode.Overflow;
            label.text = text;
        }
    }
}
