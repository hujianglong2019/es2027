using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using static ESportsClub.Club.LegacyOpeningScheduleView;
using static ESportsClub.Club.LegacyTitleGameSettings;
using Object = UnityEngine.Object;

namespace ESportsClub.Club
{
    // UICareerBanPickDetail. Browsing either pool never changes the acting blue slot.
    internal sealed class LegacyPlayerCareerDraftDetail
    {
        private readonly RectTransform root, frame;
        private readonly Font font;
        private readonly IReadOnlyDictionary<int, Sprite> art;
        private readonly Action<int> back;
        private readonly Team[] teams;
        private readonly LegacyPlayerCareerHeroCatalogView.HeroHint hover;
        private readonly Button inspect, skills, select, confirm;
        private readonly Text notice, title;
        private readonly RectTransform bottom, actingPlayer;
        private readonly Image banPortrait;
        private LegacyPlayerCareerHeroCatalogView catalog;
        private LegacyPlayerCareerResearchView manager;
        private LegacyPlayerCareer career;
        private Team focused;
        private int hero, previousSkill;
        private int turn, actingSlot, pending;
        private IReadOnlyDictionary<int, LegacyPlayerCareerDraftRules.DraftSkill> actingPool;
        private bool banning;
        private Func<int, bool> lockHero;
        private bool Manual => lockHero != null;

        internal bool Open => root.gameObject.activeInHierarchy;

        internal LegacyPlayerCareerDraftDetail(Transform board, Font font, IReadOnlyDictionary<int, Sprite> art, Action<int> back)
        {
            this.font = font;
            this.art = art;
            this.back = back;
            root = Rect("Career Draft Details", board, Vector2.zero, Vector2.one);
            root.gameObject.AddComponent<Image>().color = new Color(.04f, .05f, .09f, .87f);
            frame = (RectTransform)LegacyOpeningCareerMenu.Instantiate("PlayerCareer/Practice/draft_detail",
                root, "UICareerBanPickDetail", font).transform;
            frame.anchorMin = frame.anchorMax = Vector2.one * .5f;
            frame.anchoredPosition = Vector2.zero;
            frame.sizeDelta = new Vector2(1920, 1080);
            foreach (var text in frame.GetComponentsInChildren<Text>(true))
            {
                LegacyPlayerCareerHeroCatalogView.Fit(text);
                text.supportRichText = false;
            }
            var header = frame.Find("Top/Current");
            title = At(header, "Skill");
            title.gameObject.SetActive(true);
            actingPlayer = (RectTransform)Object.Instantiate(frame.Find("Center/Blue/Player/CurrentBlue"), header, false);
            actingPlayer.name = "Pick";
            actingPlayer.anchorMin = actingPlayer.anchorMax = actingPlayer.pivot = Vector2.one * .5f;
            actingPlayer.anchoredPosition = Vector2.zero;
            var ban = Rect("Ban", header, Vector2.one * .5f, Vector2.one * .5f);
            ban.sizeDelta = new Vector2(100, 100);
            var atlas = Resources.LoadAll<Sprite>("PlayerCareer/CareerUI");
            Image BanImage(string name, int size, string sprite)
            {
                var image = Rect(name, ban, Vector2.one * .5f, Vector2.one * .5f).gameObject.AddComponent<Image>();
                image.rectTransform.sizeDelta = Vector2.one * size;
                image.raycastTarget = false;
                if (sprite != null)
                    image.sprite = atlas.Single(item => item.name == sprite);
                return image;
            }
            BanImage("Image", 45, "icon_ban1");
            banPortrait = BanImage("Champion", 82, null);
            BanImage("Kuang", 92, "kuang_10");
            notice = Label("Draft Detail Status", frame, font, "", 23, new Vector2(.025f, .01f), new Vector2(.55f, .078f),
                TextAnchor.MiddleLeft);
            LegacyPlayerCareerHeroCatalogView.Fit(notice);
            notice.supportRichText = false;
            bottom = (RectTransform)frame.Find("Bottom");
            // BtnSelect and BtnConfirm share the original detail and space button frames.
            var choose = Object.Instantiate(bottom.Find("BtnDetail"), bottom, false);
            choose.name = "BtnSelect";
            choose.Find("Image").GetComponent<Image>().sprite =
                Resources.LoadAll<Sprite>("PlayerCareer/CareerUI2").Single(item => item.name == "shubiao1");
            Object.Instantiate(bottom.Find("BtnSkill"), bottom, false).name = "BtnConfirm";
            inspect = Footer("BtnDetail", 3, Localize("英雄资料", "Hero details"), Inspect);
            select = Footer("BtnSelect", 2, Localize("预选", "Preview"), Choose);
            skills = Footer("BtnSkill", 1, Localize("蓝方技巧", "Blue skills"), OpenSkills);
            confirm = Footer("BtnConfirm", 1, "", Confirm);
            Footer("BtnBack", 0, Localize("返回", "Back"), () => TryBack());
            var filter = Resources.Load<GameObject>("PlayerCareer/Training/hero_select_panel").transform
                .Find("Pool/Filter").GetComponent<Dropdown>();
            hover = new LegacyPlayerCareerHeroCatalogView.HeroHint(frame, font);
            teams = new[] { new Team(this, 0, "Blue", filter), new Team(this, 1, "Red", filter) };
            Hide();

            Button Footer(string name, int order, string caption, Action click)
            {
                var key = (RectTransform)bottom.Find(name);
                key.anchorMin = key.anchorMax = new Vector2(1, .5f);
                key.anchoredPosition = new Vector2(-135 - order * 265, 0);
                var icon = (RectTransform)key.Find("Image");
                icon.pivot = new Vector2(.5f, .5f);
                icon.anchoredPosition = new Vector2(37.5f, 0);
                At(key, "Text (1)").text = caption;
                return Bind(key, "Draft Detail " + name, click);
            }
        }

