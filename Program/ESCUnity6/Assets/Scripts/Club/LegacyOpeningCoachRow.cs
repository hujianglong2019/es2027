using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace ESportsClub.Club
{
    public sealed class LegacyOpeningCoachRow : MonoBehaviour
    {
        [SerializeField] private Image icon;
        [SerializeField] private Text title, description;
        [SerializeField] private Text[] positionTags;
        private Action<RectTransform> showInfo, hideInfo;

        internal void BindInfo(Action<RectTransform> enter, Action<RectTransform> exit)
        {
            showInfo = enter;
            hideInfo = exit;
        }

        internal void ShowInfo(RectTransform anchor) => showInfo?.Invoke(anchor);
        internal void HideInfo(RectTransform anchor) => hideInfo?.Invoke(anchor);

        internal void ShowTraining(Sprite logo, string name, IReadOnlyList<string> positions)
        {
            icon.sprite = logo;
            title.text = name;
            ShowPositions(positionTags, positions, name);
        }

        internal void ShowActivity(Sprite logo, string name, string summary)
        {
            icon.sprite = logo;
            title.text = name;
            description.text = summary;
        }

        internal static void ShowPositions(Text[] tags, IReadOnlyList<string> positions, string name)
        {
            if (positions.Count > tags.Length)
                throw new InvalidOperationException($"Training plan '{name}' exceeds the original position tag slots.");
            for (int i = 0; i < tags.Length; i++)
            {
                tags[i].transform.parent.gameObject.SetActive(i < positions.Count);
                if (i < positions.Count)
                    tags[i].text = positions[i];
            }
        }
    }
}
