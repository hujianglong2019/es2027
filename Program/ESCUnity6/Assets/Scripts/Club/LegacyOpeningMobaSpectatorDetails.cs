using System;
using System.Collections.Generic;
using System.Linq;
using ESportsClub.Simulation;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Frame = ESportsClub.Simulation.LegacyMobaLiveFrame;
using Timeline = ESportsClub.Simulation.LegacyMobaSpectatorTimeline;
using Starter = ESportsClub.Club.LegacyOpeningMobaMatchInput.Starter;

namespace ESportsClub.Club
{
    internal sealed class LegacyOpeningMobaSpectatorDetails
    {
        private static readonly Color32[] SideColors = { new(41, 192, 207, 255), new(203, 48, 69, 255) };
        private static readonly Color32[] SufferColors = { new(44, 113, 121, 255), new(124, 45, 56, 255) };
        private static readonly string[] Positions = { "上路", "打野", "中路", "下路", "辅助" };
        private static readonly string[] RoleKeys = { "Fighters", "Master", "Assassin", "Tank", "Shooter", "Support" };
        private static readonly string[] RoleNames = { "战士", "法师", "刺客", "坦克", "射手", "辅助" };
        private static readonly string[] AbilityNames = { "对线", "团战", "补刀", "意识", "判断" };
        private readonly Starter[] starters;
        private readonly Sprite[] portraits;
        private readonly int perSide;
        private readonly LegacyOpeningLeague league;
        private readonly LegacyOpeningLeague.LeagueTeam[] matchTeams;
        private readonly Transform parent;
        private readonly Font font;
        private readonly string[][] scoutedValues;
        private readonly bool[] fullyKnown;
        private readonly RectTransform attributes, player, hero;
        private readonly RectTransform[] attackParts, healthParts;
        private readonly Text[] values;
        private readonly Text heroLevel, attackValue, healthValue;
        private readonly Text[] heroRoles;
        private readonly LegacyOpeningMobaPlot radar;
        private readonly Image heroPortrait;
        private RectTransform overlay;
        private Frame current;
        private int selected;
        private Action refreshStatistics;
        private readonly LegacyOpeningMobaDraftBoard copy;

        internal LegacyOpeningMobaSpectatorDetails(Transform parent, Font font, LegacyOpeningLeague league,
            LegacyOpeningMobaMatchInput input)
        {
            this.parent = parent;
            this.font = font;
            this.league = league;
            copy = Resources.Load<LegacyOpeningMobaDraftBoard>("UI/Club/moba_active_draft");
            starters = input.Player.Starters.Concat(input.Opponent.Starters).ToArray();
            perSide = input.Player.Starters.Count;
            scoutedValues = new string[starters.Length][];
            fullyKnown = new bool[starters.Length];
            for (int i = 0; i < starters.Length; i++)
                SetKnowledge(i, input.Fixture.Date);
            matchTeams = new[] { league.GetMatchTeam(input.Fixture.Team1Id), league.GetMatchTeam(input.Fixture.Team2Id) };
            portraits = starters.Select(starter => LegacyRosterPortraits.ResolveHero(
                league.DevelopmentRules.GetChampion(starter.HeroId).Image)).ToArray();
            attributes = Load("spectator_details");
            attributes.name = "Spectator Ability";
            if (parent is RectTransform owner && owner.rect.width > 0)
            {
                float scale = owner.rect.width / 1920f;
                attributes.localScale = Vector3.one * scale;
                attributes.anchoredPosition *= scale;
            }
            player = At(attributes, "attribute");
            hero = At(attributes, "HeroAbility/Image");
            At(attributes, "PlayerAbility").gameObject.SetActive(false);
            At(attributes, "ToggleGroup/player").GetComponent<Toggle>().onValueChanged.AddListener(value =>
            {
                if (value)
                    ShowHero(false);
            });
            At(attributes, "ToggleGroup/hero").GetComponent<Toggle>().onValueChanged.AddListener(value =>
            {
                if (value)
                    ShowHero(true);
            });
            var playerAbility = At(player, "ability");
            values = new Text[AbilityNames.Length];
            for (int i = 0; i < values.Length; i++)
            {
                var line = At(playerAbility, $"txt_abilityName{i + 1}");
                line.GetComponent<Text>().text = AbilityNames[i];
                values[i] = GetText(line, $"txt_ability{i + 1}");
            }
            radar = At(playerAbility, "abilityValue").gameObject.AddComponent<LegacyOpeningMobaPlot>();
            radar.raycastTarget = false;
            heroPortrait = PortraitImage(At(hero, "HeroIcon"));
            heroLevel = GetText(hero, "level");
            attackValue = GetText(hero, "Attack/value");
            healthValue = GetText(hero, "Defence/value");
            attackParts = Parts(hero, "Attack");
            healthParts = Parts(hero, "Defence");
            heroRoles = new[] { GetText(hero, "Type1"), GetText(hero, "Type1 (1)"),
                GetText(hero, "Type1 (2)"), GetText(hero, "Type1 (3)") };
            ShowHero(false);
        }

