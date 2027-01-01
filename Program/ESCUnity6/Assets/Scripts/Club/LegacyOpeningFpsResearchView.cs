using System;
using System.Linq;
using ESportsClub.Simulation;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;
using static ESportsClub.Club.LegacyOpeningBusinessView;
using static ESportsClub.Club.LegacyOpeningScheduleView;
using static ESportsClub.Club.LegacyTitleGameSettings;
using Research = ESportsClub.Club.LegacyOpeningFpsResearch;
using Member = ESportsClub.Club.LegacyOpeningLeague.LeagueMember;
using State = ESportsClub.Club.LegacyOpeningFpsResearch.State;

namespace ESportsClub.Club
{
    internal sealed partial class LegacyOpeningFpsResearchView
    {
        private readonly RectTransform root, center;
        private readonly Action changed;
        private GameObject picker, confirmation;
        private RectTransform resultCard;
        private readonly Button previousProject, nextProject;
        private readonly Text projectNumber;
        private readonly Action refreshCaptions;
        private readonly Button[] members = new Button[8], maps = new Button[5], levels = new Button[5];
        private readonly Button previous, next, start, claim, discard, forget, mapTab, skillTab;
        private readonly Button previousSkill, nextSkill, coach, learned;
        private readonly Text details, progress, skillName, rosterHeading, planHeading, historyHeading, planNotice;
        private readonly Image selectedSkillIcon;
        private readonly Color currentTint, rowTint;
        private LegacyOpeningLeague league;
        private DateTime day;
        private int memberIndex, memberPage, mapId, level, skillFamily, coachIndex, learnedIndex;
        private int? focusedProject;
        private bool confirmingForget, researchingSkills;

        // Coordinates are in the original UICenter's 1095 x 824 content area, measured from the top left.
        private static void Place(Transform node, float x, float y, float width, float height)
        {
            var rect = (RectTransform)node;
            rect.anchorMin = rect.anchorMax = Vector2.up;
            rect.pivot = Vector2.one * .5f;
            rect.sizeDelta = new Vector2(width, height);
            rect.anchoredPosition = new Vector2(x + width * .5f, -y - height * .5f);
        }

