using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using Candidate = ESportsClub.Club.LegacyOpeningRecruitment.Candidate;
using Choice = ESportsClub.Club.LegacyOpeningRecruitment.Choice;
using Object = UnityEngine.Object;
using static ESportsClub.Club.LegacyTitleGameSettings;

namespace ESportsClub.Club
{
    internal sealed partial class LegacyOpeningFreeMarketView
    {
        private RectTransform contractSheet;
        private Transform playerForm;
        private Candidate offeredAgent;
        private Button sendTerms;
        private Text offerMessage, roleHeading;
        private readonly Dropdown[] playerTerms = new Dropdown[7];
        private readonly Text[] opinions = new Text[7];

        private static Text ContractText(Transform parent, string path, string value = "")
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

        private void OpenPlayerContract(Candidate candidate)
        {
            if (contractSheet != null || !CanBrowseAgents || !Available().Contains(candidate))
                return;
            ShowAgentTerms(candidate);
            // UIContractPlayerNew uses the first option for each untried clause.
            if (!negotiated && !league.Recruitment.LastRefusal(candidate, date).HasValue)
            {
                contractRole.SetValueWithoutNotify(0);
                Array.Clear(options, 0, options.Length);
                Refresh();
            }
            offeredAgent = candidate;
            // Keep the same transaction and lineup controls available when switching to placement.
            marketControls.interactable = false;
            marketControls.alpha = 0;
            marketControls.blocksRaycasts = false;
            contractSheet = Rect("Original Player Contract", root, .5f, .5f, .5f, .5f);
            contractSheet.sizeDelta = new Vector2(1920, 1080);
            var size = root.rect.size;
            contractSheet.localScale = Vector3.one * (size.x > 0 && size.y > 0
                ? Mathf.Min(size.x / 1920, size.y / 1080) : 1);

            Transform Panel(string path, string name) =>
                LegacyOpeningCareerMenu.Instantiate("UI/Club/" + path, contractSheet, name, font).transform;
            var center = (RectTransform)Panel("business_publicity_shell", "Contract Center");
            center.anchoredPosition = new Vector2(-76, -8);
            center.sizeDelta = new Vector2(1095, 875);
            center.Find("Time").gameObject.SetActive(false);
            center.Find("TabsBg").gameObject.SetActive(false);
            ContractText(center, "Title/Text", Localize("协商合同", "Negotiate contract"));
            LegacyOpeningCareerMenu.Bind(center, "Btn_Close", "Dismiss Player Contract", CancelPlayerContract);

            playerForm = Panel("player_contract", "Player Terms");
            var draft = selected.Player;
            LegacyOpeningContractPortrait.Show(playerForm.Find("Player/head"), draft.PlayerIdentity);
            ContractText(playerForm, "Player/head/name", draft.PlayerIdentity.Nickname);
            offerMessage = ContractText(playerForm, "Player/attitude/communicate/msg");
            roleHeading = ContractText(playerForm, "Player/chance/Text");
            playerForm.Find("Player/contract/clubicon").gameObject.SetActive(false);
            ContractText(playerForm, "Player/contract/value", Localize("身价 ", "Value ") +
                (KnownValue(selected) is long amount ? Dollars(amount) : Localize("待考察", "Unknown")));
            ContractText(playerForm, "Player/contract/salaryUnitl", Localize("自由选手", "Free agent"));
            ContractText(playerForm, "Fee/Text", Localize("签字费", "Signing fee"));
            ContractText(playerForm, "Fee/Text (2)", Localize("共计", "Total"));
            ContractText(playerForm, "BtnCancel/Text", Localize("取消", "Cancel"));
            LegacyOpeningCareerMenu.Bind(playerForm, "BtnCancel", "Cancel Player Contract", CancelPlayerContract);
            sendTerms = LegacyOpeningCareerMenu.Bind(playerForm, "BtnOffer", "Send Player Terms", SubmitPlayerTerms);
            playerForm.Find("i").gameObject.SetActive(false);
            var layout = playerForm.Find("Scroll View").GetComponent<ScrollRect>();
            layout.horizontal = false;
            layout.vertical = true;
            layout.verticalNormalizedPosition = 1;
            ContractText(layout.transform, "salaryterm", Localize("合同条款", "Contract terms"));
            ContractText(layout.content, "Text", Localize("附加条款", "Bonus clauses"));
            AddPlayerRequirements(layout);
            SetupPlayerTerms(layout.content);
            SetupPlayerResult();
            ShowFreeAgentSide(contractSheet, selected);
            RefreshPlayerContract();
        }

