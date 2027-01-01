using System;
using System.Collections.Generic;
using System.Linq;
using ESportsClub.Simulation;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using static ESportsClub.Club.LegacyTitleGameSettings;
using static ESportsClub.Club.LegacyOpeningFpsPresentation;
using Member = ESportsClub.Club.LegacyOpeningLeague.LeagueMember;

namespace ESportsClub.Club
{
    internal sealed class LegacyOpeningFpsMapDraft
    {
        private const int OpponentSeconds = 3;
        private static readonly Color SelectionText = new(.2827586f, 1, 0);
        private readonly GameObject root;
        private readonly CanvasGroup input;
        private readonly LegacyOpeningLeague league;
        private readonly LegacyOpeningLeague.PlayerFixture fixture;
        private readonly Button[] starters;
        private readonly RectTransform ratingHint;
        private readonly LegacyOpeningLeague.LeagueTeam[] teams;
        private readonly LegacyFpsMapDefinition[] maps;
        private readonly Image[] orderBackgrounds;
        private readonly Text[] orderText;
        private readonly GameObject[] orderIndicators;
        private readonly MapCard[] cards;
        private readonly MapCard[] selected;
        private readonly LegacyOpeningLeague.FpsVeto veto;
        private readonly Action changed;
        private readonly Text message;
        private readonly Button skip, start, prepare;
        private readonly Button back;
        private GameObject overlay;
        private readonly int turns, bans;
        private int turn => veto.Turn;
        private float remaining;