        internal LegacyOpeningFpsResearchView(Transform parent, Font font, Action changed, Action exit,
            Action<Member, bool, bool> contract, Action<int> emotion)
        {
            this.changed = changed;
            leaveResearch = exit;
            root = Rect("FPS Map Research", parent, Vector2.zero, Vector2.one);
            root.gameObject.AddComponent<Image>().color = new Color(0.025f, 0.04f, 0.07f, 0.9f);
            center = CreateCenter(root, font, "FPS 研发", "Close FPS Map Research", () => exit());
            var panel = Rect("Map Research Panel", center.Find("Bg"), Vector2.zero, Vector2.one);
            var home = Resources.Load<RectTransform>("UI/Club/fps_research_home").Find("Skill/Detail");
            var form = Resources.Load<RectTransform>("UI/Club/fps_map_research").Find("Scroll View/Viewport/Content");
            var mapTile = form.Find("Map/Row1/Map");
            var tierTile = form.Find("MapKonwledge/Row1/MapKnowlegde");
            var players = home.Find("PanelPlayer/Item");
            var buttonTint = home.Find("ButtonKnowlegde").GetComponent<Image>().color;
            var headerTint = form.Find("Map/TitleBG").GetComponent<Image>().color;
            rowTint = players.Find("Image").GetComponent<Image>().color;
            currentTint = mapTile.Find("Select").GetComponent<Image>().color;

            void Band(string name, Color tint, float x, float y, float width, float height)
            {
                var rect = Rect(name, panel, Vector2.zero, Vector2.one);
                Place(rect, x, y, width, height);
                var image = rect.gameObject.AddComponent<Image>();
                image.color = tint;
                image.raycastTarget = false;
            }
            Text Caption(string name, float x, float y, float w, float h, int size, TextAnchor align = TextAnchor.MiddleLeft)
            {
                var text = Label(name, panel, font, "", size, Vector2.zero, Vector2.one, align);
                Place(text.transform, x, y, w, h);
                text.resizeTextMinSize = 14;
                return text;
            }
            Button ButtonAt(string name, string label, float x, float y, float w, float h, UnityAction clicked)
            {
                var button = AddButton(name, panel, font, label, Vector2.zero, Vector2.one, clicked);
                Place(button.transform, x, y, w, h);
                button.image.color = buttonTint;
                var text = button.GetComponentInChildren<Text>();
                text.fontSize = text.resizeTextMaxSize = 20;
                text.rectTransform.sizeDelta = new Vector2(-10, -4);
                return button;
            }
            Button Card(Transform template, string name, int index, bool tier, UnityAction clicked)
            {
                var card = UnityEngine.Object.Instantiate(template, panel, false);
                card.name = name;
                Place(card, 287 + index * 160, tier ? 206 : 68, 148, tier ? 78 : 128);
                var button = card.GetComponent<Button>();
                button.onClick.AddListener(clicked);
                foreach (var graphic in card.GetComponentsInChildren<Graphic>(true))
                    graphic.raycastTarget = graphic.transform == card;
                var label = card.Find("Name").GetComponent<Text>();
                label.font = font;
                label.fontSize = tier ? 19 : 22;
                Place(label.transform, 4, tier ? 22 : 96, 140, 28);
                if (tier)
                {
                    card.Find("Icon").gameObject.SetActive(false);
                    Place(card.Find("value"), 17.4f, 50, 113.2f, 23.5f);
                }
                else
                    Place(card.Find("Icon"), 38, 24, 72, 72);
                return button;
            }

            Band("Player heading", headerTint, 20, 14, 249, 42);
            rosterHeading = Caption("Players", 32, 14, 225, 42, 22);
            for (int index = 0; index < members.Length; index++)
            {
                int row = index;
                var button = members[index] = ButtonAt($"FPS Research Member {index}", "", 20, 68 + row * 83, 249, 76, () =>
                {
                    memberIndex = memberPage * members.Length + row;
                    Select();
                });
                var head = UnityEngine.Object.Instantiate(players.Find("Member"), button.transform, false);
                head.name = "Member";
                head.Find("nickname").gameObject.SetActive(false);
                foreach (var graphic in head.GetComponentsInChildren<Graphic>(true))
                    graphic.raycastTarget = false;
                var name = button.transform.Find("Label").GetComponent<Text>();
                name.alignment = TextAnchor.MiddleLeft;
                Label("Project Status", button.transform, font, "", 17, Vector2.zero, Vector2.one, TextAnchor.MiddleLeft);
            }
            previous = ButtonAt("Previous FPS Research Members", "上一页", 20, 756, 119, 46, () => ChangePage(-1));
            next = ButtonAt("Next FPS Research Members", "下一页", 150, 756, 119, 46, () => ChangePage(1));
            mapTab = ButtonAt("FPS Map Research Tab", "地图理解", 287, 14, 388, 42, () => SwitchMode(false));
            skillTab = ButtonAt("FPS Skill Research Tab", "技巧研发", 687, 14, 388, 42, () => SwitchMode(true));
            foreach (var map in LegacyFpsBattlefield.AvailableMaps)
            {
                int id = map.MapId;
                maps[id - 1] = Card(mapTile, $"FPS Research Map {id}", id - 1, false, () => { mapId = id; Select(); });
            }
            for (int index = 0; index < levels.Length; index++)
            {
                int selected = index + 1;
                levels[index] = Card(tierTile, $"FPS Research Level {selected}", index, true, () => { level = selected; Select(); });
            }

            Band("Research plan", mapTile.GetComponent<Image>().color, 287, 296, 788, 246);
            Band("Plan heading", headerTint, 287, 296, 788, 38);
            planHeading = Caption("FPS Plan Title", 300, 296, 762, 38, 21);
            previousSkill = ButtonAt("Previous FPS Skill", "上一个", 300, 343, 99, 42, () => ChangeSkill(-1));
            nextSkill = ButtonAt("Next FPS Skill", "下一个", 737, 343, 99, 42, () => ChangeSkill(1));
            var skillSource = Resources.Load<RectTransform>("UI/Club/fps_skill_research")
                .Find("Scroll View/Viewport/Content/Skill/Row1/Skill/Icon/Icon");
            selectedSkillIcon = UnityEngine.Object.Instantiate(skillSource.GetComponent<Image>(), panel, false);
            selectedSkillIcon.name = "Selected skill icon";
            selectedSkillIcon.raycastTarget = false;
            Place(selectedSkillIcon.transform, 410, 343, 42, 42);
            skillName = Caption("FPS Selected Skill", 458, 343, 272, 42, 19, TextAnchor.MiddleCenter);
            coach = ButtonAt("Select FPS Research Coach", "", 851, 343, 211, 42, () => { coachIndex++; Refresh(); });
            learned = ButtonAt("Select Learned FPS Skill", "", 851, 441, 211, 44, () =>
            {
                learnedIndex++;
                confirmingForget = false;
                Refresh();
            });
            details = Caption("FPS Research Materials", 300, 347, 536, 112, 21);
            planNotice = Caption("FPS Plan Note", 300, 475, 536, 60, 18);
            forget = ButtonAt("Forget FPS Map Knowledge", "遗忘一份", 851, 492, 211, 42, Forget);
            start = ButtonAt("Start FPS Map Research", "开始研发", 851, 392, 211, 42, Start);

            Band("Project history", mapTile.GetComponent<Image>().color, 287, 554, 788, 252);
            Band("Project heading", headerTint, 287, 554, 788, 44);
            historyHeading = Caption("FPS History Title", 300, 554, 427, 44, 21);
            previousProject = ButtonAt("Previous FPS Research Project", "", 741, 558, 110, 36, () => PageProject(-1));
            nextProject = ButtonAt("Next FPS Research Project", "", 960, 558, 110, 36, () => PageProject(1));
            projectNumber = Caption("FPS Research Page", 852, 554, 107, 44, 19, TextAnchor.MiddleCenter);
            progress = Caption("FPS Research Progress", 613, 610, 449, 122, 21);
            claim = ButtonAt("Claim FPS Map Research", "领取成果", 613, 742, 213, 48, Claim);
            discard = ButtonAt("Discard FPS Map Research", "放弃成果", 840, 742, 222, 48, () =>
            {
                if (Result(CurrentMember()) is { state: State.Ready } project)
                    Confirm(project, Localize("放弃成果", "Discard result"),
                        Localize("放弃后无法领取，已用材料不退还。", "You cannot claim this result later. Materials will not be refunded."),
                        () => league.FpsResearch.TryDiscard(project.id));
            });
            foreach (var action in new[] { start, claim })
                LegacyOpeningResearchForm.ActionStyle(action, true);
            foreach (var action in new[] { discard, forget })
                LegacyOpeningResearchForm.ActionStyle(action, false);
            refreshCaptions = BindCaptions(root.gameObject);
            BuildOverview(font, exit, contract, emotion);
            overviewButton.image.color = buttonTint;
            resultCard.anchoredPosition = new Vector2(298, -619);
            foreach (string path in new[] { "Member/nickname", "Coach/name" })
            {
                var label = resultCard.Find(path).GetComponent<Text>();
                label.rectTransform.sizeDelta = new Vector2(96, 36);
                label.horizontalOverflow = HorizontalWrapMode.Wrap;
            }
        }

