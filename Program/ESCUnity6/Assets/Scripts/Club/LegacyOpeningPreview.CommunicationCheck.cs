#if ES2027_STANDALONE_CHECK && UNITY_STANDALONE_WIN && !UNITY_EDITOR
using System;
using System.Collections;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using Group = ESportsClub.Club.LegacyOpeningCommunication;
using Kind = ESportsClub.Club.LegacyOpeningCommunication.OfferKind;
using Resource = ESportsClub.Club.LegacyOpeningCommunication.ResourceKind;
using Status = ESportsClub.Club.LegacyOpeningCommunication.OfferStatus;

namespace ESportsClub.Club
{
    public sealed partial class LegacyOpeningPreview
    {
        private IEnumerable InspectHeroKnowledge(string name, Func<string, IEnumerable> capture, Action<bool, string> require)
        {
            var hits = new System.Collections.Generic.List<RaycastResult>();
            LegacyOpeningHeroUnderstandingHint visible = null;
            var pointer = new PointerEventData(EventSystem.current);
            foreach (var hint in home.GetComponentsInChildren<LegacyOpeningHeroUnderstandingHint>())
            {
                var area = (RectTransform)hint.transform;
                pointer.position = RectTransformUtility.WorldToScreenPoint(area.GetComponentInParent<Canvas>().worldCamera,
                    area.TransformPoint(area.rect.center));
                EventSystem.current.RaycastAll(pointer, hits);
                if (hits.Count == 0 || hits[0].gameObject.GetComponentInParent<LegacyOpeningHeroUnderstandingHint>() != hint)
                    continue;
                visible = hint;
                break;
            }
            require(visible != null, $"No visible hero knowledge icon on {name}.");
            var icon = visible.transform.parent.Find("Hero").GetComponent<Image>();
            ExecuteEvents.Execute(visible.gameObject, pointer, ExecuteEvents.pointerEnterHandler);
            foreach (var step in capture(name)) yield return step;
            var info = home.GetComponentsInChildren<LegacyOpeningMobaHeroDetail>()
                .Single(item => item.name == "Hero Understanding Detail").transform;
            var card = (RectTransform)info;
            var screen = card.GetComponentInParent<Canvas>().worldCamera;
            var corners = new Vector3[4];
            card.GetWorldCorners(corners);
            var min = RectTransformUtility.WorldToScreenPoint(screen, corners[0]);
            var max = RectTransformUtility.WorldToScreenPoint(screen, corners[2]);
            require(icon.sprite != null && info.Find("Understand/Hero/Hero").GetComponent<Image>().sprite == icon.sprite &&
                info.Find("BaseInfo/HeroIcon/productIcon").GetComponent<Image>().sprite == icon.sprite &&
                min.x >= -1 && min.y >= -1 && max.x <= Screen.width + 1 && max.y <= Screen.height + 1 &&
                max.y - min.y >= Screen.height * .42f &&
                Mathf.Min(Mathf.Abs(max.x - pointer.position.x), Mathf.Abs(min.x - pointer.position.x)) <= Screen.width * .08f &&
                info.GetComponentsInChildren<Graphic>().All(g => !g.raycastTarget),
                $"Keep the correct hero visible on screen without intercepting clicks on {name}.");
            foreach (var line in info.GetComponentsInChildren<Text>())
                require(!string.IsNullOrWhiteSpace(line.text) &&
                    line.cachedTextGenerator.characterCountVisible >= line.text.TrimEnd().Length,
                    $"Empty or clipped hero knowledge caption on {name} / {line.name}: {line.text}");
            ExecuteEvents.Execute(visible.gameObject, pointer, ExecuteEvents.pointerExitHandler);
            yield return null;
            require(!info.gameObject.activeInHierarchy, "Hero knowledge must disappear on pointer exit.");
        }

        private const string TradeClubName = "Northwestern Wolves Academy";
        private const string TradeNickname = "WWWWWWWWWW12";

        private IEnumerable InspectOfferMood(LegacyOpeningPlayerDetail profile, int memberId, string stage,
            Action<string> press, Func<string, Button> button, Func<string, IEnumerable> capture, Action<bool, string> require,
            bool browse = false)
        {
            var face = profile.GetComponentInChildren<LegacyOpeningPlayerStatus>().transform.Find("content/emotion")
                .GetComponent<Button>();
            int slot = Array.FindIndex(league.AllPlayerMembers.ToArray(), player => player.Id == memberId);
            bool Focused() => !profile.isActiveAndEnabled && button("Team Relation Member " + slot)
                .transform.Find("Relation Portrait/select").gameObject.activeInHierarchy;
            require(slot >= 0 && face != null && face.IsInteractable(), "The club member's mood must open relationships.");
            ClickStandalone(face);
            foreach (var step in capture(stage + "Relations")) yield return step;
            require(Focused(), "Focus the inspected invitation member, including reserves.");
            if (browse)
            {
                ClickStandalone(home.transform.Find("Btn_UILast").GetComponent<Button>());
                yield return null;
                require(profile.isActiveAndEnabled && button("Close Team Relations") == null,
                    "Back must restore the same invitation and side sheet.");
                ClickStandalone(home.transform.Find("Btn_UINext").GetComponent<Button>());
                yield return null;
                require(Focused(), "Forward must reopen relationships on the same participant.");
            }
            press("Close Team Relations");
            foreach (var step in capture(stage + "Return")) yield return step;
            require(profile.isActiveAndEnabled && face.IsInteractable() && button("Close Team Relations") == null &&
                button("Accept Communication Offer") != null, "Close only relationships and keep the invitation editable.");
        }

