using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using static ESportsClub.Club.LegacyOpeningBusinessView;

namespace ESportsClub.Club
{
    internal sealed class LegacyOpeningFinanceView
    {
        private static readonly Color PanelColor = new(0.10f, 0.15f, 0.23f, 1f);
        private static readonly Color MutedText = new(0.71f, 0.79f, 0.87f, 1f);

        private readonly GameObject root, currentCard;
        private readonly LegacyOpeningSeasonFinanceView season;
        private readonly Text balance, months, total;
        private readonly Text reserveLabel, reserveSalary;
        private readonly Text[] names = new Text[LegacyOpeningMobaTactics.StarterCount + 2];
        private readonly Text[] salaries = new Text[LegacyOpeningMobaTactics.StarterCount + 2];

        internal bool IsOpen => root.activeInHierarchy;

        internal LegacyOpeningFinanceView(Transform parent, Font font)
        {
            root = new GameObject("Current Finance", typeof(RectTransform), typeof(Image));
            var overlay = (RectTransform)root.transform;
            overlay.SetParent(parent, false);
            overlay.anchorMin = Vector2.zero;
            overlay.anchorMax = Vector2.one;
            overlay.offsetMin = overlay.offsetMax = Vector2.zero;
            root.GetComponent<Image>().color = new Color(0.035f, 0.05f, 0.08f, 0.74f);

            var card = Place("Finance Details", overlay, new Vector2(700, 545), Vector2.zero);
            currentCard = card.gameObject;
            card.gameObject.AddComponent<Image>().color = PanelColor;
            Label(card, font, "Title", "当前财务", 28, new Vector2(270, 48), new Vector2(-178, 230), TextAnchor.MiddleLeft);
            var close = Place("Close Finance", card, new Vector2(84, 40), new Vector2(270, 230));
            var background = close.gameObject.AddComponent<Image>();
            background.color = new Color(0.19f, 0.28f, 0.40f, 1f);
            var button = close.gameObject.AddComponent<Button>();
            button.targetGraphic = background;
            button.onClick.AddListener(Close);
            Label(close, font, "Close Label", "关闭", 18, new Vector2(84, 40), Vector2.zero);

            balance = Row(card, font, "俱乐部资金", 147).value;
            months = Row(card, font, "资金可支撑", 108).value;
            Label(card, font, "Payroll Heading", "每月合同工资", 20, new Vector2(270, 36),
                new Vector2(-178, 58), TextAnchor.MiddleLeft).color = MutedText;
            for (int i = 0; i < names.Length; i++)
                (names[i], salaries[i]) = Row(card, font, string.Empty, 24 - i * 31);
            (reserveLabel, reserveSalary) = Row(card, font, "替补工资小计", -193);
            reserveLabel.name = "Reserve wages";
            reserveSalary.name = "Reserve wages amount";
            total = Row(card, font, "每月合计", -232).value;
            season = new LegacyOpeningSeasonFinanceView(overlay, font, () =>
            {
                season.Close();
                currentCard.SetActive(true);
            }, Close);
            AddButton("Open Season Finance", card, font, "赛季财务", new Vector2(0.66f, 0.81f),
                new Vector2(0.947f, 0.873f), () =>
                {
                    currentCard.SetActive(false);
                    season.Open();
                });
        }

        internal void Show(LegacyOpeningLeague league, Color affordability, DateTime day)
        {
            season.SetCareer(league, day);
            season.Close();
            currentCard.SetActive(true);
            balance.text = Dollars(league.Balance);
            balance.color = affordability;
            long monthly = league.MonthlyPayrollOn(day);
            months.text = monthly == 0 ? "暂无固定工资支出" :
                (league.Balance / monthly).ToString(CultureInfo.InvariantCulture) + " 个月";

            for (int i = 0; i < LegacyOpeningMobaTactics.StarterCount; i++)
            {
                bool active = i < league.PlayerTeam.Members.Count;
                names[i].gameObject.SetActive(active);
                salaries[i].gameObject.SetActive(active);
                if (active)
                {
                    var member = league.PlayerTeam.Members[i];
                    names[i].text = member.Draft.PlayerIdentity.Nickname;
                    salaries[i].text = Dollars(league.SalaryOn(member, day));
                }
            }

            int coachIndex = LegacyOpeningMobaTactics.StarterCount;
            SetStaffPayroll(coachIndex, "教练", league.CoachesOn(day));
            SetStaffPayroll(coachIndex + 1, "分析师", league.ObserversOn(day));
            bool hasReserves = league.Reserves.Count > 0;
            reserveLabel.gameObject.SetActive(hasReserves);
            reserveSalary.gameObject.SetActive(hasReserves);
            reserveSalary.text = Dollars(league.Reserves.Sum(member => league.SalaryOn(member, day)));
            total.text = Dollars(monthly);
            root.transform.SetAsLastSibling();
            root.SetActive(true);
        }

        private void SetStaffPayroll(int index, string label, IEnumerable<LegacyOpeningStaff.Appointment> staff)
        {
            var roster = staff.ToArray();
            names[index].text = roster.Length == 1 ? label + " · " + roster[0].Staff.Name : label + " × " + roster.Length;
            salaries[index].text = Dollars(roster.Sum(appointment => appointment.MonthlySalary));
        }

        internal void Close() => root.SetActive(false);

        private static string Dollars(long amount) => LegacyTitleGameSettings.FormatMoney(amount);

        private static (Text label, Text value) Row(RectTransform parent, Font font, string label, float y)
        {
            return (
                Label(parent, font, "Finance Label", label, 19, new Vector2(410, 30),
                    new Vector2(-107, y), TextAnchor.MiddleLeft),
                Label(parent, font, "Finance Value", string.Empty, 19, new Vector2(194, 30),
                    new Vector2(215, y), TextAnchor.MiddleRight));
        }

        private static RectTransform Place(string name, Transform parent, Vector2 size, Vector2 position)
        {
            var rect = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
            rect.SetParent(parent, false);
            rect.sizeDelta = size;
            rect.anchoredPosition = position;
            return rect;
        }

        private static Text Label(Transform parent, Font font, string name, string value, int size,
            Vector2 bounds, Vector2 position, TextAnchor alignment = TextAnchor.MiddleCenter)
        {
            var label = Place(name, parent, bounds, position).gameObject.AddComponent<Text>();
            label.font = font;
            label.fontSize = size;
            label.color = new Color(0.93f, 0.96f, 1f, 1f);
            label.alignment = alignment;
            label.supportRichText = false;
            label.verticalOverflow = VerticalWrapMode.Overflow;
            label.raycastTarget = false;
            label.text = value;
            return label;
        }
    }
}
