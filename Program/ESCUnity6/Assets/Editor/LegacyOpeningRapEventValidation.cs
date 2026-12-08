using System;
using System.Collections;
using System.Linq;
using System.Reflection;
using ESportsClub.Club;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace ESportsClub.Editor
{
    internal static partial class LegacyOpeningRegularSeasonValidation
    {
        private const string RapEventId = "MemberRAPSongTooMuchEvent";

        internal static IEnumerator ValidateRapMemberEventMail()
        {
            var (league, day, notice) = FindRapMemberEvent();
            int member = (int)ReadRegionalCup(notice, "MemberId");
            var player = EventMember(league, member);
            float[] before = player.Draft.Abilities.ToArray();
            var (pending, _) = Reload(league, day);
            var model = ReadRegionalCup(pending, "MemberEvents");
            var received = RegionalCupItems(InvokeRegionalCup(model, "Visible", day)).Single();
            int replySeed = (int)ReadRegionalCup(received, "ReplySeed");
            int ability = new System.Random(replySeed).Next() % before.Length;
            string[] originalNames = { "单杀", "团战", "发育", "意识", "判断" };
            Require(player.Draft.Growth.Traits.Contains(14) && EventMember(pending, member).Draft.Abilities.SequenceEqual(before) &&
                (bool)ReadRegionalCup(pending, "MandatoryClubMailPending") &&
                InvokeRegionalCup(ReadRegionalCup(pending, "Training"), "GetActive", member) == null &&
                replySeed == (int)ReadRegionalCup(notice, "ReplySeed"),
                "The real rap trait must trigger without a training plan, save the pending seed and leave abilities untouched.");

            var canvas = new GameObject("Rap Event Test Canvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
            canvas.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.GetComponent<CanvasScaler>().uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            canvas.GetComponent<CanvasScaler>().referenceResolution = new Vector2(1920, 1080);
            var mailbox = Object.Instantiate(Resources.Load<LegacyOpeningMailbox>("UI/Club/mailbox"), canvas.transform, false);
            try
            {
                mailbox.Show(pending, day);
                yield return null;
                Canvas.ForceUpdateCanvases();
                var paper = (RectTransform)ReadRegionalCup(mailbox, "memberEventPaper");
                var choices = paper.Find("Viewport/Content_Event/Choices");
                var confirm = choices.Find("0").GetComponent<Button>();
                var preview = confirm.transform.Find("Content").GetComponent<Text>();
                string anticipated = originalNames[ability] + "    -0.25";
                Require(confirm.IsInteractable() && confirm.image.sprite != null &&
                    confirm.transform.Find("Title").GetComponent<Text>().text == "确定" &&
                    !choices.Find("1").gameObject.activeSelf && !choices.Find("2").gameObject.activeSelf &&
                    preview.text == anticipated &&
                    ((Text)ReadRegionalCup(mailbox, "sharedSubject")).text == "队员最在说唱中投入了太多精力" &&
                    EventMember(pending, member).Draft.Abilities.SequenceEqual(before),
                    "The original single confirmation card must preview the exact seeded attribute without applying it.");
                mailbox.Show(pending, day);
                Require(preview.text == anticipated && (bool)ReadRegionalCup(pending, "MandatoryClubMailPending"),
                    "Opening or reading the mail cannot reroll the preview or acknowledge the required reply.");

                confirm.onClick.Invoke();
                confirm.onClick.Invoke();
                var expected = (float[])before.Clone();
                expected[ability] = Math.Clamp(expected[ability] - 0.25f, 0f, 100f);
                Require(EventMember(pending, member).Draft.Abilities.SequenceEqual(expected) &&
                    !(bool)ReadRegionalCup(pending, "MandatoryClubMailPending") && choices.Find("Cover").gameObject.activeSelf,
                    "Only the confirmed attribute must drop once, with the original response cover.");
                var (settled, _) = Reload(pending, day);
                Require(EventMember(settled, member).Draft.Abilities.SequenceEqual(expected),
                    "Loading an answered mail must not reduce the chosen attribute twice.");
                mailbox.Show(settled, day);
                Require(preview.text == anticipated && confirm.transform.Find("Select").gameObject.activeSelf &&
                    !confirm.IsInteractable(), "The answered card must restore the same preview and selected marker.");
                VerifyRapEventCooldown(settled, member, day);
            }
            finally
            {
                Object.Destroy(canvas);
            }
            Debug.Log("Original Rap Event Play Mode passed: trait-only trigger, single original reply, saved preview, exact attribute effect, and 35-day cutoff.");
        }

        private static (LegacyOpeningLeague League, DateTime Day, object Notice) FindRapMemberEvent()
        {
            var config = LegacyOpeningConfig.Load("CHN", LegacyOpeningConfig.Game.MOBA, 2, LegacyOpeningConfig.Finance.Normal);
            var identity = new LegacyOpeningLeague.ClubIdentity("Rap Event Test", "Manager", "1_1_1_1_1_1", "CHN", "Zhejiang");
            for (int seed = 17729; seed < 17785; seed++)
            {
                var league = new LegacyOpeningLeague(config, identity, seed, 38467);
                league.SelectLeague(config.LeagueId);
                league.Settings.SetEmailEnabled(LegacyOpeningSettings.EmailType.Welcome, false);
                league.ConfirmTeam();
                if (!((LegacyOpeningLeague.LeagueTeam)ReadRegionalCup(league, "PlayerTeam")).Members
                    .Any(member => member.Draft.Growth.Traits.Contains(14)))
                    continue;
                object model = ReadRegionalCup(league, "MemberEvents");
                for (int elapsed = 1; elapsed <= 40; elapsed++)
                {
                    DateTime day = league.OpeningDate.AddDays(elapsed);
                    InvokeRegionalCup(model, "AdvanceThrough", day);
                    var entries = RegionalCupItems(InvokeRegionalCup(model, "Visible", day)).ToArray();
                    if (entries.Length != 1)
                    {
                        if (entries.Length > 1)
                            break;
                        continue;
                    }
                    var notice = entries[0];
                    int member = (int)ReadRegionalCup(notice, "MemberId");
                    if ((string)ReadRegionalCup(notice, "EventId") == RapEventId &&
                        Enumerable.Range(1, 35).Any(offset => RapRoll(model, member, day.AddDays(offset)) <= 0.03f))
                        return (league, day, notice);
                    break;
                }
            }
            throw new InvalidOperationException("No original rap trait fixture produced a trigger and a later roll covered by cooldown.");
        }

        private static void VerifyRapEventCooldown(LegacyOpeningLeague league, int member, DateTime day)
        {
            var model = ReadRegionalCup(league, "MemberEvents");
            object[] PlayerNotices() => RegionalCupItems(ReadRegionalCup(InvokeRegionalCup(model, "Capture"), "notices"))
                .Where(item => (int)ReadRegionalCup(item, "member") == member && (string)ReadRegionalCup(item, "eventId") == RapEventId)
                .ToArray();
            var next = Enumerable.Range(36, 500).Select(offset => day.AddDays(offset))
                .First(date => RapRoll(model, member, date) <= 0.03f);
            InvokeRegionalCup(model, "AdvanceThrough", next.AddDays(-1));
            Require(PlayerNotices().Length == 1, "Restored original per-member cooldown must suppress otherwise successful rolls for 35 days.");
            InvokeRegionalCup(model, "AdvanceThrough", next);
            Require(PlayerNotices().Length == 2 && (long)ReadRegionalCup(PlayerNotices()[1], "dayTicks") == next.Ticks,
                "The first successful roll after the original cooldown must deliver the next letter.");
        }

        private static float RapRoll(object model, int member, DateTime day)
        {
            var draw = model.GetType().GetMethod("Draw", BindingFlags.Instance | BindingFlags.NonPublic);
            return (float)draw.Invoke(model, new object[] { member, 14, day });
        }
    }
}
