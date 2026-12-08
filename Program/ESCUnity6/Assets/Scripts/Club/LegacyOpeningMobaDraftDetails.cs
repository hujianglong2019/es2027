using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using Catalog = ESportsClub.Club.LegacyStarterDevelopmentRules.Catalog;
using Team = ESportsClub.Club.LegacyOpeningLeague.LeagueTeam;

namespace ESportsClub.Club
{
    internal sealed class LegacyOpeningMobaDraftDetails
    {
        private static readonly Color Panel = new(0.09f, 0.14f, 0.20f, 1f);
        private static readonly Color ButtonColor = new(0.21f, 0.31f, 0.43f, 1f);
        private static readonly Color Selected = new(0.28f, 0.46f, 0.64f, 1f);
        private static readonly Color Used = new(0.16f, 0.19f, 0.24f, 1f);

        private static readonly string[] Roles = { "Fighters", "Master", "Assassin", "Tank", "Shooter", "Support" };
        private static readonly string[] RoleNames = { "战士", "法师", "刺客", "坦克", "射手", "辅助" };

        private readonly string[] lanes, mastery;
        private readonly Font font;
        private readonly Func<string, string> localize;
        private readonly Action close;
        private readonly Action<int> chooseHero;
        private readonly Action<int, int> chooseSkill;
        private readonly RectTransform overlay;
        private readonly Text title, status;
        private readonly Button confirm;
        private readonly Side blue, red;
        private LegacyOpeningMobaDraft draft;
        private Catalog catalog;
        private int selectedHero;

        internal bool IsOpen => overlay.gameObject.activeSelf;

        internal LegacyOpeningMobaDraftDetails(Transform parent, Font font, string[] lanes, string[] mastery,
            Func<string, string> localize, Action close, Action<int> chooseHero, Action<int, int> chooseSkill)
        {
            this.font = font;
            this.lanes = lanes;
            this.mastery = mastery;
            this.localize = localize;
            this.close = close;
            this.chooseHero = chooseHero;
            this.chooseSkill = chooseSkill;

            overlay = Rect(parent, "Draft Details", Vector2.zero, Vector2.zero);
            overlay.anchorMin = Vector2.zero;
            overlay.anchorMax = Vector2.one;
            overlay.offsetMin = overlay.offsetMax = Vector2.zero;
            overlay.gameObject.AddComponent<Image>().color = new Color(0f, 0f, 0f, 0.79f);
            var frame = Rect(overlay, "Details Frame", new Vector2(1510, 844), Vector2.zero);
            frame.gameObject.AddComponent<Image>().color = Panel;
            title = Label(frame, "Title", "", 28, 900, 44, 0, 384);
            Button(frame, "Close Details", "关闭", 100, 40, 681, 384, close);
            blue = new Side(this, frame, true, -369);
            red = new Side(this, frame, false, 369);
            status = Label(frame, "Selection Status", "", 20, 960, 44, -125, -381);
            confirm = Button(frame, "Confirm Selection", "确认", 154, 44, 640, -381, Confirm).control;
            Close();
        }

        internal void Show(LegacyOpeningLeague league, LegacyOpeningMobaDraft state, Team opponent)
        {
            catalog = league.DevelopmentRules;
            draft = state;
            selectedHero = 0;
            overlay.SetAsLastSibling();
            overlay.gameObject.SetActive(true);
            int position = draft.CurrentTurn?.StarterPosition ?? 0;
            title.text = draft.IsComplete ? "英雄技巧选择"
                : draft.CurrentTurn?.StarterPosition == null ? "请选择禁用的英雄" : "请选择使用的英雄";
            blue.Show(league.PlayerTeam, position);
            red.Show(opponent, position);
            UpdateSelection();
        }

        internal void Close() => overlay.gameObject.SetActive(false);

        private string HeroName(int heroId) => localize(catalog.GetChampion(heroId).NameKey);

        private void UpdateSelection()
        {
            status.text = draft.IsComplete ? "查看双方英雄池，可调整己方已选英雄的技巧"
                : selectedHero == 0 ? "请选择一名尚未被禁用或选用的英雄" : "已选择 " + HeroName(selectedHero);
            confirm.interactable = draft.IsComplete || (draft.RequiresPlayerChoice && draft.IsAvailable(selectedHero));
            blue.ColorCards();
            red.ColorCards();
        }

