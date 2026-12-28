using System;
using static ESportsClub.Club.LegacyTitleGameSettings;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using Award = ESportsClub.Club.LegacyOpeningCupRewards.Award;
using Kind = ESportsClub.Club.LegacyOpeningFinanceLedger.Kind;
using static ESportsClub.Club.LegacyOpeningScheduleView;

namespace ESportsClub.Club
{
    internal sealed class LegacyOpeningCupView
    {
        private readonly RectTransform shell, schedule, overview;
        private readonly Button overviewTab, scheduleTab, overviewRegister, overviewPrizes;
        private readonly Text overviewRules, overviewStatus, overviewDates;
        private enum ScheduleMode { All, Club, Table, GroupFixtures, Knockout }
        private ScheduleMode mode;
        private readonly Button groupFixtures, knockout;
        private LegacyOpeningLeague.LeagueTeam filteredTeam;
        private LegacyOpeningLeague.OpeningCup displayedCup;
        private bool displayedEntry;
        private static readonly Color Line = new(0.16f, 0.23f, 0.34f, 1f);
        private readonly GameObject root;
        private readonly Action onRegistered, refreshCaptions;
        private readonly Text title, dates, registrationStatus;
        private readonly Text[] rows = new Text[8];
        private readonly RectTransform[] records = new RectTransform[8];
        internal Action<LegacyOpeningFpsMatchResult> OpenReport { get; set; }
        private readonly Button prizes, settlement;
        private LegacyOpeningCupRegistration.Mail invitation;
        private Action<int> toggleChoice;
        private bool showingPrizes;
        internal Action<Award> OpenReward { get; set; }
        internal Func<Award, Kind, Action, bool> OpenLedger { get; set; }
        private LegacyOpeningBusinessView.CupStatements archivedReceipt;
        private readonly Button register, previous, next, playerMatches, previousPage, nextPage;
        private readonly Button[] groupButtons = new Button[4];
        private LegacyOpeningLeague league;
        private LegacyOpeningLeague.OpeningCup[] cups;
        private int selection, group, page;
        private DateTime today;

