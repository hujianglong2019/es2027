using System;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using static ESportsClub.Club.LegacyTitleGameSettings;
using Email = ESportsClub.Club.LegacyOpeningSettings.EmailType;
using Offer = ESportsClub.Club.LegacyOpeningCommunication.Offer;
using Status = ESportsClub.Club.LegacyOpeningCommunication.OfferStatus;
using ResourceKind = ESportsClub.Club.LegacyOpeningCommunication.ResourceKind;
using View = ESportsClub.Club.LegacyOpeningCommunicationView;

namespace ESportsClub.Club
{
    public sealed partial class LegacyOpeningMailbox
    {
        private readonly LegacyOpeningHeroUnderstandingHint.Popup mailKnowledge = new();
        // UIEmail itself is the narrow inbox, while its paper extends across the home.
        private RectTransform KnowledgeLayer => (RectTransform)transform.parent;
        private RectTransform communicationPaper;
        private ScrollRect communicationScroll;
        private Button communicationConfirm, communicationDecline;
        private Offer mailOffer;
        private RectTransform requestBadge;
        private bool showingCampResult;

        private void HideCommunicationLetter()
        {
            mailOffer = null;
            if (requestBadge != null)
            {
                senderPortrait.enabled = true;
                requestBadge.gameObject.SetActive(false);
                Destroy(requestBadge.gameObject);
                requestBadge = null;
            }
            if (communicationPaper == null) return;
            communicationPaper.gameObject.SetActive(false);
            Destroy(communicationPaper.gameObject);
            communicationPaper = null;
            communicationScroll = null;
            communicationConfirm = communicationDecline = null;
        }

        private void ShowCommunicationLetter(Offer offer, bool result)
        {
            HideCommunicationLetter();
            mailOffer = offer;
            showingCampResult = result;
            communicationPaper = CreateMailPaper("Club Communication Letter");
            bool training = showingSocial.Key.Type == Email.Communication_Train;
            string key = result ? "quick_training" : training ? "train_request" : "trade_request";
            string name = result ? "Content_QuickTrainingEndResult" : training ? "Content_TrainRequest" : "Content_TradeRequest";
            communicationScroll = CreateClubLetterScroll(communicationPaper, key, name);
            var content = communicationScroll.content;
            communicationConfirm = CreateFinanceMailConfirmation(communicationPaper, "Acknowledge Social Mail", () =>
            {
                if (offer != mailOffer || showingSocial?.Acknowledge?.Invoke() != true) return;
                RefreshCommunicationActions();
                SocialNoticeChanged?.Invoke();
            });
            if (result)
                ShowTrainingGains(content, offer);
            else
                ShowCommunicationRequest(content, offer, training);
            RefreshCommunicationActions();
            LayoutRebuilder.ForceRebuildLayoutImmediate(content);
            communicationScroll.verticalNormalizedPosition = 1;
        }

        internal void RefreshCommunicationLetter()
        {
            if (mailOffer != null && showingSocial?.OfferId == mailOffer.Id)
                ShowCommunicationLetter(mailOffer, showingCampResult);
        }

        private void RefreshCommunicationActions()
        {
            if (mailOffer == null || showingSocial?.OfferId != mailOffer.Id) return;
            bool waiting = mailOffer.Status == Status.Waiting && currentDate.Date < mailOffer.ExpiresOn;
            bool pending = showingCampResult ? !mailOffer.IsCompletionAcknowledged : waiting && !mailOffer.IsDeferred;
            SetFinanceMailConfirmation(communicationConfirm, pending);
            communicationConfirm.name = pending ? "Acknowledge Social Mail" : "Acknowledged Communication Mail";
            if (!showingCampResult)
            {
                communicationConfirm.transform.GetChild(0).GetComponent<Text>().text = waiting
                    ? pending ? Localize("稍后处理", "Decide later") : Localize("已暂缓", "Deferred")
                    : View.StatusLabel(mailOffer.Status);
                communicationDecline.gameObject.SetActive(waiting);
                communicationDecline.interactable = waiting;
            }
            socialGroups[showingSocial.Key].SetReadState(showingSocial.IsRead(), selected: true);
            RefreshUnreadCount();
        }

