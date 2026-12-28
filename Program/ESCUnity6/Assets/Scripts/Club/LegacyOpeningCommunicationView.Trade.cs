using System;
using System.Collections.Generic;
using System.Linq;
using static ESportsClub.Club.LegacyTitleGameSettings;
using UnityEngine;
using UnityEngine.UI;
using static ESportsClub.Club.LegacyOpeningBusinessView;
using static ESportsClub.Club.LegacyOpeningScheduleView;
using static ESportsClub.Club.LegacyOpeningSocialPanel;
using Member = ESportsClub.Club.LegacyOpeningLeague.LeagueMember;
using Offer = ESportsClub.Club.LegacyOpeningCommunication.Offer;
using Status = ESportsClub.Club.LegacyOpeningCommunication.OfferStatus;
using Resource = ESportsClub.Club.LegacyOpeningCommunication.Resource;
using ResourceKind = ESportsClub.Club.LegacyOpeningCommunication.ResourceKind;

namespace ESportsClub.Club
{
    internal sealed partial class LegacyOpeningCommunicationView
    {
        private readonly List<RectTransform> tradeRows = new();
        private RectTransform tradeContent, picker;
        private Button acceptTrade, refuseTrade, backTrade;
        private Text tradeFeedback, tradeTerms;

        private void SetupTrade()
        {
            tradeContent = tradePanel.Find("ScrollView").GetComponent<ScrollRect>().content;
            tradeContent.GetComponent<VerticalLayoutGroup>().enabled = false;
            tradeContent.GetComponent<ContentSizeFitter>().enabled = false;
            tradeContent.Find("Content").gameObject.SetActive(false);
            tradeContent.Find("Empty").gameObject.SetActive(false);
            tradeTerms = Copy(tradePanel, "Time/Image/TimeText");
            tradeTerms.name = "Communication Terms";
            acceptTrade = Wire(tradePanel.Find("BtnAgree"), "Accept Communication Offer", AcceptOffer);
            refuseTrade = Wire(tradePanel.Find("BtnRefuse"), "Decline Communication Offer", DeclineOffer);
            backTrade = Wire(tradePanel.Find("BtnCancel"), "Back To Communication Offers", () => SelectOffer(null));
            tradeFeedback = Label("Communication Feedback", tradePanel, font, "", 18, Vector2.zero, Vector2.one,
                TextAnchor.MiddleLeft);
            Place(tradeFeedback.transform, 25, 810, 470, 48);
            picker = Rect("Trade Recipients", tradePanel, new Vector2(0, 0), new Vector2(1, 0.934f));
            Wire(picker, picker.name, () => picker.gameObject.SetActive(false)).image.color = new Color(0, 0, 0, 0.62f);
            picker.gameObject.SetActive(false);
        }

