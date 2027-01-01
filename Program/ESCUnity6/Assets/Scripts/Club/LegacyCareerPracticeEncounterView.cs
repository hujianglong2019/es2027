using System;
using System.Collections.Generic;
using System.Linq;
using ESportsClub.Simulation;
using UnityEngine;
using UnityEngine.UI;
using Combatants = ESportsClub.Club.LegacyPlayerCareerHeroCatalogView.Combatants;
using static ESportsClub.Club.LegacyOpeningScheduleView;
using static ESportsClub.Club.LegacyTitleGameSettings;
using Object = UnityEngine.Object;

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
            root = Object.Instantiate(Resources.Load<GameObject>("PlayerCareer/Practice/match_encounter"),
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
            var buttons = root.transform.Find("Buttons");
            var confirm = buttons.Find("BtnConfirm").GetComponent<Button>();
            Sprite[] atlas = null;
            ShowTeam(root.transform.Find("Blue"), encounter.Blue, 0);
            ShowTeam(root.transform.Find("Red"), encounter.Red, 1);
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
            Command("Compare Career Encounter", buttons, Localize("对比参战选手", "Compare participants"),
                new Vector2(.37f, -.66f), new Vector2(.63f, -.14f), () => Inspect(0, -1));
            Sprite Art(string name) => (atlas ??= Resources.LoadAll<Sprite>("PlayerCareer/CareerUI"))
                .Single(sprite => sprite.name == name);

            Button Command(string name, Transform parent, string caption, Vector2 min, Vector2 max, Action action)
            {
                // Use the encounter's own button, but never carry over its battle-start action.
                var button = Object.Instantiate(confirm, parent, false);
                button.name = name;
                var rect = (RectTransform)button.transform;
                rect.anchorMin = min;
                rect.anchorMax = max;
                rect.offsetMin = rect.offsetMax = Vector2.zero;
                var text = button.GetComponentInChildren<Text>(true);
                text.rectTransform.anchorMin = new Vector2(.035f, .04f);
                text.rectTransform.anchorMax = new Vector2(.965f, .96f);
                text.rectTransform.offsetMin = text.rectTransform.offsetMax = Vector2.zero;
                text.font = font;
                text.text = caption;
                text.color = Color.white;
                text.raycastTarget = false;
                button.targetGraphic = button.GetComponent<Image>();
                button.image.raycastTarget = true;
                button.onClick = new Button.ButtonClickedEvent();
                button.onClick.AddListener(() => { LegacyTitleSettingsView.PlayClick(); action(); });
                button.gameObject.SetActive(true);
                return button;
            }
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
                    var card = Object.Instantiate(template, team, false);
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
                    // UIMobaSimBattleNew is already populated and has finished sliding in.
                    // Keep its mirrored cards and animated border at the original canvas scale.
                    var center = Vector2.one * .5f;
                    details = Rect("Career Encounter Comparison", layer, center, center);
                    details.sizeDelta = ((RectTransform)root.transform).sizeDelta;
                    var bg = Copy("Bg");
                    var heading = Copy("BgTitle");
                    heading.anchoredPosition = new Vector2(0, 451);
                    heading.Find("Title").name = "Encounter Heading";
                    ((RectTransform)bg.Find("Image")).sizeDelta = new Vector2(1920, 1036);
                    ((RectTransform)bg.Find("Image")).anchoredPosition = Vector2.zero;
                    // Open the frame to leave the lower half for both skill readouts.
                    Move("LineLongTop", -22);
                    Move("LineLongBot", 22);
                    Move("LineLongTop/LineShortGroupBotRight", -1019);
                    Move("LineLongBot/LineShortGroupTopLeft", 1020);
                    Move("LineLongTop/LineMidTop", -211);
                    Move("LineLongBot/LineMidBot", 537);
                    Move("BgWarning", 163);
                    void Move(string path, float y)
                    {
                        var item = (RectTransform)bg.Find(path);
                        item.anchoredPosition = new Vector2(item.anchoredPosition.x, y);
                    }
                    string decision = canWithdraw && retreat != null
                        ? Localize("开战前撤退，本次遭遇不结算战果", "Retreat before battle to skip this encounter without combat rewards.")
                        : encounter.Kind == LegacyCareerChessEventKind.Teamfight
                            ? Localize("团战不能撤退", "You cannot retreat from a teamfight.")
                            : Localize("防守方不能撤退", "Defenders cannot retreat.");
                    if (encounter.DefenderHasTower)
                        decision = (blueAttacks ? Localize("敌方有防御塔", "Enemy tower") : Localize("我方有防御塔", "Allied tower")) +
                            " · " + decision;
                    Label("Encounter Decision", details, font, decision, 22,
                        new Vector2(.05f, .848f), new Vector2(.95f, .884f));
                    AddSide(0, encounter.Blue, career.TeamName);
                    AddSide(1, encounter.Red, career.ActivePracticeOpponent.name);
                    bool withdraw = canWithdraw && retreat != null;
                    float left = withdraw ? .198f : .303f;
                    Command("Close Career Encounter Comparison", details, Localize("返回遭遇", "Back to encounter"),
                        new Vector2(left, .064f), new Vector2(left + .184f, .114f), () => TryCloseDetails());
                    Command("Start Career Encounter", details, enter, new Vector2(left + .21f, .064f),
                        new Vector2(left + .394f, .114f), start);
                    if (withdraw)
                        Command("Withdraw Career Encounter", details, Localize("撤退并返回比赛", "Retreat to match"),
                            new Vector2(.618f, .064f), new Vector2(.802f, .114f), retreat);
                }
                if (slot >= 0)
                    select[side](slot);
                root.SetActive(false);
                details.gameObject.SetActive(true);
            }

            RectTransform Copy(string path)
            {
                var copy = (RectTransform)Object.Instantiate(root.transform.Find(path), details, false);
                copy.name = path;
                return copy;
            }

            void AddSide(int side, IReadOnlyList<LegacyCareerChessParticipant> members, string teamName)
            {
                var lineup = Copy(side == 0 ? "Blue" : "Red");
                lineup.anchoredPosition = new Vector2(lineup.anchoredPosition.x, 163);
                var marks = new Image[members.Count];
                void BindCard(int index)
                {
                    // Reuse the exact portrait, mastery, level and HP from the pending encounter.
                    var card = lineup.Find($"Participant {side + 1}-{members[index].Position + 1}").GetComponent<Button>();
                    card.name = $"Compare Encounter Card {side}-{index}";
                    foreach (var graphic in card.GetComponentsInChildren<Graphic>(true))
                        graphic.raycastTarget = false;
                    card.targetGraphic = card.GetComponent<Image>();
                    card.image.raycastTarget = true;
                    card.onClick = new Button.ButtonClickedEvent();
                    card.onClick.AddListener(() => { LegacyTitleSettingsView.PlayClick(); Choose(index); });
                    var mark = marks[index] = card.transform.Find("selected").GetComponent<Image>();
                    mark.transform.SetAsLastSibling();
                    mark.sprite = Art("kuang_xuanze1");
                    mark.type = Image.Type.Sliced;
                    mark.color = new Color32(255, 204, 107, 255);
                }
                float left = side == 0 ? .01f : .54f;
                var ribbon = Rect($"Encounter Banner {side}", details, new Vector2(left + .11f, .793f),
                    new Vector2(left + .34f, .844f)).gameObject.AddComponent<Image>();
                ribbon.sprite = Art(side == 0 ? "kuang_blue" : "kuang_red");
                ribbon.raycastTarget = false;
                var team = Label($"Encounter Team {side}", ribbon.transform, font, "", 25,
                    new Vector2(.08f, .05f), new Vector2(.92f, .95f));
                var panel = Rect($"Encounter Side {side}", details, new Vector2(left, .134f), new Vector2(left + .45f, .511f));
                var frameLine = panel.gameObject.AddComponent<Image>();
                frameLine.sprite = Art("kuang_fangjiao3");
                frameLine.type = Image.Type.Sliced;
                frameLine.raycastTarget = false;
                frameLine.color = new Color(1, 1, 1, .35f);
                int current = 0;
                var identity = Label($"Encounter Member {side}", panel, font, "", 24,
                    new Vector2(.134f, .81f), new Vector2(.72f, .99f), TextAnchor.MiddleLeft);
                identity.color = new Color32(255, 219, 135, 255);
                Command($"Inspect Encounter Hero {side}", panel, Localize("英雄资料", "Hero details"),
                    new Vector2(.74f, .831f), new Vector2(.97f, .969f), () => ShowHero(side, current, true));
                var icon = Icon("Hero", .90f);
                var face = Icon("Player", .68f);
                var attackIcon = Icon("Attack Icon", .411f);
                var talentIcon = Icon("Talent Icon", .14f);
                var stats = Row("Stats", .555f, .8f);
                var basic = Row("Attack", .275f, .555f);
                var talent = Row("Talent", .005f, .275f);
                for (int i = 0; i < members.Count; i++)
                    BindCard(i);
                if (members.Count > 1)
                {
                    Arrow(-1, left + .005f);
                    Arrow(1, left + .35f);
                }
                select[side] = Choose;
                Choose(0);

                void Arrow(int step, float x)
                {
                    bool next = step > 0;
                    string prefix = next ? "Next" : "Previous";
                    var arrow = Command($"{prefix} Encounter Member {side}", details,
                        Localize(next ? "下一位" : "上一位", prefix), new Vector2(x, .794f), new Vector2(x + .095f, .843f),
                        () => Choose((current + members.Count + step) % members.Count));
                    var label = arrow.GetComponentInChildren<Text>().rectTransform;
                    label.anchorMin = new Vector2(next ? .03f : .25f, .05f);
                    label.anchorMax = new Vector2(next ? .75f : .97f, .95f);
                    float center = next ? .84f : .16f;
                    var glyph = Rect("Arrow", arrow.transform, new Vector2(center - .09f, .16f),
                        new Vector2(center + .09f, .84f)).gameObject.AddComponent<Image>();
                    glyph.sprite = Art("icon_next");
                    glyph.preserveAspect = true;
                    glyph.raycastTarget = false;
                    glyph.transform.localRotation = Quaternion.Euler(0, 0, step * 90);
                }

                Image Icon(string name, float y)
                {
                    var image = Rect(name, panel, new Vector2(.023f, y - .083f),
                        new Vector2(.106f, y + .083f)).gameObject.AddComponent<Image>();
                    image.preserveAspect = true;
                    image.raycastTarget = false;
                    return image;
                }

                Text Row(string key, float bottom, float top)
                {
                    var divider = Rect("Divider", panel, new Vector2(.018f, top - .002f),
                        new Vector2(.982f, top + .002f)).gameObject.AddComponent<Image>();
                    divider.sprite = Art("kuang_line");
                    divider.raycastTarget = false;
                    divider.color = new Color(1, 1, 1, .25f);
                    return Label($"Encounter {key} {side}", panel, font, "", 22, new Vector2(.134f, bottom + .008f),
                        new Vector2(.98f, top - .008f), TextAnchor.MiddleLeft);
                }

                void BindIcon(Image image, string path)
                {
                    image.sprite = string.IsNullOrEmpty(path) ? null : Resources.Load<Sprite>(path);
                    image.enabled = image.sprite != null;
                }

                void Choose(int index)
                {
                    current = index;
                    for (int i = 0; i < marks.Length; i++)
                        marks[i].gameObject.SetActive(i == index);
                    var actor = members[index];
                    var hero = heroes[actor.HeroId];
                    var state = frame.Players[side * 5 + actor.Position];
                    string nickname = PlayerName(actor);
                    string control = actor.IsManual ? Localize("手动", "Manual") : Localize("自动", "Auto");
                    team.text = $"{teamName}   {index + 1}/{members.Count}";
                    BindIcon(icon, hero.portrait);
                    BindIcon(face, career.PracticeMember(actor.MemberId).portrait);
                    BindIcon(attackIcon, LegacyPlayerCareer.ResearchRules.attacks
                        .First(entry => entry.id == actor.Combat.AttackSkillId).icon);
                    BindIcon(talentIcon, actor.TalentId == 0 ? null : LegacyPlayerCareerDraftRules.QualifierTalent(actor.TalentId)?.icon);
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
            Object.Destroy(layer.gameObject);
        }
    }
}
