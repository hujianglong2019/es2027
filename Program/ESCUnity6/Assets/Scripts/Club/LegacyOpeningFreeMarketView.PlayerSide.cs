using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using static ESportsClub.Club.LegacyOpeningPlayerContractSheet;
using Candidate = ESportsClub.Club.LegacyOpeningRecruitment.Candidate;
using static ESportsClub.Club.LegacyTitleGameSettings;

namespace ESportsClub.Club
{
    internal sealed partial class LegacyOpeningFreeMarketView
    {
        private Transform agentCard;

        private void CloseAgentCard()
        {
            if (agentCard == null) return;
            agentCard.gameObject.SetActive(false);
            Object.Destroy(agentCard.gameObject);
            agentCard = null;
        }

        private void InspectAgent(Candidate candidate)
        {
            if (!CanBrowseAgents || !Available().Contains(candidate)) return;
            CloseAgentCard();
            if (candidate != selected) Select(candidate);
            ShowFreeAgentSide(shell, candidate);
        }

        private void ShowFreeAgentSide(Transform screen, Candidate candidate)
        {
            bool browsing = screen == shell;
            var draft = candidate.Player;
            var report = league.Scouting.ProspectReport(candidate, date);
            var side = LegacyOpeningCareerMenu.Instantiate("UI/Club/player_side", screen,
                "Player Contract Profile", font).transform;
            if (browsing)
            {
                agentCard = side;
                ((RectTransform)side).anchoredPosition += new Vector2(76, 8);
            }
            var body = PrepareProfile(side, font, league, date, draft, Role(draft),
                Localize("自由选手", "Free agent"), out var scroll);

            var scout = body.Find("investigate/Investigate");
            ContractText(scout, "Text", Localize("了解程度", "Knowledge"));
            ContractText(scout, "ProgressText", LegacyOpeningScoutingView.Percent(report.Knowledge));
            var progress = scout.Find("Progress").GetComponent<Image>();
            progress.rectTransform.localScale = Vector3.one;
            progress.rectTransform.anchorMax = new Vector2(Mathf.Clamp01(report.Knowledge), 1);
            progress.rectTransform.offsetMax = Vector2.zero;
            ContractText(scout, "ViewText", Localize("人际关系预测", "Team relationships"));
            var see = scout.Find("BtnView").GetComponent<Button>();
            ConnectRelationships(browsing ? shell : contractSheet.Form, font, league, draft,
                league.RecruitedMemberId(candidate.Sequence), report, null, see);
            ContractText(scout, "BtnView/Text", report.CanViewRelations ? Localize("查看", "View") :
                Localize("需了解 50%", "Need 50%"));
            see.name = "Open Free Player Relationships";
            ContractText(scout, "InvestigateText", Localize("考察选手", "Scouting"));
            var investigate = scout.Find("BtnInvestigate").GetComponent<Button>();
            investigate.interactable = !report.FullKnowledge;
            ContractText(scout, "BtnInvestigate/Text", report.FullKnowledge ? Localize("考察完成", "Complete") :
                report.Remaining > 0 ? Localize("查看进度", "Progress") : Localize("考察", "Scout"));
            investigate.name = "Contract Scout Player";
            investigate.onClick.AddListener(() =>
            {
                if (browsing) CloseAgentCard();
                else ClosePlayerContract();
                ShowProspect(candidate);
            });

            var deal = body.Find("contract");
            deal.Find("contractSelf").gameObject.SetActive(false);
            var other = deal.Find("contract");
            other.gameObject.SetActive(true);
            foreach (Transform child in other)
                child.gameObject.SetActive(child.name == "freeAgent");
            var value = KnownValue(candidate) is long fee ? Dollars(fee) : Localize("待考察", "Unknown");
            ContractText(other, "freeAgent", Localize("自由选手", "Free agent"));
            ContractText(other, "freeAgent/value", Localize("身价 ", "Value ") + value).fontStyle = FontStyle.Normal;
            if (browsing)
            {
                var offer = other.Find("btnNegotiateContract");
                offer.gameObject.SetActive(true);
                ContractText(offer, "Text", Localize("协商合同", "Negotiate"));
                var begin = LegacyOpeningCareerMenu.Bind(other, "btnNegotiateContract",
                    "Open Side Contract", () => OpenPlayerContract(candidate));
                begin.interactable = CanOffer(candidate);
                Button("Free Agent Squad Options", other, Localize("阵容与合同", "Squad & contract"),
                    () => ShowAgentTerms(candidate), .06f, .075f, .59f, .25f);
            }
            var evaluation = body.Find("evaluation");
            ContractText(evaluation, "Title", Localize("潜力", "Potential"));
            var rating = evaluation.Find("content");
            rating.Find("current").gameObject.SetActive(true);
            rating.Find("upgrade").gameObject.SetActive(true);
            rating.Find("upgrade/futureContent").gameObject.SetActive(false);
            rating.Find("upgrade/futureText").gameObject.SetActive(true);
            rating.Find("upgrade/futureText/NoEvaluation").gameObject.SetActive(true);
            var current = report.Current >= 1 ? draft.GetOverallRating(league.RatingMagnification).ToString("0.0") :
                LegacyOpeningScoutingView.Percent(report.Current) + Localize(" 已了解", " known");
            var future = report.Potential >= 1 ? draft.GetPotentialRating(league.RatingMagnification).ToString("0.0") :
                LegacyOpeningScoutingView.Percent(report.Potential) + Localize(" 已了解", " known");
            ContractText(rating, "current", Localize($"当前评分　{current}", $"Current rating    {current}"));
            var stars = rating.Find("current/overall");
            stars.gameObject.SetActive(report.Current >= 1);
            if (stars.gameObject.activeSelf)
            {
                float overall = draft.GetOverallRating(league.RatingMagnification);
                float potential = report.Potential >= 1 ? draft.GetPotentialRating(league.RatingMagnification) : overall;
                LegacyRosterStars.Bind(stars).Show(potential, overall);
            }
            ContractText(rating, "upgrade/futureText/futureText (1)", Localize("未来潜力", "Potential"));
            ContractText(rating, "upgrade/futureText/NoEvaluation", future);
            var statusPanel = body.Find("status");
            ContractText(statusPanel, "Title", Localize("状态", "Status"));
            var playerState = statusPanel.Find("content");
            foreach (Transform child in playerState)
                child.gameObject.SetActive(child.name == "bg");
            Label("Contract Condition", playerState, Localize($"体力　{draft.Endurance}\n可签约至 {FormatDate(candidate.Expires.AddDays(-1))}",
                $"Stamina    {draft.Endurance}\nAvailable through {FormatDate(candidate.Expires.AddDays(-1))}"),
                18, .04f, .15f, .96f, .95f, TextAnchor.MiddleLeft);
            var skills = body.Find("abilitiesandstates");
            ContractText(skills, "Title", Localize("能力", "Abilities"));
            var abilities = skills.Find("content");
            foreach (Transform child in abilities)
                child.gameObject.SetActive(false);
            Label("Negotiation Abilities", abilities, ProspectAbilities(candidate, report).Replace(" · ", "\n"),
                21, .05f, .05f, .95f, .94f, TextAnchor.UpperLeft);

            var overviewButton = body.Find("buttonType/Overview").GetComponent<Button>();
            var skillsButton = body.Find("buttonType/Ability").GetComponent<Button>();
            void Layout(bool ability)
            {
                overviewButton.interactable = ability;
                skillsButton.interactable = !ability;
                float y = 0;
                void Section(string path, bool show = true)
                {
                    var block = (RectTransform)body.Find(path);
                    block.gameObject.SetActive(show);
                    if (!show) return;
                    block.anchoredPosition = new Vector2(0, -y);
                    y += block.sizeDelta.y + 10;
                }
                Section("investigate");
                Section("person");
                Section("buttonType");
                Section("contract", !ability);
                Section("evaluation", !ability);
                Section("status", !ability);
                Section("abilitiesandstates", ability);
                body.sizeDelta = new Vector2(0, y);
                scroll.StopMovement();
                body.anchoredPosition = Vector2.zero;
            }

            foreach (var title in new[] { evaluation, statusPanel, skills })
            {
                var arrow = title.Find("Title/Button");
                if (arrow != null) arrow.gameObject.SetActive(false);
            }
            overviewButton.name = "Contract Profile Overview";
            skillsButton.name = "Contract Profile Ability";
            overviewButton.onClick.AddListener(() => Layout(false));
            skillsButton.onClick.AddListener(() => Layout(true));
            Layout(false);
            if (browsing)
            {
                LegacyOpeningCareerMenu.Bind(side, "Btn_Close", "Close Free Player Side", CloseAgentCard);
                return;
            }
            contractSheet.BindProfile(side);
        }
    }
}
