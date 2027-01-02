using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using ESportsClub.Simulation;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using static ESportsClub.Club.LegacyTitleGameSettings;
using Frame = ESportsClub.Simulation.LegacyMobaLiveFrame;
using Timeline = ESportsClub.Simulation.LegacyMobaSpectatorTimeline;
using Starter = ESportsClub.Club.LegacyOpeningMobaMatchInput.Starter;
using LiveChart = ESportsClub.Club.LegacyOpeningSave.LiveChart;

namespace ESportsClub.Club
{
    internal sealed class LegacyOpeningMobaSpectatorDetails
    {
        private static readonly Color32[] SideColors = { new(41, 192, 207, 255), new(203, 48, 69, 255) };
        private static readonly Color32[] SufferColors = { new(44, 113, 121, 255), new(124, 45, 56, 255) };
        private static string[] Positions => LegacyMobaEnglish.LaneNames(ChinesePositions);
        private static readonly string[] ChinesePositions = { "上路", "打野", "中路", "下路", "辅助" };
        private static readonly string[] RoleKeys = { "Fighters", "Master", "Assassin", "Tank", "Shooter", "Support" };
        private readonly string[] RoleNames = English
            ? new[] { "Fighter", "Mage", "Assassin", "Tank", "Marksman", "Support" }
            : new[] { "战士", "法师", "刺客", "坦克", "射手", "辅助" };
        private readonly string[] AbilityNames = English
            ? new[] { "Solo Kill", "Teamfight", "Farm", "Awareness", "Judgement" }
            : new[] { "单杀", "团战", "发育", "意识", "判断" };
        private readonly Starter[] starters;
        private readonly Sprite[] portraits;
        private readonly int perSide;
        private readonly LegacyOpeningLeague league;
        private readonly Transform parent;
        private readonly Font font;
        private readonly string[][] scoutedValues;
        private readonly bool[] fullyKnown, ratingKnown;
        private readonly RectTransform attributes, player, hero;
        private readonly Toggle heroToggle, playerToggle;
        internal event Action TabChanged;
        internal bool HeroTab
        {
            get => hero.gameObject.activeSelf;
            set => (value ? heroToggle : playerToggle).isOn = true;
        }
        private readonly RectTransform[] attackParts, healthParts;
        private readonly Text[] values;
        private readonly LegacyOpeningTrainingHint[] abilityHints;
        private readonly Text heroLevel, attackValue, healthValue;
        private readonly Text[] heroRoles;
        private readonly LegacyOpeningMobaPlot radar;
        private readonly Image heroPortrait;
        private RectTransform overlay;
        private Frame current;
        private int selected;
        private Action refreshStatistics;
        private LegacyOpeningSave.SpectatorCharts charts;
        private ScrollRect goldScroll;
        internal event Action ChartEdited;
        internal event Action<int, int> InspectStarter;
        internal event Action Closed;
        private readonly LegacyOpeningMobaDraftBoard copy;
        private readonly string[] careerHeroNames;

        // The career has no league fixture or scouting reports. Its hero IDs belong to the story catalog.
        internal LegacyOpeningMobaSpectatorDetails(Transform parent, Font font, LegacyOpeningMobaMatchInput input,
            Sprite[] careerPortraits, string[] heroNames)
        {
            this.parent = parent;
            this.font = font;
            starters = input.Player.Starters.Concat(input.Opponent.Starters).ToArray();
            perSide = input.Player.Starters.Count;
            portraits = careerPortraits;
            careerHeroNames = heroNames;
        }

        internal LegacyOpeningMobaSpectatorDetails(Transform parent, Font font, LegacyOpeningLeague league,
            LegacyOpeningMobaMatchInput input)
            : this(parent, font, league, input, null) { }

