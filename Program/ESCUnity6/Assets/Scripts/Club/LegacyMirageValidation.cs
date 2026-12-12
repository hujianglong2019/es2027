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
            var replay = JsonUtility.FromJson<LegacyOpeningFpsReplay.Saved>(json).Restore(102729, 3);
            Check(replay != null && replay.FinishedTick == 1681 && replay.Commands.Count == 4,
                "Archived V1 Mirage must remain playable, including all four recorded orders.");
            var playback = replay.CreatePlayback(16, 13);
            using var values = tracePath == null ? null : new StreamWriter(tracePath);
            var trace = new Trace(values);
            for (int tick = 0; tick <= 1681; tick++)
            {
                if (tick > 0) playback.AdvanceTick();
                trace.Add(playback.Capture());
                values?.WriteLine();
            }
            var end = playback.Capture();
            Check(end.WinnerSide == 0 && end.FirstScore == 16 && end.SecondScore == 13 &&
                trace.Hash == 0xEBE4F64BA51A723BUL, $"V1 Mirage replay diverged: {trace.Hash:X16}, score {end.FirstScore}-{end.SecondScore}.");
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
