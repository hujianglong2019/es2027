using System;
using System.Linq;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;
using static ESportsClub.Club.LegacyTitleGameSettings;
using static ESportsClub.Club.LegacyOpeningScheduleView;
using Award = ESportsClub.Club.LegacyOpeningCupRewards.Award;
using Kind = ESportsClub.Club.LegacyOpeningFinanceLedger.Kind;
using Fixture = ESportsClub.Club.LegacyOpeningLeague.PlayerFixture;

namespace ESportsClub.Club
{
    internal sealed class LegacyOpeningBusinessView
    {
        private readonly RectTransform root, sponsorPanel, comparison;
        private readonly RectTransform starHint;
        private RectTransform hoveredStars;
        private readonly Transform cup, leagueSection, tabs;
        private readonly Text heading, score, comparisonTitle, comparisonHint;
        private readonly LegacyOpeningClubTip cupHelp, leagueHelp;
        private readonly Button leagueSponsorTab, pendingPayment, confirm, signOnly, back, switchContract;
        private readonly Button resultsButton, renewalSchedule;
        private Award[] results = Array.Empty<Award>();
        private CupStatements statements;
        internal event Action<Award> RewardRequested;
        internal Func<Award, bool> ClaimReward { private get; set; }
        internal event Func<Award, Kind, bool> CupLedgerRequested;
        internal event Action<LegacyOpeningLeagueSponsors.Entry> ContractPaymentRequested;
        internal event Action<DateTime> RenewalScheduleRequested;
        private readonly Button signingLink, seasonBonusLink;
        private LegacyOpeningLeagueSponsors.Entry? displayedSigning, displayedBonus;
        private readonly int[] highlightedOffers = new int[LegacyOpeningCupSponsors.SlotCount];
        private readonly Button[] ask = new Button[LegacyOpeningCupSponsors.SlotCount];
        private readonly Button[] select = new Button[LegacyOpeningCupSponsors.SlotCount];
        private readonly Button[] review = new Button[LegacyOpeningCupSponsors.SlotCount];
        private readonly Transform[] cards = new Transform[LegacyOpeningCupSponsors.SlotCount];
        private readonly Button[] rows = new Button[3];
        private static readonly string[] Tiers = { "mini", "area", "ic", "world" };
        private int comparingSlot, selectedId;
        private bool signForCup, reviewing, removeSelection, showSponsorStatus;
        private readonly Action changed;
        private Action refreshCaptions;
        private LegacyOpeningLeague league;
        private Fixture fixture;
        private DateTime day;

        internal bool IsOpen => root.gameObject.activeInHierarchy;
        internal bool ComparingOffers => comparison.gameObject.activeInHierarchy;
        internal RectTransform TutorialSponsors => sponsorPanel;
        internal RectTransform TutorialLeagueSponsorTab => (RectTransform)leagueSponsorTab.transform;
        internal RectTransform TutorialCupContract => (RectTransform)cards[0];

        internal LegacyOpeningBusinessView(Transform parent, Font font, Action changed, Action close, Action<bool> openLeague)
        {
            this.changed = changed;
            root = Rect("Business Sponsors", parent, Vector2.zero, Vector2.one);
            root.gameObject.AddComponent<Image>().color = Color.clear;
            LegacyOpeningHomeView.FitPageBackdrop(root.GetComponent<Image>());
            sponsorPanel = Load("UIBusiness", font);
            var page = sponsorPanel.Find("UITeamSponser");
            var shell = (RectTransform)LegacyOpeningCareerMenu.Instantiate("UI/Club/business_publicity_shell",
                sponsorPanel, "UICenter", font).transform;
            shell.SetAsFirstSibling();
            shell.anchoredPosition = Vector2.zero;
            shell.gameObject.SetActive(true);
            shell.Find("Time").gameObject.SetActive(false);
            LegacyOpeningCareerMenu.Bind(shell, "Btn_Close", "Close Business", () => close());
            heading = Copy(shell, "Title/Text");
            heading.name = "Business Sponsor Heading";
            heading.resizeTextForBestFit = true;
            heading.resizeTextMinSize = 14;
            heading.resizeTextMaxSize = 23;
            tabs = shell.Find("TabsBg");
            Copy(tabs, "1 (0)/Text").text = "赞助商";
            Copy(tabs, "1 (1)/Text").text = "投资代言";
            Copy(tabs, "1 (2)/Text").text = "公关推广";
            tabs.Find("1 (3)").gameObject.SetActive(false);
            tabs.Find("1 (4)").gameObject.SetActive(false);
            cup = page.Find("Cup");
            leagueSection = page.Find("League");
            score = Label("Business Sponsor Score", page, font, "", 19,
                new Vector2(0.35f, 0.893f), new Vector2(0.745f, 0.985f));
            var cupTip = Bind(cup.Find("CupTip"), "Explain Cup Appeal");
            var leagueTip = Bind(leagueSection.Find("CupTip"), "Explain League Appeal");
            cupHelp = LegacyOpeningClubTip.Bind(cupTip, root, font, "Cup Sponsor Appeal");
            leagueHelp = LegacyOpeningClubTip.Bind(leagueTip, root, font, "League Sponsor Appeal");
            var leagueButton = leagueSection.Find("LeagueSponserItem/askBtn");
            signingLink = PaymentLink("Requirement", () => displayedSigning);
            seasonBonusLink = PaymentLink("TimePrize", () => displayedBonus);
            Button PaymentLink(string field, Func<LegacyOpeningLeagueSponsors.Entry?> displayed)
            {
                var title = Copy(leagueSection, "LeagueSponserItem/Item/" + field);
                var link = title.gameObject.AddComponent<Button>();
                link.targetGraphic = title;
                link.onClick.AddListener(() =>
                {
                    if (fixture != null || !link.isActiveAndEnabled || displayed() is not { } payment)
                        return;
                    LegacyTitleSettingsView.PlayClick();
                    ContractPaymentRequested?.Invoke(payment);
                });
                return link;
            }
            resultsButton = Bind(UnityEngine.Object.Instantiate(cup.Find("CupSponserItem/askBtn"), cup, false),
                "Review Cup Sponsor Results", () =>
                {
                    if (resultsButton.gameObject.activeInHierarchy)
                        ShowStatement(null);
                });
            Place(resultsButton.transform, 72, 355, 382, 39);
            var pendingButton = UnityEngine.Object.Instantiate(leagueButton, leagueButton.parent, false);
            var renewalButton = UnityEngine.Object.Instantiate(leagueButton, leagueButton.parent, false);
            renewalSchedule = Bind(renewalButton, "Review League Season Payments", () =>
            {
                if (fixture != null || !renewalButton.gameObject.activeInHierarchy)
                    return;
                var active = league.LeagueSponsors.ContractOn(day);
                if (active.Offer != null && day <= active.Ends)
                    RenewalScheduleRequested?.Invoke(active.Starts);
            });
            leagueSponsorTab = Bind(leagueButton, "Open League Sponsors", () => openLeague(false));
            pendingPayment = Bind(pendingButton, "Review Unclaimed League Payment", () =>
            {
                if (pendingButton.gameObject.activeInHierarchy && league.LeagueSponsors.Pending(day).Any())
                    openLeague(true);
            });

            for (int i = 0; i < cards.Length; i++)
            {
                int slot = i;
                var card = cards[i] = cup.Find(i == 0 ? "CupSponserItem" : "CupSponserItem (1)");
                var template = card.Find("askBtn");
                var details = UnityEngine.Object.Instantiate(template, card, false);
                var use = UnityEngine.Object.Instantiate(template, card, false);
                ask[i] = Bind(template, $"Sign Cup Sponsor {i} 0", () => BrowseContract(slot));
                var badge = card.Find("Num").gameObject.AddComponent<Button>();
                badge.targetGraphic = badge.GetComponent<Image>();
                badge.targetGraphic.raycastTarget = true;
                badge.transition = Selectable.Transition.None;
                badge.onClick.AddListener(() =>
                {
                    if (badge.isActiveAndEnabled && ask[slot].IsInteractable())
                        ask[slot].onClick.Invoke();
                });
                review[i] = Bind(details, $"Review Cup Sponsor {i}", () => Compare(slot, 0));
                select[i] = Bind(use, $"Select Cup Sponsor {i}", () => Choose(slot));
                Place(details, -308, -76, 116, 34);
                Place(use, -181, -76, 126, 34);
                Place(card.Find("item/overall"), -262, -26, 110, 23);
                Place(card.Find("item/product/name"), 70, 18, 228, 48);
            }

            comparison = Load("UITeamShowCupSponsers", font);
            comparisonTitle = Copy(comparison, "title");
            comparisonHint = Label("Cup Sponsor Comparison Hint", comparison, font, "", 19,
                new Vector2(0.025f, 0.084f), new Vector2(0.975f, 0.168f));
            back = Bind(comparison.Find("Close"), "Back To Cup Sponsors", Refresh);
            var ok = comparison.Find("BtnOk");
            switchContract = Bind(UnityEngine.Object.Instantiate(ok, comparison, false),
                "Switch Cup Sponsor Contract", () => BrowseContract(1 - comparingSlot));
            Place(switchContract.transform, 365, 376, 326, 42);
            signOnly = Bind(UnityEngine.Object.Instantiate(ok, comparison, false), "Sign Cup Sponsor Only", () => Confirm(true));
            confirm = Bind(ok, "Confirm Cup Sponsor Contract", () => Confirm(false));
            Place(back.transform, -408, -364, 208, 44);
            Place(signOnly.transform, -138, -364, 300, 44);
            var item = comparison.Find("item");
            // Clone before adding the runtime button so each row owns one click handler.
            for (int j = rows.Length - 1; j >= 0; j--)
            {
                int index = j;
                var row = j == 0 ? item : UnityEngine.Object.Instantiate(item, comparison, false);
                Place(row, -24, 259 - j * 190, 1098.9f, 188.2f);
                rows[j] = Bind(row, $"Compare Cup Sponsor {j}", () => Compare(comparingSlot, index));
            }
            starHint = LegacyOpeningTrainingHint.Create(root, font, "Sponsor Star Hint");
            Close();
        }

