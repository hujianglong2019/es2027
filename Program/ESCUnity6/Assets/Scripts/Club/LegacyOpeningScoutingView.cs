using System;
using System.Globalization;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using Step = ESportsClub.Club.LegacyManagerTutorialOverlay.Step;
using Sequence = ESportsClub.Club.LegacyManagerTutorial.Sequence;

namespace ESportsClub.Club
{
    internal sealed class LegacyOpeningScoutingView
    {
        private static readonly Color Surface = new(0.10f, 0.15f, 0.23f);
        private static readonly Color ButtonColor = new(0.16f, 0.23f, 0.34f);
        private static readonly Color SelectedColor = new(0.18f, 0.38f, 0.53f);
        private static readonly Color Muted = new(0.69f, 0.77f, 0.86f);

        private readonly RectTransform root, clubs, players, tasks;
        private readonly Font font;
        private readonly Action onChanged;
        private readonly Text observer, candidate, knowledge, status, capacity, searchState;
        private readonly Button assign, cancel, selectObserver, seek;
        private LegacyManagerTutorialOverlay tutorial;
        private LegacyOpeningLeague league;
        private LegacyOpeningLeague.LeagueTeam[] opponents;
        private DateTime date;
        private int teamIndex, memberIndex, selectedObserver;

        internal bool IsOpen => root.gameObject.activeInHierarchy;

        internal LegacyOpeningScoutingView(Transform parent, Font font, Action onChanged, Action onClose, Action onMarket)
        {
            this.font = font;
            this.onChanged = onChanged;
            root = Rect("Club Scouting", parent, Vector2.zero, Vector2.one);
            root.gameObject.AddComponent<Image>().color = new Color(0.04f, 0.055f, 0.08f, 0.76f);
            var panel = Rect("Scouting Panel", root, new Vector2(0.075f, 0.115f), new Vector2(0.925f, 0.885f));
            panel.gameObject.AddComponent<Image>().color = Surface;
            Label("Header", panel, "球探考察", 28, TextAnchor.MiddleLeft, 0.025f, 0.88f, 0.36f, 0.98f);
            MakeButton("Open Free Market", panel, "自由市场", onMarket, 0.705f, 0.9f, 0.855f, 0.96f);
            MakeButton("Close Scouting", panel, "关闭", onClose, 0.875f, 0.9f, 0.975f, 0.96f);

            Label("Club List Header", panel, "联赛俱乐部", 18, TextAnchor.MiddleLeft, 0.025f, 0.79f, 0.25f, 0.88f).color = Muted;
            Label("Player List Header", panel, "所属选手", 18, TextAnchor.MiddleLeft, 0.275f, 0.79f, 0.55f, 0.88f).color = Muted;
            clubs = Rect("Rival Clubs", panel, new Vector2(0.025f, 0.04f), new Vector2(0.255f, 0.79f));
            players = Rect("Rival Players", panel, new Vector2(0.275f, 0.04f), new Vector2(0.55f, 0.79f));
            observer = Label("Assigned Observer", panel, "", 19, TextAnchor.MiddleLeft, 0.58f, 0.76f, 0.86f, 0.84f);
            selectObserver = MakeButton("Select Scouting Observer", panel, "切换", NextObserver, 0.86f, 0.76f, 0.975f, 0.83f);
            candidate = Label("Scouting Candidate", panel, "", 23, TextAnchor.MiddleLeft, 0.58f, 0.65f, 0.975f, 0.75f);
            knowledge = Label("Knowledge", panel, "", 18, TextAnchor.MiddleLeft, 0.58f, 0.56f, 0.975f, 0.64f);
            status = Label("Investigation Status", panel, "", 18, TextAnchor.MiddleLeft, 0.58f, 0.46f, 0.975f, 0.55f);
            assign = MakeButton("Start Investigation", panel, "安排考察", Assign, 0.58f, 0.37f, 0.765f, 0.445f);
            cancel = MakeButton("Cancel Investigation", panel, "取消当前考察", Cancel, 0.785f, 0.37f, 0.975f, 0.445f);
            capacity = Label("Task Capacity", panel, "", 18, TextAnchor.MiddleLeft, 0.58f, 0.27f, 0.975f, 0.35f);
            tasks = Rect("Active Investigations", panel, new Vector2(0.58f, 0.04f), new Vector2(0.975f, 0.27f));
            searchState = Label("Scouting Search Status", panel, "", 16, TextAnchor.MiddleLeft, 0.33f, 0.89f, 0.545f, 0.97f);
            seek = MakeButton("Find Free Agent Candidates", panel, "搜寻选手", Search, 0.55f, 0.9f, 0.685f, 0.96f);
            Close();
        }

