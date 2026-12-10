using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using Team = ESportsClub.Club.LegacyPlayerCareer.ThirdEveningPracticeTeam;
using Member = ESportsClub.Club.LegacyPlayerCareer.ThirdEveningPracticeMember;
using Object = UnityEngine.Object;

namespace ESportsClub.Club
{
    internal sealed class LegacyPlayerCareerEveningOpponentView
    {
        private static readonly string[] Positions = { "\u4e0a\u5355", "\u6253\u91ce", "\u4e2d\u5355", "\u5c04\u624b", "\u8f85\u52a9" };
        private readonly GameObject root;
        private readonly ScrollRect scroll;
        private readonly Transform template;
        private readonly Text detail;
        private readonly Sprite portrait;
        private readonly List<Transform> rows = new();
        private IReadOnlyList<Team> teams = Array.Empty<Team>();
        private int selected;

        internal LegacyPlayerCareerEveningOpponentView(Transform parent, Font font, Action close)
        {
            root = LegacyOpeningCareerMenu.Instantiate("PlayerCareer/Practice/opponent", parent,
                "Original Player Career Evening Opponents", font);
            scroll = root.transform.Find("Content").GetComponent<ScrollRect>();
            template = scroll.content.Find("Item");
            template.gameObject.SetActive(false);

            detail = TextAt(root.transform, "Times");
            detail.gameObject.name = "Player Career Evening Opponent Member";
            detail.supportRichText = false;
            detail.gameObject.SetActive(true);
            detail.rectTransform.anchoredPosition += Vector2.up * 56f;
            var title = TextAt(root.transform, "Bg/Title");
            title.text = "\u53cb\u8c0a\u8d5b\u5bf9\u624b";
            title.verticalOverflow = VerticalWrapMode.Overflow;
            var back = LegacyOpeningCareerMenu.Bind(root.transform, "BtnConfirm", "Close Player Career Evening Opponents", () =>
            {
                Hide();
                close();
            });
            back.transform.Find("Image").gameObject.SetActive(false);
            back.GetComponentInChildren<Text>(true).text = "\u8fd4\u56de";
            portrait = Resources.Load<Sprite>("PlayerCareer/Training/blackRoleHead");
            Hide();
        }

        internal void Show(IReadOnlyList<Team> availableTeams)
        {
            teams = availableTeams;
            root.transform.SetAsLastSibling();
            root.SetActive(true);
            for (int index = 0; index < teams.Count; index++)
            {
                if (index == rows.Count)
                    AddRow(index, teams[index].members.Length);
                SetTeam(rows[index], teams[index]);
            }
            for (int index = teams.Count; index < rows.Count; index++)
                rows[index].gameObject.SetActive(false);
            selected = -1;
            detail.text = "";
            if (teams.Count > 0)
                Select(0, 0);
            LayoutRebuilder.ForceRebuildLayoutImmediate(scroll.content);
            scroll.StopMovement();
            scroll.verticalNormalizedPosition = 1f;
        }

        internal void Hide() => root.SetActive(false);

        private void AddRow(int index, int memberCount)
        {
            var row = Object.Instantiate(template, scroll.content, false);
            var rowButton = row.GetComponent<Button>();
            rowButton.onClick.RemoveAllListeners();
            rowButton.onClick.AddListener(() => Select(index, 0));
            var highlight = row.Find("Selected").GetComponent<Image>();
            highlight.raycastTarget = false;
            row.Find("Reward/Text/Get").gameObject.SetActive(false);
            var roster = row.Find("Members");
            var first = roster.Find("Member");
            for (int memberIndex = 0; memberIndex < memberCount; memberIndex++)
            {
                int slot = memberIndex;
                var member = memberIndex == 0 ? first : Object.Instantiate(first, roster, false);
                member.gameObject.SetActive(true);
                var button = member.GetComponent<Button>();
                button.onClick.RemoveAllListeners();
                button.onClick.AddListener(() => Select(index, slot));
                member.Find("Icon").GetComponent<Image>().sprite = portrait;
            }
            rows.Add(row);
        }

        private static void SetTeam(Transform row, Team team)
        {
            row.name = $"Select Player Career Evening Opponent {team.id}";
            TextAt(row, "Name").text = team.name;
            row.Find("Selected").gameObject.SetActive(false);
            row.Find("Reward").gameObject.SetActive(team.rewards.Length != 0);
            TextAt(row, "Reward/RewardText").text = string.Join("\n", team.rewards.Select(reward =>
                $"\u89e3\u9501 {reward.name}\u00b7\u666e\u901a\u804c\u4e1a \u901a\u7528\u6280\u5de7"));
            var roster = row.Find("Members");
            for (int slot = 0; slot < team.members.Length; slot++)
            {
                var member = team.members[slot];
                var card = roster.GetChild(slot);
                card.name = $"Inspect Player Career Evening Opponent Member {member.id}";
                TextAt(card, "Level").text = $"Lv. {member.level}";
                TextAt(card, "Position/Text").text = Positions[member.position];
            }
            row.gameObject.SetActive(true);
        }

        private void Select(int index, int slot)
        {
            if (selected >= 0)
                rows[selected].Find("Selected").gameObject.SetActive(false);
            selected = index;
            var team = teams[index];
            Member member = team.members[slot];
            detail.text = $"{team.name}    {member.nickname}    {Positions[member.position]}    Lv. {member.level}";
            rows[selected].Find("Selected").gameObject.SetActive(true);
        }

        private static Text TextAt(Transform parent, string path) => parent.Find(path).GetComponent<Text>();
    }
}
