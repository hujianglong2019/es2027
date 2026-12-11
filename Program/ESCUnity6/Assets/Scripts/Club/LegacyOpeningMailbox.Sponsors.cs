using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using static ESportsClub.Club.LegacyOpeningScheduleView;
using static ESportsClub.Club.LegacyOpeningBusinessView;
using Funding = ESportsClub.Club.LegacyOpeningLeagueSponsors.Funding;
using Notice = ESportsClub.Club.LegacyOpeningLeagueSponsors.Notice;

namespace ESportsClub.Club
{
    public sealed partial class LegacyOpeningMailbox
    {
        private const int SponsorCategory = 4;
        private readonly Dictionary<(long Day, Funding Kind, int Season), LegacyOpeningMailGroup> sponsorGroups = new();
        private const string SponsorMailResources = "UI/Club/SponsorMail/";
        private static Dictionary<int, string> sponsorNames;
        private static Dictionary<string, Sprite> sponsorLogos;
        private RectTransform sponsorPanel, sponsorFooter, sponsorLeagueContent, sponsorCupContent, sponsorCupItems;
        private readonly List<Transform> sponsorCupRows = new();
        private Button[] sponsorChoices;
        private Text sponsorHeading, sponsorDetail, sponsorConfirmationText;
        private Button sponsorConfirmation, chooseCupSponsor;
        private ScrollRect sponsorScroll;
        private Notice? displayedSponsor;
        private int selectedSponsor;

        internal event Action SponsorMailChanged, CupSponsorBusinessRequested;
        internal event Action<RectTransform> FirstLeagueSponsorTutorialRequested;

        private Notice? RefreshSponsorGroups()
        {
            foreach (var group in sponsorGroups.Values)
                group.gameObject.SetActive(false);
            if (category.value is not (0 or SponsorCategory))
                return null;

            var visible = league.LeagueSponsorNotices(currentDate)
                .OrderByDescending(notice => notice.Pending).ThenByDescending(notice => notice.Day).ThenBy(notice => notice.IsRead).ToArray();
            foreach (var notice in visible)
            {
                var key = notice.Key;
                if (!sponsorGroups.TryGetValue(key, out var group))
                {
                    group = Instantiate(groupTemplate, list.content, false);
                    group.name = notice.Cup != null ? "Cup Sponsor Mail Row" : "League Sponsor Mail Row";
                    var rect = (RectTransform)group.transform;
                    rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.up;
                    group.Initialize("赞助", () =>
                    {
                        if (FindSponsorNotice(key) is { } current)
                            OpenSponsorNotice(current);
                    });
                    sponsorGroups.Add(key, group);
                }

                group.gameObject.SetActive(true);
                string date = notice.Day == currentDate.Date ? todayLabel :
                    string.Format(CultureInfo.InvariantCulture, daysAgoFormat, (currentDate.Date - notice.Day).Days);
                group.Show(true, date, notice.Subject, SecretaryName, SecretaryPortrait);
                group.SetReadState(notice.IsRead, displayedSponsor?.Key == key);
            }
            return visible.Length > 0 ? visible[0] : null;
        }

        private Notice? FindSponsorNotice((long Day, Funding Kind, int Season) key) =>
            league.LeagueSponsorNotices(currentDate).Where(notice => notice.Key == key)
                .Select(notice => (Notice?)notice).FirstOrDefault();

        private void LayoutSponsorGroups(ref float y, float gap, bool immediate)
        {
            foreach (var entry in sponsorGroups.OrderByDescending(pair => pair.Key.Day).ThenBy(pair => pair.Key.Kind))
            {
                var group = entry.Value;
                if (!group.gameObject.activeSelf)
                    continue;
                ((RectTransform)group.transform).anchoredPosition = new Vector2(0, -y);
                y += group.StepLayout(immediate) + gap;
            }
        }

        private void HideSponsor()
        {
            if (displayedSponsor is { } notice && sponsorGroups.TryGetValue(notice.Key, out var group))
                group.SetReadState(notice.IsRead, selected: false);
            displayedSponsor = null;
            if (sponsorPanel != null)
                sponsorPanel.gameObject.SetActive(false);
        }

