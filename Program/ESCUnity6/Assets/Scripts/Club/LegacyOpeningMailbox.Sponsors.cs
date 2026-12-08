using System;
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
        private readonly Button[] sponsorChoices = new Button[6];
        private readonly int[] sponsorOfferKeys = new int[6];
        private RectTransform sponsorPanel;
        private Text sponsorSubject, sponsorDetail;
        private Button sponsorClaim;
        private Notice? displayedSponsor;

        internal event Action SponsorMailChanged;

        private Notice? RefreshSponsorGroups()
        {
            foreach (var group in sponsorGroups.Values)
                group.gameObject.SetActive(false);
            if (category.value is not (0 or SponsorCategory))
                return null;

            var visible = league.LeagueSponsorNotices(currentDate)
                .OrderByDescending(notice => notice.Day).ThenBy(notice => notice.IsRead).ToArray();
            foreach (var notice in visible)
            {
                var key = notice.Key;
                if (!sponsorGroups.TryGetValue(key, out var group))
                {
                    group = Instantiate(groupTemplate, list.content, false);
                    group.name = "League Sponsor Mail Row";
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
                group.Show(true, date, notice.Subject, LegacyOpeningLeague.WelcomeLetter.Sender);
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
            HideTrainingReport();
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

            var sponsors = league.LeagueSponsors;
            bool changed = sponsors.MarkMailRead(notice);
            displayedSponsor = FindSponsorNotice(notice.Key) ?? notice;
            sponsorGroups[notice.Key].SetReadState(read: true, selected: true);
            sponsorSubject.text = notice.Subject;
            sponsorClaim.gameObject.SetActive(notice.Payment is { paid: false });
            if (notice.Payment is { } payment)
            {
                string amount = FormattableString.Invariant($"${sponsors.Amount(payment):N0}");
                string date = new DateTime(payment.dayTicks).ToString("yyyy/MM/dd", CultureInfo.InvariantCulture);
                sponsorDetail.text = $"{sponsors.PaymentContract(payment).Name}\n{date}  {amount}  ·  {(payment.paid ? "已到账" : "待领取")}";
            }
            else
                sponsorDetail.text = "选择一份合同，签约款随确认入账。";

            var offers = notice.Payment == null ? sponsors.OffersOn(currentDate) : Array.Empty<LegacyOpeningLeagueSponsors.Offer>();
            for (int i = 0; i < sponsorChoices.Length; i++)
            {
                var button = sponsorChoices[i];
                button.gameObject.SetActive(i < offers.Count);
                if (i >= offers.Count)
                    continue;
                var offer = offers[i];
                sponsorOfferKeys[i] = offer.Key;
                button.GetComponentInChildren<Text>().text = FormattableString.Invariant(
                    $"签约 {offer.Name} · {offer.Months} 个月\n${sponsors.SigningAmount(offer):N0}");
            }
            sponsorPanel.gameObject.SetActive(true);
            RefreshUnreadCount();
            if (changed)
                SponsorMailChanged?.Invoke();
        }

        private void SignSponsorOffer(int index)
        {
            if (displayedSponsor is not { Payment: null } ||
                !sponsorChoices[index].gameObject.activeSelf ||
                !league.LeagueSponsors.TrySign(sponsorOfferKeys[index], currentDate))
                return;
            Refresh();
            var key = (currentDate.Date.Ticks, Funding.Signing, 0);
            if (FindSponsorNotice(key) is { } receipt && sponsorGroups.ContainsKey(key))
                OpenSponsorNotice(receipt);
            SponsorMailChanged?.Invoke();
        }

        private void ClaimSponsorMail()
        {
            if (displayedSponsor?.Payment is not { } payment ||
                !league.LeagueSponsors.TryClaim(payment, currentDate))
                return;
            var key = displayedSponsor.Value.Key;
            Refresh();
            if (FindSponsorNotice(key) is { } receipt && sponsorGroups.ContainsKey(key))
                OpenSponsorNotice(receipt);
            SponsorMailChanged?.Invoke();
        }

        private void CreateSponsorPanel()
        {
            var source = (RectTransform)message.transform;
            sponsorPanel = Rect("League Sponsor Mail Panel", source.parent, source.anchorMin, source.anchorMax);
            sponsorPanel.pivot = source.pivot;
            sponsorPanel.sizeDelta = source.sizeDelta;
            sponsorPanel.anchoredPosition = source.anchoredPosition;
            sponsorPanel.gameObject.AddComponent<Image>().color = new Color(0.10f, 0.16f, 0.24f);
            sponsorSubject = Label("Sponsor Mail Subject", sponsorPanel, sender.font, "", 27,
                new Vector2(0.05f, 0.84f), new Vector2(0.95f, 0.97f), TextAnchor.MiddleLeft);
            sponsorDetail = Label("Sponsor Mail Detail", sponsorPanel, sender.font, "", 20,
                new Vector2(0.05f, 0.60f), new Vector2(0.95f, 0.82f), TextAnchor.MiddleLeft);
            for (int i = 0; i < sponsorChoices.Length; i++)
            {
                int index = i;
                float x = i % 2 == 0 ? 0.05f : 0.51f;
                float y = 0.46f - (i / 2) * 0.17f;
                sponsorChoices[i] = AddButton($"Sign Sponsor Mail Offer {i}", sponsorPanel, sender.font, "",
                    new Vector2(x, y), new Vector2(x + 0.43f, y + 0.14f), () => SignSponsorOffer(index));
            }
            sponsorClaim = AddButton("Claim Sponsor Mail", sponsorPanel, sender.font, "确认领取",
                new Vector2(0.71f, 0.055f), new Vector2(0.95f, 0.18f), ClaimSponsorMail);
        }
    }
}
