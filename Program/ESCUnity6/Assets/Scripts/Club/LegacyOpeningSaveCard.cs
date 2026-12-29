using System;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using static ESportsClub.Club.LegacyTitleGameSettings;

namespace ESportsClub.Club
{
    // Bind the two different "date" siblings in the original UISaveGamesItemInfo.
    internal sealed class LegacyOpeningSaveCard
    {
        private readonly Transform panel;
        private readonly GameObject[] fields;
        private readonly Text title, club, day, local, money, competition, size, created, modified;
        private readonly LegacyClubBadgeView badge;
        private readonly Image icon;
        private LegacyCreateClubConfig config;
        private Sprite[] logos;

        internal LegacyOpeningSaveCard(Transform panel, Font font)
        {
            this.panel = panel;
            var info = panel.Find("info");
            fields = info.Cast<Transform>().Where(t => t.gameObject.activeSelf).Select(t => t.gameObject).ToArray();
            title = Caption(panel.Find("title"));
            var dates = info.Cast<Transform>().Where(t => t.name == "date").ToArray();
            day = Caption(dates.Single(t => t.Find("value") == null));
            created = Caption(dates.Single(t => t.Find("value") != null).Find("value"));
            local = Caption(info.Find("local"));
            money = Caption(info.Find("money/money"));
            size = Caption(info.Find("filesize/value"));
            modified = Caption(info.Find("modify/value"));
            club = Caption(info.Find("clubicon/name"), 22);
            badge = LegacyClubBadgeView.BindOriginal(info.Find("clubicon"));
            icon = info.Find("leagueIcon").GetComponent<Image>();
            icon.preserveAspect = true;
            competition = Caption(icon.transform.Find("name"), 17);
            // The source TMP label has a first-line baseline offset. Center uGUI on the emblem.
            var bounds = competition.rectTransform;
            bounds.anchoredPosition = new Vector2(147f, 0);
            bounds.sizeDelta = new Vector2(236f, 30f);

            Text Caption(Transform node, int pointSize = 0)
            {
                var label = node.GetComponent<Text>() ?? node.gameObject.AddComponent<Text>();
                label.font = font;
                label.supportRichText = false;
                label.raycastTarget = false;
                if (pointSize > 0)
                {
                    label.fontSize = pointSize;
                    label.alignment = TextAnchor.MiddleLeft;
                    label.color = Color.white;
                }
                label.resizeTextForBestFit = true;
                label.resizeTextMinSize = 12;
                label.resizeTextMaxSize = label.fontSize;
                return label;
            }
        }

        internal bool Select(LegacyOpeningCareerLibrary.Entry entry, bool selected)
        {
            bool visible = entry is { Available: true, FileBytes: > 0 };
            panel.gameObject.SetActive(selected);
            foreach (var field in fields)
                field.SetActive(visible);
            title.text = visible ? entry.DisplayName : Localize("存档预览", "Save preview");
            if (!visible)
                return false;

            club.text = entry.Club;
            config ??= new LegacyCreateClubConfig();
            try
            {
                badge.ShowFigure(entry.Figure ?? "", config.Colors);
            }
            catch (Exception error) when (error is InvalidDataException or ArgumentException or InvalidOperationException)
            {
                // A damaged badge should never block selecting another file.
                badge.ShowFigure("1_1_1_1_1_1", config.Colors);
            }
            day.text = FormatDate(entry.Day.Value);
            local.text = LegacyRegionLabels.OriginalSave(entry.Nation ?? "", entry.Region);
            var league = LegacyOpeningConfig.SavedLeague(entry.LeagueId);
            competition.text = league.Name;
            logos ??= Resources.LoadAll<Sprite>("UI/league_logos");
            icon.sprite = logos.FirstOrDefault(sprite => sprite.name == league.Icon);
            icon.enabled = icon.sprite != null;
            money.text = entry.LeagueId > 0 ? FormatMoney(entry.Balance) : "—";
            size.text = FormattableString.Invariant($"{entry.FileBytes / 1048576d:F2}MB");
            created.text = FormatDate(entry.CreatedAtUtc.ToLocalTime(), true);
            modified.text = FormatDate(entry.ModifiedAtUtc.ToLocalTime(), true);
            return true;
        }
    }
}