        internal void Show(LegacyPlayerCareer state, int slot)
        {
            lockHero = null;
            ShowPools(state, slot);
            RefreshSkills();
        }

        internal void ShowTurn(LegacyPlayerCareer state, int choice, Func<int, bool> commit)
        {
            if (!state.PracticeDraftNeedsInput)
                return;
            turn = state.PracticeDraftTurn;
            var action = LegacyPlayerCareerDraftRules.Turn(state.ActivePracticeOpponent, turn);
            banning = action.IsBan;
            actingSlot = banning ? 0 : action.Slot;
            actingPool = banning ? null : state.PracticeDraftPool(0, actingSlot);
            lockHero = commit;
            pending = state.CanLockPracticeHero(choice) ? choice : 0;
            ShowPools(state, actingSlot);
            if (pending != 0)
                Focus(teams[0], pending);
            RefreshPreview();
        }

        private void ShowPools(LegacyPlayerCareer state, int slot)
        {
            career = state;
            root.SetAsLastSibling();
            root.gameObject.SetActive(true);
            LegacyOpeningModalBackdrop.Show(root, .7f);
            frame.gameObject.SetActive(true);
            Resize();
            bottom.sizeDelta = new Vector2(Manual ? 1060 : 800, 82);
            ((RectTransform)inspect.transform).anchoredPosition = new Vector2(Manual ? -930 : -665, 0);
            notice.rectTransform.anchorMax = new Vector2(Manual ? .44f : .55f, .078f);
            title.rectTransform.sizeDelta = new Vector2(620, Manual ? 42 : 84);
            title.rectTransform.anchoredPosition = new Vector2(0, Manual ? 84 : 8.55f);
            title.text = Localize("禁选详情", "Draft details");
            actingPlayer.gameObject.SetActive(Manual && !banning);
            banPortrait.transform.parent.gameObject.SetActive(Manual && banning);
            skills.gameObject.SetActive(false);
            confirm.gameObject.SetActive(false);
            Focus(null, 0);
            var moves = career.PracticeDraftDecisions;
            for (int side = 0; side < 2; side++)
            for (int i = 0; i < 3; i++)
            {
                var ban = moves.FirstOrDefault(move => move.IsBan && move.Side == side && move.Slot == i);
                string color = side == 0 ? "Blue" : "Red";
                var cell = frame.Find($"Top/Ban{color}/BanHero{i + 1}");
                var icon = cell.Find("Hero/Icon").GetComponent<Image>();
                cell.Find("suo").gameObject.SetActive(ban.HeroId != 0);
                cell.Find("di").gameObject.SetActive(ban.HeroId != 0);
                icon.gameObject.SetActive(ban.HeroId != 0);
                icon.sprite = ban.HeroId == 0 ? null : art[ban.HeroId];
                icon.preserveAspect = true;
            }
            var locked = moves.Select(move => move.HeroId).ToHashSet();
            foreach (var team in teams)
                team.Show(slot, locked);
        }

