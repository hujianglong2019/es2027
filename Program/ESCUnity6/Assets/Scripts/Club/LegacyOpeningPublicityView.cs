using System;
using System.Linq;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using static ESportsClub.Club.LegacyOpeningCareerMenu;
using Campaign = ESportsClub.Club.LegacyOpeningPublicity.Campaign;
using Platform = ESportsClub.Club.LegacyOpeningPublicity.Platform;
using Layout = ESportsClub.Club.LegacyOpeningScheduleView;
using static ESportsClub.Club.LegacyOpeningBusinessView;
using static ESportsClub.Club.LegacyTitleGameSettings;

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
        {
            var labels = JsonUtility.FromJson<Labels>(Resources.Load<TextAsset>(Ui + "BusinessPublicityLabels").text);
            // The audience modifier affects gains on wins only, never losses.
            labels.attitudes[21] = "观众很不喜欢你的俱乐部，获胜时新增的粉丝会明显减少。";
            labels.attitudes[22] = "不少观众反感你的俱乐部，获胜时新增的粉丝会减少。";
            return labels;
        });
        private static readonly Lazy<Sprite[]> Logos = new(() => Resources.LoadAll<Sprite>("UI/UIMediaLogo/UIMediaLogo"));
        private static readonly Lazy<Sprite[]> Shared = new(() =>
            Resources.Load<GameObject>(Ui + "mail_content_publicity_result").GetComponentsInChildren<Image>(true)
                .Select(image => image.sprite).Where(sprite => sprite != null).Distinct().ToArray());
        // Build 3483620 english.po, STRINGS.CONFIG.MEDIAPUBLICITY. The four chart
        // rows use NAME1 through NAME4, each with seven ascending reputation levels.
        private static readonly Labels EnglishLabels = new()
        {
            names = new[]
            {
                "Defense of the Esports",
                "E-League",
                "Esports Clubs",
                "Esports Daily Column",
                "Esports Fantasy",
                "Esports World",
                "Gaming Hero",
                "Gaming Star",
                "Global Esports",
                "Kingdom of Esports"
            },
            descriptions = new[]
            {
                "Founded in 2015, Defense of the Esports is an esports newspaper.",
                "Founded in 2011, E-League is a community magazine written mainly by experienced players and commentators.",
                "Founded in 2015, Esports Clubs writes about the history, status quo and future of various esports clubs.",
                "Founded in 2014, Esports Daily Column posts short daily esports updates on social media.",
                "Founded in 2003, Esports Fantasy is a magazine that writes feature stories of different figures within the esports realm.",
                "Founded in 2017, Esports World is an online outlet with a large social media following.",
                "Founded in 2007, Gaming Hero covers esports, mobile games, single-player games and board games.",
                "Founded in 2003, Gaming Star is famous for its detailed and well-written analysis and predictions of major matches in the world of esports.",
                "Founded in 2001, Global Esports writes about the esports realm from an international perspective.",
                "Founded in 1999, Kingdom of Esports is the country's oldest and most popular esports outlet."
            },
            levels = new[]
            {
                "Disgust",
                "Dislike",
                "Apathy",
                "Slightly interested",
                "Interested",
                "Highly interested",
                "Enthusiastic"
            },
            attitudes = new[]
            {
                "Sponsors have little interest in your club. Expect low offers.",
                "Most sponsors dislike your club. Their next sponsorship will not be very significant.",
                "Most sponsors are not very interested in your club. Only a few are willing to offer sponsorship.",
                "Sponsors are getting to know your club. More of them are willing to offer sponsorship.",
                "Quite a few sponsors are interested in your club and willing to offer better contracts.",
                "Most sponsors like your club. You've got a lot of contracts to choose from.",
                "Sponsors love your club and are willing to make generous offers.",
                "Players demand very high salaries to join your club.",
                "Many players dislike your club and demand high salaries.",
                "Players have no feeling towards your club, but they might still join as long as they get a fair contract.",
                "Players are getting to know your club and may accept slightly lower salaries.",
                "Many players are interested in your club and willing to accept lower salaries.",
                "Most players like your club. They won't mind even if you offer low salary.",
                "Players love your club and are willing to join for very low salaries.",
                "Other clubs demand very high transfer fees.",
                "Other clubs demand high transfer fees.",
                "Other clubs offer no discounts on transfer fees.",
                "Other clubs offer a small discount on transfer fees.",
                "Other clubs are willing to accept lower transfer fees.",
                "Other clubs are willing to accept very low transfer fees.",
                "Other clubs offer their biggest discounts on transfer fees.",
                "Fans strongly dislike your club. Wins attract far fewer new fans.",
                "Many fans dislike your club. Wins attract fewer new fans.",
                "Fans show little interest in your club. Wins attract the usual number of new fans.",
                "Fans are getting to know your club. Wins attract slightly more new fans.",
                "Many fans like your club. Wins attract more new fans.",
                "Most fans like your club. Wins attract many more new fans.",
                "Fans love your club. Wins attract the most new fans."
            }
        };
        private static readonly string[] ChineseAudiences = { "赞助商", "选手", "俱乐部", "观众" };
        private static readonly string[] EnglishAudiences = { "Sponsors", "Players", "Clubs", "Fans" };
        private static string[] Audiences => LegacyTitleGameSettings.English ? EnglishAudiences : ChineseAudiences;
        private static Labels Copy => LegacyTitleGameSettings.English ? EnglishLabels : Texts.Value;
        private static string Weeks(int count) => LegacyTitleGameSettings.Localize($"{count}周", count == 1 ? "1 week" : $"{count} weeks");
        private readonly Action refreshCaptions;
        internal Text SponsorCaption { get; }

        private readonly RectTransform root;
        private readonly Transform page, plan, detail, expense, activeDetail, recordDetail;
        private readonly Transform signedPlatform, progress, status, noPlan;
        private readonly Button openPlan, submit, confirm;
        private readonly Button[] weeks = new Button[3];
        // UIFacilityShowMedias in build 3483620 displays this order. Keep ID-based card lookups.
        private static readonly int[] MediaOrder = { 2, 5, 4, 10, 9, 8, 3, 7, 1, 6 };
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
        private readonly RectTransform history;
        private readonly RectTransform historyPanel;
        private readonly CanvasGroup recordInput;
        private readonly Button records, older, newer, repeat, report, ledger, sponsors, backToCampaign;
        private readonly Text heading, terms, changes, receipt, preview, sponsorImpact;
        private int historyIndex;
        internal event Action<Campaign> ReportRequested;
        internal event Func<Campaign, bool> LedgerRequested;
        internal event Action<Campaign> SponsorsRequested;
        private Action<Campaign> paidFromLedger;
        internal bool AllowNavigation { get; set; } = true;

        internal bool IsOpen => root.gameObject.activeInHierarchy;
        internal RectTransform TutorialImpressions => (RectTransform)page.Find("Impression");
        internal RectTransform TutorialPlan => (RectTransform)openPlan.transform;
        internal static string PlatformName(Platform platform) => Copy.names[platform.Id - 1];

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
            Label(shell, "Title/Text", "商务");
            shell.Find("Time").gameObject.SetActive(false);
            Bind(shell, "Btn_Close", "Close Business Publicity", () =>
            {
                if (expense.parent.gameObject.activeSelf)
                    CancelExpense();
                else if (plan.gameObject.activeSelf)
                    CancelPlan();
                else if (history.gameObject.activeSelf)
                    history.gameObject.SetActive(false);
                else
                    close();
            });
            var nav = shell.Find("TabsBg");
            Label(nav, "1 (0)/Text", "赞助商");
            Label(nav, "1 (1)/Text", "投资代言");
            Label(nav, "1 (2)/Text", "公关推广");
            SponsorCaption = Bind(nav, "1 (0)", "Return to Business Sponsors", () => back())
                .transform.Find("Text").GetComponent<Text>();
            Bind(nav, "1 (1)", "Open Endorsements from Publicity", () => endorsements());
            nav.Find("1 (3)").gameObject.SetActive(false);
            nav.Find("1 (4)").gameObject.SetActive(false);
            AlignBusinessTab(nav, "1 (2)");

            page = Instantiate(Ui + "business_publicity", shell, "Publicity", font).transform;
            page.gameObject.SetActive(true);
            openPlan = Bind(page, "btnOK", "Set Publicity Plan", OpenPlan);
            var anchor = (RectTransform)openPlan.transform;
            records = CloneControl(openPlan, page, "Publicity History",
                () => ShowHistory(league.Publicity.History.Count - 1));
            var recordRect = (RectTransform)records.transform;
            recordRect.sizeDelta = anchor.sizeDelta;
            recordRect.anchoredPosition = anchor.anchoredPosition + Vector2.down * 45f;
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
            activeDetail = page.Find("detail");
            activeDetail.gameObject.SetActive(false);
            activeDetail.gameObject.AddComponent<CanvasGroup>().blocksRaycasts = false;
            Hover(signedPlatform, () =>
            {
                if (league.Publicity.Active is { } current && !history.gameObject.activeSelf && !plan.gameObject.activeSelf)
                    ShowPlatformHint(activeDetail, signedPlatform, current.Platform);
            }, () => activeDetail.gameObject.SetActive(false));
            var activeCard = signedPlatform.GetComponent<Button>();
            activeCard.interactable = true;
            activeCard.onClick.AddListener(() =>
            {
                if (league.Publicity.Active != null)
                {
                    LegacyTitleSettingsView.PlayClick();
                    ShowHistory(league.Publicity.History.Count - 1);
                }
            });
            chartHint = BindChartHints(root, page.Find("Impression"), font, false,
                audience => league.Publicity.Impression((LegacyOpeningPublicity.Audience)audience, day));

            plan = Instantiate(Ui + "business_publicity_plan", root, "UISetPublicity", font).transform;
            // The original panel only catches clicks inside its frame. Block the record controls behind it.
            plan.gameObject.AddComponent<Image>().color = Color.clear;
            preview = Layout.Label("Publicity Preview", plan, font, "", 20, Vector2.one * .5f, Vector2.one * .5f,
                TextAnchor.MiddleLeft);
            preview.rectTransform.sizeDelta = new Vector2(780, 82);
            preview.rectTransform.anchoredPosition = new Vector2(-210, -273);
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
            var cancel = Bind(plan, "BtnCancel", "Cancel Publicity Plan", CancelPlan);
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
                    var platform = LegacyOpeningPublicity.Platforms[MediaOrder[offset + col] - 1];
                    Transform card = cards[platform.Id - 1] = row.GetChild(col);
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
            Bind(expense, "btnCancel", "Cancel Publicity Expense", CancelExpense);
            confirm = Bind(expense, "btnConfirm", "Confirm Publicity Expense", ConfirmExpense);
            history = Layout.Rect("Campaign History", root, Vector2.zero, Vector2.one);
            recordInput = history.gameObject.AddComponent<CanvasGroup>();
            history.gameObject.AddComponent<Image>().color = new Color(.025f, .038f, .06f, .92f);
            historyPanel = UnityEngine.Object.Instantiate((RectTransform)plan.Find("BigBG"), history, false);
            var panel = historyPanel;
            panel.name = "Campaign Record";
            recordDetail = UnityEngine.Object.Instantiate(activeDetail, panel, false);
            recordDetail.name = "Campaign Reach";
            ((RectTransform)recordDetail).anchoredPosition = new Vector2(42, -98);
            recordDetail.gameObject.SetActive(true);
            Text Line(string name, float bottom, float top, int size) =>
                Layout.Label(name, panel, font, "", size, new Vector2(.40f, bottom), new Vector2(.96f, top), TextAnchor.MiddleLeft);
            heading = Line("Campaign Outlet", .86f, .97f, 26);
            terms = Line("Campaign Terms", .70f, .86f, 21);
            changes = Line("Campaign Changes", .47f, .69f, 22);
            sponsorImpact = Line("Campaign Sponsor Impact", .33f, .46f, 19);
            sponsorImpact.rectTransform.anchorMax = new Vector2(.79f, .46f);
            sponsors = CloneControl(submit, panel, "Campaign League Sponsors",
                () => SponsorsRequested?.Invoke(league.Publicity.History[historyIndex]));
            var sponsorRect = (RectTransform)sponsors.transform;
            sponsorRect.anchorMin = new Vector2(.803f, .365f);
            sponsorRect.anchorMax = new Vector2(.968f, .425f);
            sponsorRect.offsetMin = sponsorRect.offsetMax = Vector2.zero;
            receipt = Line("Campaign Receipt", .18f, .32f, 19);
            Button Control(string name, int index, UnityEngine.Events.UnityAction click)
            {
                var button = CloneControl(index == 5 ? cancel : submit, panel, name, click);
                var rect = (RectTransform)button.transform;
                rect.anchorMin = new Vector2(.03f + index * .158f, .065f);
                rect.anchorMax = new Vector2(.178f + index * .158f, .125f);
                rect.offsetMin = rect.offsetMax = Vector2.zero;
                return button;
            }
            older = Control("Older Campaign", 0, () => ShowHistory(historyIndex - 1));
            newer = Control("Newer Campaign", 1, () => ShowHistory(historyIndex + 1));
            report = Control("Campaign Mail", 2, () =>
            {
                if (history.gameObject.activeSelf && !plan.gameObject.activeSelf && report.interactable)
                    ReportRequested?.Invoke(league.Publicity.History[historyIndex]);
            });
            ledger = Control("Campaign Ledger", 3, () =>
            {
                if (LedgerRequested?.Invoke(league.Publicity.History[historyIndex]) != true)
                    receipt.text = Localize("未找到唯一匹配的宣传支出。", "No unique matching campaign expense found.");
            });
            repeat = Control("Repeat Campaign", 4, RepeatCampaign);
            backToCampaign = Control("Close Campaign History", 5, () => history.gameObject.SetActive(false));
            refreshCaptions = LegacyTitleGameSettings.BindCaptions(root.gameObject);
            Close();
        }

        internal void Show(LegacyOpeningLeague state, DateTime date)
        {
            Close();
            page.parent.gameObject.SetActive(true);
            refreshCaptions();
            for (int i = 0; i < weeks.Length; i++)
                weeks[i].GetComponentInChildren<Text>(true).text = Weeks(i + 1);
            for (int i = 0; i < cards.Length; i++)
                Card(cards[i], LegacyOpeningPublicity.Platforms[i]);
            league = state;
            day = date.Date;
            root.SetAsLastSibling();
            root.gameObject.SetActive(true);
            var size = root.rect.size;
            Vector3 Fit(float width, float height) => Vector3.one *
                (size.x > 0 && size.y > 0 ? Mathf.Min(1, size.x / width, size.y / height) : 1f);
            page.parent.localScale = Fit(1280, 910);
            historyPanel.localScale = plan.localScale = Fit(1340, 780);
            expense.localScale = Fit(900, 395);
            Refresh();
        }

        internal void Close()
        {
            paidFromLedger = null;
            activeDetail.gameObject.SetActive(false);
            history.gameObject.SetActive(false);
            HidePlan();
            chartHint.gameObject.SetActive(false);
            expense.parent.gameObject.SetActive(false);
            root.gameObject.SetActive(false);
        }

        private void Refresh()
        {
            var active = league.Publicity.Active;
            records.GetComponentInChildren<Text>(true).text = Localize("投放记录", "Campaign history");
            records.gameObject.SetActive(league.Publicity.History.Count > 0);
            openPlan.interactable = active == null;
            noPlan.gameObject.SetActive(active == null);
            signedPlatform.gameObject.SetActive(active != null);
            status.gameObject.SetActive(active != null);
            progress.gameObject.SetActive(active != null);
            if (active != null)
            {
                Card(signedPlatform, active.Platform);
                Label(status, "WeeksTitle/weeks", Weeks(active.Data.weeks));
                Label(status, "StrengthTitle/strength", Percent(active.Data.strength));
                Label(status, "FeeTitle/fee", LegacyTitleGameSettings.FormatMoney(-active.Expense));
                // UIFacilityProgress includes the booking date. Settlement still occurs after weeks * 7 - 1 advances.
                int total = active.Data.weeks * 7;
                int elapsed = Mathf.Clamp((day - active.Start).Days, 0, total);
                int remaining = total - elapsed;
                Label(progress, "Text", LegacyTitleGameSettings.Localize($"{remaining}天", remaining == 1 ? "1 day" : $"{remaining} days"));
                var fill = (RectTransform)progress.Find("sVlue");
                Vector2 size = fill.sizeDelta;
                size.x = ((RectTransform)progress.Find("slider (1)")).sizeDelta.x * elapsed / total;
                fill.sizeDelta = size;
            }
            var graph = page.Find("Impression");
            for (int i = 0; i < Audiences.Length; i++)
                DrawColumn(graph, i, league.Publicity.Impression((LegacyOpeningPublicity.Audience)i, day), false, 0);
        }

        internal static string CampaignTerms(Campaign item)
        {
            bool settled = item.Data.settledTicks != 0;
            string start = FormatDate(item.Start);
            string end = FormatDate(settled ? item.MailDay : item.End);
            return Localize($"投放日 {start}     ", $"Started {start}     ") +
                (settled ? Localize($"已结算 {end}", $"Settled {end}") : Localize($"预计结算 {end}", $"Due {end}")) +
                $"\n{Weeks(item.Data.weeks)}     " + Localize($"力度 {Percent(item.Data.strength)}     连投系数 {Percent(item.Multiplier)}     ",
                    $"Intensity {Percent(item.Data.strength)}     Repeat multiplier {Percent(item.Multiplier)}     ") +
                Localize($"已扣费 {FormatMoney(-item.Expense)}", $"Paid {FormatMoney(-item.Expense)}");
        }

        internal static string CampaignChanges(Campaign item) =>
            item.Data.settledTicks != 0 ? string.Join("\n", Audiences.Select((name, i) =>
                $"{name}     {item.Before[i]} → {item.After[i]}   ({item.Change(i):+0;-0;0})     " +
                Copy.levels[LegacyOpeningPublicity.Level(item.After[i])])) :
                string.Join("\n", Audiences.Select((name, i) =>
                {
                    var (low, high) = item.Forecast(i);
                    string gain = low == high ? low.ToString() : $"{low}–{high}";
                    return $"{name}     {item.Before[i]}     " + Localize($"预计增加 {gain}", $"Possible gain {gain}");
                }));

        private static string SponsorImpact(Campaign item)
        {
            int index = (int)LegacyOpeningPublicity.Audience.Sponsor;
            int value = item.Before[index];
            int before = LegacyOpeningLeagueSponsors.OfferLimit(value);
            string limit;
            if (item.After != null)
                limit = LegacyOpeningLeagueSponsors.OfferLimit(item.After[index]).ToString();
            else
            {
                var (low, high) = item.Forecast(index);
                int min = LegacyOpeningLeagueSponsors.OfferLimit(value + low);
                int max = LegacyOpeningLeagueSponsors.OfferLimit(value + high);
                limit = min == max ? min.ToString() : $"{min}–{max}";
            }
            string label = item.After != null ? Localize("按好感度计算的每批报价上限", "Offer limit by reputation") :
                Localize("预计每批报价上限", "Projected offer limit");
            return $"{label}    {before} → {limit}\n" +
                Localize("不改变已发报价和已签合同。", "Existing offers and contracts stay unchanged.");
        }

        internal void ResumeHistory(Campaign campaign)
        {
            var items = league.Publicity.History;
            for (int i = 0; i < items.Count; i++)
            {
                if (items[i] != campaign)
                    continue;
                ShowHistory(i);
                return;
            }
        }

        private void ShowHistory(int index)
        {
            var items = league.Publicity.History;
            if (index < 0 || index >= items.Count)
                return;
            historyIndex = index;
            var item = items[index];
            bool settled = item.Data.settledTicks != 0;
            FillDetails(recordDetail, item.Platform);
            heading.text = Localize("投放记录", "Campaign history") + $"    {index + 1} / {items.Count}";
            terms.text = CampaignTerms(item);
            changes.text = CampaignChanges(item);
            sponsorImpact.text = SponsorImpact(item);
            sponsors.interactable = AllowNavigation && SponsorsRequested != null;
            sponsors.GetComponentInChildren<Text>(true).text = Localize("联赛赞助", "League sponsors");
            receipt.text = !settled ? Localize("结算时不会再次扣费。", "No further charge on settlement.") :
                !item.Data.delivered ? Localize("未发送结果邮件，好感度已更新。", "No email sent. Reputation updated.") :
                item.Data.confirmed ? Localize("已确认结果邮件。", "Results acknowledged.") :
                Localize("好感度已更新，待确认结果邮件。", "Reputation updated. Acknowledge the results in your inbox.");
            older.interactable = index > 0;
            newer.interactable = index + 1 < items.Count;
            ledger.interactable = AllowNavigation && LedgerRequested != null;
            report.interactable = AllowNavigation && item.Data.delivered && ReportRequested != null;
            ledger.GetComponentInChildren<Text>(true).text = Localize("查看流水", "View transaction");
            if (!AllowNavigation)
                receipt.text += Localize("\n请从主页进入经营查看联赛赞助、邮件和流水。", "\nOpen Business from Home for league sponsors, mail and transactions.");
            repeat.interactable = settled && league.Publicity.Active == null;
            older.GetComponentInChildren<Text>(true).text = Localize("上一笔", "Older");
            newer.GetComponentInChildren<Text>(true).text = Localize("下一笔", "Newer");
            backToCampaign.GetComponentInChildren<Text>(true).text = Localize("返回", "Back");
            repeat.GetComponentInChildren<Text>(true).text = repeat.interactable ?
                Localize("再次投放", "Plan again") : settled ? Localize("其他计划投放中", "Another campaign is active") : Localize("投放中", "In progress");
            report.GetComponentInChildren<Text>(true).text = !settled ? Localize("未结算", "Pending") :
                !item.Data.delivered ? Localize("无邮件", "No email") :
                !item.Data.confirmed && league.Settings.IsEmailAutoConfirmed(LegacyOpeningSettings.EmailType.ClubPublicityResult)
                    ? Localize("打开并确认", "Open & confirm") : Localize("查看邮件", "View email");
            activeDetail.gameObject.SetActive(false);
            chartHint.gameObject.SetActive(false);
            history.SetAsLastSibling();
            history.gameObject.SetActive(true);
        }

        private void RepeatCampaign()
        {
            if (!history.gameObject.activeSelf || plan.gameObject.activeSelf || !repeat.interactable)
                return;
            EditPlan(league.Publicity.History[historyIndex]);
        }

        private void OpenPlan() => EditPlan(null);

        // Keep the receipt underneath so cancel preserves its exact season, filters and page.
        internal void RepeatFromLedger(LegacyOpeningLeague state, DateTime date, Campaign source, Action<Campaign> posted)
        {
            if (IsOpen || state.Publicity.Active != null || source == null || source.Data.settledTicks == 0 ||
                !state.Publicity.History.Contains(source))
                return;
            Show(state, date);
            page.parent.gameObject.SetActive(false);
            paidFromLedger = posted;
            EditPlan(source);
        }

        private void EditPlan(Campaign source)
        {
            if (league.Publicity.Active != null)
                return;
            chartHint.gameObject.SetActive(false);
            selected = source?.Platform;
            duration = source?.Data.weeks ?? 1;
            strength = source?.Data.strength ?? .1f;
            intensity.SetValueWithoutNotify(strength / 2f);
            for (int i = 0; i < cards.Length; i++)
            {
                var platform = LegacyOpeningPublicity.Platforms[i];
                var card = cards[i];
                var warning = Enumerable.Range(0, card.childCount).Select(card.GetChild)
                    .Single(child => child.name.StartsWith("Lock", StringComparison.Ordinal));
                bool unlocked = league.Construction.LevelOn("Media", day) >= platform.RequiredLevel;
                warning.gameObject.SetActive(!unlocked);
                Label(warning, "Text", LegacyTitleGameSettings.Localize($"媒体室{platform.RequiredLevel}级解锁",
                    $"Media room Lv. {platform.RequiredLevel}"));
                card.GetComponent<Button>().interactable = unlocked;
            }
            detail.gameObject.SetActive(false);
            recordInput.interactable = false;
            ShowPlan();
            platformScroll.StopMovement();
            platformScroll.verticalNormalizedPosition =
                selected != null && Array.IndexOf(MediaOrder, selected.Id) >= MediaOrder.Length / 2 ? 0f : 1f;
            RefreshPlan();
        }

        private void ShowPlan()
        {
            plan.SetAsLastSibling();
            plan.gameObject.SetActive(true);
            LegacyOpeningModalBackdrop.Show(plan, .49f);
        }

        private void CancelExpense()
        {
            expense.parent.gameObject.SetActive(false);
            ShowPlan();
        }

        private void CancelPlan()
        {
            if (paidFromLedger != null)
                Close();
            else
                HidePlan();
        }

        private void HidePlan()
        {
            recordInput.interactable = true;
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
            {
                bool chosen = i + 1 == duration;
                weeks[i].interactable = selected != null && !chosen;
                // Button tint fades after a pointer click. Keep the paid duration unambiguous.
                weeks[i].transition = Selectable.Transition.None;
                weeks[i].targetGraphic.CrossFadeColor(Color.white, 0, true, true);
                weeks[i].targetGraphic.color = chosen ? new Color(.34f, .39f, .49f) : new Color(.20f, .22f, .28f);
            }
            foreach (var card in cards)
                card.Find("select").gameObject.SetActive(selected != null && cards[selected.Id - 1] == card);
            Label(plan, "Strength/num", Percent(strength));
            Label(plan, "Fee/FeeNum", selected == null ? "0" : LegacyTitleGameSettings.FormatMoney(
                -LegacyOpeningPublicity.Quote(selected, duration, strength)));
            submit.interactable = league.Publicity.CanStart(selected, duration, strength, day);
            submit.GetComponentInChildren<Text>(true).text = Localize("核对费用", "Review cost");
            if (selected == null)
            {
                preview.text = Localize("先选择已解锁的平台，再调整周期和力度。", "Select an unlocked outlet to set duration and intensity.");
                return;
            }
            string date = FormatDate(LegacyOpeningPublicity.SettlementDay(day, duration));
            string factor = Percent(league.Publicity.NextFactor(selected));
            long balance = league.Balance - LegacyOpeningPublicity.Quote(selected, duration, strength);
            preview.text = Localize($"结算日 {date}    连投效果系数 {factor}\n扣费后余额 {FormatMoney(balance)}",
                $"Results on {date}    Repeat multiplier {factor}\nBalance after payment {FormatMoney(balance)}");
            if (balance <= 0)
                preview.text += Localize("（须大于零）", " (must be positive)");
            var ranges = Audiences.Select((name, index) =>
                league.Publicity.GainRange(selected, duration, strength, day, index)).ToArray();
            bool noGain = ranges.All(range => range.Max == 0);
            preview.text += "\n" + (noGain ?
                Localize("本次四项好感度均不会增加，仍会扣费。", "No reputation gain for any group. You will still be charged.") :
                Localize("可能增加  ", "Possible gains  ") + string.Join("    ", Audiences.Select((name, i) =>
                    ranges[i].Min == ranges[i].Max ? $"{name} {ranges[i].Min}" : $"{name} {ranges[i].Min}–{ranges[i].Max}")));
            preview.color = balance <= 0 || noGain ? new Color(1f, .79f, .51f) : Color.white;
        }

        private void ShowDetails(Transform source, Platform platform) => ShowPlatformHint(detail, source, platform);

        internal static void FillDetails(Transform detail, Platform platform)
        {
            var box = detail.Find("bg");
            box.Find("competition/mediaIcon").GetComponent<Image>().sprite = Logo(platform);
            Label(box, "competition/mediaIcon/name", PlatformName(platform));
            Label(box, "fighthistory/Text", Copy.descriptions[platform.Id - 1]);
            PrepareCards(box);
            var description = box.Find("fighthistory/Text").GetComponent<Text>();
            description.lineSpacing = 1f;
            description.verticalOverflow = VerticalWrapMode.Truncate;
            var graph = box.GetComponentsInChildren<RectTransform>(true).First(item => item.name == "Impression");
            for (int i = 0; i < Audiences.Length; i++)
            {
                // Email_Content keeps the original duplicated "1 (n)" columns and their "11" captions.
                var column = graph.Find((i + 1).ToString()) ?? graph.Find($"1 ({i})");
                Label(column, column.name.StartsWith("1 (") ? "11" : $"{i + 1}{i + 1}", Audiences[i]);
                column.Find("value").localScale = new Vector3(1, platform.Factors[i], 1);
            }
        }

        private void ShowPlatformHint(Transform detail, Transform source, Platform platform)
        {
            FillDetails(detail, platform);
            var rect = (RectTransform)detail;
            var parent = (RectTransform)rect.parent;
            var card = (RectTransform)source;
            // UIFacilityMediaItem offsets from the card pivot. Its popup uses the whole
            // canvas, so the right side of the center panel is not the screen edge.
            float offset = card.sizeDelta.x - (detail == activeDetail ? 120 : 200);
            var position = parent.InverseTransformPoint(card.TransformPoint(new Vector3(offset, 0)));
            var lower = parent.InverseTransformPoint(root.TransformPoint(root.rect.min));
            var upper = parent.InverseTransformPoint(root.TransformPoint(root.rect.max));
            position.x = Mathf.Clamp(position.x, lower.x, upper.x - rect.rect.width);
            position.y = Mathf.Clamp(position.y, lower.y + rect.rect.height, upper.y);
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
            Label(expense, "title", LegacyTitleGameSettings.Localize("确认支出", "Confirm expense"));
            Label(row, "name", LegacyTitleGameSettings.Localize("本次宣传花费", "Campaign cost"));
            Label(row, "cost", amount);
            Label(expense, "total/cost", amount);
            Label(expense, "current/finance", LegacyTitleGameSettings.FormatMoney(league.Balance));
            confirm.GetComponentInChildren<Text>(true).text = Localize("确认投放", "Pay & start");
            confirm.interactable = true;
            // Original UICenter shows only the top dialog above the frozen business page.
            detail.gameObject.SetActive(false);
            plan.gameObject.SetActive(false);
            LegacyOpeningExpenseDialog.Show(expense);
        }

        private void ConfirmExpense()
        {
            if (!expense.parent.gameObject.activeSelf)
                return;
            expense.parent.gameObject.SetActive(false);
            if (!league.Publicity.TryStart(selected, duration, strength, day))
            {
                ShowPlan();
                RefreshPlan();
                preview.text += Localize("\n未投放，请重新核对条件。", "\nCampaign not started. Check the requirements.");
                return;
            }
            if (paidFromLedger is { } posted)
            {
                var active = league.Publicity.Active;
                Close();
                posted(active);
            }
            else
            {
                history.gameObject.SetActive(false);
                HidePlan();
                Refresh();
            }
            changed();
        }

        internal static void DrawResult(Transform graph, Campaign result, float progress)
        {
            for (int i = 0; i < Audiences.Length; i++)
                DrawColumn(graph, i, Mathf.Lerp(result.Before[i], result.After[i], progress), true,
                    result.Data.confirmed ? result.Change(i) : 0);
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
            // UIBusinessPublicity keeps the neutral marker above its label at zero.
            caption.pivot = new Vector2(0.5f, value >= 0f ? 1f : 0f);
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

        internal static void Card(Transform card, Platform platform)
        {
            Label(card, "productname", PlatformName(platform));
            card.Find("productIcon").GetComponent<Image>().sprite = Logo(platform);
        }

        internal static void Hover(Transform target, Action enter, Action exit)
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
                        message.text = Copy.levels[level] + "\n" + Copy.attitudes[index * 7 + level];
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

        internal static void ApplySprite(Image image, string sprite)
        {
            // These sprites are already referenced by the original chart prefab and share one atlas.
            if (image == null || image.sprite?.name == sprite)
                return;
            var replacement = Shared.Value.FirstOrDefault(item => item.name == sprite);
            if (replacement != null)
                image.sprite = replacement;
        }

        private static Sprite Logo(Platform platform) => Logos.Value.Single(sprite => sprite.name == platform.Icon);
        private static string Percent(float value) => $"{value * 100:0.##}%";
        private static void Label(Transform owner, string path, string text)
        {
            var label = owner.Find(path).GetComponent<Text>();
            label.verticalOverflow = VerticalWrapMode.Overflow;
            label.text = text;
        }
    }
}