        internal LegacyOpeningFpsMapDraft(Transform parent, LegacyOpeningLeague league,
            LegacyOpeningLeague.PlayerFixture fixture, Action changed, Action returnToPreparation, Action<int[], bool> confirm)
        {
            this.league = league;
            this.fixture = fixture;
            teams = new[] { league.GetMatchTeam(fixture.Team1Id), league.GetMatchTeam(fixture.Team2Id) };
            maps = LegacyFpsBattlefield.AvailableMaps.ToArray();
            this.changed = changed;
            veto = league.OpenFpsVeto(fixture);
            bans = veto.Bans;
            turns = veto.Turns;
            orderBackgrounds = new Image[turns];
            orderText = new Text[turns];
            orderIndicators = new GameObject[turns];
            selected = new MapCard[fixture.BestOf];

            root = Load("fps_map_draft", parent);
            root.name = "FPS Map Draft";
            var backdrop = root.GetComponent<Image>();
            backdrop.color = Color.black;
            backdrop.enabled = backdrop.raycastTarget = true;
            input = root.AddComponent<CanvasGroup>();
            input.ignoreParentGroups = true;
            var page = root.transform;
            Badge(page, "BlueTeam", teams[0], league);
            Badge(page, "RedTeam", teams[1], league);
            message = Label(page, "Msg");
            ratingHint = (RectTransform)LegacyOpeningCareerMenu.Instantiate("UI/Club/SponsorMail/UIHint", page,
                "FPS Veto Rating", message.font).transform;
            ratingHint.anchorMin = ratingHint.anchorMax = new Vector2(.5f, .5f);
            ratingHint.sizeDelta = new Vector2(330, 98);
            ratingHint.gameObject.SetActive(false);
            var (player, opponent) = league.GetFpsLineups(fixture);
            starters = BindMembers(page.Find("Members1"), player, true);
            BindMembers(page.Find("Members2"), opponent, false);

            var hint = LegacyOpeningScheduleView.Label("Edit Veto Lineup", page, message.font,
                Localize("点击我方选手调整首发", "Select a starter to edit the lineup"), 20,
                new Vector2(.012f, .875f), new Vector2(.183f, .922f));
            hint.color = new Color32(255, 210, 104, 255);
            skip = page.Find("BtnPass").GetComponent<Button>();
            back = UnityEngine.Object.Instantiate(skip, page, false);
            back.name = "Pause FPS Veto";
            var backRect = (RectTransform)back.transform;
            backRect.anchoredPosition -= Vector2.right * (backRect.rect.width + 12);
            FitCaption(back.GetComponentInChildren<Text>(true),
                Localize("保留进度并返回备战", "Pause veto and prepare"), 22);
            back.onClick.AddListener(() =>
            {
                if (overlay == null && root.activeSelf && !Finished && turn > 0)
                    returnToPreparation();
            });
            FitCaption(skip.GetComponentInChildren<Text>(true),
                Localize("自动完成剩余禁选", "Auto-complete veto"), 22);
            skip.onClick.AddListener(SkipRemaining);
            start = page.Find("BtnContinue").GetComponent<Button>();
            prepare = UnityEngine.Object.Instantiate(start, page, false);
            prepare.name = "Confirm FPS Maps and Prepare";
            var rect = (RectTransform)prepare.transform;
            rect.anchoredPosition -= Vector2.right * (rect.rect.width + 12);
            FitCaption(prepare.GetComponentInChildren<Text>(true),
                Localize("确认并备战", "Confirm and prepare"), 22);
            FitCaption(start.GetComponentInChildren<Text>(true),
                Localize("确认并进入刀局", "Confirm and start knife round"), 22);
            prepare.onClick.AddListener(() => Confirm(true));
            start.onClick.AddListener(() => Confirm(false));

            void Confirm(bool prepareFirst)
            {
                if (overlay == null && Finished && root.activeSelf)
                    confirm(veto.Picks, prepareFirst);
            }

            var orderTemplate = page.Find("BanPick/Item");
            for (int i = 0; i < turns; i++)
            {
                var item = i == 0 ? orderTemplate : UnityEngine.Object.Instantiate(orderTemplate, orderTemplate.parent, false);
                orderBackgrounds[i] = item.Find("Panel").GetComponent<Image>();
                orderText[i] = Label(item, "Panel/Text");
                orderText[i].text = i >= bans ? Localize("选择", "Pick") : Localize("禁用", "Ban");
                orderIndicators[i] = item.Find("Panel/Image").gameObject;
                bool decider = IsDecider(i);
                item.Find("Panel/Random").gameObject.SetActive(decider);
                item.Find("Panel/Team").gameObject.SetActive(!decider);
                if (!decider)
                    Badge(item, "Panel/Team", teams[Side(i)], league, named: false);
            }

            var mapTemplate = page.Find("MapSelect/Content/Map");
            cards = new MapCard[maps.Length];
            for (int i = 0; i < maps.Length; i++)
            {
                int index = i;
                var item = i == 0 ? mapTemplate : UnityEngine.Object.Instantiate(mapTemplate, mapTemplate.parent, false);
                item.name = $"Map {maps[i].MapId}";
                cards[i] = new MapCard(item, isResult: false);
                cards[i].SetMap(maps[i]);
                cards[i].Ban.onClick.AddListener(() => Choose(index));
                cards[i].Pick.onClick.AddListener(() => Choose(index));
                cards[i].Compare.onClick.AddListener(() => CompareMap(maps[index].MapId));
            }
            RefreshRatings();
            var selectedTemplate = (RectTransform)page.Find("MapSelected/MapSelected");
            if (selected.Length > 1)
            {
                var layout = selectedTemplate.parent.GetComponent<HorizontalLayoutGroup>();
                layout.childScaleWidth = true;
                layout.spacing = 10;
            }
            for (int i = 0; i < selected.Length; i++)
            {
                var item = i == 0 ? selectedTemplate : UnityEngine.Object.Instantiate(selectedTemplate, selectedTemplate.parent, false);
                selected[i] = new MapCard(item, isResult: true);
            }

            // This copy of the icon explains the map-card button in the original legend.
            page.Find("btnVS").GetComponent<Button>().enabled = false;
            BeginTurn();
        }

        private bool Finished => veto.Finished;
        private bool PlayerTurn => veto.PlayerTurn;
        private bool Picking => turn >= bans;
        private bool IsDecider(int index) => veto.IsDecider(index);
        private LegacyOpeningLeague.LeagueTeam TeamFor(int index) => IsDecider(index) ? null : teams[Side(index)];
        private int Side(int index) => veto.Side(index);

        internal void Advance(float deltaTime)
        {
            if (overlay != null || Finished || PlayerTurn)
                return;
            remaining -= deltaTime;
            if (remaining <= 0)
            {
                veto.AdvanceComputer();
                RefreshAfterMove();
            }
            else
                UpdateMessage();
        }

        internal void Dispose()
        {
            if (overlay != null)
            {
                overlay.SetActive(false);
                UnityEngine.Object.Destroy(overlay);
            }
            root.SetActive(false);
            UnityEngine.Object.Destroy(root);
        }

