using System;
using System.Collections.Generic;
using System.Linq;
using ESportsClub.Simulation;
using UnityEngine;
using UnityEngine.UI;
using static ESportsClub.Club.LegacyOpeningScheduleView;
using static ESportsClub.Club.LegacyTitleGameSettings;
using Object = UnityEngine.Object;
using Relation = ESportsClub.Simulation.LegacyCareerRelationTalents;
using Talent = ESportsClub.Club.LegacyPlayerCareerDraftRules.Talent;

namespace ESportsClub.Club
{
    // UICareerNavRelation, UICareerNavRelationItem and UICareerNavRelationTalentItem.
    internal sealed class LegacyPlayerCareerRelationView
    {
        private readonly Transform panel;
        private readonly ScrollRect contacts, rewards;
        private readonly Button travel;
        private readonly Text name, destination, empty;
        private readonly Action<Talent> inspect;
        private readonly List<Transform> people = new(), awards = new();
        private LegacyPlayerCareer career;
        private int selected;

        internal LegacyPlayerCareerRelationView(Transform navigation, Font font, Action<int> goTo, Action<Talent> inspect)
        {
            this.inspect = inspect;
            panel = LegacyOpeningCareerMenu.Instantiate("PlayerCareer/FreeTime/relation_panel", navigation,
                "Original Career Relationships", font).transform;
            LegacyPlayerCareerPanelEntrance.Attach(panel.gameObject);
            foreach (var graphic in panel.GetComponentsInChildren<Graphic>(true))
                graphic.raycastTarget = false;
            foreach (var text in panel.GetComponentsInChildren<Text>(true))
                LegacyPlayerCareerHeroCatalogView.Fit(text);
            contacts = panel.Find("NPCList").GetComponent<ScrollRect>();
            rewards = panel.Find("SensibilityList").GetComponent<ScrollRect>();
            LegacyPlayerCareerHeroCatalogView.EnableScroll(contacts);
            LegacyPlayerCareerHeroCatalogView.EnableScroll(rewards);
            name = Label("Career Contact Name", panel, font, "", 32, new Vector2(.018f, .90f), new Vector2(.25f, .99f));
            empty = Label("Career Relationships Empty", panel, font, "", 30, new Vector2(.18f, .34f), new Vector2(.82f, .66f));
            travel = LegacyOpeningBusinessView.AddButton("Travel to Career Contact", panel, font, "",
                new Vector2(.025f, .025f), new Vector2(.245f, .11f), () => goTo(selected));
            destination = travel.GetComponentInChildren<Text>(true);
            destination.fontSize = 26;
            LegacyPlayerCareerHeroCatalogView.Fit(destination);
        }

        internal void Hide() => panel.gameObject.SetActive(false);

        internal void Show(LegacyPlayerCareer state)
        {
            if (career != state)
                selected = 0;
            career = state;
            panel.gameObject.SetActive(true);
            var known = career.KnownRelationships().ToArray();
            bool any = known.Length != 0;
            empty.gameObject.SetActive(!any);
            empty.text = Localize("外出时与人物交谈，建立关系后可在这里查看奖励。",
                "Talk to people while out. Once you form a relationship, its rewards will appear here.");
            foreach (string key in new[] { "Bg", "NPCImage", "NPCImage (1)", "NPCList", "SensibilityList" })
                panel.Find(key).gameObject.SetActive(any);
            name.gameObject.SetActive(any);
            travel.gameObject.SetActive(any);
            if (!any)
                return;

            TextAt(panel, "Bg/Title").text = Localize("关系奖励", "Relationship rewards");
            if (!known.Any(entry => entry.actor.id == selected))
                selected = known[0].actor.id;
            ResizeRows(contacts, people, known.Length);
            for (int i = 0; i < known.Length; i++)
            {
                var (actor, relation) = known[i];
                var row = people[i];
                row.name = "Career Contact " + actor.id;
                var button = row.GetComponent<Button>();
                button.image.raycastTarget = true;
                button.onClick.RemoveAllListeners();
                button.onClick.AddListener(() => Select(actor, relation));
                TextAt(row, "Konwn/Name").text = RelationshipTag(career, actor);
                TextAt(row, "Konwn/Level").text = relation.level.ToString();
                bool max = relation.level >= actor.maxLevel;
                TextAt(row, "Konwn/Text").text = max ? Localize("最高级", "Max") :
                    Localize($"好感 {relation.points}", $"Affinity {relation.points}");
                SetProgress(row.Find("Konwn/Progress"), relation.points);
            }
            ScrollToTop(contacts);
            int index = Array.FindIndex(known, entry => entry.actor.id == selected);
            Select(known[index].actor, known[index].relation);
            if (index > 0)
                contacts.verticalNormalizedPosition = 1f - (float)index / (known.Length - 1);
        }

