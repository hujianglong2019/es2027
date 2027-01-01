using System;
using UnityEngine;
using UnityEngine.UI;
using Layout = ESportsClub.Club.LegacyOpeningSocialPanel;
using Listing = ESportsClub.Club.LegacyOpeningContractMarket.Listing;
using static ESportsClub.Club.LegacyTitleGameSettings;

namespace ESportsClub.Club
{
    internal sealed partial class LegacyOpeningContractMarketView
    {
        private RectTransform quoteSide, quoteTerms;
        private Text quoteTitle;
        private Action restoreQuoteControls;

        private RectTransform marketContext, contextTarget;
        private Text contextTitle, contextStatus;
        private Transform contextAbility, contextPotential;

        private void BuildMarketContext()
        {
            var filter = originalMarket.Find("Filter");
            marketContext = Rect("Transfer Search Context", filter, 0, 0, 1, 1);
            var investigate = Resources.Load<GameObject>("UI/Club/observer_search").transform.Find("Investigate");
            var task = Resources.Load<GameObject>("UI/Club/analyst_tasks").transform.Find("Investigate/Item/Task1/Task");
            contextTarget = (RectTransform)UnityEngine.Object.Instantiate(investigate.Find("TargetPlayer"), marketContext, false);
            Layout.Place(contextTarget, 23, 62, 304, 128);
            foreach (var graphic in contextTarget.GetComponentsInChildren<Graphic>(true))
                graphic.raycastTarget = false;
            LegacyOpeningCareerMenu.Bind(contextTarget, "Button", "Inspect Transfer Target", () =>
            {
                if (scoutedListing != null) OpenCandidate(scoutedListing.Player, scoutedListing);
            });
            contextTitle = UnityEngine.Object.Instantiate(investigate.Find("Text (3)").GetComponent<Text>(), marketContext, false);
            contextTitle.name = "Contract Market Heading";
            Layout.Place(contextTitle.transform, 22, 7, 1011, 38);
            contextTitle.alignment = TextAnchor.MiddleLeft;
            contextTitle.raycastTarget = false;
            contextStatus = Label("Transfer Search Status", marketContext, "", 21, .34f, .07f, .974f, .79f);
            Transform Gauge(string name, float top)
            {
                var track = UnityEngine.Object.Instantiate(task, marketContext, false);
                track.name = name;
                Layout.Place(track, 358, top, 440, 54);
                foreach (var child in new[] { "Nation", "btncancel" })
                    track.Find(child).gameObject.SetActive(false);
                foreach (var graphic in track.GetComponentsInChildren<Graphic>(true))
                    graphic.raycastTarget = false;
                Layout.Place(track.Find("ProgressBg"), 0, 7, 657, 39);
                Layout.Place(track.Find("Name"), 15, 7, 459, 39);
                Layout.Place(track.Find("Left"), 482, 7, 160, 39);
                track.Find("Name").GetComponent<Text>().alignment = TextAnchor.MiddleLeft;
                track.Find("Left").GetComponent<Text>().alignment = TextAnchor.MiddleRight;
                track.gameObject.SetActive(true);
                return track;
            }
            contextAbility = Gauge("Transfer Ability Knowledge", 68);
            contextPotential = Gauge("Transfer Potential Knowledge", 129);
            foreach (var label in marketContext.GetComponentsInChildren<Text>(true))
            {
                label.font = font;
                label.supportRichText = false;
                SizeText(label);
            }
        }

