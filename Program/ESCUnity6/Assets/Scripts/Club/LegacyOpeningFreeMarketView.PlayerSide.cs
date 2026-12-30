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
        private string signingReceipt;

        private void CloseAgentCard()
        {
            signingReceipt = null;
            if (agentCard == null) return;
            agentCard.gameObject.SetActive(false);
            Object.Destroy(agentCard.gameObject);
            agentCard = null;
        }

        private void ShowNewSigning(LegacyOpeningLeague.LeagueMember player, string receipt)
        {
            CloseAgentCard();
            var profile = OwnedProfile(shell, league, player, date, ReviewSigningRequested, out var side, out var scroll);
            agentCard = side;
            signingReceipt = receipt;
            side.name = "Signed Player Profile";
            ((RectTransform)side).anchoredPosition += new Vector2(76, 8);
            side.Find("Btn_Close").GetComponent<Button>().onClick.AddListener(CloseAgentCard);
            side.Find("Btn_Close").name = "Close Signed Player";
            var body = scroll.content;
            var contract = body.Find("contract/contractSelf");
            contract.Find("btnRenewal").name = "Review Signed Contract";
            if (league.Reserves.Contains(player))
            {
                var assign = Object.Instantiate(contract.Find("btnSell").GetComponent<Button>(), contract, false);
                assign.name = "Start Signed Player";
                assign.gameObject.SetActive(true);
                assign.interactable = !league.MobaLineupLocked && league.SalaryOn(player, date) > 0;
                ContractText(assign.transform, "Text", Localize("安排首发", "Lineup"));
                assign.onClick = new Button.ButtonClickedEvent();
                assign.onClick.AddListener(() =>
                {
                    if (side == null || agentCard != side || !league.Reserves.Contains(player)) return;
                    ShowSlots(player.Draft, player, (slot, outgoing) =>
                    {
                        Promote(player, slot, outgoing);
                        if (showFreeList && CanBrowseAgents)
                            ShowNewSigning(player, status.text);
                    });
                });
            }

            var message = Rect("Signing Receipt", body, 0, 1, 1, 1);
            message.pivot = Vector2.up;
            message.sizeDelta = new Vector2(0, 112);
            message.SetSiblingIndex(contract.parent.GetSiblingIndex() + 1);
            var summary = LegacyOpeningScheduleView.Label("Paid Contract", message, font, receipt, 20,
                new Vector2(.04f, .02f), new Vector2(.96f, .98f), TextAnchor.MiddleLeft);
            summary.supportRichText = false;
            summary.resizeTextMinSize = 15;
            summary.resizeTextMaxSize = 20;
            summary.resizeTextForBestFit = true;
            profile.ShowOverview();
            scroll.verticalNormalizedPosition = 1;
        }

        private void InspectAgent(Candidate candidate)
        {
            if (!CanBrowseAgents || !Available().Contains(candidate)) return;
            CloseAgentCard();
            if (candidate != selected) Select(candidate);
            ShowFreeAgentSide(shell, candidate);
        }

        internal static Transform AgentProfile(Transform screen, RectTransform panel, Font font,
            LegacyOpeningLeague league, System.DateTime date, Candidate candidate, string role,
            System.Action investigate, out Transform other)
        {
            var draft = candidate.Player;
            var report = league.Scouting.ProspectReport(candidate, date);
            var side = LegacyOpeningCareerMenu.Instantiate("UI/Club/player_side", screen,
                "Player Contract Profile", font).transform;
            var body = PrepareProfile(side, font, league, date, draft, role,
                Localize("自由选手", "Free agent"), out var scroll);

            var deal = body.Find("contract");
            deal.Find("contractSelf").gameObject.SetActive(false);
            other = deal.Find("contract");
            other.gameObject.SetActive(true);
            foreach (Transform child in other)
                child.gameObject.SetActive(child.name == "freeAgent");
            var value = league.ContractMarket.KnownFreeAgentValue(candidate, date) is long fee ? Dollars(fee) : Localize("待考察", "Unknown");
            ContractText(other, "freeAgent", Localize("自由选手", "Free agent"));
            ContractText(other, "freeAgent/value", Localize("身价 ", "Value ") + value).fontStyle = FontStyle.Normal;
            string until = FormatDate(candidate.Expires.AddDays(-1));
            BindScoutingSide(panel, font, league, date, body, scroll, draft,
                league.RecruitedMemberId(candidate.Sequence), report, null,
                Localize($"可签约至 {until}", $"Available through {until}"), investigate);
            return side;
        }

        internal static void BindProfileEditor(Transform side, RectTransform parent, string action,
            System.Action<LegacyOpeningPlayerEditView> open, System.Action applied, Button button = null)
        {
            button ??= side.Find("Free Agent Information/Scroll View/Viewport/Content/person/editBtn").GetComponent<Button>();
            button.gameObject.SetActive(true);
            button.name = action;
            button.interactable = true;
            button.targetGraphic.raycastTarget = true;
            ContractText(button.transform, "Text", Localize("编辑", "Edit"));
            button.onClick.AddListener(() =>
            {
                if (!button.isActiveAndEnabled || !button.IsInteractable())
                    return;
                var inputs = ProfileControls(parent);
                var canvas = parent.GetComponentInParent<Canvas>().rootCanvas;
                var editor = Object.Instantiate(Resources.Load<LegacyOpeningPlayerEditView>("UI/Club/team_member_edit"),
                    canvas.transform, false);
                editor.name = "Market Player Editor";
                editor.Closed += () =>
                {
                    if (inputs != null) inputs.interactable = inputs.blocksRaycasts = true;
                    Object.Destroy(editor.gameObject);
                };
                editor.Applied += applied;
                editor.gameObject.SetActive(false);
                open(editor);
                if (editor.gameObject.activeSelf)
                    inputs.interactable = inputs.blocksRaycasts = false;
                else
                    Object.Destroy(editor.gameObject);
            });
        }

        private void ShowFreeAgentSide(Transform screen, Candidate candidate)
        {
            bool browsing = screen == shell;
            var side = AgentProfile(screen, browsing ? shell : contractSheet.Form, font, league, date, candidate,
                Role(candidate.Player), () =>
                {
                    if (browsing)
                    {
                        ScoutFreeAgent(candidate, fromList: false);
                        return;
                    }
                    ClosePlayerContract();
                    ShowProspect(candidate);
                }, out var other);
            if (browsing)
            {
                agentCard = side;
                ((RectTransform)side).anchoredPosition += new Vector2(76, 8);
                var offer = other.Find("btnNegotiateContract");
                offer.gameObject.SetActive(true);
                ContractText(offer, "Text", Localize("协商合同", "Negotiate"));
                var begin = LegacyOpeningCareerMenu.Bind(other, "btnNegotiateContract",
                    "Open Side Contract", () => OpenPlayerContract(candidate));
                begin.interactable = CanOffer(candidate);
                Button("Free Agent Squad Options", other, Localize("阵容与合同", "Squad & contract"),
                    () => ShowAgentTerms(candidate), .06f, .075f, .59f, .25f);
            }
            if (browsing)
            {
                BindProfileEditor(side, shell, "Edit Free Agent", editor => editor.ShowProspect(league, candidate, date), () =>
                {
                    if (side == null || side != agentCard)
                        return;
                    Refresh();
                    InspectAgent(candidate);
                    changed();
                });
                LegacyOpeningCareerMenu.Bind(side, "Btn_Close", "Close Free Player Side", CloseAgentCard);
                return;
            }
            contractSheet.BindProfile(side);
        }

        private static void BindScoutedStatus(RectTransform body, LegacyStarterRoster.Starter draft,
            LegacyOpeningScouting.Report report, LegacyOpeningPlayerStatus palette, Font font, string availability)
        {
            // UITeamMemberStatus exposes stamina at 30%. Keep the original neutral icons for other clubs.
            var section = body.Find("status");
            ContractText(section, "Title", Localize("状态", "Status"));
            var state = (RectTransform)section.Find("content");
            var emotion = state.Find("emotion").GetComponent<Image>();
            emotion.sprite = LegacyOpeningPlayerCardArt.EmotionIcon(
                LegacyOpeningTeamRelations.EmotionState.Calm, false, false);
            emotion.raycastTarget = false;
            var morale = state.Find("status").GetComponent<Image>();
            morale.sprite = palette.MoraleArrow;
            LegacyOpeningPlayerStatus.ApplyMorale(morale, 0f);
            morale.raycastTarget = false;
            var stamina = state.Find("endurance");
            stamina.gameObject.SetActive(report.CanViewEndurance);
            var hidden = ContractText(state, "enduranceUnknown", Localize("体力未知", "Stamina unknown"));
            hidden.gameObject.SetActive(!report.CanViewEndurance);
            if (report.CanViewEndurance)
            {
                var first = (RectTransform)stamina.Find("endurance/1");
                int capacity = draft.Growth.Endurance;
                float width = Mathf.Min(16, 320f / Mathf.Max(1, capacity));
                first.gameObject.SetActive(capacity > 0);
                var color = palette.EnduranceColorFor(draft.Endurance);
                for (int i = 0; i < capacity; ++i)
                {
                    var cell = i == 0 ? first : Object.Instantiate(first, first.parent, false);
                    cell.anchoredPosition = first.anchoredPosition + Vector2.right * (width * i);
                    cell.sizeDelta = new Vector2(width - 2, cell.sizeDelta.y);
                    var fill = cell.GetChild(0).GetComponent<Image>();
                    fill.enabled = i < draft.Endurance;
                    fill.color = color;
                }
            }

            if (string.IsNullOrEmpty(availability))
                return;
            var label = LegacyOpeningScheduleView.Label("Contract Condition", state, font, availability, 18,
                new Vector2(.03f, 0), new Vector2(.97f, 0), TextAnchor.MiddleCenter);
            label.rectTransform.anchoredPosition = new Vector2(0, -9);
            label.rectTransform.sizeDelta = new Vector2(0, 26);
            section.GetComponentInChildren<LegacyRosterFoldout>(true).ResizeExpanded(228);
        }

        private static void BindScoutedTraits(RectTransform body, LegacyStarterRoster.Starter draft,
            LegacyOpeningScouting.Report report, LegacyOpeningPlayerOverview labels)
        {
            var section = body.Find("characteristic");
            ContractText(section, "Title", Localize("特性", "Traits"));
            var content = (RectTransform)section.Find("content");
            var entries = (RectTransform)content.Find("item");
            var unknown = content.Find("unknown");
            var ids = draft.Growth.Traits;
            bool show = report.CanViewTraits && ids.Count > 0;
            entries.gameObject.SetActive(show);
            unknown.gameObject.SetActive(!show);
            ContractText(unknown, "item/desc", report.CanViewTraits
                ? Localize("无特性", "No traits") : Localize("未知", "Unknown"));
            float height = ((RectTransform)unknown).sizeDelta.y;
            if (show)
            {
                var first = (RectTransform)entries.Find("item");
                float step = first.sizeDelta.y + 5;
                for (int i = 0; i < ids.Count; ++i)
                {
                    var row = i == 0 ? first : Object.Instantiate(first, entries, false);
                    row.anchoredPosition = Vector2.down * (i * step);
                    ContractText(row, "desc", labels.TraitName(ids[i]));
                }
                height = ids.Count * step - 5;
                entries.anchoredPosition = Vector2.down * 10;
                LegacyRosterFoldout.SetHeight(entries, height);
            }
            LegacyRosterFoldout.SetHeight(content, height + 20);
            section.GetComponentInChildren<LegacyRosterFoldout>(true).ResizeExpanded(37 + height + 20);
        }

        internal static void BindScoutingSide(RectTransform panel, Font font, LegacyOpeningLeague league,
            System.DateTime date, RectTransform body, ScrollRect scroll, LegacyStarterRoster.Starter draft, int playerId,
            LegacyOpeningScouting.Report report, LegacyOpeningLeague.LeagueMember rival, string availability,
            System.Action openSearch, LegacyOpeningLeague.LeagueMember released = null)
        {
            var scout = body.Find("investigate/Investigate");
            ContractText(scout, "Text", Localize("了解程度", "Knowledge"));
            ContractText(scout, "ProgressText", LegacyOpeningScoutingView.Percent(report.Knowledge));
            var progress = scout.Find("Progress").GetComponent<Image>();
            progress.rectTransform.localScale = Vector3.one;
            progress.rectTransform.anchorMax = new Vector2(Mathf.Clamp01(report.Knowledge), 1);
            progress.rectTransform.offsetMax = Vector2.zero;
            ContractText(scout, "ViewText", Localize("人际关系预测", "Team relationships"));
            var see = scout.Find("BtnView").GetComponent<Button>();
            ConnectRelationships(panel, font, league, draft, playerId, report, rival, see);
            ContractText(scout, "BtnView/Text", report.CanViewRelations ? Localize("查看", "View") :
                Localize("需了解 50%", "Need 50%"));
            see.name = rival == null ? "Open Free Player Relationships" : "Open Listed Player Relationships";
            ContractText(scout, "InvestigateText", Localize("考察选手", "Scouting"));
            var investigate = scout.Find("BtnInvestigate").GetComponent<Button>();
            investigate.interactable = !report.FullKnowledge;
            ContractText(scout, "BtnInvestigate/Text", report.FullKnowledge ? Localize("考察完成", "Complete") :
                report.Remaining > 0 ? Localize("查看进度", "Progress") : Localize("考察", "Scout"));
            investigate.name = rival == null ? "Contract Scout Player" : "Scout Listed Profile";
            investigate.onClick.AddListener(() => openSearch?.Invoke());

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
            var roster = Resources.Load<GameObject>("UI/Club/team_init").transform.Find("Detail");
            BindScoutedStatus(body, draft, report, roster.GetComponentInChildren<LegacyOpeningPlayerStatus>(true),
                font, availability);
            BindScoutedTraits(body, draft, report, roster.GetComponentInChildren<LegacyOpeningPlayerOverview>(true));
            var subject = rival ?? released;
            var claims = (RectTransform)body.Find("claim");
            bool hasClaims = (subject?.TeamClaims ?? draft.Growth.TeamClaims).Count > 0;
            if (hasClaims)
                new LegacyOpeningPlayerRequirements(claims).Show(league.ContractMarket, draft, subject, date);
            bool moba = league.GameType == LegacyOpeningConfig.Game.MOBA;
            BindScoutedAbilities(panel, body, roster, font, league, draft, playerId, subject?.Experience ?? 0f, report);

            var overviewButton = body.Find("buttonType/Overview").GetComponent<Button>();
            var skillsButton = body.Find("buttonType/Ability").GetComponent<Button>();
            void Arrange()
            {
                bool ability = overviewButton.interactable;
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
                Section("characteristic", !ability);
                Section("claim", !ability && hasClaims);
                Section("experience", ability);
                Section("abilitiesandstates", ability);
                Section("heroPool", ability && moba);
                body.sizeDelta = new Vector2(0, y);
            }

            void Layout(bool ability)
            {
                overviewButton.interactable = ability;
                skillsButton.interactable = !ability;
                Arrange();
                scroll.StopMovement();
                body.anchoredPosition = Vector2.zero;
            }

            foreach (var section in body.GetComponentsInChildren<LegacyRosterFoldout>(true))
                section.HeightChanged += Arrange;
            overviewButton.name = "Contract Profile Overview";
            skillsButton.name = "Contract Profile Ability";
            overviewButton.onClick.AddListener(() => Layout(false));
            skillsButton.onClick.AddListener(() => Layout(true));
            Layout(false);
        }
    }
}
