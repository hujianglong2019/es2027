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
            var first = rounds[0][0].Date;
            string window = FormatDate(first) + " – " + FormatDate(rounds[^1][^1].Date);
            string transfers = string.Join("    ", league.ContractMarket.WindowsInYear(first.Year)
                .Select(period => $"{FormatDate(period.Start)} – {FormatDate(period.End)}"));
            intro.text = Localize(
                $"{competition.Abbreviation}　{competition.ClubCount} 支战队　{window}\n常规赛 {games} 轮　BO{bestOf}\n" +
                $"胜 3 分　平 1 分　负 0 分\n冠军 {Prize(1)}　亚军 {Prize(2)}　季军 {Prize(3)}\n转会期　{transfers}",
                $"{competition.Abbreviation}    {competition.ClubCount} teams    {window}\n{games} regular-season rounds    BO{bestOf}\n" +
                $"Win 3 pts    Draw 1 pt    Loss 0 pts\n1st {Prize(1)}    2nd {Prize(2)}    3rd {Prize(3)}\nTransfer windows    {transfers}");

            // Only describe movement available in this division. Dates and places are shared with Schedule.
            playoffs ??= league.GetTablePlayoffs(standings, competition.Id, rounds[^1][^1].Date.Date, due);
            if (playoffs.Length == 0)
            {
                rule.text = LegacyLeagueSelectionView.LeagueRule(competition.RuleKey, leagueLabels[competition.RuleKey]);
                return;
            }
            int loops = games / (competition.ClubCount - 1);
            var format = new List<string>
            {
                Localize($"每年分春季赛和夏季赛。常规赛中各队交手 {loops} 次，按积分排名。",
                    $"Spring and summer splits. Teams meet {loops} times per split and are ranked by points.")
            };
            foreach (var tie in playoffs)
            {
                string date = FormatDate(tie.Date);
                format.Add(tie.Relegation
                    ? Localize($"保级　第 {tie.DirectDownRank} 名直接降级。第 {tie.UpperRank} 名于 {date} 对阵{tie.LowerDivision}第 {tie.LowerRank} 名，胜者获得本级席位。",
                        $"Relegation    #{tie.DirectDownRank} goes down. On {date}, #{tie.UpperRank} plays #{tie.LowerRank} from {tie.LowerDivision} for a place in this league.")
                    : Localize($"晋级　第 {tie.DirectUpRank} 名直接升级。第 {tie.LowerRank} 名于 {date} 对阵{tie.UpperDivision}第 {tie.UpperRank} 名，胜者获得上级联赛席位。",
                        $"Promotion    #{tie.DirectUpRank} goes up. On {date}, #{tie.LowerRank} plays #{tie.UpperRank} from {tie.UpperDivision} for a place in the higher league."));
            }
            rule.text = string.Join("\n", format);
        }
    }
}