        internal bool OverlayOpen => overlay != null;

        internal void Update(Frame frame)
        {
            current = frame;
            RefreshAttributes();
            refreshStatistics?.Invoke();
        }

        internal void SelectPlayer(int side, int slot)
        {
            if (side < 0 || side > 1 || slot < 0 || slot >= perSide)
                return;
            selected = side * perSide + slot;
            RefreshAttributes();
        }

        private void ShowHero(bool visible)
        {
            player.gameObject.SetActive(!visible);
            hero.gameObject.SetActive(visible);
            RefreshAttributes();
        }

        internal void CloseOverlay()
        {
            refreshStatistics = null;
            if (overlay == null)
                return;
            overlay.gameObject.SetActive(false);
            if (Application.isPlaying)
                UnityEngine.Object.Destroy(overlay.gameObject);
            else
                UnityEngine.Object.DestroyImmediate(overlay.gameObject);
            overlay = null;
        }

        internal void ShowStatistics()
        {
            if (current == null)
                return;
            OpenOverlay("spectator_statistics", "Spectator Statistics");
            var rows = new StatRow[starters.Length];
            for (int side = 0; side < 2; side++)
            {
                var group = At(overlay, side == 0 ? "Blue/TeamBlue" : "Red/TeamRed");
                var sample = At(group, "0");
                for (int slot = 0; slot < perSide; slot++)
                {
                    int index = side * perSide + slot;
                    var row = slot == 0 ? sample : UnityEngine.Object.Instantiate(sample, group, false);
                    row.gameObject.SetActive(true);
                    row.name = slot.ToString();
                    SetPortrait(At(row, "Data/HeroIcon"), index);
                    BindHead(At(row, "Data/Head"), index);
                    GetText(row, "Data/Position").text = Positions[slot];
                    rows[index] = new StatRow(At(row, "Data/Slider"), side);
                }
            }
            var toggles = At(overlay, "Touggle").GetComponentsInChildren<Toggle>(true);
            var axis = At(overlay, "Line").GetComponentsInChildren<Text>(true)
                .Where(label => int.TryParse(label.text, out _)).OrderBy(label =>
                    ((RectTransform)label.transform).position.x).ToArray();
            void Draw()
            {
                float max = Math.Max(1140, current.Players.Max(entry => Math.Max(entry.DamageDealt, entry.DamageTaken)));
                for (int i = 0; i < rows.Length; i++)
                    rows[i].Show(current.Players[i], toggles[0].isOn, toggles[1].isOn, max);
                for (int i = 0; i < axis.Length; i++)
                    axis[i].text = Mathf.RoundToInt(max * (i + 1) / axis.Length).ToString();
            }
            foreach (var toggle in toggles)
                toggle.onValueChanged.AddListener(_ => Draw());
            refreshStatistics = Draw;
            Draw();
        }

