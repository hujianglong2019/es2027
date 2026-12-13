#if UNITY_EDITOR || ES2027_STANDALONE_CHECK
using System;
using System.IO;
using System.Linq;
using ESportsClub.Simulation;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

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

        // Generated from a complete V3 match saved by the manager, then used as input in Win64.
        [Serializable]
        private sealed class UtilityFixture
        {
            public int seed, map, playerRounds, opponentRounds, landings;
            public string digest;
            public LegacyOpeningFpsReplay.Saved replay;
        }

        public static string WriteUtilityFixture(LegacyOpeningFpsReplay replay, int playerRounds, int opponentRounds,
            int landings, ulong digest) => JsonUtility.ToJson(new UtilityFixture
        {
            seed = replay.Input.Seed,
            map = replay.Input.MapId,
            playerRounds = playerRounds,
            opponentRounds = opponentRounds,
            landings = landings,
            digest = digest.ToString("X16"),
            replay = replay.CaptureCheckpoint()
        });

        public static void CheckUtilityArchive(string json, string tracePath = null)
        {
            var fixture = JsonUtility.FromJson<UtilityFixture>(json);
            var replay = fixture.replay.Restore(fixture.seed, fixture.map);
            Check(replay?.Input.Rules == LegacyFpsRulesVersion.V3 && replay.Commands.Count > 0,
                "The archive must restore the V3 rules and the opening buy plan.");
            var playback = replay.CreatePlayback(fixture.playerRounds, fixture.opponentRounds);
            using var values = tracePath == null ? null : new StreamWriter(tracePath);
            var trace = new Trace(values);
            int landings = 0;
            for (int tick = 0; tick <= replay.FinishedTick; tick++)
            {
                if (tick > 0)
                    playback.AdvanceTick();
                var frame = playback.Capture();
                trace.AddUtility(frame);
                foreach (var entry in frame.Events)
                    if (entry.Kind == LegacyFpsMatchEventKind.UtilityLanded)
                        landings++;
                values?.WriteLine();
            }
            Check(landings == fixture.landings && trace.Hash.ToString("X16") == fixture.digest,
                $"The V3 replay diverged: {landings} landings and digest {trace.Hash:X16}.");
            Debug.Log($"Train V3 replay passed: {fixture.playerRounds}-{fixture.opponentRounds}, " +
                $"{replay.FinishedTick} ticks, {landings} utility landings, digest {trace.Hash:X16}.");
        }

        internal static void CheckUtilityPresentation(string json)
        {
            var fixture = JsonUtility.FromJson<UtilityFixture>(json);
            var replay = fixture.replay.Restore(fixture.seed, fixture.map);
            var playback = replay.CreatePlayback(fixture.playerRounds, fixture.opponentRounds);
            var map = new GameObject("FPS Utility Validation Map", typeof(RectTransform)).GetComponent<RectTransform>();
            map.sizeDelta = new Vector2(936f, 936f);
            var effects = new LegacyOpeningFpsMapEffects(map, playback.Battlefield);
            try
            {
                int landings = 0;
                var pixelCounts = new System.Collections.Generic.Dictionary<string, int>();
                for (int tick = 0; tick < 100 && landings < fixture.landings; tick++)
                {
                    effects.Advance(.12f);
                    playback.AdvanceTick();
                    var frame = playback.Capture();
                    effects.Play(frame);
                    foreach (var entry in frame.Events)
                        if (entry.Kind == LegacyFpsMatchEventKind.UtilityLanded)
                            landings++;
                    // The flash emission ends before all of the Train landings are present.
                    effects.Advance(.13f);
                    if (landings == 0)
                        continue;
                    foreach (var image in map.GetComponentsInChildren<RawImage>())
                    {
                        pixelCounts.TryGetValue(image.name, out int previous);
                        if (previous <= 12)
                            pixelCounts[image.name] = Math.Max(previous, VisibleParticlePixels(image));
                    }
                }
                Check(landings == fixture.landings && map.GetComponentsInChildren<RawImage>().Length == 6,
                    "Windows replay must render all six Train landings.");
                foreach (string label in new[] { "Flashbang landing", "Smoke landing", "Grenade landing" })
                    Check(pixelCounts.TryGetValue(label, out int count) && count > 12, $"Missing visible Win64 particles: {label} ({count} pixels).");
                effects.Clear();
                Check(map.GetComponentsInChildren<RawImage>().Length == 0, "The Win64 overlay must clear all utility effects.");
                Debug.Log("Train V3 presentation passed: six landings, three visible particle types and cleared overlays.");
            }
            finally
            {
                effects.Dispose();
                Object.Destroy(map.gameObject);
            }
        }

        public static int VisibleParticlePixels(RawImage overlay)
        {
            var texture = (RenderTexture)overlay.texture;
            var pixels = new Texture2D(texture.width, texture.height, TextureFormat.RGBA32, false);
            var composite = RenderTexture.GetTemporary(texture.width, texture.height, 0, RenderTextureFormat.ARGB32);
            var previous = RenderTexture.active;
            try
            {
                RenderTexture.active = composite;
                GL.Clear(false, true, Color.clear);
                Graphics.Blit(texture, composite, overlay.material);
                RenderTexture.active = composite;
                pixels.ReadPixels(new Rect(0, 0, texture.width, texture.height), 0, 0);
                return pixels.GetPixels32().Count(pixel => pixel.a > 0 && pixel.r + pixel.g + pixel.b > 20);
            }
            finally
            {
                RenderTexture.active = previous;
                RenderTexture.ReleaseTemporary(composite);
                Object.Destroy(pixels);
            }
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

            public void AddUtility(LegacyFpsMatchFrame frame)
            {
                Add(frame);
                AddActions(frame);
                foreach (var entry in frame.Events)
                {
                    if (entry.Kind != LegacyFpsMatchEventKind.UtilityLanded)
                        continue;
                    Add((int)entry.Utility.Value);
                    Add(entry.X);
                    Add(entry.Y);
                    Add(entry.TargetX);
                    Add(entry.TargetY);
                }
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