        private void CompareMap(int mapId)
        {
            if (overlay != null || !root.activeSelf)
                return;
            SetOverlay(LegacyOpeningFpsTacticComparison.ShowBeforeMatch(root.transform.parent, league,
                teams[0], teams[1], mapId, firstOnDefense: true, () => SetOverlay(null)));
        }

        private void SetOverlay(GameObject page)
        {
            ratingHint.gameObject.SetActive(false);
            overlay = page;
            input.interactable = input.blocksRaycasts = page == null;
        }

        private void RefreshRatings()
        {
            for (int i = 0; i < cards.Length; i++)
            {
                var ratings = league.FpsMatchTacticRatings(fixture, maps[i].MapId);
                cards[i].SetRatings(ratings.Where(rating => rating.side == 0).Sum(rating => rating.power),
                    ratings.Where(rating => rating.side == 1).Sum(rating => rating.power));
            }
        }

        private void Choose(int index)
        {
            if (overlay == null && root.activeSelf && veto.Choose(maps[index].MapId))
                RefreshAfterMove();
        }

        private void SkipRemaining()
        {
            if (overlay != null || !root.activeSelf || Finished)
                return;
            veto.SkipRemaining();
            RefreshAfterMove();
        }

        private void RefreshAfterMove()
        {
            BeginTurn();
            changed();
        }

        private void BeginTurn()
        {
            remaining = OpponentSeconds;
            for (int i = 0; i < turns; i++)
            {
                bool active = i == turn;
                bool pick = i >= bans;
                orderText[i].color = active ? SelectionText : Color.white;
                orderIndicators[i].SetActive(active);
                orderBackgrounds[i].rectTransform.anchoredPosition = new Vector2(0, active ? 0 : -17);
                orderBackgrounds[i].color = pick
                    ? new Color32(21, 64, 154, active ? (byte)255 : (byte)128)
                    : new Color32(154, 21, 41, active ? (byte)255 : (byte)128);
            }
            for (int i = 0; i < cards.Length; i++)
            {
                int assigned = veto.AssignedTurn(maps[i].MapId);
                bool available = assigned < 0;
                cards[i].ShowAssignment(available ? null : TeamFor(assigned), league, assigned >= bans,
                    !available && IsDecider(assigned));
                cards[i].SetChoice(available && PlayerTurn, Picking);
            }
            var choices = veto.Picks;
            for (int i = 0; i < selected.Length; i++)
            {
                bool picked = i < choices.Length;
                if (picked)
                    selected[i].SetMap(maps.First(map => map.MapId == choices[i]));
                selected[i].ShowAssignment(picked ? TeamFor(bans + i) : null, league, picked, picked && IsDecider(bans + i));
            }

            start.gameObject.SetActive(Finished);
            prepare.gameObject.SetActive(Finished);
            skip.gameObject.SetActive(!Finished);
            back.gameObject.SetActive(!Finished && turn > 0);
            UpdateMessage();
        }

        private void UpdateMessage() => message.text = Finished
            ? selected.Length == 1
                ? Localize("确认后将锁定地图，可先备战或直接进入刀局。", "Confirm to lock the map, then prepare or start the knife round.")
                : Localize("确认后将锁定图序，可先备战或直接进入刀局。", "Confirm to lock the map order, then prepare or start the knife round.")
            : IsDecider(turn) ? Localize("正在确定决胜地图", "Selecting the decider")
            : PlayerTurn ? (Picking ? Localize("请选择比赛地图", "Pick a map") : Localize("请选择禁用地图", "Ban a map"))
            : Localize($"{(Picking ? "对方正在选图" : "对方正在禁图")}… 剩余 {Mathf.CeilToInt(remaining)} 秒",
                $"Opponent is {(Picking ? "picking" : "banning")} a map… {Mathf.CeilToInt(remaining)}s");