        private void InspectHero(Side side, int hero)
        {
            side.Inspect(hero);
            if (draft.RequiresPlayerChoice && draft.IsAvailable(hero))
            {
                selectedHero = hero;
                UpdateSelection();
            }
        }

        private void Confirm()
        {
            if (draft.IsComplete)
                close();
            else if (draft.RequiresPlayerChoice && draft.IsAvailable(selectedHero))
                chooseHero(selectedHero);
        }

        private sealed class Side
        {
            private readonly LegacyOpeningMobaDraftDetails view;
            private readonly bool isBlue;
            private readonly Text heading, bans, heroHeading, attributes, matchups, skillStatus;
            private readonly (Button control, Text label) masteryFilter, roleFilter;
            private readonly (Button control, Text label)[] members = new (Button, Text)[5];
            private readonly (Button control, Text label)[] skills = new (Button, Text)[4];
            private readonly ScrollRect scroll;
            private readonly RectTransform pool;
            private readonly List<HeroCard> cards = new();
            private Team team;
            private int lane, masterySelection, role, inspectedHero;
            private LegacyStarterRoster.Specialization Development => team.Members[lane].Draft.Development;
            private IReadOnlyList<LegacyOpeningMobaDraft.Pick?> Picks =>
                isBlue ? view.draft.PlayerPicks : view.draft.OpponentPicks;

            internal Side(LegacyOpeningMobaDraftDetails view, Transform parent, bool isBlue, float x)
            {
                this.view = view;
                this.isBlue = isBlue;
                var pane = Rect(parent, isBlue ? "Blue Details" : "Red Details", new Vector2(704, 694), new Vector2(x, 9));
                pane.gameObject.AddComponent<Image>().color = new Color(0.12f, 0.19f, 0.27f, 1f);
                heading = view.Label(pane, "Club Name", "", 23, 666, 34, 0, 321);
                heading.color = isBlue ? new Color(0.56f, 0.80f, 1f) : new Color(1f, 0.63f, 0.57f);
                bans = view.Label(pane, "Club Bans", "", 17, 670, 32, 0, 289);
                for (int i = 0; i < members.Length; i++)
                {
                    int position = i;
                    members[i] = view.Button(pane, "Starter " + (i + 1), "", 129, 49, -272 + i * 136, 242,
                        () => ShowMember(position));
                }
                masteryFilter = view.Button(pane, "Mastery Filter", "", 326, 38, -170, 187, () =>
                {
                    masterySelection = (masterySelection + 1) % (view.mastery.Length + 1);
                    RefreshPool();
                });
                roleFilter = view.Button(pane, "Role Filter", "", 326, 38, 170, 187, () =>
                {
                    role = (role + 1) % (Roles.Length + 1);
                    RefreshPool();
                });

                var viewport = Rect(pane, "Hero Pool Viewport", new Vector2(675, 228), new Vector2(0, 46));
                viewport.gameObject.AddComponent<Image>().color = new Color(0.07f, 0.12f, 0.18f, 1f);
                viewport.gameObject.AddComponent<RectMask2D>();
                scroll = viewport.gameObject.AddComponent<ScrollRect>();
                scroll.viewport = viewport;
                scroll.horizontal = false;
                scroll.movementType = ScrollRect.MovementType.Clamped;
                scroll.scrollSensitivity = 33;
                pool = Rect(viewport, "Hero Pool", Vector2.zero, Vector2.zero);
                pool.anchorMin = new Vector2(0, 1);
                pool.anchorMax = Vector2.one;
                pool.pivot = new Vector2(0.5f, 1f);
                pool.anchoredPosition = Vector2.zero;
                scroll.content = pool;
                var grid = pool.gameObject.AddComponent<GridLayoutGroup>();
                grid.padding = new RectOffset(6, 6, 6, 6);
                grid.cellSize = new Vector2(160, 47);
                grid.spacing = new Vector2(6, 5);
                grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
                grid.constraintCount = 4;

                heroHeading = view.Label(pane, "Inspected Hero", "", 22, 663, 34, 0, -93);
                attributes = view.Label(pane, "Hero Attributes", "", 16, 660, 34, 0, -128);
                matchups = view.Label(pane, "Hero Matchups", "", 16, 660, 54, 0, -171);
                skillStatus = view.Label(pane, "Skill Status", "", 16, 660, 28, 0, -216);
                for (int i = 0; i < skills.Length; i++)
                {
                    int slot = i;
                    skills[i] = view.Button(pane, "Hero Skill " + (i + 1), "", 326, 35,
                        i % 2 == 0 ? -170 : 170, -257 - i / 2 * 41, () => SelectSkill(slot));
                }
            }

