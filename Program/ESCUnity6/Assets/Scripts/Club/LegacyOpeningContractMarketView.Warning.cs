using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace ESportsClub.Club
{
    internal sealed partial class LegacyOpeningContractMarketView
    {
        private System.Action refreshWarningCaptions;
        private GameObject listingWarning;
        private RectTransform warningContent, warningTemplate;
        private readonly List<RectTransform> warningRows = new();

        private bool ShowListingWarnings()
        {
            var warnings = league.ContractMarket.ListingWarnings(member).ToArray();
            if (warnings.Length == 0)
                return false;
            if (listingWarning == null)
                CreateListingWarning();
            refreshWarningCaptions();
            if (terminating != null)
            {
                var title = listingWarning.transform.Find("Panel/title").GetComponent<Text>();
                title.text = LegacyTitleGameSettings.Localize("解约可能引发以下队友不满",
                    "These teammates may object to termination");
                title.resizeTextMaxSize = title.fontSize;
                title.resizeTextMinSize = 13;
                title.resizeTextForBestFit = true;
            }

            float height = warningTemplate.rect.height;
            for (int i = 0; i < warnings.Length; i++)
            {
                if (i == warningRows.Count)
                {
                    var row = UnityEngine.Object.Instantiate(warningTemplate, warningContent, false);
                    foreach (var label in row.GetComponentsInChildren<Text>(true))
                        label.font = font;
                    warningRows.Add(row);
                }
                var item = warningRows[i];
                var (teammate, count, stars, role) = warnings[i];
                var person = item.Find("ItemPlayer/person");
                LegacyOpeningContractPortrait.Show(person.Find("Head"), teammate.Draft.PlayerIdentity);
                person.Find("nickname").GetComponent<Text>().text = teammate.Draft.PlayerIdentity.Nickname;
                person.Find("Age").GetComponent<Text>().text = (date.Year - teammate.Draft.PlayerIdentity.BirthDate.Year)
                    .ToString(CultureInfo.InvariantCulture);
                LegacyRosterPortraits.ShowNationFlag(person.Find("Nation").GetComponent<Image>(), teammate.Draft.PlayerIdentity.Nation);
                for (int position = 0; position < 3; position++)
                {
                    var tag = person.Find("Position/Position" + (position + 1));
                    tag.gameObject.SetActive(position < teammate.Draft.Positions.Count);
                    if (tag.gameObject.activeSelf)
                        tag.GetComponentInChildren<Text>(true).text = LegacyOpeningCoachView.TrainingPositionName(teammate.Draft.Positions[position]);
                }
                person.Find("Overall/title").GetComponent<Text>().text = LegacyTitleGameSettings.Localize("评分", "Rating");
                LegacyOpeningContractWarningRating.Show(person.Find("Overall/Overall"),
                    teammate.Draft.GetOverallRating(league.RatingMagnification));
                person.Find("Style").gameObject.SetActive(false);
                person.Find("Status").gameObject.SetActive(false);
                person.Find("Emotion").gameObject.SetActive(false);
                person.Find("Endurance").gameObject.SetActive(false);
                person.Find("Morale").gameObject.SetActive(false);
                item.Find("Item/item1").GetComponent<Text>().text =
                    LegacyTitleGameSettings.TeammateRequirement(count.ToString(CultureInfo.InvariantCulture),
                        stars.ToString("0.##", CultureInfo.InvariantCulture), role);
                item.anchoredPosition = warningTemplate.anchoredPosition + Vector2.down * i * height;
                item.gameObject.SetActive(true);
            }
            for (int i = warnings.Length; i < warningRows.Count; i++)
                warningRows[i].gameObject.SetActive(false);
            warningContent.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, height * warnings.Length);
            warningContent.anchoredPosition = Vector2.zero;
            listingWarning.transform.SetAsLastSibling();
            listingWarning.SetActive(true);
            return true;
        }

        private void CreateListingWarning()
        {
            listingWarning = UnityEngine.Object.Instantiate(Resources.Load<GameObject>("UI/Club/team_member_listing_warning"), root, false);
            var panel = listingWarning.transform.Find("Panel");
            foreach (var label in panel.GetComponentsInChildren<Text>(true))
                label.font = font;
            panel.Find("title").GetComponent<Text>().text = "出售该选手可能引发以下队友的不满";
            warningContent = (RectTransform)panel.Find("Scroll View/Viewport/Content");
            warningTemplate = (RectTransform)warningContent.Find("Item");
            warningTemplate.gameObject.SetActive(false);
            var cancel = panel.Find("btn/BtnCancel").GetComponent<Button>();
            cancel.GetComponentInChildren<Text>(true).text = "取消";
            cancel.onClick.AddListener(() =>
            {
                if (!listingWarning.activeInHierarchy)
                    return;
                if (terminating != null)
                    CloseTermination();
                else
                    CloseListingDialog();
            });
            var confirm = panel.Find("btn/BtnOK").GetComponent<Button>();
            confirm.GetComponentInChildren<Text>(true).text = "确认";
            refreshWarningCaptions = LegacyTitleGameSettings.BindCaptions(listingWarning);
            confirm.onClick.AddListener(() =>
            {
                if (!listingWarning.activeInHierarchy)
                    return;
                listingWarning.SetActive(false);
                if (terminating != null)
                    ShowTerminationExpense();
                else
                    ShowListingDialog();
            });
        }
    }

    internal sealed class LegacyOpeningContractWarningRating : MonoBehaviour
    {
        private RectTransform mask, star;

        internal static void Show(Transform parent, float rating)
        {
            var strip = parent.GetComponent<LegacyOpeningContractWarningRating>();
            if (strip == null)
            {
                strip = parent.gameObject.AddComponent<LegacyOpeningContractWarningRating>();
                strip.mask = (RectTransform)parent.Find("starMask");
                strip.star = (RectTransform)strip.mask.Find("star");
                Expand((RectTransform)parent.Find("bg/bgStar"));
                Expand(strip.star);
            }
            var size = strip.star.sizeDelta;
            strip.mask.sizeDelta = new Vector2(size.x * (Mathf.Clamp01(rating / 100f) * 5), size.y);
        }

        private static void Expand(RectTransform template)
        {
            for (int i = 1; i < 5; i++)
            {
                var clone = Instantiate(template, template.parent, false);
                clone.anchoredPosition = template.anchoredPosition + Vector2.right * i * template.sizeDelta.x;
            }
        }
    }
}