        internal LegacyOpeningMobaSpectatorDetails(Transform parent, Font font, LegacyOpeningLeague league,
            LegacyOpeningMobaMatchInput input, Frame final)
        {
            this.parent = parent;
            this.font = font;
            this.league = league;
            copy = Resources.Load<LegacyOpeningMobaDraftBoard>("UI/Club/moba_active_draft");
            starters = input.Player.Starters.Concat(input.Opponent.Starters).ToArray();
            perSide = input.Player.Starters.Count;
            portraits = starters.Select(starter => LegacyRosterPortraits.ResolveHero(
                league.DevelopmentRules.GetChampion(starter.HeroId).Image)).ToArray();
            // A historical scorecard must not look up today's scouting data or create a live HUD.
            if (final != null)
            {
                current = final;
                return;
            }
            scoutedValues = new string[starters.Length][];
            fullyKnown = new bool[starters.Length];
            ratingKnown = new bool[starters.Length];
            for (int i = 0; i < starters.Length; i++)
                SetKnowledge(i, input.Fixture.Date);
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
            playerToggle = At(attributes, "ToggleGroup/player").GetComponent<Toggle>();
            heroToggle = At(attributes, "ToggleGroup/hero").GetComponent<Toggle>();
            Caption(attributes, "ToggleGroup/player/Label", Localize("选手属性", "Player stats"));
            Caption(attributes, "ToggleGroup/hero/Label", Localize("英雄属性", "Hero stats"));
            Caption(hero, "Attack", Localize("攻击力", "Attack"));
            Caption(hero, "Defence", Localize("最大生命值", "Max HP"));
            Caption(hero, "Economic/text", Localize("经济", "Gold"));
            Caption(hero, "Dragon/text", Localize("野怪增益", "Monster buffs"));
            playerToggle.SetIsOnWithoutNotify(true);
            playerToggle.onValueChanged.AddListener(value =>
            {
                if (value)
                    ShowHero(false);
            });
            heroToggle.onValueChanged.AddListener(value =>
            {
                if (value)
                    ShowHero(true);
            });
            var playerAbility = At(player, "ability");
            var abilityHint = LegacyOpeningTrainingHint.Create(parent, font, "Spectator Ability Hint");
            values = new Text[AbilityNames.Length];
            abilityHints = new LegacyOpeningTrainingHint[AbilityNames.Length];
            for (int i = 0; i < values.Length; i++)
            {
                var title = Caption(playerAbility, $"txt_abilityName{i + 1}", AbilityNames[i]);
                title.raycastTarget = true;
                abilityHints[i] = title.gameObject.AddComponent<LegacyOpeningTrainingHint>();
                abilityHints[i].Bind(abilityHint, false, i);
                values[i] = GetText(title.transform, $"txt_ability{i + 1}");
                values[i].raycastTarget = false;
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
            LegacyOpeningMobaHeroDetail.BindRoleHints(heroRoles,
                LegacyOpeningTrainingHint.Create(parent, font, "Spectator Role Hint"),
                () => league.DevelopmentRules.GetChampion(starters[selected].HeroId));
            ShowHero(false);
        }

        internal bool OverlayOpen => overlay != null;
        internal LiveChart OpenChart => charts.open;

        internal LegacyOpeningSave.SpectatorCharts CaptureCharts()
        {
            if (goldScroll != null && goldScroll.content.rect.width > goldScroll.viewport.rect.width)
                charts.goldFromRightPermille = Mathf.RoundToInt(1000 * (1 - Mathf.Clamp01(goldScroll.horizontalNormalizedPosition)));
            return charts;
        }

        internal void RestoreCharts(LegacyOpeningSave.SpectatorCharts saved)
        {
            charts = saved;
            if (saved.open == LiveChart.Statistics)
                ShowStatistics();
            else if (saved.open == LiveChart.Economy)
                ShowEconomy();
        }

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

        internal void EnableAbilityHints(bool enabled)
        {
            if (abilityHints == null)
                return;
            foreach (var hint in abilityHints)
                hint.enabled = enabled;
        }

        private static Text Caption(Transform root, string path, string caption)
        {
            var label = At(root, path).GetComponent<Text>();
            label.resizeTextMaxSize = label.fontSize;
            label.resizeTextMinSize = Math.Min(12, label.fontSize);
            label.resizeTextForBestFit = true;
            label.text = caption;
            return label;
        }

        private void ShowHero(bool visible)
        {
            bool changed = HeroTab != visible;
            player.gameObject.SetActive(!visible);
            hero.gameObject.SetActive(visible);
            RefreshAttributes();
            if (changed)
                TabChanged?.Invoke();
        }

        internal void CloseOverlay()
        {
            refreshStatistics = null;
            if (overlay == null)
                return;
            CaptureCharts();
            goldScroll = null;
            charts.open = LiveChart.None;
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
            charts.open = LiveChart.Statistics;
            var rows = new StatRow[starters.Length];
            for (int side = 0; side < 2; side++)
            {
                var group = At(overlay, side == 0 ? "Blue/TeamBlue" : "Red/TeamRed");
                var sample = At(group, "0");
                // Head/name is hidden in UIStatisticsMoba. Use the space left of the hero icon.
                var field = At(sample, "Data/Position");
                field.anchoredPosition += new Vector2(-36, 0);
                field.sizeDelta = new Vector2(180, 58);
                for (int slot = 0; slot < perSide; slot++)
                {
                    int index = side * perSide + slot;
                    var row = slot == 0 ? sample : UnityEngine.Object.Instantiate(sample, group, false);
                    row.gameObject.SetActive(true);
                    row.name = slot.ToString();
                    SetPortrait(At(row, "Data/HeroIcon"), index);
                    BindHead(At(row, "Data/Head"), index);
                    var position = GetText(row, "Data/Position");
                    position.alignment = TextAnchor.MiddleRight;
                    ShowStarter(position, starters[index], Positions[slot], "\n");
                    rows[index] = new StatRow(At(row, "Data/Slider"), side);
                }
            }
            Caption(overlay, "Touggle/1/Label", Localize("对英雄造成的伤害", "Damage to heroes"));
            Caption(overlay, "Touggle/2/Label", Localize("承受的英雄伤害", "Damage from heroes"));
            var dealt = At(overlay, "Touggle/1").GetComponent<Toggle>();
            var taken = At(overlay, "Touggle/2").GetComponent<Toggle>();
            dealt.SetIsOnWithoutNotify(!charts.hideDealt);
            taken.SetIsOnWithoutNotify(!charts.hideTaken);
            var axis = At(overlay, "Line").GetComponentsInChildren<Text>(true)
                .Where(label => int.TryParse(label.text, out _)).OrderBy(label =>
                    ((RectTransform)label.transform).position.x).ToArray();
            void Draw()
            {
                float max = Math.Max(1140, current.Players.Max(entry => Math.Max(entry.DamageDealt, entry.DamageTaken)));
                for (int i = 0; i < rows.Length; i++)
                    rows[i].Show(current.Players[i], dealt.isOn, taken.isOn, max);
                for (int i = 0; i < axis.Length; i++)
                    axis[i].text = Mathf.RoundToInt(max * (i + 1) / axis.Length).ToString();
            }
            void Filter(bool _)
            {
                charts.hideDealt = !dealt.isOn;
                charts.hideTaken = !taken.isOn;
                Draw();
                ChartEdited?.Invoke();
            }
            dealt.onValueChanged.AddListener(Filter);
            taken.onValueChanged.AddListener(Filter);
            refreshStatistics = Draw;
            Draw();
            // Bind after cloning the template so a new row never inherits slot zero's action.
            for (int i = 0; i < starters.Length; i++)
            {
                var team = i < perSide ? "Blue/TeamBlue" : "Red/TeamRed";
                BindInspection(At(overlay, $"{team}/{i % perSide}/Data/HeroIcon"), i);
            }
        }

        private void BindInspection(RectTransform icon, int index)
        {
            if (InspectStarter == null)
                return;
            var image = PortraitImage(icon);
            image.raycastTarget = true;
            var button = image.GetComponent<Button>() ?? image.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            button.onClick.AddListener(() => Inspect(index));
        }

        private void Inspect(int index)
        {
            if (InspectStarter == null || overlay == null)
                return;
            CloseOverlay();
            InspectStarter(index / perSide, index % perSide);
            Closed?.Invoke();
        }

        internal void ShowEconomy()
        {
            if (current == null)
                return;
            OpenOverlay("spectator_economy", "Spectator Economy");
            charts.open = LiveChart.Economy;
            var rows = At(overlay, "MobaPlayers");
            var sorted = Enumerable.Range(0, starters.Length).OrderByDescending(index => current.Players[index].Gold)
                .ThenBy(index => index % perSide).ThenBy(index => index / perSide).ToArray();
            float max = Math.Max(10000, current.Players.Max(entry => entry.Gold));
            for (int i = 0; i < sorted.Length; i++)
            {
                int index = sorted[i];
                var row = rows.GetChild(i);
                SetPortrait(At(row, "HeroIcon"), index);
                BindInspection(At(row, "HeroIcon"), index);
                // UITeamEconomicPlayerItem uses the main role, even for an off-role substitution.
                string main = PositionName(starters[index].MainPosition);
                string role = main == null ? Positions[index % perSide] : Localize($"主位置 {main}", $"Main: {main}");
                ShowStarter(GetText(row, "Position"), starters[index], role, " · ");
                var bar = At(row, "Slider");
                var size = bar.sizeDelta;
                size.x = current.Players[index].Gold * 295f / max;
                bar.sizeDelta = size;
                bar.GetComponent<Image>().color = SideColors[index / perSide];
                GetText(bar, "Position").text = ((int)current.Players[index].Gold).ToString();
            }

            var content = At(overlay, "Scroll View/Viewport/Content");
            var blue = At(content, "Blue");
            // The original plot is scaled inside the scroll view. Leave room for the last marker.
            const float minuteWidth = 29.3f;
            float lastPoint = blue.anchoredPosition.x + minuteWidth * (current.GameSeconds / 60) * blue.localScale.x;
            content.sizeDelta = new Vector2(lastPoint + 4f, content.sizeDelta.y);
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
            // Both event tracks share the plot's minute axis and the original vertical guide.
            var line = At(blue, "Hline");
            line.GetComponent<Image>().raycastTarget = false;
            var preview = UnityEngine.Object.Instantiate(At(blueEvents, "EventDetal/BG/Item"), tooltip.transform.parent, false);
            preview.name = "Marker Matchup";
            foreach (var layout in preview.GetComponents<LayoutGroup>())
                layout.enabled = false;
            if (preview.TryGetComponent<ContentSizeFitter>(out var fitter))
                fitter.enabled = false;
            foreach (var graphic in preview.GetComponentsInChildren<Graphic>(true))
                graphic.raycastTarget = false;
            foreach (var button in preview.GetComponentsInChildren<Button>(true))
                button.enabled = false;
            preview.anchorMin = preview.anchorMax = preview.pivot = new Vector2(.5f, 1);
            preview.anchoredPosition = new Vector2(0, -5);
            preview.sizeDelta = new Vector2(194, 72);
            var targetIcon = At(preview, "killed");
            targetIcon.anchoredPosition = new Vector2(161, -36);
            targetIcon.gameObject.SetActive(true);
            var towerSprite = At(blueEvents, "tower").GetComponent<Image>().sprite;
            void PaintMatchup(RectTransform row, Timeline.MatchEvent entry)
            {
                row.GetComponent<Image>().color = entry.Side == 0
                    ? new Color32(0, 49, 65, 204) : new Color32(178, 41, 60, 204);
                At(row, "knife").GetComponent<Image>().color = SideColors[entry.Side];
                SetPortrait(At(row, "Kill"), entry.Side * perSide + (int)entry.Actor);
                var victimIcon = PortraitImage(At(row, "killed"));
                victimIcon.sprite = entry.Victim is { } victim
                    ? portraits[(1 - entry.Side) * perSide + (int)victim] : towerSprite;
                victimIcon.preserveAspect = true;
                victimIcon.color = entry.Victim.HasValue ? Color.white : (Color)SideColors[entry.Side];
                row.gameObject.SetActive(true);
            }
            // UIEconomicMoba uses a separate, team-coloured readout on either side of the
            // gold curve. Its green (tied) points and the career chart keep their neutral hint.
            var blueLead = careerHeroNames == null ? LeadCard(blue, "BlueDetal") : null;
            var redLead = careerHeroNames == null ? LeadCard(red, "RedDetal") : null;
            foreach (var sample in economy.Points)
            {
                var position = new Vector2(sample.Minute * minuteWidth, GoldHeight(sample.GoldGap));
                points.Add(position);
                var template = sample.GoldGap == 0 ? greenPoint : sample.GoldGap > 0 ? bluePoint : redPoint;
                var marker = Duplicate(template, (RectTransform)template.parent, position, $"Gap {sample.Minute}");
                string owner = sample.GoldGap >= 0 ? Localize("蓝方", "Blue") : Localize("红方", "Red");
                string summary = sample.GoldGap == 0 ? Localize("双方经济持平", "Even gold") :
                    Localize($"{owner}领先 {Math.Abs(sample.GoldGap):N0} 经济", $"{owner} leads by {Math.Abs(sample.GoldGap):N0} gold");
                var lead = sample.GoldGap > 0 ? blueLead : sample.GoldGap < 0 ? redLead : null;
                if (lead == null)
                    AttachHover(marker, tooltip, $"{sample.Minute}:00  {summary}");
                else
                    AttachHover(marker, lead, $"{sample.Minute}:00\n{summary}", line, lead: true);
            }
            plot.SetCurve(points);
            // PointShowEventDetails and UITeamKillEventDetails.Show share one summary for all
            // markers in a minute, including overlapping kill and tower icons on either side.
            var minutes = economy.Events.GroupBy(entry => entry.Minute).ToDictionary(group => group.Key,
                group => group.OrderByDescending(entry => entry.Kind == Timeline.EventKind.Tower).ToArray());
            foreach (var group in economy.Events.GroupBy(entry => (entry.Side, entry.Minute, entry.Kind)))
            {
                var track = group.Key.Side == 0 ? blueEvents : redEvents;
                bool bigKill = group.GroupBy(entry => entry.Actor).Any(actor => actor.Count() >= 3);
                var template = At(track, group.Key.Kind == Timeline.EventKind.Tower ? "tower" : bigKill ? "bigPoint" : "smallPoint");
                // Keep the original tower offset so a kill in the same minute remains clickable.
                var position = new Vector2(group.Key.Minute * minuteWidth, template.anchoredPosition.y);
                var marker = Duplicate(template, track, position, $"Event {group.Key.Side} {group.Key.Minute} {group.Key.Kind}");
                var first = group.First();
                int actor = first.Side * perSide + (int)first.Actor;
                var entries = minutes[group.Key.Minute];
                string summary = $"{group.Key.Minute}:00\n" + string.Join("\n", entries.Select(EventDescription));
                Action inspect = null;
                if (InspectStarter != null)
                {
                    string target = (first.Side == 0 ? Localize("蓝方", "Blue") : Localize("红方", "Red")) +
                        " · " + Positions[(int)first.Actor] + " · " + starters[actor].Nickname;
                    summary += "\n" + Localize($"左键查看{target}", $"Left-click to inspect {target}");
                    inspect = () => Inspect(actor);
                }
                summary += "\n" + Localize("右键查看这一分钟的全部事件", "Right-click to view all events this minute");
                AttachHover(marker, tooltip, summary, line, inspect, () => PaintMatchup(preview, first),
                    () => ShowMinuteEvents(At(track, "EventDetal/BG"), preview, entries, PaintMatchup));
            }
            goldScroll = At(overlay, "Scroll View").GetComponent<ScrollRect>();
            Canvas.ForceUpdateCanvases();
            if (goldScroll.content.rect.width <= goldScroll.viewport.rect.width)
                return;
            goldScroll.horizontalNormalizedPosition = 1f - charts.goldFromRightPermille / 1000f;
            if (ChartEdited == null)
                return;

            // Layout and inertia also fire onValueChanged. Coalesce movement until scrolling settles.
            int last = CaptureCharts().goldFromRightPermille;
            double due = 0;
            IEnumerator SaveScroll()
            {
                while (Time.unscaledTimeAsDouble < due)
                    yield return null;
                due = 0;
                ChartEdited?.Invoke();
            }
            goldScroll.onValueChanged.AddListener(_ =>
            {
                int position = CaptureCharts().goldFromRightPermille;
                if (position == last)
                    return;
                last = position;
                bool scheduled = due != 0;
                due = Time.unscaledTimeAsDouble + 0.35;
                if (!scheduled)
                    goldScroll.StartCoroutine(SaveScroll());
            });
        }

        private void ShowMinuteEvents(RectTransform background, RectTransform preview, Timeline.MatchEvent[] entries,
            Action<RectTransform, Timeline.MatchEvent> paint)
        {
            // This list belongs to the paused chart. Only inspecting a player changes the saved view.
            if (overlay == null || overlay.Find("Minute Events") != null)
                return;
            var layer = LegacyOpeningScheduleView.Rect("Minute Events", overlay, Vector2.zero, Vector2.one);
            layer.gameObject.AddComponent<Image>().color = new Color(0, 0, 0, .45f);
            var panel = UnityEngine.Object.Instantiate(background, layer, false);
            panel.name = "Event List";
            foreach (var layout in panel.GetComponents<LayoutGroup>())
                layout.enabled = false;
            if (panel.TryGetComponent<ContentSizeFitter>(out var fitter))
                fitter.enabled = false;
            panel.anchorMin = panel.anchorMax = panel.pivot = new Vector2(.5f, .5f);
            panel.anchoredPosition = Vector2.zero;
            const int pitch = 78;
            int visible = Math.Min(entries.Length, 7);
            panel.sizeDelta = new Vector2(820, 84 + pitch * visible);
            string hint = InspectStarter == null ? Localize("本分钟事件", "Events this minute")
                : Localize("点击英雄头像查看选手", "Click a hero portrait to inspect the player");
            if (visible < entries.Length)
                hint += Localize(" · 滚动查看更多", " · Scroll for more");
            var heading = LegacyOpeningScheduleView.Label("Minute", panel, font, $"{entries[0].Minute}:00   {hint}",
                23, Vector2.up, Vector2.one, TextAnchor.MiddleLeft).rectTransform;
            heading.offsetMin = new Vector2(20, -66);
            heading.offsetMax = new Vector2(-176, -6);
            var back = UnityEngine.Object.Instantiate(At(overlay, "CloseBtn"), panel, false);
            back.name = "Back to Economy";
            back.anchorMin = back.anchorMax = Vector2.one;
            back.anchoredPosition = new Vector2(-90, -36);
            back.sizeDelta = new Vector2(146, 44);
            Caption(back, "Text", Localize("返回经济图", "Back to chart"));
            var button = back.GetComponent<Button>();
            button.onClick = new Button.ButtonClickedEvent();
            button.onClick.AddListener(() =>
            {
                layer.gameObject.SetActive(false);
                layer.name = "Closing Minute Events";
                if (Application.isPlaying)
                    UnityEngine.Object.Destroy(layer.gameObject);
                else
                    UnityEngine.Object.DestroyImmediate(layer.gameObject);
                At(overlay, "CloseBtn").GetComponent<Button>().Select();
            });
            button.Select();

            var viewport = LegacyOpeningScheduleView.Rect("Viewport", panel, Vector2.zero, Vector2.one);
            viewport.offsetMin = new Vector2(12, 12);
            viewport.offsetMax = new Vector2(-12, -72);
            viewport.gameObject.AddComponent<Image>().color = Color.clear;
            viewport.gameObject.AddComponent<RectMask2D>();
            var rows = LegacyOpeningScheduleView.Rect("Events", viewport, Vector2.up, Vector2.one);
            rows.pivot = Vector2.up;
            rows.sizeDelta = new Vector2(0, entries.Length * pitch);
            var scroll = viewport.gameObject.AddComponent<ScrollRect>();
            scroll.viewport = viewport;
            scroll.content = rows;
            scroll.horizontal = false;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = pitch;
            for (int i = 0; i < entries.Length; i++)
            {
                var entry = entries[i];
                var row = UnityEngine.Object.Instantiate(preview, rows, false);
                row.name = $"Event {i}";
                row.anchorMin = Vector2.up;
                row.anchorMax = Vector2.one;
                row.sizeDelta = new Vector2(0, 72);
                row.anchoredPosition = new Vector2(0, -i * pitch);
                paint(row, entry);
                LegacyOpeningScheduleView.Label("Description", row, font, EventDescription(entry), 22,
                    new Vector2(.26f, 0), new Vector2(.98f, 1), TextAnchor.MiddleLeft);
                BindInspection(At(row, "Kill"), entry.Side * perSide + (int)entry.Actor);
                if (entry.Victim is { } victim)
                    BindInspection(At(row, "killed"), (1 - entry.Side) * perSide + (int)victim);
            }
        }

        private string EventDescription(Timeline.MatchEvent entry)
        {
            string actor = starters[entry.Side * perSide + (int)entry.Actor].Nickname;
            string side = entry.Side == 0 ? Localize("蓝方", "Blue") : Localize("红方", "Red");
            return side + " · " + (entry.Victim is { } victim
                ? $"{actor}{Localize(" 击杀 ", " defeated ")}{starters[(1 - entry.Side) * perSide + (int)victim].Nickname}"
                : $"{LegacyOpeningMobaSpectatorView.TowerName(entry.Tower.Value)} · " +
                    Localize($"最后攻击的选手 {actor}", $"Last attacking player {actor}"));
        }

        private void OpenOverlay(string resource, string name)
        {
            CloseOverlay();
            overlay = Load(resource);
            overlay.name = name;
            if (parent is RectTransform owner && owner.rect.width > 0 && owner.rect.height > 0)
                overlay.localScale = new Vector3(owner.rect.width / 1920, owner.rect.height / 1080, 1);
            overlay.SetAsLastSibling();
            if (careerHeroNames != null)
                LegacyOpeningModalBackdrop.Show(overlay, .8f);
            Caption(overlay, "CloseBtn/Text", Localize("关闭", "Close"));
            var close = At(overlay, "CloseBtn").GetComponent<Button>();
            close.onClick.AddListener(() =>
            {
                CloseOverlay();
                Closed?.Invoke();
            });
            close.Select();
        }

        private void ShowAbilities(int slot, Text[] labels, LegacyOpeningMobaPlot plot)
        {
            var starter = starters[slot];
            var shape = new float[labels.Length];
            for (int i = 0; i < labels.Length; i++)
            {
                if (scoutedValues[slot][i] is { } restricted)
                {
                    labels[i].text = restricted;
                    continue;
                }
                int morale = (int)starter.MoraleBonuses[i];
                string arrow = morale == 0 ? "" : morale > 0 ? $"<color=#00FF00>↑{morale}</color>" :
                    $"<color=#FF0000>↓{-morale}</color>";
                labels[i].text = $"{(int)starter.BaseAbilities[i]}{arrow}";
                shape[i] = (starter.BaseAbilities[i] + starter.MoraleBonuses[i]) / 100;
            }
            plot.SetRadar(fullyKnown[slot] ? shape : new float[shape.Length]);
        }

        private string RoleName(string key)
        {
            int role = Array.IndexOf(RoleKeys, key);
            return role >= 0 ? RoleNames[role] : key;
        }

        private void RefreshAttributes()
        {
            if (current == null || attributes == null)
                return;
            var starter = starters[selected];
            var live = current.Players[selected];
            if (player.gameObject.activeSelf)
                ShowAbilities(selected, values, radar);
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
                    heroRoles[i].text = RoleName(profile.Roles[i]);
            }
            DrawParts(attackParts, live.Attack, current.Players.Max(item => item.Attack.Total), origin: 15);
            DrawParts(healthParts, live.HitPoints, current.Players.Max(item => item.HitPoints.Total), origin: 15);
            attackValue.text = ((int)live.Attack.Total).ToString();
            healthValue.text = ((int)live.HitPoints.Total).ToString();
        }