        private static Text TextAt(Transform parent, string path) => parent.Find(path).GetComponent<Text>();

        private static void ScrollToTop(ScrollRect scroll)
        {
            scroll.StopMovement();
            LayoutRebuilder.ForceRebuildLayoutImmediate(scroll.content);
            scroll.verticalNormalizedPosition = 1;
        }

        private static void ResizeRows(ScrollRect scroll, List<Transform> rows, int count)
        {
            var template = scroll.content.Find("Item");
            while (rows.Count < count)
                rows.Add(Object.Instantiate(template, scroll.content, false));
            for (int i = 0; i < rows.Count; i++)
                rows[i].gameObject.SetActive(i < count);
        }

        // Keep both original ten-segment grids. Clip the foreground to the actual saved affinity.
        private static void SetProgress(Transform progress, int points)
        {
            var front = (RectTransform)progress.Find("UIbarFront");
            var back = (RectTransform)progress.Find("UIbarBG");
            if (back.childCount == 0)
            {
                foreach (var grid in new[] { front, back })
                {
                    var layout = grid.GetComponent<GridLayoutGroup>();
                    layout.constraint = GridLayoutGroup.Constraint.FixedRowCount;
                    layout.constraintCount = 1;
                    var segment = progress.Find(grid == front ? "frontItem" : "bgItem");
                    for (int i = 0; i < 10; i++)
                        Object.Instantiate(segment, grid, false).gameObject.SetActive(true);
                }
            }
            var bar = front.GetComponent<GridLayoutGroup>();
            front.sizeDelta = new Vector2((bar.cellSize.x + bar.spacing.x) * points / 10f, back.sizeDelta.y);
        }

        private void Select(LegacyPlayerCareer.NpcActor actor, LegacyPlayerCareer.NpcRelation relation)
        {
            selected = actor.id;
            foreach (var row in people)
                row.Find("Select").gameObject.SetActive(row.gameObject.activeSelf && row.name == "Career Contact " + selected);
            name.text = career.RelationshipName(actor);
            foreach (string key in new[] { "NPCImage", "NPCImage (1)" })
                SetPortrait(panel.Find(key), selected);
            var site = career.RelationshipLocation(selected);
            travel.interactable = site != null;
            destination.text = site == null ? Localize("当前时段无法拜访", "Unavailable at this time") :
                Localize($"前往{site.DisplayName}", $"Go to {site.DisplayName}");
            var earned = actor.rewards.Where(item => item.level <= relation.level).ToArray();
            ResizeRows(rewards, awards, earned.Length);
            for (int i = 0; i < earned.Length; i++)
                ShowReward(awards[i], earned[i]);
            ScrollToTop(rewards);
        }

        internal static void SetPortrait(Transform portrait, int id)
        {
            string path = id switch
            {
                16 => "PlayerCareer/Coach/portrait",
                15 => "PlayerCareer/CoachScout/scout_silhouette",
                13 or 22 or 26 => $"PlayerCareer/FreeTime/actor_{id}",
                _ => $"PlayerCareer/Qualifier/actor_{id}"
            };
            var texture = Resources.Load<Texture2D>(path);
            var original = portrait.GetComponent<Image>();
            original.enabled = false;
            var art = portrait.GetComponentInChildren<RawImage>(true);
            if (art == null)
            {
                var image = Rect("Portrait", portrait, Vector2.zero, Vector2.one);
                art = image.gameObject.AddComponent<RawImage>();
                art.color = original.color;
                art.raycastTarget = false;
                image.gameObject.AddComponent<AspectRatioFitter>().aspectMode = AspectRatioFitter.AspectMode.FitInParent;
            }
            art.enabled = texture != null;
            art.texture = texture;
            if (texture != null)
                art.GetComponent<AspectRatioFitter>().aspectRatio = (float)texture.width / texture.height;
        }