        private void AddPlayerRequirements(ScrollRect layout)
        {
            var panel = playerForm.Find("PlayerRequire");
            var mask = panel.Find("Mask");
            var draft = selected.Player;
            var ids = draft.Growth.TeamClaims.Distinct().ToArray();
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
                    market.PlayerClaimMet(draft, id, date) ? 1 : -1);
                var label = ContractText(item, "item1", market.PlayerRequirement(draft, id));
                label.rectTransform.sizeDelta = new Vector2(454, 50);
                label.resizeTextMinSize = 15;
                item.gameObject.SetActive(true);
            }
            if (ids.Length == 0)
                Label("No Player Claims", mask, Localize("没有额外要求", "No additional requirements"),
                    18, .03f, .1f, .95f, .92f, TextAnchor.MiddleLeft);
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

        private void SetupPlayerTerms(Transform list)
        {
            var labels = English
                ? new[] { "Squad role", "Monthly salary", "Contract length", "Release clause", "Signing fee", "Win bonus", "League title bonus" }
                : new[] { "队内定位", "月薪", "合同时长", "违约金", "签字费", "单场胜利奖金", "联赛冠军奖" };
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
                menu.AddOptions(ClauseOptions(i));
                menu.SetValueWithoutNotify(Choice().Option(i));
                menu.onValueChanged.AddListener(value =>
                {
                    if (contractSheet == null || selected != offeredAgent || !CanOffer(selected)) return;
                    if (clause == 0)
                        contractRole.SetValueWithoutNotify(value);
                    else
                        options[clause - 1] = value;
                    InvalidateOffer();
                    RefreshPlayerContract();
                });
            }
        }

        private List<string> ClauseOptions(int clause)
        {
            if (clause == 0)
                return contractRole.options.Select(option => option.text).ToList();
            var items = new List<string>();
            var values = (int[])options.Clone();
            for (int i = 0; i < league.Recruitment.Rules.Choices[clause - 1].Length; i++)
            {
                values[clause - 1] = i;
                var choice = new Choice(values[0], values[1], values[2], values[3], values[4],
                    contractRole.value == 0, values[5]);
                var offer = league.Recruitment.Quote(selected, date, choice);
                items.Add(clause switch
                {
                    1 => Dollars(offer.Terms.MonthlySalary),
                    2 => FormatContractSeasons(offer.Terms.Seasons),
                    3 => Dollars(offer.Terms.Penalty),
                    4 => Dollars(offer.SigningFee),
                    5 => Bonus(offer.Terms.MatchBonus),
                    _ => Bonus(offer.Terms.SeasonBonus)
                });
            }
            return items;
            string Bonus(long value) => value == 0 ? Localize("无", "None") : Dollars(value);
        }

        private void RefreshPlayerContract()
        {
            root.GetComponent<Image>().color = new Color(.035f, .05f, .08f, .32f);
            var market = league.Recruitment;
            int remaining = market.OffersLeft(selected, date);
            var quote = market.Quote(selected, date, Choice());
            var reactions = market.KnownReactions(selected, date, Choice());
            for (int i = 0; i < playerTerms.Length; i++)
            {
                playerTerms[i].interactable = remaining > 0 && !negotiated;
                var face = playerTerms[i].transform.Find("Image (1)").GetComponent<Image>();
                face.gameObject.SetActive(reactions[i].HasValue);
                face.raycastTarget = false;
                if (reactions[i].HasValue) face.sprite = LegacyPlayerOfferReactions.Face(reactions[i].Value);
                opinions[i].text = reactions[i] switch
                {
                    1 => Localize("满意", "Pleased"),
                    -1 => Localize("不满意", "Unhappy"),
                    0 => Localize("不在意", "Indifferent"),
                    _ => Localize("未表态", "No feedback yet")
                };
            }
            int patience = selected.Player.Growth.Patience;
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
                LegacyPlayerOfferReactions.Face(negotiated ? 1 : remaining < patience ? -1 : 0);
            offerMessage.text = !string.IsNullOrEmpty(status.text) ? status.text :
                Localize("请在报价前仔细考虑，我的耐心有限。", "Think it over before you make an offer. My patience is limited.");
            ContractText(playerForm, "Fee/SignFee", Dollars(quote.SigningFee));
            ContractText(playerForm, "Fee/TotalFee", Dollars(quote.SigningFee));
            ContractText(sendTerms.transform, "Text", negotiated ? Localize("确认签约", "Sign player") :
                negotiate.GetComponentInChildren<Text>(true).text);
            sendTerms.interactable = negotiated ? sign.interactable : negotiate.interactable;
        }

        private void SetupPlayerResult()
        {
            var result = playerForm.Find("ResultPanel");
            result.gameObject.SetActive(false);
            result.SetAsLastSibling();
            var agree = result.Find("AgreePanel");
            var refuse = result.Find("RefusePanel");
            ContractText(agree, "Button/Text", Localize("确认签约", "Sign player"));
            ContractText(refuse, "Button/Text", Localize("知道了", "OK"));
            LegacyOpeningCareerMenu.Bind(agree, "Button", "Confirm Player Terms", ConfirmPlayerTerms);
            LegacyOpeningCareerMenu.Bind(refuse, "Button", "Review Player Refusal", () => result.gameObject.SetActive(false));
        }

        private void SubmitPlayerTerms()
        {
            if (contractSheet == null || !sendTerms.IsInteractable()) return;
            if (negotiated)
            {
                ConfirmPlayerTerms();
                return;
            }
            int left = league.Recruitment.OffersLeft(selected, date);
            Negotiate();
            if (selected != offeredAgent)
            {
                CancelPlayerContract();
                return;
            }
            RefreshPlayerContract();
            if (!negotiated && left == league.Recruitment.OffersLeft(selected, date)) return;
            var result = playerForm.Find("ResultPanel");
            result.Find("AgreePanel").gameObject.SetActive(negotiated);
            result.Find("RefusePanel").gameObject.SetActive(!negotiated);
            string nickname = selected.Player.PlayerIdentity.Nickname;
            string message = negotiated
                ? Localize($"{nickname} 接受了报价。签字费 ", $"{nickname} accepted. Signing fee ") + Dollars(league.Recruitment.Quote(selected, date, Choice()).SigningFee)
                : Localize("选手拒绝了报价，未扣费。", "Offer declined. No fee charged.");
            ContractText(result, negotiated ? "AgreePanel/AgreeText" : "RefusePanel/RefuseText", message);
            result.gameObject.SetActive(true);
        }

        private void ConfirmPlayerTerms()
        {
            if (contractSheet == null || selected != offeredAgent || !negotiated) return;
            Sign();
            if (selected == offeredAgent)
                RefreshPlayerContract();
            else
                ClosePlayerContract();
        }

        private void CancelPlayerContract()
        {
            ClosePlayerContract();
            negotiated = false;
            status.text = "";
            ShowAgentList();
        }

        private void ClosePlayerContract()
        {
            if (contractSheet == null) return;
            contractSheet.gameObject.SetActive(false);
            Object.Destroy(contractSheet.gameObject);
            contractSheet = null;
            offeredAgent = null;
            playerForm = null;
            marketControls.interactable = true;
            marketControls.alpha = 1;
            marketControls.blocksRaycasts = true;
            LegacyOpeningTransferWindow.Resize(root, shell, false);
        }
    }
}