        // A report or a teammate request has its own scope, independent of the saved search.
        private void DrawMarketContext()
        {
            bool report = scoutedListing != null;
            bool focused = report || squadRequester != null;
            var filter = originalMarket.Find("Filter");
            filter.Find("condition").gameObject.SetActive(!focused);
            filter.Find("Scroll View").gameObject.SetActive(!focused);
            foreach (var toggle in new[] { listedMembers, allMembers, favouriteMembers })
                toggle.transform.parent.gameObject.SetActive(!focused);
            if (marketContext != null) marketContext.gameObject.SetActive(focused);
            if (!focused)
            {
                DrawRules();
                return;
            }
            if (marketContext == null) BuildMarketContext();
            var player = report ? scoutedListing.Player : squadRequester;
            var draft = league.ContractMarket.PlayerAfterAgingOn(player, date).Draft;
            var knowledge = report ? league.Scouting.GetSpectatorReport(player.Id, date) : new LegacyOpeningScouting.Report(1, 1, 0, 0);
            LegacyOpeningScoutSearchView.TargetDetails(contextTarget, league, date, draft, knowledge);
            string name = draft.PlayerIdentity.Nickname;
            contextTarget.Find("Name").GetComponent<Text>().text = name;
            contextTarget.Find("Inspect Transfer Target").gameObject.SetActive(report);
            contextStatus.gameObject.SetActive(!report);
            contextAbility.gameObject.SetActive(report);
            contextPotential.gameObject.SetActive(report);
            if (report)
            {
                string status = knowledge.FullKnowledge ? Localize("已完全了解", "Fully scouted") :
                    LegacyOpeningScoutingView.InvestigationStatus(knowledge.Remaining, knowledge.Completed, league.Scouting.Duration);
                contextTitle.text = Localize("球探报告", "Scouting report") + "  ·  " + scoutedListing.Seller.Name + "  ·  " + status;
                void Knowledge(Transform track, string title, float value)
                {
                    track.Find("Name").GetComponent<Text>().text = title;
                    track.Find("Left").GetComponent<Text>().text = LegacyOpeningScoutingView.Percent(value);
                    LegacyOpeningScoutSearchView.TaskProgress(track, value);
                }
                Knowledge(contextAbility, Localize("当前能力了解", "Ability known"), knowledge.Current);
                Knowledge(contextPotential, Localize("潜力了解", "Potential known"), knowledge.Potential);
                return;
            }
            var target = league.ContractMarket.TeammateProgress(squadClaim);
            string role = PositionLabel(target.Role);
            contextTitle.text = Localize($"阵容补强 · {name} 的要求", $"Squad request · {name}");
            contextStatus.text = Localize($"主位置 {role} · 至少 {target.Stars} 星 · 已有 {target.Have}/{target.Required} 人",
                $"Primary role: {role} · Min. stars: {target.Stars} · Players: {target.Have}/{target.Required}") +
                "\n" + Localize("星级待核的选手需考察后才能确认是否达标。", "Scout players with unconfirmed ratings to check eligibility.");
            if (squadRenewalFee is long fee)
                contextStatus.text += "\n" + Localize("续约签字费 ", "Renewal signing fee ") + Money(fee);
        }

        private void BuildQuoteSide()
        {
            // Use the same UICenterSide and UIContractTransfer sections as the full review.
            quoteSide = (RectTransform)LegacyOpeningCareerMenu.Instantiate("UI/Club/player_side",
                panel, "Transfer Quote Side", font).transform;
            quoteSide.anchoredPosition += new Vector2(76, 8);
            quoteTitle = quoteSide.Find("Title/Text").GetComponent<Text>();
            var back = backLabel.GetComponentInParent<Button>(true);
            LegacyOpeningCareerMenu.Bind(quoteSide, "Btn_Close", "Dismiss Transfer Quote", () => back.onClick.Invoke());
            var original = Resources.Load<GameObject>("UI/Club/contract_transfer").transform;
            RectTransform Copy(string path, float x, float y, float width, float height)
            {
                var node = (RectTransform)UnityEngine.Object.Instantiate(original.Find(path), quoteSide, false);
                node.name = original.Find(path).name;
                Layout.Place(node, x, y, width, height);
                foreach (var text in node.GetComponentsInChildren<Text>(true))
                    text.font = font;
                return node;
            }
            Copy("Member", 16, 66, 438, 94);
            quoteTerms = Copy("Contract", 16, 171, 438, 285);
            Copy("Member/Bg", 16, 467, 438, 83);
            Copy("Member/Bg", 16, 557, 438, 82);
            // The table stripes in the original 351-wide block are left-anchored.
            var stripes = (RectTransform)quoteTerms.Find("Bg/bg");
            stripes.anchoredPosition = new Vector2(quoteTerms.rect.width / 2, stripes.anchoredPosition.y);
            LegacyOpeningFreeMarketView.FitLabels(quoteSide);
        }

        // The same actions also serve renewals. Restore their layout before changing contexts.
        private void CloseQuoteSide()
        {
            if (quoteSide == null) return;
            restoreQuoteControls?.Invoke();
            restoreQuoteControls = null;
            quoteSide.gameObject.SetActive(false);
        }