        // The relationship card and the rank receipt use the story title. The portrait
        // caption identifies the person separately, including a player's nickname.
        internal static string RelationshipTag(LegacyPlayerCareer state, LegacyPlayerCareer.NpcActor actor) => actor.id switch
        {
            12 => Localize("繁忙的工作", "A Busy Schedule"),
            13 => Localize("伯乐与马", "Mentor and Protégé"),
            15 => Localize("压力堆积", "Mounting Pressure"),
            16 => Localize("未圆的赛场", "An Unfinished Dream"),
            17 => Localize("初生牛犊", "Fearless Rookie"),
            18 => Localize("少年轻狂", "Young and Reckless"),
            19 => Localize("平庸循环", "Stuck in a Rut"),
            20 => Localize("疲惫旅程", "A Grueling Journey"),
            21 => Localize("成长梳理", "Taking Stock"),
            22 => Localize("只身北漂", "Alone in Beijing"),
            26 => Localize("一人频道", "Solo Channel"),
            _ => state.RelationshipName(actor)
        };

        internal static string TalentDetails(Talent talent, bool previewLink = false)
        {
            string requirement = LegacyPlayerCareer.TalentRequirement(talent);
            string result = (requirement.Length > 0 ? requirement + " · " : "") +
                Localize($"消耗 {talent.cost} 精神", $"Spirit cost {talent.cost}");
            if (previewLink)
                result += Localize(" · 查看英雄 →", " · Preview heroes →");
            if (LegacyCareerChessBoard.ManualTalentReach((uint)talent.id) is { } reach)
                result += "\n" + Localize("手操 · ", "Manual · ") +
                    LegacyCareerChessView.TalentReachText(reach.Target, reach.Range, reach.Area);
            return result;
        }

        // The original rank receipt and relationship list describe the formula before a
        // hero is chosen. The hero picker still evaluates it for a specific hero and level.
        internal static string RewardDetails(Talent talent, bool list)
        {
            string details = TalentDetails(talent, previewLink: list);
            if (!Relation.TryGet((uint)talent.id, out var source))
                return details;
            var effects = source.effects.Select(Describe).Concat(source.onDeath.Select(Describe).Select(effect =>
                Localize("目标死亡时，" + effect, "On target death, " + char.ToLowerInvariant(effect[0]) + effect.Substring(1))));
            return details + "\n" + string.Join(Localize("。", ". "), effects);

            string Describe(Relation.Effect effect)
            {
                string turns = Formula(effect.duration);
                string duration = !effect.timed || effect.kind == 21 ? "" :
                    Localize($"，持续 {turns} 回合", turns == "1" ? " for 1 turn" : $" for {turns} turns");
                if (effect.kind is 50 or 51 or 52)
                    return ShieldDescription(effect, turns, duration);
                string value = Formula(effect.value);
                string ability = LegacyCareerChessView.AbilityLabel(effect.ability);
                string target = source.target == 3 || effect.kind is 12 or 31
                    ? Localize("自身", "Self ") : Localize("目标", "Target ");
                string line = effect.kind switch
                {
                    0 => Localize("基础伤害 ", "Base damage ") + value,
                    11 or 12 or 31 or 32 => target + ability + " " + Signed(value, effect.value),
                    14 => Localize("目标行动值 ", "Target action ") + value,
                    19 => Localize("自身行动速度 ", "Own action speed ") + value,
                    21 => Localize($"自身回合结束时行动值设为 {value}", $"Set own action to {value} at turn end"),
                    40 => Localize("尝试移至目标身边", "Try to move next to the target"),
                    70 => Localize("目标无法移动", "Target cannot move"),
                    _ => throw new InvalidOperationException($"Unknown relationship reward effect {effect.kind}.")
                };
                return line + duration;
            }

            static string Signed(string value, Relation.Term[] terms) =>
                terms[^1].number < 0 ? value : "+" + (terms.Length > 1 ? "(" + value + ")" : value);
        }