        // Both research prefabs and UIFpsSkillForget use the same 1095 x 875 UICenter.
        private static RectTransform CreateCenter(RectTransform parent, Font font, string title, string closeName, UnityAction close)
        {
            var source = Resources.Load<GameObject>("UI/Club/staff_center").transform.Find("UICenter");
            var frame = (RectTransform)UnityEngine.Object.Instantiate(source, parent, false);
            frame.name = "UICenter";
            var caption = frame.Find("Title/Text").GetComponent<Text>();
            caption.font = font;
            caption.text = title;
            caption.horizontalOverflow = HorizontalWrapMode.Overflow;
            frame.Find("Btn_Close").GetComponent<RectTransform>().anchoredPosition = new Vector2(-42.6f, -33.405f);
            LegacyOpeningCareerMenu.Bind(frame, "Btn_Close", closeName, close);
            return frame;
        }

        private void FitCenter(RectTransform frame)
        {
            var size = root.rect.size;
            if (size.x > 0 && size.y > 0)
                frame.localScale = Vector3.one * Mathf.Min(1, size.x / 1110f, size.y / 890f);
        }

        internal void Show(LegacyOpeningLeague state, DateTime currentDay, int? projectId)
        {
            Close();
            refreshCaptions();
            league = state;
            day = currentDay.Date;
            var project = projectId.HasValue ? league.FpsResearch.Find(projectId.Value) : null;
            focusedProject = project?.id;
            var roster = league.AllPlayerMembers.ToArray();
            memberIndex = project == null ? 0 : Array.FindIndex(roster, member => member.Id == project.memberId);
            memberPage = Math.Max(0, memberIndex / members.Length);
            SelectReward(project);
            coachIndex = learnedIndex = 0;
            confirmingForget = false;
            root.SetAsLastSibling();
            root.gameObject.SetActive(true);
            if (project != null)
                viewingSkills = project.IsSkill;
            ShowOverviewFor(project?.id);
        }

        internal void Close()
        {
            mailReward = null;
            LegacyOpeningResearchForm.Dismiss(confirmation);
            LegacyOpeningResearchForm.Dismiss(picker);
            sidebar.ClosePool();
            coachSidebar?.Close();
            root.gameObject.SetActive(false);
        }

        private void Confirm(Research.Project project, string action, string warning, Func<bool> apply)
        {
            if (confirmation != null && confirmation.activeSelf)
                return;
            confirmation = LegacyOpeningResearchForm.ConfirmAction(root, details.font, "FPS", project.memberName,
                ProjectName(project), action, warning, () =>
            {
                LegacyOpeningResearchForm.Dismiss(picker);
                if (Result(CurrentMember()) == project && apply())
                    ShowReceipt(project);
                else
                {
                    Refresh();
                    progress.text = Localize("项目或库存已变化，请重新选择。", "Research or inventory changed. Select again.");
                }
            });
        }

        private void Claim()
        {
            if (Result(CurrentMember()) is not { state: State.Ready } project || CurrentMember()?.Id != project.memberId)
                return;
            if (league.FpsResearch.TryClaim(project.id))
                ShowReceipt(project);
            else
                OpenReplacement(project);
        }

        private void SelectReward(Research.Project project)
        {
            mapId = project?.mapId ?? LegacyFpsBattlefield.AvailableMaps[0].MapId;
            level = project?.level ?? 2;
            researchingSkills = project?.IsSkill == true;
            skillFamily = researchingSkills ? (project.skillId - 1) / 5 : 0;
        }