        // UIMobaSimBattle.Detail shares the live HUD's lineup and scouting visibility, never its selection.
        internal sealed class BattleCard
        {
            private readonly LegacyOpeningMobaSpectatorDetails hud;
            private readonly RectTransform root;
            private readonly Text[] attributes;
            private readonly LegacyOpeningMobaPlot plot;
            private readonly float offset;
            private readonly LegacyRosterStars overall;
            private readonly Text unknown;

            internal BattleCard(LegacyOpeningMobaSpectatorDetails hud, Transform parent, float offset)
            {
                this.hud = hud;
                this.offset = offset;
                root = UnityEngine.Object.Instantiate(Resources.Load<RectTransform>("UI/Club/moba_battle_detail"), parent, false);
                root.name = "Detail";
                Hide();
                foreach (var text in root.GetComponentsInChildren<Text>(true))
                {
                    text.font = hud.font;
                    text.supportRichText = false;
                    text.alignment = TextAnchor.MiddleCenter;
                    text.resizeTextMaxSize = text.fontSize;
                    text.resizeTextMinSize = 13;
                    text.resizeTextForBestFit = true;
                }
                var ability = At(root, "Player/attribute/ability");
                ability.localScale = new Vector3(.82f, .82f, 1);
                ability.anchoredPosition = new Vector2(-12, 18);
                attributes = new Text[hud.AbilityNames.Length];
                for (int i = 0; i < attributes.Length; i++)
                {
                    var line = At(ability, $"txt_abilityName{i + 1}");
                    line.GetComponent<Text>().text = hud.AbilityNames[i];
                    attributes[i] = GetText(line, $"txt_ability{i + 1}");
                    attributes[i].supportRichText = true;
                }
                plot = At(ability, "abilityValue").gameObject.AddComponent<LegacyOpeningMobaPlot>();
                plot.raycastTarget = false;
                var player = At(root, "Player");
                At(player, "Head").sizeDelta = new Vector2(69, 92);
                At(player, "Head").anchoredPosition = new Vector2(79, -51);
                // Leave the full two lines between the portrait and the rating strip.
                At(player, "name").anchoredPosition = new Vector2(79, -115);
                var nickname = At(player, "name/name").GetComponent<Text>();
                nickname.rectTransform.sizeDelta = new Vector2(144, 33);
                nickname.horizontalOverflow = HorizontalWrapMode.Wrap;
                nickname.verticalOverflow = VerticalWrapMode.Truncate;
                nickname.lineSpacing = .9f;
                nickname.resizeTextMinSize = 11;
                var strip = UnityEngine.Object.Instantiate(Resources.Load<RectTransform>("UI/Club/moba_battle_overall"), player, false);
                strip.name = "overall";
                strip.anchorMin = strip.anchorMax = Vector2.up;
                strip.anchoredPosition = new Vector2(79, -141);
                strip.localScale = new Vector3(1.25f, 1.25f, 1);
                foreach (var asset in strip.GetComponentsInChildren<Graphic>(true))
                    asset.raycastTarget = false;
                overall = LegacyRosterStars.Bind(strip);
                unknown = LegacyOpeningScheduleView.Label("Unknown", player, hud.font, Localize("未知", "Unknown"),
                    18, Vector2.up, Vector2.up, TextAnchor.MiddleCenter);
                unknown.raycastTarget = false;
                unknown.rectTransform.sizeDelta = new Vector2(144, 26);
                unknown.rectTransform.anchoredPosition = strip.anchoredPosition;
                At(root, "Player/Position").sizeDelta = new Vector2(144, 50);
                At(root, "Player/Position").anchoredPosition = new Vector2(79, -179);
                At(root, "Champion/Item/Name").sizeDelta = new Vector2(145, 40);
                At(root, "Champion/Item/Name").anchoredPosition = new Vector2(2, 14);
                At(root, "Champion/Item/Level").sizeDelta = new Vector2(93, 66);
                At(root, "Champion/Item/Level").anchoredPosition = new Vector2(184, 0);
                At(root, "Morale/Icon").anchoredPosition = new Vector2(-158, -6);
                At(root, "Morale/Icon").sizeDelta = new Vector2(42, 44);
                At(root, "Morale/Debuff/Text").anchoredPosition = new Vector2(28, -35);
                At(root, "Morale/Debuff/Text").sizeDelta = new Vector2(310, 44);
                Caption(root, "Champion/ATT1", Localize("生存", "Survivability"));
                Caption(root, "Champion/ATT2", Localize("输出", "Damage"));
            }

