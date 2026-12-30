using System;
using System.Collections;
using System.Linq;
using System.Reflection;
using ESportsClub.Club;
using UnityEngine;
using UnityEngine.UI;
using Member = ESportsClub.Club.LegacyOpeningLeague.LeagueMember;
using Object = UnityEngine.Object;

namespace ESportsClub.Editor
{
    internal static partial class LegacyOpeningRegularSeasonValidation
    {
        internal static IEnumerator ValidatePotential()
        {
            var league = CreateLeague();
            var day = league.OpeningDate.AddDays(1);
            Member[] Members(LegacyOpeningLeague state) =>
                ((IEnumerable)ReadRegionalCup(state, "AllPlayerMembers")).Cast<Member>().ToArray();
            var initial = Members(league);
            Debug.Log("Opening potential targets " + string.Join(" / ", initial.Select(item =>
                item.Id + " " + item.Draft.Potential + " " + string.Join(",", item.Draft.Growth.PotentialGoals.Select(g => g.ClaimId + "@" + g.Target)))));
            var member = initial.FirstOrDefault(item => item.Draft.Growth.PotentialGoals.Count > 0 &&
                item.Draft.Growth.PotentialGoals[0].ClaimId is > 0 &&
                item.Draft.Growth.PotentialGoals[^1].Target > item.Draft.Potential);
            Require(member != null, "Expected an opening player with a challenge and room for growth.");
            int id = member.Id;
            Member Current(LegacyOpeningLeague state) => Members(state).Single(item => item.Id == id);
            object Training(LegacyOpeningLeague state) => ReadRegionalCup(state, "Training");
            object Entry(LegacyOpeningLeague state) => InvokeRegionalCup(Training(state), "PotentialFor", id);
            string Stage(LegacyOpeningLeague state) => ReadRegionalCup(Entry(state), "stage").ToString();
            bool Answer(LegacyOpeningLeague state, object offer, string choice, DateTime date) =>
                (bool)InvokeRegionalCup(Training(state), "ReplyPotential", id, offer,
                    Enum.Parse(Training(state).GetType().GetNestedType("PotentialChoice", BindingFlags.NonPublic), choice), date);

            var skills = member.Draft.Abilities.ToArray();
            skills[0] += member.Draft.Potential - skills.Sum() + .01f;
            InvokeRegionalCup(league, "ReplaceTrainingMember", member, member.Experience, skills, member.Draft.Endurance);
            InvokeRegionalCup(league, "AdvanceManagementDay", day);
            Require(Stage(league) == "Offered", "A day at the ability ceiling should offer a challenge.");
            (league, _) = Reload(league, day);
            var pending = Entry(league);
            Require(Stage(league) == "Offered", "Pending offer did not survive reopening.");
            var (fixedBranch, _) = Reload(league, day);
            int before = Current(fixedBranch).Draft.Potential;
            int available = member.Draft.Growth.PotentialGoals[^1].Target - before;
            Require(Answer(fixedBranch, pending, "Fixed", day) && !Answer(fixedBranch, pending, "Fixed", day),
                "Fixed gain should be paid once.");
            (fixedBranch, _) = Reload(fixedBranch, day);
            Require(Stage(fixedBranch) == "Closed" && Current(fixedBranch).Draft.Potential == before + (int)(available * .33f),
                "The fixed award uses the final goal and must survive reload.");
            var (declined, _) = Reload(league, day);
            Require(Answer(declined, pending, "Decline", day) && !Answer(declined, pending, "Challenge", day),
                "Declining a challenge must be final.");
            (declined, _) = Reload(declined, day);
            Require(Stage(declined) == "Closed" && Current(declined).Draft.Potential == before,
                "Declining must not change the skill cap.");

            var preview = Object.FindFirstObjectByType<LegacyOpeningPreview>();
            typeof(LegacyOpeningPreview).GetField("league", Internal).SetValue(preview, league);
            InvokeRegionalCup(preview, "OpenHome", day);
            yield return null;
            var home = preview.GetComponentInChildren<LegacyOpeningHomeView>();
            void Click(string name)
            {
                var button = CareerButton(home, name);
                Require(button != null && button.IsInteractable(), "Pending potential UI needs " + name);
                button.onClick.Invoke();
            }
            Click("Advice Dialogue " + id);
            float timeout = Time.realtimeSinceStartup + 18;
            while (CareerButton(home, "Player Dialogue Reply 0") == null && Time.realtimeSinceStartup < timeout)
                yield return null;
            Require(CareerButton(home, "Player Dialogue Reply 2") != null, "All three original choices must be visible.");
            Click("Player Dialogue Reply 0");
            timeout = Time.realtimeSinceStartup + 18;
            while (CareerButton(home, "Confirm Player Dialogue") == null && Time.realtimeSinceStartup < timeout)
                yield return null;
            Click("Confirm Player Dialogue");
            yield return null;
            Click("Close Team Member");
            yield return null;
            Require(CareerButton(home, "Close Mailbox") == null && CareerButton(home, "Advice Potential " + id) != null,
                "Closing the accepted challenge should return to club advice, without opening mail.");
            Require(Stage(league) == "Active" && !Answer(league, pending, "Fixed", day),
                "Accepting the challenge must close the original offer.");
            InvokeRegionalCup(preview, "ReleaseHome");
            (league, _) = Reload(league, day);
            Require(Stage(league) == "Active" && (long)ReadRegionalCup(Entry(league), "startTicks") == day.Ticks,
                "Challenge start and objective must survive a normal checkpoint reload.");
            Require((int)ReadRegionalCup(Entry(league), "goal") == 210006, "Seed 17729 must start with the 16-win goal.");
            int Count(LegacyOpeningLeague state) => (int)ReadRegionalCup(Entry(state), "count");
            void Record(LegacyOpeningLeague state, int kills, bool won) =>
                InvokeRegionalCup(Training(state), "RecordPotentialGame", id, kills, won);
            Record(league, 37, false);
            Require(Count(league) == 0, "A loss cannot add a win.");
            for (int i = 0; i < 15; i++)
                Record(league, 0, true);
            (league, _) = Reload(league, day);
            Require(Count(league) == 15, "Per-game progress must survive a same-day save.");
            var (timed, _) = Reload(league, day);
            var (reserve, _) = Reload(league, day);
            Record(league, 0, true);
            InvokeRegionalCup(league, "AdvanceManagementDay", day = day.AddDays(1));
            Require(Stage(league) == "Success" && Current(league).Draft.Potential == before,
                "The successful challenge pays when the manager acknowledges it.");
            (league, _) = Reload(league, day);
            var completed = Entry(league);
            Require(Answer(league, completed, "Acknowledge", day) && !Answer(league, completed, "Acknowledge", day),
                "An award is acknowledged exactly once.");
            (league, _) = Reload(league, day);
            var promoted = Current(league);
            Require(Stage(league) == "Dormant" && promoted.Draft.Potential == member.Draft.Growth.PotentialGoals[0].Target &&
                (int)ReadRegionalCup(Entry(league), "level") == 1, "The second level must preserve the new ceiling.");
            skills = promoted.Draft.Abilities.ToArray();
            skills[0] += promoted.Draft.Potential - skills.Sum() + .01f;
            InvokeRegionalCup(league, "ReplaceTrainingMember", promoted, promoted.Experience, skills, promoted.Draft.Endurance);
            InvokeRegionalCup(league, "AdvanceManagementDay", day = day.AddDays(1));
            Require((int)ReadRegionalCup(Entry(league), "goal") == 230004 && Answer(league, Entry(league), "Challenge", day),
                "The next offer must be the continental cup goal.");
            void Result(int level, int rank) =>
                InvokeRegionalCup(Training(league), "RecordPotentialCup", 31, level, rank, day.AddDays(1));
            Result(2, 1);
            Result(3, 3);
            Require(Count(league) == 0, "A lower-tier cup or third place cannot earn this goal.");
            Result(3, 2);
            Require(Count(league) == 1, "Claim 230004 counts two top-two finishes, including a runner-up.");
            (league, _) = Reload(league, day);
            Result(4, 1);
            InvokeRegionalCup(league, "AdvanceManagementDay", day = day.AddDays(1));
            Require(Stage(league) == "Success" && Answer(league, Entry(league), "Acknowledge", day),
                "The second qualifying finish at continental level or higher unlocks the last ceiling.");
            (league, _) = Reload(league, day);
            Require(Current(league).Draft.Potential == member.Draft.Growth.PotentialGoals[1].Target &&
                (int)ReadRegionalCup(Entry(league), "level") == 2, "Both upgrades must persist.");

            // Exercise the timed rule independently of the seed's two actual objective IDs.
            var expiry = new DateTime(2017, 2, 1).AddDays(30);
            object unused = Entry(reserve);
            unused.GetType().GetField("goal").SetValue(unused, 220006);
            unused.GetType().GetField("count").SetValue(unused, 0);
            unused.GetType().GetField("hasGame").SetValue(unused, false);
            ((IDictionary)ReadRegionalCup(Training(reserve), "potentials"))[id] = unused;
            InvokeRegionalCup(Training(reserve), "AdvancePotential", Current(reserve), expiry.AddDays(1));
            Require(Stage(reserve) == "Active", "No claimParam exists until the reserve actually plays.");
            Record(reserve, 0, false);
            InvokeRegionalCup(Training(reserve), "AdvancePotential", Current(reserve), expiry.AddDays(1));
            Require(Stage(reserve) == "Expired", "Even a scoreless appearance creates a zero-valued counter.");

            object entry = Entry(timed);
            entry.GetType().GetField("goal").SetValue(entry, 220006);
            entry.GetType().GetField("count").SetValue(entry, 0);
            ((IDictionary)ReadRegionalCup(Training(timed), "potentials"))[id] = entry;
            Record(timed, 19, true);
            InvokeRegionalCup(Training(timed), "AdvancePotential", Current(timed), expiry);
            Require(Count(timed) == 19 && Stage(timed) == "Active", "The deadline includes its last day.");
            InvokeRegionalCup(Training(timed), "AdvancePotential", Current(timed), expiry.AddDays(1));
            Require(Stage(timed) == "Expired" && Answer(timed, Entry(timed), "Acknowledge", expiry.AddDays(1)) &&
                Stage(timed) == "Closed" && Current(timed).Draft.Potential == before,
                "Timed challenges must stop and pay nothing after the deadline.");

            var deadline = Training(league).GetType().GetMethod("Deadline", BindingFlags.Static | BindingFlags.NonPublic);
            DateTime Due(DateTime start) => (DateTime)deadline.Invoke(null, new object[] { start, 30 });
            Require(Due(day) == new DateTime(2017, 2, 1).AddDays(30) &&
                Due(new DateTime(2017, 6, 15)) == new DateTime(2017, 8, 1).AddDays(30) &&
                Due(new DateTime(2017, 12, 31)) == new DateTime(2018, 2, 1).AddDays(30) &&
                Due(new DateTime(2017, 3, 31)) == new DateTime(2017, 4, 30),
                "Transfer windows must delay only the deadline clock.");
        }
    }
}
