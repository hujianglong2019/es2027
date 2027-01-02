using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using Candidate = ESportsClub.Club.LegacyOpeningRecruitment.Candidate;
using Choice = ESportsClub.Club.LegacyOpeningRecruitment.Choice;
using Object = UnityEngine.Object;
using Member = ESportsClub.Club.LegacyOpeningLeague.LeagueMember;
using Offer = ESportsClub.Club.LegacyOpeningRecruitment.Offer;
using static ESportsClub.Club.LegacyTitleGameSettings;

namespace ESportsClub.Club
{
    // Both markets use UIContractPlayer. Price, eligibility, refusal history
    // and settlement remain owned by the corresponding market.
    internal sealed class LegacyOpeningPlayerContractSheet
    {
        private readonly DateTime date;
        private readonly LegacyOpeningLeague league;
        private readonly Font font;
        private readonly Member member;
        private readonly Candidate candidate;
        private readonly LegacyStarterRoster.Starter draft;
        internal readonly RectTransform Root;
        internal RectTransform Form => (RectTransform)playerForm;
        internal bool CanSend => sendTerms.IsInteractable();
        private Transform playerForm;
        private Button sendTerms, confirmTerms;
        private Text offerMessage, roleHeading;
        private readonly Dropdown[] playerTerms = new Dropdown[7];
        private readonly Text[] opinions = new Text[7];
        private LegacyOpeningTrainingHint salaryHint;
        private RectTransform salaryPopup;

        internal static Text ContractText(Transform parent, string path, string value = "")
        {
            var text = parent.Find(path).GetComponent<Text>();
            text.supportRichText = false;
            text.raycastTarget = false;
            text.resizeTextMaxSize = Math.Max(15, text.fontSize);
            text.resizeTextMinSize = 12;
            text.resizeTextForBestFit = true;
            text.text = value;
            return text;
        }