            internal void Hide() => root.gameObject.SetActive(false);

            internal string TraitName(string key) => hud.RoleName(key);

            internal void Show(int slot, int level, float health, float max)
            {
                var starter = hud.starters[slot];
                var rules = hud.league.DevelopmentRules;
                var profile = rules.GetChampion(starter.HeroId);
                root.anchoredPosition = new Vector2(slot < hud.perSide ? -offset : offset, 60);
                var hero = At(root, "Champion");
                var icon = At(hero, "HeroIcon");
                var color = LegacyOpeningMobaPickSelector.MasteryColor(Mathf.Clamp(starter.HeroSkillLevel, 0, 5));
                icon.Find("Bg").GetComponent<Image>().color = color;
                icon.Find("Bg/BgKuang").GetComponent<Image>().color = color;
                icon.Find("Icon").GetComponent<Image>().sprite = hud.portraits[slot];
                Caption(icon, "Name", hud.copy.Localize(profile.NameKey));
                Caption(icon, "TextLevel", Localize("熟练度 ", "Mastery ") + starter.HeroSkillLevel);
                Caption(hero, "Level", $"Lv. {level}");
                Caption(hero, "Eco", string.Join(" / ", profile.Roles.Select(hud.RoleName)));
                At(hero, "ATT1/slider/sVlue").localScale = new Vector3(profile.Defense / 10f, 1, 1);
                At(hero, "ATT2/slider/sVlue").localScale = new Vector3(profile.Offense / 10f, 1, 1);
                int effect = starter.SelectedSkillEffectId;
                var type = At(hero, "Item/Type").GetComponent<Image>();
                type.gameObject.SetActive(effect != 0);
                var target = At(hero, "Item/Hero").GetComponent<Image>();
                var stars = At(hero, "Item/Effect");
                target.gameObject.SetActive(starter.EquippedSkill.HasValue);
                stars.gameObject.SetActive(starter.EquippedSkill.HasValue);
                if (starter.EquippedSkill is { } equipped)
                {
                    target.sprite = equipped.HeroId == 0 ? hud.copy.SkillClassIcon(equipped.Character) : hud.portraits[slot];
                    target.preserveAspect = true;
                    stars.GetComponentInChildren<LegacyRosterSegmentedBar>(true).Show(equipped.Stars / 5f);
                }
                string skill = Localize("未装备技巧", "No skill equipped");
                if (effect != 0)
                {
                    string key = rules.LaneSkill(effect).Type;
                    type.sprite = hud.copy.SkillTypeIcon(key);
                    skill = hud.copy.Localize(rules.GetSkillNameKey(effect)) + " · " + LegacyOpeningMobaSkillHint.Panel.TypeName(key);
                }
                Caption(hero, "Item/Name", skill);
                Caption(hero, "Item/Level", Localize("生命值\n", "HP\n") +
                    $"{Mathf.Max(0, Mathf.CeilToInt(health))}/{Mathf.CeilToInt(max)}");
                bool inactive = effect != 0 && starter.ActiveSkillEffectId == 0;
                root.Find("Morale").gameObject.SetActive(inactive || starter.MoraleBonuses.Any(value => value < 0));
                Caption(root, "Morale/Debuff/Text", inactive
                    ? Localize("士气较差，技巧未生效", "Low morale disables this skill.")
                    : Localize("士气低落，能力下降", "Low morale reduces player stats."));
                hud.BindHead(At(root, "Player/Head"), slot);
                bool known = hud.ratingKnown[slot];
                overall.gameObject.SetActive(known);
                unknown.gameObject.SetActive(!known);
                if (known)
                {
                    float scale = hud.league.RatingMagnification;
                    int count = starter.BaseAbilities.Count;
                    float current = starter.BaseAbilities.Sum() / count * scale;
                    float potential = starter.Potential > 0 ? (float)starter.Potential / count * scale : current;
                    overall.Show(potential, current);
                }
                string assigned = Positions[(int)starter.Lane];
                string main = PositionName(starter.MainPosition);
                Caption(root, "Player/name/name", string.IsNullOrWhiteSpace(starter.Nickname) ? assigned : starter.Nickname);
                string role = Localize($"本局 {assigned}", $"Playing {assigned}");
                if (main != null && main != assigned)
                    role += Localize($"\n主位置 {main}", $"\nMain role {main}");
                Caption(root, "Player/Position", role);
                hud.ShowAbilities(slot, attributes, plot);
                root.SetAsLastSibling();
                root.gameObject.SetActive(true);
            }