        private Button[] BindMembers(Transform parent, IReadOnlyList<Member> members, bool own)
        {
            // Clone the untouched row first. Both face and star strips expand at runtime.
            var rows = new Button[members.Count];
            rows[0] = parent.Find("Member").GetComponent<Button>();
            for (int i = 1; i < rows.Length; i++)
                rows[i] = UnityEngine.Object.Instantiate(rows[0], parent, false);
            for (int i = 0; i < rows.Length; i++)
            {
                int slot = i;
                var row = rows[i];
                row.name = $"Veto Starter {slot}";
                // Both original Member buttons are disabled on the prefab.
                row.enabled = row.interactable = own;
                if (own)
                    row.onClick.AddListener(() => OpenLineup(slot));
                ShowMember(row, members[i], slot, own);
                if (!row.transform.Find("Head/overall").gameObject.activeSelf)
                    continue;
                var hover = row.gameObject.AddComponent<EventTrigger>();
                var enter = new EventTrigger.Entry { eventID = EventTriggerType.PointerEnter };
                enter.callback.AddListener(_ =>
                {
                    if (overlay == null)
                        ShowRating(row, own ? league.PlayerTeam.Members[slot] : members[slot], own);
                });
                hover.triggers.Add(enter);
                var exit = new EventTrigger.Entry { eventID = EventTriggerType.PointerExit };
                exit.callback.AddListener(_ => ratingHint.gameObject.SetActive(false));
                hover.triggers.Add(exit);
            }
            return rows;
        }

        private void ShowRating(Button row, Member member, bool own)
        {
            // UIOverallStar.Show caps the current value at potential in the two-value hint.
            float current = Mathf.Min(5, member.Draft.GetOverallRating(league.RatingMagnification) / 20);
            float potential = Mathf.Min(5, member.Draft.GetPotentialRating(league.RatingMagnification) / 20);
            string Stars(float rating)
            {
                string n = FormattableString.Invariant($"{rating:0.00}");
                return Localize($"{n} 星", n == "1.00" ? "1.00 star" : $"{n} stars");
            }
            string caption = potential == 0 || current == 0 ? Stars(Mathf.Max(current, potential)) :
                Localize($"能力 {Stars(Mathf.Min(current, potential))}\n潜力 {Stars(potential)}",
                    $"Current   {Stars(Mathf.Min(current, potential))}\nPotential   {Stars(potential)}");
            FitCaption(Label(ratingHint, "content/content"), caption, 21);
            ratingHint.SetAsLastSibling();
            var rect = (RectTransform)row.transform;
            var edge = new Vector2(own ? rect.rect.xMax : rect.rect.xMin, rect.rect.center.y);
            ratingHint.position = rect.TransformPoint(edge + Vector2.right * (own ? 170 : -170));
            ratingHint.gameObject.SetActive(true);
        }

        private void ShowMember(Button row, Member member, int slot, bool own)
        {
            var draft = member.Draft;
            var head = row.transform.Find("Head");
            LegacyOpeningPlayerStatus.ApplyMorale(head.Find("Morale").GetComponent<Image>(),
                league.TeamRelations.MatchMorale(member));
            head.GetComponent<LegacyRosterFaceView>().Show(draft.PlayerIdentity.Figure, draft.PlayerIdentity.CustomFigure);
            var label = head.GetComponentsInChildren<Text>(true)
                .Single(text => text.name == "name" && text.gameObject.activeSelf);
            FitRosterName(label, draft.PlayerIdentity.Nickname, 20);
            var position = Label(head, "Position");
            bool offRole = own && !LegacyOpeningLeague.MatchesFpsRole(member, slot);
            position.resizeTextForBestFit = true;
            position.resizeTextMinSize = 13;
            position.resizeTextMaxSize = 18;
            position.text = own ? Role(slot) + (offRole ? " −10%" : "") : RoleLabel(draft.Positions[0]);
            if (own)
                position.color = offRole ? new Color32(255, 178, 105, 255) : Color.white;

            // UITeamMemberItemBaseinfo hides both stars only at zero combined knowledge.
            var strip = (RectTransform)head.Find("overall");
            if (!own)
            {
                var report = league.Scouting.GetSpectatorReport(member.Id, fixture.Date);
                if (report.Current + report.Potential == 0)
                {
                    strip.gameObject.SetActive(false);
                    var unknown = UnityEngine.Object.Instantiate(position, head, false);
                    unknown.name = "Unknown Rating";
                    unknown.rectTransform.anchoredPosition = strip.anchoredPosition;
                    unknown.rectTransform.sizeDelta = new Vector2(strip.sizeDelta.x, 20);
                    FitCaption(unknown, "?", 18);
                    return;
                }
            }
            strip.gameObject.SetActive(true);
            LegacyRosterStars.Bind(strip).Show(draft.GetPotentialRating(league.RatingMagnification),
                draft.GetOverallRating(league.RatingMagnification));
        }

