using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using Panel = ESportsClub.Club.LegacyOpeningSocialPanel;
using static ESportsClub.Club.LegacyTitleGameSettings;

namespace ESportsClub.Club
{
    internal sealed partial class LegacyOpeningStandingsView
    {
        private Dictionary<string, Sprite> logos;
        private Dictionary<string, string> leagueLabels;
        private Text introHeading, ruleHeading, intro, rule;

        private void BindAbout()
        {
            logos = Resources.LoadAll<Sprite>("UI/league_logos").ToDictionary(image => image.name);
            leagueLabels = LegacyLeagueSelectionView.LoadLeagueLabels();
            var about = root.Find("About");
            var info = about.Find("introducution");
            var rules = about.Find("rules");
            introHeading = Panel.Copy(info, "Title");
            ruleHeading = Panel.Copy(rules, "Title");
            intro = Panel.Copy(info, "bg/Text");
            rule = Panel.Copy(rules, "bg/Text");
            info.Find("bg/leagueIcon/phase").gameObject.SetActive(false);
            foreach (var text in new[] { intro, rule })
            {
                var fitter = text.GetComponent<ContentSizeFitter>();
                if (fitter != null)
                    fitter.enabled = false;
                text.horizontalOverflow = HorizontalWrapMode.Wrap;
                text.verticalOverflow = VerticalWrapMode.Truncate;
                text.resizeTextMaxSize = 21;
                text.alignment = TextAnchor.MiddleCenter;
            }
            Panel.Place(intro.transform, 25, 261, 981, 217);
            Panel.Place(rule.transform, 26, 533, 979, 142);
            rule.fontStyle = FontStyle.Normal;
            ruleHeading.fontStyle = FontStyle.Normal;
        }

        private void ShowLeagueLogo(Transform icon)
        {
            var logo = icon.GetComponent<Image>();
            logo.sprite = logos[competition.Icon];
            logo.preserveAspect = true;
            var label = Panel.Copy(icon, "name");
            label.text = competition.DisplayName;
            if (icon.parent.name == "Name")
                label.alignment = TextAnchor.MiddleLeft;
            else
                label.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, 850);
            label.resizeTextMaxSize = 21;
        }

        private void ShowAbout()
        {
            introHeading.text = Localize("介绍", "Introduction");
            ruleHeading.text = Localize("赛制", "Format");
            ShowLeagueLogo(root.Find("About/introducution/bg/leagueIcon"));
            string Prize(int rank) => FormatMoney(competition.RankPrize(rank));
            int games = rounds.Length;
            int bestOf = rounds[0][0].MatchType;
            string window = FormatDate(rounds[0][0].Date) + " – " + FormatDate(rounds[^1][^1].Date);
            intro.text = Localize(
                $"{competition.Abbreviation}　{competition.ClubCount} 支战队　{window}\n常规赛 {games} 轮　BO{bestOf}\n" +
                $"胜 3 分　平 1 分　负 0 分\n冠军 {Prize(1)}　亚军 {Prize(2)}　季军 {Prize(3)}",
                $"{competition.Abbreviation}    {competition.ClubCount} teams    {window}\n{games} regular-season rounds    BO{bestOf}\n" +
                $"Win 3 pts    Draw 1 pt    Loss 0 pts\n1st {Prize(1)}    2nd {Prize(2)}    3rd {Prize(3)}");
            rule.text = LegacyLeagueSelectionView.LeagueRule(competition.RuleKey, leagueLabels[competition.RuleKey]);
        }
    }
}
