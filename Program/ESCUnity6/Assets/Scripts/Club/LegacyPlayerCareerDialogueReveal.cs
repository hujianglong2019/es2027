using System.Globalization;
using System.Text.RegularExpressions;
using UnityEngine;
using UnityEngine.UI;

namespace ESportsClub.Club
{
    // Keep the full line in Text so wrapping, coloured names and the text's best-fit
    // size stay fixed. Reveal only complete glyphs on the existing career clock.
    [RequireComponent(typeof(Text))]
    public sealed class LegacyPlayerCareerDialogueReveal : BaseMeshEffect
    {
        private const float CharacterDelay = .05f;
        private string line;
        private float elapsed;
        private AudioSource cue;
        public int VisibleCharacters { get; private set; }
        public bool Printing => line != null && VisibleCharacters < line.Length;

        internal void Begin(Text speech, bool deferCue = false)
        {
            line = speech.supportRichText
                ? Regex.Replace(speech.text, @"</?color(?:=[^>]+)?>", "")
                : speech.text;
            VisibleCharacters = 0;
            elapsed = 0;
            if (!Printing)
                return;
            speech.SetVerticesDirty();
            if (cue == null)
            {
                cue = gameObject.AddComponent<AudioSource>();
                cue.playOnAwake = false;
                cue.clip = Resources.Load<AudioClip>("PlayerCareer/FreeTime/UI_字幕出现");
            }
            if (!deferCue)
                PlayCue();
        }

        internal void PlayCue()
        {
            if (!Printing || cue == null)
                return;
            cue.volume = LegacyTitleSettingsView.EffectVolume;
            if (cue.isActiveAndEnabled && cue.clip != null)
                cue.Play();
        }

        internal void Tick(float delta)
        {
            if (!Printing)
                return;
            elapsed += delta;
            int before = VisibleCharacters;
            while (Printing)
            {
                char c = line[VisibleCharacters];
                float delay = CharacterDelay + (c is '.' or '!' or '?' ? .2f : c == ',' ? .1f : 0);
                if (elapsed < delay)
                    break;
                elapsed -= delay;
                VisibleCharacters += StringInfo.GetNextTextElement(line, VisibleCharacters).Length;
            }
            if (before != VisibleCharacters)
                graphic.SetVerticesDirty();
        }

        internal bool Complete()
        {
            if (!Printing)
                return false;
            VisibleCharacters = line.Length;
            graphic.SetVerticesDirty();
            return true;
        }

        public override void ModifyMesh(VertexHelper mesh)
        {
            if (!IsActive() || !Printing)
                return;
            var vertex = new UIVertex();
            for (int i = VisibleCharacters * 4; i < mesh.currentVertCount; i++)
            {
                mesh.PopulateUIVertex(ref vertex, i);
                vertex.color.a = 0;
                mesh.SetUIVertex(vertex, i);
            }
        }
    }
}