        private void ShowQuoteSide()
        {
            if (quoteSide == null) BuildQuoteSide();
            quoteSide.gameObject.SetActive(true);
            quoteSide.SetAsLastSibling();
            quoteTerms.gameObject.SetActive(true);
            bool signed = purchasedPlayer != null;
            quoteTitle.text = signed ? Localize("转会回单", "Transfer receipt") :
                listing.Direct ? Localize("未挂牌报价", "Direct offer") : Localize("挂牌报价", "Transfer quote");
            if (!signed)
                FillTransferTerms(quoteSide, listing, league.ContractMarket.FeeFor(listing, date).Cash);
            // Keep the terms and face from the accepted offer on the receipt, even for the last result.
            void Place(Component control, float x, float y, float width, float height)
            {
                var rect = (RectTransform)control.transform;
                var parent = rect.parent;
                var min = rect.anchorMin;
                var max = rect.anchorMax;
                var pivot = rect.pivot;
                var bottom = rect.offsetMin;
                var top = rect.offsetMax;
                restoreQuoteControls += () =>
                {
                    rect.SetParent(parent, false);
                    rect.anchorMin = min;
                    rect.anchorMax = max;
                    rect.pivot = pivot;
                    rect.offsetMin = bottom;
                    rect.offsetMax = top;
                };
                rect.SetParent(quoteSide, false);
                Layout.Place(rect, x, y, width, height);
            }
            Place(details, 274, 67, 173, 91);
            Place(reportDetails, 25, 469, 418, 79);
            Place(costs, 25, signed ? 468 : 559, 418, signed ? 81 : 78);
            Place(feedback, 25, signed ? 556 : 641, 418, signed ? 147 : 64);
            Place(compareListed, 16, 712, 213, 40);
            Place(scoutPlayer, 241, 712, 213, 40);
            Place(planPurchase, 16, 764, 213, 40);
            Place(reviewPurchase, 241, 764, 213, 40);
            Place(startPurchase, 16, 730, 438, 45);
            Place(backLabel.transform.parent, 16, 816, signed ? 438 : 213, 40);
            Place(confirm, 241, 816, 213, 40);
            Place(swaps, 16, 171, 438, 360);
        }

        private void FillTransferTerms(Transform form, Listing quote, long cash)
        {
            var market = league.ContractMarket;
            var terms = quote.Contract;
            Text Field(string path) => form.Find(path).GetComponent<Text>();
            void Term(string key, string title, string value)
            {
                Field("Contract/Bg/" + key + "Label").text = title;
                Field("Contract/" + key).text = value;
            }
            Field("Contract/Bg/Title").text = quote.Direct ? Localize("未挂牌 · 原合同与费用", "Unlisted · Contract and fees")
                : Localize("原合同与本次费用", "Contract and fees");
            Term("StartDate", Localize("合同开始", "Start date"), FormatDate(terms.StartDate));
            Term("EndDate", Localize("合同到期", "End date"), FormatDate(terms.EndDate));
            Term("Salary", Localize("月薪", "Monthly salary"), Money(terms.MonthlySalary));
            // Terms has no historical signing fee. A transfer charges only cash and cup points.
            Term("SignFee", Localize("本次签字费", "Signing fee now"), Money(0));
            Term("TransferFee", Localize("本次转会费", "Transfer fee now"), Money(cash));
            Term("Penalty", Localize("违约金", "Release fee"), Money(terms.Penalty));
            Term("MatchBonus", Localize("胜场奖金", "Win bonus"), Money(terms.MatchBonus));
            Term("SeasonBonus", Localize("联赛冠军奖", "League title bonus"), Money(terms.SeasonBonus));

            var identity = member.Draft.PlayerIdentity;
            var head = form.Find("Member/Head");
            head.GetComponent<LegacyRosterFaceView>().Show(identity.Figure, identity.CustomFigure ?? "");
            Field("Member/Head/name").text = identity.Nickname;
            Field("Member/Head/Position").text = PositionLabel(member.Draft.Positions[0]);
            var stars = head.Find("overall").GetComponent<LegacyRosterStars>();
            stars.gameObject.SetActive(league.Scouting.GetSpectatorReport(member.Id, date).FullKnowledge);
            if (stars.gameObject.activeSelf)
            {
                var draft = market.PlayerAfterAgingOn(member, date).Draft;
                stars.Show(draft.GetPotentialRating(league.RatingMagnification), draft.GetOverallRating(league.RatingMagnification));
            }
        }
    }
}
