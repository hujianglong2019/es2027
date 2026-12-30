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
        private readonly RectTransform root;
        private readonly Text heading;
        private readonly Text[] headers = new Text[8];
        private readonly HealthLine[] rows = new HealthLine[8];
        private readonly int[] readoutMembers = new int[8];
        private readonly Button[] inspect = new Button[8];
        private readonly CanvasGroup listInput;
        private CanvasGroup profileInput;
        private LegacyOpeningRosterEditor profileEditor;
        private LegacyOpeningMobaPickSelector heroes;
        private Action<int> drawProfile;
        private int selectedSlot;
        private int injuryCount;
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
            root.gameObject.AddComponent<Image>().color = Color.clear;
            LegacyOpeningHomeView.FitPageBackdrop(root.GetComponent<Image>());
            var panel = (RectTransform)LegacyOpeningCareerMenu.Instantiate(
                "UI/Club/business_publicity_shell", root, "Club Health Panel", font).transform;
            panel.anchorMin = panel.anchorMax = panel.pivot = new Vector2(.5f, .5f);
            panel.anchoredPosition = Vector2.zero;
            listInput = panel.gameObject.AddComponent<CanvasGroup>();
            panel.Find("TabsBg").gameObject.SetActive(false);
            panel.Find("Time").gameObject.SetActive(false);
            heading = panel.Find("Title/Text").GetComponent<Text>();
            LegacyOpeningCareerMenu.Bind(panel, "Btn_Close", "Close Club Health", () => close());

            // Share the original treatment list with the status screen. Facility information stays the default room page.
            var content = (RectTransform)LegacyOpeningCareerMenu.Instantiate(
                "UI/Club/facility_health_center", panel, "Health Center Roster", font).transform;
            content.anchoredPosition = new Vector2(0, -27.788f);
            content.Find("TabInfo").gameObject.SetActive(false);
            var list = content.Find("TabList");
            list.gameObject.SetActive(true);
            list.Find("NoHurtText").gameObject.SetActive(false);
            list.Find("Scroll View").gameObject.SetActive(false);
            var header = list.Find("Image");
            for (int i = 0; i < headers.Length; i++)
                headers[i] = Field(header, Columns[i].Path, i);
            var template = list.Find("Item");
            template.gameObject.SetActive(false);
            for (int i = 0; i < rows.Length; i++)
                PrepareRow(template, list, i);
            var action = template.Find("injury/btn");
            previous = FooterButton(action, content, "Previous Health Players", 8, 116, () => { page--; Refresh(); });
            next = FooterButton(action, content, "Next Health Players", 132, 116, () => { page++; Refresh(); });
            payment = Label("Health Payment", content, font, "", 18, new Vector2(.245f, .015f),
                new Vector2(.797f, .115f), TextAnchor.MiddleLeft);
            history = FooterButton(action, content, "Health Records Or Plan", 889, 198, () =>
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
            LegacyOpeningModalBackdrop.Show(root, .80f);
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
            if (!IsOpen || !listInput.interactable || !inspect[slot].interactable || pendingTreatment != null || roomNotice?.activeSelf == true ||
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
            profileEditor?.Close();
            heroes?.Close();
            profileInput.gameObject.SetActive(false);
            var list = (RectTransform)listInput.transform;
            list.anchoredPosition = Vector2.zero;
            list.localScale = Vector3.one * ListScale(list);
            listInput.interactable = listInput.blocksRaycasts = true;
            if (selectedSlot >= 0 && inspect[selectedSlot].isActiveAndEnabled)
                inspect[selectedSlot].Select();
        }

        private void MoveCase(int direction)
        {
            if (!profileInput.isActiveAndEnabled || !profileInput.interactable || pendingTreatment != null)
                return;
            int index = page * rows.Length + selectedSlot + direction;
            if (index < 0 || index >= injuryCount)
                return;
            if (page != index / rows.Length)
            {
                page = index / rows.Length;
                Refresh();
            }
            selectedSlot = index % rows.Length;
            drawProfile(selectedSlot);
        }

        private void CreateProfile()
        {
            var overlay = Rect("Health Player Details", root, Vector2.zero, Vector2.one);
            overlay.gameObject.AddComponent<Image>().color = Color.clear;
            profileInput = overlay.gameObject.AddComponent<CanvasGroup>();
            var profile = LegacyOpeningFpsTacticManagerView.CreateProfile(overlay, out var window);
            window.name = "Health Player Profile";
            var frame = (RectTransform)window.transform;
            frame.anchorMin = frame.anchorMax = frame.pivot = new Vector2(.5f, .5f);
            if (!frame.TryGetComponent<RectMask2D>(out _))
                frame.gameObject.AddComponent<RectMask2D>();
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
            profileEditor = new LegacyOpeningRosterEditor(root, profileInput, id =>
            {
                Refresh();
                selectedSlot = Array.IndexOf(readoutMembers, id);
                if (selectedSlot >= 0)
                    drawProfile(selectedSlot);
                else
                    CloseProfile();
                changed();
            });
            profile.SetEditVisible(true);
            profile.BindEdit(() => profileEditor.Open(league, Selected().Id));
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

            var panel = Rect("Health Case", overlay, new Vector2(.5f, .5f), new Vector2(.5f, .5f));
            panel.sizeDelta = new Vector2(1096, 96);
            panel.gameObject.AddComponent<Image>().color = new Color32(40, 45, 62, 255);
            var summary = Label("Health Case Summary", panel, font, "", 20,
                new Vector2(.014f, .04f), new Vector2(.512f, .96f), TextAnchor.MiddleLeft);
            summary.resizeTextMinSize = 14;
            summary.resizeTextMaxSize = 20;
            summary.resizeTextForBestFit = true;
            var strip = (RectTransform)LegacyOpeningCareerMenu.Instantiate(
                "UI/Club/health_injury_readout", panel, "Health Case Treatment", font).transform;
            strip.anchorMin = strip.anchorMax = new Vector2(.70f, .5f);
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
            var back = FooterButton(strip.Find("Treat From Profile"), panel, "Back To Health List", 974, 112, CloseProfile);
            ((RectTransform)back.transform).anchoredPosition = new Vector2(974, 48);
            // Keep the original two windows in place while browsing the injured part of the list.
            var navigation = Rect("Health Case Navigation", overlay, new Vector2(.5f, .5f), new Vector2(.5f, .5f));
            navigation.sizeDelta = new Vector2(384, 54);
            Button StepButton(string name, int left, int step)
            {
                var button = FooterButton(treat.transform, navigation, name, left, 132, () => MoveCase(step));
                var rect = (RectTransform)button.transform;
                rect.sizeDelta = new Vector2(132, 36);
                rect.anchoredPosition = new Vector2(left, 27);
                return button;
            }
            var before = StepButton("Previous Health Case", 0, -1);
            var after = StepButton("Next Health Case", 252, 1);
            var number = Label("Health Case Index", navigation, font, "", 21,
                new Vector2(.35f, .02f), new Vector2(.65f, .98f), TextAnchor.MiddleCenter);
            drawProfile = slot =>
            {
                var member = Selected();
                var health = league.Injuries.GetHealth(member.Id);
                window.SetActive(true);
                var list = (RectTransform)listInput.transform;
                const float gap = 8f;
                float scale = Mathf.Min(ListScale(list), root.rect.width * .98f / (list.rect.width + frame.rect.width + gap));
                list.localScale = frame.localScale = panel.localScale = Vector3.one * scale;
                list.anchoredPosition = new Vector2(-(frame.rect.width + gap) * .5f * scale, 0);
                frame.anchoredPosition = new Vector2((list.rect.width + gap) * .5f * scale, 0);
                panel.anchoredPosition = list.anchoredPosition + Vector2.up * ((panel.rect.height - list.rect.height) * .5f * scale);
                navigation.gameObject.SetActive(injuryCount > 1);
                navigation.localScale = list.localScale;
                navigation.anchoredPosition = list.anchoredPosition + Vector2.up * ((list.rect.height - navigation.rect.height) * .5f * scale);
                int current = page * rows.Length + slot;
                number.text = $"{current + 1} / {injuryCount}";
                before.interactable = current > 0;
                after.interactable = current + 1 < injuryCount;
                before.GetComponentInChildren<Text>(true).text = Localize("上一名", "Previous");
                after.GetComponentInChildren<Text>(true).text = Localize("下一名", "Next");
                bind();
                title.text = rows[slot].Name.text;
                profile.SetVisible(true);
                profile.SetClubAndLeague(league.PlayerClub, league.GetDomesticLeagueName(league.GetEnrolledLeagueId(date)),
                    league.IdentityEditConfig.Colors);
                profile.Show(member, league, LegacyOpeningCoachView.TrainingPositionName, date);
                scroll.StopMovement();
                scroll.verticalNormalizedPosition = 1f;
                int days = health.RecoveryDays;
                string rest = days == 1 ? "1 day" : $"{days} days";
                summary.text = Localize(
                    $"生理 {health.Physical:0.0} · 心理 {health.Mental:0.0} · 训练效率 {health.TrainingFactor:P0}\n预计还需休息 {days} 天",
                    $"Physical {health.Physical:0.0} · Mental {health.Mental:0.0} · Training {health.TrainingFactor:P0}\nRest remaining  {rest}");
                if (league.GameType == LegacyOpeningConfig.Game.MOBA)
                    summary.text += Localize($" · 比赛能力 {health.MatchAbilityFactor:P0}", $" · Match ability {health.MatchAbilityFactor:P0}");
                strip.Find("name").GetComponent<Text>().text = health.InjuryName;
                strip.Find("time").GetComponent<Text>().text = rows[slot].Recovery.text;
                treat.interactable = !health.Treated;
                treat.GetComponentInChildren<Text>(true).text = rows[slot].ActionLabel.text;
                back.GetComponentInChildren<Text>().text = Localize("返回列表", "Back to list");
                back.Select();
            };
        }

        private float ListScale(RectTransform frame) => Mathf.Min(1f, root.rect.width * .98f / frame.rect.width,
            root.rect.height * .90f / frame.rect.height);
        private void Refresh()
        {
            for (int i = 0; i < headers.Length; i++)
                headers[i].text = Localize(Columns[i].Chinese, Columns[i].English);
            previous.GetComponentInChildren<Text>(true).text = Localize("上一页", "Previous");
            next.GetComponentInChildren<Text>(true).text = Localize("下一页", "Next");
            var frame = (RectTransform)listInput.transform;
            frame.localScale = Vector3.one * ListScale(frame);
            var members = league.AllPlayerMembers
                .OrderByDescending(member => league.Injuries.GetHealth(member.Id).InjuryId != 0).ToArray();
            injuryCount = members.TakeWhile(member => league.Injuries.GetHealth(member.Id).InjuryId != 0).Count();
            int pages = Mathf.Max(1, (members.Length + rows.Length - 1) / rows.Length);
            page = Mathf.Clamp(page, 0, pages - 1);
            heading.text = Localize("选手状态", "Health") + (pages > 1 ? $"  {page + 1}/{pages}" : "");
            Array.Clear(readoutMembers, 0, readoutMembers.Length);
            for (int i = 0; i < rows.Length; i++)
            {
                int index = page * rows.Length + i;
                var row = rows[i];
                row.Root.gameObject.SetActive(index < members.Length);
                if (index >= members.Length)
                    continue;
                var member = members[index];
                readoutMembers[i] = member.Id;
                var identity = member.Draft.PlayerIdentity;
                var health = league.Injuries.GetHealth(member.Id);
                bool injured = health.InjuryId != 0;
                row.Face.Show(identity.Figure, identity.CustomFigure ?? "");
                row.Name.text = !string.IsNullOrWhiteSpace(identity.Nickname) ? identity.Nickname :
                    !string.IsNullOrWhiteSpace(identity.Name) ? identity.Name : Localize($"选手 {member.Id}", $"Player {member.Id}");
                row.Age.text = identity.BirthDate.Year > 1 ? (date.Year - identity.BirthDate.Year).ToString() : "—";
                row.Role.text = member.Draft.Positions.Count > 0
                    ? LegacyOpeningCoachView.TrainingPositionName(member.Draft.Positions[0]) : "—";
                row.Physical.text = FormattableString.Invariant($"{health.Physical:0.0}");
                row.Mental.text = FormattableString.Invariant($"{health.Mental:0.0}");
                row.Training.text = FormattableString.Invariant($"{health.TrainingFactor:P0}");
                row.Injury.text = injured ? health.InjuryName : Localize("无伤病", "Healthy");
                row.Recovery.text = injured ? Localize($"{health.RecoveryDays}天", $"{health.RecoveryDays}d") : "—";
                row.Treat.gameObject.SetActive(injured);
                row.Treat.interactable = !health.Treated;
                row.ActionLabel.text = health.Treated ? Localize("已治疗", "Treated") : Localize("治疗", "Treat");
                inspect[i].name = injured ? "Inspect Injured Player" : "Healthy Player " + i;
                inspect[i].interactable = injured;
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
