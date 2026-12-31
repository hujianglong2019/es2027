using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace ESportsClub.Club
{
    public sealed class LegacyOpeningPlayerStatus : MonoBehaviour
    {
        [Serializable]
        private struct EnduranceColor
        {
            public int max;
            public Color color;
        }

        [Serializable]
        private struct EnduranceMorale
        {
            public int above, morale;
        }

        [SerializeField] private RectTransform segment;
        [SerializeField] private Image moraleIcon;
        [SerializeField] private float segmentStep;
        [SerializeField] private EnduranceColor[] enduranceColors;
        [SerializeField] private EnduranceMorale[] enduranceMorale;

        private readonly List<Image> fills = new();
        private Image emotionIcon;
        private Button emotionButton;
        private Action openEmotion;
        internal Color EnduranceColorFor(int endurance)
        {
            int index = Array.FindIndex(enduranceColors, entry => endurance <= entry.max);
            return enduranceColors[index < 0 ? enduranceColors.Length - 1 : index].color;
        }

        internal void Show(LegacyStarterRoster.Starter member, float moraleAdjustment = 0f)
        {
            if (fills.Count == 0)
                fills.Add(segment.GetChild(0).GetComponent<Image>());
            int capacity = member.Growth.Endurance;
            Color color = EnduranceColorFor(member.Endurance);
            while (fills.Count < capacity)
            {
                var cell = Instantiate(segment, segment.parent, false);
                cell.anchoredPosition = segment.anchoredPosition + new Vector2(segmentStep * fills.Count, 0);
                fills.Add(cell.GetChild(0).GetComponent<Image>());
            }
            for (int i = 0; i < fills.Count; i++)
            {
                fills[i].transform.parent.gameObject.SetActive(i < capacity);
                fills[i].enabled = i < member.Endurance;
                fills[i].color = color;
            }

            ShowMorale(member, moraleAdjustment);
        }

        internal void BindEndurance(Transform host, Font font, LegacyStarterRoster.Starter member)
        {
            // The profile's "endurance" container is a zero-sized origin. Its visible
            // cells are absolutely positioned, including the empty ones after practice.
            const string name = "Endurance Range";
            var range = (RectTransform)segment.parent.Find(name);
            if (range == null)
                range = LegacyOpeningScheduleView.Rect(name, segment.parent, segment.anchorMin, segment.anchorMax);
            range.gameObject.SetActive(member != null && member.Growth.Endurance > 0);
            if (!range.gameObject.activeSelf)
                return;
            float span = segmentStep * (member.Growth.Endurance - 1);
            range.sizeDelta = segment.sizeDelta + Vector2.right * span;
            range.anchoredPosition = segment.anchoredPosition + Vector2.right * (span * .5f);
            range.SetAsLastSibling();
            BindEndurance(range, host, font, member);
        }

        // UITeam and UITeamMember use UIHintCustom. Only handle hover on the bar:
        // clicks still belong to the player row and wheel input belongs to its list.
        internal static void BindEndurance(Transform bar, Transform host, Font font, LegacyStarterRoster.Starter member)
        {
            if (bar == null)
                return;
            var hover = bar.GetComponent<LegacyTeamMoodTarget>();
            if (hover != null)
            {
                hover.Hide?.Invoke();
                hover.Show = hover.Hide = null;
            }
            if (member == null)
                return;
            if (hover == null)
                hover = bar.gameObject.AddComponent<LegacyTeamMoodTarget>();
            if (!bar.TryGetComponent<Graphic>(out var surface))
            {
                surface = bar.gameObject.AddComponent<Image>();
                surface.color = Color.clear;
                surface.canvasRenderer.cullTransparentMesh = false;
            }
            surface.raycastTarget = true;
            const string label = "Player Endurance Hint";
            RectTransform visible = null;
            hover.Show = () =>
            {
                visible = (RectTransform)host.Find(label);
                if (visible == null)
                    visible = LegacyOpeningTrainingHint.Create(host, font, label);
                visible.SetAsLastSibling();
                visible.gameObject.SetActive(true);
                string caption = LegacyTitleGameSettings.Localize("耐力", "Endurance");
                LegacyOpeningTrainingHint.DisplayText(visible, (RectTransform)bar,
                    $"{caption}({member.Endurance}/{member.Growth.Endurance})");
            };
            hover.Hide = () =>
            {
                if (visible != null)
                    visible.gameObject.SetActive(false);
                visible = null;
            };
        }

        internal void ShowEmotion(LegacyOpeningPlayerCardState state, Action open = null)
        {
            emotionIcon ??= transform.Find("content/emotion")?.GetComponent<Image>();
            if (emotionIcon == null)
                return;
            emotionIcon.sprite = LegacyOpeningPlayerCardArt.EmotionIcon(state.Emotion, state.Discontent, state.Angry);
            openEmotion = open;
            if (open != null && emotionButton == null)
            {
                emotionButton = emotionIcon.gameObject.AddComponent<Button>();
                emotionButton.targetGraphic = emotionIcon;
                emotionButton.transition = Selectable.Transition.None;
                emotionButton.onClick.AddListener(() => openEmotion?.Invoke());
            }
            if (emotionButton != null)
                emotionButton.interactable = open != null;
            emotionIcon.raycastTarget = open != null;
        }

        internal float GetMorale(LegacyStarterRoster.Starter member, float adjustment)
        {
            int endurance = member.Endurance;
            foreach (var band in enduranceMorale)
            {
                if (endurance > band.above)
                    return band.morale + adjustment;
            }
            return adjustment;
        }

        internal void ShowMorale(LegacyStarterRoster.Starter member, float adjustment = 0f) =>
            ApplyMorale(moraleIcon, GetMorale(member, adjustment));

        internal Sprite MoraleArrow => moraleIcon.sprite;

        internal static void ApplyMorale(Image icon, float morale)
        {
            (Color tint, float rotation) = morale switch
            {
                >= 7 => (Color.green, 0f),
                >= 3 => (new Color(0.5f, 1, 0), -45f),
                > -3 => (new Color(1, 1, 0), -90f),
                > -5 => (new Color(1, 0.5f, 0), -135f),
                _ => (Color.red, -180f)
            };
            icon.color = tint;
            icon.rectTransform.localEulerAngles = new Vector3(0, 0, rotation);
        }

    }
}
