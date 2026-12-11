using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using Activity = ESportsClub.Club.LegacyOpeningCoachOptions.TeamActivity;

namespace ESportsClub.Club
{
    internal static class LegacyOpeningTeamActivityCard
    {
        private static readonly string[] Relations = { "恶劣", "冷漠", "普通", "友好", "亲密" };
        private static readonly Lazy<Sprite[]> Icons = new(() => Resources.LoadAll<Sprite>("UI/common2"));

        [Serializable]
        private sealed class Labels
        {
            public Entry[] labels;
        }

        [Serializable]
        private struct Entry
        {
            public string key, text;
        }

        private static readonly Lazy<Dictionary<string, string>> Copy = new(() =>
        {
            var source = Resources.Load<TextAsset>("Configuration/LegacyOpening/TeamBuildingLabels") ??
                throw new InvalidDataException("The original team building localization is missing.");
            return JsonUtility.FromJson<Labels>(source.text).labels.ToDictionary(entry => entry.key, entry => entry.text,
                StringComparer.OrdinalIgnoreCase);
        });

        internal static string Localize(string key) => Copy.Value.TryGetValue(key, out string label) ? label : key;

        internal static string RelationName(int relation) => Relations[relation + 2];
        internal static string Name(Activity activity) => Localize(activity.NameKey);

        internal static void Show(Transform card, Activity activity, bool compact = false)
        {
            Text(card, compact ? "name" : "Name", Name(activity));
            Text(card, compact ? "desc" : "Desc", Localize(activity.DescriptionKey));
            card.Find(compact ? "icon" : "Icon").GetComponent<Image>().sprite =
                Icons.Value.Single(sprite => sprite.name == activity.Icon);
            if (compact)
                return;

            Text(card, "Request", activity.Scope.Count == Relations.Length ? "全部" :
                string.Join(",", activity.Scope.Select(RelationName)));
            Text(card, "Number", activity.MinMembers == activity.MaxMembers
                ? activity.MinMembers.ToString()
                : $"{activity.MinMembers}-{activity.MaxMembers}");
            Text(card, "Time", activity.Days + "天");
            Text(card, "Cost", LegacyTitleGameSettings.FormatMoney(activity.Cost));
            SetRating(card.Find("Effect"), activity.Effect);
            SetRating(card.Find("Risk"), activity.Risk);
        }

        internal static void Text(Transform row, string path, string value) =>
            row.Find(path).GetComponent<Text>().text = value;

        private static void SetRating(Transform container, float rating)
        {
            // The authored mask advances along the five segments, including partial fill.
            var track = container.GetChild(1);
            var progress = (RectTransform)track.Find("valuemask");
            int index = Mathf.Clamp(Mathf.CeilToInt(rating) - 1, 0, 4);
            var segment = (RectTransform)track.GetChild(index);
            float width = segment.anchoredPosition.x + segment.sizeDelta.x * Mathf.Clamp01(rating - index);
            progress.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, width);
        }
    }
}