        internal static string ShieldDescription(Relation.Effect effect, string capacity, string duration = "", int? calculated = null)
        {
            string shield = effect.kind switch
            {
                50 => Localize("通用护盾", "Universal shield"),
                51 => Localize("物理护盾", "Physical shield"),
                52 => Localize("魔法护盾", "Magic shield"),
                _ => throw new InvalidOperationException($"Unknown shield effect {effect.kind}.")
            };
            string absorption = Localize($"{shield} · 实战最多吸收 {capacity} 点伤害", $"{shield} · Absorbs up to {capacity} damage in battle");
            string formula = Localize("技能公式 ", "Skill formula ") + Formula(effect.value);
            if (calculated.HasValue)
                formula += $" = {calculated.Value}";
            return absorption + duration + "\n" + formula;
        }

        private static string Formula(Relation.Term[] terms)
        {
            string Role(int id) => LegacyPlayerCareer.ResearchRules.roles.Single(r => r.character == id).DisplayName +
                Localize("技能", " score");
            string Part(Relation.Term term) => term.kind switch
            {
                0 => term.number.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture),
                1 => term.number.ToString("0.##%", System.Globalization.CultureInfo.InvariantCulture),
                21 => Role(term.argument),
                28 => Localize("英雄总攻击", "(AD + AP)"),
                31 => " + ", 32 => " - ", 33 => " × ", 34 => " / ",
                _ => throw new InvalidOperationException($"Unknown relationship reward term {term.kind}.")
            };
            if (terms.Length == 3 && terms[1].kind == 33 && terms[2].number < 0)
                return Part(terms[2]) + " × " + Part(terms[0]);
            int count = terms.Length;
            if (count >= 3 && terms[^2].kind == 33 && terms[^1].kind == 0 && terms[^1].number == 1)
                count -= 2;
            return string.Concat(terms.Take(count).Select(Part));
        }