        private static string Role(int slot) => RoleLabel(LegacyStarterRoster.FpsSlots[slot]);

        private void OpenLineup(int slot)
        {
            if (overlay != null || !root.activeSelf)
                return;

            var modal = LegacyOpeningScheduleView.Rect("FPS Veto Lineup", root.transform.parent, Vector2.zero, Vector2.one);
            // Give the modal its own raycaster while the veto canvas rejects input.
            modal.gameObject.AddComponent<Canvas>();
            modal.gameObject.AddComponent<GraphicRaycaster>();
            modal.gameObject.AddComponent<Image>().color = new Color(0, 0, 0, .8f);
            modal.gameObject.AddComponent<CanvasGroup>().ignoreParentGroups = true;
            SetOverlay(modal.gameObject);
            var plan = (RectTransform)Load("fps_lineup_profile_frame", modal).transform;
            plan.name = "Assignment";
            plan.Find("Btn_Close").gameObject.SetActive(false);
            FitCaption(Label(plan, "Title/Text"), Localize("调整首发", "Edit lineup"), 20);
            var detail = LegacyOpeningFpsTacticManagerView.CreateProfile(modal, out var window);
            window.name = "Player";
            BindCaptions(window)();
            var profile = (RectTransform)window.transform;
            float scale = Mathf.Min(1, modal.rect.width / 1000, modal.rect.height / 920);
            profile.localScale = plan.localScale = Vector3.one * scale;
            profile.anchoredPosition = Vector2.right * (244 * scale);
            plan.anchoredPosition = Vector2.left * (244 * scale);
            var close = LegacyOpeningCareerMenu.Bind(profile, "Btn_Close", "Btn_Close", Dismiss);
            close.transform.SetAsLastSibling();

            Text Line(string name, float bottom, float top, int size = 22) =>
                LegacyOpeningScheduleView.Label(name, plan, message.font, "", size,
                    new Vector2(.05f, bottom), new Vector2(.95f, top));
            Button Control(string name, string caption, float x, float y, float width)
            {
                var button = UnityEngine.Object.Instantiate(start, plan, false);
                button.name = name;
                button.targetGraphic = button.GetComponent<Image>();
                button.targetGraphic.raycastTarget = true;
                button.onClick.RemoveAllListeners();
                var rect = (RectTransform)button.transform;
                rect.anchorMin = new Vector2(x, y);
                rect.anchorMax = new Vector2(x + width, y + .059f);
                rect.offsetMin = rect.offsetMax = Vector2.zero;
                FitCaption(Label(rect, "Text"), caption, 20);
                button.gameObject.SetActive(true);
                return button;
            }

            var target = Line("Starter", .847f, .914f, 25);
            var candidate = Line("Candidate", .768f, .844f);
            var warning = Line("Assignment", .67f, .764f, 20);
            var values = Line("Starting Abilities", .431f, .66f);
            var bonus = Line("Win Bonuses", .335f, .425f, 20);
            var status = Line("Feedback", .25f, .33f, 20);
            target.color = bonus.color = status.color = new Color32(255, 210, 104, 255);
            var previous = Control("Previous", Localize("上一位", "Previous"), .05f, .18f, .43f);
            var next = Control("Next", Localize("下一位", "Next"), .52f, .18f, .43f);
            var apply = Control("Confirm", Localize("确认换人", "Confirm change"), .05f, .101f, .9f);
            var back = Control("Return", Localize("返回选图", "Back to map veto"), .05f, .022f, .9f);
            var otherSlot = Control("Switch FPS Slot", "", .52f, .022f, .43f);
            Member[] snapshot = league.AllPlayerMembers.ToArray();
            int index = slot;
            previous.onClick.AddListener(() => Browse(-1));
            next.onClick.AddListener(() => Browse(1));
            otherSlot.onClick.AddListener(() =>
            {
                if (overlay != modal.gameObject || index == slot || index >= starters.Length)
                    return;
                // Keep the same proposed exchange, but inspect the other destination.
                (slot, index) = (index, slot);
                Preview();
            });
            apply.onClick.AddListener(Confirm);
            back.onClick.AddListener(Dismiss);
            Preview();
            next.Select();

            void Dismiss()
            {
                if (overlay != modal.gameObject)
                    return;
                modal.gameObject.SetActive(false);
                UnityEngine.Object.Destroy(modal.gameObject);
                SetOverlay(null);
                starters[slot].Select();
            }

            void Browse(int delta)
            {
                if (overlay != modal.gameObject)
                    return;
                index = (index + delta + snapshot.Length) % snapshot.Length;
                Preview();
            }

            string Name(Member member) => member.Draft.PlayerIdentity.Nickname;
            string Assignment(Member member, int destination) => $"{Name(member)} → {Role(destination)}" +
                (LegacyOpeningLeague.MatchesFpsRole(member, destination) ? "" :
                    Localize("（五项能力 −10%）", " (all five abilities −10%)"));

            void Preview()
            {
                var outgoing = snapshot[slot];
                var incoming = snapshot[index];
                bool reserve = index >= starters.Length;
                bool expired = reserve && !league.HasFpsReserveContract(incoming, fixture.Date);
                bool exchange = !reserve && index != slot;
                otherSlot.gameObject.SetActive(exchange);
                ((RectTransform)back.transform).anchorMax = new Vector2(exchange ? .48f : .95f, .081f);
                if (exchange)
                    FitCaption(Label(otherSlot.transform, "Text"), ViewSlotCaption(index), 20);
                string bench = Localize("替补", "Bench");
                string source = reserve ? bench : Role(index);
                target.text = $"{Role(slot)}  ·  {Name(outgoing)}";
                    candidate.text = $"{index + 1}/{snapshot.Length}  ·  {Name(incoming)}  ·  {source}\n" +
                    LineupCondition(league, incoming);
                var title = Label(profile, "Title/Text");
                title.supportRichText = false;
                FitCaption(title, Name(incoming), 20);
                detail.SetVisible(true);
                detail.Show(incoming, league, RoleLabel, fixture.Date);
                detail.SetMatchTeam(teams[0], league.IdentityEditConfig.Colors, CompetitionName(league, fixture), !reserve);
                apply.interactable = index != slot && !expired;
                warning.text = Assignment(incoming, slot);
                if (index != slot)
                    warning.text += "\n" + (reserve ? $"{Name(outgoing)} → {bench}" : Assignment(outgoing, index));
                if (expired)
                {
                    status.text = Localize("合同已到期，请选择其他选手。", "Contract expired. Choose another player.");
                    warning.text = values.text = bonus.text = "";
                    return;
                }
                var before = league.CreateFpsStarter(outgoing, slot).Abilities;
                var after = league.CreateFpsStarter(incoming, slot).Abilities;
                var labels = LegacyOpeningPlayerAbility.FpsLabels;
                values.text = (index == slot ? Localize("开局能力", "Starting abilities") :
                    Localize("开局能力 · 当前 → 换人后", "Starting abilities · Before → After")) + "\n" +
                    string.Join("\n", labels.Select((label, i) => index == slot
                        ? FormattableString.Invariant($"{label}   {before[i]:0.##}")
                        : FormattableString.Invariant($"{label}   {before[i]:0.##} → {after[i]:0.##}")));
                status.text = index == slot ? Localize("查看其他选手，预览换人效果。", "Browse players to preview a change.") :
                    Localize("确认后保存首发，禁选进度不变。", "Confirm to save the lineup and keep your veto progress.");
                if (!league.Settings.IsEmailEnabled(LegacyOpeningSettings.EmailType.MatchResult))
                {
                    bonus.text = BlockedResultMessage;
                    return;
                }
                // Both starters still play after a swap. Only a reserve changes the projected participants.
                string Estimate(Member replacement) => FormatMoney(league.ProjectFpsBonuses(fixture, outgoing, replacement)
                    .Where(row => row.Starts || row.FirstMap > 0).Sum(row => row.Bonus));
                string amount = Estimate(null);
                if (reserve)
                    amount += " → " + Estimate(incoming);
                bonus.text = Localize($"预计胜场奖金支出\n{amount}", $"Estimated win bonus cost\n{amount}");
            }

            void Confirm()
            {
                if (overlay != modal.gameObject || !apply.interactable || !modal.gameObject.activeInHierarchy)
                    return;
                bool applied = league.AllPlayerMembers.SequenceEqual(snapshot) &&
                    league.TryChangeFpsLineupOn(fixture.Date, slot, snapshot[slot], snapshot[index]);
                // Both kinds of substitution replace PlayerSlot with a new team snapshot.
                teams[0] = league.GetMatchTeam(fixture.Team1Id);
                snapshot = league.AllPlayerMembers.ToArray();
                for (int i = 0; i < starters.Length; i++)
                    ShowMember(starters[i], snapshot[i], i, true);
                RefreshRatings();
                index = slot;
                Preview();
                status.text = applied ? Localize("首发已更新，可继续调整或返回选图。", "Lineup updated. Keep editing or return to the veto.") :
                    Localize("未换人，请重新选择。", "Change not applied. Select again.");
                if (applied)
                    changed();
            }
        }