        private void OpenSponsorNotice(Notice notice)
        {
            HidePlayerReports();
            HideSponsor();
            HideWinterTransfer();
            HideRegistration();
            HideCupReward();
            HidePayroll();
            message.SetActive(false);
            showingFacility = false;
            if (facilityReceipt != null)
                facilityReceipt.transform.parent.gameObject.SetActive(false);
            if (facilityGroup != null && league.FacilityMail is { } facility)
                facilityGroup.SetReadState(facility.ReportRead, selected: false);
            if (welcomeGroup >= 0)
                groups[welcomeGroup].SetReadState(league.WelcomeMail.IsRead, selected: false);

            if (sponsorPanel == null)
                CreateSponsorPanel();

            bool changed = notice.Cup is { } reminder ? league.CupSponsors.MarkMailRead(reminder) :
                league.LeagueSponsors.MarkMailRead(notice);
            displayedSponsor = FindSponsorNotice(notice.Key) ?? notice;
            sponsorGroups[notice.Key].SetReadState(read: true, selected: true);
            sponsorPanel.gameObject.SetActive(true);
            sponsorFooter.gameObject.SetActive(true);
            ShowSponsorContent(displayedSponsor.Value);
            RefreshUnreadCount();
            if (changed)
                SponsorMailChanged?.Invoke();
            if (notice.Pending && league.Settings.IsEmailAutoConfirmed(notice.Cup == null
                ? LegacyOpeningSettings.EmailType.LeagueSponsorGet : LegacyOpeningSettings.EmailType.CupSponsorRemind))
                StartCoroutine(AutoConfirmSponsor(notice.Key));
            else if (notice is { Pending: true, Cup: null, Payment: null, Signed: null } &&
                notice.Day == league.OpeningDate.AddDays(1) && league.ManagerTutorial.ShouldShow(LegacyManagerTutorial.Sequence.Sponsor))
                FirstLeagueSponsorTutorialRequested?.Invoke(sponsorLeagueContent.Find("sponsors/item1") as RectTransform);
        }

        private IEnumerator AutoConfirmSponsor((long Day, Funding Kind, int Season) key)
        {
            yield return null;
            if (displayedSponsor is { Pending: true } current && current.Key == key)
                ConfirmSponsorMail();
        }

        private static string SponsorName(int id)
        {
            sponsorNames ??= Resources.Load<TextAsset>(SponsorMailResources + "SponsorNames").text
                .Split('\n', StringSplitOptions.RemoveEmptyEntries)
                .Select(line => line.TrimEnd('\r').Split('\t', 2))
                .ToDictionary(fields => int.Parse(fields[0], CultureInfo.InvariantCulture), fields => fields[1]);
            return sponsorNames[id];
        }

        private static Sprite SponsorLogo(string icon)
        {
            sponsorLogos ??= Resources.LoadAll<Sprite>("UI/UISponsorLogo/SponsorLogo").ToDictionary(sprite => sprite.name);
            return sponsorLogos[icon];
        }

        private void ShowSponsorContent(Notice notice)
        {
            sponsorCupContent.gameObject.SetActive(notice.Cup != null);
            sponsorLeagueContent.gameObject.SetActive(notice.Payment == null && notice.Cup == null);
            sponsorHeading.gameObject.SetActive(notice.Payment.HasValue);
            sponsorDetail.gameObject.SetActive(notice.Payment.HasValue);
            chooseCupSponsor.gameObject.SetActive(notice.Cup != null);
            sponsorConfirmation.name = notice.Cup != null ? "Confirm Cup Sponsor Mail" :
                notice.Payment.HasValue ? "Claim Sponsor Mail" : "Confirm League Sponsor Mail";
            var confirm = notice.Payment is { } payment ? !payment.paid : notice.Pending;
            sponsorConfirmation.gameObject.SetActive(!notice.Payment.HasValue || confirm);
            sponsorConfirmation.interactable = confirm;
            sponsorConfirmationText.text = confirm ? "确定" : "已确定";
            sponsorConfirmation.transform.GetChild(1).gameObject.SetActive(confirm);

            if (notice.Cup is { } reminder)
                ShowCupSponsorBrands(reminder);
            else if (notice.Payment is { } receipt)
            {
                sponsorHeading.text = notice.Subject;
                sponsorDetail.text = FormattableString.Invariant(
                    $"{league.LeagueSponsors.PaymentContract(receipt).Name}\n{LegacyTitleGameSettings.FormatDate(new DateTime(receipt.dayTicks))}  {Money(league.LeagueSponsors.Amount(receipt))}  ·  {(receipt.paid ? "已到账" : "待领取")}");
            }
            else
                ShowLeagueSponsorChoices(notice);

            var activeContent = notice.Cup != null ? sponsorCupContent : notice.Payment == null ? sponsorLeagueContent : null;
            var scrollContent = sponsorScroll.content;
            if (activeContent != null)
                LayoutRebuilder.ForceRebuildLayoutImmediate(activeContent);
            scrollContent.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, activeContent == null ? 180 : activeContent.rect.height);
            sponsorScroll.StopMovement();
            sponsorScroll.verticalNormalizedPosition = 1;
        }