            internal static void Bind(Transform icon, Action enter, Action exit, Action click)
            {
                var button = icon.GetComponent<Button>();
                button.enabled = true;
                button.image.raycastTarget = true;
                button.onClick.AddListener(() => click());
                var events = icon.gameObject.AddComponent<EventTrigger>().triggers;
                var over = new EventTrigger.Entry { eventID = EventTriggerType.PointerEnter };
                var leave = new EventTrigger.Entry { eventID = EventTriggerType.PointerExit };
                over.callback.AddListener(_ => enter());
                leave.callback.AddListener(_ => exit());
                events.Add(over);
                events.Add(leave);
            }
        }

        private void SetKnowledge(int index, DateTime date)
        {
            if (index < perSide)
            {
                scoutedValues[index] = new string[starters[index].BaseAbilities.Count];
                fullyKnown[index] = ratingKnown[index] = true;
                return;
            }

            SetRivalKnowledge(index, league.Scouting.GetSpectatorReport(starters[index].MemberId, date));
        }

        private void SetRivalKnowledge(int index, LegacyOpeningScouting.Report report)
        {
            var starter = starters[index];
            int count = starter.BaseAbilities.Count;
            scoutedValues[index] = new string[count];
            int exactCount = (int)(report.Current * count);
            fullyKnown[index] = exactCount == count;
            ratingKnown[index] = report.Current + report.Potential > 0;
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
                scoutedValues[index][i] = ratingKnown[index] ? $"{min}–{max}" : Localize("未知", "Unknown");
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

        private static void ShowStarter(Text label, Starter starter, string role, string separator)
        {
            label.supportRichText = false;
            label.resizeTextForBestFit = true;
            label.resizeTextMinSize = 12;
            label.resizeTextMaxSize = label.fontSize;
            label.verticalOverflow = VerticalWrapMode.Truncate;
            label.text = string.IsNullOrWhiteSpace(starter.Nickname) ? role : starter.Nickname + separator + role;
        }

        private static string PositionName(string name) => name switch
        {
            "Top" => Positions[0], "Jungle" => Positions[1], "Mid" => Positions[2], "Adc" => Positions[3],
            "Support" => Positions[4], _ => null
        };

        private void SetPortrait(Transform slot, int index)
        {
            var portrait = PortraitImage(slot);
            portrait.sprite = portraits[index];
            // UIStatisticsMoba ships with productIcon hidden until HeroIcon.Show runs.
            portrait.gameObject.SetActive(true);
            var name = slot.GetComponentsInChildren<Text>(true).FirstOrDefault(item => item.name == "productname");
            if (name != null)
            {
                if (careerHeroNames != null)
                    name.text = careerHeroNames[index];
                else if (copy != null)
                    name.text = copy.Localize(league.DevelopmentRules.GetChampion(starters[index].HeroId).NameKey);
            }
        }

        private void BindHead(Transform head, int index)
        {
            var starter = starters[index];
            var inputName = head.GetComponentsInChildren<Text>(true).FirstOrDefault(text => text.name == "name");
            if (inputName != null)
                inputName.text = starter.Nickname;
            // A replay can outlive a transfer. Use the same recorded starter as the HUD.
            var headImage = FaceImage("head");
            var hair = FaceImage("hair");
            var bread = FaceImage("bread");
            var glass = FaceImage("glass");
            if (careerHeroNames != null || LegacyRosterPortraits.IsPlayerPortrait(starter.CustomFigure))
            {
                Apply(headImage, careerHeroNames != null
                    ? Resources.Load<Sprite>(starter.Figure)
                    : LegacyRosterPortraits.ResolvePlayer(starter.CustomFigure));
                Apply(hair, null);
                Apply(bread, null);
                Apply(glass, null);
                Apply(FaceImage("eyebrow"), null);
                Apply(FaceImage("eyes"), null);
                return;
            }

            var face = LegacyRosterPortraits.ResolveFace(starter.Figure);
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

        private Text LeadCard(RectTransform track, string name)
        {
            var card = At(track, name);
            // Keep the original arrow and colours but draw outside the scroll mask at the
            // first and last minute. The label must not steal the marker's pointer or wheel.
            card.SetParent(overlay, false);
            card.anchorMin = card.anchorMax = card.pivot = Vector2.one * .5f;
            foreach (var graphic in card.GetComponentsInChildren<Graphic>(true))
                graphic.raycastTarget = false;
            var label = GetText(card, "Text");
            label.alignment = TextAnchor.MiddleCenter;
            label.resizeTextForBestFit = true;
            label.resizeTextMinSize = 16;
            label.resizeTextMaxSize = 22;
            return label;
        }

        private static void PositionLeadCard(RectTransform card, RectTransform marker)
        {
            var root = (RectTransform)card.parent;
            var arrow = At(card, "BG (2)");
            Vector2 point = (Vector2)root.InverseTransformPoint(marker.position) - root.rect.center;
            var viewport = marker.GetComponentInParent<ScrollRect>().viewport;
            float right = root.InverseTransformPoint(viewport.TransformPoint(viewport.rect.max)).x - root.rect.center.x;
            float margin = card.rect.width * .5f + 4;
            float x = Mathf.Clamp(point.x, margin - root.rect.width * .5f, right - margin);
            // The blue arrow points up, the red one down. Open toward the centre of the plot.
            float y = point.y - Mathf.Sign(arrow.anchoredPosition.y) * (card.rect.height * .5f + 32);
            card.anchoredPosition = new Vector2(x, y);
            float edge = (card.rect.width - arrow.rect.width) * .5f - 5;
            arrow.anchoredPosition = new Vector2(Mathf.Clamp(point.x - x, -edge, edge), arrow.anchoredPosition.y);
        }

        private Text CreateTooltip(RectTransform root)
        {
            var item = new GameObject("Economy Tooltip", typeof(RectTransform), typeof(Image));
            var tooltip = (RectTransform)item.transform;
            tooltip.SetParent(root, false);
            tooltip.anchorMin = tooltip.anchorMax = Vector2.zero;
            tooltip.pivot = new Vector2(0, 1);
            tooltip.sizeDelta = new Vector2(420, 130);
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

        private static void AttachHover(RectTransform node, Text tooltip, string content,
            RectTransform line = null, Action inspect = null, Action showMarker = null, Action openMinute = null,
            bool lead = false)
        {
            var trigger = node.gameObject.AddComponent<EventTrigger>();
            node.GetComponent<Image>().raycastTarget = true;
            var rect = (RectTransform)tooltip.transform.parent;
            var matchup = rect.Find("Marker Matchup");
            void Hide()
            {
                rect.gameObject.SetActive(false);
                if (line != null)
                    line.gameObject.SetActive(false);
                if (matchup != null)
                    matchup.gameObject.SetActive(false);
            }
            if (inspect != null || openMinute != null)
                AddTrigger(EventTriggerType.PointerClick, data =>
                {
                    var click = (PointerEventData)data;
                    if (click.dragging)
                        return;
                    if (click.button == PointerEventData.InputButton.Left)
                        inspect?.Invoke();
                    else if (click.button == PointerEventData.InputButton.Right)
                    {
                        Hide();
                        openMinute?.Invoke();
                    }
                });
            AddTrigger(EventTriggerType.PointerEnter, data =>
            {
                var pointer = (PointerEventData)data;
                if (pointer.dragging)
                    return;
                if (line != null)
                {
                    // PointShowEconomicDetails centres the five-unit guide under the data point.
                    line.anchoredPosition = new Vector2(node.anchoredPosition.x - (lead ? 2f : 0f), 370f);
                    line.gameObject.SetActive(true);
                    showMarker?.Invoke();
                }
                tooltip.text = content;
                if (lead)
                {
                    PositionLeadCard(rect, node);
                    rect.SetAsLastSibling();
                    rect.gameObject.SetActive(true);
                    return;
                }
                var root = (RectTransform)rect.parent;
                RectTransformUtility.ScreenPointToLocalPointInRectangle(root, pointer.position,
                    pointer.enterEventCamera, out Vector2 point);
                point -= root.rect.min;
                float header = line == null ? 0 : 80;
                tooltip.rectTransform.offsetMax = new Vector2(0, -header);
                float height = Mathf.Clamp((tooltip.preferredHeight + header) / 0.9f + 12, 80, root.rect.height - 90);
                rect.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, height);
                rect.anchoredPosition = new Vector2(Mathf.Clamp(point.x + 14, 0, root.rect.width - rect.rect.width),
                    Mathf.Clamp(point.y + 15, rect.rect.height + 70, root.rect.height));
                rect.SetAsLastSibling();
                rect.gameObject.SetActive(true);
            });
            AddTrigger(EventTriggerType.PointerExit, _ => Hide());

            // EventTrigger consumes pointer events on the markers above the original ScrollRect.
            var scroll = node.GetComponentInParent<ScrollRect>();
            AddTrigger(EventTriggerType.InitializePotentialDrag, data => scroll.OnInitializePotentialDrag((PointerEventData)data));
            AddTrigger(EventTriggerType.BeginDrag, data =>
            {
                Hide();
                scroll.OnBeginDrag((PointerEventData)data);
            });
            AddTrigger(EventTriggerType.Drag, data => scroll.OnDrag((PointerEventData)data));
            AddTrigger(EventTriggerType.EndDrag, data => scroll.OnEndDrag((PointerEventData)data));
            AddTrigger(EventTriggerType.Scroll, data =>
            {
                Hide();
                scroll.OnScroll((PointerEventData)data);
            });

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