        private void ShowReceipt(Research.Project project)
        {
            if (project.state == State.Claimed)
            {
                SelectReward(project);
                if (project.IsSkill)
                    learnedIndex = league.FpsResearch.Learned(project.memberId).Count() - 1;
            }
            Commit();
            string status = project.state == State.Claimed ? Localize("已领取", "Claimed") : Localize("已放弃", "Discarded");
            // Commit can advance to a different ready project. Keep its claim instructions intact.
            string receipt = $"{project.memberName} · {ProjectName(project)} · {status}";
            if ((Result(CurrentMember()) ?? Model.Active(project.memberId) ?? Model.History(project.memberId).FirstOrDefault()) == project)
                progress.text = receipt;
            else
                planNotice.text = receipt;
        }

        private void OpenReplacement(Research.Project project)
        {
            if (picker != null && picker.activeSelf)
                return;
            var model = league.FpsResearch;
            int member = project.memberId;
            bool skills = project.IsSkill;
            var snapshot = skills ? model.Learned(member).ToArray() : Array.Empty<Research.LearnedSkill>();
            long used = skills ? model.UsedSkillCapacity(member) : model.KnowledgeCount(member);
            bool stacks = !skills && used > Research.Capacity;
            var entries = skills
                ? snapshot.Select(s => (Map: s.mapId, Level: Research.SkillLevel(s.skillId), Count: 1)).ToArray()
                : (stacks ? model.MapMaterials(member) : MaterialCards(member))
                    .Select(m => (Map: m.mapId, Level: m.level, Count: m.count)).ToArray();
            int limit = skills ? model.SkillCapacity(member) : Research.Capacity;
            int cost = skills ? Research.SkillCost(project.level) : 1;
            var selected = new int[entries.Length];
            int page = 0;
            int pageSize = skills ? 6 : Research.Capacity;
            int pages = Math.Max(1, (entries.Length + pageSize - 1) / pageSize);
            var overlay = Rect("FPS Research Replacement", root, Vector2.zero, Vector2.one);
            picker = overlay.gameObject;
            picker.AddComponent<Image>().color = new Color(0, 0, 0, .20f);
            LegacyOpeningModalBackdrop.Show(overlay, .68f);
            var font = details.font;
            void Return() => LegacyOpeningResearchForm.Dismiss(overlay.gameObject);
            string action = Localize("遗忘并领取", "Forget and claim");
            var form = new LegacyOpeningResearchForm(overlay, font, "fps_skill_forget", "FPS Replacement",
                new[] { "Player", "Map", "Konwledge", "Skill" }, Review, Return);
            form.View.anchoredPosition = Vector2.zero;
            FitCenter(form.View);
            form.Begin(Localize("腾出容量", "Free up space"), Localize("领取成果", "Research result"),
                Localize("选择要遗忘的地图理解", "Choose map knowledge to forget"), "",
                Localize("选择要遗忘的技巧", "Choose skills to forget"));
            form.ShowPlayers(new[] { CurrentMember() }, 0, _ => { }, null);
            form.Players[0].GetComponent<Button>().interactable = false;
            form.Confirm.name = "Apply FPS Replacement";
            form.Cancel.name = "Cancel FPS Replacement";
            SetCaption(form.Confirm, "遗忘并领取", "Forget and claim");
            SetCaption(form.Cancel, "返回研发", "Back to research");
            var close = form.View.Find("UICenter/Btn_Close");
            close.gameObject.SetActive(true);
            LegacyOpeningSocialPanel.Wire(close, "Close FPS Replacement", Return);

            // As in UIFpsSkillForget, show one icon per unit. Only over-capacity
            // inventories need stacks to avoid truncating the exchange to 45 units.
            var section = form[skills ? 3 : 1];
            section.Find("Toggle").gameObject.SetActive(false);
            var grid = (section.Find("Row1") ?? section.Find("Items")).GetComponent<GridLayoutGroup>();
            if (skills || stacks)
                grid.cellSize += new Vector2(0, 34);
            var reward = Label("Reward", form[0], font, project.memberName + " · " + ProjectName(project),
                23, Vector2.zero, Vector2.one, TextAnchor.MiddleLeft);
            Place(reward.transform, 161, 44, 870, 38);
            var summary = Label("Capacity Preview", form[0], font, "", 20,
                Vector2.zero, Vector2.one, TextAnchor.MiddleLeft);
            Place(summary.transform, 161, 85, 870, 75);

            Button PageButton(string name, string cn, string en, int delta, float left)
            {
                var node = UnityEngine.Object.Instantiate(form.Cancel.transform, section, false);
                var button = LegacyOpeningSocialPanel.Wire(node, name, () => { page += delta; Draw(); });
                SetCaption(button, cn, en);
                Place(node, left, 0, 158, 36);
                return button;
            }

            Button back = null, forward = null;
            var counter = Label("Page", section, font, "", 20, Vector2.zero, Vector2.one);
            back = PageButton("Previous Replacement Page", "上一页", "Previous", -1, 303);
            forward = PageButton("Next Replacement Page", "下一页", "Next", 1, 593);
            foreach (var item in new[] { back.transform, forward.transform, counter.transform })
                item.gameObject.SetActive(pages > 1);
            Draw();

            int Weight(int index) => skills ? Research.SkillCost(entries[index].Level) : 1;
            long After() => used + cost - selected.Select((count, i) => (long)count * Weight(i)).Sum();

            void Toggle(int index)
            {
                if (selected[index] > 0)
                    selected[index] = 0;
                else if (!stacks)
                {
                    if (!skills)
                        Array.Clear(selected, 0, selected.Length);
                    selected[index] = 1;
                }
                else
                    selected[index] = (int)Math.Min(entries[index].Count, Math.Max(0L, After() - limit));
                Draw();
            }

            void Draw()
            {
                long after = After();
                string usage = $"{used} + {cost} − {used + cost - after} = {after} / {limit}";
                summary.text = Localize("领取后用量 ", "Usage after claim ") + usage;
                if (skills)
                {
                    int before = Mathf.RoundToInt(model.Ak47CriticalBonus(member) * 100);
                    int projected = Mathf.RoundToInt((snapshot.Where((_, i) => selected[i] == 0)
                        .Sum(s => Research.SkillCriticalBonus(s.skillId)) + Research.SkillCriticalBonus(project.skillId)) * 100);
                    summary.text += Localize($"\nAK47 爆头加成合计 +{before} → +{projected} 个百分点",
                        $"\nTotal AK47 headshot bonus +{before} → +{projected} percentage points");
                }
                long count = selected.Sum(n => (long)n);
                form.Note.text = after > limit
                    ? Localize($"已选 {count} 项，还需腾出 {after - limit} 点容量", $"Selected: {count} · Free {after - limit} more to claim")
                    : Localize($"已选 {count} 项，领取后剩余 {limit - after} 点容量", $"Selected: {count} · Free after claim: {limit - after}");
                form.Confirm.interactable = after <= limit;
                back.interactable = page > 0;
                forward.interactable = page + 1 < pages;
                counter.text = $"{page + 1} / {pages}";
                int visible = Math.Min(pageSize, entries.Length - page * pageSize);
                Grid(section, visible, (card, slot) =>
                {
                    int index = page * pageSize + slot;
                    var item = entries[index];
                    bool chosen = selected[index] > 0;
                    var row = LegacyOpeningSocialPanel.Wire(card, "FPS Replacement Row " + slot, () => Toggle(index));
                    row.interactable = (!skills && !stacks) || chosen || after > limit;
                    if (skills)
                    {
                        DrawSkill(card, snapshot[index]);
                        card.Find("Select").gameObject.SetActive(chosen);
                        // Keep the original art at its 70-pixel height above the extra cost line.
                        Place(card.Find("Icon"), 7, 5, 56, 56);
                        Place(card.Find("Map"), 207, 5, 56, 56);
                        Place(card.Find("Name"), 68, 0, 134, 35);
                    }
                    else
                    {
                        SelectableIcon(card, planImages[item.Map], Research.MapName(item.Map), chosen, item.Level);
                        if (!stacks)
                            return;
                        Place(card.Find("value (1)"), (grid.cellSize.x - 113) * .5f, 113, 113, 23);
                    }
                    var detail = card.Find("Replacement Count")?.GetComponent<Text>() ??
                        Label("Replacement Count", card, font, "", 18, Vector2.zero, Vector2.one);
                    Place(detail.transform, 0, grid.cellSize.y - 32, grid.cellSize.x, 32);
                    detail.text = skills
                        ? $"{Research.MapName(item.Map)} · {Tier(item.Level)} · " + Localize($"占用 {Weight(index)}", $"Cost {Weight(index)}")
                        : chosen ? $"−{selected[index]} / {item.Count}" : $"× {item.Count}";
                });
                int height = Rows(section, visible);
                if (pages > 1)
                {
                    Place(back.transform, 303, height, 158, 36);
                    Place(forward.transform, 593, height, 158, 36);
                    Place(counter.transform, 461, height, 132, 36);
                    height += 50;
                }
                form.SetRows(skills ? 0 : height, 0, skills ? height : 0);
            }

            void Review()
            {
                var indexes = Enumerable.Range(0, entries.Length).Where(i => selected[i] != 0).ToArray();
                var materials = indexes.Select(i => new Research.Knowledge { memberId = member,
                    mapId = entries[i].Map, level = entries[i].Level, count = selected[i] }).ToArray();
                long count = selected.Sum(n => (long)n);
                string message = Localize($"永久遗忘所选的 {count} 项并领取此成果？",
                    count == 1 ? "Permanently forget the selected item and claim this result?" :
                    $"Permanently forget the {count} selected items and claim this result?");
                Confirm(project, action, message, () => model.TryReplaceAndClaim(project.id, snapshot,
                    skills ? indexes : Array.Empty<int>(), skills ? Array.Empty<Research.Knowledge>() : materials));
            }
        }

