using System;
using System.Collections;
using System.Linq;
using ESportsClub.Club;
using UnityEngine;
using UnityEngine.UI;
using Member = ESportsClub.Club.LegacyOpeningLeague.LeagueMember;
using Object = UnityEngine.Object;

namespace ESportsClub.Editor
{
    internal static partial class LegacyOpeningRegularSeasonValidation
    {
        internal static IEnumerator ValidateTrainingMemberEventMail()
        {
            var (league, day, notice) = FindOriginalTrainingEvent(trait: 3, "MemberDiligentEvent");
            int memberId = (int)ReadRegionalCup(notice, "MemberId");
            var (restored, _) = Reload(league, day);
            object model = ReadRegionalCup(restored, "MemberEvents");
            var waiting = RegionalCupItems(InvokeRegionalCup(model, "Visible", day)).Single();
            Require((bool)ReadRegionalCup(waiting, "Pending") && (bool)ReadRegionalCup(restored, "MandatoryClubMailPending") &&
                (int)ReadRegionalCup(restored, "UnreadMailCount") == 1,
                "An actual trait/day roll must save an unread, mandatory original event.");

            var canvas = new GameObject("Member Event Test Canvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
            canvas.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.GetComponent<CanvasScaler>().uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            canvas.GetComponent<CanvasScaler>().referenceResolution = new Vector2(1920, 1080);
            var mailbox = Object.Instantiate(Resources.Load<LegacyOpeningMailbox>("UI/Club/mailbox"), canvas.transform, false);
            try
            {
                mailbox.Show(restored, day);
                yield return null;
                Canvas.ForceUpdateCanvases();
                var paper = (RectTransform)ReadRegionalCup(mailbox, "memberEventPaper");
                var content = paper.Find("Viewport/Content_Event");
                var choice = content.Find("Choices/1").GetComponent<Button>();
                var refuse = content.Find("Choices/0").GetComponent<Button>();
                var selected = choice.transform.Find("Select").gameObject;
                var cover = content.Find("Choices/Cover").gameObject;
                Require(paper.gameObject.activeInHierarchy && choice.image.sprite != null &&
                    refuse.transform.Find("Title").GetComponent<Text>().text == "拒绝" &&
                    choice.transform.Find("Title").GetComponent<Text>().text == "同意" &&
                    choice.transform.Find("Content").GetComponent<Text>().text.Contains("训练效果变为1.5倍") &&
                    content.Find("Content").GetComponent<Text>().text.Contains((string)ReadRegionalCup(waiting, "MemberName")) &&
                    ((Text)ReadRegionalCup(mailbox, "sharedSubject")).text == "队员提出要加强特训强度" &&
                    ((Text)ReadRegionalCup(mailbox, "sender")).text.EndsWith(":俱乐部秘书-幻月", StringComparison.Ordinal) &&
                    ((Image)ReadRegionalCup(mailbox, "senderPortrait")).sprite.name == "secretary_1" &&
                    !content.Find("Choices/2").gameObject.activeSelf && !cover.activeSelf && !selected.activeSelf,
                    "The original Content_Event artwork, options, readable text and shared header must show the real player letter.");
                int endurance = EventMember(restored, memberId).Draft.Endurance;
                Require(endurance >= 2 && (bool)ReadRegionalCup(waiting, "IsRead") &&
                    (bool)ReadRegionalCup(restored, "MandatoryClubMailPending"),
                    "Reading a member event must not allow advancing before replying.");
                choice.onClick.Invoke();
                choice.onClick.Invoke();
                Require(EventMember(restored, memberId).Draft.Endurance == endurance - 2 &&
                    EventTrainingMultiplier(restored, memberId) == 1.5f && selected.activeSelf && cover.activeSelf &&
                    !(bool)ReadRegionalCup(restored, "MandatoryClubMailPending"),
                    "Original confirmation must consume endurance once, set the running plan multiplier and lock the card.");

                var (afterReply, _) = Reload(restored, day);
                var archive = RegionalCupItems(InvokeRegionalCup(ReadRegionalCup(afterReply, "MemberEvents"), "Visible", day)).Single();
                Require((int)ReadRegionalCup(archive, "Selected") == 1 &&
                    EventMember(afterReply, memberId).Draft.Endurance == endurance - 2 &&
                    EventTrainingMultiplier(afterReply, memberId) == 1.5f &&
                    !(bool)ReadRegionalCup(afterReply, "MandatoryClubMailPending"),
                    "Reload must preserve the reply and exact active course effects without applying either again.");
                mailbox.Show(afterReply, day);
                Require(selected.activeSelf && cover.activeSelf && !choice.IsInteractable(),
                    "Reopened original mail must retain its selection mark and response cover.");

                object controlModel = ReadRegionalCup(league, "MemberEvents");
                Require((bool)InvokeRegionalCup(controlModel, "TryRespond", notice, 0) &&
                    EventTrainingMultiplier(league, memberId) == 1f, "Refusing the diligent request leaves the course unmodified.");
                var after = day.AddDays(1);
                float baseAbility = EventMember(league, memberId).Draft.Abilities[0];
                InvokeRegionalCup(ReadRegionalCup(afterReply, "Training"), "AdvanceThrough", after);
                InvokeRegionalCup(ReadRegionalCup(league, "Training"), "AdvanceThrough", after);
                float normal = EventMember(league, memberId).Draft.Abilities[0] - baseAbility;
                float increased = EventMember(afterReply, memberId).Draft.Abilities[0] - baseAbility;
                Require(normal > 0f && Math.Abs(increased - normal * 1.5f) < 0.00002f,
                    "The restored choice multiplier must change the actual next daily growth by the configured factor.");
            }
            finally
            {
                Object.Destroy(canvas);
            }

            var (master, masterDay, masterNotice) = FindOriginalTrainingEvent(trait: 4, "MemberTrainingMasterEvent");
            object masterEvents = ReadRegionalCup(master, "MemberEvents");
            object relations = ReadRegionalCup(master, "TeamRelations");
            int masterId = (int)ReadRegionalCup(masterNotice, "MemberId");
            float morale = (float)InvokeRegionalCup(relations, "GetMorale", masterId);
            Require((bool)InvokeRegionalCup(masterEvents, "TryRespond", masterNotice, 0) &&
                (float)InvokeRegionalCup(relations, "GetMorale", masterId) == morale - 2f &&
                EventTrainingMultiplier(master, masterId) == 1f,
                "The original training master refusal applies only its two-point morale consequence.");
            var (loadedMaster, _) = Reload(master, masterDay);
            Require((float)InvokeRegionalCup(ReadRegionalCup(loadedMaster, "TeamRelations"), "GetMorale", masterId) == morale - 2f,
                "The original refusal outcome is preserved in the actual club morale state.");
            Debug.Log("Original Member Event Play Mode passed: authentic trait chances, original Content_Event art and replies, real player effects and checkpoint replay.");
        }

        private static (LegacyOpeningLeague League, DateTime Day, object Notice) FindOriginalTrainingEvent(int trait, string eventId)
        {
            var config = LegacyOpeningConfig.Load("CHN", LegacyOpeningConfig.Game.MOBA, 2, LegacyOpeningConfig.Finance.Normal);
            var club = new LegacyOpeningLeague.ClubIdentity("Event Test", "Manager", "1_1_1_1_1_1", "CHN", "Zhejiang");
            for (int seed = 17729; seed < 17785; seed++)
            {
                var league = new LegacyOpeningLeague(config, club, seed, 38467);
                league.SelectLeague(config.LeagueId);
                league.Settings.SetEmailEnabled(LegacyOpeningSettings.EmailType.Welcome, false);
                league.ConfirmTeam();
                var players = ((LegacyOpeningLeague.LeagueTeam)ReadRegionalCup(league, "PlayerTeam")).Members;
                object training = ReadRegionalCup(league, "Training");
                var start = league.OpeningDate;
                var player = players.FirstOrDefault(member => member.Draft.Growth.Traits.Contains(trait) &&
                    member.Draft.PlayerIdentity.BirthDate.Year >= start.Year - 24 &&
                    member.Draft.Abilities[0] < 90f && member.Draft.Potential - member.Draft.Abilities.Sum() > 10f);
                if (player == null || !(bool)InvokeRegionalCup(training, "TryStart", player.Id, 10101, false, start))
                    continue;
                object model = ReadRegionalCup(league, "MemberEvents");
                for (int elapsed = 1; elapsed <= 5; elapsed++)
                {
                    var day = start.AddDays(elapsed);
                    InvokeRegionalCup(training, "AdvanceThrough", day);
                    InvokeRegionalCup(model, "AdvanceThrough", day);
                    var notices = RegionalCupItems(InvokeRegionalCup(model, "Visible", day)).ToArray();
                    if (notices.Length == 1 && (string)ReadRegionalCup(notices[0], "EventId") == eventId)
                        return (league, day, notices[0]);
                    if (notices.Length != 0)
                        break;
                }
            }
            throw new InvalidOperationException($"The actual course and original trait did not generate {eventId}.");
        }

        private static Member EventMember(LegacyOpeningLeague league, int memberId) =>
            ((LegacyOpeningLeague.LeagueTeam)ReadRegionalCup(league, "PlayerTeam")).Members.Single(member => member.Id == memberId);

        private static float EventTrainingMultiplier(LegacyOpeningLeague league, int member) =>
            (float)ReadRegionalCup(InvokeRegionalCup(ReadRegionalCup(league, "Training"), "GetActive", member), "EventMultiplier");
    }
}