        internal void ShowEconomy()
        {
            if (current == null)
                return;
            OpenOverlay("spectator_economy", "Spectator Economy");
            var rows = At(overlay, "MobaPlayers");
            var sorted = Enumerable.Range(0, starters.Length).OrderByDescending(index => current.Players[index].Gold)
                .ThenBy(index => index % perSide).ThenBy(index => index / perSide).ToArray();
            float max = Math.Max(10000, current.Players.Max(entry => entry.Gold));
            for (int i = 0; i < sorted.Length; i++)
            {
                int index = sorted[i];
                var row = rows.GetChild(i);
                SetPortrait(At(row, "HeroIcon"), index);
                GetText(row, "Position").text = PositionName(starters[index].MainPosition, index % perSide);
                var bar = At(row, "Slider");
                var size = bar.sizeDelta;
                size.x = current.Players[index].Gold * 295f / max;
                bar.sizeDelta = size;
                bar.GetComponent<Image>().color = SideColors[index / perSide];
                GetText(bar, "Position").text = ((int)current.Players[index].Gold).ToString();
            }

            var content = At(overlay, "Scroll View/Viewport/Content");
            var width = content.sizeDelta;
            width.x = 4.5f * (current.GameSeconds / 60) + 17f;
            content.sizeDelta = width;
            var blue = At(content, "Blue");
            var red = At(content, "Red");
            var bluePoint = At(blue, "bigPoint");
            var redPoint = At(red, "bigPoint");
            var greenPoint = At(blue, "greenPoint");
            var plot = At(blue, "DrawPanels").gameObject.AddComponent<LegacyOpeningMobaPlot>();
            plot.raycastTarget = false;
            bluePoint.gameObject.SetActive(false);
            redPoint.gameObject.SetActive(false);
            greenPoint.gameObject.SetActive(false);

            var blueEvents = At(content, "BlueEvent/bg");
            var redEvents = At(content, "RedEvent/bg");
            foreach (var track in new[] { blueEvents, redEvents })
                foreach (string icon in new[] { "smallPoint", "bigPoint", "tower" })
                    At(track, icon).gameObject.SetActive(false);

            if (current.Economy is not { } economy)
                return;
            var points = new List<Vector2>();
            var tooltip = CreateTooltip(overlay);
            foreach (var sample in economy.Points)
            {
                var position = new Vector2(sample.Minute * 29.3f, GoldHeight(sample.GoldGap));
                points.Add(position);
                var template = sample.GoldGap == 0 ? greenPoint : sample.GoldGap > 0 ? bluePoint : redPoint;
                var marker = Duplicate(template, (RectTransform)template.parent, position, $"Gap {sample.Minute}");
                string owner = sample.GoldGap >= 0 ? "蓝方" : "红方";
                string summary = sample.GoldGap == 0 ? "双方经济持平" : $"{owner}领先 {Math.Abs(sample.GoldGap):N0}";
                AttachHover(marker, tooltip, $"{sample.Minute}:00  {summary}");
            }
            plot.SetCurve(points);
            foreach (var group in economy.Events.GroupBy(entry => (entry.Side, entry.Minute, entry.Kind)))
            {
                var track = group.Key.Side == 0 ? blueEvents : redEvents;
                bool bigKill = group.GroupBy(entry => entry.Actor).Any(actor => actor.Count() >= 3);
                var template = At(track, group.Key.Kind == Timeline.EventKind.Tower ? "tower" : bigKill ? "bigPoint" : "smallPoint");
                var position = new Vector2(group.Key.Minute * 29.3f, 0);
                var marker = Duplicate(template, track, position, $"Event {group.Key.Side} {group.Key.Minute} {group.Key.Kind}");
                string names = string.Join("\n", group.Select(EventDescription));
                AttachHover(marker, tooltip, $"{group.Key.Minute}:00\n{names}");
            }
            var scroll = At(overlay, "Scroll View").GetComponent<ScrollRect>();
            if (scroll != null)
            {
                Canvas.ForceUpdateCanvases();
                scroll.horizontalNormalizedPosition = 1;
            }
        }

        private string EventDescription(Timeline.MatchEvent entry)
        {
            string actor = starters[entry.Side * perSide + (int)entry.Actor].Nickname;
            return entry.Victim is { } victim
                ? $"{actor} 击杀 {starters[(1 - entry.Side) * perSide + (int)victim].Nickname}"
                : $"{actor} 推毁防御塔";
        }

