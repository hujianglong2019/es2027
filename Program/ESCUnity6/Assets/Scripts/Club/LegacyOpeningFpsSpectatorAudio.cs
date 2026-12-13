using System.Collections.Generic;
using System.Linq;
using ESportsClub.Simulation;
using UnityEngine;

namespace ESportsClub.Club
{
    internal sealed class LegacyOpeningFpsSpectatorAudio
    {
        private const string AudioPath = "Audio/Fps/";
        private readonly GameObject owner;
        private readonly Dictionary<string, AudioSource> voices = new();
        private readonly List<AudioSource> actionVoices = new();
        private AudioListener listener;

        internal LegacyOpeningFpsSpectatorAudio(Transform parent)
        {
            owner = new GameObject("FPS Match Sounds");
            owner.transform.SetParent(parent, false);
        }

        internal void PlayEvent(LegacyFpsMatchEvent entry)
        {
            switch (entry.Kind)
            {
                case LegacyFpsMatchEventKind.Shot:
                    Play(entry.WeaponName, WeaponClip(entry.WeaponName), .1f);
                    break;
                case LegacyFpsMatchEventKind.BombPlantStarted:
                    PlayPlantStart();
                    break;
                case LegacyFpsMatchEventKind.BombDefuseStarted:
                    PlayDefuseStart();
                    break;
                case LegacyFpsMatchEventKind.BombPlanted:
                    Play("BombPlanted", "C4_FINISH", 1f);
                    break;
                case LegacyFpsMatchEventKind.BombDefused:
                    Play("BombDefused", "C4_DEFUSED", 1f);
                    break;
                case LegacyFpsMatchEventKind.BombExploded:
                    Play("BombExploded", "c4_exp_deb1", .6f);
                    break;
                case LegacyFpsMatchEventKind.UtilityLanded:
                    PlayUtility(entry.Utility);
                    break;
                case LegacyFpsMatchEventKind.WeaponPurchased:
                    string clip = PurchaseClip(entry.WeaponName);
                    Play(clip, clip, 1f, stopWhenPaused: true);
                    break;
            }
        }

        internal void PlayBombAction(LegacyFpsBombAction? action)
        {
            if (action is { CompletedTicks: 1 } start)
            {
                if (start.Kind == LegacyFpsBombActionKind.Plant)
                    PlayPlantStart();
                else if (start.Kind == LegacyFpsBombActionKind.Defuse)
                    PlayDefuseStart();
            }
        }

        private void PlayPlantStart() => Play("BombPlantStart", "C4_TAKE", 1f, stopWhenPaused: true);
        private void PlayDefuseStart() => Play("BombDefuseStart", "C4_DEFUSE", 1f, stopWhenPaused: true);

        private void PlayUtility(LegacyFpsUtility? utility)
        {
            switch (utility)
            {
                case LegacyFpsUtility.Flashbang:
                    Play("Flashbang", "flashbang_explode1", .2f, overlap: true);
                    break;
                case LegacyFpsUtility.Grenade:
                    Play("Grenade", "explode4", .2f, overlap: true);
                    break;
                case LegacyFpsUtility.Smoke:
                    Play("Smoke", "sg_explode", .1f, overlap: true);
                    break;
            }
        }

        internal void StopActionSounds()
        {
            foreach (var voice in actionVoices)
                voice.Stop();
        }

        internal void PlayRoundWin(LegacyFpsRoundResult round)
        {
            bool defenseWon = (round.WinnerSide == 0) == round.FirstOnDefense;
            string key = defenseWon ? "CT_WIN" : "T_WIN";
            Play(key, key, 1f);
        }

        internal void Stop()
        {
            foreach (var voice in voices.Values)
                voice.Stop();
        }

        private void Play(string key, string clipName, float multiplier, bool overlap = false, bool stopWhenPaused = false)
        {
            float volume = LegacyTitleSettingsView.EffectVolume * multiplier;
            if (clipName == null || volume <= 0)
                return;
            if (!voices.TryGetValue(key, out var voice))
            {
                var sound = new GameObject(key);
                sound.transform.SetParent(owner.transform, false);
                voice = sound.AddComponent<AudioSource>();
                voice.playOnAwake = false;
                voice.clip = Resources.Load<AudioClip>(AudioPath + clipName);
                voices.Add(key, voice);
                if (overlap || stopWhenPaused)
                    actionVoices.Add(voice);
            }
            if (voice.clip == null)
                return;
            if (listener == null || !listener.isActiveAndEnabled)
                listener = Object.FindObjectsByType<AudioListener>(FindObjectsSortMode.None)
                    .FirstOrDefault(candidate => candidate.isActiveAndEnabled) ?? owner.AddComponent<AudioListener>();
            voice.volume = volume;
            if (overlap)
                voice.PlayOneShot(voice.clip);
            else
                voice.Play();
        }

        // The released AudioManager maps Reload1 to glock_clipin and Reload3 to awp_clipin.
        internal static string PurchaseClip(string weapon) =>
            LegacyFpsEquipmentDraft.Store.FirstOrDefault(item => item.name == weapon)?.category switch
            {
                "Sniper" => "glock_clipin",
                "Rifle" or "SMG" => "ak47_clipin",
                "Pistol" => "awp_clipin",
                _ => null
            };

        // The released AudioManager assigns the same asset to several distinct weapon IDs.
        internal static string WeaponClip(string weapon) => weapon switch
        {
            "AWP" => "awp1",
            "SSG" or "SCAR20" or "SG553" => "sg550-1",
            "G3SG1" => "g3sg1_01",
            "M4A1" => "m4a1-1",
            "AK47" => "ak47-1",
            "GALILAR" => "galil-1",
            "FAMAS" => "famas-1",
            "AUG" => "aug-1",
            "UMP" => "ump45-1",
            "Mac10" => "mac10-1",
            "PPBizon" or "MP7" or "MP9" or "P90" or "P250" or "Tec9" or "FN57" or "R8" or "P2000" or "CZ75Auto" => "p90-1",
            "DesertEagle" => "deagle-1",
            "Glock18" => "glock18-1",
            "USP" => "usp1",
            "DualBerettas" => "elite-1",
            "Mag7" or "Nova" or "SawedOff" or "XM1014" or "Negev" => "xm1014-1",
            "M249" => "m249-1",
            _ => null
        };
    }
}