        internal void Show(LegacyOpeningLeague state, DateTime currentDate)
        {
            if (league != state)
            {
                league = state;
                teamIndex = memberIndex = selectedObserver = 0;
            }
            opponents = league.Teams.Where(team => team.ClubId != league.PlayerTeam.ClubId)
                .Select(team => league.GetAiRosterOn(team, currentDate)).ToArray();
            date = currentDate.Date;
            root.SetAsLastSibling();
            root.gameObject.SetActive(true);
            SelectTeam(teamIndex, memberIndex);
            ShowTutorial();
        }

        internal void Close()
        {
            CancelTutorial();
            root.gameObject.SetActive(false);
        }

        private void ShowTutorial()
        {
            if (tutorial != null || !league.ManagerTutorial.ShouldShow(Sequence.Scouting))
                return;
            tutorial = LegacyManagerTutorialOverlay.Show(root, font, league, "Manager Scouting Tutorial", null, () =>
            {
                tutorial = null;
                league.ManagerTutorial.Finish(Sequence.Scouting);
                onChanged();
            },
                new Step("通常需要对选手进行进一步的考察来获得更多信息。", (RectTransform)knowledge.transform),
                new Step("在左侧选择要考察的俱乐部和选手，再点击这里安排考察。", (RectTransform)assign.transform),
                new Step("这里可以查看任务的剩余天数和已完成的考察报告。", tasks));
        }

        internal void CancelTutorial()
        {
            if (tutorial != null)
                tutorial.Cancel();
            tutorial = null;
        }

        private void SelectTeam(int index, int member)
        {
            teamIndex = index;
            memberIndex = member;
            Clear(clubs);
            for (int i = 0; i < opponents.Length; i++)
            {
                int selection = i;
                MakeListButton(clubs, "Rival Club", opponents[i].Name, i, opponents.Length,
                    i == index, () => SelectTeam(selection, 0));
            }
            RefreshPlayers();
        }

        private void RefreshPlayers()
        {
            Clear(players);
            var members = opponents[teamIndex].Members;
            for (int i = 0; i < members.Count; i++)
            {
                int selection = i;
                MakeListButton(players, "Rival Player", members[i].Draft.PlayerIdentity.Nickname, i, members.Count,
                    i == memberIndex, () =>
                    {
                        memberIndex = selection;
                        RefreshPlayers();
                    });
            }
            Refresh();
        }

        private void Refresh()
        {
            var team = opponents[teamIndex];
            var member = team.Members[memberIndex];
            var scouting = league.Scouting;
            var report = scouting.GetReport(member.Id, date);
            var observerSlots = league.ObserversOn(date).ToArray();
            if (selectedObserver >= observerSlots.Length)
                selectedObserver = 0;
            int analystId = SelectedObserverId();
            int active = scouting.ActiveCountFor(date, analystId);
            observer.text = observerSlots.Length == 0 ? "没有在任分析师" : "分析师 · " + observerSlots[selectedObserver].Staff.Name;
            selectObserver.gameObject.SetActive(observerSlots.Length > 1);
            candidate.text = member.Draft.PlayerIdentity.Nickname + " · " + team.Name;
            knowledge.text = "当前能力了解 " + Percent(report.Current) + "   潜力了解 " + Percent(report.Potential);
            status.text = report.Remaining > 0 ? "考察中 · 剩余 " + report.Remaining + " 天" :
                report.Completed > 0 ? "已完成 " + report.Completed + " 次考察" : "考察耗时 " + scouting.Duration + " 天";
            assign.interactable = scouting.CanAssignTo(member.Id, date, analystId);
            cancel.interactable = report.Remaining > 0;
            var search = scouting.CurrentSeek(analystId);
            searchState.text = search == null ? $"搜寻用时 {scouting.SeekDays} 天" :
                $"搜寻中 · 剩余 {Math.Max(0, (search.Start.AddDays(scouting.SeekDays) - date).Days)} 天";
            seek.GetComponentInChildren<Text>().text = search == null ? "搜寻选手" : "取消搜寻";
            seek.interactable = search != null || scouting.CanSeek(analystId, date);
            capacity.text = "进行中 " + active + " / " + LegacyOpeningScouting.Capacity;

            Clear(tasks);
            int taskIndex = 0;
            foreach (var task in scouting.TasksFor(date, analystId))
            {
                int targetTeam = Array.FindIndex(opponents, entry => entry.Members.Any(member => member.Id == task.MemberId));
                var roster = opponents[targetTeam].Members.ToArray();
                int targetMember = Array.FindIndex(roster, entry => entry.Id == task.MemberId);
                string caption = roster[targetMember].Draft.PlayerIdentity.Nickname +
                    (task.Remaining > 0 ? " · " + task.Remaining + " 天" : " · 查看报告");
                MakeListButton(tasks, task.Remaining > 0 ? "Active Investigation" : "Completed Investigation", caption,
                    taskIndex++, LegacyOpeningScouting.Capacity, false, () => SelectTeam(targetTeam, targetMember));
            }
        }