        private Member CurrentMember() => memberIndex < 0 ? null : league.AllPlayerMembers.ElementAtOrDefault(memberIndex);
        private LegacyOpeningFpsResearch.Project Result(Member member) => focusedProject.HasValue
            ? league.FpsResearch.Find(focusedProject.Value)
            : member == null ? null : league.FpsResearch.AwaitingClaim(member.Id);

        // Keep the overview restricted to current work. Comparison can also inspect a player's
        // completed research after its mail has aged out, without making it claimable again.
        private void PageProject(int delta)
        {
            if (CurrentMember() is not { } member)
                return;
            var history = Model.History(member.Id).ToArray();
            var current = Result(member) ?? Model.Active(member.Id) ?? history.FirstOrDefault();
            int index = Array.IndexOf(history, current) + delta;
            if ((uint)index < (uint)history.Length)
                InspectProject(history[index]);
        }

        private void ShowHistory(Member member, Research.Project project)
        {
            var history = member == null ? Array.Empty<Research.Project>() : Model.History(member.Id).ToArray();
            project ??= history.FirstOrDefault();
            int index = Array.IndexOf(history, project);
            bool pages = history.Length > 1;
            projectNumber.gameObject.SetActive(pages);
            previousProject.gameObject.SetActive(pages);
            nextProject.gameObject.SetActive(pages);
            previousProject.interactable = index > 0;
            nextProject.interactable = index >= 0 && index + 1 < history.Length;
            projectNumber.text = $"{index + 1} / {history.Length}";
            SetCaption(previousProject, "上一项", "Prev");
            SetCaption(nextProject, "下一项", "Next");

            resultCard.gameObject.SetActive(index >= 0);
            historyHeading.text = Localize("研发记录", "Research history");
            if (index < 0)
            {
                Place(progress.transform, 304, 615, 752, 162);
                progress.text = member == null ? Localize("请选择选手。", "Select a player.") :
                    Localize("这名选手还没有研发记录。", "This player has no research history.");
                return;
            }

            BindProject(resultCard, project, member);
            bool ready = project.state == State.Ready;
            Place(progress.transform, 613, 610, 449, ready ? 122 : 182);
            string status = project.state switch
            {
                State.Running => Localize("研发中", "In progress"),
                State.Ready => Localize("待领取", "Ready to claim"),
                State.Claimed => Localize("已领取", "Claimed"),
                State.Discarded => Localize("已放弃", "Discarded"),
                State.Interrupted => Localize("已中断", "Interrupted"),
                _ => ""
            };
            historyHeading.text += " · " + status;
            string description = project.state switch
            {
                State.Running => Localize("预计完成 ", "Due ") + FormatDate(project.DueOn),
                State.Interrupted => Localize("开始于 ", "Started ") + FormatDate(project.StartedOn),
                _ => Localize("完成于 ", "Completed ") + FormatDate(project.DueOn)
            };
            if (ready)
            {
                string blocker = Model.ClaimBlocker(project);
                description = blocker.Length > 0 ? blocker : project.IsSkill
                    ? Localize($"领取后学会该技巧，占用 {Research.SkillCost(project.level)} 点技巧容量。",
                        $"Claim to learn this skill. It uses {Research.SkillCost(project.level)} skill points.")
                    : Localize("领取后，该选手将获得一份上述地图理解。", "Claim to add one copy of this map knowledge to the player's inventory.");
            }
            progress.text = $"{project.memberName} · {ProjectName(project)}\n{description}";
        }