        private sealed class MapCard
        {
            private readonly Transform root;
            private readonly Image image;
            private readonly Text label;
            private readonly GameObject badge, banned, picked, empty, random;
            internal Button Ban { get; }
            internal Button Pick { get; }
            internal Button Compare { get; }

            internal MapCard(Transform root, bool isResult)
            {
                this.root = root;
                image = root.Find("Image").GetComponent<Image>();
                label = Label(root, isResult ? "mapName" : "name");
                badge = root.Find("Team").gameObject;
                random = root.Find("Random").gameObject;
                random.SetActive(false);
                if (isResult)
                {
                    empty = root.Find("notSelect").gameObject;
                    return;
                }
                banned = root.Find("Ban").gameObject;
                picked = root.Find("Pick").gameObject;
                Ban = root.Find("btnBan").GetComponent<Button>();
                Pick = root.Find("btnPick").GetComponent<Button>();
                Compare = root.Find("btnVS").GetComponent<Button>();
                // UIFpsBanPick puts both action buttons directly over the map name.
                // Keep the hit areas intact and leave a separate line under the thumbnail.
                image.rectTransform.sizeDelta = new Vector2(136, 136);
                image.rectTransform.anchoredPosition = new Vector2(0, 56);
                ((RectTransform)Compare.transform).anchoredPosition = new Vector2(63, 0);
                ((RectTransform)Ban.transform).anchoredPosition = new Vector2(0, -54);
                ((RectTransform)Pick.transform).anchoredPosition = new Vector2(0, -54);
                label.raycastTarget = false;
                label.rectTransform.sizeDelta = new Vector2(180, 24);
                Label(root, "btnBan/Text").text = Localize("禁用", "Ban");
                Label(root, "btnPick/Text").text = Localize("选择", "Pick");
                FitCaption(Label(root, "Ban/Text"), Localize("已禁用", "Banned"), 22);
                FitCaption(Label(root, "Pick/Text"), Localize("已选定", "Picked"), 22);
            }

