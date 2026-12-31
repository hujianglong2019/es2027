using UnityEngine;
using UnityEngine.UI;

namespace ESportsClub.Club
{
    // Keep short cues on the career root so a closing dialogue or pre-match page cannot cut them off.
    [DisallowMultipleComponent]
    internal sealed class LegacyPlayerCareerInterfaceAudio : MonoBehaviour
    {
        internal enum Cue { Confirm, Hover, Select, Prematch, StartMatch, HeroRole, Hero }

#if ES2027_STANDALONE_CHECK && UNITY_STANDALONE_WIN && !UNITY_EDITOR
        internal int Played { get; private set; }
#endif
        private int lastHeroFrame = -1;
        private AudioClip confirm, hover, select, prematch, startMatch, heroRole, hero;

        private void Awake()
        {
            const string path = "PlayerCareer/Practice/";
            confirm = Resources.Load<AudioClip>(path + "UI_通用确定");
            hover = Resources.Load<AudioClip>(path + "UI_鼠标光标移动");
            select = Resources.Load<AudioClip>(path + "Click12");
            prematch = Resources.Load<AudioClip>(path + "UI_比赛准备界面出现");
            startMatch = Resources.Load<AudioClip>(path + "UI_开始比赛按钮");
            heroRole = Resources.Load<AudioClip>(path + "UI_Select_1");
            hero = Resources.Load<AudioClip>(path + "UI_Select_2");
        }

        internal static void Bind(Button button, Cue cue = Cue.Confirm) =>
            button.onClick.AddListener(() => Play(button, cue));

        internal static void Play(Component origin, Cue cue = Cue.Confirm)
        {
            float volume = LegacyTitleSettingsView.EffectVolume;
            if (volume <= 0)
                return;
            var audio = origin.GetComponentInParent<LegacyPlayerCareerInterfaceAudio>(true);
            if (audio == null || !audio.isActiveAndEnabled)
                return;
            var clip = cue switch
            {
                Cue.Hover => audio.hover,
                Cue.Select => audio.select,
                Cue.Prematch => audio.prematch,
                Cue.StartMatch => audio.startMatch,
                Cue.HeroRole => audio.heroRole,
                Cue.Hero => audio.hero,
                _ => audio.confirm
            };
            // A draft update can fill several slots before a new frame is rendered.
            if (cue == Cue.Hero && audio.lastHeroFrame == Time.frameCount)
                return;
            if (!LegacyTitleSettingsView.PlayInterfaceEffect(clip))
                return;
            if (cue == Cue.Hero)
                audio.lastHeroFrame = Time.frameCount;
#if ES2027_STANDALONE_CHECK && UNITY_STANDALONE_WIN && !UNITY_EDITOR
            audio.Played++;
            Debug.Log($"Career interface cue: {cue} {clip.name} {volume:0.###}");
#endif
        }
    }
}