        private void ShowLeagueSponsorChoices(Notice notice)
        {
            var sponsors = league.LeagueSponsors;
            var choices = sponsors.MailOffers(notice);
            selectedSponsor = notice.Signed?.selected ?? (choices.Count == 0 ? 0 : choices[0].Key);
            var instructions = sponsorLeagueContent.Find("description").GetComponent<Text>();
            instructions.text = notice.Signed == null ? "以下赞助商发出了赞助邀请，请选择其中一赞助" :
                $"和赞助商{SponsorName(choices.Single(offer => offer.Key == selectedSponsor).SponsorId)}签订了赞助合同：获得：{Money(sponsors.SigningAmountOn(choices.Single(offer => offer.Key == selectedSponsor), notice.Day))}的资金。";
            sponsorLeagueContent.Find("sponsors/item2").gameObject.SetActive(choices.Count > 3);
            for (int i = 0; i < sponsorChoices.Length; i++)
            {
                var button = sponsorChoices[i];
                button.gameObject.SetActive(i < choices.Count);
                if (i >= choices.Count)
                    continue;
                int index = i;
                var offer = choices[index];
                button.interactable = notice.Signed == null;
                button.onClick.RemoveAllListeners();
                button.onClick.AddListener(() => SelectSponsorChoice(choices, index));
                var card = button.transform;
                var product = card.Find("product");
                product.Find("icon").GetComponent<Image>().sprite = SponsorLogo(offer.Icon);
                product.Find("name").GetComponent<Text>().text = SponsorName(offer.SponsorId);
                var badge = product.Cast<Transform>().Single(child => child.name.StartsWith("true", StringComparison.Ordinal));
                badge.gameObject.SetActive(offer.SponsorId > 100);

                var (baseAmount, influence) = sponsors.OfferSigningAmounts(offer, notice.Day);
                card.Find("Image1/money").GetComponent<Text>().text = "每赛季赞助金额";
                card.Find("Image1/money/moneyValue").GetComponent<Text>().text =
                    Money(baseAmount) + (influence > 0 ? FormattableString.Invariant($"(+{influence})") : "");
                card.Find("Image2/bonus").GetComponent<Text>().text = "联赛晋级奖金";
                card.Find("Image2/bonus/bonusValue").GetComponent<Text>().text = Money(sponsors.OfferPromotionAmount(offer));
                card.Find("Image3/time").GetComponent<Text>().text = "合同时间";
                card.Find("Image3/time/seasonCount").GetComponent<Text>().text = FormattableString.Invariant($"{offer.Months / 6}  个赛季");
            }
            RefreshSponsorChoiceHighlights(choices, notice.Signed != null);
        }

        private void SelectSponsorChoice(IReadOnlyList<LegacyOpeningLeagueSponsors.Offer> offers, int index)
        {
            if (displayedSponsor is not { Cup: null, Payment: null, Signed: null })
                return;
            selectedSponsor = offers[index].Key;
            RefreshSponsorChoiceHighlights(offers, false);
        }

        private void RefreshSponsorChoiceHighlights(IReadOnlyList<LegacyOpeningLeagueSponsors.Offer> offers, bool signed)
        {
            for (int index = 0; index < offers.Count; index++)
            {
                bool selected = offers[index].Key == selectedSponsor;
                var frame = sponsorChoices[index].transform.Find("select");
                frame.gameObject.SetActive(selected);
                frame.GetChild(0).gameObject.SetActive(selected && signed);
            }
        }

        private void ShowCupSponsorBrands(LegacyOpeningCupSponsors.Reminder reminder)
        {
            sponsorCupContent.Find("CupInformation").GetComponent<Text>().text =
                "很高兴又有新的杯赛赞助商向我们发来了合作邀请，请去赞助界面选择要合作的对象吧。";
            var offers = league.CupSponsors.MailOffers(reminder);
            int rowCount = (offers.Count + 2) / 3;
            while (sponsorCupRows.Count < rowCount)
            {
                var row = Instantiate(sponsorCupItems.GetChild(0), sponsorCupItems, false);
                row.name = "Cup Sponsor Mail Brand Row " + sponsorCupRows.Count;
                sponsorCupRows.Add(row);
            }
            for (int rowIndex = 0; rowIndex < sponsorCupRows.Count; rowIndex++)
            {
                var row = sponsorCupRows[rowIndex];
                row.gameObject.SetActive(rowIndex < rowCount);
                for (int column = 0; column < row.childCount; column++)
                {
                    int index = rowIndex * 3 + column;
                    var brand = row.GetChild(column);
                    brand.gameObject.SetActive(index < offers.Count);
                    if (index >= offers.Count)
                        continue;
                    var offer = offers[index];
                    brand.GetComponent<Image>().sprite = SponsorLogo(offer.Icon);
                    brand.GetChild(0).GetComponent<Text>().text = SponsorName(offer.SponsorId);
                    brand.GetChild(1).gameObject.SetActive(offer.SponsorId > 100);
                }
            }
        }