        private bool CanChoose(int id) => Manual && career.PracticeDraftTurn == turn && career.CanLockPracticeHero(id);

        private void Choose()
        {
            if (!frame.gameObject.activeInHierarchy || focused == null || !focused.Visible.Contains(hero))
                return;
            if (!CanChoose(hero))
            {
                string reason = career.PracticeDraftDecisions.Any(move => move.IsBan && move.HeroId == hero)
                    ? Localize("已禁用", "Already banned") : Localize("已选用", "Already picked");
                notice.text = reason + " · " + HeroName(hero) + (pending == 0 ? "" :
                    Localize($"。仍预选 {HeroName(pending)}。", $". Preview unchanged: {HeroName(pending)}."));
                return;
            }
            pending = hero;
            RefreshPreview();
        }

        private static string HeroName(int id) => LegacyPlayerCareer.Training.heroes.Single(item => item.id == id).DisplayName;

        private void RefreshPreview()
        {
            string name = pending == 0 ? "" : HeroName(pending);
            string position = LegacyPlayerCareerPreparationView.Positions[actingSlot];
            title.text = banning ? Localize("蓝方禁用", "Blue ban") : Localize($"蓝方{position}选用", $"Blue {position} pick");
            if (banning)
            {
                banPortrait.gameObject.SetActive(pending != 0);
                banPortrait.sprite = pending == 0 ? null : art[pending];
            }
            else
            {
                teams[0].Draw(actingPlayer, actingSlot);
                teams[0].RefreshStarter(actingSlot);
            }
            confirm.gameObject.SetActive(pending != 0);
            At(confirm.transform, "Text (1)").text = banning ? Localize("确认禁用", "Ban hero") : Localize("确认选用", "Pick hero");
            notice.text = pending == 0
                ? Localize("左键预选英雄，右键查看资料。", "Left-click to preview a hero. Right-click for details.")
                : banning ? Localize($"待禁用：{name}。按空格确认。", $"Ban {name}? Press Space to confirm.")
                : Localize($"蓝方{position}待选用：{name}。按空格确认。", $"Pick {name} for Blue {position}? Press Space to confirm.");
        }

        internal void UseSpace()
        {
            if (Manual)
                Confirm();
            else
                OpenSkills();
        }

        private void Confirm()
        {
            if (!confirm.gameObject.activeInHierarchy || teams.Any(team => team.Choosing || team.FilterOpen) || !CanChoose(pending))
                return;
            if (!lockHero(pending))
                notice.text = Localize("未能保存禁选，请重试", "Draft not saved. Try again.");
        }

        private void RefreshSkills()
        {
            int slot = teams[0].Slot;
            bool ready = career.CanChoosePracticeDraftSkills;
            skills.gameObject.SetActive(ready);
            string starter = LegacyPlayerCareerPreparationView.Positions[slot];
            var choices = career.PracticeDraftSkills(slot);
            notice.text = !ready ? Localize("本页仅供查看，不能更换技巧。", "View only. Skills cannot be changed here.")
                : choices.Count == 0 ? Localize($"蓝方{starter}没有适用技巧，可查看全部技巧。", $"Blue {starter} has no compatible skills. You can still view all skills.")
                : choices.Count == 1 && choices[0].index == career.PracticeMatchSkill(0, slot)?.index
                    ? Localize($"蓝方{starter}已装备唯一适用的技巧。", $"Blue {starter} already has the only compatible skill equipped.")
                : Localize($"蓝方{starter}可更换技巧。右键查看英雄资料。", $"Change skills for Blue {starter}. Right-click a hero for details.");
        }

        private void Focus(Team team, int id)
        {
            focused?.Mark(hero, false);
            focused = team;
            hero = id;
            focused?.Mark(hero, true);
            inspect.gameObject.SetActive(team != null);
            select.gameObject.SetActive(team != null && CanChoose(id));
        }

        private void Inspect()
        {
            if (focused == null || !focused.Visible.Contains(hero))
                return;
            catalog ??= new LegacyPlayerCareerHeroCatalogView(root, font, () => frame.gameObject.SetActive(true));
            frame.gameObject.SetActive(false);
            catalog.ShowPickerDetails(focused.Visible, hero);
        }

