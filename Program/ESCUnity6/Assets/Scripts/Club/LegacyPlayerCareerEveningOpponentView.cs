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
        private LegacyPlayerCareer career;
        private RectTransform scoutLayer;
        private LegacyPlayerCareerCoachRosterView scout;
        private readonly Action refreshCaptions;
        private readonly ScrollRect scroll;
        private readonly Transform template;
        private readonly Text detail, times;
        private readonly Button confirm, back;
        private readonly Sprite portrait;
        private readonly List<Transform> rows = new();
        private IReadOnlyList<Team> teams = Array.Empty<Team>();
        private int selected;

        internal LegacyPlayerCareerEveningOpponentView(Transform parent, Font font, Action<int> start, Action close)
        {
            root = LegacyOpeningCareerMenu.Instantiate("PlayerCareer/Practice/opponent", parent,
                "Original Player Career Evening Opponents", font);
            scroll = root.transform.Find("Content").GetComponent<ScrollRect>();
            template = scroll.content.Find("Item");
            template.gameObject.SetActive(false);

            times = TextAt(root.transform, "Times");
            times.gameObject.name = "Player Career Daily Practice Remaining";
            times.gameObject.SetActive(true);
            times.verticalOverflow = VerticalWrapMode.Overflow;
            detail = Object.Instantiate(times, times.transform.parent, false);
            detail.gameObject.name = "Player Career Evening Opponent Member";
            detail.supportRichText = false;
            detail.gameObject.SetActive(true);
            PlaceFooter(times, .38f, .70f, TextAnchor.MiddleCenter);
            PlaceFooter(detail, .057f, .38f, TextAnchor.MiddleLeft);
            var title = TextAt(root.transform, "Bg/Title");
            title.text = "友谊赛对手选择";
            title.verticalOverflow = VerticalWrapMode.Overflow;
            if (close != null)
            {
                var originalConfirm = root.transform.Find("BtnConfirm");
                var backClone = (RectTransform)Object.Instantiate(originalConfirm, root.transform, false);
                backClone.name = "BtnBack";
                backClone.anchoredPosition += Vector2.left * 270f;
                back = LegacyOpeningCareerMenu.Bind(root.transform, "BtnBack", "Close Player Career Evening Opponents", () =>
                {
                    Hide();
                    close();
                });
                back.transform.Find("Image").gameObject.SetActive(false);
                back.GetComponentInChildren<Text>(true).text = "返回";
            }
            confirm = LegacyOpeningCareerMenu.Bind(root.transform, "BtnConfirm", "Confirm Player Career Evening Opponent", () =>
            {
                if (selected >= 0 && selected < teams.Count)
                    start(teams[selected].id);
            });
            confirm.GetComponentInChildren<Text>(true).text = "确定";
            portrait = Resources.Load<Sprite>("PlayerCareer/Training/blackRoleHead");
            refreshCaptions = LegacyTitleGameSettings.BindCaptions(root);
            Hide();
        }

        internal void Show(LegacyPlayerCareer state, int remaining, bool attemptReserved = false)
        {
            career = state;
            teams = state.EveningOpponents;
            refreshCaptions();
            root.transform.SetAsLastSibling();
            root.SetActive(true);
            for (int index = 0; index < teams.Count; index++)
            {
                if (index == rows.Count)
                    AddRow(index, teams[index].members.Length);
                SetTeam(rows[index], teams[index], career.HasDefeatedEveningTeam(teams[index].id));
            }
            for (int index = teams.Count; index < rows.Count; index++)
                rows[index].gameObject.SetActive(false);
            selected = -1;
            detail.text = "";
            times.text = LegacyTitleGameSettings.Localize("今天友谊赛可用次数 ", "Friendlies available today ") +
                $"{remaining + (attemptReserved ? 1 : 0)}/3";
            confirm.interactable = teams.Count > 0 && (attemptReserved || remaining > 0);
            if (teams.Count > 0)
                Select(0, 0);
            LayoutRebuilder.ForceRebuildLayoutImmediate(scroll.content);
            scroll.StopMovement();
            scroll.verticalNormalizedPosition = 1f;
        }

        internal void Hide()
        {
            scout?.Hide();
            if (scoutLayer != null)
                scoutLayer.gameObject.SetActive(false);
            root.SetActive(false);
        }

        // The original member callback inspects the selected slot, independently
        // of the team row that will be confirmed for the friendly.
        private void Inspect(int index, int slot)
        {
            var opponent = career.ScoutFriendlyOpponent(teams[index].id);
            if (opponent == null || scout?.IsOpen == true)
                return;
            if (scout == null)
            {
                scoutLayer = LegacyOpeningScheduleView.Rect("Friendly Opponent Overlay", root.transform, Vector2.zero, Vector2.one);
                scoutLayer.gameObject.AddComponent<Image>().color = Color.clear;
                scout = new LegacyPlayerCareerCoachRosterView(scoutLayer, times.font, () => scoutLayer.gameObject.SetActive(false));
            }
            scoutLayer.SetAsLastSibling();
            scoutLayer.gameObject.SetActive(true);
            LegacyOpeningModalBackdrop.Show(scoutLayer, .86f);
            scout.ShowRival(career, opponent, slot);
        }

        internal void UpdateShortcuts() => scout?.UpdateShortcuts();

        internal bool TryConfirm()
        {
            if (scout?.IsOpen == true)
                return true;
            if (!root.activeInHierarchy || !confirm.interactable)
                return false;
            confirm.onClick.Invoke();
            return true;
        }

        internal bool TryBack()
        {
            if (scout?.TryBack() == true)
                return true;
            if (!root.activeInHierarchy || back == null)
                return false;
            back.onClick.Invoke();
            return true;
        }

        private void AddRow(int index, int memberCount)
        {
            var row = Object.Instantiate(template, scroll.content, false);
            var rowButton = row.GetComponent<Button>();
            rowButton.onClick.RemoveAllListeners();
            LegacyPlayerCareerInterfaceAudio.Bind(rowButton, LegacyPlayerCareerInterfaceAudio.Cue.Select);
            rowButton.onClick.AddListener(() => Select(index, 0));
            var highlight = row.Find("Selected").GetComponent<Image>();
            highlight.raycastTarget = false;
            var roster = row.Find("Members");
            var first = roster.Find("Member");
            for (int memberIndex = 0; memberIndex < memberCount; memberIndex++)
            {
                int slot = memberIndex;
                var member = memberIndex == 0 ? first : Object.Instantiate(first, roster, false);
                member.gameObject.SetActive(true);
                var button = member.GetComponent<Button>();
                button.onClick.RemoveAllListeners();
                LegacyPlayerCareerInterfaceAudio.Bind(button, LegacyPlayerCareerInterfaceAudio.Cue.Select);
                button.onClick.AddListener(() => Inspect(index, slot));
                var level = TextAt(member, "Level");
                level.color = new Color32(255, 207, 57, 255);
                LegacyPlayerCareerHeroCatalogView.Fit(level);
                LegacyPlayerCareerHeroCatalogView.Fit(TextAt(member, "Position/Text"));
                member.Find("Icon").GetComponent<Image>().sprite = portrait;
            }
            rows.Add(row);
        }

        private static void SetTeam(Transform row, Team team, bool defeated)
        {
            row.name = $"Select Player Career Evening Opponent {team.id}";
            TextAt(row, "Name").text = team.name;
            row.Find("Selected").gameObject.SetActive(false);
            row.Find("Reward").gameObject.SetActive(team.rewards.Length != 0);
            var rewardCaption = TextAt(row, "Reward/Text");
            rewardCaption.text = LegacyTitleGameSettings.Localize("首胜", "First win");
            rewardCaption.resizeTextForBestFit = true;
            rewardCaption.resizeTextMinSize = Math.Min(12, rewardCaption.fontSize);
            rewardCaption.resizeTextMaxSize = rewardCaption.fontSize;
            row.Find("Reward/Text/Get").gameObject.SetActive(defeated);
            TextAt(row, "Reward/RewardText").text = string.Join("\n", team.rewards.Select(DescribeReward));
            var roster = row.Find("Members");
            for (int slot = 0; slot < team.members.Length; slot++)
            {
                var member = team.members[slot];
                var card = roster.GetChild(slot);
                card.name = $"Inspect Player Career Evening Opponent Member {member.id}";
                TextAt(card, "Level").text = $"Lv. {member.level}";
                TextAt(card, "Position/Text").text = LegacyMobaEnglish.LaneNames(Positions)[member.position];
            }
            row.gameObject.SetActive(true);
        }

        internal static string DescribeReward(LegacyPlayerCareer.ThirdEveningReward reward) =>
            reward.Description;

        private void Select(int index, int slot)
        {
            if (selected >= 0)
                rows[selected].Find("Selected").gameObject.SetActive(false);
            selected = index;
            var team = teams[index];
            Member member = team.members[slot];
            detail.text = $"{team.name}    {member.nickname}    {LegacyMobaEnglish.LaneNames(Positions)[member.position]}    Lv. {member.level}";
            rows[selected].Find("Selected").gameObject.SetActive(true);
        }

        private static void PlaceFooter(Text label, float left, float right, TextAnchor alignment)
        {
            var rect = label.rectTransform;
            rect.anchorMin = new Vector2(left, 0);
            rect.anchorMax = new Vector2(right, 0);
            rect.anchoredPosition = new Vector2(0, 48);
            rect.sizeDelta = new Vector2(0, 38);
            label.alignment = alignment;
            label.color = Color.white;
            label.raycastTarget = false;
        }

        private static Text TextAt(Transform parent, string path) => parent.Find(path).GetComponent<Text>();
    }
}