        private IEnumerable InspectTradeMember(Group.Offer offer, int index, bool outgoing, bool keepOpen,
            Action<string> press, Func<string, Button> button, Func<string, IEnumerable> capture, Action<bool, string> require)
        {
            string role = outgoing ? "Source" : "Recipient";
            string portrait = $"Inspect Trade {role} {index}";
            var resource = (outgoing ? offer.Requested : offer.Offered)[index];
            var member = league.AllPlayerMembers.Single(player => player.Id == resource.MemberId);
            var scroll = button(portrait).GetComponentInParent<ScrollRect>();
            var position = scroll.content.anchoredPosition;
            long funds = league.Balance;
            float xp = member.Experience;
            bool allowed = button("Accept Communication Offer").IsInteractable();
            press(portrait);
            foreach (var step in capture(role + "Profile")) yield return step;
            var sheet = button("Close Trade Member").transform.parent;
            var profile = sheet.GetComponentInChildren<LegacyOpeningPlayerDetail>();
            var name = sheet.Find("Title/Text").GetComponent<Text>();
            require(name.text == LegacyOpeningCommunicationView.MemberName(member) &&
                name.cachedTextGenerator.characterCountVisible >= name.text.Length &&
                profile.TutorialAbilityTab.IsInteractable() &&
                !profile.GetComponentsInChildren<Button>().Any(b => b.name == "editBtn"),
                "The original trade portrait must open the named player's read-only profile.");
            foreach (var step in InspectOfferMood(profile, member.Id, role, press, button, capture, require)) yield return step;
            ClickStandalone(profile.TutorialAbilityTab);
            foreach (var step in capture(role + "Abilities")) yield return step;
            require(profile.TutorialOverviewTab.IsInteractable(), "Inspect abilities alongside the same trade.");
            if (!keepOpen)
            {
                press("Close Trade Member");
                yield return null;
                require(!sheet.gameObject.activeInHierarchy, "Close only the trade participant's profile.");
            }
            require(offer.Status == Status.Waiting && league.Balance == funds && member.Experience == xp &&
                (outgoing ? offer.Requested : offer.Offered)[index].MemberId == member.Id &&
                button("Accept Communication Offer").IsInteractable() == allowed &&
                Vector2.Distance(scroll.content.anchoredPosition, position) < 1,
                "Inspecting a profile must preserve the scroll, assigned player, resources and acceptance conditions.");
        }

        // Keep a scheduled invitation and its club. Control the mix of resources to cover rare combinations.
        private static void PrepareTradeBundle(LegacyOpeningLeague source, Group.Offer invite, DateTime day,
            bool receiveCash, bool shortfall, Action<bool, string> require)
        {
            var roster = source.EditableRoster(null, null).ToArray();
            var first = receiveCash ? source.PlayerTeam.Members.First(m => m.Experience >= 1) : source.PlayerTeam.Members[0];
            var edits = roster.Select(m => new LegacyOpeningLeague.PlayerEdit(m.Draft.PlayerIdentity)).ToArray();
            int index = Array.FindIndex(roster, m => m.Id == first.Id);
            var original = edits[index];
            edits[index] = new LegacyOpeningLeague.PlayerEdit(TradeNickname, original.FirstName, original.LastName,
                original.Nation, original.CustomFigure);
            source.ApplyCurrentPlayerEdits(roster, edits, out int rejected);
            require(rejected < 0, "Use a valid 12-character trade nickname.");
            int hero = source.DevelopmentRules.GetHeroPool(first.Draft.Development).First().Hero.Id;
            if (!shortfall)
            {
                source.EarnCupPoints(90);
                source.Communication.AddMatchUnderstanding(first.Id, hero, 60);
            }
            var data = source.Communication.Capture();
            var terms = data.offers.Single(row => row.id == invite.Id);
            terms.name = TradeClubName;
            var knowledge = new Group.SavedResource { kind = Resource.HeroUnderstanding, amount = 60, member = first.Id, hero = hero };
            var points = new Group.SavedResource { kind = Resource.CupPoints, amount = 37 };
            var money = new Group.SavedResource { kind = Resource.Money, amount = 12000 };
            var experience = new Group.SavedResource { kind = Resource.Experience, amount = 1, member = first.Id };
            var credit = new Group.SavedResource { kind = Resource.Credit, amount = 2 };
            terms.requested = receiveCash ? new[] { experience, knowledge, points } : new[] { money, knowledge, credit, points };
            terms.offered = receiveCash ? new[] { money } : new[] { experience };
            source.Communication.Restore(data, day);
            require((source.Communication.TradeBlocker(invite.Id, day).Length > 0) == shortfall, "Check the offer's initial cost.");
        }