        private void OpenSkills()
        {
            if (!skills.gameObject.activeInHierarchy || teams.Any(team => team.Choosing || team.FilterOpen))
                return;
            int slot = teams[0].Slot;
            int locked = career.PracticePick(0, slot).HeroId;
            previousSkill = career.PracticeMatchSkill(0, slot)?.index ?? 0;
            manager ??= new LegacyPlayerCareerResearchView(root, font, ReturnFromSkills);
            frame.gameObject.SetActive(false);
            manager.ShowSelect(career, locked, previousSkill, slot);
        }

        private void ReturnFromSkills()
        {
            frame.gameObject.SetActive(true);
            int slot = teams[0].Slot;
            var equipped = career.PracticeMatchSkill(0, slot);
            if (equipped == null || equipped.index == previousSkill)
                return;
            teams[0].RefreshStarter(slot);
            string position = LegacyPlayerCareerPreparationView.Positions[slot];
            string skill = equipped.DisplayName + (string.IsNullOrEmpty(equipped.DisplayEffect) ? "" : " · " + equipped.DisplayEffect);
            notice.text = Localize($"蓝方{position}已装备 {skill}（{equipped.level} 级）",
                $"Blue {position} equipped {skill} (Lv. {equipped.level}).");
        }

        private void Resize()
        {
            float scale = Mathf.Min(root.rect.width / 1920f, root.rect.height / 1080f);
            if (scale > 0 && !Mathf.Approximately(frame.localScale.x, scale))
                frame.localScale = Vector3.one * scale;
        }

        internal void UpdateShortcuts()
        {
            if (!Open)
                return;
            Resize();
            hover.Reposition();
            if (catalog?.IsOpen == true)
                catalog.UpdateShortcuts();
        }

        internal bool TryBack()
        {
            if (!Open)
                return false;
            if (catalog?.TryBack() == true || manager?.TryBack() == true || teams.Any(team => team.CloseMenu()))
                return true;
            Hide();
            back(teams[0].Slot);
            return true;
        }

        internal void Hide()
        {
            manager?.Hide();
            catalog?.Hide();
            root.gameObject.SetActive(false);
        }

        private static Text At(Transform root, string path) => root.Find(path).GetComponent<Text>();

        private static Button Bind(Transform key, string label, Action action)
        {
            var image = key.GetComponent<Image>();
            if (image == null)
            {
                image = key.gameObject.AddComponent<Image>();
                image.color = Color.clear;
            }
            image.raycastTarget = true;
            var button = key.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            button.name = label;
            button.onClick.AddListener(() => { LegacyTitleSettingsView.PlayClick(); action(); });
            return button;
        }

        private sealed class Team
        {
            private readonly LegacyPlayerCareerDraftDetail owner;
            private readonly int side;
            private readonly Transform panel, current, menu;
            private readonly Transform[] starters = new Transform[5];
            private readonly Dropdown level, role;
            private readonly ScrollRect scroll;
            private readonly Text empty;
            private readonly Dictionary<int, Transform> cards = new();
            private readonly Dictionary<int, int[]> classes = new();
            private IReadOnlyDictionary<int, LegacyPlayerCareerDraftRules.DraftSkill> pool;
            internal readonly List<int> Visible = new();
            internal int Slot { get; private set; }
            internal bool Choosing => menu.gameObject.activeSelf;
            // The project's uGUI Dropdown creates its popup alongside the template.
            internal bool FilterOpen => level.template.parent.Find("Dropdown List") != null ||
                role.template.parent.Find("Dropdown List") != null;