        private RectTransform Load(string name, Font font)
        {
            var panel = (RectTransform)LegacyOpeningCareerMenu.Instantiate("UI/Club/" + name, root, name, font).transform;
            PrepareCards(panel);
            return panel;
        }

        internal static void PrepareCards(Transform panel)
        {
            foreach (var label in panel.GetComponentsInChildren<Text>(true))
            {
                label.resizeTextForBestFit = true;
                label.resizeTextMinSize = 14;
                label.resizeTextMaxSize = Mathf.Clamp(label.fontSize, 18, 26);
                label.supportRichText = false;
            }
            foreach (var image in panel.GetComponentsInChildren<Image>(true))
            {
                if (image.name != "starMask")
                    continue;
                // UIOverallStar uses two overlapping strips with a fractional foreground.
                image.enabled = false;
                var front = image.transform.Find("star").GetComponent<Image>();
                var background = image.transform.parent.Find("bg/bgStar").GetComponent<Image>();
                image.transform.SetAsLastSibling();
                front.type = Image.Type.Filled;
                front.fillMethod = Image.FillMethod.Horizontal;
                front.fillOrigin = (int)Image.OriginHorizontal.Left;
                for (int i = 1; i < 5; i++)
                {
                    foreach (var star in new[] { background, front })
                    {
                        var clone = UnityEngine.Object.Instantiate(star, star.transform.parent, false);
                        clone.rectTransform.anchoredPosition += Vector2.right * (i * 21f);
                    }
                }
            }
        }

        private static void Stars(Transform parent, float level)
        {
            var strip = parent.Find("overall/starMask");
            for (int i = 0; i < strip.childCount; i++)
                strip.GetChild(i).GetComponent<Image>().fillAmount = Mathf.Clamp01(level - i);
        }

        // UIOverallStar uses UIHintCustom on the five stars. The offer row still owns the click.
        private void BindStarHint(Transform parent, float level)
        {
            var strip = (RectTransform)parent.Find("overall/bg");
            if (!strip.TryGetComponent<LegacyTeamMoodTarget>(out var hover))
            {
                var hit = strip.GetComponent<Image>() ?? strip.gameObject.AddComponent<Image>();
                hit.color = Color.clear;
                hit.raycastTarget = true;
                hover = strip.gameObject.AddComponent<LegacyTeamMoodTarget>();
                hover.Hide = () =>
                {
                    if (hoveredStars != strip) return;
                    hoveredStars = null;
                    if (starHint) starHint.gameObject.SetActive(false);
                };
            }
            hover.Show = () =>
            {
                hoveredStars = strip;
                starHint.SetAsLastSibling();
                starHint.gameObject.SetActive(true);
                string value = Mathf.Clamp(level, 0, 5).ToString("F2", System.Globalization.CultureInfo.InvariantCulture);
                string unit = value == "1.00" ? " star" : " stars";
                LegacyOpeningTrainingHint.DisplayText(starHint, strip, value + Localize("星", unit));
            };
            if (hoveredStars == strip)
                hover.Show();
        }

