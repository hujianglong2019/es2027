using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using static ESportsClub.Club.LegacyTitleGameSettings;
using static ESportsClub.Club.LegacyOpeningCareerMenu;
using Panel = ESportsClub.Club.LegacyOpeningSocialPanel;

namespace ESportsClub.Club
{
    internal sealed partial class LegacyOpeningStaffCenterView
    {
        private Text contractHeading, contractHint;
        private readonly List<RectTransform> requirements = new();
        private bool showRequirements;

        private void BindNegotiation(Transform panel)
        {
            var tabs = Panel.Shell((RectTransform)panel, font, "", "Staff Contract Heading",
                "Close Staff Offer Window", CloseOffer);
            tabs.gameObject.SetActive(false);
            contractHeading = Panel.Copy(tabs.parent, "Title/Staff Contract Heading");
            Bind(panel, "PlayerRequire/title/Button", "Toggle Staff Requirements", () =>
                SetRequirementsVisible(!showRequirements));
            contractHint = Panel.Copy(panel, "Warning");
            contractHint.alignment = TextAnchor.MiddleLeft;
            LegacyOpeningExpenseDialog.FitLine(contractHint, 14, 18);
            contractHint.rectTransform.sizeDelta = new Vector2(633, 65);
            Panel.Wire(panel.Find("i"), "Explain Staff Contract", () =>
            {
                contractHint.text = Localize("每次被拒扣 1 点耐心。表情只反映尝试过的条款，接受与否由三项合计决定。",
                    "Rejections cost 1 patience. Faces show reactions to previously tried terms. All three terms count toward acceptance.");
            });
            // UIContractStaff.ShowSmilePosition uses Content/Image for the reactions in the
            // open menu. Attach it to the item so it follows the option when the list scrolls.
            var face = panel.Find("Scroll View/Viewport/Content/Image").GetComponent<Image>();
            for (int i = 0; i < terms.Length; i++)
            {
                int clause = i;
                var label = terms[i].itemText;
                var icon = Object.Instantiate(face, label.transform.parent, false);
                icon.name = "Staff Option Reaction";
                icon.raycastTarget = false;
                icon.preserveAspect = true;
                icon.sprite = null;
                icon.rectTransform.anchorMin = icon.rectTransform.anchorMax = new Vector2(1, .5f);
                icon.rectTransform.anchoredPosition = Vector2.left * 22;
                icon.gameObject.SetActive(true);
                terms[i].itemImage = icon;
                label.rectTransform.offsetMax = new Vector2(-41, 0);
                LegacyOpeningExpenseDialog.FitLine(label, 12, 18);
                terms[i].onValueChanged.AddListener(_ => ShowTermReaction(clause));
            }
        }

