#if ES2027_STANDALONE_CHECK && UNITY_STANDALONE_WIN && !UNITY_EDITOR
using System;
using System.Collections;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using Offer = ESportsClub.Club.LegacyOpeningCommunication.Offer;
using Kind = ESportsClub.Club.LegacyOpeningCommunication.ResourceKind;
using Status = ESportsClub.Club.LegacyOpeningCommunication.OfferStatus;

namespace ESportsClub.Club
{
    public sealed partial class LegacyOpeningPreview
    {
        private IEnumerable InspectClubLetter(Offer offer, Action<string> press, Func<string, Button> button,
            Func<string, IEnumerable> capture, Action<bool, string> require)
        {
            long balance = league.Balance;
            var nav = home.GetComponentsInChildren<LegacyOpeningHomeNav>().Single(n => n.name == "email");
            ClickStandalone(nav.GetComponentInChildren<Button>());
            yield return null;
            foreach (var step in capture("Inbox")) yield return step;
            var letters = home.GetComponentsInChildren<LegacyOpeningMailGroup>(true)
                .Where(g => g.HasMail && g.Row.gameObject.activeInHierarchy).ToArray();
            var group = letters.SingleOrDefault(g => offer.Status == Status.Completed
                ? g.Subject == LegacyTitleGameSettings.Localize("集训成果", "Joint training results")
                : g.From == offer.ClubName);
            require(group != null, $"Missing club invitation {offer.Id} for {offer.ClubName}. " +
                $"Mailbox open: {button("Close Mailbox") != null}, enabled: {league.Communication.IsMailVisible(offer)}, " +
                $"result: {league.Communication.IsCompletionMailVisible(offer)}. " +
                string.Join(", ", letters.Select(g => g.From + " " + g.Subject)));
            ClickStandalone(group.Row.GetComponent<Button>());
            foreach (var step in capture("Letter")) yield return step;
            Offer Saved() => recoverySave.Load().Restore().League.Communication.Offers.Single(o => o.Id == offer.Id);
            var pending = button("Acknowledge Social Mail");
            require(pending != null && pending.IsInteractable() && league.Balance == balance,
                "Reading a club letter leaves the response and funds untouched.");
            if (offer.Status == Status.Completed)
            {
                var paper = GameObject.Find("Content_QuickTrainingEndResult").transform;
                var totals = GameObject.Find("Joint Training Totals").GetComponent<Text>();
                require(totals.text.Contains(offer.MemberIds.Count.ToString()) &&
                    totals.cachedTextGenerator.characterCountVisible >= totals.text.Replace("\n", "").Length,
                    "Keep the headcount and total rewards visible alongside the individual rows.");
                var exp = paper.Find("Exp/Mask0");
                var skill = paper.Find("SkillItem/Mask0");
                require(offer.IsCompletionRead && !offer.IsCompletionAcknowledged && offer.MemberIds.Count >= 2 &&
                    offer.Rewards.Any(r => r.Kind == Kind.HeroUnderstanding), "A completed camp must contain individual gains.");
                for (int index = 0; index < offer.MemberIds.Count; index++)
                {
                    int id = offer.MemberIds[index];
                    var player = league.AllPlayerMembers.Single(m => m.Id == id);
                    var row = exp.Find("Camp Member " + index);
                    var changes = offer.Rewards.Where(r => r.MemberId == id).ToArray();
                    float xp = changes.Where(r => r.Kind == Kind.Experience).Sum(r => r.Amount);
                    require(row.Find("name").GetComponent<Text>().text == player.Draft.PlayerIdentity.Nickname &&
                        row.Find("UISizeBar/expBar").GetComponent<Text>().text.EndsWith($"+{xp:0.##}") &&
                        row.Find("UISizeBar/UIbarBG").childCount == Mathf.CeilToInt(player.Draft.Growth.ExperienceMax) &&
                        row.Find("UISizeBar/UIbarFront").childCount == Mathf.CeilToInt(player.Experience),
                        "Each XP row must come from the persisted camp rewards.");
                    var gains = skill.Find("Camp Member " + index).Cast<Transform>()
                        .Where(t => t.name.StartsWith("Hero") && t.gameObject.activeSelf).ToArray();
                    require(gains.Select(t => t.Find("Number").GetComponent<Text>().text).SequenceEqual(
                        changes.Where(r => r.Kind == Kind.HeroUnderstanding).Select(r => $"+{r.Amount:0.##}")) &&
                        gains.All(t => t.Find("Hero").GetComponent<Image>().sprite != null),
                        "Show each credited target with its portrait and exact amount.");
                }
                var report = paper.GetComponentInParent<ScrollRect>();
                report.OnScroll(new UnityEngine.EventSystems.PointerEventData(UnityEngine.EventSystems.EventSystem.current)
                    { scrollDelta = new Vector2(0, -12) });
                foreach (var step in capture("LastMember")) yield return step;
                var last = (RectTransform)skill.Find("Camp Member " + (offer.MemberIds.Count - 1));
                Vector2 bottom = report.viewport.InverseTransformPoint(last.TransformPoint(last.rect.min));
                require(bottom.y >= report.viewport.rect.yMin - 1, "Scroll the last member fully above the footer.");
                report.OnScroll(new UnityEngine.EventSystems.PointerEventData(UnityEngine.EventSystems.EventSystem.current)
                    { scrollDelta = new Vector2(0, 12) });
                yield return null;
                var fold = paper.Find("Exp/title0/Button").GetComponent<Button>();
                ClickStandalone(fold);
                foreach (var step in capture("Knowledge")) yield return step;
                foreach (var step in InspectHeroKnowledge("Hero", capture, require)) yield return step;
                require(!exp.gameObject.activeSelf && skill.gameObject.activeSelf, "Collapse the experience section only.");
                ClickStandalone(fold);
                yield return null;
                var amounts = league.AllPlayerMembers.Select(m => m.Experience).ToArray();
                press("Acknowledge Social Mail");
                foreach (var step in capture("Confirmed")) yield return step;
                var state = recoverySave.Load().Restore().League;
                require(Saved().IsCompletionAcknowledged && !button("Acknowledged Communication Mail").IsInteractable() &&
                    amounts.SequenceEqual(state.AllPlayerMembers.Select(m => m.Experience)) &&
                    state.Communication.Offers.Single(o => o.Id == offer.Id).Rewards.Count == offer.Rewards.Count &&
                    state.Balance == balance, "Acknowledge once without awarding a second time.");
            }
            else
            {
                var sender = GameObject.Find("Request Sender Club")?.transform.Find("name");
                require(sender != null && !sender.gameObject.activeSelf && sender.GetComponent<Button>() == null,
                    "Use the partner badge without adding a second link to the sender header.");
                var details = button("View Communication Offer From Mail");
                if (offer.Kind == LegacyOpeningCommunication.OfferKind.Training)
                {
                    var mail = details.GetComponentInParent<LegacyOpeningMailbox>();
                    var label = details.transform.parent.Find("ClubIcon/name").GetComponent<Text>();
                    var team = league.DirectTransferSellers(home.CurrentDate).First(entry => entry.Team.ClubId == offer.ClubId).Team;
                    int unread = league.UnreadMailCount;
                    require(mail != null && label.text == offer.ClubName && label.cachedTextGenerator.characterCountVisible >= label.text.Length,
                        "Show the inviting club's complete name on the request.");
                    foreach (var step in InspectClubLink(label, team.Id, press, button, capture, require, "InvitingClub", mail))
                        yield return step;
                    require(mail.GetComponent<CanvasGroup>() is { alpha: 1f, interactable: true, blocksRaycasts: true } &&
                        button("View Communication Offer From Mail") == details && details.IsInteractable() &&
                        button("Acknowledge Social Mail") == pending && pending.IsInteractable() &&
                        offer.IsRead && !offer.IsDeferred && offer.Status == Status.Waiting &&
                        league.UnreadMailCount == unread && league.Balance == balance,
                        "Return to the same unanswered training invitation with the inbox restored.");
                }
                else
                {
                    var name = details.transform.parent.Find("BlueTeam/name");
                    require(!name.gameObject.activeSelf && name.GetComponent<Button>() == null,
                        "Keep the original trade request's hidden team label inactive.");
                }
                press("View Communication Offer From Mail");
                foreach (var step in capture("Details")) yield return step;
                require(button("Close Club Communication") != null && button("Close Mailbox") == null &&
                    offer.Status == Status.Waiting && !offer.IsDeferred, "Inspect this offer without answering.");
                if (offer.Kind == LegacyOpeningCommunication.OfferKind.Trade)
                {
                    int index = Array.FindIndex(offer.Offered.ToArray(), item => item.Kind == Kind.Experience);
                    foreach (var step in InspectTradeMember(offer, index, false, false, press, button, capture, require))
                        yield return step;
                }
                press("Close Club Communication");
                foreach (var step in capture("Back")) yield return step;
                require(button("View Communication Offer From Mail") != null && button("Close Mailbox") != null &&
                    offer.Status == Status.Waiting && !offer.IsDeferred, "Return to the original unanswered request.");
                press("Acknowledge Social Mail");
                foreach (var step in capture("Deferred")) yield return step;
                var saved = Saved();
                require(saved.IsDeferred && saved.Status == Status.Waiting &&
                    !button("Acknowledged Communication Mail").IsInteractable() &&
                    button("View Communication Offer From Mail").IsInteractable(), "Defer without losing access to details.");
                press("Decline Communication From Mail");
                foreach (var step in capture("Declined")) yield return step;
                var state = recoverySave.Load().Restore().League;
                require(state.Communication.Offers.Single(o => o.Id == offer.Id).Status == Status.Declined &&
                    button("Decline Communication From Mail") == null && state.Balance == balance &&
                    !button("Acknowledged Communication Mail").IsInteractable(), "Save a single refusal with no charge.");
            }
            press("Close Mailbox");
            yield return null;
        }
    }
}
#endif