        private void ShowTrade(Offer offer)
        {
            picker.gameObject.SetActive(false);
            foreach (var row in tradeRows)
            {
                row.gameObject.SetActive(false);
                UnityEngine.Object.Destroy(row.gameObject);
            }
            tradeRows.Clear();
            var other = OfferTeam(offer);
            var ours = league.PlayerTeam;
            bool waiting = offer.Status == Status.Waiting;
            tradeTerms.text = StatusText(offer);
            Caption(backTrade).text = Localize("返回", "Back");
            Caption(refuseTrade).text = Localize("拒绝", "Decline");
            Caption(acceptTrade).text = Localize("接受", "Accept");
            acceptTrade.gameObject.SetActive(waiting);
            refuseTrade.gameObject.SetActive(waiting);
            tradeFeedback.text = waiting ? league.Communication.TradeBlocker(offer.Id, day) : "";
            acceptTrade.interactable = tradeFeedback.text.Length == 0;
            float top = 0;
            void Group(bool outgoing, IReadOnlyList<Resource> items)
            {
                var section = tradeContent.Find(outgoing ? "Out" : "In");
                Place(section, 17, top, 1036, 64 + items.Count * 128);
                Copy(section, "Title/Text").text = outgoing ? Localize("我方给出", "We give") :
                    Localize($"{offer.ClubName} 给出", $"We receive from {offer.ClubName}");
                ShowClub(section.Find("Title/clubicon"), outgoing ? ours : other,
                    outgoing ? ours.Name : offer.ClubName);
                for (int i = 0; i < items.Count; i++)
                {
                    var item = items[i];
                    var row = Clone(tradeContent.Find("Content/Item"), section, $"Trade {item.Kind} {i}");
                    tradeRows.Add(row);
                    Place(row, 0, 64 + 128 * i, 1035, 128);
                    row.Find("Invalid").gameObject.SetActive(outgoing && waiting && !league.Communication.Afford(item));
                    row.Find("AI/Member").gameObject.SetActive(false);
                    ShowClub(row.Find("AI/clubicon"), other, offer.ClubName);
                    var player = row.Find("Player");
                    player.Find("BtnMember").gameObject.SetActive(false);
                    var member = Roster().FirstOrDefault(m => m.Id == item.MemberId);
                    player.Find("clubicon").gameObject.SetActive(member == null);
                    if (member == null)
                        ShowClub(player.Find("clubicon"), ours, ours.Name);
                    var person = player.Find("Member");
                    person.gameObject.SetActive(member != null);
                    if (member != null)
                    {
                        LegacyOpeningTeamBuildingView.ShowPortrait(person, member);
                        Copy(person, "name").text = MemberName(member);
                        person.Find("position").gameObject.SetActive(false);
                        person.Find("overall").gameObject.SetActive(false);
                        person.Find("Morale").gameObject.SetActive(false);
                    }
                    var change = player.Find("BtnChange");
                    change.gameObject.SetActive(!outgoing && waiting && item.MemberId > 0);
                    if (change.gameObject.activeSelf)
                    {
                        int index = i;
                        Wire(change, $"Change Trade Recipient {index}", () => ChooseRecipient(offer, index));
                    }
                    var detail = row.Find("Detail");
                    detail.Find("To").localEulerAngles = new Vector3(0, 0, outgoing ? 90 : 270);
                    string kind = item.Kind switch
                    {
                        ResourceKind.Experience => "Exp",
                        ResourceKind.HeroUnderstanding => "Hero",
                        _ => item.Kind.ToString()
                    };
                    foreach (string key in new[] { "Money", "Exp", "Credit", "CupPoints", "Hero" })
                        detail.Find(key).gameObject.SetActive(key == kind);
                    var resource = detail.Find(kind);
                    if (kind == "Hero")
                    {
                        resource.Find("Hero").GetComponent<Image>().sprite = TargetIcon(item.HeroId);
                        Copy(resource, "Text").text = TargetName(item.HeroId);
                        Copy(resource, "Number").text = $"×{item.Amount:0}";
                        resource.Find("Hint").gameObject.SetActive(false);
                    }
                    else
                    {
                        if (kind == "Exp")
                            Copy(resource, "EXP").text = Localize("经验", "XP");
                        Copy(resource, "Text").text = kind == "Money" ? FormatMoney((long)item.Amount) : $"×{item.Amount:0.##}";
                    }
                }
                top += 64 + items.Count * 128;
            }
            Group(true, offer.Requested);
            Group(false, offer.Offered);
            SetHeight(tradeContent, top + 10);
        }

        private void ChooseRecipient(Offer offer, int index)
        {
            foreach (Transform child in picker)
            {
                child.gameObject.SetActive(false);
                UnityEngine.Object.Destroy(child.gameObject);
            }
            var roster = Roster();
            var list = Clone(tradeContent.Find("Content/PlayerSelect"), picker, "PlayerSelect");
            list.GetComponent<VerticalLayoutGroup>().enabled = false;
            list.GetComponent<ContentSizeFitter>().enabled = false;
            int rows = Math.Min(12, roster.Length);
            int columns = Mathf.CeilToInt(roster.Length / (float)Math.Max(1, rows));
            Place(list, (1095 - columns * 255) / 2f, (810 - rows * 46) / 2f, columns * 255, rows * 46);
            var template = list.Find("nickname");
            template.gameObject.SetActive(false);
            for (int i = 0; i < roster.Length; i++)
            {
                var member = roster[i];
                var button = Clone(template, list, $"Trade Recipient {i}");
                Place(button, i / rows * 255 + 5, i % rows * 46, 245, 45);
                Copy(button, "nickname").text = MemberName(member);
                var item = offer.Offered[index];
                Copy(button, "position").text = item.Kind == ResourceKind.Experience
                    ? Localize($"经验 {member.Experience:0.#}", $"{member.Experience:0.#} XP")
                    : $"{league.Communication.HeroUnderstanding(member.Id, item.HeroId)}/1000";
                Wire(button, button.name, () =>
                {
                    if (league.Communication.TryChooseTradeRecipient(offer.Id, day, index, member.Id))
                        changed();
                    Refresh();
                }).interactable = item.MemberId != member.Id;
            }
            picker.gameObject.SetActive(true);
        }
    }
}