        private ScrollRect CreateClubLetterScroll(RectTransform paper, string key, string name)
        {
            var viewport = new GameObject("Club Letter Viewport", typeof(RectTransform), typeof(RectMask2D))
                .GetComponent<RectTransform>();
            viewport.SetParent(paper, false);
            FitBody(viewport);
            var scroll = paper.gameObject.AddComponent<ScrollRect>();
            scroll.viewport = viewport;
            scroll.horizontal = false;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 35;
            var content = (RectTransform)LegacyOpeningCareerMenu.Instantiate("UI/Club/mail_content_" + key,
                viewport, name, sender.font).transform;
            scroll.content = content;
            if (content.TryGetComponent<ContentSizeFitter>(out var fitter)) fitter.enabled = false;
            if (content.TryGetComponent<LayoutGroup>(out var layout)) layout.enabled = false;
            content.anchorMin = content.anchorMax = content.pivot = new Vector2(.5f, 1);
            content.anchoredPosition = Vector2.zero;
            content.gameObject.SetActive(true);
            return scroll;
        }

        private static Text ClubLetterText(Transform parent, string path, string value, int minimum = 13)
        {
            var label = parent.Find(path).GetComponent<Text>();
            label.gameObject.SetActive(true);
            label.supportRichText = false;
            label.text = value;
            label.resizeTextMaxSize = Math.Max(minimum, label.fontSize);
            label.resizeTextMinSize = minimum;
            label.resizeTextForBestFit = true;
            return label;
        }

        private static void PlaceLetterRow(RectTransform row, float y, float height)
        {
            row.anchorMin = row.anchorMax = row.pivot = new Vector2(.5f, 1);
            row.sizeDelta = new Vector2(1030, height);
            row.anchoredPosition = new Vector2(0, -y);
            row.gameObject.SetActive(true);
        }

        private void ShowCommunicationRequest(RectTransform content, Offer offer, bool training)
        {
            foreach (Transform child in content) child.gameObject.SetActive(false);
            content.sizeDelta = new Vector2(1055, 205);
            var intro = ClubLetterText(content, "Content", training
                ? Localize("有俱乐部邀请我方选手参加集训。", "A club has invited our players to train together.")
                : Localize("有俱乐部向我方发起商谈。", "A club has sent us a trade request."));
            PlaceLetterRow(intro.rectTransform, 0, 60);
            var row = (RectTransform)content.Find(training ? "Request" : "Item");
            PlaceLetterRow(row, 65, 100);
            var badge = row.Find(training ? "ClubIcon" : "BlueTeam");
            var partner = View.ShowOfferClub(league, badge, offer);
            badge.Find("name").gameObject.SetActive(training);
            senderPortrait.enabled = false;
            requestBadge = Instantiate((RectTransform)badge, senderPortrait.transform, false);
            requestBadge.name = "Request Sender Club";
            requestBadge.Find("name").gameObject.SetActive(false);
            requestBadge.anchorMin = requestBadge.anchorMax = requestBadge.pivot = new Vector2(.5f, .5f);
            requestBadge.anchoredPosition = Vector2.zero;
            requestBadge.localScale = Vector3.one * (98f / Mathf.Max(1, requestBadge.rect.width));
            foreach (var icon in requestBadge.GetComponentsInChildren<Graphic>()) icon.raycastTarget = false;
            if (training)
            {
                // Only Content_TrainRequest exposes UIClubIcon's ai_club label. Keep the sender copy inert.
                if (partner != null)
                    BindMailClub(badge.GetComponent<LegacyClubBadgeView>(), partner.Id);
                ClubLetterText(row, "Text", Localize("集训重点", "Training focus"));
                ClubLetterText(row, "TextContent", View.TrainingFocus(offer));
            }
            else
                ClubLetterText(row, "TextTitle", Localize($"{offer.ClubName} 发起了商谈", $"Trade request from {offer.ClubName}"));
            ClubLetterText(row, "TextTime", View.StatusText(offer));
            var details = row.Find("Button").GetComponent<Button>();
            details.name = "View Communication Offer From Mail";
            details.gameObject.SetActive(true);
            details.targetGraphic.raycastTarget = true;
            details.GetComponentInChildren<Text>(true).text = Localize("查看详情", "View details");
            details.onClick.AddListener(() =>
            {
                if (offer == mailOffer) SocialOfferRequested?.Invoke(offer.Id);
            });
            communicationDecline = Instantiate(communicationConfirm, communicationConfirm.transform.parent, false);
            communicationDecline.name = "Decline Communication From Mail";
            communicationDecline.image.color = new Color32(211, 80, 93, 255);
            communicationDecline.onClick = new Button.ButtonClickedEvent();
            var rect = (RectTransform)communicationDecline.transform;
            rect.anchoredPosition -= new Vector2(rect.rect.width + 18, 0);
            communicationDecline.transform.GetChild(0).GetComponent<Text>().text = Localize("拒绝", "Decline");
            communicationDecline.transform.GetChild(1).gameObject.SetActive(false);
            communicationDecline.onClick.AddListener(() =>
            {
                if (offer != mailOffer || !league.Communication.TryDecline(offer.Id, currentDate, out _)) return;
                ClubLetterText(row, "TextTime", View.StatusText(offer));
                RefreshCommunicationActions();
                SocialNoticeChanged?.Invoke();
            });
        }