        private void ShowStars(Transform parent, float level)
        {
            Stars(parent, level);
            BindStarHint(parent, level);
        }

        private static void Place(Transform node, float x, float y, float width, float height)
        {
            var rect = (RectTransform)node;
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = new Vector2(x, y);
            rect.sizeDelta = new Vector2(width, height);
        }

        private static Button Bind(Transform node, string name, UnityAction click = null)
        {
            node.name = name;
            var image = node.GetComponent<Image>();
            image.raycastTarget = true;
            var button = node.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            button.onClick.AddListener(() =>
            {
                LegacyTitleSettingsView.PlayClick();
                click?.Invoke();
            });
            return button;
        }

        internal static Button CloneControl(Button source, Transform parent, string name, UnityAction action)
        {
            var button = UnityEngine.Object.Instantiate(source, parent, false);
            button.name = name;
            button.onClick.RemoveAllListeners();
            button.onClick.AddListener(() =>
            {
                if (!button.isActiveAndEnabled || !button.IsInteractable())
                    return;
                LegacyTitleSettingsView.PlayClick();
                action();
            });
            PrepareCards(button.transform);
            return button;
        }

        private static Text Copy(Transform parent, string path) => parent.Find(path).GetComponent<Text>();

        internal void BindBusinessTabs(Font font, Action publicity, Action endorsements)
        {
            LegacyOpeningCareerMenu.Bind(tabs, "1 (1)", "Open Business Endorsements", () => endorsements());
            LegacyOpeningCareerMenu.Bind(tabs, "1 (2)", "Open Business Publicity", () => publicity());
        }

        internal void Show(LegacyOpeningLeague state, DateTime date, Fixture cup) =>
            Display(state, date, cup, false);

        internal void ResumeCup(LegacyOpeningLeague state, DateTime date, Fixture cup) =>
            Display(state, date, cup, cup != null && fixture == cup && league == state && day == date.Date);

        private void Display(LegacyOpeningLeague state, DateTime date, Fixture cup, bool resume)
        {
            refreshCaptions ??= BindCaptions(root.gameObject);
            refreshCaptions();
            league = state;
            day = date.Date;
            fixture = cup;
            root.GetComponent<Image>().color = cup == null ? Color.clear : new Color(.025f, .038f, .06f, .88f);
            // Resume only the browsed IDs. BrowseContract resolves them against today's offers,
            // while Refresh reads the actual assignment and lock from this edition.
            if (!resume)
                Array.Clear(highlightedOffers, 0, highlightedOffers.Length);
            var caption = Copy(tabs, "1 (0)/Text");
            caption.text = cup == null ? Localize("赞助商", "Sponsors") : Localize("杯赛赞助", "Cup sponsors");
            caption.resizeTextForBestFit = true;
            caption.resizeTextMinSize = 12;
            caption.resizeTextMaxSize = caption.fontSize;
            var size = root.rect.size;
            float scale = size.x > 0 && size.y > 0 ? Mathf.Min(1, size.x / 1280f, size.y / 910f) : 1;
            sponsorPanel.localScale = comparison.localScale = new Vector3(scale, scale, 1);
            Refresh();
            root.SetAsLastSibling();
            root.gameObject.SetActive(true);
            AlignBusinessTab(tabs, "1 (0)");
        }

        internal static void AlignBusinessTab(Transform tabs, string active)
        {
            LayoutRebuilder.ForceRebuildLayoutImmediate((RectTransform)tabs);
            var highlight = (RectTransform)tabs.Find("Btn_Select");
            highlight.GetComponent<Image>().raycastTarget = false;
            var current = (RectTransform)tabs.Find(active);
            highlight.anchoredPosition = current.anchoredPosition;
            highlight.sizeDelta = current.sizeDelta;
        }

        internal void Close() => root.gameObject.SetActive(false);

        internal void CompareMailOffer(LegacyOpeningCupSponsors.Reminder reminder, int id)
        {
            if (league.CupSponsors.MailTarget(reminder, id, day) is { } target)
                Compare(target.Slot, target.Index);
            else
            {
                showSponsorStatus = true;
                score.text = Localize("该信中的报价已失效，请查看当前合同与报价。",
                    "That offer is no longer available. Check current contracts and offers.");
                RefreshCupHeader();
            }
        }

        private void Refresh()
        {
            selectedId = 0;
            statements?.Hide();
            comparison.gameObject.SetActive(false);
            sponsorPanel.gameObject.SetActive(true);
            var sponsors = league.CupSponsors;
            heading.text = fixture == null ? Localize("商务", "Business") :
                league.GetCupMatchLabels(fixture).Name;
            int points = sponsors.Score(day);
            results = fixture == null ? league.CupRewards.ResultsThrough(day) : Array.Empty<Award>();
            string since = FormatDate(LegacyOpeningCupSponsors.ScoreStart(day));
            cupHelp.SetText(Localize("对杯赛赞助商的吸引力", "Appeal to Cup Sponsors"),
                Localize($"杯赛积分从 {since} 起算。\n积分越高，越有机会获得更好的报价。\n\n空位每月刷新报价。\n1 月用完合同次数后，还会补充报价。",
                    $"Cup points since {since} determine appeal. More points can attract better deals.\n\nOpen slots get new offers monthly. In January, using up a contract also brings new offers."));
            leagueHelp.SetText(Localize("对联赛赞助商的吸引力", "Appeal to League Sponsors"),
                Localize("联赛级别和上赛季排名决定吸引力。\n排名越高，越有机会获得更好的合同。\n\n赞助商好感也会影响报价。",
                    "Your division and rank last season determine appeal. A higher rank can attract better deals.\n\nSponsor relations also affect offers."));
            showSponsorStatus = fixture != null;
            score.text = Localize("赞助积分  ", "Sponsor points  ") + points;
            RefreshCupHeader();
            Copy(cup, "Image/text").text = Localize("杯赛赞助", "Cup sponsors");
            Copy(cup, "CupStars").text = Localize("对杯赛赞助商的吸引力", "Cup sponsor appeal");
            ShowStars(cup.Find("CupStars"), LegacyOpeningCupSponsors.Attraction(points));
            bool editable = fixture != null && sponsors.CanSelect(fixture);
            int selection = fixture == null ? -1 : sponsors.Selected(fixture);
            if (fixture != null)
            {
                string brand = selection < 0 ? Localize("无赞助", "None") : sponsors.Active(selection).Offer.DisplayName;
                score.text += Localize($" · 本届赞助 · {brand}\n", $" · Sponsor · {brand}\n");
                score.text += !editable ? Localize("已锁定", "Locked") :
                    league.GameType == LegacyOpeningConfig.Game.FPS
                        ? Localize("确认地图后锁定", "Locks on map confirmation")
                        : Localize("进入 BP 后锁定", "Locks when the draft starts");
            }
            for (int i = 0; i < cards.Length; i++)
            {
                var contract = sponsors.Active(i);
                bool signed = contract.Offer != null;
                var card = cards[i];
                var item = card.Find("item");
                item.gameObject.SetActive(signed);
                review[i].gameObject.SetActive(signed);
                select[i].gameObject.SetActive(signed && fixture != null);
                ask[i].gameObject.SetActive(!signed);
                int count = sponsors.Offers(i).Count;
                card.Find("Num").gameObject.SetActive(!signed && count > 0);
                Copy(card, "Num/Text").text = count.ToString();
                var tip = Copy(card, "Tip");
                bool waiting = !signed && count == 0 && day > league.OpeningDate;
                tip.gameObject.SetActive(waiting);
                if (waiting)
                {
                    Place(tip.transform, 35, -52, 760, 36);
                    string nextMonth = FormatDate(new DateTime(day.Year, day.Month, 1).AddMonths(1));
                    tip.text = day.Month == 1 && day.Day < 31
                        ? Localize("1 月合同用完后，推进日期查看新报价", "In January, advance a day to check for new offers.")
                        : Localize($"下次报价刷新日期 · {nextMonth}", $"Next offer refresh · {nextMonth}");
                }
                ask[i].interactable = count > 0;
                Caption(ask[i], Localize("赞助请求", "Sponsor offers"));
                if (!signed)
                    continue;
                bool selected = selection == i;
                ShowCard(item, contract.Offer, contract.Remaining, true, selected);
                Caption(review[i], Localize("查看条款", "View terms"));
                Caption(select[i], editable ? selected ? Localize("取消选用", "Deselect") : Localize("选用", "Select")
                    : selected ? Localize("已锁定", "Locked in") : Localize("未选用", "Not selected"));
                select[i].interactable = editable;
            }
            ShowLeague();
        }

