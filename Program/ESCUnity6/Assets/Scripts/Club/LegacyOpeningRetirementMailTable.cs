using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using Notice = ESportsClub.Club.LegacyOpeningLeague.RetirementNotice;

namespace ESportsClub.Club
{
    internal sealed class LegacyOpeningRetirementMailTable
    {
        private static readonly (string Key, string Label, string English)[] Columns =
        {
            ("potential", "潜力", "Potential"), ("id", "ID", "ID"), ("age", "年龄", "Age"), ("position", "位置", "Position"),
            ("style", "风格数", "Styles"), ("club", "俱乐部", "Club"), ("nation", "国籍", "Nation"), ("value", "身价", "Value")
        };

        private readonly LegacyOpeningLeague league;
        private readonly RectTransform source, list, panel, content;
        private readonly float rowHeight;
        private readonly ScrollRect scroll;
        private readonly List<RectTransform> rows = new();
        private readonly Transform headings;
        private readonly Action<Notice> openMember;
        private Notice[] members;
        private string sortBy;
        private bool ascending;

        internal LegacyOpeningRetirementMailTable(RectTransform panel, LegacyOpeningLeague league, Font font,
            string description, Action<Notice> openMember)
        {
            this.panel = panel;
            this.league = league;
            this.openMember = openMember;
            var prefab = Resources.Load<GameObject>("UI/Club/mail_content_retired_after_season");
            content = (RectTransform)UnityEngine.Object.Instantiate(prefab, panel, false).transform;
            foreach (var text in content.GetComponentsInChildren<Text>(true))
                text.font = font;
            SetDescription(description);
            headings = content.Find("title");
            foreach (var (key, _, _) in Columns)
            {
                var field = headings.Find(key);
                var label = field.GetComponent<Text>();
                label.resizeTextMaxSize = label.fontSize;
                label.resizeTextMinSize = 13;
                label.resizeTextForBestFit = true;
                field.GetChild(0).gameObject.SetActive(false);
                field.GetComponent<Button>().onClick.AddListener(() => Sort(key));
            }

            // The original disabled the data cell but left its old heading over the club
            // crest. Use the narrow free column between position and crest for the count.
            AlignHeading("position", -103f);
            AlignHeading("style", -12f);
            AlignHeading("club", 111f);
            list = (RectTransform)content.Find("TeamMember");
            source = (RectTransform)list.Find("Item");
            rowHeight = source.sizeDelta.y;
            panel.gameObject.AddComponent<RectMask2D>();
            scroll = panel.gameObject.AddComponent<ScrollRect>();
            scroll.viewport = panel;
            scroll.content = content;
            scroll.horizontal = false;
            scroll.movementType = ScrollRect.MovementType.Clamped;
        }

        private void AlignHeading(string key, float x)
        {
            var rect = (RectTransform)headings.Find(key);
            rect.anchoredPosition = new Vector2(x, rect.anchoredPosition.y);
        }

        internal void SetDescription(string description) => content.Find("description").GetComponent<Text>().text = description;

        internal void Show(IEnumerable<Notice> reportMembers)
        {
            foreach (var (key, label, english) in Columns)
                headings.Find(key).GetComponent<Text>().text = LegacyTitleGameSettings.Localize(label, english);
            members = reportMembers.ToArray();
            sortBy = null;
            panel.gameObject.SetActive(true);
            Sort("potential");
        }