        internal LegacyOpeningPlayerContractSheet(RectTransform root, Font font, LegacyOpeningLeague league, DateTime date,
            Candidate candidate, Member member, Choice initial, string value, string current,
            Action<int, int> edit, Action submit, Action confirm, Action cancel,
            LegacyOpeningContracts.Terms? signed = null)
        {
            if ((member == null) == (candidate == null))
                throw new ArgumentException("Select exactly one free agent or squad member.");
            this.font = font;
            this.league = league;
            this.date = date;
            this.candidate = candidate;
            this.member = member;
            draft = member == null ? candidate.Player : member.Draft;
            Root = new GameObject("Original Player Contract", typeof(RectTransform)).GetComponent<RectTransform>();
            Root.SetParent(root, false);
            Root.gameObject.layer = root.gameObject.layer;
            Root.sizeDelta = new Vector2(1920, 1080);
            var size = root.rect.size;
            Root.localScale = Vector3.one * (size.x > 0 && size.y > 0
                ? Mathf.Min(size.x / 1920, size.y / 1080) : 1);

            Transform Panel(string path, string name) =>
                LegacyOpeningCareerMenu.Instantiate("UI/Club/" + path, Root, name, font).transform;
            var center = (RectTransform)Panel("business_publicity_shell", "Contract Center");
            center.anchoredPosition = new Vector2(-76, -8);
            center.sizeDelta = new Vector2(1095, 875);
            center.Find("Time").gameObject.SetActive(false);
            center.Find("TabsBg").gameObject.SetActive(false);
            ContractText(center, "Title/Text", member == null ? Localize("协商合同", "Negotiate contract") :
                Localize("续约谈判", "Contract renewal"));
            LegacyOpeningCareerMenu.Bind(center, "Btn_Close", "Dismiss Player Contract", cancel.Invoke);

            playerForm = Panel("player_contract", "Player Terms");
            LegacyOpeningContractPortrait.Show(playerForm.Find("Player/head"), draft.PlayerIdentity);
            ContractText(playerForm, "Player/head/name", draft.PlayerIdentity.Nickname);
            offerMessage = ContractText(playerForm, "Player/attitude/communicate/msg");
            roleHeading = ContractText(playerForm, "Player/chance/Text");
            var badge = playerForm.Find("Player/contract/clubicon");
            badge.gameObject.SetActive(member != null);
            if (member != null)
            {
                var team = league.PlayerClub;
                LegacyClubBadgeView.BindOriginal(badge).ShowFigure(team.BadgeFigure, league.IdentityEditConfig.Colors);
                ContractText(badge, "clubName", team.Name);
            }
            ContractText(playerForm, "Player/contract/value", value);
            ContractText(playerForm, "Player/contract/salaryUnitl", current);
            ContractText(playerForm, "Fee/Text", Localize("签字费", "Signing fee"));
            ContractText(playerForm, "Fee/Text (2)", Localize("共计", "Total"));
            ContractText(playerForm, "BtnCancel/Text", Localize("取消", "Cancel"));
            LegacyOpeningCareerMenu.Bind(playerForm, "BtnCancel", "Cancel Player Contract", cancel.Invoke);
            sendTerms = LegacyOpeningCareerMenu.Bind(playerForm, "BtnOffer",
                signed.HasValue ? "Manage Signed Contract" : "Send Player Terms", submit.Invoke);
            var layout = playerForm.Find("Scroll View").GetComponent<ScrollRect>();
            layout.horizontal = false;
            layout.vertical = true;
            layout.verticalNormalizedPosition = 1;
            var heading = ContractText(layout.transform, "salaryterm", Localize("合同条款", "Contract terms"));
            var info = (RectTransform)playerForm.Find("i");
            info.gameObject.SetActive(!signed.HasValue);
            if (!signed.HasValue)
            {
                // Keep the original CONTRACT_TERMS_DESC icon with the heading as claims expand and collapse.
                info.SetParent(heading.transform, false);
                info.anchorMin = info.anchorMax = new Vector2(0, .5f);
                info.anchoredPosition = Vector2.right * (heading.preferredWidth + 22);
                var popup = LegacyOpeningTrainingHint.Create(Root, font, "Player Contract Hint");
                info.gameObject.AddComponent<LegacyOpeningTrainingHint>().BindText(popup, Localize(
                    "选手看重的条件各不相同。满意的条款可以弥补其他条款的不足。报价被拒后，展开条款列表可查看选手对之前报价的反馈。",
                    "Players weigh the whole offer. A term they like can make up for one they dislike. After a refusal, open each list to see their reactions to past offers."), null);
            }
            ContractText(layout.content, "Text", Localize("附加条款", "Bonus clauses"));
            AddPlayerRequirements(layout);
            SetupPlayerTerms(layout.content, initial, edit, signed);
            SetupPlayerResult(confirm);
            if (signed.HasValue)
            {
                confirmTerms.interactable = false;
                playerForm.Find("Player/chance/Position").gameObject.SetActive(false);
                playerForm.Find("Player/attitude/Image").gameObject.SetActive(false);
                playerForm.Find("Fee").gameObject.SetActive(false);
                roleHeading.text = Localize("已签约", "Signed");
                ContractText(playerForm, "Cancel Player Contract/Text", Localize("返回", "Back"));
                ContractText(sendTerms.transform, "Text", Localize("合同管理", "Manage contracts"));
            }
        }

        private Offer Quote(Choice choice) => member == null
            ? league.Recruitment.Quote(candidate, date, choice)
            : league.ContractMarket.QuoteRenewal(member, date, choice, choice.Starter);

        internal void Close()
        {
            // Destroy runs at the end of the frame. A queued click must not reach the next offer.
            sendTerms.interactable = confirmTerms.interactable = false;
            sendTerms.onClick.RemoveAllListeners();
            confirmTerms.onClick.RemoveAllListeners();
            LegacyOpeningCareerMenu.ReleaseInstance(Root.gameObject);
        }