        private void ShowReward(Transform row, LegacyPlayerCareer.NpcReward reward)
        {
            row.name = "Career Relationship Reward " + reward.level;
            TextAt(row, "Level").text = reward.level.ToString();
            var title = TextAt(row, "Name");
            var description = TextAt(row, "Desc");
            var button = row.GetComponent<Button>();
            if (button == null)
            {
                var hit = row.gameObject.AddComponent<Image>();
                hit.color = Color.clear;
                button = row.gameObject.AddComponent<Button>();
                button.targetGraphic = hit;
            }
            button.onClick.RemoveAllListeners();
            button.interactable = false;
            string award = LegacyPlayerCareer.NpcAwardName(reward);
            if (reward.talent == 0)
            {
                title.text = Localize("属性强化", "Attribute bonus");
                description.text = award;
            }
            else if (LegacyPlayerCareerDraftRules.AuthoredRelationTalent((uint)reward.talent) is { } talent)
            {
                title.text = Localize($"天赋 · {award}", $"Talent · {award}");
                description.text = RewardDetails(talent, list: true);
                button.interactable = true;
                button.onClick.AddListener(() => inspect(talent));
            }
            else
            {
                title.text = Localize($"技巧效果 · {award}", $"Skill effect · {award}");
                description.text = LegacyPlayerCareer.ResearchRules.effects.First(effect => effect.id == reward.talent).DisplayDescription;
            }
        }
    }

    // The rank is already committed when RaiseLevel pauses the dialogue, including after a reload.
    internal sealed class LegacyPlayerCareerRelationResult
    {
        private readonly RectTransform root, frame;
        private readonly Transform panel;
        private readonly Button next;
        private readonly Action advance;
        private LegacyPlayerCareer career;
        private int level, npc;

        internal LegacyPlayerCareerRelationResult(Transform parent, Font font, Action advance)
        {
            this.advance = advance;
            root = Rect("Career Relationship Result", parent, Vector2.zero, Vector2.one);
            root.gameObject.SetActive(false);
            root.gameObject.AddComponent<Image>().color = Color.clear;
            frame = Rect("Career Relationship Frame", root, Vector2.one * .5f, Vector2.one * .5f);
            frame.sizeDelta = new Vector2(1920, 1080);
            panel = LegacyOpeningCareerMenu.Instantiate("PlayerCareer/FreeTime/relation_result", frame,
                "Original Career Relationship Result", font).transform;
            panel.gameObject.SetActive(true);
            LegacyPlayerCareerPanelEntrance.Attach(panel.gameObject, duration: .2f);
            LegacyPlayerCareerPanelEntrance.Attach(panel.Find("Content/GetTalent").gameObject, delay: .8f);
            LegacyPlayerCareerResearchView.AddFooter(frame, font, "Close Career Relationships", null);
            foreach (var graphic in panel.GetComponentsInChildren<Graphic>(true))
                graphic.raycastTarget = false;
            foreach (var text in panel.GetComponentsInChildren<Text>(true))
                LegacyPlayerCareerHeroCatalogView.Fit(text);
            next = panel.Find("Bottom/BtnContinue").GetComponent<Button>();
            next.gameObject.SetActive(true);
            next.name = "Advance Free Time Dialogue";
            next.image.raycastTarget = true;
            next.onClick.AddListener(Continue);
            var rect = (RectTransform)next.transform;
            rect.anchorMin = rect.anchorMax = Vector2.one * .5f;
            rect.anchoredPosition = new Vector2(0, -482);
            rect.sizeDelta = new Vector2(310, 70);
            ((RectTransform)rect.Find("Image")).sizeDelta = new Vector2(86, 40);
            ((RectTransform)rect.Find("Text")).sizeDelta = new Vector2(82, 34);
        }

        internal bool Visible => root.gameObject.activeInHierarchy;
        internal void Hide() => root.gameObject.SetActive(false);
        internal void Resize()
        {
            var size = root.rect.size;
            if (size.x > 0 && size.y > 0)
                frame.localScale = Vector3.one * Mathf.Min(size.x / 1920f, size.y / 1080f);
        }

        internal void Continue()
        {
            if (Visible && career.PendingRelationshipLevel == level && career.PendingRelationshipActor?.id == npc)
                advance();
        }

        internal void Show(LegacyPlayerCareer state, LegacyPlayerCareer.NpcActor actor)
        {
            career = state;
            npc = actor.id;
            level = career.PendingRelationshipLevel;
            root.SetAsLastSibling();
            root.gameObject.SetActive(true);
            Resize();
            LegacyOpeningModalBackdrop.Show(root, .86f);
            LegacyPlayerCareerResearchView.RefreshFooter(frame, career);
            LegacyPlayerCareerRelationView.SetPortrait(panel.Find("Content/Image"), npc);
            Text At(string path) => panel.Find(path).GetComponent<Text>();
            At("Top/Title").text = Localize("关系", "Relationships");
            At("Content/LevelUp/Text").text = level == 1 ? Localize("建立了新的关系", "New relationship") :
                Localize("关系等级提升", "Relationship leveled up");
            At("Content/LevelUp/Tag/Text (5)").text = LegacyPlayerCareerRelationView.RelationshipTag(career, actor);
            At("Content/LevelUp/Heart/Text (4)").text = level >= actor.maxLevel
                ? Localize("最高级", "Max") : Localize($"等级 {level}", $"Lv. {level}");
            next.transform.Find("Text").GetComponent<Text>().text = Localize("空格", "Space");
            next.transform.Find("Text (1)").GetComponent<Text>().text = Localize("继续", "Continue");
            var reward = actor.rewards.FirstOrDefault(item => item.level == level);
            panel.Find("Content/GetTalent").gameObject.SetActive(reward != null);
            if (reward == null)
                return;
            var title = At("Content/GetTalent/Text (2)");
            var name = At("Content/GetTalent/Text (1)");
            var description = At("Content/GetTalent/Text (3)");
            string award = LegacyPlayerCareer.NpcAwardName(reward);
            name.gameObject.SetActive(reward.talent != 0);
            description.gameObject.SetActive(reward.talent != 0);
            name.text = award;
            if (reward.talent == 0)
                title.text = award;
            else if (LegacyPlayerCareerDraftRules.AuthoredRelationTalent((uint)reward.talent) is { } talent)
            {
                title.text = Localize("获得新天赋", "New talent");
                description.text = LegacyPlayerCareerRelationView.RewardDetails(talent, list: false) +
                    Localize("\n在关系奖励中选择英雄，查看实际数值。", "\nSelect a hero in Relationships to see the values.");
            }
            else
            {
                title.text = Localize("解锁新技巧效果", "Skill effect unlocked");
                description.text = LegacyPlayerCareer.ResearchRules.effects.First(effect => effect.id == reward.talent).DisplayDescription;
            }
        }
    }
}