        private void Sort(string column)
        {
            Func<Notice, object> value = column switch
            {
                "potential" => item => item.Member.Draft.Potential,
                "id" => item => item.Member.Draft.PlayerIdentity.Nickname,
                "age" => item => item.Age,
                "position" => item => PositionName(item.Member.Draft.Positions.FirstOrDefault() ?? ""),
                "style" => item => item.Member.Draft.Development.Styles.Count,
                "club" => item => league.GetMatchTeam(item.Member.TeamId).Name,
                "nation" => item => item.Member.Draft.PlayerIdentity.Nation,
                "value" => item => league.RetiredMarketValue(item.Member),
                _ => null
            };
            if (value == null)
                return;
            ascending = sortBy != column || !ascending;
            sortBy = column;
            members = (ascending ? members.OrderBy(value) : members.OrderByDescending(value)).ToArray();
            foreach (Transform header in headings)
            {
                var arrow = header.GetChild(0);
                arrow.gameObject.SetActive(header.name == sortBy);
                arrow.localEulerAngles = new Vector3(0f, 0f, ascending ? 90f : -90f);
            }
            for (int index = 0; index < members.Length; index++)
            {
                if (index == rows.Count)
                {
                    var clone = UnityEngine.Object.Instantiate(source, list, false);
                    var layout = clone.gameObject.AddComponent<LayoutElement>();
                    layout.preferredWidth = source.sizeDelta.x;
                    layout.preferredHeight = rowHeight;
                    rows.Add(clone);
                }
                var row = rows[index];
                Bind(row, members[index], index);
                row.gameObject.SetActive(true);
            }
            for (int index = members.Length; index < rows.Count; index++)
                rows[index].gameObject.SetActive(false);
            LayoutRebuilder.ForceRebuildLayoutImmediate(content);
            scroll.StopMovement();
            scroll.verticalNormalizedPosition = 1f;
        }

        private void Bind(RectTransform row, Notice item, int index)
        {
            var player = item.Member.Draft;
            var identity = player.PlayerIdentity;
            SetText("nickName", identity.Nickname);
            SetText("Age", item.Age.ToString(CultureInfo.InvariantCulture));
            SetText("region", LegacyRegionLabels.Display(identity.Nation, identity.Region));
            SetText("value", LegacyTitleGameSettings.FormatMoney(league.RetiredMarketValue(item.Member)));
            SetText("state", LegacyTitleGameSettings.Localize("退役", "Retired"));
            var flag = row.Find("Nation").GetComponent<Image>();
            LegacyRosterPortraits.ShowNationFlag(flag, identity.Nation);
            var team = league.GetMatchTeam(item.Member.TeamId);
            row.Find("clubicon").GetComponent<LegacyClubBadgeView>().ShowNamedBadge(
                team.Name, team.BadgeFigure, league.IdentityEditConfig.Colors);
            row.GetComponentInChildren<LegacyRosterStars>(true).Show(player.GetPotentialRating(league.RatingMagnification),
                player.GetOverallRating(league.RatingMagnification));
            BindTags(row.Find("Position"), player.Positions, PositionName);
            var styles = (RectTransform)row.Find("Style");
            styles.gameObject.SetActive(true);
            styles.anchoredPosition = new Vector2(458, 0);
            ((RectTransform)styles.Find("Position1")).SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, 48);
            BindTags(styles, new[] { player.Development.Styles.Count.ToString(CultureInfo.InvariantCulture) }, key => key);
            row.Find("follow").gameObject.SetActive(false);
            row.Find("Dropdown").gameObject.SetActive(false);
            row.GetComponent<Image>().color = index % 2 == 0 ? new Color(0.4117647f, 0.62352943f, 0.67058825f, 0.2509804f)
                : new Color(0.30588236f, 0.4117647f, 0.49803922f, 0.2509804f);
            var button = row.GetComponent<Button>();
            button.onClick.RemoveAllListeners();
            button.onClick.AddListener(() => openMember(item));

            void SetText(string key, string text) => row.Find(key).GetComponent<Text>().text = text;
        }

        private string PositionName(string key) => league.GameType == LegacyOpeningConfig.Game.FPS
            ? LegacyOpeningFpsPresentation.RoleLabel(key) : LegacyOpeningCoachView.TrainingPositionName(key);

        private static void BindTags(Transform root, IReadOnlyList<string> list, Func<string, string> label)
        {
            // The original stacked tags must not take the retirement row's profile click.
            if (!root.TryGetComponent<LegacyOpeningRoleTags>(out var tags))
                tags = root.gameObject.AddComponent<LegacyOpeningRoleTags>();
            tags.Collapse();
            for (int index = 0; index < root.childCount; index++)
            {
                var tag = root.Find("Position" + (index + 1));
                bool active = index < list.Count;
                tag.gameObject.SetActive(active);
                if (!active)
                    continue;
                var text = tag.Find("Text").GetComponent<Text>();
                text.resizeTextMaxSize = text.fontSize;
                text.resizeTextMinSize = 12;
                text.resizeTextForBestFit = true;
                text.text = label(list[index]);
            }
        }
    }
}