        private void RefreshCupHeader()
        {
            score.gameObject.SetActive(showSponsorStatus && results.Length == 0);
            resultsButton.gameObject.SetActive(results.Length > 0);
            if (results.Length == 0)
                return;
            int pending = results.Count(result => !result.IsClaimed);
            Caption(resultsButton, score.text + " · " + (pending == 0
                ? Localize("杯赛结算", "Cup results")
                : Localize($"杯赛结算（{pending} 笔待领）", $"Cup results ({pending} unclaimed)")));
        }

        internal void ShowStatement(Award origin)
        {
            if (fixture != null || results.Length == 0 || !IsOpen)
                return;
            int index = Array.IndexOf(results, origin);
            if (index < 0)
                index = Array.FindIndex(results, award => !award.IsClaimed);
            statements ??= new CupStatements(root, score.font, Refresh, award => RewardRequested?.Invoke(award),
                CupLedgerRequested, ClaimReward);
            sponsorPanel.gameObject.SetActive(false);
            statements.Open(league, day, results, Math.Max(0, index));
        }

        internal static string SponsorOutcome(int target, int bonus, long paid) =>
            bonus == 0 || target == 0 ? Localize("本赛事无赞助奖金", "No bonus for this cup") :
            Target(target) + (paid > 0 ? Localize(" · 达标", " · Target met") :
                Localize(" · 未达标，无赞助奖金", " · Target missed, no bonus"));

        // Use a separate instance of the offer window. Historical cards never inherit signing callbacks.
        internal sealed class CupStatements
        {
            private readonly Action<Award> openMail;
            private readonly Func<Award, bool> claimReward;
            private readonly Button reviewClaim, cancelClaim, confirmClaim;
            private Award reviewingClaim;
            private LegacyOpeningLeague league;
            private DateTime day;
            private Award[] results;
            private readonly RectTransform panel;
            private readonly Transform card, cupHeader;
            private readonly Text title, finish, outcome, status, position;
            private readonly Transform[] amounts = new Transform[3];
            private readonly Button[] links = new Button[2];
            private readonly Button close, previous, next, pending, mail;
            private int index;

            internal CupStatements(RectTransform parent, Font font, Action back, Action<Award> openMail = null,
                Func<Award, Kind, bool> openLedger = null, Func<Award, bool> claimReward = null)
            {
                this.openMail = openMail;
                this.claimReward = claimReward;
                panel = (RectTransform)LegacyOpeningCareerMenu.Instantiate("UI/Club/UITeamShowCupSponsers",
                    parent, "Cup Sponsor Statements", font).transform;
                PrepareCards(panel);
                title = Copy(panel, "title");
                card = panel.Find("item");
                card.gameObject.SetActive(true);
                Place(card, 0, 239, 1098.9f, 188.2f);
                var top = Resources.Load<GameObject>("UI/Club/cup_overview").transform.Find("CupDetail/Top");
                cupHeader = UnityEngine.Object.Instantiate(top, panel, false);
                cupHeader.name = "Cup Statement Event";
                Place(cupHeader, 0, 239, 1035, 184);
                Place(cupHeader.Find("Bg"), -290, 0, 456, 151);
                Place(cupHeader.Find("Icon"), -290, 0, 168, 168);
                Place(cupHeader.Find("Name"), 228, 25, 566, 45);
                Place(cupHeader.Find("Time"), 228, -25, 566, 40);
                Copy(cupHeader, "Name").font = Copy(cupHeader, "Time").font = font;
                PrepareCards(cupHeader);
                finish = Line("Cup Statement Rank", 105, 24);
                outcome = Line("Cup Statement Target", 59, 21);
                status = Line("Cup Statement Status", -216, 21);
                position = Line("Cup Statement Position", -287, 19);
                var template = Resources.Load<GameObject>("UI/Club/SponsorMail/Content_CupSecretaryEnd").transform.Find("Items/item");
                for (int i = 0; i < amounts.Length; i++)
                {
                    var row = amounts[i] = UnityEngine.Object.Instantiate(template, panel, false);
                    row.name = "Cup Statement Amount " + i;
                    row.gameObject.SetActive(true);
                    Place(row, 0, -12 - i * 66, 1035, 63);
                    PrepareCards(row);
                    Copy(row, "title").font = Copy(row, "value").font = font;
                    if (i < links.Length && openLedger != null)
                    {
                        var kind = i == 0 ? Kind.TournamentPrize : Kind.Sponsorship;
                        links[i] = LegacyOpeningMailbox.BindCupLink(row, () =>
                        {
                            if (!openLedger(results[index], kind))
                                status.text = LegacyOpeningMailbox.CupLedgerUnavailable;
                        });
                    }
                }
                var ok = panel.Find("BtnOk");
                previous = ActionButton("Newer Cup Statement", -190, -364, 178, () => Show(index - 1));
                next = ActionButton("Older Cup Statement", 0, -364, 178, () => Show(index + 1));
                pending = ActionButton("Next Unclaimed Cup Statement", 366, 376, 320, JumpToPending);
                if (claimReward != null)
                {
                    // Keep confirmation away from the first click and the next unclaimed edition.
                    reviewClaim = ActionButton("Review Cup Statement Claim", 316, -284, 400, ReviewClaim);
                    cancelClaim = ActionButton("Cancel Cup Statement Claim", 316, -284, 400, () => Show(index));
                    var source = Resources.Load<GameObject>("UI/Club/SponsorMail/SponsorMailControls")
                        .transform.Find("Btn").GetComponent<Button>();
                    confirmClaim = CloneControl(source, panel, "Confirm Cup Statement Claim", ConfirmClaim);
                    confirmClaim.GetComponentInChildren<Text>(true).font = font;
                    Place(confirmClaim.transform, -316, -284, 400, 44);
                }
                mail = Bind(ok, "Open Cup Statement Mail", OpenMail);
                Place(ok, 316, -364, 400, 44);
                close = Bind(panel.Find("Close"), "Back From Cup Statements", () => back());
                Place(close.transform, -405, -364, 200, 44);

                Button ActionButton(string name, float x, float y, float width, UnityAction action)
                {
                    var copy = UnityEngine.Object.Instantiate(ok, panel, false);
                    Place(copy, x, y, width, 44);
                    return Bind(copy, name, action);
                }

                Text Line(string name, float y, int size)
                {
                    var line = Label(name, panel, font, "", size, Vector2.zero, Vector2.one);
                    Place(line.transform, 0, y, 1020, 42);
                    return line;
                }
            }