        internal LegacyOpeningCupView(Transform parent, Font font, Action onRegistered)
        {
            this.onRegistered = onRegistered;
            var overlay = Rect("Club Cup", parent, Vector2.zero, Vector2.one);
            root = overlay.gameObject;
            root.AddComponent<Image>().color = new Color(0.035f, 0.05f, 0.08f, 0.81f);
            shell = (RectTransform)LegacyOpeningCareerMenu.Instantiate("UI/Club/business_publicity_shell",
                overlay, "UICenter", font).transform;
            shell.anchoredPosition = Vector2.zero;
            shell.Find("Time").gameObject.SetActive(false);
            LegacyOpeningCareerMenu.Bind(shell, "Btn_Close", "Close Club Cup", Close);
            var tabs = shell.Find("TabsBg");
            for (int i = 2; i < 5; i++)
                tabs.Find($"1 ({i})").gameObject.SetActive(false);
            overviewTab = LegacyOpeningCareerMenu.Bind(tabs, "1 (0)", "Cup Overview Tab", () => ShowOverview(true));
            scheduleTab = LegacyOpeningCareerMenu.Bind(tabs, "1 (1)", "Cup Schedule Tab", () =>
            {
                showingPrizes = false;
                ShowOverview(false);
            });
            overview = (RectTransform)LegacyOpeningCareerMenu.Instantiate("UI/Club/cup_overview", shell, "OverView", font).transform;
            foreach (var label in shell.GetComponentsInChildren<Text>(true))
            {
                label.supportRichText = false;
                label.resizeTextForBestFit = true;
                label.resizeTextMinSize = 12;
                label.resizeTextMaxSize = Mathf.Clamp(label.fontSize, 18, 25);
                label.raycastTarget = false;
            }
            var detail = overview.Find("CupDetail");
            var teams = overview.Find("Teams");
            var template = teams.Find("Item");
            template.gameObject.SetActive(false);
            Label("Fixtures", template.Find("RankItem"), font, "", 18, new Vector2(.54f, 0), new Vector2(.99f, 1));
            overviewRules = Label("Cup Format", teams, font, "", 20, new Vector2(.04f, .78f), new Vector2(.96f, .92f));
            overviewStatus = Label("Draw Status", detail, font, "", 19, new Vector2(.09f, .625f), new Vector2(.96f, .677f));
            overviewDates = Label("Draw Dates", detail, font, "", 18, new Vector2(.085f, .5f), new Vector2(.96f, .61f));
            overviewRegister = AddButton("Cup Overview Register", detail, font, "", .52f, .94f, Register, .045f, .115f);
            overviewPrizes = AddButton("Cup Overview Prizes", detail, font, "", .08f, .49f, () =>
            {
                showingPrizes = true;
                ShowOverview(false);
            }, .045f, .115f);
            var panel = schedule = Rect("Cup Panel", shell, Vector2.zero, new Vector2(1, .93f));
            title = Label("Cup Title", panel, font, "", 29, new Vector2(0.15f, 0.90f), new Vector2(0.85f, 0.98f));
            dates = AddText("Cup Dates", panel, font, "", 18, 0.83f, 0.90f);
            registrationStatus = AddText("Cup Status", panel, font, "", 19, 0.73f, 0.81f);
            ((RectTransform)registrationStatus.transform).anchorMax = new Vector2(0.66f, 0.81f);
            groupFixtures = AddButton("Cup Group Fixtures", panel, font, "", .37f, .51f,
                () => SelectSchedule(mode == ScheduleMode.Table ? ScheduleMode.GroupFixtures : ScheduleMode.Table, group), .73f, .81f);
            knockout = AddButton("Cup Knockout", panel, font, "", .52f, .66f,
                () => SelectSchedule(ScheduleMode.Knockout), .73f, .81f);
            prizes = AddButton("Cup Prizes", panel, font, "", 0.68f, 0.81f, () =>
            {
                showingPrizes = !showingPrizes;
                Refresh();
            }, 0.73f, 0.81f);
            settlement = AddButton("Cup Settlement", panel, font, "", 0.82f, 0.96f, ShowSettlement, 0.73f, 0.81f);
            previous = AddButton("Previous Cup", panel, font, "上一项", 0.035f, 0.145f, () => Move(-1), 0.90f, 0.975f);
            next = AddButton("Next Cup", panel, font, "下一项", 0.855f, 0.965f, () => Move(1), 0.90f, 0.975f);
            for (int index = 0; index < rows.Length; index++)
            {
                float top = 0.72f - index * 0.068f;
                records[index] = CreateRecord(index, font, top);
                var row = Rect($"Match {index + 1}", panel, new Vector2(0.04f, top - 0.06f), new Vector2(0.96f, top));
                row.gameObject.AddComponent<Image>().color = Line;
                rows[index] = AddText("Match Details", row, font, "", 18, 0, 1);
            }
            playerMatches = AddButton("Cup Player Matches", panel, font, "赛程", 0.04f, 0.14f, () => SelectSchedule(ScheduleMode.All));
            for (int index = 0; index < groupButtons.Length; index++)
            {
                int tab = index;
                char letter = (char)('A' + index);
                float left = 0.15f + index * 0.083f;
                groupButtons[index] = AddButton($"Cup Group {letter}", panel, font, $"{letter} 组", left, left + 0.074f,
                    () => SelectSchedule(ScheduleMode.Table, tab));
            }
            previousPage = AddButton("Cup Previous Page", panel, font, "上一页", 0.482f, 0.57f, () => ChangePage(-1));
            nextPage = AddButton("Cup Next Page", panel, font, "下一页", 0.58f, 0.67f, () => ChangePage(1));
            register = AddButton("Register Cup", panel, font, "确认报名", 0.68f, 0.81f, Register);
            AddButton("Back From Cup Schedule", panel, font, "返回", 0.82f, 0.96f, Close);
            refreshCaptions = BindCaptions(root);
            Close();
        }

        internal bool IsOpen => root.activeSelf;
        internal void Close()
        {
            root.SetActive(false);
            invitation = null;
            toggleChoice = null;
        }

        internal void ShowInvitation(LegacyOpeningLeague state, DateTime day, LegacyOpeningCupRegistration.Mail mail,
            int id, Action<int> toggle)
        {
            var options = mail.Options.Select(option => option.Cup).ToArray();
            int index = Array.FindIndex(options, cup => cup.Id == id);
            if (index < 0)
                return;
            invitation = mail;
            toggleChoice = toggle;
            cups = options;
            selection = index;
            Open(state, day);
        }

        internal void ShowEdition(LegacyOpeningLeague state, DateTime day, LegacyOpeningLeague.OpeningCup edition)
        {
            invitation = null;
            toggleChoice = null;
            cups = new[] { edition };
            selection = 0;
            Open(state, day, true);
        }

