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
            internal float Left, Right;
            internal Vector2 Offset;
            internal bool Placed;
        }

        private readonly List<Entry> entries = new();
        private readonly List<Rect> occupied = new(20);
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
            // The original attack log and tower both show the integer damage
            // returned by DamageInWarChess, including a fully absorbed hit.
            // Keep the extra shield caption above that number while both rise.
            if (hit.ShieldAbsorbed > 0)
                Add(hit.TargetPosition, Localize($"护盾吸收 {hit.ShieldAbsorbed:0.##}", $"Blocked {hit.ShieldAbsorbed:0.##}"),
                    new Color32(109, 230, 255, 255), lift: CaptionHeight - Rise * Stagger + 4f);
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
            free.Caption.fontSize = free.Caption.resizeTextMaxSize = message.Length > 5 ? 30 : 50;
            float half = Mathf.Min(free.Caption.preferredWidth, free.Caption.rectTransform.rect.width) * .5f;
            free.Left = free.Right = half + 4f;
            free.Group.alpha = 0;
            free.Advantage.gameObject.SetActive(advantage);
            if (advantage)
            {
                free.Advantage.color = color;
                free.Advantage.rectTransform.anchoredPosition = Vector2.left * (half + 22);
                free.Left += 40;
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

        // Both the HUD and the board fill the same viewport. Reserve the entire rise,
        // including the advantage star, before the fade starts. Staggered hits on the
        // same cell share a translation so their relative timing and spacing survive.
        internal void Arrange(Rect[] bars, int count)
        {
            occupied.Clear();
            foreach (var entry in entries)
                entry.Placed = !entry.Caption.gameObject.activeSelf;
            foreach (var first in entries)
            {
                if (first.Placed)
                    continue;
                if (occupied.Count == 0)
                    for (int i = 0; i < count; i++)
                        Reserve(bars[i]);
                var size = viewport.rect.size;
                var anchor = stage.Viewport(first.Cell, 2f);
                var origin = Vector2.Scale(size, anchor);
                float left = 0, right = 0, low = first.Lift, high = first.Lift;
                foreach (var item in entries)
                {
                    if (item.Placed || item.Cell != first.Cell)
                        continue;
                    left = Mathf.Max(left, item.Left);
                    right = Mathf.Max(right, item.Right);
                    low = Mathf.Min(low, item.Lift);
                    high = Mathf.Max(high, item.Lift);
                }
                var path = Rect.MinMaxRect(origin.x - left, origin.y + low - CaptionHeight / 2,
                    origin.x + right, origin.y + high + Rise + CaptionHeight / 2);
                var offset = ClearPath(path, size);
                path.position += offset;
                Reserve(path);
                foreach (var item in entries)
                {
                    if (item.Placed || item.Cell != first.Cell)
                        continue;
                    item.Placed = true;
                    item.Offset = offset;
                    var box = item.Caption.rectTransform;
                    box.anchorMin = box.anchorMax = anchor;
                    box.anchoredPosition = offset + Vector2.up * (item.Lift + Rise * Mathf.Max(0, item.Time));
                }
            }
        }

        private void Reserve(Rect area)
        {
            int at = occupied.Count;
            while (at > 0 && occupied[at - 1].yMin > area.yMin)
                at--;
            occupied.Insert(at, area);
        }

        private Vector2 ClearPath(Rect path, Vector2 size)
        {
            // For a fixed horizontal offset, the lowest clear path is found in one
            // bottom-to-top pass. Try the original column and each neighbouring edge.
            var best = Vector2.zero;
            float cost = float.PositiveInfinity;
            Try(0);
            foreach (var area in occupied)
            {
                Try(area.xMin - path.xMax - 1);
                Try(area.xMax - path.xMin + 1);
            }
            return best;

            void Try(float x)
            {
                x = Mathf.Clamp(x, -path.xMin, size.x - path.xMax);
                if (x * x >= cost)
                    return;
                float y = Mathf.Max(0, -path.yMin);
                foreach (var area in occupied)
                    if (path.xMax + x > area.xMin && path.xMin + x < area.xMax &&
                        path.yMax + y > area.yMin && path.yMin + y < area.yMax)
                        y = area.yMax - path.yMin + 1;
                float overlap = Mathf.Max(0, path.yMax + y - size.y + 110f);
                float distance = x * x + y * y + 4 * overlap * overlap;
                if (distance < cost)
                {
                    cost = distance;
                    best = new Vector2(x, y);
                }
            }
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
                entry.Caption.rectTransform.anchoredPosition = entry.Offset + Vector2.up * (entry.Lift + Rise * entry.Time);
                entry.Group.alpha = 1 - Mathf.Abs(2 * entry.Time - 1);
            }
        }
    }
}