        private IEnumerable InspectTradeBundle(Group.Offer offer, bool receiveCash, bool shortfall, Action<string> press,
            Func<string, Button> button, Func<string, IEnumerable> capture, Action<bool, string> require)
        {
            var cost = offer.Requested.Single(e => e.Kind == Resource.HeroUnderstanding);
            int knowledge = league.Communication.HeroUnderstanding(cost.MemberId, cost.HeroId);
            int credit = league.Communication.AvailableCredit;
            int points = league.CupPoints;
            long funds = league.Balance;
            var roster = league.PlayerTeam.Members;
            var first = roster.Single(m => m.Id == cost.MemberId);
            int slot = receiveCash ? Array.IndexOf(roster.ToArray(), first) :
                Array.FindIndex(roster.ToArray(), m => m.Id != first.Id && m.Experience < m.Draft.Growth.ExperienceMax);
            int recipient = roster[slot].Id;
            float xp = roster[slot].Experience;
            var panel = home.GetComponentsInChildren<Transform>().Single(t => t.name == "UICommunicationNewTrade");
            var scroll = panel.Find("ScrollView").GetComponent<ScrollRect>();
            var list = scroll.content;
            void Complete(Text line, string target)
            {
                require(line.text.Contains(target) && line.cachedTextGenerator.characterCountVisible >= line.text.Length &&
                    !line.supportRichText, $"Keep the entire trade caption visible: {line.text}");
            }
            Complete(list.Find("In/Title/Text").GetComponent<Text>(), TradeClubName);
            if (!receiveCash)
            {
                press("Change Trade Recipient 0");
                foreach (var step in capture("Chooser")) yield return step;
                var nickname = button("Trade Recipient " + Array.IndexOf(roster.ToArray(), first)).transform.Find("nickname")
                    .GetComponent<Text>();
                Complete(nickname, TradeNickname);
                require(nickname.cachedTextGenerator.lineCount == 1, "Keep the nickname in one row next to the position.");
                press("Trade Recipient " + slot);
                foreach (var step in capture("Selected")) yield return step;
                require(offer.Offered[0].MemberId == recipient, "Only the experience recipient can be changed.");
            }
            scroll.StopMovement();
            scroll.verticalNormalizedPosition = 0;
            foreach (var step in capture("Costs")) yield return step;
            var costs = list.Find("Out");
            var hero = costs.Find("Trade HeroUnderstanding 1");
            Complete(hero.Find("Player/Member/name").GetComponent<Text>(), TradeNickname);
            var cup = costs.Find("Trade CupPoints " + (offer.Requested.Count - 1));
            Complete(cup.Find("Detail/CupPoints/Text").GetComponent<Text>(), "37");
            if (!receiveCash)
                Complete(costs.Find("Trade Credit 2/Detail/Credit/Text").GetComponent<Text>(), "2");
            require(button("Accept Communication Offer").IsInteractable() != shortfall &&
                costs.GetComponentsInChildren<Transform>().Count(t => t.name == "Invalid") == (shortfall ? 2 : 0),
                "Only mark the resources that are missing, including after recipient changes.");
            if (shortfall)
            {
                Complete(hero.Find("Invalid/Text").GetComponent<Text>(), LegacyTitleGameSettings.Localize("理解不足", "Not enough knowledge"));
                Complete(cup.Find("Invalid/Text").GetComponent<Text>(), LegacyTitleGameSettings.Localize("杯赛积分不足", "Not enough cup points"));
            }
            foreach (var step in InspectHeroKnowledge("Given", capture, require)) yield return step;
            require(button("Inspect Trade Source " + (offer.Requested.Count - 1)) == null &&
                button(receiveCash ? "Inspect Trade Recipient 0" : "Inspect Trade Source 0") == null,
                "Money and cup points must not open a player profile.");
            foreach (var step in InspectTradeMember(offer, 1, true, false, press, button, capture, require)) yield return step;
            require(league.Balance == funds && league.CupPoints == points && league.Communication.AvailableCredit == credit &&
                league.Communication.HeroUnderstanding(cost.MemberId, cost.HeroId) == knowledge,
                "Changing recipients and checking an outgoing hero must not spend anything.");
            press(shortfall ? "Decline Communication Offer" : "Accept Communication Offer");
            foreach (var step in capture("Settled")) yield return step;
            require(button("Accept Communication Offer") == null, "A settled bundle cannot be paid twice.");
            press("Acknowledge Trade Result");
            yield return null;
            var restored = recoverySave.Load().Restore().League;
            foreach (var state in new[] { league, restored })
            {
                var saved = state.Communication.Offers.Single(o => o.Id == offer.Id);
                if (shortfall)
                {
                    require(saved.Status == Status.Declined && state.Balance == funds && state.CupPoints == points &&
                        state.Communication.AvailableCredit == credit &&
                        state.Communication.HeroUnderstanding(cost.MemberId, cost.HeroId) == knowledge &&
                        state.PlayerTeam.Members.Single(m => m.Id == recipient).Experience == xp,
                        "Declining a blocked trade must leave both parties' resources untouched.");
                    continue;
                }
                require(saved.Status == Status.Accepted && saved.ClubName == TradeClubName &&
                    state.Balance == funds + (receiveCash ? 12000 : -12000) && state.CupPoints == points - 37 &&
                    state.Communication.AvailableCredit == credit - (receiveCash ? 0 : 2) &&
                    state.Communication.HeroUnderstanding(cost.MemberId, cost.HeroId) == knowledge - 60 &&
                    Mathf.Approximately(state.PlayerTeam.Members.Single(m => m.Id == recipient).Experience,
                        xp + (receiveCash ? -1 : 1)), "Settle each resource on its own side exactly once, including reload.");
            }
        }

