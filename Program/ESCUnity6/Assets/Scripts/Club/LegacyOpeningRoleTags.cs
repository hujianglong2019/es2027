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

        internal static string Description(string position, bool fps)
        {
            if (fps)
            {
                switch (position)
                {
                    case "EntryFragger": return LegacyTitleGameSettings.Localize(
                        "率先突入防线，为队友打开进攻空间。", "Enters the site first and creates openings for teammates.");
                    case "Support": return LegacyTitleGameSettings.Localize(
                        "用投掷物掩护突破手，并在队友倒下时及时补枪。",
                        "Uses grenades to cover the entry fragger and trades kills for teammates.");
                    case "Lurker": return LegacyTitleGameSettings.Localize(
                        "根据场上局势调整位置，伺机从侧翼或后方突袭。",
                        "Adapts to the round and catches opponents off guard on the flank.");
                    case "IGL": return LegacyTitleGameSettings.Localize(
                        "判断局势，制定战术，指挥队友配合行动。", "Reads the round, calls tactics and coordinates the team.");
                    case "Sniper": return LegacyTitleGameSettings.Localize(
                        "用狙击枪控制远距离交火的路线。", "Controls long sightlines with a sniper rifle.");
                }
            }
            return LegacyOpeningCoachView.TrainingPositionName(position);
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