            internal Team(LegacyPlayerCareerDraftDetail owner, int side, string color, Dropdown filter)
            {
                this.owner = owner;
                this.side = side;
                panel = owner.frame.Find("Center/" + color);
                current = panel.Find("Player/Current" + color);
                menu = owner.frame.Find(color + "ChangePanel");
                var change = panel.Find("Player/BtnChange");
                change.Find("Image").GetComponent<Image>().raycastTarget = true;
                Bind(change, "Draft Detail Change " + color, () =>
                {
                    menu.SetAsLastSibling();
                    menu.gameObject.SetActive(true);
                });
                Bind(menu.Find("Image"), "Draft Detail Cancel " + color, () => menu.gameObject.SetActive(false));
                var first = (RectTransform)menu.Find("0");
                for (int i = 4; i >= 0; i--)
                {
                    int slot = i;
                    var row = slot == 0 ? first : Object.Instantiate(first, menu, false);
                    row.anchoredPosition = new Vector2(0, -126.4f * slot);
                    starters[slot] = row;
                    Bind(row, $"Draft Detail {color} Starter {slot}", () =>
                    {
                        menu.gameObject.SetActive(false);
                        if (slot == Slot)
                            return;
                        Select(slot);
                        if (side == 0 && !owner.Manual)
                            owner.RefreshSkills();
                    });
                }

                level = Filter("Level", Localize("熟练度", "Mastery"), Enumerable.Range(0, 6)
                    .Select(i => LegacyPlayerCareerResearchView.MasteryName(5 - i)));
                role = Filter("Character", Localize("职业", "Class"), Enumerable.Range(1, 6)
                    .Select(id => LegacyPlayerCareer.ResearchRules.roles.Single(item => item.character == id).DisplayName));

                scroll = panel.Find("Heros").gameObject.AddComponent<ScrollRect>();
                scroll.viewport = (RectTransform)scroll.transform.Find("Viewport");
                scroll.viewport.anchorMax = Vector2.one;
                scroll.viewport.offsetMin = scroll.viewport.offsetMax = Vector2.zero;
                scroll.viewport.GetComponent<Image>().enabled = false;
                scroll.viewport.gameObject.AddComponent<RectMask2D>();
                scroll.content = (RectTransform)scroll.viewport.Find("Content");
                LegacyPlayerCareerHeroCatalogView.EnableScroll(scroll);
                scroll.scrollSensitivity = 45;
                var grid = scroll.content.gameObject.AddComponent<GridLayoutGroup>();
                grid.cellSize = new Vector2(100, 140);
                grid.spacing = new Vector2(15, 8);
                grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
                grid.constraintCount = 8;
                scroll.content.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
                empty = Label("Draft Detail Empty " + color, scroll.viewport, owner.font,
                    Localize("没有符合条件的英雄", "No heroes match these filters."), 24, Vector2.zero, Vector2.one);
                var template = scroll.content.Find("Item");
                foreach (var champion in LegacyPlayerCareerDraftRules.Original.champions.OrderBy(item => item.id))
                {
                    int id = champion.id;
                    var card = Object.Instantiate(template, scroll.content, false);
                    cards.Add(id, card);
                    classes.Add(id, champion.characters);
                    card.Find("Icon").GetComponent<Image>().sprite = owner.art[id];
                    At(card, "Name").text = LegacyPlayerCareer.Training.heroes.Single(item => item.id == id).DisplayName;
                    Bind(card, $"Draft Detail {color} Hero {id}", () =>
                    {
                        owner.Focus(this, id);
                        if (owner.Manual)
                            owner.Choose();
                    });
                    card.gameObject.AddComponent<LegacyCareerHeroPointer>().Bind(() => owner.Focus(this, id), () =>
                    {
                        owner.Focus(this, id);
                        owner.Inspect();
                    });
                    owner.hover.Bind(card, id);
                }

                Dropdown Filter(string key, string label, IEnumerable<string> values)
                {
                    At(panel, key + "/Text").text = label;
                    var holder = panel.Find($"{key}/{key}Dropdown");
                    var control = Object.Instantiate(filter, holder, false);
                    control.name = $"Draft Detail {color} {key}";
                    var rect = (RectTransform)control.transform;
                    rect.anchorMin = Vector2.zero;
                    rect.anchorMax = Vector2.one;
                    rect.offsetMin = rect.offsetMax = Vector2.zero;
                    rect.localScale = Vector3.one;
                    foreach (var text in control.GetComponentsInChildren<Text>(true))
                    {
                        text.font = owner.font;
                        LegacyPlayerCareerHeroCatalogView.Fit(text);
                    }
                    control.ClearOptions();
                    control.AddOptions(new[] { Localize("全部", "All") }.Concat(values).ToList());
                    control.onValueChanged.AddListener(_ => RefreshPool());
                    control.gameObject.SetActive(true);
                    return control;
                }
            }

            internal void Show(int slot, HashSet<int> locked)
            {
                menu.gameObject.SetActive(false);
                var state = owner.career;
                var club = panel.Find("Club");
                var clubName = At(club, "name");
                LegacyPlayerCareerPracticeView.FitNickname(clubName);
                clubName.text = side == 0 ? state.TeamName : state.ActivePracticeOpponent.name;
                var logo = club.Find("logo").GetComponent<Image>();
                logo.color = Color.white;
                logo.sprite = Resources.Load<Sprite>(side == 0 ? "PlayerCareer/" + state.Logo : state.ActivePracticeOpponent.logo);
                foreach (var (id, card) in cards)
                    card.Find("Disable").gameObject.SetActive(locked.Contains(id));
                for (int i = 0; i < 5; i++)
                    Draw(starters[i], i);
                Select(slot);
            }