            internal void Hide()
            {
                reviewingClaim = null;
                panel.gameObject.SetActive(false);
            }

            internal void Open(LegacyOpeningLeague state, DateTime date, Award[] awards, int page)
            {
                (league, day, results) = (state, date, awards);
                var size = ((RectTransform)panel.parent).rect.size;
                float scale = size.x > 0 && size.y > 0 ? Mathf.Min(1, size.x / 1280f, size.y / 910f) : 1;
                panel.localScale = new Vector3(scale, scale, 1);
                panel.SetAsLastSibling();
                Show(page);
            }

            private void Show(int page)
            {
                if (page < 0 || page >= results.Length)
                    return;
                var award = results[page];
                reviewingClaim = null;
                var sponsors = league.CupSponsors;
                var receipt = sponsors.Receipt(award.CupId, award.Rank, award.Day);
                index = page;
                panel.gameObject.SetActive(true);
                bool sponsored = receipt.Sponsor != null;
                int tier = sponsors.TierForCup(award.CupId);
                string name = LegacyOpeningCupDefinition.DisplayName(award.CupName);
                title.text = sponsored ? Localize("杯赛赞助结算", "Cup sponsorship results") :
                    Localize("杯赛结算", "Cup results");
                card.gameObject.SetActive(sponsored);
                cupHeader.gameObject.SetActive(!sponsored);
                if (sponsored)
                {
                    BindCupCard(card, receipt.Sponsor, 1, false, true, tier, historical: true);
                    Copy(card, "contractTime/time").text = Localize("本届消耗次数", "Uses spent");
                    outcome.text = SponsorOutcome(receipt.Target, receipt.Bonus, award.SponsorCash);
                }
                else
                {
                    LegacyOpeningCupView.BindCupLogo(cupHeader, award.Icon);
                    Copy(cupHeader, "Name").text = name;
                    Copy(cupHeader, "Time").text = Localize("赛事总奖池  ", "Total prize pool  ") + FormatMoney(award.PrizePool);
                    outcome.text = sponsors.RecordedRank(award.CupId, award.Day) == award.Rank
                        ? Localize("本届未选用赞助合同", "No sponsor selected for this cup")
                        : Localize("本届无赞助记录", "No sponsorship record for this cup");
                }
                finish.text = Localize("结算日 ", "Settlement date ") + FormatDate(award.Day) +
                    " · " + (sponsored ? name : CupTierName(tier)) +
                    Localize($" · 第 {award.Rank} 名", $" · Rank {award.Rank}");
                bool showBonus = sponsored || award.SponsorCash > 0;
                amounts[1].gameObject.SetActive(showBonus);
                Place(amounts[0], 0, showBonus ? -12 : -45, 1035, 63);
                Place(amounts[2], 0, showBonus ? -144 : -111, 1035, 63);
                Amount(0, Localize("杯赛奖金", "Cup prize"), award.Cash - award.SponsorCash);
                Amount(1, Localize("赞助奖金", "Sponsor bonus"), award.SponsorCash);
                Amount(2, Localize("现金合计", "Total cash"), award.Cash);
                bool visible = LegacyOpeningCupRewards.InMailbox(award, day);
                status.text = (award.ClaimedOn is DateTime paid
                    ? Localize("已入账 · ", "Credited · ") + FormatDate(paid)
                    : Localize("待领取", "Unclaimed")) + Localize($" · 杯赛积分 +{award.Points}", $" · Cup points +{award.Points}");
                if (!visible)
                    status.text += Localize(" · 原信已归档", " · Message archived");
                position.text = $"{page + 1} / {results.Length}";
                position.gameObject.SetActive(results.Length > 1);
                previous.gameObject.SetActive(results.Length > 1);
                next.gameObject.SetActive(results.Length > 1);
                previous.interactable = page > 0;
                next.interactable = page + 1 < results.Length;
                pending.gameObject.SetActive(results.Any(item => item != award && !item.IsClaimed));
                mail.gameObject.SetActive(visible && openMail != null);
                if (claimReward != null)
                {
                    reviewClaim.gameObject.SetActive(visible && !award.IsClaimed);
                    cancelClaim.gameObject.SetActive(false);
                    confirmClaim.gameObject.SetActive(false);
                    Caption(reviewClaim, Localize("核对本届奖励", "Review cup reward"));
                    Caption(cancelClaim, Localize("取消领取", "Cancel"));
                }
                Caption(close, openMail != null ? Localize("返回赞助总览", "Back to sponsors") :
                    links[0] != null ? Localize("返回杯赛", "Back to cup") : Localize("返回流水", "Back to transactions"));
                Caption(previous, Localize("上一笔", "Previous"));
                Caption(next, Localize("下一笔", "Next"));
                Caption(pending, Localize("下一笔待领", "Next unclaimed"));
                Caption(mail, award.IsClaimed ? Localize("查看回执", "View receipt") :
                    league.Settings.IsEmailAutoConfirmed(LegacyOpeningSettings.EmailType.CupSecretaryEnd)
                        ? Localize("打开原信并领取", "Open message & claim")
                        : Localize("查看奖励信", "View reward mail"));
            }