            internal void Show(Team newTeam, int position)
            {
                team = newTeam;
                heading.text = team.Name;
                var banList = isBlue ? view.draft.PlayerBans : view.draft.OpponentBans;
                bans.text = banList.Count == 0 ? "禁用 · 暂无" : "禁用 · " + string.Join("、", banList.Select(view.HeroName));
                ShowMember(position);
            }

            private void ShowMember(int position)
            {
                lane = position;
                masterySelection = role = 0;
                for (int i = 0; i < members.Length; i++)
                {
                    members[i].label.text = view.lanes[i] + "\n" + team.Members[i].Draft.PlayerIdentity.Nickname;
                    members[i].control.image.color = i == lane ? Selected : ButtonColor;
                }
                RefreshPool();
                Inspect(Picks[position]?.HeroId ?? 0);
            }

            private void RefreshPool()
            {
                masteryFilter.label.text = "熟练度 · " + (masterySelection == 0 ? "全部" : view.mastery[masterySelection - 1]);
                roleFilter.label.text = "定位 · " + (role == 0 ? "全部" : RoleNames[role - 1]);
                var heroes = view.catalog.GetHeroPool(Development)
                    .Where(entry => (masterySelection == 0 || entry.Level == masterySelection - 1) &&
                        (role == 0 || Array.IndexOf(entry.Hero.Roles, Roles[role - 1]) >= 0)).ToArray();
                for (int i = 0; i < heroes.Length; i++)
                {
                    if (cards.Count <= i)
                        cards.Add(new HeroCard(this, pool));
                    var (champion, level) = heroes[i];
                    cards[i].Show(champion, level);
                }
                for (int i = heroes.Length; i < cards.Count; i++)
                    cards[i].control.gameObject.SetActive(false);
                int rows = (heroes.Length + 3) / 4;
                pool.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, rows == 0 ? 12 : rows * 52 + 7);
                scroll.StopMovement();
                scroll.verticalNormalizedPosition = 1;
                ColorCards();
            }

            internal void ColorCards()
            {
                foreach (var card in cards)
                {
                    if (!card.control.gameObject.activeSelf)
                        continue;
                    card.control.image.color = card.id == view.selectedHero ? Selected
                        : view.draft.IsAvailable(card.id) ? ButtonColor : Used;
                    card.portrait.color = view.draft.IsAvailable(card.id) ? Color.white : new Color(0.72f, 0.72f, 0.72f, 1f);
                }
            }

            internal void Inspect(int heroId)
            {
                inspectedHero = heroId;
                var options = Skills();
                if (heroId == 0)
                {
                    heroHeading.text = "选择英雄以查看详情";
                    attributes.text = matchups.text = skillStatus.text = "";
                }
                else
                {
                    var hero = view.catalog.GetChampion(heroId);
                    int level = options.Select(entry => entry.skill.Stars).DefaultIfEmpty().Max();
                    heroHeading.text = view.HeroName(heroId) + " · " + view.mastery[level];
                    attributes.text = string.Join(" / ", hero.Roles.Select(RoleName)) +
                        $"    防御 {hero.Defense}    输出 {hero.Offense}    难度 {hero.Difficulty}";
                    matchups.text = "搭档 " + Names(hero.Partners) + "    克制 " + Names(hero.Counters) +
                        "\n被克制 " + Names(view.catalog.GetCounteredBy(heroId));
                    skillStatus.text = options.Length == 0 ? "无适用技巧" :
                        CanEditSkill ? "点击技巧为当前英雄选用" : "该选手的适用技巧";
                }

                for (int i = 0; i < skills.Length; i++)
                {
                    var (button, label) = skills[i];
                    button.gameObject.SetActive(i < options.Length);
                    if (i >= options.Length)
                        continue;
                    var (skill, index) = options[i];
                    label.text = view.localize(view.catalog.GetSkillNameKey(skill.EffectId)) + $" · {skill.Stars} 星";
                    button.image.color = Picks[lane]?.HeroId == heroId && Picks[lane]?.SkillIndex == index
                        ? Selected : ButtonColor;
                    button.interactable = CanEditSkill;
                }
            }

