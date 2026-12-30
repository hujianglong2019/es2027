using System.Collections.Generic;
using ESportsClub.Simulation;
using UnityEngine;
using UnityEngine.UI;
using static ESportsClub.Club.LegacyTitleGameSettings;

namespace ESportsClub.Club
{
    // Original EMMobaWarChessPopText uses a 2-unit world offset, a 60-pixel
    // rise and a one-second fade. Project on each frame, including camera turns.
    internal sealed class LegacyCareerChessPopText
    {
        private const float Rise = 60f, Stagger = .35f, CaptionHeight = 64f;

        private sealed class Entry
        {
            internal Text Caption;
            internal Image Advantage;
            internal CanvasGroup Group;
            internal Vector2Int Cell;
            internal float Time;
            internal float Lift;
        }

        private readonly List<Entry> entries = new();
        private readonly RectTransform viewport;
        private readonly Font font;
        private readonly LegacyCareerChessStage stage;

        internal LegacyCareerChessPopText(RectTransform viewport, Font font, LegacyCareerChessStage stage)
        {
            this.viewport = viewport;
            this.font = font;
            this.stage = stage;
        }

        internal void Clear()
        {
            foreach (var entry in entries)
                entry.Caption.gameObject.SetActive(false);
        }

        internal void Hit(LegacyCareerChessAttack hit)
        {
            if (!hit.Hit)
            {
                Add(hit.TargetPosition, Localize("未命中", "Miss"), Color.white);
                return;
            }
            if (!hit.DealsDamage)
                return;
            if (hit.ShieldAbsorbed > 0)
            {
                Add(hit.TargetPosition, Localize($"护盾吸收 {hit.ShieldAbsorbed:0.##}", $"Blocked {hit.ShieldAbsorbed:0.##}"),
                    new Color32(109, 230, 255, 255));
                if (hit.Damage == 0)
                    return;
            }
            Color32 color = hit.IsTower ? new Color32(255, 255, 255, 255) : hit.IsMagic ?
                new Color32(209, 27, 255, 255) : new Color32(238, 211, 26, 255);
            Add(hit.TargetPosition, ((int)hit.Damage).ToString(), color, hit.Advantage);
        }

        internal void Add(Vector2Int cell, string message, Color color, bool advantage = false, bool actionChange = false,
            float lift = 0)
        {
            int pending = 0;
            Entry free = null;
            foreach (var entry in entries)
            {
                if (!entry.Caption.gameObject.activeSelf)
                    free ??= entry;
                else if (entry.Cell == cell)
                {
                    // A two-line technique caption needs more than the 21 px between staggered hits.
                    // Stack only captions still waiting to appear, never move a visible number.
                    if (actionChange && entry.Time < 0)
                        entry.Lift += CaptionHeight - Rise * Stagger;
                    pending++;
                }
            }
            free ??= Create();
            free.Cell = cell;
            free.Time = -.2f - Stagger * pending;
            free.Lift = lift;
            free.Caption.gameObject.SetActive(true);
            free.Caption.text = message;
            free.Caption.color = color;
            free.Caption.resizeTextMaxSize = message.Length > 5 ? 30 : 50;
            free.Group.alpha = 0;
            free.Advantage.gameObject.SetActive(advantage);
            if (advantage)
            {
                free.Advantage.color = color;
                free.Advantage.rectTransform.anchoredPosition = Vector2.left * (free.Caption.preferredWidth * .5f + 22);
            }
        }

        private Entry Create()
        {
            var caption = LegacyOpeningScheduleView.Label("Career Chess Floating Result", viewport, font,
                "", 50, Vector2.zero, Vector2.zero);
            caption.rectTransform.sizeDelta = new Vector2(340, CaptionHeight);
            var edge = caption.gameObject.AddComponent<Outline>();
            edge.effectColor = new Color(0, 0, 0, .95f);
            edge.effectDistance = new Vector2(2, -2);
            var group = caption.gameObject.AddComponent<CanvasGroup>();
            group.interactable = group.blocksRaycasts = false;
            var marker = new GameObject("Attack Advantage", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            marker.gameObject.layer = caption.gameObject.layer;
            marker.transform.SetParent(caption.transform, false);
            marker.sprite = Resources.Load<Sprite>("PlayerCareer/Chess/Feedback/Icons/IconDamage");
            marker.rectTransform.sizeDelta = new Vector2(36, 36);
            marker.raycastTarget = false;
            var entry = new Entry { Caption = caption, Advantage = marker, Group = group };
            entries.Add(entry);
            return entry;
        }

        internal void Tick(float seconds)
        {
            foreach (var entry in entries)
            {
                if (!entry.Caption.gameObject.activeSelf)
                    continue;
                entry.Time += seconds;
                if (entry.Time < 0)
                    continue;
                if (entry.Time >= 1)
                {
                    entry.Caption.gameObject.SetActive(false);
                    continue;
                }
                var box = entry.Caption.rectTransform;
                box.anchorMin = box.anchorMax = stage.Viewport(entry.Cell, 2f);
                box.anchoredPosition = Vector2.up * (entry.Lift + Rise * entry.Time);
                entry.Group.alpha = 1 - Mathf.Abs(2 * entry.Time - 1);
            }
        }
    }
}