        internal void Show(LegacyOpeningLeague state, DateTime day)
        {
            invitation = null;
            toggleChoice = null;
            cups = state.GetOpeningCupsForBrowser(day.Date).ToArray();
            selection = Array.FindIndex(cups, cup => cup.Entered && cup.LastDay < day.Date &&
                state.CupRewards.ForEdition(cup.Id, cup.LastDay.AddDays(1)) is { IsClaimed: false });
            if (selection < 0)
                selection = Array.FindIndex(cups, cup => day.Date <= cup.LastDay);
            if (selection < 0)
                selection = cups.Length - 1;
            Open(state, day);
        }

        private void Open(LegacyOpeningLeague state, DateTime day, bool startOnOverview = false)
        {
            archivedReceipt?.Hide();
            shell.gameObject.SetActive(true);
            refreshCaptions();
            league = state;
            today = day.Date;
            showingPrizes = false;
            displayedCup = null;
            root.transform.SetAsLastSibling();
            root.SetActive(true);
            var size = ((RectTransform)root.transform).rect.size;
            float scale = size.x > 0 && size.y > 0 ? Mathf.Min(1, size.x / 1120f, size.y / 900f) : 1;
            shell.localScale = new Vector3(scale, scale, 1);
            shell.Find("Title/Text").GetComponent<Text>().text = Localize("杯赛", "Cup");
            overviewTab.GetComponentInChildren<Text>(true).text = Localize("总览", "Overview");
            scheduleTab.GetComponentInChildren<Text>(true).text = Localize("赛程", "Schedule");
            SelectSchedule(ScheduleMode.All, showOverview: startOnOverview);
        }

        private RectTransform CreateRecord(int index, Font font, float top)
        {
            var record = (RectTransform)LegacyOpeningCareerMenu.Instantiate("UI/Club/cup_record_item",
                schedule, $"Cup Record {index + 1}", font).transform;
            record.anchorMin = record.anchorMax = new Vector2(.5f, top - .03f);
            record.anchoredPosition = Vector2.zero;
            foreach (var text in record.GetComponentsInChildren<Text>(true))
            {
                text.supportRichText = false;
                text.raycastTarget = false;
                text.resizeTextForBestFit = true;
                text.resizeTextMinSize = 12;
                text.resizeTextMaxSize = 19;
            }
            // Reserve the right edge for the read-only report link.
            Place("Score", 307, 114);
            Place("Club2Icon", 391, 41.3f);
            Place("System", 675, 154);
            Place("Time", 830, 147);
            AddButton("Cup Report", record, font, "", .87f, .99f, null, .07f, .93f);
            return record;

            void Place(string path, float x, float width)
            {
                var rect = (RectTransform)record.Find(path);
                rect.anchorMin = rect.anchorMax = new Vector2(0, .5f);
                rect.anchoredPosition = new Vector2(x, 0);
                rect.sizeDelta = new Vector2(width, rect.sizeDelta.y);
            }
        }

        private void BindRecord(int index, LegacyOpeningLeague.OpeningCup.Match match, string phase,
            string score, LegacyOpeningFpsMatchResult report)
        {
            var record = records[index];
            record.gameObject.SetActive(true);
            rows[index].transform.parent.gameObject.SetActive(false);
            record.Find("Image").GetComponent<Image>().color = index % 2 == 0 ?
                new Color32(105, 159, 171, 64) : new Color32(78, 105, 127, 64);
            record.Find("Kuang").gameObject.SetActive(match.Player != null);
            LegacyClubBadgeView.BindOriginal(record.Find("Club1Icon"))
                .ShowNamedBadge(match.First.Name, match.First.BadgeFigure, league.IdentityEditConfig.Colors);
            LegacyClubBadgeView.BindOriginal(record.Find("Club2Icon"))
                .ShowNamedBadge(match.Second.Name, match.Second.BadgeFigure, league.IdentityEditConfig.Colors);
            if (league.GameType == LegacyOpeningConfig.Game.FPS && (report != null || match.AiResult != null))
            {
                string unit = report != null && match.Fixture.MatchType == 1
                    ? Localize("回合", "Rounds") : Localize("地图", "Maps");
                score = $"{unit}  {score}";
            }
            record.Find("Score").GetComponent<Text>().text = score;
            record.Find("Time").GetComponent<Text>().text = FormatShortDate(match.Fixture.Date, true);
            record.Find("System").GetComponent<Text>().text = $"{phase}  BO{match.Fixture.MatchType}";
            var button = record.Find("Cup Report").GetComponent<Button>();
            button.gameObject.SetActive(report != null && OpenReport != null);
            button.onClick.RemoveAllListeners();
            button.GetComponentInChildren<Text>(true).text = Localize("查看战报", "Report");
            if (report != null && OpenReport != null)
                button.onClick.AddListener(() => OpenReport(report));
        }