        private void AddPlayerRequirements(ScrollRect layout)
        {
            var panel = playerForm.Find("PlayerRequire");
            var mask = panel.Find("Mask");
            // The original three-column grid rewrites positions at the end of the frame.
            // Use two fixed columns so longer translations have room to wrap.
            mask.GetComponent<GridLayoutGroup>().enabled = false;
            var ids = (member == null ? draft.Growth.TeamClaims.AsEnumerable() : member.TeamClaims).Distinct().ToArray();
            ContractText(panel, "title/Text", Localize("谈判要求", "Requirements"));
            var market = league.ContractMarket;
            var template = panel.Find("Item");
            const int columns = 2;
            int rows = (ids.Length + columns - 1) / columns;
            for (int i = 0; i < ids.Length; i++)
            {
                int id = ids[i];
                var item = (RectTransform)Object.Instantiate(template, mask, false);
                item.name = "Player Claim " + id;
                item.anchoredPosition = new Vector2(25 + i % columns * 510, -9 - i / columns * 56);
                item.sizeDelta = new Vector2(496, 52);
                item.Find("icon").GetComponent<Image>().sprite = LegacyPlayerOfferReactions.Face(
                    (member == null ? market.PlayerClaimMet(draft, id, date) : market.ClaimAchieved(member, id, date)) ? 1 : -1);
                var label = ContractText(item, "item1", market.PlayerRequirement(draft, id));
                label.rectTransform.sizeDelta = new Vector2(454, 50);
                label.resizeTextMinSize = 15;
                item.gameObject.SetActive(true);
            }
            if (ids.Length == 0)
                LegacyOpeningScheduleView.Label("No Player Claims", mask, font,
                    Localize("没有额外要求", "No additional requirements"), 18,
                    new Vector2(.03f, .1f), new Vector2(.95f, .92f), TextAnchor.MiddleLeft);
            var list = (RectTransform)layout.transform;
            var origin = list.anchoredPosition;
            var size = list.sizeDelta;
            // Leave room for two-line translations without overlaying the next requirement.
            int extra = Mathf.Max(0, rows * 56 + 12 - 85);
            ((RectTransform)mask).sizeDelta += Vector2.up * extra;
            list.anchoredPosition -= Vector2.up * extra;
            list.sizeDelta -= Vector2.up * extra;
            var arrow = panel.Find("title/Button/Image");
            LegacyOpeningCareerMenu.Bind(panel, "title/Button", "Toggle Player Claims", () =>
            {
                bool open = !mask.gameObject.activeSelf;
                mask.gameObject.SetActive(open);
                arrow.localEulerAngles = Vector3.forward * (open ? 0 : 180);
                list.anchoredPosition = origin + Vector2.up * (open ? -extra : 85);
                list.sizeDelta = size + Vector2.up * (open ? -extra : 85);
            });
        }

        internal void ShowAgreement(string title, string notice)
        {
            ContractText(Root, "Contract Center/Title/Text", title);
            offerMessage.text = notice;
        }