        private void ChangePage(int delta)
        {
            memberPage += delta;
            memberIndex = memberPage * members.Length;
            Select();
        }

        private void Select()
        {
            focusedProject = null;
            confirmingForget = false;
            Refresh();
        }

        private void SwitchMode(bool skills)
        {
            researchingSkills = skills;
            Select();
        }

        private void ChangeSkill(int delta)
        {
            skillFamily = (skillFamily + delta + LegacyOpeningFpsResearch.SkillFamilies) % LegacyOpeningFpsResearch.SkillFamilies;
            Select();
        }

        private LegacyOpeningStaff SelectedCoach()
        {
            var available = league.CoachesOn(day).Select(item => item.Staff).ToArray();
            return available.Length == 0 ? null : available[coachIndex % available.Length];
        }

        private void Start()
        {
            if (CurrentMember() is not { } member)
                return;
            var model = league.FpsResearch;
            bool started = researchingSkills
                ? model.TryStartSkill(member.Id, mapId, LegacyOpeningFpsResearch.SkillId(skillFamily, level), SelectedCoach()?.Id ?? 0, day)
                : model.TryStart(member.Id, mapId, level, day);
            if (started)
                Commit();
        }

        private void Commit()
        {
            confirmingForget = false;
            if (focusedProject.HasValue && league.FpsResearch.Find(focusedProject.Value)?.state != State.Ready)
                focusedProject = null;
            Refresh();
            changed();
        }

        private void Forget()
        {
            if (!confirmingForget)
            {
                confirmingForget = true;
                Refresh();
                return;
            }
            if (CurrentMember() is { } member)
            {
                var model = league.FpsResearch;
                int count = model.Learned(member.Id).Count();
                bool forgotten = researchingSkills ? count > 0 && model.TryForgetSkill(member.Id, learnedIndex % count)
                    : model.TryForget(member.Id, mapId, level);
                if (forgotten)
                    Commit();
            }
        }