        private IEnumerator InspectCommunication(string phase, Action<string> press, Func<string, Button> button,
            Func<string, string> snapshot, Action<bool, string> require)
        {
            bool bundle = phase is "ClubBundle" or "ClubCash" or "ClubShort";
            bool trade = bundle || phase is "ClubKnowledge" or "ClubTrade" or "ClubDecline" or "TradeMail", reuse = phase == "CampRepeat";
            bool letter = phase is "TradeMail" or "TrainMail" or "CampEndMail";
            var config = LegacyOpeningConfig.Load("CHN", LegacyOpeningConfig.Game.MOBA, 2, LegacyOpeningConfig.Finance.Normal);
            var club = new LegacyOpeningLeague.ClubIdentity("Season Test", "Manager", "1_1_1_1_1_1", "CHN", "Zhejiang");
            var source = new LegacyOpeningLeague(config, club, 17729, 1729);
            source.SelectLeague(config.LeagueId);
            source.Settings.SetEmailEnabled(LegacyOpeningSettings.EmailType.Welcome, false);
            if (letter)
            {
                foreach (var type in new[] { LegacyOpeningSettings.EmailType.Communication_Trade,
                    LegacyOpeningSettings.EmailType.Communication_Train, LegacyOpeningSettings.EmailType.QuickTrainingEnd })
                {
                    bool selected = type == (trade ? LegacyOpeningSettings.EmailType.Communication_Trade :
                        phase == "TrainMail" ? LegacyOpeningSettings.EmailType.Communication_Train :
                        LegacyOpeningSettings.EmailType.QuickTrainingEnd);
                    source.Settings.SetEmailEnabled(type, selected);
                    source.Settings.SetEmailAutoConfirmed(type, false);
                }
            }
            source.ConfirmTeam();
            if (reuse)
            {
                var offerTerms = new LegacyOpeningRecruitment.Choice(3, 0, 2, 0, 3);
                for (int i = source.AllPlayerMembers.Count(); i < LegacyOpeningRecruitment.RosterLimit; i++)
                    require(source.Recruitment.Market(source.OpeningDate).Any(candidate =>
                        source.Recruitment.TrySign(candidate, source.OpeningDate, offerTerms)), "Fill the bench for camp selection.");
            }

            // Use actual scheduled requests, including the earlier camp for the repeat test.
            var day = source.OpeningDate;
            Group.Offer invite = null;
            for (int i = 0; i < 35; i++)
            {
                day = day.AddDays(1);
                var arrivals = source.Communication.AdvanceThrough(day);
                if (phase == "ClubKnowledge")
                    invite = arrivals.FirstOrDefault(o => o.Kind == Kind.Trade &&
                        o.Offered.Any(entry => entry.Kind == Resource.HeroUnderstanding && entry.HeroId > 0) &&
                        source.Communication.TradeBlocker(o.Id, day).Length == 0);
                else if (trade)
                    invite = arrivals.FirstOrDefault(o => o.Kind == Kind.Trade &&
                        o.Requested.Any(entry => entry.Kind == Resource.Money) &&
                        o.Offered.Any(entry => entry.Kind == Resource.Experience) &&
                        source.Communication.TradeBlocker(o.Id, day).Length == 0);
                else
                    invite = arrivals.FirstOrDefault(o => o.Kind == Kind.Training);
                if (invite == null) continue;
                if (reuse && source.Communication.PreviousTrainingPlan().Count == 0)
                {
                    var first = source.PlayerTeam.Members.First(m => m.Draft.Endurance >= 14);
                    require(source.Communication.TryAcceptTraining(invite.Id, day, 3,
                        new[] { new Group.TrainingSelection(first.Id, new[] { -1, -2 }) }, out string error), error);
                    invite = null;
                    continue;
                }
                if (!reuse || source.Communication.Offers.Any(o => o.Status == Status.Completed)) break;
            }
            require(invite != null && invite.Status == Status.Waiting, "No pending original club invitation.");
            if (bundle)
                PrepareTradeBundle(source, invite, day, phase == "ClubCash", phase == "ClubShort", require);
            if (phase == "CampEndMail")
            {
                var attendees = source.PlayerTeam.Members.Where(m => source.Communication.TrainingMemberBlocker(m.Id, 3).Length == 0)
                    .Select(m => new Group.TrainingSelection(m.Id, new[] { -1,
                        source.DevelopmentRules.GetHeroPool(m.Draft.Development).First().Hero.Id })).ToArray();
                require(source.Communication.TryAcceptTraining(invite.Id, day, 3, attendees, out string error), error);
                day = invite.CompletesOn;
                source.Communication.AdvanceThrough(day);
                require(invite.Status == Status.Completed && invite.Rewards.Count > 0, "Complete an actual joint camp.");
            }
            string path = Path.Combine(Application.persistentDataPath, $"legacy-opening.{Guid.NewGuid():N}.json");
            File.WriteAllText(path, JsonUtility.ToJson(source.CaptureCheckpoint(day)));
            while (button("Enter Career Game") == null) yield return null;
            yield return null;
            press("Enter Career Game");
            yield return null;
            press("Open Career Manager Mode");
            yield return null;
            press("Continue Latest Career");
            yield return null;
            while (loadingProfile) yield return null;
            require(home != null && league != null && home.CurrentDate == day, "Load the club invitation fixture.");
            if (button("Close Mailbox") != null) press("Close Mailbox");
            yield return null;

            IEnumerable Capture(string stage)
            {
                yield return null;
                Canvas.ForceUpdateCanvases();
                foreach (var step in WaitForScreen(snapshot(phase + stage))) yield return step;
            }

            void Toggle(string id) => ClickStandalone(home.GetComponentsInChildren<Toggle>().Single(t => t.name == id));
            var offer = league.Communication.Offers.Single(o => o.Id == invite.Id);
            if (letter)
            {
                foreach (var step in InspectClubLetter(offer, press, button, Capture, require)) yield return step;
                yield break;
            }
            var players = league.PlayerTeam.Members;
            long cash = league.Balance;
            ClickStandalone(home.GetComponentsInChildren<LegacyOpeningHomeNav>().Single(n =>
                n.name == "communication").GetComponentInChildren<Button>());
            foreach (var step in Capture("Invites")) yield return step;
            if (!trade)
            {
                press("Communication Training");
                foreach (var step in Capture("Training")) yield return step;
            }
            press("Communication Offer 0");
            foreach (var step in Capture("Terms")) yield return step;
            require(offer.IsRead && offer.Status == Status.Waiting && button("Accept Communication Offer") != null,
                "Opening a pending request must mark just that request as read.");
            if (bundle)
            {
                foreach (var step in InspectTradeBundle(offer, phase == "ClubCash", phase == "ClubShort", press, button, Capture, require))
                    yield return step;
            }
            else if (phase == "ClubKnowledge")
            {
                foreach (var step in InspectHeroKnowledge("Hero", Capture, require)) yield return step;
                var gain = offer.Offered.First(r => r.Kind == Resource.HeroUnderstanding);
                int before = league.Communication.HeroUnderstanding(gain.MemberId, gain.HeroId);
                require(league.Balance == cash && offer.Status == Status.Waiting, "Hover must not pay for a trade.");
                press("Accept Communication Offer");
                foreach (var step in Capture("Settled")) yield return step;
                press("Acknowledge Trade Result");
                yield return null;
                var restored = recoverySave.Load().Restore().League;
                require(restored.Communication.Offers.Single(o => o.Id == invite.Id).Status == Status.Accepted &&
                    restored.Communication.HeroUnderstanding(gain.MemberId, gain.HeroId) > before &&
                    restored.Communication.HeroUnderstanding(gain.MemberId, gain.HeroId) ==
                        league.Communication.HeroUnderstanding(gain.MemberId, gain.HeroId),
                    "Keep the traded hero knowledge after recovery.");
            }
            else if (trade)
            {
                int index = Array.FindIndex(offer.Offered.ToArray(), r => r.Kind == Resource.Experience);
                int slot = Array.FindIndex(players.ToArray(), m => m.Id != offer.Offered[index].MemberId &&
                    m.Experience < m.Draft.Growth.ExperienceMax);
                int member = players[slot].Id;
                float xp = players[slot].Experience;
                foreach (var step in InspectTradeMember(offer, index, false, true, press, button, Capture, require)) yield return step;
                press("Change Trade Recipient " + index);
                foreach (var step in Capture("Choose")) yield return step;
                press("Trade Recipient " + slot);
                foreach (var step in Capture("Selected")) yield return step;
                var sheet = button("Close Trade Member").transform.parent;
                require(offer.Offered[index].MemberId == member && league.Balance == cash &&
                    sheet.Find("Title/Text").GetComponent<Text>().text == LegacyOpeningCommunicationView.MemberName(players[slot]) &&
                    sheet.GetComponentInChildren<LegacyOpeningPlayerDetail>().TutorialAbilityTab.IsInteractable() &&
                    recoverySave.Load().Restore().League.Communication.Offers.Single(o => o.Id == invite.Id)
                        .Offered[index].MemberId == member, "Retarget the open profile and save the new recipient before paying.");
                bool decline = phase == "ClubDecline";
                press(decline ? "Decline Communication Offer" : "Accept Communication Offer");
                foreach (var step in Capture("Settled")) yield return step;
                require(button("Accept Communication Offer") == null && button("Close Trade Member") == null &&
                    button("Acknowledge Trade Result") != null,
                    "Show the trade result once, without another payment button.");
                press("Acknowledge Trade Result");
                yield return null;
                var restored = recoverySave.Load().Restore().League;
                var saved = restored.Communication.Offers.Single(o => o.Id == invite.Id);
                require(saved.Offered[index].MemberId == member && restored.Balance == league.Balance &&
                    (decline ? saved.Status == Status.Declined && league.Balance == cash &&
                        restored.PlayerTeam.Members[slot].Experience == xp
                    : saved.Status == Status.Accepted && league.Balance < cash &&
                        restored.PlayerTeam.Members[slot].Experience > xp),
                    "Only signed trades grant experience and debit funds.");
                Debug.Log($"Standalone club trade paid: {cash - league.Balance}, XP {xp} to {restored.PlayerTeam.Members[slot].Experience}.");
            }
            else
            {
                require(!button("Accept Communication Offer").IsInteractable() &&
                    button("Reuse Communication Plan").IsInteractable() == reuse, "Verify availability before picking participants.");
                var plan = league.Communication.PreviousTrainingPlan();
                var player = reuse ? players.Single(m => m.Id == plan.Single().MemberId) : players.First(m => m.Draft.Endurance >= 11);
                int slot = Array.FindIndex(players.ToArray(), m => m.Id == player.Id);
                int stamina = player.Draft.Endurance;
                if (reuse)
                {
                    press("Reuse Communication Plan");
                    foreach (var step in Capture("Reused")) yield return step;
                    foreach (var step in InspectCampParticipants(slot, press, button, Capture, require)) yield return step;
                    press($"Communication Member Heroes {slot} Slot 1");
                    yield return null;
                    press("Cancel Communication Heroes");
                }
                else
                {
                    Toggle("Communication Duration 2");
                    foreach (var step in Capture("SevenDays")) yield return step;
                    Toggle("Communication Duration 1");
                    yield return null;
                    press("Communication Member " + slot);
                    foreach (var step in Capture("Member")) yield return step;
                    press("Communication Member Heroes " + slot);
                    foreach (var step in Capture("Targets")) yield return step;
                    Toggle("Communication Role 1");
                    foreach (var step in Capture("Filtered")) yield return step;
                    Toggle("Communication Role 0");
                    yield return null;
                    press("Communication Hero 0");
                    foreach (var step in Capture("Role")) yield return step;
                    var category = home.GetComponentsInChildren<Transform>().Single(t => t.name == "CharacterDetail");
                    var icon = category.Find("CharacterIcon/Icon").GetComponent<Image>();
                    var name = category.Find("CharacterIcon/Name").GetComponent<Text>();
                    var sidebar = category.GetComponentInParent<ScrollRect>().transform;
                    var top = name.rectTransform.TransformPoint(name.rectTransform.rect.max);
                    var bottom = icon.rectTransform.TransformPoint(icon.rectTransform.rect.min);
                    require(top.y < bottom.y && category.Find("bg").gameObject.activeInHierarchy !=
                        sidebar.Find("bg").gameObject.activeInHierarchy && icon.sprite != null &&
                        icon.sprite == button("Communication Hero 0").transform.Find("CharacterIcon/Icon").GetComponent<Image>().sprite &&
                        name.text.Length > 0 && name.cachedTextGenerator.characterCountVisible >= name.text.Length,
                        "Use the original class backdrop, matching icon and full caption.");
                    press("Communication Hero 1");
                    yield return null;
                    press("Communication Hero 6");
                    foreach (var step in Capture("Three")) yield return step;
                    require(!category.gameObject.activeInHierarchy && sidebar.Find("bg").gameObject.activeInHierarchy,
                        "A specific hero replaces the class detail with its own background.");
                    press("Close Communication Heroes");
                }
                foreach (var step in Capture("Ready")) yield return step;
                require(league.PlayerTeam.Members[slot].Draft.Endurance == stamina, "Changing targets must not charge stamina.");
                press("Accept Communication Offer");
                foreach (var step in Capture("Scheduled")) yield return step;
                var restored = recoverySave.Load().Restore().League;
                var saved = restored.Communication.Offers.Single(o => o.Id == offer.Id);
                int[] expected = reuse ? new[] { player.Id, league.Reserves.Last().Id } : new[] { player.Id };
                require(saved.Status == Status.Active && saved.TrainingDays == (reuse ? 3 : 5) &&
                    saved.MemberIds.SequenceEqual(expected) &&
                    saved.Selections[0].HeroIds.SequenceEqual(reuse ? new[] { -1, -2 } : new[] { -1, -2, league.DevelopmentRules.Champions[0].Id }) &&
                    restored.PlayerTeam.Members[slot].Draft.Endurance == stamina - (reuse ? 7 : 11) &&
                    restored.Balance == cash, "Camp duration, participants, ordered targets and cost must survive reload.");
                Debug.Log($"Standalone joint training: {phase}, {saved.TrainingDays} days, {stamina} to {restored.PlayerTeam.Members[slot].Draft.Endurance}.");
            }
            foreach (var step in Capture("History")) yield return step;
            if (!trade)
            {
                press("Communication Offer 0");
                foreach (var step in Capture("Progress")) yield return step;
                require(button("Accept Communication Offer") == null && button("Reuse Communication Plan") == null &&
                    button("Close Communication Trainee") == null && button("Delete") == null &&
                    button("Communication Member 0")?.IsInteractable() == false &&
                    button("Communication Member Heroes 0").transform.Find("Icon").gameObject.activeInHierarchy,
                    "An active camp cannot be accepted or charged twice.");
                press("Back To Communication Offers");
                yield return null;
            }
            press("Close Club Communication");
            yield return null;
            require(button("Close Club Communication") == null, "Return to the club.");
            if (reuse)
                foreach (var step in InspectCampHistory(offer.Id, press, button, Capture, require)) yield return step;
        }