        private void ShowNegotiation()
        {
            var model = league.StaffRecruitment;
            var panel = contract.transform;
            contractHeading.text = renewing ? Localize("职员续约", "Renewal") : Localize("职员签约", "Contract");
            var current = model.TermsFor(candidate.Id, day);
            var badge = panel.Find("Player/contract/clubicon");
            badge.gameObject.SetActive(current.HasValue);
            if (current.HasValue)
            {
                LegacyClubBadgeView.BindOriginal(badge).ShowFigure(league.PlayerClub.BadgeFigure, league.IdentityEditConfig.Colors);
                var name = Panel.Copy(badge, "clubName");
                name.supportRichText = false;
                LegacyOpeningExpenseDialog.FitLine(name, 12, 18);
                name.rectTransform.sizeDelta = new Vector2(165, 28);
                name.rectTransform.anchoredPosition = new Vector2(129, 0);
                name.text = league.PlayerClub.Name;
            }
            var salary = Panel.Copy(panel, "Player/contract/salaryUnitl");
            salary.gameObject.SetActive(current.HasValue);
            salary.lineSpacing = .85f;
            LegacyOpeningExpenseDialog.FitLine(salary, 12, 16);
            salary.rectTransform.sizeDelta = new Vector2(211, 42);
            salary.text = current is { } active
                ? Money(active.MonthlySalary) + Localize(" / 月", " per month") + "\n" +
                    Localize("到期 ", "Expires ") + LegacyTitleGameSettings.FormatDate(active.EndDate)
                : "";
            LegacyOpeningExpenseDialog.FitLine(Panel.Copy(panel, "Player/contract/value"), 12, 18);
            for (int i = 0; i < terms.Length; i++)
            {
                // UIContractStaff uses two siblings called item. The second one is the employee's preference.
                var controls = terms[i].transform.parent;
                var side = controls.parent.Cast<Transform>().Single(t => t != controls && t.name == "item");
                var preference = side.GetComponentInChildren<Text>(true);
                preference.text = model.City.Preference(candidate, i);
                LegacyOpeningExpenseDialog.FitLine(preference, 13, 17);
                var tried = model.PreviousChoices(candidate, i, day);
                for (int option = 0; option < terms[i].options.Count; option++)
                    terms[i].options[option].image = tried.Contains(option)
                        ? LegacyPlayerOfferReactions.Face(System.Math.Sign(model.City.Satisfaction(candidate, i, option)))
                        : null;
                terms[i].SetValueWithoutNotify(tried.LastOrDefault());
                terms[i].RefreshShownValue();
                ShowTermReaction(i);
            }
            var rows = panel.Find("PlayerRequire/Mask");
            int count = candidate.TeamClaims.Count;
            while (requirements.Count < count)
                requirements.Add(Panel.Clone(panel.Find("PlayerRequire/Item"), rows, "Staff Requirement " + requirements.Count));
            for (int i = 0; i < requirements.Count; i++)
            {
                var row = requirements[i];
                row.gameObject.SetActive(i < count);
                if (i >= count)
                    continue;
                var claim = model.StaffRequirement(candidate.TeamClaims[i], day);
                Panel.Place(row, 34 + 349 * (i % 3), 14 + 52 * (i / 3), 310, 42);
                var icon = row.Find("icon").GetComponent<Image>();
                icon.sprite = LegacyPlayerOfferReactions.Face(claim.Met ? 1 : -1);
                Panel.Place(icon.transform, 0, 5, 30, 30);
                var label = Panel.Copy(row, "item1");
                Panel.Place(label.transform, 38, 0, 271, 45);
                LegacyOpeningExpenseDialog.FitLine(label, 14, 19);
                label.text = claim.Caption;
            }
            SetRequirementsVisible(true);
            contractHint.text = "";
            contractHint.color = new Color(1f, .71f, .35f);
            RefreshOffer();
        }

        private void SetRequirementsVisible(bool visible)
        {
            showRequirements = visible;
            var panel = contract.transform;
            var mask = (RectTransform)panel.Find("PlayerRequire/Mask");
            int height = !visible ? 0 : candidate.TeamClaims.Count > 6 ? 195 : candidate.TeamClaims.Count > 3 ? 140 : 85;
            mask.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, height);
            mask.gameObject.SetActive(visible);
            var arrow = panel.Find("PlayerRequire/title/Toggle Staff Requirements/Image");
            arrow.localRotation = Quaternion.Euler(0, 0, visible ? -90 : 0);
            var scroll = (RectTransform)panel.Find("Scroll View");
            scroll.anchoredPosition = new Vector2(19, -295 - height);
            scroll.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, 514 - height);
            ((RectTransform)panel.Find("Explain Staff Contract")).anchoredPosition = new Vector2(-338, 154 - height);
        }

        private void ShowTermReaction(int clause)
        {
            var choice = terms[clause];
            var reaction = choice.transform.Find("Image (1)").GetComponent<Image>();
            reaction.sprite = choice.options[choice.value].image;
            reaction.gameObject.SetActive(reaction.sprite != null);
            reaction.raycastTarget = false;
        }

        private void ShowNegotiationResponse(string block, bool? signed = null)
        {
            var panel = contract.transform;
            int left = league.StaffRecruitment.Patience(candidate, day);
            var chances = (RectTransform)panel.Find("Player/chance/Position");
            chances.anchoredPosition = new Vector2(24 * (3 - candidate.Patience), 0);
            for (int i = 0; i < chances.childCount; i++)
            {
                var marker = chances.GetChild(i);
                marker.gameObject.SetActive(i < candidate.Patience);
                marker.GetComponent<Image>().color = i < candidate.Patience - left
                    ? new Color32(216, 35, 35, 255) : new Color32(134, 135, 142, 255);
            }
            var message = Panel.Copy(panel, "Player/attitude/communicate/msg");
            message.text = signed == true ? Localize("我接受这份合同。", "I accept the offer.")
                : block.Length != 0 ? block : signed == false || left != candidate.Patience
                ? Localize("这些条件还不够，请调整报价。", "Those terms didn't work for me. Please revise the offer.")
                : Localize("请告诉我合同条件。", "What terms can you offer me?");
            LegacyOpeningExpenseDialog.FitLine(message, 13, 18);
            panel.Find("Player/attitude/Image").GetComponent<Image>().sprite =
                LegacyPlayerOfferReactions.Face((signed ?? (block.Length == 0 && left == candidate.Patience)) ? 1 : -1);
        }
    }
}