        private void ConfirmSponsorMail()
        {
            if (displayedSponsor is not { } notice)
                return;
            bool changed;
            if (notice.Cup is { } reminder)
                changed = league.CupSponsors.TryAcknowledge(reminder);
            else if (notice.Payment is { } payment)
                changed = league.LeagueSponsors.TryClaim(payment, currentDate);
            else
                changed = notice.Signed == null && league.LeagueSponsors.TrySign(selectedSponsor, currentDate);
            if (!changed)
                return;

            if (FindSponsorNotice(notice.Key) is { } receipt)
                OpenSponsorNotice(receipt);
            SponsorMailChanged?.Invoke();
        }

        private void ChooseCupSponsor()
        {
            if (displayedSponsor?.Cup == null)
                return;
            ConfirmSponsorMail();
            CupSponsorBusinessRequested?.Invoke();
        }

        private RectTransform LoadSponsorPart(string prefab, Transform parent)
        {
            var root = Instantiate(Resources.Load<GameObject>(SponsorMailResources + prefab), parent, false);
            root.name = prefab;
            foreach (var label in root.GetComponentsInChildren<Text>(true))
                label.font = sender.font;
            return (RectTransform)root.transform;
        }

        private void CreateSponsorPanel()
        {
            sponsorPanel = CreateMailPaper("League Sponsor Mail Panel");
            var viewport = Rect("Sponsor Mail Viewport", sponsorPanel, Vector2.zero, Vector2.one);
            viewport.offsetMin = Vector2.zero;
            viewport.offsetMax = Vector2.zero;
            viewport.gameObject.AddComponent<RectMask2D>();
            sponsorScroll = sponsorPanel.gameObject.AddComponent<ScrollRect>();
            sponsorScroll.viewport = viewport;
            sponsorScroll.horizontal = false;
            sponsorScroll.movementType = ScrollRect.MovementType.Clamped;
            sponsorScroll.scrollSensitivity = 24;
            var scrollContent = Rect("Sponsor Mail Content", viewport, new Vector2(0, 1), Vector2.one);
            scrollContent.pivot = new Vector2(0.5f, 1);
            sponsorScroll.content = scrollContent;

            sponsorLeagueContent = LoadSponsorPart("Content_LeagueSponsorGet", scrollContent);
            sponsorChoices = sponsorLeagueContent.Find("sponsors").GetComponentsInChildren<Button>(true);
            for (int i = 0; i < sponsorChoices.Length; i++)
                sponsorChoices[i].name = $"Sign Sponsor Mail Offer {i}";
            sponsorCupContent = LoadSponsorPart("Content_CupSponsorRemind", scrollContent);
            sponsorCupItems = (RectTransform)sponsorCupContent.Find("Items");

            sponsorHeading = Label("Sponsor Mail Subject", scrollContent, sender.font, "", 27,
                new Vector2(0, 0.68f), Vector2.one, TextAnchor.MiddleLeft);
            sponsorDetail = Label("Sponsor Mail Detail", scrollContent, sender.font, "", 20,
                new Vector2(0, 0.08f), new Vector2(1, 0.68f), TextAnchor.MiddleLeft);

            sponsorFooter = LoadSponsorPart("SponsorMailControls", sponsorPanel);
            sponsorFooter.anchorMin = Vector2.zero;
            sponsorFooter.anchorMax = Vector2.right;
            sponsorFooter.sizeDelta = new Vector2(0, 50);
            // The original button panel starts 50.5 units below the 565-unit message viewport.
            sponsorFooter.anchoredPosition = new Vector2(0, -50.5f);
            sponsorConfirmation = sponsorFooter.GetComponentInChildren<Button>();
            sponsorConfirmationText = sponsorConfirmation.GetComponentInChildren<Text>();
            sponsorConfirmation.onClick.AddListener(ConfirmSponsorMail);
            chooseCupSponsor = Instantiate(sponsorConfirmation, sponsorFooter, false);
            chooseCupSponsor.name = "Choose Cup Sponsor";
            ((RectTransform)chooseCupSponsor.transform).anchoredPosition -= new Vector2(180, 0);
            chooseCupSponsor.GetComponentInChildren<Text>().text = "选择赞助";
            chooseCupSponsor.onClick.RemoveAllListeners();
            chooseCupSponsor.onClick.AddListener(ChooseCupSponsor);
        }
    }
}