            private static string RoleName(string key)
            {
                int at = Array.IndexOf(Roles, key);
                return at >= 0 ? RoleNames[at] : key;
            }

            private string Names(IEnumerable<int> ids)
            {
                var names = ids.Select(view.HeroName).ToArray();
                return names.Length == 0 ? "—" : string.Join("、", names);
            }

            private bool CanEditSkill => isBlue && view.draft.IsComplete && Picks[lane]?.HeroId == inspectedHero;

            private (LegacyStarterRoster.HeroSkill skill, int index)[] Skills()
            {
                if (inspectedHero == 0)
                    return Array.Empty<(LegacyStarterRoster.HeroSkill, int)>();
                var hero = view.catalog.GetChampion(inspectedHero);
                return Development.Skills.Select((skill, i) => (skill, index: i + 1))
                    .Where(entry => Catalog.AppliesTo(entry.skill, hero)).ToArray();
            }

            private void SelectSkill(int slot)
            {
                if (!CanEditSkill)
                    return;
                var options = Skills();
                if (slot >= options.Length)
                    return;
                view.chooseSkill(lane, options[slot].index);
                Inspect(inspectedHero);
            }

            private sealed class HeroCard
            {
                internal readonly Button control;
                internal readonly Image portrait;
                private readonly Text label;
                private readonly Side side;
                internal int id;

                internal HeroCard(Side side, Transform parent)
                {
                    this.side = side;
                    var rect = Rect(parent, "Hero Pool Entry", new Vector2(160, 47), Vector2.zero);
                    control = CreateButton(rect, () => side.view.InspectHero(side, id));
                    portrait = Rect(control.transform, "Champion Portrait", new Vector2(36, 36), new Vector2(-57, 0))
                        .gameObject.AddComponent<Image>();
                    portrait.raycastTarget = false;
                    portrait.preserveAspect = true;
                    label = side.view.Label(control.transform, "Champion Name And Mastery", "", 13, 108, 43, 22, 0);
                }

                internal void Show(Catalog.Champion hero, int level)
                {
                    id = hero.Id;
                    control.name = "Hero " + id;
                    portrait.sprite = LegacyRosterPortraits.ResolveHero(hero.Image);
                    label.text = side.view.HeroName(id) + "\n" + side.view.mastery[level];
                    control.gameObject.SetActive(true);
                }
            }
        }

        private static RectTransform Rect(Transform parent, string name, Vector2 size, Vector2 at)
        {
            var rect = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
            rect.SetParent(parent, false);
            rect.sizeDelta = size;
            rect.anchoredPosition = at;
            return rect;
        }

        private Text Label(Transform parent, string name, string copy, int size, float width, float height, float x, float y)
        {
            var text = Rect(parent, name, new Vector2(width, height), new Vector2(x, y)).gameObject.AddComponent<Text>();
            text.font = font;
            text.fontSize = size;
            text.color = Color.white;
            text.alignment = TextAnchor.MiddleCenter;
            text.supportRichText = false;
            text.raycastTarget = false;
            text.text = copy;
            return text;
        }

        private (Button control, Text label) Button(Transform parent, string name, string copy,
            float width, float height, float x, float y, Action action)
        {
            var rect = Rect(parent, name, new Vector2(width, height), new Vector2(x, y));
            var label = Label(rect, "Label", copy, 17, width - 8, height - 2, 0, 0);
            return (CreateButton(rect, action), label);
        }

        private static Button CreateButton(RectTransform rect, Action action)
        {
            var image = rect.gameObject.AddComponent<Image>();
            image.color = ButtonColor;
            var button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            button.onClick.AddListener(() => action());
            return button;
        }
    }
}