            private void Select(int slot)
            {
                Slot = slot;
                pool = owner.career.PracticeDraftPool(side, slot);
                for (int i = 0; i < 5; i++)
                    starters[i].Find("Hero/Select").gameObject.SetActive(i == slot);
                Draw(current, slot);
                level.SetValueWithoutNotify(0);
                role.SetValueWithoutNotify(0);
                RefreshPool();
            }

            internal void RefreshStarter(int slot)
            {
                if (slot == Slot)
                    Draw(current, slot);
                Draw(starters[slot], slot);
            }

            internal void Draw(Transform row, int slot)
            {
                var state = owner.career;
                int id = side == 0 ? state.TeamMembers()[slot] : state.ActivePracticeOpponent.opponents[slot].id;
                var member = state.PracticeMember(id);
                row.Find("Role/Icon").GetComponent<Image>().sprite = Resources.Load<Sprite>(member.portrait);
                LegacyPlayerCareerPracticeView.DraftNickname(row.Find("Role"), id == 0 ? state.PlayerNickname : member.nickname);
                int playerLevel = side == 0 && state.IsFollowUpMatch ? state.SettledMemberLevel(id) : member.level;
                At(row, "Role/Level").text = $"Lv. {playerLevel}";
                At(row, "Role/Position/Text").text = LegacyPlayerCareerPreparationView.Positions[slot];
                var pick = state.PracticeDraftDecisions.FirstOrDefault(move => !move.IsBan && move.Side == side && move.Slot == slot);
                int preview = owner.Manual && !owner.banning && side == 0 && slot == owner.actingSlot ? owner.pending : 0;
                if (row == current || row == owner.actingPlayer)
                    row.Find("Hero/Select").gameObject.SetActive(preview != 0);
                int champion = preview != 0 ? preview : pick.HeroId;
                var caption = At(row, "Skill/Name");
                caption.rectTransform.anchoredPosition = Vector2.zero;
                caption.rectTransform.sizeDelta = new Vector2(133, 102);
                caption.resizeTextMaxSize = 20;
                if (champion == 0)
                {
                    row.Find("Hero/Hero").gameObject.SetActive(false);
                    caption.text = Localize("尚未选用", "Not picked");
                    return;
                }
                row.Find("Hero/Hero").gameObject.SetActive(true);
                var icon = row.Find("Hero/Hero/Icon").GetComponent<Image>();
                icon.sprite = owner.art[champion];
                icon.raycastTarget = true;
                owner.hover.Bind(icon.transform, champion);
                var equipped = preview == 0 ? state.PracticeMatchSkill(side, slot) : owner.actingPool[preview];
                int mastery = preview == 0 ? state.PracticeHeroMastery(side, slot) : equipped?.level ?? 0;
                At(row, "Hero/Hero/Level").text = mastery > 0 ? $"Lv. {mastery}" : "";
                caption.text = equipped == null ? Localize("无技巧", "No skill")
                    : $"Lv. {equipped.level}\n{equipped.DisplayName}\n{equipped.DisplayEffect}";
            }

            private void RefreshPool()
            {
                if (owner.focused == this)
                    owner.Focus(null, 0);
                Visible.Clear();
                foreach (var (id, card) in cards)
                {
                    int mastery = pool[id]?.level ?? 0;
                    bool match = (level.value == 0 || mastery == 6 - level.value) &&
                        (role.value == 0 || classes[id].Contains(role.value));
                    card.gameObject.SetActive(match);
                    if (!match)
                        continue;
                    Visible.Add(id);
                    LegacyPlayerCareerPreparationView.ShowMasteryLabel(At(card, "Level"), mastery);
                }
                empty.gameObject.SetActive(Visible.Count == 0);
                LayoutRebuilder.ForceRebuildLayoutImmediate(scroll.content);
                scroll.StopMovement();
                scroll.verticalNormalizedPosition = 1;
            }

            internal void Mark(int id, bool selected) => cards[id].Find("Image").gameObject.SetActive(selected);

            internal bool CloseMenu()
            {
                if (FilterOpen)
                {
                    level.Hide();
                    role.Hide();
                }
                else if (Choosing)
                    menu.gameObject.SetActive(false);
                else
                    return false;
                return true;
            }
        }
    }
}