        private int SelectedObserverId() => selectedObserver == 0 ? league.DefaultObserverId(date) :
            league.ObserversOn(date).ElementAt(selectedObserver).Staff.Id;

        private void NextObserver()
        {
            selectedObserver = (selectedObserver + 1) % league.ObserversOn(date).Count();
            Refresh();
        }

        private void Search()
        {
            int analyst = SelectedObserverId();
            var scouting = league.Scouting;
            UpdateTask(scouting.CurrentSeek(analyst) == null ? scouting.TrySeek(analyst, date) : scouting.StopSeek(analyst, date));
        }

        private void Assign() => UpdateTask(league.Scouting.TryAssignTo(opponents[teamIndex].Members[memberIndex].Id, date, SelectedObserverId()));

        private void Cancel() => UpdateTask(league.Scouting.Cancel(opponents[teamIndex].Members[memberIndex].Id, date));

        private void UpdateTask(bool changed)
        {
            if (!changed)
                return;
            Refresh();
            onChanged();
        }

        private static string Percent(float value) =>
            ((int)(value * 100f)).ToString(CultureInfo.InvariantCulture) + "%";

        private Button MakeListButton(RectTransform parent, string name, string title, int index, int count,
            bool selected, Action click)
        {
            float top = 1f - (float)index / count;
            var button = MakeButton(name, parent, title, click, 0f, top - 1f / count, 1f, top);
            var rect = (RectTransform)button.transform;
            rect.offsetMin = new Vector2(0, 2);
            rect.offsetMax = new Vector2(0, -2);
            button.image.color = selected ? SelectedColor : ButtonColor;
            return button;
        }

        private Button MakeButton(string name, Transform parent, string title, Action click,
            float left, float bottom, float right, float top)
        {
            var rect = Rect(name, parent, new Vector2(left, bottom), new Vector2(right, top));
            var image = rect.gameObject.AddComponent<Image>();
            image.color = ButtonColor;
            var button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            button.onClick.AddListener(() => click());
            Label("Label", rect, title, 17, TextAnchor.MiddleCenter, 0.025f, 0, 0.975f, 1);
            return button;
        }

        private Text Label(string name, Transform parent, string title, int size, TextAnchor alignment,
            float left, float bottom, float right, float top)
        {
            var text = Rect(name, parent, new Vector2(left, bottom), new Vector2(right, top)).gameObject.AddComponent<Text>();
            text.font = font;
            text.fontSize = size;
            text.color = Color.white;
            text.alignment = alignment;
            text.supportRichText = false;
            text.resizeTextForBestFit = true;
            text.resizeTextMinSize = 12;
            text.resizeTextMaxSize = size;
            text.raycastTarget = false;
            text.text = title;
            return text;
        }

        private static RectTransform Rect(string name, Transform parent, Vector2 minimum, Vector2 maximum)
        {
            var rect = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
            rect.SetParent(parent, false);
            rect.anchorMin = minimum;
            rect.anchorMax = maximum;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            return rect;
        }

        private static void Clear(Transform rows)
        {
            foreach (Transform row in rows)
            {
                row.gameObject.SetActive(false);
                UnityEngine.Object.Destroy(row.gameObject);
            }
        }
    }
}