        private void Refresh()
        {
            var roster = league.AllPlayerMembers.ToArray();
            var member = CurrentMember();
            var model = league.FpsResearch;
            int pages = Math.Max(1, (roster.Length + members.Length - 1) / members.Length);
            rosterHeading.text = Localize("选手", "Players") + (pages == 1 ? $"  ·  {roster.Length}" : $"  ·  {memberPage + 1} / {pages}");
            float spacing = Mathf.Min(124, 664f / Math.Clamp(roster.Length, 1, members.Length));
            for (int index = 0; index < members.Length; index++)
            {
                int slot = memberPage * members.Length + index;
                var row = members[index];
                row.gameObject.SetActive(slot < roster.Length);
                if (slot >= roster.Length)
                    continue;
                var entry = roster[slot];
                Choose(row, slot == memberIndex);
                Place(row.transform, 20, 68 + index * spacing, 249, spacing - 7);
                var head = row.transform.Find("Member");
                float height = Mathf.Min(76, spacing - 19);
                Place(head, 35 - height * .4f, (spacing - 7 - height) * .5f, height * .8f, height);
                LegacyOpeningFpsTacticManagerView.BindPortrait(head, entry);

                var pending = model.AwaitingClaim(entry.Id);
                bool running = model.Active(entry.Id) != null;
                var status = row.transform.Find("Project Status").GetComponent<Text>();
                status.text = pending != null && running ? Localize("研发中 · 有待领成果", "Active · Result ready")
                    : pending != null && slot == memberIndex && focusedProject.HasValue && pending.id != focusedProject
                        ? Localize("另有成果待领", "Another result ready")
                    : pending != null ? Localize("有待领成果", "Result ready")
                    : running ? Localize("研发中", "In progress") : "";
                status.color = pending != null ? claim.image.color : Color.white;
                float middle = (spacing - 7) * .5f;
                var name = row.transform.Find("Label").GetComponent<Text>();
                name.text = entry.Draft.PlayerIdentity.Nickname;
                Place(name.transform, 74, status.text.Length == 0 ? middle - 21 : middle - 34, 168, 42);
                Place(status.transform, 74, middle + 8, 168, 26);
            }
            previous.interactable = memberPage > 0;
            next.interactable = memberPage + 1 < pages;
            void Choose(Button button, bool selected)
            {
                button.interactable = !selected;
                button.image.color = selected ? currentTint : rowTint;
                var colors = button.colors;
                colors.disabledColor = Color.white;
                button.colors = colors;
            }
            Choose(mapTab, !researchingSkills);
            Choose(skillTab, researchingSkills);
            foreach (var map in LegacyFpsBattlefield.AvailableMaps)
            {
                int id = map.MapId;
                maps[id - 1].interactable = id != mapId;
                SelectableIcon(maps[id - 1].transform, planImages[id], Research.MapName(id), id == mapId);
            }
            for (int index = 0; index < levels.Length; index++)
            {
                int stars = index + 1;
                int quantity = member == null ? 0 : model.Count(member.Id, mapId, stars);
                levels[index].interactable = stars != level;
                SelectableIcon(levels[index].transform, planImages[mapId],
                    Localize($"{stars} 星 · {quantity} 份", $"Tier {stars} × {quantity}"), stars == level, stars);
            }

            var result = Result(member);
            var active = member == null ? null : model.Active(member.Id);
            var selectedCoach = member == null ? null : SelectedCoach();
            int coachId = selectedCoach?.Id ?? 0;
            int skillId = LegacyOpeningFpsResearch.SkillId(skillFamily, level);
            var owned = member == null ? Array.Empty<LegacyOpeningFpsResearch.LearnedSkill>() : model.Learned(member.Id).ToArray();
            bool ready = result?.state == State.Ready;
            string claimBlocker = ready ? model.ClaimBlocker(result) : "";
            string title = Research.MapName(mapId) + Localize($" · {level} 星地图理解", $" · Tier {level} map knowledge");
            string blocker = member == null ? Localize("请选择选手。", "Select a player.") :
                researchingSkills ? model.SkillStartBlocker(member.Id, mapId, skillId, coachId, day) : model.StartBlocker(member.Id, mapId, level);
            planHeading.text = Localize("当前方案", "Research plan") +
                (member == null ? "" : " · " + member.Draft.PlayerIdentity.Nickname);
            selectedSkillIcon.gameObject.SetActive(researchingSkills);
            if (researchingSkills)
            {
                int m4 = member == null ? 0 : model.TechniqueCount(member.Id, Research.M4Knowledge);
                int peek = member == null ? 0 : model.TechniqueCount(member.Id, Research.PeekKnowledge);
                string recipe = $"{Research.TechniqueName(Research.M4Knowledge)} {m4}/{level} · " +
                    $"{Research.TechniqueName(Research.PeekKnowledge)} {peek}/{Research.PeekCost(level)}";
                Icon(selectedSkillIcon.transform, SkillIcon(skillId));
                skillName.text = $"{Research.SkillName(skillId)} · {Tier(level)}";
                coach.GetComponentInChildren<Text>(true).text = selectedCoach == null ? Localize("无在任教练", "No active coach") :
                    Localize("教练 ", "Coach ") + $"{selectedCoach.Name} · {Duration(model.SkillDays(member.Id, level, coachId, day))}";
                details.text = title + " × 1\n" + recipe + (member == null ? "" :
                    Localize("\n技巧容量 ", "\nSkill capacity ") + $"{model.UsedSkillCapacity(member.Id)} / {model.SkillCapacity(member.Id)}" +
                    Localize($" · 学习需 {Research.SkillCost(level)} 点", $" · Requires {Research.SkillCost(level)}"));
                Place(details.transform, 300, 389, 536, 84);
            }
            else
            {
                string recipe = level == 1 ? Localize("一星理解可用作研发材料。", "Tier 1 knowledge is used for research.") :
                    Localize($"消耗 {Research.MaterialCost} 份同地图 {level - 1} 星理解 · {Research.ResearchDays} 天",
                        $"Same map, tier {level - 1} × {Research.MaterialCost} · {Research.ResearchDays} days");
                details.text = title + "\n" + recipe;
                if (member != null)
                {
                    if (level > 1)
                        details.text += Localize("\n现有材料 ", "\nMaterials on hand ") +
                            $"{model.Count(member.Id, mapId, level - 1)} / {Research.MaterialCost}";
                    details.text += Localize("\n地图理解容量 ", "\nMap knowledge capacity ") +
                        $"{model.KnowledgeCount(member.Id)} / {Research.Capacity}";
                }
                Place(details.transform, 300, 344, 536, 126);
            }
            Place(start.transform, 851, researchingSkills ? 392 : 355, 211, researchingSkills ? 42 : 50);
            Place(forget.transform, 851, researchingSkills ? 492 : ready ? 385 : 424, 211, researchingSkills ? 42 : 50);
            planNotice.text = ready
                ? Localize("请在下方查看并处理该选手的待领成果。", "Review the player's unclaimed result below.")
                : !researchingSkills && level == 1 ? Localize("请选择二至五星作为研发目标。", "Choose tier 2–5 to start research.") : blocker;
            ShowHistory(member, result ?? active);
            SetCaption(mapTab, "地图理解", "Map knowledge");
            SetCaption(skillTab, "技巧研发", "Skill research");
            previousSkill.gameObject.SetActive(researchingSkills);
            nextSkill.gameObject.SetActive(researchingSkills);
            skillName.gameObject.SetActive(researchingSkills);
            coach.gameObject.SetActive(researchingSkills && member != null);
            coach.interactable = selectedCoach != null;
            learned.gameObject.SetActive(researchingSkills && owned.Length > 0);
            string forgetTarget = title;
            if (researchingSkills && owned.Length > 0)
            {
                int index = learnedIndex % owned.Length;
                var skill = owned[index];
                string map = $"{Research.MapName(skill.mapId)} · {Tier(Research.SkillLevel(skill.skillId))}";
                forgetTarget = $"{map} · {Research.SkillName(skill.skillId)}";
                learned.GetComponentInChildren<Text>(true).text = Localize("已学 ", "Learned ") +
                    $"{index + 1}/{owned.Length} · {map}\n{Research.SkillName(skill.skillId)}";
            }
            start.name = researchingSkills ? "Start FPS Skill Research" : "Start FPS Map Research";
            claim.name = result?.IsSkill == true ? "Claim FPS Skill Research" : "Claim FPS Map Research";
            start.gameObject.SetActive(!ready);
            start.interactable = blocker.Length == 0;
            claim.gameObject.SetActive(ready);
            claim.interactable = ready && member?.Id == result.memberId &&
                (!result.IsSkill || Research.SkillCost(result.level) <= model.SkillCapacity(result.memberId));
            claim.GetComponentInChildren<Text>(true).text = claim.interactable && claimBlocker.Length != 0
                ? Localize("腾出容量", "Free up space") : Localize("领取成果", "Claim result");
            discard.gameObject.SetActive(ready);
            SetCaption(discard, "放弃成果", "Discard result");
            forget.interactable = researchingSkills ? owned.Length > 0 : member != null && model.Count(member.Id, mapId, level) > 0;
            string forgetLabel = researchingSkills ? Localize("遗忘所选技巧", "Forget skill") : Localize("遗忘一份", "Forget one");
            if (confirmingForget)
                planNotice.text = Localize($"再次点击将遗忘{forgetTarget}。", $"Click again to forget {forgetTarget}.");
            forget.GetComponentInChildren<Text>().text = confirmingForget ? Localize("确认" + forgetLabel, "Confirm removal") : forgetLabel;
        }

        private static string Tier(int level) => Localize($"{level} 星", $"Tier {level}");
        private static string Duration(int days) => Localize($"{days} 天", days == 1 ? "1 day" : $"{days} days");

        private static string ProjectName(LegacyOpeningFpsResearch.Project project) =>
            $"{LegacyOpeningFpsResearch.MapName(project.mapId)} {Tier(project.level)}" + Localize("", " ") +
            (project.IsSkill ? LegacyOpeningFpsResearch.SkillName(project.skillId) : Localize("理解", "map knowledge"));
    }
}
