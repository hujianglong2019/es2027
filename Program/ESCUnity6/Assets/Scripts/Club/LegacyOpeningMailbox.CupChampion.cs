using System;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using static ESportsClub.Club.LegacyTitleGameSettings;
using PrizeLetter = ESportsClub.Club.LegacyOpeningCupChampion.Letter;

namespace ESportsClub.Club
{
    public sealed partial class LegacyOpeningMailbox
    {
        private RectTransform championPaper;

        private void HideChampionLetter()
        {
            if (championPaper == null) return;
            CloseLetterMember();
            championPaper.gameObject.SetActive(false);
            Destroy(championPaper.gameObject);
            championPaper = null;
        }

        private void ShowChampionLetter(PrizeLetter letter)
        {
            var paper = championPaper = CreateMailPaper("Champion Player Award");
            var scroll = CreateClubLetterScroll(paper, "champion", "Content_ExtraPotential");
            var content = scroll.content;
            var players = letter.Data.lineup;
            string instructions = Localize(
                "请选择一名夺冠首发选手。符合星级要求、能力已达上限且突破失败或已全部完成的选手，可提高潜力上限。\n<color=#E4B750>其他选手可获得基础士气奖励。确认或放弃后无法更改。</color>",
                "Choose a starter. Players at their limit who meet the star requirement and have failed or completed all challenges can gain potential.\n<color=#E4B750>Others gain base morale. Giving or declining the award is final.</color>");
            var intro = ClubLetterText(content, "Content", instructions);
            intro.supportRichText = true;
            PlaceLetterRow(intro.rectTransform, 4, 84);
            intro.alignment = TextAnchor.MiddleLeft;
            intro.horizontalOverflow = HorizontalWrapMode.Wrap;
            intro.fontSize = intro.resizeTextMaxSize = 20;
            var panel = (RectTransform)content.Find("Members");
            int height = (players.Length + 1) / 2 * 150 - 20;
            PlaceLetterRow(panel, 94, height);
            content.sizeDelta = new Vector2(1055, 104 + height);
            var template = (RectTransform)panel.Find("0");
            var choices = new Button[players.Length];
            var marks = new GameObject[players.Length];
            int selected = letter.Data.choice;
            Button give = null, skip = null;
            for (int i = players.Length - 1; i >= 0; --i)
            {
                int index = i;
                var player = players[i];
                var row = i == 0 ? template : Instantiate(template, panel, false);
                if (i != 0) row.SetSiblingIndex(1);
                row.gameObject.SetActive(true);
                var person = row.Find("person1");
                var head = person.Find("Head");
                foreach (string slot in new[] { "Style", "potential", "value", "Head/id" })
                    person.Find(slot).gameObject.SetActive(false);
                var member = league.AllPlayerMembers.FirstOrDefault(item => item.Id == player.id);
                var retired = member == null ? league.RetiredPlayers.FirstOrDefault(r =>
                    r.Member.Id == player.id && r.Day <= currentDate.Date) : null;
                if (member != null || retired != null)
                    LegacyOpeningTeamBuildingView.ShowPortrait(head, member ?? retired.Member);
                else
                    foreach (string layer in new[] { "head", "hair", "glass", "bread" })
                        head.Find(layer).gameObject.SetActive(false);
                var profile = LegacyOpeningSocialPanel.Wire(head, "Champion Portrait " + i, () =>
                {
                    if (paper != championPaper || showingSocial?.Champion != letter) return;
                    var current = league.AllPlayerMembers.FirstOrDefault(item => item.Id == player.id);
                    if (current != null) ShowLetterMember(current);
                    else if (retired != null) RetiredProfileRequested?.Invoke(retired);
                });
                profile.interactable = member != null || retired != null;
                var name = ClubLetterText(person, "Name", player.name, 11);
                name.alignment = TextAnchor.MiddleLeft;
                var position = person.Find("Position/Position");
                foreach (Transform item in position)
                    item.gameObject.SetActive(item.name == "Position1");
                string role = league.GameType == LegacyOpeningConfig.Game.FPS
                    ? LegacyOpeningFpsPresentation.RoleLabel(player.position)
                    : LegacyOpeningCoachView.TrainingPositionName(player.position);
                var roleText = ClubLetterText(position.Find("Position1"), "Text", role, 10);
                roleText.alignment = TextAnchor.MiddleCenter;
                roleText.color = Color.black;
                roleText.verticalOverflow = VerticalWrapMode.Overflow;
                LegacyOpeningScoutSearchView.Stars(person.Find("overall"), player.stars * 20f);

                // Translate the actual integer increase with the same scale as the roster's potential stars.
                float starGain = (float)player.gain / league.PlayerTeam.Members[0].Draft.Abilities.Count *
                    league.RatingMagnification / 20f;
                string gain = player.gain != 0
                    ? Localize($"潜力上限 +{starGain:0.###} 星", $"Potential limit\n+{starGain:0.###} stars")
                    : Localize($"基础士气 +{letter.Morale:0.##}", $"Base morale +{letter.Morale:0.##}");
                var value = ClubLetterText(row, "TextMeshPro Text",
                    member == null && letter.Pending ? Localize("已离队", "Left the club") : gain);
                value.fontSize = value.resizeTextMaxSize = 19;
                value.alignment = TextAnchor.MiddleLeft;
                value.horizontalOverflow = HorizontalWrapMode.Wrap;
                row.Find("ShineBG").gameObject.SetActive(false);
                marks[i] = row.Find("Select").gameObject;
                // The selection frame covers the card, including the separate player portrait button.
                foreach (var layer in marks[i].GetComponentsInChildren<Graphic>(true))
                    layer.raycastTarget = false;
                var select = choices[i] = LegacyOpeningSocialPanel.Wire(row, "Champion Choice " + i, () =>
                {
                    if (paper != championPaper || !letter.Pending || member == null) return;
                    selected = index + 1;
                    Refresh();
                });
                select.interactable = letter.Pending && member != null;
                if (select.interactable && (selected == 0 || selected > i + 1)) selected = i + 1;
            }
            give = CreateFinanceMailConfirmation(paper, "Give Champion Award", () => Decide(selected));
            skip = Instantiate(give, give.transform.parent, false);
            skip.name = "Decline Champion Award";
            ((RectTransform)skip.transform).anchoredPosition += Vector2.left * 165;
            skip.onClick.RemoveAllListeners();
            skip.onClick.AddListener(() => Decide(0));
            Refresh();
            socialGroups[showingSocial.Key].SetReadState(true, selected: true);
            RefreshUnreadCount();
            LayoutRebuilder.ForceRebuildLayoutImmediate(content);
            scroll.verticalNormalizedPosition = 1;

            void Refresh()
            {
                for (int i = 0; i < players.Length; ++i)
                {
                    marks[i].SetActive(selected == i + 1);
                    if (!letter.Pending) choices[i].interactable = false;
                }
                Caption(give, letter.Pending || selected == 0 ? Localize("确认奖励", "Give award") :
                    Localize("已奖励", "Awarded"), letter.Pending && selected > 0);
                Caption(skip, !letter.Pending && selected == 0 ? Localize("已放弃", "Declined") :
                    Localize("放弃奖励", "Decline"), letter.Pending);
            }

            void Decide(int choice)
            {
                if (paper != championPaper || showingSocial?.Champion != letter ||
                    !league.ChampionAwards.Answer(letter, choice, currentDate)) return;
                CloseLetterMember();
                selected = letter.Data.choice;
                Refresh();
                socialGroups[showingSocial.Key].SetReadState(true, selected: true);
                RefreshUnreadCount();
                SocialNoticeChanged?.Invoke();
            }

            static void Caption(Button action, string title, bool active)
            {
                SetFinanceMailConfirmation(action, active);
                var text = action.transform.GetChild(0).GetComponent<Text>();
                text.text = title;
                text.resizeTextMaxSize = text.fontSize;
                text.resizeTextMinSize = 12;
                text.resizeTextForBestFit = true;
            }
        }
    }
}
