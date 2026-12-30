using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace ESportsClub.Club
{
    // UIMultilayerTag uses the front badge at rest and fans out other positions on hover.
    internal sealed class LegacyOpeningRoleTags : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        private Vector2[] offsets;
        private int sibling;
        private bool profile;
        private CanvasGroup competition, lineup;
        private float competitionAlpha, lineupAlpha;

        internal static void Bind(Transform root, IReadOnlyList<string> list, Func<string, string> label,
            bool profile = false)
        {
            if (!root.TryGetComponent<LegacyOpeningRoleTags>(out var tags))
                tags = root.gameObject.AddComponent<LegacyOpeningRoleTags>();
            tags.profile = profile;
            tags.Collapse();
            for (int index = 0; index < root.childCount; index++)
            {
                var tag = root.Find("Position" + (index + 1));
                bool active = index < list.Count;
                tag.gameObject.SetActive(active);
                if (!active)
                    continue;
                var text = tag.Find("Text").GetComponent<Text>();
                if (profile)
                {
                    var badge = tag.GetComponent<Image>();
                    badge.raycastTarget = true;
                    if (index > 0)
                        badge.color = root.Find("Position1").GetComponent<Image>().color * new Color(.88f, .88f, .88f);
                    text.color = Color.black;
                }
                text.resizeTextMaxSize = text.fontSize;
                text.resizeTextMinSize = 12;
                text.resizeTextForBestFit = true;
                text.text = label(list[index]);
            }
        }

        internal void Collapse()
        {
            if (offsets == null)
            {
                sibling = transform.GetSiblingIndex();
                offsets = new Vector2[transform.childCount];
                for (int i = 0; i < offsets.Length; i++)
                    offsets[i] = Tag(i).anchoredPosition;
                foreach (var button in GetComponentsInChildren<Button>(true))
                    button.enabled = false;
            }
            ResetTags();
            transform.SetSiblingIndex(sibling);
        }

        private RectTransform Tag(int index) => (RectTransform)transform.Find("Position" + (index + 1));

        public void OnPointerEnter(PointerEventData eventData)
        {
            if (offsets == null || offsets.Length < 2 || !Tag(1).gameObject.activeSelf)
                return;
            if (profile)
            {
                var person = transform.parent.parent;
                transform.parent.SetAsLastSibling();
                Hide(person.Find("start"), ref lineup, ref lineupAlpha);
                if (offsets.Length > 2 && Tag(2).gameObject.activeSelf)
                    Hide(person.Find("competition"), ref competition, ref competitionAlpha);
            }
            transform.SetAsLastSibling();
            for (int i = 1; i < offsets.Length; i++)
            {
                // The profile fits one tag to either side. Keep the primary tag under the pointer.
                int offset = profile && i == 2 ? -1 : i;
                Tag(i).anchoredPosition = offsets[0] + Vector2.right * (Tag(0).rect.width * offset);
            }
        }

        public void OnPointerExit(PointerEventData eventData) => Collapse();

        // Avoid leaving fragments of the league and lineup captions behind the expanded tags.
        private static void Hide(Transform caption, ref CanvasGroup group, ref float previous)
        {
            if (caption == null || group != null || !caption.gameObject.activeSelf) return;
            if (!caption.TryGetComponent(out group))
                group = caption.gameObject.AddComponent<CanvasGroup>();
            previous = group.alpha;
            group.alpha = 0;
        }

        private void ResetTags()
        {
            if (competition != null) competition.alpha = competitionAlpha;
            if (lineup != null) lineup.alpha = lineupAlpha;
            competition = lineup = null;
            for (int i = 1; i < offsets.Length; i++)
                Tag(i).anchoredPosition = offsets[i];
        }

        private void OnDisable()
        {
            if (profile && offsets != null)
                ResetTags();
        }
    }
}