        private void ShowOverview(bool visible)
        {
            overview.gameObject.SetActive(visible);
            schedule.gameObject.SetActive(!visible);
            var tabs = (RectTransform)overviewTab.transform.parent;
            LayoutRebuilder.ForceRebuildLayoutImmediate(tabs);
            var highlight = (RectTransform)tabs.Find("Btn_Select");
            var active = (RectTransform)(visible ? overviewTab : scheduleTab).transform;
            highlight.anchoredPosition = active.anchoredPosition;
            highlight.sizeDelta = active.sizeDelta;
            Refresh();
        }

        internal static void BindCupLogo(Transform top, string icon)
        {
            var logo = top.Find("Icon").GetComponent<Image>();
            var background = top.Find("Bg").GetComponent<Image>();
            logo.sprite = string.IsNullOrEmpty(icon) ? null : Resources.Load<Sprite>("UI/cuplogo/" + icon);
            logo.enabled = logo.sprite != null;
            int suffix = icon?.IndexOf("bg_", StringComparison.Ordinal) ?? -1;
            background.sprite = suffix < 0 ? null : Resources.LoadAll<Sprite>("UI/cuplogoBg")
                .FirstOrDefault(sprite => sprite.name == "cup_" + icon.Substring(suffix));
            background.enabled = background.sprite != null;
        }

        private void RefreshOverview(LegacyOpeningLeague.OpeningCup cup)
        {
            var detail = overview.Find("CupDetail");
            var teams = overview.Find("Teams");
            var rewards = cup.Rewards;
            detail.Find("Top/Name").GetComponent<Text>().text = title.text;
            detail.Find("Top/Time").GetComponent<Text>().text = $"{FormatDate(cup.FirstDay)} – {FormatDate(cup.LastDay)}";
            BindCupLogo(detail.Find("Top"), rewards?.Icon);
            overviewStatus.text = registrationStatus.text;
            string registration = $"{FormatDate(cup.RegistrationOpen)} – {FormatDate(cup.FirstDay.AddDays(-1))}";
            overviewDates.text = Localize($"报名日期\n{registration}", $"Registration dates\n{registration}");
            overviewRegister.gameObject.SetActive(register.gameObject.activeSelf);
            overviewRegister.GetComponentInChildren<Text>(true).text = register.GetComponentInChildren<Text>(true).text;
            overviewPrizes.gameObject.SetActive(rewards != null);
            overviewPrizes.GetComponentInChildren<Text>(true).text = Localize("名次奖励", "Prizes");
            detail.Find("Mid2/Text").GetComponent<Text>().text = Localize("每队奖金", "Prize per team");
            detail.Find("Mid2").gameObject.SetActive(rewards != null);
            void Prize(int rank, string key, string place)
            {
                var row = detail.Find($"Bottom/Rank{rank}");
                long cash = rewards?.Prize(rank) ?? 0;
                row.gameObject.SetActive(cash > 0);
                row.Find("Place").GetComponent<Text>().text = place;
                row.Find(key + "Bonus").GetComponent<Text>().text = FormatMoney(cash);
            }
            Prize(1, "First", Localize("冠军", "1st"));
            Prize(2, "Second", Localize("亚军", "2nd"));
            Prize(3, "Third", rewards?.Prize(4) > 0 ? Localize("3–4 名", "3rd–4th") : Localize("季军", "3rd"));

            teams.Find("CupRule/Title").GetComponent<Text>().text = Localize("赛制", "Format");
            var stages = Enumerable.Range(0, cup.RoundCount)
                .Select(i => $"{LegacyOpeningCupDefinition.DisplayRound(cup.RoundName(i))} BO{cup.SeriesFormat(i)}").Distinct();
            overviewRules.text = string.Join("  ·  ", stages);
            int drawSize = cup.DrawSize;
            teams.Find("Title").GetComponent<Text>().text = Localize($"参赛队伍（{drawSize}）", $"Teams ({drawSize})");
            teams.Find("ClubHeader").GetComponent<Text>().text = Localize("俱乐部", "Club");
            teams.Find("ScheduleHeader").GetComponent<Text>().text = Localize("查看赛程", "View fixtures");
            var entrants = cup.Draw.ToArray();
            var scroll = teams.Find("Scroll View").GetComponent<ScrollRect>();
            var content = scroll.content;
            var template = (RectTransform)teams.Find("Item");
            float height = template.sizeDelta.y;
            content.sizeDelta = new Vector2(0, height * drawSize);
            scroll.StopMovement();
            if (displayedCup != cup || displayedEntry != cup.Entered)
                content.anchoredPosition = Vector2.zero;
            displayedCup = cup;
            displayedEntry = cup.Entered;
            for (int i = 0; i < Math.Max(content.childCount, drawSize); i++)
            {
                var item = i < content.childCount ? (RectTransform)content.GetChild(i) :
                    UnityEngine.Object.Instantiate(template, content, false);
                item.gameObject.SetActive(i < drawSize);
                if (i >= drawSize)
                    continue;
                item.name = $"Cup Entrant {i + 1}";
                item.anchorMin = item.anchorMax = new Vector2(.5f, 1);
                item.anchoredPosition = new Vector2(0, -(i + .5f) * height);
                var row = item.Find("RankItem");
                var image = row.GetComponent<Image>();
                image.color = i % 2 == 0 ? new Color32(105, 159, 171, 64) : new Color32(78, 105, 127, 64);
                image.raycastTarget = true;
                var button = item.GetComponent<Button>() ?? item.gameObject.AddComponent<Button>();
                button.targetGraphic = image;
                button.onClick.RemoveAllListeners();
                button.interactable = i < entrants.Length;
                var club = row.Find("ClubIcon");
                club.gameObject.SetActive(button.interactable);
                var pending = row.Find("Undetermined").GetComponent<Text>();
                pending.gameObject.SetActive(!button.interactable);
                pending.text = Localize("待定", "TBD");
                var link = row.Find("Fixtures").GetComponent<Text>();
                link.gameObject.SetActive(button.interactable);
                if (!button.interactable)
                    continue;
                var (team, pool) = entrants[i];
                LegacyClubBadgeView.BindOriginal(club).ShowNamedBadge(team.Name, team.BadgeFigure, league.IdentityEditConfig.Colors);
                string caption = pool < 0 ? Localize("赛程", "Fixtures") :
                    Localize($"{(char)('A' + pool)} 组", $"Group {(char)('A' + pool)}");
                link.text = (team.Id == league.PlayerTeam.Id ? Localize("本队 · ", "Your team · ") : "") + caption + "  >";
                button.onClick.AddListener(() =>
                {
                    showingPrizes = false;
                    SelectSchedule(ScheduleMode.Club, team: team);
                });
            }
        }

