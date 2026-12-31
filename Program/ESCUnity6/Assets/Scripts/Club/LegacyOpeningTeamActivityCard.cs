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

        // Resolve at display time. Activity keys, staff specialties and historical mail stay language neutral.
        internal static string Localize(string key)
        {
            if (!Copy.Value.TryGetValue(key, out string label))
                return key;
            if (!LegacyTitleGameSettings.English)
                return label;
            const string prefix = "STRINGS.CONFIG.TEAM_RELATION.TB_TEAMBUILDING";
            if (!key.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                return label;
            return key.Substring(prefix.Length).ToUpperInvariant() switch
            {
                "NAME1" => "Battle royale", "NAME2" => "Hiking", "NAME3" => "Outdoor adventure",
                "NAME4" => "Movie night", "NAME5" => "3D movie night", "NAME6" => "Beef noodles",
                "NAME7" => "Street food", "NAME8" => "Hot pot", "NAME9" => "Live music bar",
                "NAME10" => "Concert", "NAME11" => "Private party", "NAME12" => "Yacht party",
                "NAME101" => "Air grievances", "NAME102" => "Share dreams", "NAME103" => "Talk about life",
                "NAME104" => "Advice from a friend", "NAME105" => "Heart-to-heart over drinks",
                "NAME201" => "Encouragement I", "NAME202" => "Encouragement II", "NAME203" => "Encouragement III",
                "NAME204" => "Goals with friends I", "NAME205" => "Goals with friends II",
                "NAME206" => "Team motivation I", "NAME207" => "Team motivation II",
                "NAME208" => "Motivation with friends I", "NAME209" => "Motivation with friends II",
                "DESC1" => "Playing battle royale together may bring teammates closer.",
                "DESC2" => "A group hike may bring teammates closer.",
                "DESC3" => "Exploring the outdoors together may improve relationships.",
                "DESC4" or "DESC5" => "Seeing a new movie together may improve relationships.",
                "DESC6" or "DESC7" or "DESC8" => "Talking over dinner may bring teammates closer.",
                "DESC9" => "Relaxing together at a music bar may improve relationships.",
                "DESC10" => "Seeing a favorite artist live may bring teammates closer.",
                "DESC11" => "A private party may bring teammates closer.",
                "DESC12" => "Unwinding together on a yacht may improve relationships.",
                "DESC101" or "DESC102" or "DESC103" or "DESC104" or "DESC105" =>
                    "Talking things over may give a player more time to reconsider or resolve their concern.",
                "DESC201" or "DESC202" or "DESC203" => "Encouraging each other may raise morale.",
                "DESC204" or "DESC205" => "Sharing short-term goals may raise morale.",
                "DESC206" or "DESC207" => "Planning the team's next goal together may raise morale.",
                "DESC208" or "DESC209" => "Planning the team's next goal with friends may raise morale.",
                _ => label
            };
        }

        private static readonly string[] EnglishRelations = { "Hostile", "Cold", "Neutral", "Friendly", "Close" };
        internal static string RelationName(int relation) =>
            (LegacyTitleGameSettings.English ? EnglishRelations : Relations)[relation + 2];
        internal static string Name(Activity activity) => Localize(activity.NameKey);

        internal static Sprite Icon(Activity activity) => Icons.Value.Single(sprite => sprite.name == activity.Icon);

        internal static void Show(Transform card, Activity activity, bool compact = false)
        {
            Text(card, compact ? "name" : "Name", Name(activity));
            Text(card, compact ? "desc" : "Desc", Localize(activity.DescriptionKey));
            card.Find(compact ? "icon" : "Icon").GetComponent<Image>().sprite = Icon(activity);
            if (compact)
                return;

            Text(card, "Request", RelationshipRequirement(activity.Scope));
            Text(card, "Number", activity.MinMembers == activity.MaxMembers
                ? activity.MinMembers.ToString()
                : $"{activity.MinMembers}-{activity.MaxMembers}");
            Text(card, "Time", activity.Days + LegacyTitleGameSettings.Localize("天", activity.Days == 1 ? " day" : " days"));
            Text(card, "Cost", LegacyTitleGameSettings.FormatMoney(activity.Cost));
            SetRating(card.Find("Effect"), activity.Effect);
            SetRating(card.Find("Risk"), activity.Risk);
        }

        private static string RelationshipRequirement(IReadOnlyList<int> scope)
        {
            if (scope.Count == Relations.Length)
                return LegacyTitleGameSettings.Localize("全部", "All");
            if (LegacyTitleGameSettings.English && scope.Count > 1 && scope.Max() - scope.Min() + 1 == scope.Count)
            {
                if (scope.Max() == 2)
                    return RelationName(scope.Min()) + " or better";
                if (scope.Min() == -2)
                    return RelationName(scope.Max()) + " or worse";
            }
            return string.Join(",", scope.Select(RelationName));
        }

        internal static void Text(Transform row, string path, string value)
        {
            var label = row.Find(path).GetComponent<Text>();
            if (path == "desc")
                label.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, 46f);
            if (path is "head/nickname" or "Request" or "desc" or "Desc" or "name" or "relation" or "waring/Text")
            {
                label.horizontalOverflow = HorizontalWrapMode.Wrap;
                label.resizeTextMinSize = 10;
                label.resizeTextMaxSize = label.fontSize;
                label.resizeTextForBestFit = true;
                label.lineSpacing = .9f;
                label.supportRichText = false;
            }
            label.text = value;
        }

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