        private void ShowTrainingGains(RectTransform content, Offer offer)
        {
            var totals = LegacyOpeningScheduleView.Label("Joint Training Totals", communicationConfirm.transform.parent,
                sender.font, showingSocial.Body, 17, new Vector2(.01f, 0), new Vector2(.80f, 1), TextAnchor.MiddleLeft);
            totals.supportRichText = false;
            totals.raycastTarget = false;
            totals.resizeTextMinSize = 13;
            totals.resizeTextMaxSize = 17;
            totals.resizeTextForBestFit = true;
            View.ShowOfferClub(league, content.Find("Text/ClubIcon"), offer);
            ClubLetterText(content, "Text/Text", Localize($"与{offer.ClubName}的集训结束了，以下是本次集训的成果。",
                $"Training with {offer.ClubName} is complete. Here are the results."));
            var exp = (RectTransform)content.Find("Exp");
            var skills = (RectTransform)content.Find("SkillItem");
            var members = offer.MemberIds;
            for (int i = 0; i < members.Count; i++)
            {
                int id = members[i];
                var member = league.AllPlayerMembers.FirstOrDefault(m => m.Id == id);
                string nickname = View.MemberName(member, id);
                var rewards = offer.Rewards.Where(entry => entry.MemberId == id).ToArray();
                float xp = rewards.Where(entry => entry.Kind == ResourceKind.Experience).Sum(entry => entry.Amount);
                var row = ResultRow(exp, i, 40);
                ClubLetterText(row, "name", nickname);
                var bar = row.Find("UISizeBar");
                bar.gameObject.SetActive(member != null);
                row.Find("None").gameObject.SetActive(member == null);
                if (member != null)
                {
                    LegacyRosterExperienceBar.BindOriginal(bar).ShowGain(member.Experience, member.Draft.Growth.ExperienceMax, xp);
                    var amount = ClubLetterText(bar, "expBar", Localize($"经验 +{xp:0.##}", $"XP +{xp:0.##}"));
                    amount.rectTransform.sizeDelta = new Vector2(122, 30);
                    amount.rectTransform.anchoredPosition = new Vector2(-51, 0);
                    amount.alignment = TextAnchor.MiddleRight;
                }
                else
                    ClubLetterText(row, "None", $"+{xp:0.##}");
                row = ResultRow(skills, i, 60);
                ClubLetterText(row, "name", nickname);
                row.Find("Detail").gameObject.SetActive(false);
                var changes = rewards.Where(entry => entry.Kind == ResourceKind.HeroUnderstanding).ToArray();
                ClubLetterText(row, "None", Localize("无", "None")).gameObject.SetActive(changes.Length == 0);
                var sample = (RectTransform)row.Find("Hero");
                sample.gameObject.SetActive(false);
                for (int j = 0; j < changes.Length; j++)
                {
                    var token = Instantiate(sample, row, false);
                    token.anchoredPosition = new Vector2(421 - 192 * (changes.Length - j - 1), 0);
                    token.gameObject.SetActive(true);
                    int target = changes[j].HeroId;
                    mailKnowledge.Bind(token, KnowledgeLayer, league.DevelopmentRules, target);
                    var icon = token.Find("Hero").GetComponent<Image>();
                    var champion = league.DevelopmentRules;
                    if (target < 0)
                        icon.sprite = ResearchArt?.SkillClassIcon(LegacyOpeningCommunication.TrainingRole(-target));
                    else if (champion.ContainsChampion(target))
                        icon.sprite = LegacyRosterPortraits.ResolveHero(champion.GetChampion(target).Image);
                    else
                        icon.sprite = null;
                    icon.enabled = icon.sprite != null;
                    string title = target < 0 ? View.Role(-target) : CampHeroName(target);
                    var label = ClubLetterText(token, "Text", title, 11);
                    label.rectTransform.anchoredPosition = new Vector2(4, 10);
                    label.rectTransform.sizeDelta = new Vector2(73, 22);
                    ClubLetterText(token, "Number", $"+{changes[j].Amount:0.##}");
                }
            }

            void Arrange()
            {
                float y = 85;
                foreach (var section in new[] { exp, skills })
                {
                    bool expanded = section.Find("Mask0").gameObject.activeSelf;
                    int height = expanded ? members.Count * (section == exp ? 40 : 60) : 0;
                    section.anchoredPosition = new Vector2(0, -y);
                    section.sizeDelta = new Vector2(1030, 36 + height);
                    ((RectTransform)section.Find("Mask0")).sizeDelta = new Vector2(1030, height);
                    var arrow = (RectTransform)section.Find("title0/Button/Image");
                    arrow.anchorMin = arrow.anchorMax = arrow.pivot = new Vector2(.5f, .5f);
                    arrow.anchoredPosition = Vector2.zero;
                    arrow.localEulerAngles = new Vector3(0, 0, expanded ? 0 : 90);
                    y += height + 41;
                }
                content.sizeDelta = new Vector2(1055, y);
                communicationScroll.StopMovement();
                communicationScroll.verticalNormalizedPosition = 1;
            }
            void Toggle(RectTransform part, string title)
            {
                ClubLetterText(part, "title0/Text", title);
                var body = part.Find("Mask0").gameObject;
                body.SetActive(true);
                var button = part.Find("title0/Button").GetComponent<Button>();
                button.targetGraphic.raycastTarget = true;
                button.onClick.AddListener(() =>
                {
                    if (offer != mailOffer) return;
                    body.SetActive(!body.activeSelf);
                    Arrange();
                });
            }
            Toggle(exp, Localize("经验", "Experience"));
            Toggle(skills, Localize("英雄理解", "Hero knowledge"));
            Arrange();
        }

        private string CampHeroName(int id)
        {
            if (!league.DevelopmentRules.ContainsChampion(id)) return Localize($"英雄 {id}", $"Hero {id}");
            string key = league.DevelopmentRules.GetChampion(id).NameKey;
            return LegacyMobaEnglish.Resolve(key, ResearchArt?.Localize(key) ?? key);
        }

        private static RectTransform ResultRow(RectTransform section, int index, int height)
        {
            var mask = (RectTransform)section.Find("Mask0");
            if (mask.TryGetComponent<LayoutGroup>(out var layout)) layout.enabled = false;
            if (mask.TryGetComponent<ContentSizeFitter>(out var fitter)) fitter.enabled = false;
            var template = (RectTransform)mask.Find("Item");
            template.gameObject.SetActive(false);
            var row = Instantiate(template, mask, false);
            row.name = "Camp Member " + index;
            PlaceLetterRow(row, height * index, height);
            return row;
        }
    }
}