        private void OpenOverlay(string resource, string name)
        {
            CloseOverlay();
            overlay = Load(resource);
            overlay.name = name;
            if (parent is RectTransform owner && owner.rect.width > 0 && owner.rect.height > 0)
                overlay.localScale = new Vector3(owner.rect.width / 1920, owner.rect.height / 1080, 1);
            overlay.SetAsLastSibling();
            At(overlay, "CloseBtn").GetComponent<Button>().onClick.AddListener(CloseOverlay);
        }

        private void RefreshAttributes()
        {
            if (current == null)
                return;
            var starter = starters[selected];
            var live = current.Players[selected];
            if (player.gameObject.activeSelf)
            {
                var shape = new float[values.Length];
                for (int i = 0; i < values.Length; i++)
                {
                    if (scoutedValues[selected][i] is { } restricted)
                    {
                        values[i].text = restricted;
                        continue;
                    }
                    int morale = (int)starter.MoraleBonuses[i];
                    string arrow = morale == 0 ? "" : morale > 0 ? $"<color=#00FF00>↑{morale}</color>" :
                        $"<color=#FF0000>↓{-morale}</color>";
                    values[i].text = $"{(int)starter.BaseAbilities[i]}{arrow}";
                    shape[i] = (starter.BaseAbilities[i] + starter.MoraleBonuses[i]) / 100;
                }
                radar.SetRadar(fullyKnown[selected] ? shape : new float[shape.Length]);
            }
            if (!hero.gameObject.activeSelf)
                return;

            var profile = league.DevelopmentRules.GetChampion(starter.HeroId);
            heroPortrait.sprite = portraits[selected];
            var portraitName = heroPortrait.transform.parent.GetComponentsInChildren<Text>(true)
                .FirstOrDefault(item => item.name == "productname");
            if (portraitName != null)
                portraitName.text = copy != null ? copy.Localize(profile.NameKey) : starter.Nickname;
            heroLevel.text = $"LV{live.Level}";
            for (int i = 0; i < heroRoles.Length; i++)
            {
                bool visible = i < profile.Roles.Length;
                heroRoles[i].transform.parent.gameObject.SetActive(visible);
                if (visible)
                {
                    int role = Array.IndexOf(RoleKeys, profile.Roles[i]);
                    heroRoles[i].text = role >= 0 ? RoleNames[role] : profile.Roles[i];
                }
            }
            DrawParts(attackParts, live.Attack, current.Players.Max(item => item.Attack.Total), origin: 15);
            DrawParts(healthParts, live.HitPoints, current.Players.Max(item => item.HitPoints.Total), origin: 15);
            attackValue.text = ((int)live.Attack.Total).ToString();
            healthValue.text = ((int)live.HitPoints.Total).ToString();
        }

        private void SetKnowledge(int index, DateTime date)
        {
            var starter = starters[index];
            scoutedValues[index] = new string[starter.BaseAbilities.Count];
            bool own = index < perSide;
            if (own)
            {
                fullyKnown[index] = true;
                return;
            }

            var report = league.Scouting.GetSpectatorReport(starter.MemberId, date);
            int count = starter.BaseAbilities.Count;
            int exactCount = (int)(report.Current * count);
            fullyKnown[index] = exactCount == count;
            var exact = new HashSet<int>();
            var selection = new System.Random(starter.MemberId);
            while (exact.Count < exactCount)
                exact.Add(selection.Next() % count);

            var bounds = new System.Random(starter.MemberId);
            for (int i = 0; i < count; i++)
            {
                float basis = starter.BaseAbilities[i] * (0.9f + (float)bounds.NextDouble() * (1.1f - 0.9f));
                int offset = bounds.Next();
                if (exact.Contains(i))
                    continue;
                int min = Mathf.Max(1, (int)(basis - 25 + offset % 15));
                int max = Mathf.Min(100, (int)(basis + 5 + offset % 10));
                scoutedValues[index][i] = report.Current + report.Potential > 0 ? $"{min}–{max}" : "未知";
            }
        }

        private static RectTransform[] Parts(Transform parent, string root) => new[]
        {
            At(parent, $"{root}/base"), At(parent, $"{root}/economic"), At(parent, $"{root}/dragon")
        };

