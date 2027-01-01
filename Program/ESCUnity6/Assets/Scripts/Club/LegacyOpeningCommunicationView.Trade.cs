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
        private readonly LegacyOpeningHeroUnderstandingHint.Popup tradeKnowledge = new();
        private RectTransform tradeContent, picker;
        private Button acceptTrade, refuseTrade, backTrade;
        private Text tradeFeedback, tradeTerms;
        private int? inspectedRecipient;

        private GameObject tradeResult;
        private Text tradeResultText;
        private Button acknowledgeTrade;

        private void SetupTradeResult()
        {
            tradeResult = LegacyOpeningCareerMenu.Instantiate("Title/dialog", root, "Communication Result", font);
            var shade = tradeResult.GetComponent<Image>();
            shade.enabled = shade.raycastTarget = true;
            shade.color = new Color(0, 0, 0, .15f);
            var box = tradeResult.transform.Find("Animation");
            box.Find("title").gameObject.SetActive(false);
            box.Find("Image (1)").gameObject.SetActive(false);
            box.Find("btn/btnCancel").gameObject.SetActive(false);
            tradeResultText = Copy(box, "content");
            tradeResultText.name = "Communication Result Text";
            tradeResultText.alignment = TextAnchor.MiddleLeft;
            acknowledgeTrade = LegacyOpeningCareerMenu.Bind(box, "btn/btnConfirm", "Acknowledge Trade Result",
                () => tradeResult.SetActive(false));
            ((RectTransform)acknowledgeTrade.transform).anchoredPosition = Vector2.zero;
            tradeResult.SetActive(false);
        }

        private void ShowTradeResult(bool agreed)
        {
            tradeResultText.text = agreed ? Localize("交易成功", "Trade completed.") : Localize("已拒绝交易", "Trade declined.");
            Caption(acknowledgeTrade).text = Localize("确定", "OK");
            tradeResult.transform.SetAsLastSibling();
            tradeResult.SetActive(true);
            LegacyOpeningModalBackdrop.Show(tradeResult.transform, .88f);
        }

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
            Wire(picker, picker.name, () => picker.gameObject.SetActive(false)).image.color = Color.clear;
            SetupTradeResult();
            picker.gameObject.SetActive(false);
        }

        private static string MissingResource(Resource item, Member member)
        {
            if (item.MemberId > 0 && member == null)
                return Localize("选手已离队", "Player left");
            return item.Kind switch
            {
                ResourceKind.Money => Localize("资金不足", "Not enough funds"),
                ResourceKind.Experience => Localize("经验不足", "Not enough XP"),
                ResourceKind.HeroUnderstanding => Localize("理解不足", "Not enough knowledge"),
                ResourceKind.Credit => Localize("信用币不足", "Not enough credits"),
                ResourceKind.CupPoints => Localize("杯赛积分不足", "Not enough cup points"),
                _ => Localize("条件不满足", "Unavailable")
            };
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
                    row.Find("AI/Member").gameObject.SetActive(false);
                    ShowClub(row.Find("AI/clubicon"), other, offer.ClubName);
                    var player = row.Find("Player");
                    int index = i;
                    var portrait = player.Find("BtnMember");
                    var member = Roster().FirstOrDefault(m => m.Id == item.MemberId);
                    portrait.gameObject.SetActive(member != null);
                    var invalid = row.Find("Invalid");
                    invalid.gameObject.SetActive(outgoing && waiting && !league.Communication.Afford(item));
                    if (invalid.gameObject.activeSelf)
                    {
                        // Keep the original red marker, but allow inspecting the hero underneath.
                        invalid.Find("Image").GetComponent<Image>().raycastTarget = false;
                        Copy(invalid, "Text").text = MissingResource(item, member);
                    }
                    player.Find("clubicon").gameObject.SetActive(member == null);
                    if (member == null)
                        ShowClub(player.Find("clubicon"), ours, ours.Name);
                    var person = player.Find("Member");
                    person.gameObject.SetActive(member != null);
                    if (member != null)
                    {
                        LegacyOpeningTeamBuildingView.ShowPortrait(person, member);
                        var name = Copy(person, "name");
                        name.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, 166);
                        name.rectTransform.anchoredPosition += new Vector2(10, 0);
                        name.text = MemberName(member);
                        Copy(person, "position").text = LegacyOpeningCoachView.TrainingPositionName(member.Draft.Positions[0]);
                        LegacyOpeningScoutSearchView.Stars(person.Find("overall"),
                            member.Draft.GetOverallRating(league.RatingMagnification));
                        LegacyOpeningPlayerStatus.ApplyMorale(person.Find("Morale").GetComponent<Image>(),
                            league.TeamRelations.GetMorale(member.Id));
                        // The original transparent button covers the portrait only. The
                        // adjacent BtnChange redirects incoming XP or knowledge separately.
                        string side = outgoing ? "Source" : "Recipient";
                        Wire(portrait, $"Inspect Trade {side} {index}", () =>
                        {
                            if (!portrait.gameObject.activeInHierarchy || picker.gameObject.activeSelf || Selected != offer)
                                return;
                            tradeContent.GetComponentInParent<ScrollRect>().StopMovement();
                            inspectedRecipient = outgoing ? null : index;
                            ShowOfferMember(member);
                        });
                    }
                    var change = player.Find("BtnChange");
                    change.gameObject.SetActive(!outgoing && waiting && item.MemberId > 0);
                    if (change.gameObject.activeSelf)
                        Wire(change, $"Change Trade Recipient {index}", () => ChooseRecipient(offer, index, change));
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
                        tradeKnowledge.Bind(resource, root, league.DevelopmentRules, item.HeroId);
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
            Group(false, offer.Offered);
            Group(true, offer.Requested);
            SetHeight(tradeContent, top + 10);
        }

        private void ChooseRecipient(Offer offer, int index, Transform change)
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
            picker.gameObject.SetActive(true);
            Vector2 point = picker.InverseTransformPoint(change.position);
            const int columnWidth = 330;
            float width = columns * columnWidth, height = rows * 38 + 8;
            float x = Mathf.Clamp(point.x - picker.rect.xMin + 35 - width, 0, Mathf.Max(0, picker.rect.width - width));
            float y = Mathf.Clamp(picker.rect.yMax - point.y - 15, 0, Mathf.Max(0, picker.rect.height - height));
            Place(list, x, y, width, height);
            var template = list.Find("nickname");
            template.gameObject.SetActive(false);
            for (int i = 0; i < roster.Length; i++)
            {
                var member = roster[i];
                var button = Clone(template, list, $"Trade Recipient {i}");
                Place(button, i / rows * columnWidth + 5, 5 + i % rows * 38, columnWidth - 10, 35);
                var nickname = Copy(button, "nickname");
                Place(nickname.transform, 6, 0, 184, 35);
                nickname.text = MemberName(member);
                var item = offer.Offered[index];
                var position = Copy(button, "position");
                Place(position.transform, 196, 0, 118, 35);
                position.text = LegacyOpeningCoachView.TrainingPositionName(member.Draft.Positions[0]);
                if (item.MemberId == member.Id)
                    position.color = nickname.color = new Color(.64f, .9f, .27f);
                Wire(button, button.name, () =>
                {
                    bool applied = league.Communication.TryChooseTradeRecipient(offer.Id, day, index, member.Id);
                    if (applied)
                        changed();
                    Refresh();
                    if (applied && inspectedRecipient == index && memberWindow != null && memberWindow.gameObject.activeInHierarchy)
                        ShowOfferMember(member);
                }).interactable = item.MemberId != member.Id;
            }
        }
    }
}