        private void Register()
        {
            if (!IsOpen)
                return;
            if (invitation != null)
            {
                if (!invitation.IsConfirmed && !cups[selection].Entered)
                    toggleChoice(cups[selection].Id);
                Refresh();
                return;
            }
            if (!cups[selection].Register(today))
                return;
            onRegistered();
            Refresh();
        }

        private void Refresh()
        {
            foreach (var record in records)
                record.gameObject.SetActive(false);
            var cup = cups[selection];
            previous.interactable = selection > 0;
            next.interactable = selection + 1 < cups.Length;
            title.text = LegacyOpeningCupDefinition.DisplayName(cup.Name);
            string registration = $"{FormatShortDate(cup.RegistrationOpen)}–{FormatShortDate(cup.FirstDay.AddDays(-1))}";
            string competition = $"{FormatShortDate(cup.FirstDay)}–{FormatShortDate(cup.LastDay)}";
            dates.text = Localize($"{cup.Year} 年   报名 {registration}   比赛 {competition}",
                $"{cup.Year}   Registration {registration}   Matches {competition}");
            bool tentative = invitation is { IsConfirmed: false } && !cup.Entered;
            bool selected = tentative && invitation.IsSelected(cup.Id);
            string block = tentative && !selected
                ? league.CupRegistration.BlockSelection(invitation, invitation.Options[selection], today) : "";
            register.gameObject.SetActive(invitation == null ? cup.CanRegister(today) : tentative && block.Length == 0);
            register.GetComponentInChildren<Text>(true).text = selected ? Localize("取消选择", "Deselect") :
                tentative ? Localize("选择", "Select") : Localize("确认报名", "Register");
            registrationStatus.text = cup.FinalRank() is int rank ? Localize($"最终名次  第 {rank} 名", $"Final rank  {rank}") :
                cup.Entered ? Localize("已报名", "Registered") : today < cup.RegistrationOpen ? Localize("报名尚未开始", "Registration has not opened") :
                today >= cup.FirstDay ? Localize("报名已结束", "Registration closed") :
                block.Length != 0 ? block : cup.Conflict is { } conflict ? LegacyOpeningCupRegistration.ConflictText(conflict) :
                selected ? Localize("已选择，返回邮件确认报名。", "Selected. Return to the letter to register.") :
                tentative ? Localize("选择后需返回邮件确认报名。", "Select here, then register in the letter.") :
                invitation != null ? Localize("未报名，可从日历报名。", "Not entered. Register from the calendar.") :
                Localize("报名开放", "Registration open");
            prizes.gameObject.SetActive(cup.Rewards != null);
            prizes.GetComponentInChildren<Text>(true).text = showingPrizes ?
                (mode == ScheduleMode.Table ? Localize("积分榜", "Table") : Localize("赛程", "Fixtures")) :
                Localize("名次奖励", "Prizes");
            var award = Settlement(cup);
            settlement.gameObject.SetActive(award != null && OpenReward != null);
            settlement.GetComponentInChildren<Text>(true).text = award != null && !LegacyOpeningCupRewards.InMailbox(award, today)
                ? Localize("归档回执", "Archived receipt") : award?.IsClaimed == true ? Localize("查看回执", "Receipt") :
                league.Settings.IsEmailAutoConfirmed(LegacyOpeningSettings.EmailType.CupSecretaryEnd)
                    ? Localize("打开即领取", "Open & claim") : Localize("查看奖励信", "Reward mail");
            if (overview.gameObject.activeSelf)
            {
                RefreshOverview(cup);
                return;
            }
            bool groupSelected = mode is ScheduleMode.Table or ScheduleMode.GroupFixtures;
            bool hasKnockout = cup.GroupCount > 0 && cup.Matches.Any(match => match.GroupIndex < 0);
            groupFixtures.gameObject.SetActive(!showingPrizes && groupSelected);
            groupFixtures.GetComponentInChildren<Text>(true).text = mode == ScheduleMode.Table
                ? Localize("小组赛程", "Group fixtures") : Localize("积分榜", "Table");
            knockout.gameObject.SetActive(!showingPrizes && hasKnockout);
            knockout.GetComponentInChildren<Text>(true).text = Localize("淘汰赛", "Knockout");
            knockout.interactable = mode != ScheduleMode.Knockout;
            float statusRight = showingPrizes ? .66f : groupSelected ? .36f : hasKnockout ? .51f : .66f;
            ((RectTransform)registrationStatus.transform).anchorMax = new Vector2(statusRight, .81f);
            if (!showingPrizes)
            {
                char letter = (char)('A' + group);
                registrationStatus.text = mode switch
                {
                    ScheduleMode.Club => Localize($"赛程 · {filteredTeam.Name}", $"Fixtures · {filteredTeam.Name}"),
                    ScheduleMode.Table => cup.GroupCount == 1 ? Localize("积分榜", "Table") :
                        Localize($"{letter} 组积分榜", $"Group {letter} table"),
                    ScheduleMode.GroupFixtures => cup.GroupCount == 1 ? Localize("循环赛", "Round robin") :
                        Localize($"{letter} 组赛程", $"Group {letter} fixtures"),
                    ScheduleMode.Knockout => Localize("淘汰赛", "Knockout"),
                    _ => registrationStatus.text
                };
            }
            playerMatches.GetComponentInChildren<Text>(true).text = Localize("全部赛程", "All fixtures");
            playerMatches.gameObject.SetActive(!showingPrizes && (cup.GroupCount > 0 || filteredTeam != null));
            for (int index = 0; index < groupButtons.Length; index++)
            {
                char letter = (char)('A' + index);
                groupButtons[index].GetComponentInChildren<Text>(true).text = cup.GroupCount == 1 && index == 0
                    ? Localize("积分榜", "Table") : Localize($"{letter} 组", $"Group {letter}");
                groupButtons[index].gameObject.SetActive(!showingPrizes && index < cup.GroupCount);
                groupButtons[index].interactable = index != group;
            }
            playerMatches.interactable = mode != ScheduleMode.All;
            if (showingPrizes && cup.Rewards is { } rewards)
            {
                ShowPrizes(cup, rewards);
                return;
            }
            if (mode == ScheduleMode.Table)
            {
                ShowStandings(cup);
                return;
            }

            var matches = cup.Matches.Where(match => mode switch
            {
                ScheduleMode.Club => match.First.Id == filteredTeam.Id || match.Second.Id == filteredTeam.Id,
                ScheduleMode.GroupFixtures => match.GroupIndex == group,
                ScheduleMode.Knockout => match.GroupIndex < 0,
                _ => true
            }).OrderBy(match => match.Fixture.Date).ThenBy(match => match.Fixture.MatchId).ToArray();
            int previewCount = matches.Length == 0 ? cup.RoundCount : 0;
            int totalPages = Math.Max(1, (matches.Length + previewCount + rows.Length - 1) / rows.Length);
            page = Math.Clamp(page, 0, totalPages - 1);
            previousPage.gameObject.SetActive(totalPages > 1);
            nextPage.gameObject.SetActive(totalPages > 1);
            previousPage.interactable = page > 0;
            nextPage.interactable = page < totalPages - 1;
            matches = matches.Skip(page * rows.Length).Take(rows.Length).ToArray();
            int count = matches.Length;
            previewCount -= page * rows.Length;
            for (int index = 0; index < rows.Length; index++)
            {
                var row = rows[index];
                row.transform.parent.gameObject.SetActive(index < count || (count == 0 && index < previewCount));
                if (index < count)
                {
                    var match = matches[index];
                    LegacyOpeningFpsMatchResult report = null;
                    string score = Localize("待赛", "Upcoming");
                    if (match.AiResult is { } ai)
                    {
                        int wins = match.Fixture.MatchType / 2 + 1;
                        score = ai.WinnerSide == 0 ? $"{wins} - {ai.LosingWins}" : $"{ai.LosingWins} - {wins}";
                    }
                    if (match.Player is { } player)
                    {
                        var fpsGames = league.GetFpsGames(player);
                        report = fpsGames.LastOrDefault();
                        if (fpsGames.Count > 0 || league.GetMobaGames(player).Count > 0)
                        {
                            var (blue, red) = fpsGames.Count == 0 ? league.GetMobaSeriesScore(player) :
                                player.BestOf == 1 ? (fpsGames[0].PlayerRounds, fpsGames[0].OpponentRounds) : league.GetFpsSeriesScore(player);
                            score = match.First.Id == player.Team1Id ? $"{blue} - {red}" : $"{red} - {blue}";
                        }
                    }
                    string phase = LegacyOpeningCupDefinition.DisplayRound(cup.RoundName(match.Fixture.RoundIndex));
                    if (match.GroupIndex >= 0 && cup.GroupCount > 1)
                        phase = Localize($"{(char)('A' + match.GroupIndex)} 组", $"Group {(char)('A' + match.GroupIndex)}");
                    BindRecord(index, match, phase, score, report);
                }
                else if (count == 0 && index < previewCount)
                {
                    int round = page * rows.Length + index;
                    row.text = FormattableString.Invariant(
                        $"{LegacyTitleGameSettings.FormatShortDate(cup.RoundDate(round), true)}    {LegacyOpeningCupDefinition.DisplayRound(cup.RoundName(round))}  BO{cup.SeriesFormat(round)}");
                }
            }
        }