            private void ReviewClaim()
            {
                if (!reviewClaim.isActiveAndEnabled || results[index].IsClaimed)
                    return;
                reviewingClaim = results[index];
                reviewClaim.gameObject.SetActive(false);
                cancelClaim.gameObject.SetActive(true);
                confirmClaim.gameObject.SetActive(true);
                mail.gameObject.SetActive(false);
                string date = FormatDate(day);
                string cash = FormatMoney(reviewingClaim.Cash);
                status.text = Localize($"确认后于 {date} 入账 {cash} · 杯赛积分 +{reviewingClaim.Points}",
                    $"Claim {cash} on {date} · Cup points +{reviewingClaim.Points}");
                Caption(confirmClaim, Localize("确认领取", "Claim reward"));
            }

            private void ConfirmClaim()
            {
                // Paging, leaving the window or reopening a letter invalidates the pending confirmation.
                var award = reviewingClaim;
                if (award == null || award != results[index] || !confirmClaim.isActiveAndEnabled)
                    return;
                reviewingClaim = null;
                bool collected = claimReward(award);
                Show(index);
                if (!collected && !award.IsClaimed)
                    status.text = Localize("未能领取，请重新打开本届奖励信。", "Reward not claimed. Reopen the reward message.");
            }

            private void Amount(int i, string label, long value)
            {
                if (i < links.Length && links[i] != null)
                    LegacyOpeningMailbox.SetCupLink(links[i], label, value > 0 && results[index].IsClaimed);
                else
                    Copy(amounts[i], "title").text = label;
                LegacyOpeningMailbox.SetFinanceAmount(Copy(amounts[i], "value"), value);
            }

            private void JumpToPending()
            {
                for (int offset = 1; offset < results.Length; offset++)
                {
                    int page = (index + offset) % results.Length;
                    if (results[page].IsClaimed)
                        continue;
                    Show(page);
                    break;
                }
            }

            private void OpenMail()
            {
                if (mail.gameObject.activeInHierarchy && index < results.Length)
                    openMail?.Invoke(results[index]);
            }
        }

        private void ShowLeague()
        {
            var sponsors = league.LeagueSponsors;
            var contract = sponsors.ContractOn(day);
            var offer = contract.Offer;
            bool active = offer != null && day <= contract.Ends;
            var leagueTitle = Copy(leagueSection, "Image/text");
            leagueTitle.text = Localize("联赛赞助", "League sponsors");
            Copy(leagueSection, "LeagueStars").text = Localize("对联赛赞助商的吸引力", "League sponsor appeal");
            ShowStars(leagueSection.Find("LeagueStars"), sponsors.AttractionOn(day));
            var item = leagueSection.Find("LeagueSponserItem/Item");
            item.gameObject.SetActive(active);
            var notice = Copy(leagueSection, "LeagueSponserItem/Tip");
            notice.gameObject.SetActive(!active && offer != null);
            Place(notice.transform, 5, 10, 940, 50);
            notice.text = active || offer == null ? "" : offer.DisplayName +
                Localize($" · 已于 {FormatDate(contract.Ends)} 到期", $" · Expired {FormatDate(contract.Ends)}");
            // Opening the overview must not generate a new set of league offers.
            int pending = sponsors.Pending(day).Count();
            bool showPending = fixture == null && pending > 0;
            pendingPayment.gameObject.SetActive(showPending);
            var receipts = active && fixture == null ? sponsors.ContractPayments(contract.Starts, day)
                : Array.Empty<LegacyOpeningLeagueSponsors.Entry>();
            var renewals = receipts.Where(entry => entry.kind == LegacyOpeningLeagueSponsors.Funding.NextSeason).ToArray();
            bool showRenewals = active && fixture == null && RenewalScheduleRequested != null &&
                (renewals.Length > 0 || sponsors.RenewalDates(offer, contract.Starts, day).Length > 0);
            renewalSchedule.gameObject.SetActive(showRenewals);
            int count = renewals.Count(entry => !entry.paid);
            Caption(renewalSchedule, count == 0 ? Localize("续季款明细", "Season payments") :
                Localize($"续季款 · 待领 {count} 笔", $"Season payments · {count} unclaimed"));
            int buttons = 1 + (showPending ? 1 : 0) + (showRenewals ? 1 : 0);
            float width = buttons == 3 ? 316 : buttons == 2 ? 360 : 520;
            float offset = (buttons - 1) * (width + 10) / 2;
            // Leave the unsigned contract slot empty, as in UITeamSponsers. The header remains
            // a shortcut to the offers after delivery, including when reminders are turned off.
            bool headerLink = offer == null && !showPending && fixture == null &&
                (sponsors.HasOffersOn(day) || day > league.OpeningDate);
            leagueSponsorTab.gameObject.SetActive(fixture == null && (headerLink || offer != null || showPending));
            leagueTitle.gameObject.SetActive(!headerLink);
            leagueSponsorTab.image.color = headerLink ? Color.clear : Color.white;
            leagueSponsorTab.GetComponentInChildren<Text>(true).color = headerLink ? leagueTitle.color : ask[0].GetComponentInChildren<Text>(true).color;
            if (headerLink)
                Place(leagueSponsorTab.transform, 401, 113, 187, 34);
            else
                Place(leagueSponsorTab.transform, 5 - offset, -86, width, 37);
            Place(renewalSchedule.transform, 5 - offset + width + 10, -86, width, 37);
            Place(pendingPayment.transform, 5 + offset, -86, width, 37);
            Caption(pendingPayment, Localize($"查看待领款 · 共 {pending} 笔",
                pending == 1 ? "View 1 unclaimed payment" : $"View unclaimed payments ({pending})"));
            string action = active ? Localize("查看合同与收款记录", "View contract and payments")
                : Localize("查看联赛报价", "View league offers");
            Caption(leagueSponsorTab, headerLink ? leagueTitle.text : action);
            displayedSigning = displayedBonus = null;
            if (active && fixture == null && ContractPaymentRequested != null)
            {
                // Prefer the first unpaid bonus, otherwise the latest receipt for this signing.
                foreach (var payment in receipts)
                {
                    if (payment.kind == LegacyOpeningLeagueSponsors.Funding.Signing)
                        displayedSigning = payment;
                    if (payment.kind != LegacyOpeningLeagueSponsors.Funding.Promotion)
                        continue;
                    displayedBonus = payment;
                    if (!payment.paid)
                        break;
                }
            }
            EnableLink(signingLink, displayedSigning.HasValue);
            EnableLink(seasonBonusLink, displayedBonus.HasValue);
            static void EnableLink(Button link, bool enabled)
            {
                link.enabled = enabled;
                link.targetGraphic.raycastTarget = enabled;
                // The original amount is a separate Text outside the title rectangle.
                Copy(link.transform, "Requirement (1)").raycastTarget = enabled;
            }
            if (!active)
                return;
            Brand(item, "Icon", offer.Icon, offer.SponsorId, offer.DisplayName);
            ShowStars(item, offer.Attraction);
            void Field(string path, string title, string value)
            {
                Copy(item, path).text = title;
                Copy(item, path + "/Requirement (1)").text = value;
            }
            Field("Requirement", displayedSigning.HasValue ? Localize("查看签约款 >", "View signing payment >") :
                Localize("签约款", "On signing"), FormatMoney(sponsors.SignedAmount(offer, contract.Starts)));
            string bonusLabel = displayedBonus is { } result
                ? result.paid ? Localize("查看奖金回执 >", "View bonus receipt >") : Localize("查看待领奖金 >", "View unclaimed bonus >")
                : LegacyOpeningLeagueSponsors.PaymentLabel(LegacyOpeningLeagueSponsors.Funding.Promotion);
            Field("TimePrize", bonusLabel,
                offer.PromotionBonus > 0 ? FormatMoney(offer.PromotionBonus) : Localize("无", "None"));
            Field("Time", offer.TermLabel + Localize(" · 到期日", " · Expires"), FormatDate(contract.Ends));
        }

