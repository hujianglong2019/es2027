using System;
using System.Collections.Generic;
using System.Linq;
using ESportsClub.Simulation;
using UnityEngine;
using UnityEngine.UI;
using Combatants = ESportsClub.Club.LegacyPlayerCareerHeroCatalogView.Combatants;
using static ESportsClub.Club.LegacyOpeningBusinessView;
using static ESportsClub.Club.LegacyOpeningScheduleView;
using static ESportsClub.Club.LegacyTitleGameSettings;

namespace ESportsClub.Club
{
    internal sealed class LegacyCareerPracticeEncounterView : IDisposable
    {
        private static readonly string[] Positions = { "上单", "打野", "中单", "射手", "辅助" };
        private readonly RectTransform layer;
        private readonly GameObject root;
        private readonly (RectTransform Rect, Vector2 Start, Vector2 End, float Delay)[] slide;
        private readonly RectTransform warning;
        private readonly CanvasGroup buttonGroup;
        private RectTransform details;
        private Combatants champions;
        private LegacyPlayerCareerCoachRosterView.Battle players;
        private bool fromComparison;
        private readonly Action<int>[] select = new Action<int>[2];
        private float elapsed;

        internal LegacyCareerPracticeEncounterView(Transform parent, Font font, LegacyPlayerCareer career,
            LegacyCareerPracticeMatch.Encounter pending, LegacyMobaLiveFrame frame, Action start, Action retreat)
        {
            var encounter = pending.BoardInput;
            layer = Rect("Career Encounter Layer", parent, Vector2.zero, Vector2.one);
            LegacyOpeningModalBackdrop.ShowChess(layer);
            root = UnityEngine.Object.Instantiate(Resources.Load<GameObject>("PlayerCareer/Practice/match_encounter"),
                layer, false);
            root.name = "Original Player Career Encounter";
            root.transform.SetAsLastSibling();
            var title = root.transform.Find("BgTitle/Title").GetComponent<Text>();
            string lane = encounter.Lane switch
            {
                LegacyCareerChessLane.Top => Localize("上路", "top lane"),
                LegacyCareerChessLane.Bottom => Localize("下路", "bottom lane"),
                _ => Localize("中路", "mid lane")
            };
            string kind = encounter.Kind switch
            {
                LegacyCareerChessEventKind.Gank => Localize("突袭", "a gank"),
                LegacyCareerChessEventKind.Teamfight => Localize("团战", "a teamfight"),
                _ => Localize("攻击", "an attack")
            };
            bool blueAttacks = encounter.AttackingSide == 0;
            title.text = blueAttacks ? Localize($"我方在{lane}向对方发起{kind}", $"Your team starts {kind} in {lane}") :
                Localize($"对方在{lane}向我方发起{kind}", $"The enemy starts {kind} in {lane}");
            title.resizeTextForBestFit = true;
            title.resizeTextMinSize = 16;
            title.resizeTextMaxSize = 26;
            var heroes = LegacyPlayerCareer.Training.heroes.ToDictionary(hero => hero.id);
            bool canWithdraw = pending.CanRetreat;
            string enter = encounter.QuickPass ? Localize("快速结算", "Auto-resolve") :
                encounter.Blue.Any(actor => actor.IsManual) ? Localize("进入战棋", "Enter battle") : Localize("观看战斗", "Watch battle");
            ShowTeam(root.transform.Find("Blue"), encounter.Blue, 0);
            ShowTeam(root.transform.Find("Red"), encounter.Red, 1);
            var buttons = root.transform.Find("Buttons");
            var confirm = buttons.Find("BtnConfirm").GetComponent<Button>();
            confirm.gameObject.SetActive(!canWithdraw);
            confirm.GetComponentInChildren<Text>(true).text = encounter.QuickPass ? enter : Localize("确定", "Confirm");
            confirm.onClick.AddListener(start.Invoke);
            var attack = buttons.Find("BtnAttack").GetComponent<Button>();
            attack.gameObject.SetActive(canWithdraw);
            attack.GetComponentInChildren<Text>(true).text = encounter.QuickPass ?
                Localize("进攻并快速结算", "Attack & auto-resolve") : Localize("攻击", "Attack");
            attack.onClick.AddListener(start.Invoke);
            var back = buttons.Find("BtnBack").GetComponent<Button>();
            back.gameObject.SetActive(canWithdraw && retreat != null);
            back.GetComponentInChildren<Text>(true).text = Localize("撤退", "Retreat");
            foreach (var caption in buttons.GetComponentsInChildren<Text>(true))
            {
                caption.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, 273f);
                caption.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, 36f);
                caption.horizontalOverflow = HorizontalWrapMode.Wrap;
                caption.verticalOverflow = VerticalWrapMode.Truncate;
                caption.resizeTextForBestFit = true;
                caption.resizeTextMinSize = 14;
                caption.resizeTextMaxSize = 22;
            }
            if (retreat != null)
                back.onClick.AddListener(retreat.Invoke);
            AddButton("Compare Career Encounter", buttons, font, Localize("对比参战选手", "Compare participants"),
                new Vector2(.37f, -.66f), new Vector2(.63f, -.14f), () => Inspect(0, -1));
            warning = (RectTransform)root.transform.Find("Bg/BgWarning");
            buttonGroup = buttons.GetComponent<CanvasGroup>();
            slide = new[]
            {
                Slide("Bg/LineLongTop", 0, .2f),
                Slide("Bg/LineLongBot", 0, .2f),
                Slide("BgTitle", 0, .4f),
                Slide("Blue", -508.51f, .5f),
                Slide("Red", 508.51f, .5f)
            };
            Advance(0f);