        private Award Settlement(LegacyOpeningLeague.OpeningCup cup) =>
            cup.Entered && today > cup.LastDay ? league.CupRewards.ForEdition(cup.Id, cup.LastDay.AddDays(1)) : null;

        internal void ResumeSettlement()
        {
            root.transform.SetAsLastSibling();
            root.SetActive(true);
            archivedReceipt?.Hide();
            shell.gameObject.SetActive(true);
            Refresh();
        }

        private void ShowSettlement()
        {
            if (!IsOpen || !settlement.isActiveAndEnabled || Settlement(cups[selection]) is not { } award || OpenReward == null)
                return;
            if (LegacyOpeningCupRewards.InMailbox(award, today))
            {
                root.SetActive(false);
                OpenReward(award);
                return;
            }
            // Never reopen the inbox for an expired letter. Keep the exact edition, filter and page.
            archivedReceipt ??= new LegacyOpeningBusinessView.CupStatements((RectTransform)root.transform,
                title.font, ResumeSettlement, openLedger: OpenArchivedLedger);
            shell.gameObject.SetActive(false);
            archivedReceipt.Open(league, today, new[] { award }, 0);
        }

        private bool OpenArchivedLedger(Award award, Kind kind)
        {
            void ResumeReceipt()
            {
                root.transform.SetAsLastSibling();
                root.SetActive(true);
            }
            if (OpenLedger == null || !OpenLedger(award, kind, ResumeReceipt))
                return false;
            root.SetActive(false);
            return true;
        }