        private void SetupPlayerTerms(Transform list, Choice initial, Action<int, int> edit,
            LegacyOpeningContracts.Terms? signed)
        {
            var labels = English
                ? new[] { "Squad role", "Monthly salary", "Contract length", "Release clause", "Signing fee", "Win bonus", "League title bonus" }
                : new[] { "队内定位", "月薪", "合同时长", "违约金", "签字费", "单场胜利奖金", "联赛冠军奖" };
            // A saved contract has exact terms but no original signing fee. Never quote it at today's rates.
            if (signed.HasValue)
                labels[4] = Localize("生效日", "Start date");
            for (int i = 0; i < labels.Length; i++)
            {
                int clause = i;
                var row = list.Find(i == 0 ? "Item1" : "Item1 (" + i + ")");
                // The two siblings in the original row are both named "item".
                ContractText(row.GetChild(0), "Text", labels[i]);
                opinions[i] = ContractText(row.GetChild(1), "Text");
                var menu = playerTerms[i] = row.GetComponentInChildren<Dropdown>(true);
                menu.name = "Player Clause " + i;
                menu.captionText.supportRichText = menu.itemText.supportRichText = false;
                menu.captionText.resizeTextForBestFit = menu.itemText.resizeTextForBestFit = true;
                menu.captionText.resizeTextMinSize = menu.itemText.resizeTextMinSize = 12;
                menu.captionText.resizeTextMaxSize = menu.itemText.resizeTextMaxSize = 19;
                menu.ClearOptions();
                if (signed is { } agreement)
                {
                    string value = i switch
                    {
                        0 => agreement.IsStarting ? Localize("首发", "Starter") : Localize("替补", "Bench"),
                        1 => FormatMoney(agreement.MonthlySalary),
                        2 => FormatContractSeasons(agreement.Seasons),
                        3 => FormatMoney(agreement.Penalty),
                        4 => FormatDate(agreement.StartDate),
                        5 => FormatMoney(agreement.MatchBonus),
                        _ => FormatMoney(agreement.SeasonBonus)
                    };
                    menu.AddOptions(new List<string> { value });
                    menu.interactable = false;
                    menu.transform.Find("Image (1)").gameObject.SetActive(false);
                    opinions[i].text = i == 0 ? Localize("合同约定", "Agreed role") : "";
                    continue;
                }
                // UIContractPlayerNew.ShowSmilePosition uses the form's hidden Image for tried options.
                // Bind it to the item so the face follows the option when the menu scrolls.
                var icon = Object.Instantiate(playerForm.Find("Image").GetComponent<Image>(), menu.itemText.transform.parent, false);
                icon.name = "Player Option Reaction";
                icon.sprite = null;
                icon.raycastTarget = false;
                icon.preserveAspect = true;
                icon.rectTransform.anchorMin = icon.rectTransform.anchorMax = new Vector2(1, .5f);
                icon.rectTransform.anchoredPosition = Vector2.left * 22;
                icon.gameObject.SetActive(true);
                menu.itemImage = icon;
                menu.itemText.rectTransform.offsetMax = new Vector2(-41, 0);
                if (i == 1 && league.Publicity.PlayerSalary(date) != 1f)
                {
                    // Keep the reaction icon clear of the longer salary label, including after a refusal.
                    menu.captionText.rectTransform.offsetMax -= Vector2.right * 34;
                    salaryPopup = LegacyOpeningTrainingHint.Create(Root, font, "Player Salary Hint");
                    salaryHint = menu.gameObject.AddComponent<LegacyOpeningTrainingHint>();
                }
                menu.AddOptions(ClauseOptions(i, initial));
                menu.SetValueWithoutNotify(initial.Option(i));
                menu.onValueChanged.AddListener(value =>
                {
                    if (Root.gameObject.activeInHierarchy && menu.interactable)
                        edit(clause, value);
                });
            }
        }

        // UIContractPlayerNew.Salary shows the change from this wage tier, not the player's baseline.
        private string SalaryChange(Offer offer, int wage)
        {
            long before = Convert.ToInt64(league.Recruitment.Rules.Choices[0][wage] * offer.BaseSalary);
            return FormatMoney(offer.Terms.MonthlySalary - before, true);
        }

        internal static IEnumerable<Offer> ClauseOffers(LegacyOpeningLeague league, int clause, Choice initial,
            Func<Choice, Offer> quote)
        {
            var values = Enumerable.Range(1, 6).Select(initial.Option).ToArray();
            for (int i = 0; i < league.Recruitment.Rules.Choices[clause - 1].Length; i++)
            {
                values[clause - 1] = i;
                var choice = new Choice(values[0], values[1], values[2], values[3], values[4],
                    initial.Starter, values[5]);
                yield return quote(choice);
            }
        }

        private List<string> ClauseOptions(int clause, Choice initial)
        {
            if (clause == 0)
                return new List<string> { Localize("首发", "Starter"), Localize("替补", "Bench") };
            var items = new List<string>();
            foreach (var offer in ClauseOffers(league, clause, initial, Quote))
            {
                int i = items.Count;
                items.Add(clause switch
                {
                    1 => FormatMoney(offer.Terms.MonthlySalary) +
                        (salaryHint ? " (" + SalaryChange(offer, i) + ")" : ""),
                    2 => FormatContractSeasons(offer.Terms.Seasons),
                    3 => FormatMoney(offer.Terms.Penalty),
                    4 => FormatMoney(offer.SigningFee),
                    5 => Bonus(offer.Terms.MatchBonus),
                    _ => Bonus(offer.Terms.SeasonBonus)
                });
            }
            return items;
            string Bonus(long value) => value == 0 ? Localize("无", "None") : FormatMoney(value);
        }

