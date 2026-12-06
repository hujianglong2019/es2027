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

        internal void ShowTraining(Sprite logo, string name, IReadOnlyList<string> positions)
        {
            if (positions.Count > positionTags.Length)
                throw new InvalidOperationException($"Training plan '{name}' exceeds the original position tag slots.");
            icon.sprite = logo;
            title.text = name;
            for (int i = 0; i < positionTags.Length; i++)
            {
                positionTags[i].transform.parent.gameObject.SetActive(i < positions.Count);
                if (i < positions.Count)
                    positionTags[i].text = positions[i];
            }
        }

        internal void ShowActivity(Sprite logo, string name, string summary)
        {
            icon.sprite = logo;
            title.text = name;
            description.text = summary;
        }
    }
}
