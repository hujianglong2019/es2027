using System;
using System.Collections;
using System.Linq;
using System.Reflection;
using ESportsClub.Club;
using UnityEditor;
using UnityEngine;

namespace ESportsClub.Editor
{
    public static class LegacyPlayerCareerThirdEveningValidation
    {
        [MenuItem("Tools/ESports Club/Validate Original April 10 Evening Unlocks")]
        public static void Run()
        {
            const BindingFlags statics = BindingFlags.NonPublic | BindingFlags.Static;
            const BindingFlags nested = BindingFlags.NonPublic;
            var career = typeof(LegacyOpeningPreview).Assembly.GetType("ESportsClub.Club.LegacyPlayerCareer", true);
            var progressType = career.GetNestedType("ThirdEveningProgress", nested);
            var progress = Activator.CreateInstance(progressType);
            var nodes = Items(career.GetProperty("ThirdEveningNodes", statics).GetValue(null));
            Require(nodes.Select(node => Read<string>(node, "id")).SequenceEqual(new[] { "evening3:start", "evening3:4", "evening3:free" }) &&
                    Read<int>(nodes[0], "actor") == 16 && Read<int>(nodes[1], "actor") == 16 &&
                    Read<string>(nodes[0], "text") == "\u6ce8\u610f\u4e00\u4e0b\uff0c\u8fd9\u4e2a\u6708\u6211\u7ed9\u5927\u5bb6\u8bbe\u7acb\u4e86\u65b0\u7684\u5929\u68af\u76ee\u6807\u3002" &&
                    Read<string>(nodes[1], "text") == "\u5e0c\u671b\u5927\u5bb6\u80fd\u591f\u52aa\u529b\u8bad\u7ec3\u65e9\u65e5\u8fbe\u6210\u3002" &&
                    Read<string[]>(nodes[0], "next").Single() == "evening3:4" && Read<string[]>(nodes[1], "next").Single() == "evening3:free" &&
                    Read<string>(nodes[2], "action") == "ThirdEveningFree" && Read<string[]>(nodes[2], "next").Length == 0,
                "The original evening must play both coach lines in order before opening free time.");
            Require(Valid(false) && Goals().Length == 0 && Teams().Length == 0 && Settle(3000).Length == 0 &&
                FirstWin(101, true) == null, "Old checkpoints must stay locked and grant nothing before the conversation.");
            progress = Invoke("UnlockThirdEvening", progress);
            Require(Valid(true) && Read<int>(progress, "claimedGoals") == 0 && Read<int>(progress, "defeatedTeams") == 0,
                "Opening the original goals and teams must not claim any rewards.");

            var goals = Goals();
            Require(goals.Select(goal => Read<int>(goal, "score")).SequenceEqual(new[] { 2250, 2500, 2750, 3000 }),
                "The source ladder thresholds must retain their original order.");
            var reward2250 = Rewards(goals[0]);
            var reward2750 = Rewards(goals[2]).Single();
            Require(reward2250.Select(Kind).SequenceEqual(new[] { 21, 110 }) &&
                reward2250.Select(item => Read<int>(item, "itemId")).SequenceEqual(new[] { 40409014, 10101 }) &&
                Kind(reward2750) == 110 && Read<int>(reward2750, "itemId") == 10102,
                "The exact skill effect and plan IDs must be retained.");
            foreach (var goal in new[] { goals[1], goals[3] })
            {
                var rewards = Rewards(goal);
                Require(rewards.Select(item => Read<int>(item, "character")).SequenceEqual(Enumerable.Range(1, 6)) &&
                    rewards.All(item => Kind(item) == 30 && Read<bool>(item, "common") && Read<int>(item, "amount") == 30),
                    "The 2500 and 3000 goals award 30 common understanding to each of the six positions.");
            }

            var teams = Teams();
            string[] names = { "Lttle M", "R.O.S.E", "Bank Gaming" };
            int[][] rewardClasses = { new[] { 2, 1 }, new[] { 4, 3 }, new[] { 5, 6 } };
            string[][] nicknames =
            {
                new[] { "Urk", "Seven", "HitHim", "PickMe", "Gggg" },
                new[] { "Red Rose", "Black Rose", "Blue Rose", "Pink Rose", "Yellow Rose" },
                new[] { "HotWater", "Simple 8", "Maze", "DouBa", "IceBall" }
            };
            Require(teams.Select(team => Read<int>(team, "id")).SequenceEqual(new[] { 101, 102, 103 }),
                "The three training teams must retain the original ID order.");
            for (int index = 0; index < teams.Length; index++)
            {
                var team = teams[index];
                var members = Items(Read<Array>(team, "members"));
                Require(Read<string>(team, "name") == names[index] &&
                    members.Select(member => Read<string>(member, "nickname")).SequenceEqual(nicknames[index]) &&
                    members.Select(member => Read<int>(member, "id")).SequenceEqual(Enumerable.Range(1001001 + 1000 * index, 5)) &&
                    members.Select(member => Read<int>(member, "position")).SequenceEqual(Enumerable.Range(0, 5)) &&
                    members.All(member => Read<int>(member, "level") == 3 && Read<float[]>(member, "baseAbility").Length == 5 &&
                        Items(Read<Array>(member, "skills")).All(skill => Read<int>(skill, "skill") > 0)),
                    "Every training team must have its exact five original player IDs, role order, skill base IDs and displayed names.");
                var rewards = Rewards(team);
                Require(rewards.Select(item => Read<int>(item, "character")).SequenceEqual(rewardClasses[index]) &&
                    rewards.All(item => Kind(item) == 23 && Read<bool>(item, "common") && Read<int>(item, "level") == 1),
                    "Original practice opponents award their own first-win common level unlocks.");
            }

            Require(Settle(2249).Length == 0 && Settle(2250).Single() == goals[0] &&
                Invoke("NextThirdEveningLadderGoal", progress) == goals[1] && FirstWin(102, false) == null &&
                FirstWin(104, true) == null && FirstWin(102, true) == teams[1],
                "Settlement must respect the exact ladder threshold and require a win against an unlocked team.");
            progress = JsonUtility.FromJson(JsonUtility.ToJson(progress), progressType);
            progress = Invoke("UnlockThirdEvening", progress);
            Require(Valid(true) && Settle(2250).Length == 0 && FirstWin(102, true) == null &&
                Settle(3000).SequenceEqual(goals.Skip(1)) && Settle(3000).Length == 0 &&
                Invoke("NextThirdEveningLadderGoal", progress) == null,
                "Checkpoint restoration, repeated unlock, and repeated match settlement must preserve prior claims without paying twice.");
            Debug.Log("Original April 10 evening verified. Four ladder goals, fifteen original players, separate first-win rewards, and serialized duplicate protection passed.");
            if (Application.isBatchMode)
                EditorApplication.Exit(0);

            object Invoke(string method, params object[] args) => career.GetMethod(method, statics).Invoke(null, args);
            bool Valid(bool unlocked) => (bool)Invoke("ValidThirdEvening", progress, unlocked);
            object[] Goals() => Items(Invoke("LadderGoals", progress));
            object[] Teams() => Items(Invoke("ThirdEveningPracticeTeams", progress));

            object[] Settle(int score)
            {
                object[] args = { progress, score };
                var receipt = Items(Invoke("SettleThirdEveningLadderGoals", args));
                progress = args[0];
                return receipt;
            }

            object FirstWin(int teamId, bool won)
            {
                object[] args = { progress, teamId, won };
                var receipt = Invoke("SettleThirdEveningFirstWin", args);
                progress = args[0];
                return receipt;
            }
        }

        private static object[] Rewards(object entry) => Items(Read<Array>(entry, "rewards"));
        private static int Kind(object reward) => Convert.ToInt32(Read<object>(reward, "kind"));
        private static object[] Items(object table) => ((IEnumerable)table).Cast<object>().ToArray();
        private static T Read<T>(object node, string field) => (T)node.GetType().GetField(field).GetValue(node);

        private static void Require(bool condition, string message)
        {
            if (!condition)
                throw new InvalidOperationException(message);
        }
    }
}