        private IEnumerable InspectCampParticipants(int slot, Action<string> press, Func<string, Button> button,
            Func<string, IEnumerable> capture, Action<bool, string> require)
        {
            var players = league.AllPlayerMembers.ToArray();
            int last = players.Length - 1;
            Button Card(int index) => button("Communication Member " + index);
            var scroll = Card(slot).GetComponentInParent<ScrollRect>();
            var feedback = home.GetComponentsInChildren<Text>().Single(label => label.name == "Communication Feedback");
            var target = button($"Communication Member Heroes {slot} Slot 1");
            var icon = target.transform.Find("Icon").GetComponent<Image>();
            var original = icon.sprite;
            const string close = "Close Communication Trainee";
            void Pick(int index, bool selected)
            {
                press("Communication Member " + index);
                var frame = button(close).transform.parent;
                string name = LegacyOpeningCommunicationView.MemberName(players[index]);
                string action = selected ? LegacyTitleGameSettings.Localize("已选择", "Selected") :
                    LegacyTitleGameSettings.Localize("已取消选择", "Deselected");
                require(frame.Find("Title/Text").GetComponent<Text>().text == name && feedback.text == $"{action} {name}" &&
                    Card(index).transform.Find("Bg/Selected").gameObject.activeInHierarchy == selected &&
                    frame.GetComponentInChildren<LegacyOpeningPlayerDetail>().TutorialAbilityTab.IsInteractable(),
                    "The side sheet and selection must follow the same participant.");
            }

            Pick(slot, false);
            yield return null;
            require(!button("Accept Communication Offer").IsInteractable() && !target.enabled && !target.IsInteractable() &&
                icon.gameObject.activeInHierarchy && original != null && icon.sprite == original &&
                !icon.transform.Find("Delete").gameObject.activeInHierarchy, "Keep the draft targets on a deselected card.");
            scroll.StopMovement();
            scroll.verticalNormalizedPosition = 0;
            yield return null;
            Pick(last, true);
            foreach (var step in capture("Bench")) yield return step;
            var profile = button(close).transform.parent.GetComponentInChildren<LegacyOpeningPlayerDetail>();
            foreach (var step in InspectOfferMood(profile, players[last].Id, "Bench", press, button, capture, require, browse: true))
                yield return step;
            require(scroll.verticalNormalizedPosition < .01f && Card(last).transform.Find("Bg/Selected").gameObject.activeInHierarchy &&
                !target.IsInteractable() && icon.sprite == original && button("Accept Communication Offer").IsInteractable(),
                "Preserve the selected reserve, scroll position and the unselected starter's target across relationships.");
            ClickStandalone(profile.TutorialAbilityTab);
            yield return null;
            require(profile.TutorialOverviewTab.IsInteractable(), "Inspect the reserve's abilities before confirming.");
            press(close);
            yield return null;
            require(button(close) == null && scroll.verticalNormalizedPosition < .01f &&
                Card(last).transform.Find("Bg/Selected").gameObject.activeInHierarchy, "Closing the profile keeps the last row selected.");
            scroll.verticalNormalizedPosition = 1;
            yield return null;
            Pick(slot, true);
            foreach (var step in capture("Reselected")) yield return step;
            require(target.enabled && target.IsInteractable() && icon.sprite == original &&
                Card(last).transform.Find("Bg/Selected").gameObject.activeSelf,
                "Reselect the starter with the original plan and leave the reserve selected.");
        }

