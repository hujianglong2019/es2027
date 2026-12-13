#if UNITY_EDITOR || ES2027_STANDALONE_CHECK
using System;
using System.IO;
using ESportsClub.Simulation;
using UnityEngine;

namespace ESportsClub.Club
{
    public static class LegacyMirageValidation
    {
        public static void CheckArchived(string json, string tracePath = null)
        {
            var saved = JsonUtility.FromJson<LegacyOpeningFpsReplay.Saved>(json);
            Check(saved.rules == (int)LegacyFpsRulesVersion.V1, "The fixed Mirage archive must be V1.");
            CheckMirage(saved, tracePath);

            // Run the same recorded orders with V2 to compare the new fields across editor and player.
            saved.rules = (int)LegacyFpsRulesVersion.V2;
            string actionsPath = tracePath == null ? null : Path.Combine(Path.GetDirectoryName(Path.GetFullPath(tracePath)), "mirage-v2-actions.txt");
            CheckMirage(saved, actionsPath);
        }

        private static void CheckMirage(LegacyOpeningFpsReplay.Saved saved, string tracePath)
        {
            bool captureActions = saved.rules == (int)LegacyFpsRulesVersion.V2;
            var replay = saved.Restore(102729, 3);
            Check(replay != null && replay.FinishedTick == 1681 && replay.Commands.Count == 4,
                "The fixed Mirage recording must remain playable, including all four recorded orders.");
            var playback = replay.CreatePlayback(16, 13);
            using var values = tracePath == null ? null : new StreamWriter(tracePath);
            var trace = new Trace(captureActions ? null : values);
            var actions = captureActions ? new Trace(values) : null;
            int actionFrames = 0;
            for (int tick = 0; tick <= 1681; tick++)
            {
                if (tick > 0) playback.AdvanceTick();
                var frame = playback.Capture();
                trace.Add(frame);
                if (captureActions)
                {
                    actions.AddActions(frame);
                    actionFrames += frame.BombAction.HasValue ? 1 : 0;
                }
                else
                    Check(!frame.BombAction.HasValue, "V1 must preserve its original playback frame.");
                values?.WriteLine();
            }
            var end = playback.Capture();
            Check(end.WinnerSide == 0 && end.FirstScore == 16 && end.SecondScore == 13 &&
                trace.Hash == 0xEBE4F64BA51A723BUL, $"Mirage replay under rules {saved.rules} diverged: {trace.Hash:X16}, score {end.FirstScore}-{end.SecondScore}.");
            if (captureActions)
            {
                Check(actionFrames > 0, "The Mirage V2 check must see live C4 progress.");
                Debug.Log($"Archived Mirage V2 passed: {actionFrames} action frames, digest {actions.Hash:X16}.");
            }
            else
                Debug.Log($"Archived Mirage V1 passed: 16-13, 1681 ticks, digest {trace.Hash:X16}.");
        }

        private static void Check(bool valid, string message)
        {
            if (!valid) throw new InvalidOperationException(message);
        }

        public sealed class Trace
        {
            public ulong Hash { get; private set; } = 14695981039346656037UL;

            private readonly TextWriter values;
            public Trace(TextWriter values = null) => this.values = values;

            private void Add(int number)
            {
                Hash = unchecked((Hash ^ (uint)number) * 1099511628211UL);
                values?.Write(number + " ");
            }

            internal void AddActions(LegacyFpsMatchFrame frame)
            {
                var action = frame.BombAction;
                Add(action.HasValue ? (int)action.Value.Kind : -1);
                Add(action?.Side ?? -1);
                Add(action?.Slot ?? -1);
                Add(action?.CompletedTicks ?? 0);
                Add(action?.RequiredTicks ?? 0);
                foreach (var player in frame.Players)
                {
                    Add(player.Flashbangs);
                    Add(player.HasGrenade ? 1 : 0);
                    Add(player.HasSmoke ? 1 : 0);
                }
            }

            public void Add(LegacyFpsMatchFrame frame)
            {
                Add(frame.Round);
                Add(frame.RoundTick);
                Add(frame.TicksRemaining);
                Add(frame.FirstScore);
                Add(frame.SecondScore);
                Add(frame.FirstOnDefense ? 1 : 0);
                Add(frame.BombPlanted ? 1 : 0);
                Add(frame.BombX);
                Add(frame.BombY);
                Add(frame.WinnerSide ?? -1);
                Add((int?)frame.LastRound?.Reason ?? -1);
                foreach (var player in frame.Players)
                {
                    Add(player.MemberId);
                    Add(player.X);
                    Add(player.Y);
                    Add(player.Health);
                    Add(player.Armor);
                    Add(player.Money);
                    Add(player.RoundSpend);
                    Add(player.TotalSpend);
                    Add(player.Kills);
                    Add(player.Deaths);
                    Add(player.Assists);
                    Add(player.Shots);
                    Add(player.Hits);
                    Add(BitConverter.SingleToInt32Bits(player.Damage));
                    Add(BitConverter.SingleToInt32Bits(player.Rating));
                }
                foreach (var item in frame.Events)
                {
                    Add((int)item.Kind);
                    Add(item.Side);
                    Add(item.Slot);
                }
            }
        }
    }
}
#endif