            internal void SetChoice(bool available, bool picking)
            {
                Ban.gameObject.SetActive(available && !picking);
                Pick.gameObject.SetActive(available && picking);
                label.rectTransform.anchoredPosition = new Vector2(0, available ? -25 : -43);
            }

            internal void SetRatings(float player, float opponent)
            {
                LegacyOpeningFpsTacticControls.Scale(root.Find("MyOverall"), Mathf.Min(player, 10f) / 10f);
                LegacyOpeningFpsTacticControls.Scale(root.Find("OppOverall"), Mathf.Min(opponent, 10f) / 10f);
            }

            internal void SetMap(LegacyFpsMapDefinition map)
            {
                image.sprite = Resources.Load<Sprite>(map.TextureResourcePath);
                label.text = map.Name;
            }

            internal void ShowAssignment(LegacyOpeningLeague.LeagueTeam team, LegacyOpeningLeague league, bool isPicked, bool decider)
            {
                badge.SetActive(team != null);
                random.SetActive(decider);
                if (team != null)
                    Badge(root, "Team", team, league, named: false);
                if (empty != null)
                {
                    empty.SetActive(!isPicked);
                    image.gameObject.SetActive(isPicked);
                    label.gameObject.SetActive(isPicked);
                }
                else
                {
                    banned.SetActive(team != null && !isPicked);
                    picked.SetActive(isPicked);
                }
            }
        }
    }
}
