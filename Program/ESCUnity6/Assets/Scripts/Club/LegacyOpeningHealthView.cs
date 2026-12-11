using System;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using static ESportsClub.Club.LegacyOpeningBusinessView;
using static ESportsClub.Club.LegacyOpeningScheduleView;

namespace ESportsClub.Club
{
    internal sealed partial class LegacyOpeningHealthView
    {
        private static readonly float[] Columns = { 0.03f, 0.28f, 0.42f, 0.56f, 0.66f, 0.97f };
        private static readonly string[] Headers = { "选手", "生理", "心理", "训练效率", "伤病与恢复" };
        private readonly RectTransform root;
        private readonly Text[][] rows = new Text[8][];
        private readonly (Text Name, Text Recovery, Button Treat, Text ActionLabel)[] injuryReadouts = new (Text, Text, Button, Text)[8];
        private readonly int[] readoutMembers = new int[8];
        private readonly Button previous, next;
        private readonly Font font;
        private readonly Action changed;
        private DateTime date;
        private LegacyOpeningLeague league;
        private int page;
        internal bool IsOpen => root.gameObject.activeInHierarchy;

        internal LegacyOpeningHealthView(Transform parent, Font font, Action close, Action changed)
        {
            this.font = font;
            this.changed = changed;
            root = Rect("Club Health", parent, Vector2.zero, Vector2.one);
            root.gameObject.AddComponent<Image>().color = new Color(0.025f, 0.04f, 0.07f, 0.89f);
            var panel = Rect("Club Health Panel", root, new Vector2(0.12f, 0.13f), new Vector2(0.88f, 0.89f));
            panel.gameObject.AddComponent<Image>().color = new Color(0.10f, 0.16f, 0.24f);
            Label("Club Health Heading", panel, font, "选手状态", 28, new Vector2(0.03f, 0.89f),
                new Vector2(0.75f, 0.98f), TextAnchor.MiddleLeft);
            AddButton("Close Club Health", panel, font, "返回", new Vector2(0.86f, 0.9f), new Vector2(0.97f, 0.975f), () => close());

            Text[] Row(string name, float bottom, float top, Color background)
            {
                var line = Rect(name, panel, new Vector2(0, bottom), new Vector2(1, top));
                line.gameObject.AddComponent<Image>().color = background;
                return Headers.Select((header, column) => Label(header, line, font, "", 20,
                    new Vector2(Columns[column], 0.04f), new Vector2(Columns[column + 1] - 0.012f, 0.96f),
                    TextAnchor.MiddleLeft)).ToArray();
            }

            var heading = Row("Health Columns", 0.79f, 0.87f, new Color(0.18f, 0.28f, 0.39f));
            for (int i = 0; i < heading.Length; i++)
                heading[i].text = Headers[i];
            for (int i = 0; i < rows.Length; i++)
            {
                float top = 0.78f - i * 0.082f;
                rows[i] = Row($"Health Player {i}", top - 0.074f, top,
                    i % 2 == 0 ? new Color(0.135f, 0.205f, 0.29f) : new Color(0.11f, 0.175f, 0.26f));
                var cell = rows[i][4].rectTransform;
                var readout = (RectTransform)LegacyOpeningCareerMenu.Instantiate(
                    "UI/Club/health_injury_readout", cell.parent, "Health Injury Readout", font).transform;
                readout.anchorMin = readout.anchorMax = (cell.anchorMin + cell.anchorMax) * 0.5f;
                var diagnosis = readout.Find("name").GetComponent<Text>();
                var recovery = readout.Find("time").GetComponent<Text>();
                diagnosis.name = "Health Injury Name";
                recovery.name = "Health Recovery Days";
                int slot = i;
                var treat = LegacyOpeningCareerMenu.Bind(readout, "btn", "Treat Injured Player", () => OpenTreatment(readoutMembers[slot]));
                injuryReadouts[i] = (diagnosis, recovery, treat, treat.GetComponentInChildren<Text>(true));
                rows[i][4].text = "无伤病";
            }
            previous = AddButton("Previous Health Players", panel, font, "上一页", new Vector2(0.03f, 0.035f),
                new Vector2(0.15f, 0.105f), () => { page--; Refresh(); });
            next = AddButton("Next Health Players", panel, font, "下一页", new Vector2(0.17f, 0.035f),
                new Vector2(0.29f, 0.105f), () => { page++; Refresh(); });
            Close();
        }

        internal void Show(LegacyOpeningLeague state, DateTime day)
        {
            league = state;
            date = day.Date;
            CancelTreatment();
            page = 0;
            root.SetAsLastSibling();
            root.gameObject.SetActive(true);
            Canvas.ForceUpdateCanvases();
            Refresh();
        }

        internal void Close()
        {
            CancelTreatment();
            root.gameObject.SetActive(false);
        }

        private void Refresh()
        {
            var members = league.AllPlayerMembers
                .OrderByDescending(member => league.Injuries.GetHealth(member.Id).InjuryId != 0).ToArray();
            for (int i = 0; i < rows.Length; i++)
            {
                int index = page * rows.Length + i;
                var cells = rows[i];
                cells[0].transform.parent.gameObject.SetActive(index < members.Length);
                if (index >= members.Length)
                    continue;
                var member = members[index];
                readoutMembers[i] = member.Id;
                var identity = member.Draft.PlayerIdentity;
                var health = league.Injuries.GetHealth(member.Id);
                cells[0].text = !string.IsNullOrWhiteSpace(identity.Nickname) ? identity.Nickname :
                    !string.IsNullOrWhiteSpace(identity.Name) ? identity.Name : $"选手 {member.Id}";
                cells[1].text = FormattableString.Invariant($"{health.Physical:0.0} / 100");
                cells[2].text = FormattableString.Invariant($"{health.Mental:0.0} / 100");
                cells[3].text = FormattableString.Invariant($"{health.TrainingFactor:P0}");
                bool injured = health.InjuryId != 0;
                var readout = injuryReadouts[i];
                cells[4].gameObject.SetActive(!injured);
                var original = (RectTransform)readout.Name.transform.parent;
                original.gameObject.SetActive(injured);
                if (injured)
                {
                    readout.Name.text = health.InjuryName;
                    readout.Recovery.text = FormattableString.Invariant($"{health.RecoveryDays}天");
                    readout.Treat.interactable = !health.Treated;
                    readout.ActionLabel.text = health.Treated ? "已治疗" : "治疗";
                    float scale = Mathf.Min(1f, cells[4].rectTransform.rect.width / original.sizeDelta.x);
                    original.localScale = scale > 0f ? new Vector3(scale, scale, 1f) : Vector3.one;
                }
            }
            bool paged = members.Length > rows.Length;
            previous.gameObject.SetActive(paged);
            next.gameObject.SetActive(paged);
            previous.interactable = page > 0;
            next.interactable = (page + 1) * rows.Length < members.Length;
        }
    }
}
