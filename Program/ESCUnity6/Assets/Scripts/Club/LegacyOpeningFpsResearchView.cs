using System;
using System.Linq;
using System.Collections.Generic;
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
        private readonly Text details, progress, skillName;
        private LegacyOpeningLeague league;
        private DateTime day;
        private int memberIndex, memberPage, mapId, level, skillFamily, coachIndex, learnedIndex;
        private int? focusedProject;
        private bool confirmingForget, researchingSkills;

        internal LegacyOpeningFpsResearchView(Transform parent, Font font, Action changed, Action exit,
            Action<Member, bool, bool> contract, Action<int> emotion)
        {
            this.changed = changed;
            leaveResearch = exit;
            root = Rect("FPS Map Research", parent, Vector2.zero, Vector2.one);
            root.gameObject.AddComponent<Image>().color = new Color(0.025f, 0.04f, 0.07f, 0.9f);
            center = CreateCenter(root, font, "FPS 研发", "Close FPS Map Research", () => exit());
            var panel = Rect("Map Research Panel", center.Find("Bg"), Vector2.zero, Vector2.one);
            void Heading(string caption, float x, float right) =>
                Label(caption, panel, font, caption, 25, new Vector2(x, .88f), new Vector2(right, .97f), TextAnchor.MiddleLeft);
            Button ButtonAt(string name, string label, float left, float bottom, float right, float top, UnityAction clicked) =>
                AddButton(name, panel, font, label, new Vector2(left, bottom), new Vector2(right, top), clicked);

            Heading("选手", .04f, .23f);
            mapTab = ButtonAt("FPS Map Research Tab", "地图理解", .30f, .90f, .61f, .97f, () => SwitchMode(false));
            skillTab = ButtonAt("FPS Skill Research Tab", "技巧研发", .65f, .90f, .96f, .97f, () => SwitchMode(true));
            for (int index = 0; index < members.Length; index++)
            {
                int row = index;
                float top = .86f - index * .085f;
                members[index] = ButtonAt($"FPS Research Member {index}", "", .04f, top - .07f, .25f, top, () =>
                {
                    memberIndex = memberPage * members.Length + row;
                    Select();
                });
            }
            previous = ButtonAt("Previous FPS Research Members", "上一页", .04f, .09f, .14f, .15f, () => ChangePage(-1));
            next = ButtonAt("Next FPS Research Members", "下一页", .15f, .09f, .25f, .15f, () => ChangePage(1));
            foreach (var map in LegacyFpsBattlefield.AvailableMaps)
            {
                int id = map.MapId;
                float left = .30f + (id - 1) * .134f;
                maps[id - 1] = ButtonAt($"FPS Research Map {id}", LegacyOpeningFpsResearch.MapName(id), left, .75f, left + .126f, .84f,
                    () => { mapId = id; Select(); });
            }
            for (int index = 0; index < levels.Length; index++)
            {
                int selected = index + 1;
                float left = .30f + index * .134f;
                levels[index] = ButtonAt($"FPS Research Level {selected}", "", left, .62f, left + .126f, .71f,
                    () => { level = selected; Select(); });
            }
            previousSkill = ButtonAt("Previous FPS Skill", "上一个", .30f, .54f, .43f, .60f, () => ChangeSkill(-1));
            nextSkill = ButtonAt("Next FPS Skill", "下一个", .83f, .54f, .96f, .60f, () => ChangeSkill(1));
            skillName = Label("FPS Selected Skill", panel, font, "", 19, new Vector2(.44f, .54f), new Vector2(.82f, .60f), TextAnchor.MiddleCenter);
            coach = ButtonAt("Select FPS Research Coach", "", .30f, .46f, .96f, .52f, () => { coachIndex++; Refresh(); });
            learned = ButtonAt("Select Learned FPS Skill", "", .48f, .10f, .75f, .18f, () =>
            {
                learnedIndex++;
                confirmingForget = false;
                Refresh();
            });
            details = Label("FPS Research Materials", panel, font, "", 19, new Vector2(.30f, .33f), new Vector2(.96f, .60f), TextAnchor.UpperLeft);
            progress = Label("FPS Research Progress", panel, font, "", 18, new Vector2(.30f, .20f), new Vector2(.96f, .32f), TextAnchor.UpperLeft);
            forget = ButtonAt("Forget FPS Map Knowledge", "遗忘一份", .30f, .10f, .45f, .18f, Forget);
            discard = ButtonAt("Discard FPS Map Research", "放弃成果", .76f, .02f, .96f, .085f, () =>
            {
                if (Result(CurrentMember()) is { state: State.Ready } project)
                    Confirm(project, Localize("放弃成果", "Discard result"),
                        Localize("放弃后无法领取，已用材料不退还。", "You cannot claim this result later. Materials will not be refunded."),
                        () => league.FpsResearch.TryDiscard(project.id));
            });
            claim = ButtonAt("Claim FPS Map Research", "领取成果", .76f, .10f, .96f, .18f, Claim);
            start = ButtonAt("Start FPS Map Research", "开始研发", .76f, .10f, .96f, .18f, Start);
            previousProject = ButtonAt("Previous FPS Research Project", "", .30f, .02f, .46f, .085f, () => PageProject(-1));
            nextProject = ButtonAt("Next FPS Research Project", "", .58f, .02f, .74f, .085f, () => PageProject(1));
            projectNumber = Label("FPS Research Page", panel, font, "", 18, new Vector2(.46f, .02f), new Vector2(.58f, .085f));
            foreach (var text in new[] { details, progress, projectNumber })
            {
                text.resizeTextForBestFit = true;
                text.resizeTextMinSize = 13;
                text.resizeTextMaxSize = text.fontSize;
                text.supportRichText = false;
            }
            foreach (var action in new[] { start, claim })
                LegacyOpeningResearchForm.ActionStyle(action, true);
            foreach (var action in new[] { discard, forget })
                LegacyOpeningResearchForm.ActionStyle(action, false);
            refreshCaptions = BindCaptions(root.gameObject);
            BuildOverview(font, exit, contract, emotion);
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
            progress.text = $"{project.memberName} · {ProjectName(project)} · {status}";
        }

        private void OpenReplacement(Research.Project project)
        {
            if (picker != null && picker.activeSelf)
                return;
            var model = league.FpsResearch;
            int member = project.memberId;
            bool skills = project.IsSkill;
            var snapshot = skills ? model.Learned(member).ToArray() : Array.Empty<Research.LearnedSkill>();
            var entries = skills
                ? snapshot.Select(s => (Map: s.mapId, Level: Research.SkillLevel(s.skillId), Count: 1, Skill: s.skillId)).ToArray()
                : LegacyFpsBattlefield.AvailableMaps.SelectMany(map => Enumerable.Range(1, 5)
                    .Select(tier => (Map: map.MapId, Level: tier, Count: model.Count(member, map.MapId, tier), Skill: 0)))
                    .Where(entry => entry.Count > 0).ToArray();
            long used = skills ? model.UsedSkillCapacity(member) : model.KnowledgeCount(member);
            int limit = skills ? model.SkillCapacity(member) : Research.Capacity;
            int cost = skills ? Research.SkillCost(project.level) : 1;
            var selected = new int[entries.Length];
            int page = 0;
            const int pageSize = 6;
            int pages = Math.Max(1, (entries.Length + pageSize - 1) / pageSize);
            var overlay = Rect("FPS Research Replacement", root, Vector2.zero, Vector2.one);
            picker = overlay.gameObject;
            picker.AddComponent<Image>().color = new Color(0, 0, 0, .85f);
            var font = details.font;
            void Return() => LegacyOpeningResearchForm.Dismiss(overlay.gameObject);
            var frame = CreateCenter(overlay, font, Localize("腾出容量", "Free up space"), "Close FPS Replacement", Return);
            FitCenter(frame);
            var panel = frame.Find("Bg");
            Label("Reward", panel, font, project.memberName + " · " + ProjectName(project), 24,
                new Vector2(.08f, .88f), new Vector2(.92f, .97f));
            var summary = Label("Capacity Preview", panel, font, "", 20, new Vector2(.06f, .76f), new Vector2(.94f, .88f));
            var counter = Label("Page", panel, font, "", 18, new Vector2(.43f, .135f), new Vector2(.57f, .195f));
            var rows = new Button[pageSize];
            var icons = new Image[pageSize];
            var sprites = skills ? Resources.LoadAll<Sprite>("UI/fps").ToDictionary(sprite => sprite.name) : null;
            Button back = null, forward = null, accept = null;
            back = AddButton("Previous Replacement Page", panel, font, Localize("上一页", "Previous"),
                new Vector2(.25f, .135f), new Vector2(.42f, .195f), () => { page--; Draw(); });
            forward = AddButton("Next Replacement Page", panel, font, Localize("下一页", "Next"),
                new Vector2(.58f, .135f), new Vector2(.75f, .195f), () => { page++; Draw(); });
            AddButton("Cancel FPS Replacement", panel, font, Localize("返回研发", "Back to research"),
                new Vector2(.1f, .035f), new Vector2(.34f, .11f), Return);
            string action = Localize("遗忘并领取", "Forget and claim");
            accept = AddButton("Apply FPS Replacement", panel, font, action,
                new Vector2(.60f, .035f), new Vector2(.90f, .11f), Review);
            for (int i = 0; i < rows.Length; i++)
            {
                int slot = i;
                float top = .75f - .09f * i;
                rows[i] = AddButton("FPS Replacement Row " + i, panel, font, "",
                    new Vector2(.14f, top - .077f), new Vector2(.90f, top), () =>
                    {
                        int index = page * pageSize + slot;
                        if (selected[index] > 0)
                            selected[index] = 0;
                        else if (skills)
                            selected[index] = 1;
                        else
                            selected[index] = (int)Math.Min(entries[index].Count, Math.Max(0L, After() - limit));
                        Draw();
                    });
                if (skills)
                {
                    var icon = Rect("Skill", panel, new Vector2(.075f, top - .077f), new Vector2(.135f, top));
                    icons[i] = icon.gameObject.AddComponent<Image>();
                    icons[i].preserveAspect = true;
                    icons[i].raycastTarget = false;
                }
            }
            Draw();

            int Weight(int index) => skills ? Research.SkillCost(entries[index].Level) : 1;
            long After() => used + cost - selected.Select((count, i) => (long)count * Weight(i)).Sum();

            void Draw()
            {
                long after = After();
                string usage = $"{used} + {cost} − {used + cost - after} = {after} / {limit}";
                summary.text = Localize("选择要遗忘的项目 · 领取后用量 ", "Select what to forget · Usage after claim ") + usage +
                    (after > limit ? Localize($"\n还需腾出 {after - limit} 容量", $"\nFree {after - limit} more to claim") : "");
                if (skills)
                {
                    int before = Mathf.RoundToInt(model.Ak47CriticalBonus(member) * 100);
                    int projected = Mathf.RoundToInt((snapshot.Where((_, i) => selected[i] == 0)
                        .Sum(s => Research.SkillCriticalBonus(s.skillId)) + Research.SkillCriticalBonus(project.skillId)) * 100);
                    summary.text += Localize($"\nAK47 爆头加成合计 +{before} → +{projected} 个百分点",
                        $"\nTotal AK47 headshot bonus +{before} → +{projected} percentage points");
                }
                accept.interactable = after <= limit;
                back.interactable = page > 0;
                forward.interactable = page + 1 < pages;
                counter.text = $"{page + 1} / {pages}";
                for (int i = 0; i < rows.Length; i++)
                {
                    int index = page * pageSize + i;
                    bool visible = index < entries.Length;
                    rows[i].gameObject.SetActive(visible);
                    if (skills)
                        icons[i].gameObject.SetActive(visible);
                    if (!visible)
                        continue;
                    var item = entries[index];
                    if (skills)
                        icons[i].sprite = sprites.GetValueOrDefault(Research.SkillIcon(item.Skill));
                    bool chosen = selected[index] > 0;
                    rows[i].image.color = chosen ? new Color(.08f, .48f, .42f) : new Color(.21f, .32f, .44f);
                    rows[i].interactable = chosen || after > limit;
                    string name = $"{Research.MapName(item.Map)} · {Tier(item.Level)} · " +
                        (skills ? Research.SkillName(item.Skill) + Localize($" · 占用 {Weight(index)}", $" · Cost {Weight(index)}")
                            : Localize($"地图理解 × {item.Count}", $"Map knowledge × {item.Count}"));
                    rows[i].GetComponentInChildren<Text>().text = chosen
                        ? Localize($"将遗忘 × {selected[index]} · ", $"Forget × {selected[index]} · ") + name : name;
                }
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
            details.rectTransform.anchorMin = new Vector2(index < 0 ? .30f : researchingSkills ? .53f : .57f, .33f);
            if (index < 0)
                return;
            resultCard.anchoredPosition = new Vector2(324, researchingSkills ? -445 : -330);
            resultCard.localScale = Vector3.one * (researchingSkills ? .76f : .90f);
            BindProject(resultCard, project, member);
            string status = project.state switch
            {
                State.Claimed => Localize("已领取", "Claimed"),
                State.Discarded => Localize("已放弃", "Discarded"),
                State.Interrupted => Localize("已中断", "Interrupted"),
                _ => ""
            };
            if (status.Length > 0)
            {
                string summary = $"{ProjectName(project)} · {status} · {FormatDate(project.DueOn)}";
                progress.text = summary + (focusedProject.HasValue || progress.text.Length == 0 ? "" : "\n" + progress.text);
            }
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
            for (int index = 0; index < members.Length; index++)
            {
                int slot = memberPage * members.Length + index;
                var row = members[index];
                row.gameObject.SetActive(slot < roster.Length);
                row.interactable = slot != memberIndex;
                if (slot < roster.Length)
                {
                    var entry = roster[slot];
                    string status = model.Active(entry.Id) != null ? Localize(" · 研发中", " · Active") :
                        model.AwaitingClaim(entry.Id) != null ? Localize(" · 待领取", " · Ready") : "";
                    row.GetComponentInChildren<Text>().text = entry.Draft.PlayerIdentity.Nickname + status;
                }
            }
            previous.interactable = memberPage > 0;
            next.interactable = (memberPage + 1) * members.Length < roster.Length;
            foreach (var map in LegacyFpsBattlefield.AvailableMaps)
                maps[map.MapId - 1].interactable = map.MapId != mapId;
            for (int index = 0; index < levels.Length; index++)
            {
                int stars = index + 1;
                int quantity = member == null ? 0 : model.Count(member.Id, mapId, stars);
                levels[index].interactable = stars != level;
                levels[index].GetComponentInChildren<Text>().text = Localize($"{stars} 星 · {quantity} 份", $"Tier {stars} × {quantity}");
            }

            var result = Result(member);
            var active = member == null ? null : model.Active(member.Id);
            var selectedCoach = member == null ? null : SelectedCoach();
            int coachId = selectedCoach?.Id ?? 0;
            int skillId = LegacyOpeningFpsResearch.SkillId(skillFamily, level);
            var owned = member == null ? Array.Empty<LegacyOpeningFpsResearch.LearnedSkill>() : model.Learned(member.Id).ToArray();
            bool ready = result?.state == State.Ready;
            string claimBlocker = ready ? model.ClaimBlocker(result) : "";
            string title = LegacyOpeningFpsResearch.MapName(mapId) + Localize($" · {level} 星地图理解", $" · Tier {level} map knowledge");
            string recipe = level == 1 ? Localize("一星理解可用作研发材料。", "Tier 1 knowledge is used for research.") :
                Localize($"消耗 {LegacyOpeningFpsResearch.MaterialCost} 份同地图 {level - 1} 星理解 · {LegacyOpeningFpsResearch.ResearchDays} 天",
                    $"Same map, tier {level - 1} × {LegacyOpeningFpsResearch.MaterialCost} · {LegacyOpeningFpsResearch.ResearchDays} days");
            string blocker = member == null ? Localize("请选择选手。", "Select a player.") :
                researchingSkills ? model.SkillStartBlocker(member.Id, mapId, skillId, coachId, day) : model.StartBlocker(member.Id, mapId, level);
            if (researchingSkills)
            {
                int m4 = member == null ? 0 : model.TechniqueCount(member.Id, LegacyOpeningFpsResearch.M4Knowledge);
                int peek = member == null ? 0 : model.TechniqueCount(member.Id, LegacyOpeningFpsResearch.PeekKnowledge);
                string m4Name = LegacyOpeningFpsResearch.TechniqueName(LegacyOpeningFpsResearch.M4Knowledge);
                string peekName = LegacyOpeningFpsResearch.TechniqueName(LegacyOpeningFpsResearch.PeekKnowledge);
                recipe = $"{m4Name} {m4}/{level} · {peekName} {peek}/{LegacyOpeningFpsResearch.PeekCost(level)}";
                skillName.text = $"{LegacyOpeningFpsResearch.SkillName(skillId)} · {Tier(level)}";
                coach.GetComponentInChildren<Text>(true).text = selectedCoach == null ? Localize("无在任教练", "No active coach") :
                    $"{selectedCoach.Name} · {Duration(model.SkillDays(member.Id, level, coachId, day))}";
                details.text = title + " × 1\n" + recipe + (member == null ? "" :
                    Localize("\n技巧容量 ", "\nSkill capacity ") + $"{model.UsedSkillCapacity(member.Id)} / {model.SkillCapacity(member.Id)}");
            }
            else
                details.text = title + "\n" + recipe + (member == null ? "" :
                    Localize("\n地图理解 ", "\nMap knowledge ") + $"{model.KnowledgeCount(member.Id)} / {LegacyOpeningFpsResearch.Capacity}" + Localize(" 份", ""));
            var detailsTop = details.rectTransform.anchorMax;
            detailsTop.y = researchingSkills ? .45f : .60f;
            details.rectTransform.anchorMax = detailsTop;
            progress.text = ready ? $"{result.memberName} · {ProjectName(result)}" + Localize(" · 待领取", " · Ready to claim") + "\n" + claimBlocker
                : active != null ? Localize("研发中 · ", "Researching · ") + ProjectName(active) +
                    Localize($" · {active.DueOn:MM-dd} 完成", $" · Due {active.DueOn:MM-dd}")
                : !researchingSkills && level == 1 ? "" : blocker;
            ShowHistory(member, result ?? active);
            mapTab.interactable = researchingSkills;
            skillTab.interactable = !researchingSkills;
            previousSkill.gameObject.SetActive(researchingSkills);
            nextSkill.gameObject.SetActive(researchingSkills);
            skillName.gameObject.SetActive(researchingSkills);
            coach.gameObject.SetActive(researchingSkills && member != null);
            coach.interactable = selectedCoach != null;
            learned.gameObject.SetActive(researchingSkills && owned.Length > 0);
            if (owned.Length > 0)
            {
                var skill = owned[learnedIndex % owned.Length];
                learned.GetComponentInChildren<Text>(true).text = $"{Research.MapName(skill.mapId)} · {Tier(LegacyOpeningFpsResearch.SkillLevel(skill.skillId))} {LegacyOpeningFpsResearch.SkillName(skill.skillId)}";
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
            forget.interactable = researchingSkills ? owned.Length > 0 : member != null && model.Count(member.Id, mapId, level) > 0;
            string forgetLabel = researchingSkills ? Localize("遗忘所选技巧", "Forget skill") : Localize("遗忘一份", "Forget one");
            forget.GetComponentInChildren<Text>().text = confirmingForget ? Localize("确认" + forgetLabel, "Confirm?") : forgetLabel;
        }

        private static string Tier(int level) => Localize($"{level} 星", $"Tier {level}");
        private static string Duration(int days) => Localize($"{days} 天", days == 1 ? "1 day" : $"{days} days");

        private static string ProjectName(LegacyOpeningFpsResearch.Project project) =>
            $"{LegacyOpeningFpsResearch.MapName(project.mapId)} {Tier(project.level)}" + Localize("", " ") +
            (project.IsSkill ? LegacyOpeningFpsResearch.SkillName(project.skillId) : Localize("理解", "map knowledge"));
    }
}