        internal void Refresh(Choice choice, bool negotiated, bool editable, string message, string action, bool canSend,
            bool paymentCancelled = false)
        {
            int remaining = member == null ? league.Recruitment.OffersLeft(candidate, date) :
                league.ContractMarket.PatienceRemaining(member, date);
            var quote = Quote(choice);
            if (salaryHint)
                salaryHint.BindText(salaryPopup, Localize("选手好感度影响", "Player approval effect") +
                    " (" + SalaryChange(quote, choice.Wage) + ")", null, preferAbove: true);
            // UIContractPlayerNew.SelectValue reveals each selected option after a cancelled payment.
            void ShowOption(int clause, int option, int reaction) =>
                playerTerms[clause].options[option].image = LegacyPlayerOfferReactions.Face(reaction);
            var reactions = paymentCancelled ? league.Recruitment.Rules.KnownReactions(draft, choice, new[] { choice }, ShowOption) :
                member == null ? league.Recruitment.KnownReactions(candidate, date, choice, ShowOption) :
                league.ContractMarket.KnownReactions(member, date, choice, ShowOption);
            for (int i = 0; i < playerTerms.Length; i++)
            {
                playerTerms[i].SetValueWithoutNotify(choice.Option(i));
                playerTerms[i].interactable = editable && remaining > 0 && !negotiated;
                var face = playerTerms[i].transform.Find("Image (1)").GetComponent<Image>();
                face.gameObject.SetActive(reactions[i].HasValue);
                face.raycastTarget = false;
                face.sprite = playerTerms[i].options[choice.Option(i)].image;
                opinions[i].text = reactions[i] switch
                {
                    1 => Localize("满意", "Pleased"),
                    -1 => Localize("不满意", "Unhappy"),
                    0 => Localize("不在意", "Indifferent"),
                    _ => Localize("未表态", "No feedback yet")
                };
            }
            int patience = member == null ? draft.Growth.Patience : league.ContractMarket.InitialPatience(member, date);
            roleHeading.text = Localize($"协商耐心 {remaining}/{patience}", $"Patience {remaining}/{patience}");
            var chances = (RectTransform)playerForm.Find("Player/chance/Position");
            chances.anchoredPosition = Vector2.right * (patience >= 3 ? 0 : patience == 2 ? 23 : 50);
            for (int i = 1; i <= 3; i++)
            {
                var mark = playerForm.Find("Player/chance/Position/chance" + i);
                mark.gameObject.SetActive(i <= patience);
                mark.Find("x").GetComponent<Image>().color = i <= patience - remaining
                    ? new Color32(216, 0, 0, 255) : new Color32(35, 38, 47, 255);
            }
            playerForm.Find("Player/attitude/Image").GetComponent<Image>().sprite =
                LegacyPlayerOfferReactions.Face(negotiated ? 1 : paymentCancelled || remaining < patience ? -1 : 0);
            offerMessage.text = !string.IsNullOrEmpty(message) ? message :
                Localize("请在报价前仔细考虑，我的耐心有限。", "Think it over before you make an offer. My patience is limited.");
            ContractText(playerForm, "Fee/SignFee", FormatMoney(quote.SigningFee));
            ContractText(playerForm, "Fee/TotalFee", FormatMoney(quote.SigningFee));
            ContractText(sendTerms.transform, "Text", negotiated ? ConfirmLabel : action);
            if (paymentCancelled)
                ContractText(playerForm, "Cancel Player Contract/Text", Localize("关闭", "Close"));
            sendTerms.interactable = canSend;
        }

        private string ConfirmLabel => member == null ? Localize("确认签约", "Sign player") : Localize("确认续约", "Renew");

        private void SetupPlayerResult(Action confirm)
        {
            var result = playerForm.Find("ResultPanel");
            result.gameObject.SetActive(false);
            result.SetAsLastSibling();
            var agree = result.Find("AgreePanel");
            var refuse = result.Find("RefusePanel");
            ContractText(agree, "Button/Text", ConfirmLabel);
            ContractText(refuse, "Button/Text", Localize("知道了", "OK"));
            confirmTerms = LegacyOpeningCareerMenu.Bind(agree, "Button", "Confirm Player Terms", confirm.Invoke);
            LegacyOpeningCareerMenu.Bind(refuse, "Button", "Review Player Refusal", () => result.gameObject.SetActive(false));
        }