            (RectTransform, Vector2, Vector2, float) Slide(string path, float endX, float delay)
            {
                var node = (RectTransform)root.transform.Find(path);
                return (node, node.anchoredPosition, new Vector2(endX, node.anchoredPosition.y), delay);
            }

            void ShowTeam(Transform team, IReadOnlyList<LegacyCareerChessParticipant> members, int side)
            {
                var template = (RectTransform)team.Find("Item");
                bool useLayout = team.TryGetComponent<LayoutGroup>(out _);
                for (int index = 0; index < members.Count; index++)
                {
                    var actor = members[index];
                    var state = frame.Players[side * 5 + actor.Position];
                    var card = UnityEngine.Object.Instantiate(template, team, false);
                    card.name = $"Participant {side + 1}-{actor.Position + 1}";
                    if (!useLayout)
                        card.anchoredPosition -= Vector2.up * index * (template.rect.height + 7f);
                    card.Find("txt_name").gameObject.SetActive(false);
                    card.Find("Hero/Icon").GetComponent<Image>().sprite = Resources.Load<Sprite>(heroes[actor.HeroId].portrait);
                    LegacyPlayerCareerPreparationView.ShowMastery(card.Find("Hero"),
                        career.PracticeHeroMastery(side, actor.Position), font);
                    card.Find("lv/lv").GetComponent<Text>().text = state.Level.ToString();
                    var laneLabel = card.Find("PositionBg/position").GetComponent<Text>();
                    laneLabel.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, 80f);
                    laneLabel.resizeTextForBestFit = true;
                    laneLabel.resizeTextMinSize = 11;
                    laneLabel.resizeTextMaxSize = 18;
                    laneLabel.text = LegacyMobaEnglish.LaneNames(Positions)[actor.Position];
                    card.Find("hp/img_hp").localScale = new Vector3(Mathf.Clamp01(state.Health), 1f, 1f);
                    card.Find("hpText").GetComponent<Text>().text = "HP";
                    card.Find("Statuts/Spirit/Progress/SpiritValue").localScale =
                        new Vector3(Mathf.Clamp01(actor.Spirit / actor.SpiritLimit), 1, 1);
                    card.Find("Statuts/Stress/Progress/StressValue").localScale =
                        new Vector3(1, Mathf.Clamp01(actor.Stress / actor.StressLimit), 1);
                    int slot = index;
                    var inspect = card.GetComponent<Button>();
                    var hit = card.GetComponent<Image>();
                    hit.enabled = hit.raycastTarget = true;
                    inspect.targetGraphic = hit;
                    inspect.onClick.AddListener(() => ShowHero(side, slot, false));
                    card.gameObject.SetActive(true);
                }
            }

            string PlayerName(LegacyCareerChessParticipant player) =>
                player.MemberId == 0 ? career.PlayerNickname : career.PracticeMember(player.MemberId).nickname;

            void BackToEncounter()
            {
                if (fromComparison)
                    details.gameObject.SetActive(true);
                else
                    root.SetActive(true);
            }

            void ShowPlayer(int index)
            {
                players ??= new LegacyPlayerCareerCoachRosterView.Battle(layer, font, _ => BackToEncounter(),
                    selected => ShowHeroAt(selected, fromComparison), null, null, null);
                players.ShowEncounter(career, encounter, index);
            }

            void ShowHero(int side, int slot, bool comparing) =>
                ShowHeroAt(side == 0 ? slot : encounter.Blue.Count + slot, comparing);

            void ShowHeroAt(int selected, bool comparing)
            {
                if (elapsed < .8f || champions?.Open == true || players?.Open == true)
                    return;
                champions ??= new Combatants(layer, font, BackToEncounter, ShowPlayer, comparePlayers: index =>
                {
                    if (index < encounter.Blue.Count)
                        Inspect(0, index);
                    else
                        Inspect(1, index - encounter.Blue.Count);
                });
                fromComparison = comparing;
                var members = encounter.Blue.Select(actor => new Combatants.Member(actor, 0, PlayerName(actor)))
                    .Concat(encounter.Red.Select(actor => new Combatants.Member(actor, 1, PlayerName(actor))));
                champions.Show(members.ToArray(), selected, playerProfile: true);
                if (comparing)
                    details.gameObject.SetActive(false);
                root.SetActive(false);
            }

            void Inspect(int side, int slot)
            {
                if (elapsed < .8f || champions?.Open == true)
                    return;
                if (details == null)
                {
                    details = Rect("Career Encounter Comparison", layer, Vector2.zero, Vector2.one);
                    details.gameObject.AddComponent<Image>().color = new Color32(8, 17, 29, 251);
                    Label("Encounter Heading", details, font, title.text, 30, new Vector2(.05f, .935f), new Vector2(.95f, .995f));
                    string decision = canWithdraw && retreat != null
                        ? Localize("开战前撤退，本次遭遇不结算战果", "Retreat before battle to skip this encounter without combat rewards.")
                        : encounter.Kind == LegacyCareerChessEventKind.Teamfight
                            ? Localize("团战不能撤退", "You cannot retreat from a teamfight.")
                            : Localize("防守方不能撤退", "Defenders cannot retreat.");
                    if (encounter.DefenderHasTower)
                        decision = (blueAttacks ? Localize("敌方有防御塔", "Enemy tower") : Localize("我方有防御塔", "Allied tower")) +
                            " · " + decision;
                    Label("Encounter Decision", details, font, decision, 20, new Vector2(.05f, .885f), new Vector2(.95f, .935f));
                    AddSide(0, encounter.Blue, career.TeamName);
                    AddSide(1, encounter.Red, career.ActivePracticeOpponent.name);
                    AddButton("Close Career Encounter Comparison", details, font, Localize("返回遭遇", "Back to encounter"),
                        new Vector2(.14f, .045f), new Vector2(.36f, .12f), () => TryCloseDetails());
                    AddButton("Start Career Encounter", details, font, enter,
                        new Vector2(.39f, .045f), new Vector2(.61f, .12f), start.Invoke);
                    if (canWithdraw && retreat != null)
                        AddButton("Withdraw Career Encounter", details, font, Localize("撤退并返回比赛", "Retreat to match"),
                            new Vector2(.64f, .045f), new Vector2(.86f, .12f), retreat.Invoke);
                }
                if (slot >= 0)
                    select[side](slot);
                root.SetActive(false);
                details.gameObject.SetActive(true);
            }

            void AddSide(int side, IReadOnlyList<LegacyCareerChessParticipant> members, string teamName)
            {
                float left = side == 0 ? .05f : .51f;
                var panel = Rect($"Encounter Side {side}", details, new Vector2(left, .16f), new Vector2(left + .44f, .88f));
                panel.gameObject.AddComponent<Image>().color = side == 0 ? new Color32(26, 59, 87, 255) : new Color32(77, 40, 55, 255);
                int current = 0;
                var team = Label($"Encounter Team {side}", panel, font, "", 23, new Vector2(.21f, .88f), new Vector2(.79f, .98f));
                var icon = Rect("Hero", panel, new Vector2(.05f, .69f), new Vector2(.24f, .86f)).gameObject.AddComponent<Image>();
                icon.preserveAspect = true;
                var identity = Label($"Encounter Member {side}", panel, font, "", 24, new Vector2(.25f, .69f), new Vector2(.72f, .86f));
                AddButton($"Inspect Encounter Hero {side}", panel, font, Localize("英雄资料", "Hero details"),
                    new Vector2(.74f, .73f), new Vector2(.97f, .82f), () => ShowHero(side, current, true));
                var stats = Row("Stats", .49f, .68f);
                var basic = Row("Attack", .26f, .48f);
                var talent = Row("Talent", .02f, .25f);
                if (members.Count > 1)
                {
                    AddButton($"Previous Encounter Member {side}", panel, font, Localize("上一位", "Previous"),
                        new Vector2(.02f, .89f), new Vector2(.20f, .97f), () => Choose((current + members.Count - 1) % members.Count));
                    AddButton($"Next Encounter Member {side}", panel, font, Localize("下一位", "Next"),
                        new Vector2(.80f, .89f), new Vector2(.98f, .97f), () => Choose((current + 1) % members.Count));
                }
                select[side] = Choose;
                Choose(0);

                Text Row(string key, float bottom, float top) => Label($"Encounter {key} {side}", panel, font, "", 21,
                    new Vector2(.05f, bottom), new Vector2(.95f, top), TextAnchor.MiddleLeft);

                void Choose(int index)
                {
                    current = index;
                    var actor = members[index];
                    var hero = heroes[actor.HeroId];
                    var state = frame.Players[side * 5 + actor.Position];
                    string nickname = PlayerName(actor);
                    string control = actor.IsManual ? Localize("手动", "Manual") : Localize("自动", "Auto");
                    team.text = $"{teamName}   {index + 1}/{members.Count}";
                    icon.sprite = Resources.Load<Sprite>(hero.portrait);
                    identity.text = $"{nickname} · {LegacyMobaEnglish.LaneNames(Positions)[actor.Position]} · {control}\n" +
                        $"{hero.DisplayName}   Lv. {state.Level}";
                    string hp = $"{Mathf.CeilToInt(actor.Health)}/{Mathf.CeilToInt(actor.Combat.MaximumHealth)}";
                    string kda = $"K/D/A {state.Kills}/{state.Deaths}/{state.Assists}";
                    int gold = Mathf.FloorToInt(state.Gold);
                    stats.text = Localize($"生命 {hp} · 局内金币 {gold} · {kda}\n精神 {actor.Spirit:0.#}/{actor.SpiritLimit:0.#} · 压力 {actor.Stress:0.#}/{actor.StressLimit:0.#}\n行动速度 {actor.ActionSpeed:0.#} · 移动力 {actor.MoveRange} · 技巧星级 {actor.SkillStars}",
                        $"HP {hp} · Match gold {gold} · {kda}\nSpirit {actor.Spirit:0.#}/{actor.SpiritLimit:0.#} · Stress {actor.Stress:0.#}/{actor.StressLimit:0.#}\nSpeed {actor.ActionSpeed:0.#} · Movement {actor.MoveRange} · Skill stars {actor.SkillStars}");
                    basic.text = Localize("普攻 · ", "Basic attack · ") + LegacyCareerChessView.AttackText(actor.Combat);
                    talent.text = TalentText(actor);
                }
            }
        }

        private static string TalentText(LegacyCareerChessParticipant actor)
        {
            if (actor.TalentId == 0)
                return Localize("未装备天赋", "No talent equipped");
            if (LegacyCareerChessBoard.InspectTalent(actor) is not { } skill ||
                LegacyPlayerCareerDraftRules.QualifierTalent(actor.TalentId) is not { } talent)
                return Localize("本局无法使用该天赋", "Talent unavailable in this battle");
            string text = Localize("天赋 · ", "Talent · ") + talent.DisplayName + "\n" +
                LegacyCareerChessView.TalentScope(skill.Target) + " · " + LegacyCareerChessView.ReachText(skill.Range, skill.Area) +
                Localize($"\n消耗 {skill.Cost} 精神", $"\nSpirit cost {skill.Cost}");
            if (skill.Reserve > 0)
                text += Localize($" · 自动预留 {skill.Reserve:0.#} 精神", $" · Auto reserve {skill.Reserve:0.#} spirit");
            if (actor.Spirit - skill.Reserve < skill.Cost)
                text += Localize(" · 可用精神不足", " · Not enough spirit available");
            return text;
        }

        internal bool TryCloseDetails()
        {
            if (players?.Shortcut(KeyCode.Escape) == true || champions?.TryBack() == true)
                return true;
            if (details == null || !details.gameObject.activeSelf)
                return false;
            details.gameObject.SetActive(false);
            root.SetActive(true);
            return true;
        }

        internal void Advance(float delta)
        {
            if (players?.Open == true)
            {
                players.UpdateShortcuts();
                return;
            }
            if (champions?.Open == true)
            {
                champions.UpdateShortcuts();
                return;
            }
            if (elapsed >= .8f)
                return;
            elapsed += delta;
            foreach (var move in slide)
                move.Rect.anchoredPosition = Vector2.Lerp(move.Start, move.End, (elapsed - move.Delay) / .3f);
            float scale = Mathf.Clamp01(elapsed / .3f);
            warning.localScale = new Vector3(scale, scale, 1f);
            buttonGroup.interactable = elapsed >= .8f;
            buttonGroup.alpha = Mathf.Clamp01((elapsed - .5f) / .3f);
        }

        public void Dispose()
        {
            layer.gameObject.SetActive(false);
            UnityEngine.Object.Destroy(layer.gameObject);
        }
    }
}