        private void ShowPrizes(LegacyOpeningLeague.OpeningCup cup, LegacyOpeningCupRewards.Catalog.Cup rewards)
        {
            var delivery = cup.LastDay.AddDays(1);
            previousPage.gameObject.SetActive(false);
            nextPage.gameObject.SetActive(false);
            int index = 0;
            // The catalog changes cash at ranks 1–4 and points at 1, 2, 4, 8 and 16.
            for (int first = 1; first <= rewards.Entrants;)
            {
                long cash = rewards.Prize(first);
                int points = rewards.Points(first);
                int last = first;
                while (last < rewards.Entrants && rewards.Prize(last + 1) == cash && rewards.Points(last + 1) == points)
                    last++;
                string rank = first == last ? first.ToString() : $"{first}–{last}";
                string place = first == last ? $"Rank {rank}" : $"Ranks {rank}";
                string score = points == 1 ? "1 cup point" : $"{points} cup points";
                rows[index++].text = Localize($"第 {rank} 名    {FormatMoney(cash)}    {points} 杯赛积分",
                    $"{place}    {FormatMoney(cash)}    {score}");
                first = last + 1;
            }
            string date = LegacyTitleGameSettings.FormatDate(delivery);
            if (Settlement(cup) is { } award)
            {
                string status = award.IsClaimed ? Localize("已入账", "Credited") : Localize("待领取", "Pending");
                if (award.ClaimedOn is DateTime paid && paid != award.Day)
                    status += " " + FormatDate(paid);
                string prize = FormatMoney(award.Cash - award.SponsorCash);
                string sponsor = FormatMoney(award.SponsorCash);
                string score = award.Points == 1 ? "1 cup point" : $"{award.Points} cup points";
                rows[index++].text = Localize($"{date} · {status} · 奖金 {prize} · 赞助 {sponsor} · {award.Points} 杯赛积分",
                    $"{date} · {status} · Prize {prize} · Sponsor {sponsor} · {score}");
            }
            else
                rows[index++].text = Localize($"结算日 {date} · 赞助奖金另计，可在杯赛结算或奖励信领取。",
                    $"Settlement {date} · Sponsor bonuses are extra. Claim in Cup results or the reward message.");
            for (int i = 0; i < rows.Length; i++)
                rows[i].transform.parent.gameObject.SetActive(i < index);
        }