        private static void Brand(Transform product, string path, string icon, int id, string name)
        {
            var logo = product.Find(path).GetComponent<Image>();
            logo.sprite = LegacyOpeningMailbox.SponsorLogo(icon);
            logo.preserveAspect = true;
            Copy(product, "name").text = name;
            product.Find("true").gameObject.SetActive(id > 100);
            Copy(product, "true/Text").text = Localize("真实赞助商", "Real sponsor");
        }

        internal static string CupTierName(int tier) => tier switch
        {
            0 => Localize("城市杯", "City cup"),
            1 => Localize("地区杯", "Regional cup"),
            2 => Localize("洲际杯", "Continental cup"),
            3 => Localize("全球杯", "World cup"),
            _ => "—"
        };

        private void ShowCard(Transform item, LegacyOpeningCupSponsors.Offer offer, int uses, bool signed, bool selected)
        {
            BindCupCard(item, offer, uses, signed, selected, league.CupSponsors.CupTier(fixture));
            BindStarHint(item, offer.Level);
        }

        internal static void BindCupCard(Transform item, LegacyOpeningCupSponsors.Offer offer, int uses,
            bool signed, bool selected, int tier, bool historical = false)
        {
            Brand(item.Find("product"), "icon", offer.Icon, offer.SponsorId, offer.DisplayName);
            Stars(item, offer.Level);
            var marker = item.Find("select").GetComponent<Image>();
            marker.gameObject.SetActive(selected);
            marker.raycastTarget = false;
            Copy(item, "contractTime/time").text = signed ? Localize("剩余次数", "Uses left") : Localize("可用次数", "Uses");
            Copy(item, "contractTime/time/seasonCount").text = uses.ToString();
            Copy(item, "level").text = Localize("杯赛级别", "Cup tier");
            Copy(item, "rank").text = Localize("名次要求", "Target");
            Copy(item, "prize").text = Localize("赞助奖金", "Bonus");
            var current = item.Find("Current") as RectTransform;
            // Only UIPerGame ships the current-tier strip. The business cards use the
            // same four row anchors but the original overview has no fixture context.
            if (current == null && tier >= 0)
            {
                var template = Resources.Load<GameObject>("UI/Club/fps_pregame_cup")
                    .transform.Find("SponsorInfo/Sponsor1/item/Current");
                current = (RectTransform)UnityEngine.Object.Instantiate(template, item, false);
                current.name = "Current";
                current.SetSiblingIndex(item.Find("mini").GetSiblingIndex());
            }
            if (current != null)
                current.gameObject.SetActive(tier >= 0 && tier < Tiers.Length);
            for (int t = 0; t < Tiers.Length; t++)
            {
                var line = item.Find(Tiers[t]);
                var title = Copy(line, "area");
                Place(title.transform, -9, 0, 132, 33);
                Place(line.Find("requirement"), 129, 0, 132, 31);
                title.text = CupTierName(t);
                var highlight = line.GetComponent<Image>();
                highlight.enabled = t == tier;
                highlight.raycastTarget = false;
                if (t == tier)
                {
                    title.text += Localize(" · 本届", historical ? "\nThis cup" : "\nCurrent");
                    if (current != null)
                        current.anchoredPosition = ((RectTransform)line).anchoredPosition;
                }
                bool pays = offer.Ranks[t] > 0 && offer.Prizes[t] > 0;
                Copy(line, "requirement").text = pays ? Target(offer.Ranks[t]) : "—";
                Copy(line, "moneyValue").text = pays ? FormatMoney(offer.Prizes[t]) : Localize("无赞助奖金", "No bonus");
            }
        }

        private static void Caption(Button button, string text) =>
            button.GetComponentInChildren<Text>(true).text = text;

        internal static string Target(int rank) => rank == 1
            ? Localize("冠军", "Champion") : Localize($"前 {rank} 名", $"Top {rank}");

        private void BrowseContract(int slot)
        {
            int index = 0;
            var sponsors = league.CupSponsors;
            if (sponsors.Active(slot).Offer == null)
            {
                var offers = sponsors.Offers(slot);
                for (int i = 0; i < offers.Count; i++)
                    if (offers[i].Id == highlightedOffers[slot])
                        index = i;
            }
            Compare(slot, index);
        }