        private static void DrawParts(RectTransform[] bars, Frame.HeroValue value, float max, float origin)
        {
            float x = origin;
            float[] parts = { value.Base, value.Economy, value.Monster };
            for (int i = 0; i < bars.Length; i++)
            {
                float width = parts[i] * 350 / max;
                bars[i].sizeDelta = new Vector2(width, 28);
                bars[i].anchoredPosition = new Vector2(x, 0);
                x += width;
            }
        }

        private RectTransform Load(string asset)
        {
            var prefab = Resources.Load<GameObject>($"UI/Club/{asset}");
            if (prefab == null)
                throw new InvalidOperationException($"Missing the original spectator panel {asset}.");
            var instance = (RectTransform)UnityEngine.Object.Instantiate(prefab, parent, false).transform;
            foreach (var text in instance.GetComponentsInChildren<Text>(true))
                text.font = font;
            instance.gameObject.SetActive(true);
            return instance;
        }

        private static string PositionName(string name, int fallback) => name switch
        {
            "Top" => Positions[0], "Jungle" => Positions[1], "Mid" => Positions[2], "Adc" => Positions[3],
            "Support" => Positions[4], _ => Positions[fallback]
        };

        private void SetPortrait(Transform slot, int index)
        {
            PortraitImage(slot).sprite = portraits[index];
            var name = slot.GetComponentsInChildren<Text>(true).FirstOrDefault(item => item.name == "productname");
            if (name != null && copy != null)
                name.text = copy.Localize(league.DevelopmentRules.GetChampion(starters[index].HeroId).NameKey);
        }

        private void BindHead(Transform head, int index)
        {
            var starter = starters[index];
            var inputName = head.GetComponentsInChildren<Text>(true).FirstOrDefault(text => text.name == "name");
            if (inputName != null)
                inputName.text = starter.Nickname;
            // Statistics use the professional's original head sprite layers.
            var member = matchTeams[index / perSide].Members.FirstOrDefault(entry => entry.Id == starter.MemberId);
            if (member == null)
                return;
            var identity = member.Draft.PlayerIdentity;
            var headImage = FaceImage("head");
            var hair = FaceImage("hair");
            var bread = FaceImage("bread");
            var glass = FaceImage("glass");
            if (LegacyRosterPortraits.IsPlayerPortrait(identity.CustomFigure))
            {
                Apply(headImage, LegacyRosterPortraits.ResolvePlayer(identity.CustomFigure));
                Apply(hair, null);
                Apply(bread, null);
                Apply(glass, null);
                return;
            }

            var face = LegacyRosterPortraits.ResolveFace(identity.Figure);
            Apply(headImage, face.Head);
            Apply(hair, face.Hair);
            Apply(bread, face.Beard);
            Apply(glass, face.Glasses);
            if (glass != null)
            {
                AttachLayer("eyebrow", face.Brows, 2);
                AttachLayer("eyes", face.Eyes, 3);
            }

            Image FaceImage(string name) => head.GetComponentsInChildren<Image>(true).FirstOrDefault(item => item.name == name);
            void AttachLayer(string name, Sprite sprite, int order)
            {
                var layer = FaceImage(name) ?? UnityEngine.Object.Instantiate(glass, glass.transform.parent, false);
                layer.name = name;
                layer.transform.SetSiblingIndex(order);
                Apply(layer, sprite);
            }
            static void Apply(Image target, Sprite sprite)
            {
                if (target == null)
                    return;
                target.sprite = sprite;
                target.gameObject.SetActive(sprite != null);
            }
        }

        private static Image PortraitImage(Transform target) => target.GetComponentsInChildren<Image>(true)
            .First(item => item.name == "productIcon");

        private static Text GetText(Transform root, string path) => At(root, path).GetComponentInChildren<Text>(true);
        private static RectTransform At(Transform root, string path) => (RectTransform)(root.Find(path) ??
            throw new InvalidOperationException($"The original spectator panel is missing {root.name}/{path}."));