        private void Move(int direction)
        {
            int index = selection + direction;
            if ((uint)index >= cups.Length)
                return;
            selection = index;
            SelectSchedule(ScheduleMode.All);
        }

        private void SelectSchedule(ScheduleMode selectionMode, int index = -1,
            LegacyOpeningLeague.LeagueTeam team = null, bool showOverview = false)
        {
            mode = selectionMode;
            filteredTeam = team;
            group = index;
            page = 0;
            ShowOverview(showOverview);
        }

        private void ChangePage(int direction)
        {
            page += direction;
            Refresh();
        }

        private void ShowStandings(LegacyOpeningLeague.OpeningCup cup)
        {
            previousPage.gameObject.SetActive(false);
            nextPage.gameObject.SetActive(false);
            var standings = cup.GetGroupStandings(group);
            for (int index = 0; index < rows.Length; index++)
            {
                var row = rows[index];
                row.transform.parent.gameObject.SetActive(index < standings.Count);
                if (index >= standings.Count)
                    continue;
                var entry = standings[index];
                string ownTeam = entry.Team.Id == league.PlayerTeam.Id ? Localize(" · 本队", " · Your team") : "";
                row.text = English ? FormattableString.Invariant(
                    $"{index + 1,2}    {entry.Team.Name}{ownTeam}    {entry.Wins} W {entry.Losses} L    Avg rating {entry.AverageRating:0.00}") :
                    FormattableString.Invariant($"{index + 1,2}    {entry.Team.Name}{ownTeam}    {entry.Wins} 胜 {entry.Losses} 负    场均评分 {entry.AverageRating:0.00}");
            }
        }

        private static Text AddText(string name, Transform parent, Font font, string text, int size, float bottom, float top) =>
            Label(name, parent, font, text, size, new Vector2(0.04f, bottom), new Vector2(0.96f, top), TextAnchor.MiddleLeft);

        private static Button AddButton(string name, Transform parent, Font font, string text, float left, float right, Action click,
            float bottom = 0.045f, float top = 0.14f)
        {
            var rect = Rect(name, parent, new Vector2(left, bottom), new Vector2(right, top));
            rect.gameObject.AddComponent<Image>().color = Line;
            var button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = rect.GetComponent<Image>();
            if (click != null)
                button.onClick.AddListener(() => click());
            Label("Label", rect, font, text, 19, Vector2.zero, Vector2.one);
            return button;
        }
    }
}