        // UIContractPlayerNew.Transfer uses the same two-line expense for free signings and renewals.
        internal static GameObject CreatePayment(Transform root, Font font, string kind, Action<bool> decide)
        {
            var expense = LegacyOpeningCareerMenu.Instantiate("UI/Club/health_treatment_expense", root, kind + " Expense", font);
            var pane = expense.transform.Find("Panel");
            LegacyOpeningCareerMenu.Bind(pane, "btnCancel", $"Cancel {kind} Payment", () => decide(false));
            LegacyOpeningCareerMenu.Bind(pane, "btnConfirm", $"Confirm {kind} Payment", () => decide(true));
            var content = pane.Find("detailMultiple/Scroll View/Viewport/Content");
            var fee = (RectTransform)content.Find("detailDouble");
            var transfer = UnityEngine.Object.Instantiate(fee, content, false);
            transfer.name = kind + " Transfer Fee";
            transfer.anchorMin = transfer.anchorMax = transfer.pivot = Vector2.up;
            transfer.anchoredPosition = Vector2.down * fee.rect.height;
            var warning = LegacyOpeningScheduleView.Label(kind + " Cancellation Warning", content, font, "", 18,
                Vector2.up, Vector2.up, TextAnchor.MiddleLeft);
            warning.rectTransform.offsetMin = new Vector2(10, -150);
            warning.rectTransform.offsetMax = new Vector2(fee.rect.width - 10, -2 * fee.rect.height);
            warning.color = new Color32(255, 193, 113, 255);
            foreach (var text in pane.GetComponentsInChildren<Text>(true))
            {
                text.supportRichText = false;
                LegacyOpeningExpenseDialog.FitLine(text, 12, text.fontSize);
            }
            return expense;
        }

        internal static Transform PreparePayment(GameObject expense, string kind, string title, string confirm,
            string warning, long signingFee, long balance)
        {
            var pane = expense.transform.Find("Panel");
            var list = pane.Find("detailMultiple/Scroll View").GetComponent<ScrollRect>();
            var row = list.content.Find("detailDouble");
            pane.Find("title").GetComponent<Text>().text = title;
            row.Find("name").GetComponent<Text>().text = Localize("签字费", "Signing fee");
            row.Find("cost").GetComponent<Text>().text = pane.Find("total/cost").GetComponent<Text>().text = FormatMoney(-signingFee);
            list.content.Find(kind + " Transfer Fee/name").GetComponent<Text>().text = Localize("转会费", "Transfer fee");
            list.content.Find(kind + " Transfer Fee/cost").GetComponent<Text>().text = FormatMoney(0);
            list.content.Find(kind + " Cancellation Warning").GetComponent<Text>().text = warning;
            pane.Find("current/finance").GetComponent<Text>().text = FormatMoney(balance);
            pane.Find($"Cancel {kind} Payment/Text").GetComponent<Text>().text = Localize("取消付款", "Cancel payment");
            pane.Find($"Confirm {kind} Payment/Text").GetComponent<Text>().text = confirm;
            list.StopMovement();
            list.content.anchoredPosition = Vector2.zero;
            return pane;
        }

        internal void ShowResult(bool negotiated, Choice choice)
        {
            var result = playerForm.Find("ResultPanel");
            result.Find("AgreePanel").gameObject.SetActive(negotiated);
            result.Find("RefusePanel").gameObject.SetActive(!negotiated);
            string nickname = draft.PlayerIdentity.Nickname;
            string message = negotiated
                ? Localize($"{nickname} 接受了报价。签字费 ", $"{nickname} accepted. Signing fee ") + FormatMoney(Quote(choice).SigningFee)
                : Localize("选手拒绝了报价，未扣费。", "Offer declined. No fee charged.");
            ContractText(result, negotiated ? "AgreePanel/AgreeText" : "RefusePanel/RefuseText", message);
            result.gameObject.SetActive(true);
        }

