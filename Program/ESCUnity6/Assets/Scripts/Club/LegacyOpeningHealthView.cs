using System;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using static ESportsClub.Club.LegacyOpeningBusinessView;
using static ESportsClub.Club.LegacyOpeningScheduleView;
using static ESportsClub.Club.LegacyTitleGameSettings;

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
        private readonly Button[] inspect = new Button[8];
        private readonly CanvasGroup listInput;
        private CanvasGroup profileInput;
        private LegacyOpeningMobaPickSelector heroes;
        private Action<int> drawProfile;
        private int selectedSlot;
        private readonly Button previous, next, history;
        private readonly Text payment;
        private readonly Action planRehab;
        private int receiptIndex;
        private readonly Font font;
        private readonly Action changed;
        private readonly Action refreshHealthCaptions;
        private DateTime date;
        private LegacyOpeningLeague league;
        private int page;
        internal bool IsOpen => root.gameObject.activeInHierarchy;

        internal LegacyOpeningHealthView(Transform parent, Font font, Action close, Action changed, Action planRehab)
        {
            this.font = font;
            this.changed = changed;
            this.planRehab = planRehab;
            root = Rect("Club Health", parent, Vector2.zero, Vector2.one);
            root.gameObject.AddComponent<Image>().color = new Color(0.025f, 0.04f, 0.07f, 0.89f);
            var panel = Rect("Club Health Panel", root, new Vector2(0.12f, 0.13f), new Vector2(0.88f, 0.89f));
            listInput = panel.gameObject.AddComponent<CanvasGroup>();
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
                inspect[i] = AddButton("Inspect Injured Player", cell.parent, font, "",
                    new Vector2(.19f, .06f), new Vector2(.27f, .94f), () => OpenProfile(slot));
                var treat = LegacyOpeningCareerMenu.Bind(readout, "btn", "Treat Injured Player", () =>
                {
                    if (IsOpen && listInput.interactable)
                        OpenTreatment(readoutMembers[slot]);
                });
                injuryReadouts[i] = (diagnosis, recovery, treat, treat.GetComponentInChildren<Text>(true));
                rows[i][4].text = "无伤病";
            }
            previous = AddButton("Previous Health Players", panel, font, "上一页", new Vector2(0.03f, 0.035f),
                new Vector2(0.15f, 0.105f), () => { page--; Refresh(); });
            next = AddButton("Next Health Players", panel, font, "下一页", new Vector2(0.17f, 0.035f),
                new Vector2(0.29f, 0.105f), () => { page++; Refresh(); });
            payment = Label("Health Payment", panel, font, "", 18, new Vector2(0.31f, 0.025f),
                new Vector2(0.78f, 0.115f), TextAnchor.MiddleLeft);
            history = AddButton("Health Records Or Plan", panel, font, "", new Vector2(0.79f, 0.035f),
                new Vector2(0.97f, 0.105f), () =>
                {
                    if (!league.Injuries.HasTreatmentRoom)
                        planRehab();
                    else if (league.Injuries.TreatmentHistory.Count > 1)
                    {
                        receiptIndex = (receiptIndex + 1) % league.Injuries.TreatmentHistory.Count;
                        RefreshPayment();
                    }
                });
            refreshHealthCaptions = LegacyTitleGameSettings.BindCaptions(root.gameObject);
            Close();
        }

        internal void Show(LegacyOpeningLeague state, DateTime day)
        {
            CloseProfile();
            league = state;
            date = day.Date;
            receiptIndex = 0;
            CancelTreatment();
            refreshHealthCaptions();
            page = 0;
            root.SetAsLastSibling();
            root.gameObject.SetActive(true);
            Canvas.ForceUpdateCanvases();
            Refresh();
        }

        internal void Close()
        {
            CloseProfile();
            CancelTreatment();
            root.gameObject.SetActive(false);
        }

        private void OpenProfile(int slot)
        {
            if (!IsOpen || !listInput.interactable || pendingTreatment != null || roomNotice?.activeSelf == true ||
                !inspect[slot].isActiveAndEnabled)
                return;
            if (profileInput == null)
                CreateProfile();
            selectedSlot = slot;
            listInput.interactable = listInput.blocksRaycasts = false;
            profileInput.transform.SetAsLastSibling();
            profileInput.gameObject.SetActive(true);
            drawProfile(slot);
        }

        private void CloseProfile()
        {
            if (profileInput == null || !profileInput.gameObject.activeSelf)
                return;
            heroes?.Close();
            profileInput.gameObject.SetActive(false);
            listInput.interactable = listInput.blocksRaycasts = true;
            if (inspect[selectedSlot].isActiveAndEnabled)
                inspect[selectedSlot].Select();
        }

        private void CreateProfile()
        {
            var overlay = Rect("Health Player Details", root, Vector2.zero, Vector2.one);
            overlay.gameObject.AddComponent<Image>().color = new Color(0, 0, 0, .84f);
            profileInput = overlay.gameObject.AddComponent<CanvasGroup>();
            var profile = LegacyOpeningFpsTacticManagerView.CreateProfile(overlay, out var window);
            window.name = "Health Player Profile";
            var frame = (RectTransform)window.transform;
            frame.anchorMin = frame.anchorMax = new Vector2(.69f, .5f);
            frame.anchoredPosition = Vector2.zero;
            var close = frame.Find("Btn_Close");
            close.SetAsLastSibling();
            close.GetComponent<Button>().onClick.AddListener(CloseProfile);
            var title = frame.Find("Title/Text").GetComponent<Text>();
            title.supportRichText = false;
            title.resizeTextMaxSize = title.fontSize;
            title.resizeTextMinSize = 12;
            title.resizeTextForBestFit = true;
            var bind = BindCaptions(window);
            var scroll = profile.GetComponentInParent<ScrollRect>(true);
            var more = profile.GetComponentInChildren<LegacyOpeningHeroPool>(true).transform.Find("DetailBtn").GetComponent<Button>();
            more.interactable = true;
            LegacyOpeningLeague.LeagueMember Selected() =>
                league.AllPlayerMembers.First(member => member.Id == readoutMembers[selectedSlot]);
            more.onClick.AddListener(() =>
            {
                if (league.GameType != LegacyOpeningConfig.Game.MOBA || !more.isActiveAndEnabled || !more.IsInteractable())
                    return;
                if (heroes == null)
                {
                    heroes = UnityEngine.Object.Instantiate(
                        Resources.Load<LegacyOpeningMobaPickSelector>("UI/Club/moba_pick_preferences"), root, false);
                    heroes.name = "Health Hero Pool";
                    heroes.GetComponent<Image>().raycastTarget = true;
                    heroes.Closed += () => profileInput.interactable = profileInput.blocksRaycasts = true;
                }
                heroes.transform.SetAsLastSibling();
                heroes.InspectPool(league, Selected());
                profileInput.interactable = profileInput.blocksRaycasts = false;
            });

            var panel = Rect("Health Case", overlay, new Vector2(.1f, .24f), new Vector2(.49f, .76f));
            panel.gameObject.AddComponent<Image>().color = new Color(.10f, .16f, .24f);
            var summary = Label("Health Case Summary", panel, font, "", 22, new Vector2(.05f, .44f), new Vector2(.95f, .96f));
            var strip = (RectTransform)LegacyOpeningCareerMenu.Instantiate(
                "UI/Club/health_injury_readout", panel, "Health Case Treatment", font).transform;
            strip.anchorMin = strip.anchorMax = new Vector2(.5f, .36f);
            strip.anchoredPosition = Vector2.zero;
            var treat = LegacyOpeningCareerMenu.Bind(strip, "btn", "Treat From Profile", () =>
            {
                if (!profileInput.gameObject.activeInHierarchy || !profileInput.interactable)
                    return;
                int id = Selected().Id;
                if (league.Injuries.GetHealth(id).Treated)
                    return;
                CloseProfile();
                OpenTreatment(id);
            });
            var back = AddButton("Back To Health List", panel, font, "", new Vector2(.22f, .06f), new Vector2(.78f, .22f), CloseProfile);
            drawProfile = slot =>
            {
                var member = Selected();
                var health = league.Injuries.GetHealth(member.Id);
                window.SetActive(true);
                frame.localScale = Vector3.one * Mathf.Min(overlay.rect.width * .36f / frame.rect.width,
                    overlay.rect.height * .92f / frame.rect.height);
                bind();
                title.text = rows[slot][0].text;
                profile.SetVisible(true);
                profile.SetClubAndLeague(league.PlayerClub, league.GetDomesticLeagueName(league.GetEnrolledLeagueId(date)),
                    league.IdentityEditConfig.Colors);
                profile.Show(member, league, LegacyOpeningCoachView.TrainingPositionName, date);
                scroll.StopMovement();
                scroll.verticalNormalizedPosition = 1f;
                int days = health.RecoveryDays;
                string rest = days == 1 ? "1 day" : $"{days} days";
                summary.text = title.text + "\n" + Localize(
                    $"生理 {health.Physical:0.0} / 100 · 心理 {health.Mental:0.0} / 100\n训练效率 {health.TrainingFactor:P0}\n预计还需休息 {days} 天",
                    $"Physical {health.Physical:0.0} / 100 · Mental {health.Mental:0.0} / 100\nTraining efficiency {health.TrainingFactor:P0}\nEstimated rest remaining: {rest}");
                if (league.GameType == LegacyOpeningConfig.Game.MOBA)
                    summary.text += Localize($"\n伤病后比赛能力系数 {health.MatchAbilityFactor:P0}",
                        $"\nMatch ability multiplier with injury: {health.MatchAbilityFactor:P0}");
                strip.localScale = Vector3.one * Mathf.Min(1f, panel.rect.width * .94f / strip.sizeDelta.x);
                strip.Find("name").GetComponent<Text>().text = health.InjuryName;
                strip.Find("time").GetComponent<Text>().text = injuryReadouts[slot].Recovery.text;
                treat.interactable = !health.Treated;
                treat.GetComponentInChildren<Text>(true).text = injuryReadouts[slot].ActionLabel.text;
                back.GetComponentInChildren<Text>().text = Localize("返回列表", "Back to list");
                back.Select();
            };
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
                    !string.IsNullOrWhiteSpace(identity.Name) ? identity.Name : LegacyTitleGameSettings.Localize($"选手 {member.Id}", $"Player {member.Id}");
                cells[1].text = FormattableString.Invariant($"{health.Physical:0.0} / 100");
                cells[2].text = FormattableString.Invariant($"{health.Mental:0.0} / 100");
                cells[3].text = FormattableString.Invariant($"{health.TrainingFactor:P0}");
                bool injured = health.InjuryId != 0;
                cells[0].rectTransform.anchorMax = new Vector2(injured ? .185f : Columns[1] - .012f, .96f);
                inspect[i].gameObject.SetActive(injured);
                inspect[i].GetComponentInChildren<Text>(true).text = Localize("资料", "Profile");
                var readout = injuryReadouts[i];
                cells[4].gameObject.SetActive(!injured);
                var original = (RectTransform)readout.Name.transform.parent;
                original.gameObject.SetActive(injured);
                if (injured)
                {
                    readout.Name.text = health.InjuryName;
                    readout.Recovery.text = LegacyTitleGameSettings.Localize($"{health.RecoveryDays}天", $"{health.RecoveryDays}d");
                    readout.Treat.interactable = !health.Treated;
                    readout.ActionLabel.text = health.Treated ? LegacyTitleGameSettings.Localize("已治疗", "Treated") :
                        LegacyTitleGameSettings.Localize("治疗", "Treat");
                    float scale = Mathf.Min(1f, cells[4].rectTransform.rect.width / original.sizeDelta.x);
                    original.localScale = scale > 0f ? new Vector3(scale, scale, 1f) : Vector3.one;
                }
            }
            RefreshPayment();
            bool paged = members.Length > rows.Length;
            previous.gameObject.SetActive(paged);
            next.gameObject.SetActive(paged);
            previous.interactable = page > 0;
            next.interactable = (page + 1) * rows.Length < members.Length;
        }
    }
}