        private void Compare(int slot, int index)
        {
            var sponsors = league.CupSponsors;
            var active = sponsors.Active(slot);
            bool signed = active.Offer != null;
            var offers = signed ? new[] { active.Offer } : sponsors.Offers(slot);
            if (index < 0 || index >= offers.Count)
            {
                Refresh();
                return;
            }
            comparingSlot = slot;
            var chosen = offers[index];
            reviewing = signed;
            selectedId = chosen.Id;
            if (!signed)
                highlightedOffers[slot] = selectedId;
            int other = 1 - slot;
            bool otherSigned = sponsors.Active(other).Offer != null;
            int count = sponsors.Offers(other).Count;
            switchContract.gameObject.SetActive(otherSigned || count > 0);
            Caption(switchContract, otherSigned
                ? Localize($"查看合同 {other + 1}", $"View contract {other + 1}")
                : Localize($"合同 {other + 1} · 查看 {count} 份报价",
                    count == 1 ? $"Contract {other + 1} · View 1 offer" : $"Contract {other + 1} · View {count} offers"));
            sponsorPanel.gameObject.SetActive(false);
            comparison.gameObject.SetActive(true);
            LegacyOpeningModalBackdrop.Show(comparison, .53f);
            comparisonTitle.text = signed
                ? Localize($"合同 {slot + 1} · 已签约", $"Contract {slot + 1} · Signed")
                : Localize($"选择杯赛赞助 · 合同 {slot + 1}", $"Choose a cup sponsor · Contract {slot + 1}");
            int tier = sponsors.CupTier(fixture);
            for (int j = 0; j < rows.Length; j++)
            {
                var row = rows[j];
                row.gameObject.SetActive(j < offers.Count);
                if (j >= offers.Count)
                    continue;
                var offer = offers[j];
                row.interactable = !signed;
                row.image.rectTransform.anchoredPosition = new Vector2(signed ? 0 : -24, signed ? 80 : 259 - j * 190);
                ShowCard(row.transform, offer, signed ? active.Remaining : offer.Uses, signed, index == j);
            }
            Caption(back, Localize("返回", "Back"));
            signForCup = fixture != null && sponsors.CanSelect(fixture);
            removeSelection = signed && signForCup && sponsors.Selected(fixture) == slot;
            bool split = !signed && signForCup;
            signOnly.gameObject.SetActive(split);
            Caption(signOnly, Localize("仅签约，本届选择不变", "Sign only · Keep cup selection"));
            bool plainOffer = !signed && fixture == null;
            Place(back.transform, plainOffer ? 99 : -408, -364, plainOffer ? 166 : 208, plainOffer ? 32 : 44);
            Place(confirm.transform, plainOffer ? 363 : split ? 270 : 198, -364,
                plainOffer ? 320 : split ? 486 : 630, plainOffer ? 32 : 44);
            confirm.gameObject.SetActive(!signed || signForCup);
            if (signed)
                Caption(confirm, removeSelection
                    ? Localize($"取消本届选用 · {chosen.DisplayName}", $"Deselect for this cup · {chosen.DisplayName}")
                    : Localize($"本届选用 · {chosen.DisplayName}", $"Use for this cup · {chosen.DisplayName}"));
            else
                Caption(confirm, signForCup
                    ? Localize($"签约并选用于本届 · {chosen.DisplayName}", $"Sign and use for this cup · {chosen.DisplayName}")
                    : Localize($"确认签约 · {chosen.DisplayName}", $"Sign · {chosen.DisplayName}"));
            comparisonHint.text = Localize("每届选用扣 1 次，未达标也消耗次数。", "Each sponsored cup counts as one use, even if you miss the target. ") +
                (league.Settings.IsEmailAutoConfirmed(LegacyOpeningSettings.EmailType.CupSecretaryEnd)
                    ? Localize("打开杯赛奖励信时自动领取奖金。", "Opening the results mail claims any bonus automatically.")
                    : Localize("达标后可在杯赛结算或奖励信确认领取奖金。", "Claim any bonus in Cup results or the reward message."));
            if (signed && fixture != null && !signForCup)
                comparisonHint.text = sponsors.Selected(fixture) == slot
                    ? Localize("本届已锁定此合同。", "This contract is locked in for this cup.")
                    : Localize("本届已锁定，未选用此合同。", "This cup is locked. This contract was not selected.");
            else if (fixture != null && !signForCup && !signed)
                comparisonHint.text = Localize("本届已锁定，新合同只能用于后续杯赛。", "This cup is locked. A new contract applies to future cups only.");
            else if (tier >= 0 && chosen.Prizes[tier] == 0)
                comparisonHint.text = Localize("本届选用该合同将消耗 1 次，即使夺冠也没有赞助奖金。", "Using this contract costs one use and pays no bonus for this cup, even if you win.");
            else if (signed && active.Remaining == 1)
                comparisonHint.text = Localize("仅剩 1 次。结算后合同用完，其他已选用此合同的杯赛将转为无赞助。",
                    "One use left. Once spent, other cups using this contract will lose their sponsor.");
        }

        private void Confirm(bool keepSelection)
        {
            if (selectedId == 0 || !comparison.gameObject.activeInHierarchy ||
                (keepSelection && !signOnly.gameObject.activeInHierarchy))
                return;
            var sponsors = league.CupSponsors;
            bool applied;
            if (reviewing)
                applied = signForCup && sponsors.Active(comparingSlot).Offer?.Id == selectedId &&
                    (sponsors.Selected(fixture) == comparingSlot) == removeSelection &&
                    sponsors.TrySelect(fixture, removeSelection ? -1 : comparingSlot);
            else if (keepSelection)
                applied = sponsors.TrySignKeepingSelection(fixture, comparingSlot, selectedId, day);
            else
                applied = signForCup
                    ? sponsors.TrySignForCup(fixture, comparingSlot, selectedId, day)
                    : sponsors.TrySign(comparingSlot, selectedId, day);
            Refresh();
            if (applied)
                changed();
            else
            {
                showSponsorStatus = true;
                score.text = reviewing ? Localize("本届选择已变化，请重新查看。", "Cup selection changed. Review it again.")
                    : Localize("报价已失效，请重新选择。", "Offer unavailable. Choose again.");
                RefreshCupHeader();
            }
        }

        private void Choose(int slot)
        {
            var sponsors = league.CupSponsors;
            if (!sponsors.TrySelect(fixture, sponsors.Selected(fixture) == slot ? -1 : slot))
                return;
            Refresh();
            changed();
        }

        internal static Button AddButton(string name, Transform parent, Font font, string caption, Vector2 min,
            Vector2 max, UnityAction click)
        {
            var target = Rect(name, parent, min, max);
            var image = target.gameObject.AddComponent<Image>();
            image.color = new Color(0.21f, 0.32f, 0.44f);
            var button = target.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            button.onClick.AddListener(click);
            Label("Label", target, font, caption, 18, Vector2.zero, Vector2.one);
            return button;
        }
    }
}