        internal static LegacyOpeningPlayerDetail OwnedProfile(RectTransform parent, LegacyOpeningLeague league, Member member,
            DateTime date, Action<Member> review, out Transform side, out ScrollRect scroll)
        {
            var profile = LegacyOpeningFpsTacticManagerView.CreateProfile(parent, out var window);
            window.name = "Player Contract Profile";
            window.SetActive(true);
            BindCaptions(window)();
            side = window.transform;
            ContractText(side, "Title/Text", member.Draft.PlayerIdentity.Nickname);
            side.Find("Btn_Close").SetAsLastSibling();
            if (review != null)
                profile.BindRenewal(review);
            profile.SetVisible(true);
            profile.SetClubAndLeague(league.PlayerClub, league.GetDomesticLeagueName(league.GetEnrolledLeagueId(date)),
                league.IdentityEditConfig.Colors);
            profile.Show(member, league, LegacyOpeningCoachView.TrainingPositionName, date);
            scroll = profile.GetComponentInParent<ScrollRect>(true);
            scroll.content.Find("contract/contractSelf/shineBg").gameObject.SetActive(false);
            if (!side.TryGetComponent<RectMask2D>(out _))
                side.gameObject.AddComponent<RectMask2D>();
            return profile;
        }

        internal static RectTransform PrepareProfile(Transform side, Font font, LegacyOpeningLeague league,
            DateTime date, LegacyStarterRoster.Starter draft, string role, string team, out ScrollRect scroll)
        {
            var identity = draft.PlayerIdentity;
            ContractText(side, "Title/Text", identity.Nickname);
            var sheet = (RectTransform)LegacyOpeningCareerMenu.Instantiate("UI/Club/player_information",
                side, "Free Agent Information", font).transform;
            sheet.anchorMin = sheet.anchorMax = new Vector2(.5f, .5f);
            sheet.anchoredPosition = Vector2.zero;
            scroll = sheet.Find("Scroll View").GetComponent<ScrollRect>();
            scroll.horizontal = false;
            scroll.vertical = true;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            var body = scroll.content;
            if (body.TryGetComponent(out LayoutGroup group)) group.enabled = false;
            if (body.TryGetComponent(out ContentSizeFitter fitter)) fitter.enabled = false;
            foreach (Transform child in body)
                child.gameObject.SetActive(false);

            var person = body.Find("person");
            LegacyOpeningContractPortrait.Show(person.Find("Image/Head"), identity);
            LegacyRosterPortraits.ShowNationFlag(person.Find("nation/img_nation").GetComponent<Image>(), identity.Nation);
            ContractText(person, "nation/img_nation/nationName", LegacyRegionLabels.Origin(
                league.IdentityEditConfig.DisplayNation(identity.Nation, identity.Nation), identity.Nation, identity.Region));
            LegacyOpeningPlayerDetail.FitIdentity(person.Find("nation/img_nation/nationName").GetComponent<Text>(), true);
            LegacyOpeningPlayerDetail.FitIdentity(ContractText(person, "name/name", identity.Name));
            ContractText(person, "age/age", (date.Year - identity.BirthDate.Year).ToString());
            ContractText(person, "age/birth", FormatDate(identity.BirthDate));
            ContractText(person, "fans/value", Localize($"{draft.Fans:N0} 粉丝", $"{draft.Fans:N0} fans"));
            LegacyOpeningPlayerDetail.FitIdentity(ContractText(person, "competition/Name", team));
            ContractText(person, "Position");
            LegacyOpeningRoleTags.Bind(person.Find("Position/Position"), draft.Positions,
                key => key == draft.Positions[0] ? role : league.GameType == LegacyOpeningConfig.Game.FPS
                    ? LegacyOpeningFpsPresentation.RoleLabel(key) : LegacyOpeningCoachView.TrainingPositionName(key), true);
            person.Find("start").gameObject.SetActive(false);
            person.Find("editBtn").gameObject.SetActive(false);
            LegacyOpeningPlayerDetail.ShowGameIcon(person, league);
            return body;
        }

        internal void BindProfile(Transform side)
        {
            LegacyOpeningCareerMenu.Bind(side, "Btn_Close", "Hide Contract Profile", () => side.gameObject.SetActive(false));
            var portrait = playerForm.Find("Player/head");
            var restore = portrait.GetComponent<Button>();
            restore.name = "Show Contract Profile";
            restore.onClick.AddListener(() => side.gameObject.SetActive(true));
        }
    }
}