        private static float GoldHeight(int gold)
        {
            int[] thresholds = { 0, 1000, 3000, 5000, 10000, 20000 };
            int magnitude = Math.Min(Math.Abs(gold), 20000);
            for (int i = 1; i < thresholds.Length; i++)
                if (magnitude <= thresholds[i])
                    return Math.Sign(gold) * (i - 1 + (float)(magnitude - thresholds[i - 1]) /
                        (thresholds[i] - thresholds[i - 1])) * 72;
            return 0;
        }

        private Text CreateTooltip(RectTransform root)
        {
            var item = new GameObject("Economy Tooltip", typeof(RectTransform), typeof(Image));
            var tooltip = (RectTransform)item.transform;
            tooltip.SetParent(root, false);
            tooltip.anchorMin = tooltip.anchorMax = Vector2.zero;
            tooltip.pivot = new Vector2(0, 1);
            tooltip.sizeDelta = new Vector2(285, 130);
            var mask = tooltip.GetComponent<Image>();
            mask.color = new Color(0.12f, 0.13f, 0.17f, 0.98f);
            mask.raycastTarget = false;
            var label = LegacyOpeningScheduleView.Label("Economy Tooltip Text", tooltip, font, "", 18,
                new Vector2(0.05f, 0.06f), new Vector2(0.95f, 0.96f), TextAnchor.MiddleLeft);
            label.raycastTarget = false;
            item.SetActive(false);
            return label;
        }

        private static RectTransform Duplicate(RectTransform template, RectTransform parent, Vector2 position, string label)
        {
            var clone = UnityEngine.Object.Instantiate(template, parent, false);
            clone.name = label;
            clone.localScale = Vector3.one;
            clone.anchoredPosition = position;
            clone.gameObject.SetActive(true);
            return clone;
        }

        private static void AttachHover(RectTransform node, Text tooltip, string content)
        {
            var trigger = node.gameObject.AddComponent<EventTrigger>();
            var rect = (RectTransform)tooltip.transform.parent;
            AddTrigger(EventTriggerType.PointerEnter, data =>
            {
                var pointer = (PointerEventData)data;
                var root = (RectTransform)rect.parent;
                RectTransformUtility.ScreenPointToLocalPointInRectangle(root, pointer.position,
                    pointer.enterEventCamera, out Vector2 point);
                point -= root.rect.min;
                rect.anchoredPosition = new Vector2(Mathf.Clamp(point.x + 14, 0, root.rect.width - rect.rect.width),
                    Mathf.Clamp(point.y + 15, rect.rect.height, root.rect.height));
                tooltip.text = content;
                rect.SetAsLastSibling();
                rect.gameObject.SetActive(true);
            });
            AddTrigger(EventTriggerType.PointerExit, _ => rect.gameObject.SetActive(false));

            void AddTrigger(EventTriggerType kind, UnityAction<BaseEventData> action)
            {
                var entry = new EventTrigger.Entry { eventID = kind };
                entry.callback.AddListener(action);
                trigger.triggers.Add(entry);
            }
        }

        private sealed class StatRow
        {
            private readonly LayoutElement first, second;
            private readonly int side;

            internal StatRow(Transform group, int side)
            {
                first = group.GetChild(0).GetComponent<LayoutElement>();
                second = group.GetChild(1).GetComponent<LayoutElement>();
                this.side = side;
            }

            internal void Show(Frame.Player player, bool dealt, bool taken, float max)
            {
                int height = dealt && taken ? 15 : 30;
                ShowMetric(first, player.DamageDealt, dealt, max, height, SideColors[side]);
                ShowMetric(second, player.DamageTaken, taken, max, height, SufferColors[side]);
            }

            private static void ShowMetric(LayoutElement bar, float value, bool visible, float max, float height, Color color)
            {
                bar.gameObject.SetActive(visible);
                if (!visible)
                    return;
                bar.minWidth = value / max * 1140;
                bar.minHeight = height;
                var label = bar.GetComponentInChildren<Text>(true);
                label.text = value.ToString("0");
                label.rectTransform.anchoredPosition = new Vector2(bar.minWidth + 10, 0);
                bar.GetComponent<Image>().color = color;
            }
        }
    }
}