        private IEnumerable InspectCampHistory(int offerId, Action<string> press, Func<string, Button> button,
            Func<string, IEnumerable> capture, Action<bool, string> require)
        {
            // Change the roster only on a detached copy. The second home has no save handler.
            var state = recoverySave.Load().Restore().League;
            var offer = state.Communication.Offers.Single(item => item.Id == offerId);
            var finish = offer.CompletesOn;
            state.Communication.AdvanceThrough(finish);
            int slot = Array.FindIndex(state.PlayerTeam.Members.ToArray(), player => player.Id == offer.MemberIds[0]);
            var first = state.PlayerTeam.Members[slot];
            var reserve = state.Reserves.Single(player => player.Id == offer.MemberIds[1]);
            require(state.TryStartReserve(reserve, slot) &&
                state.TryTerminatePlayer(first, finish, state.ContractAt(first, finish).Penalty),
                "Replace the first attendee after training ends.");
            state = JsonUtility.FromJson<LegacyOpeningSave.Checkpoint>(JsonUtility.ToJson(state.CaptureCheckpoint(finish))).Restore().League;
            home.gameObject.SetActive(false);
            var review = Instantiate(homePrefab, transform, false);
            review.Show(state, finish);
            yield return null;
            if (button("Close Mailbox") != null) press("Close Mailbox");
            yield return null;
            ClickStandalone(review.GetComponentsInChildren<LegacyOpeningHomeNav>().Single(nav =>
                nav.name == "communication").GetComponentInChildren<Button>());
            yield return null;
            press("Communication Training");
            yield return null;
            var completed = state.Communication.Offers.Single(item => item.Id == offerId && item.Status == Status.Completed);
            var row = review.GetComponentsInChildren<Text>().Single(label => label.name == "TextTime" &&
                label.text == LegacyOpeningCommunicationView.StatusText(completed)).transform.parent;
            ClickStandalone(row.GetComponentsInChildren<Button>().Single(control =>
                control.name.StartsWith("Communication Offer ", StringComparison.Ordinal)));
            foreach (var step in capture("FormerParticipant")) yield return step;
            var former = button("Communication Member 0");
            var current = button("Communication Member 1");
            var departed = former.transform.Find("Former Trainee").GetComponent<Text>();
            string firstName = LegacyOpeningCommunicationView.MemberName(first);
            string report = review.GetComponentsInChildren<Text>().Single(label => label.name == "Communication Results").text;
            require(!former.IsInteractable() && !current.IsInteractable() && button("Close Communication Trainee") == null &&
                former.transform.Find("Person/nickName").GetComponent<Text>().text == firstName &&
                report.StartsWith(firstName, StringComparison.Ordinal) &&
                departed.gameObject.activeInHierarchy && departed.text == LegacyTitleGameSettings.Localize("已离队", "Left the club") &&
                !former.transform.Find("Training Stamina").gameObject.activeSelf &&
                current.transform.Find("Person/nickName").GetComponent<Text>().text == LegacyOpeningCommunicationView.MemberName(reserve) &&
                button("Communication Member Heroes 0").transform.Find("Icon").gameObject.activeInHierarchy &&
                !button("Communication Member Heroes 1").transform.Find("Icon").gameObject.activeInHierarchy,
                "Preserve the signed order, former identity and targets without attaching them to the new starter.");
            press("Back To Communication Offers");
            yield return null;
            press("Close Club Communication");
            review.gameObject.SetActive(false);
            Destroy(review.gameObject);
            home.gameObject.SetActive(true);
        }
    }
}
#endif
