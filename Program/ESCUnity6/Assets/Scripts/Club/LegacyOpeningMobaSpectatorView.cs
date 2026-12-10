using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using ESportsClub.Simulation;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Marker = ESportsClub.Simulation.LegacyMobaLiveFrame.Marker;
using Totals = ESportsClub.Club.LegacyOpeningMobaResult.TeamTotals;

namespace ESportsClub.Club
{
    internal sealed class LegacyOpeningMobaSpectatorView
    {
        private static readonly Color Surface = new Color32(35, 35, 35, 255);
        private static readonly Color TextColor = new(0.93f, 0.96f, 1f);
        private static readonly string[] PositionNames = { "上单", "打野", "中单", "ADC", "辅助" };
        private static Dictionary<string, Sprite> mobaSprites, controlsSprites;

        private readonly GameObject root;
        private readonly Text clock, cooldown;
        private readonly TextMeshProUGUI feed;
        private readonly ScrollRect feedScroll;
        private readonly string[] teamNames, playerNames;
        private readonly Score[] scores;
        private readonly PlayerRow[] rows;
        private readonly BattlefieldMap map;
        private readonly StringBuilder activity = new();
        private readonly LegacyMobaPlayback playback;
        private readonly LegacyOpeningMobaSpectatorDetails details;
        private readonly Button tacticsButton;
        private LegacyMobaLiveFrame previous;
        private readonly bool replayMode;
        internal Transform ReplayParent => root.transform;

        internal LegacyOpeningMobaSpectatorView(Transform parent, Font font, LegacyOpeningLeague league,
            LegacyOpeningMobaMatchInput input, LegacyMobaPlayback playback, LegacyMobaLiveFrame initial, Action closeReplay = null)
        {
            this.playback = playback;
            replayMode = closeReplay != null;
            previous = initial;

            var hud = UnityEngine.Object.Instantiate(Resources.Load<GameObject>("UI/Club/moba_spectator"), parent, false);
            root = hud;
            root.name = "MOBA Spectator";
            root.AddComponent<CanvasGroup>().ignoreParentGroups = true;
            root.transform.SetAsLastSibling();
            var overlay = (RectTransform)root.transform;
            var background = Rect("Match Background", overlay, 0, 1, 0, 1);
            background.gameObject.AddComponent<Image>().color = Surface;
            background.SetAsFirstSibling();

            var teams = new[] { league.GetMatchTeam(input.Player.TeamId), league.GetMatchTeam(input.Opponent.TeamId) };
            teamNames = teams.Select(team => team.Name).ToArray();
            var scoreBoard = overlay.Find("GameScoreBoard");
            for (int side = 0; side < teams.Length; side++)
            {
                var badge = scoreBoard.Find($"clubicon{side + 1}").GetComponent<LegacyClubBadgeView>();
                badge.ShowNamedBadge(teams[side].Name, teams[side].BadgeFigure, league.IdentityEditConfig.Colors);
            }
            var stat = scoreBoard.Find("stat");
            scores = new[] { new Score(stat, 1), new Score(stat, 2) };
            clock = stat.Find("Time").GetComponent<Text>();

            int slots = LegacyOpeningMobaTactics.StarterCount;
            var starters = input.Player.Starters.Concat(input.Opponent.Starters).ToArray();
            playerNames = new string[starters.Length];
            var portraits = new Sprite[starters.Length];
            rows = new PlayerRow[starters.Length];
            for (int i = 0; i < starters.Length; i++)
            {
                int side = i / slots;
                int slot = i % slots;
                string rowName = side == 0 ? "PlayerInfo" : "PlayerInfoRed";
                if (slot != 0)
                    rowName += $" ({slot})";
                var starter = starters[i];
                playerNames[i] = string.IsNullOrWhiteSpace(starter.Nickname) ? PositionNames[slot] : starter.Nickname;
                portraits[i] = LegacyRosterPortraits.ResolveHero(league.DevelopmentRules.GetChampion(starter.HeroId).Image);
                var row = overlay.Find(rowName);
                row.Find("Head").GetComponent<LegacyRosterFaceView>().Show(starter.Figure, starter.CustomFigure);
                rows[i] = new PlayerRow(row, side == 0 ? "champion" : "champion (1)", playerNames[i], PositionNames[slot], portraits[i],
                    () => SelectPlayer(side, slot));
            }

            var mapArea = Rect("Map Area", overlay, 0.344f, 0.656f, 0.137f, 0.685f);
            mapArea.SetSiblingIndex(1);
            map = new BattlefieldMap(mapArea, initial, portraits, overlay.Find("Map Selection Art").GetComponent<Image>());
            feedScroll = overlay.Find("GameLogger/Scroll View").GetComponent<ScrollRect>();
            feed = feedScroll.content.Find("TextMeshPro Text").GetComponent<TextMeshProUGUI>();
            feed.richText = false;
            Record(initial, "战斗开始");

            var controls = UnityEngine.Object.Instantiate(Resources.Load<GameObject>("UI/Club/moba_spectator_controls"), overlay, false);
            controls.name = "UIMobaGameController";
            var bar = controls.transform.Find("bg");
            var pause = bar.Find("Btn_Play").GetComponent<Button>();
            var speed = bar.Find("Btn_PlaySpeed").GetComponent<Button>();
            var finish = bar.Find("Btn_Finish").GetComponent<Button>();
            var economy = bar.Find("BTN/Btn_Economic").GetComponent<Button>();
            var statistics = bar.Find("BTN/Btn_Statistic").GetComponent<Button>();
            tacticsButton = bar.Find("BTN/Btn_Tactic").GetComponent<Button>();
            cooldown = bar.Find("PauseText").GetComponent<Text>();
            var speedValue = speed.transform.Find("Text").GetComponent<Text>();

            void RefreshPlayback()
            {
                controlsSprites ??= Resources.LoadAll<Sprite>("UI/fps").ToDictionary(sprite => sprite.name);
                pause.image.sprite = controlsSprites[playback.Paused ? "btn_play" : "btn_pause"];
                speedValue.text = $"X{playback.Speed}";
            }

            details = new LegacyOpeningMobaSpectatorDetails(overlay, font, league, input);
            SelectPlayer(0, 0);
            var tactics = new LegacyOpeningMobaLiveTacticsView(overlay, (selection, lanes) =>
            {
                bool revised = playback.CloseTactics(selection, lanes);
                pause.interactable = speed.interactable = finish.interactable = economy.interactable = statistics.interactable = true;
                RefreshPlayback();
                RefreshTacticsButton(previous.GameSeconds);
                if (revised)
                    Record(previous, "已调整赛中战术");
            });
            tacticsButton.onClick.AddListener(() =>
            {
                if (!playback.TryOpenTactics(previous.GameSeconds))
                    return;
                details.CloseOverlay();
                pause.interactable = speed.interactable = finish.interactable = economy.interactable = statistics.interactable = false;
                RefreshPlayback();
                RefreshTacticsButton(previous.GameSeconds);
                tactics.Open(playback.Instructions, playback.CustomLanes);
            });
            pause.onClick.AddListener(() =>
            {
                details.CloseOverlay();
                playback.TogglePause();
                RefreshPlayback();
            });
            speed.onClick.AddListener(() =>
            {
                details.CloseOverlay();
                playback.CycleSpeed();
                RefreshPlayback();
            });
            economy.onClick.AddListener(() =>
            {
                if (!playback.Paused)
                    playback.TogglePause();
                RefreshPlayback();
                details.ShowEconomy();
            });
            statistics.onClick.AddListener(() =>
            {
                if (!playback.Paused)
                    playback.TogglePause();
                RefreshPlayback();
                details.ShowStatistics();
            });
            if (replayMode)
                finish.transform.Find("Text").GetComponent<Text>().text = "返回";
            finish.onClick.AddListener(() =>
            {
                if (closeReplay != null)
                {
                    closeReplay();
                    return;
                }
                if (!playback.TryOpenFinishTransition())
                    return;
                details.CloseOverlay();
                pause.interactable = speed.interactable = finish.interactable = economy.interactable = statistics.interactable = false;
                tacticsButton.interactable = false;
                LegacyOpeningMobaFinishView.Open(overlay, font, league, input, playback);
            });
            RefreshPlayback();
            RefreshTacticsButton(initial.GameSeconds);
        }

        internal void Show(LegacyMobaLiveFrame frame)
        {
            AppendChanges(frame);
            Render(frame);
            RefreshFeed();
        }

        internal void SeekReplay(IReadOnlyList<LegacyMobaLiveFrame> frames, int from, int to)
        {
            if (to < from)
            {
                activity.Clear();
                previous = frames[0];
                Record(previous, "战斗开始");
                from = 0;
            }
            for (int tick = from + 1; tick <= to; tick++)
                AppendChanges(frames[tick]);
            Render(frames[to]);
            RefreshFeed();
        }

        private void Render(LegacyMobaLiveFrame frame)
        {
            clock.text = FormatTime(frame.GameSeconds);
            scores[0].Show(frame.Blue);
            scores[1].Show(frame.Red);
            RefreshTacticsButton(frame.GameSeconds);
            map.Show(frame);
            details.Update(frame);
            for (int i = 0; i < rows.Length; i++)
                rows[i].Show(frame.Players[i]);
        }

        private void AppendChanges(LegacyMobaLiveFrame frame)
        {
            if (frame.ActiveEncounter is { Finished: false } active &&
                (previous.ActiveEncounter is not { } prior || prior.Type != active.Type || prior.Lane != active.Lane ||
                    prior.Side != active.Side || prior.ScheduledSeconds != active.ScheduledSeconds))
                Record(frame, $"{teamNames[active.Side]} · {LaneName(active.Lane)}{EventName(active.Type)}集结");
            for (int i = 0; i < rows.Length; i++)
            {
                int kills = frame.Players[i].Kills - previous.Players[i].Kills;
                if (kills > 0)
                    Record(frame, $"{playerNames[i]} 获得 {kills} 次击杀");
            }
            RecordObjectives(frame, 0, frame.Blue, previous.Blue);
            RecordObjectives(frame, 1, frame.Red, previous.Red);
            previous = frame;
        }

        private void SelectPlayer(int side, int slot)
        {
            int selected = side * LegacyOpeningMobaTactics.StarterCount + slot;
            for (int i = 0; i < rows.Length; i++)
                rows[i].Selected(i == selected);
            map.Select(selected);
            details.SelectPlayer(side, slot);
        }

        private void RefreshTacticsButton(int gameSeconds)
        {
            int remaining = playback.TacticsCooldownAt(gameSeconds);
            tacticsButton.interactable = !replayMode && !playback.TacticsOpen && !playback.FastForward && !playback.FinishTransitionOpen && remaining == 0;
            cooldown.text = remaining > 0 ? $"{FormatTime(remaining)}后可以再次调整" : "";
        }

        internal void Close()
        {
            root.SetActive(false);
            UnityEngine.Object.Destroy(root);
        }

        private void RecordObjectives(LegacyMobaLiveFrame frame, int side, Totals current, Totals before)
        {
            if (current.Towers > before.Towers)
                Record(frame, $"{teamNames[side]} 摧毁防御塔");
            if (current.Dragons > before.Dragons)
                Record(frame, $"{teamNames[side]} 击杀巨龙");
        }

        private void Record(LegacyMobaLiveFrame frame, string update) =>
            activity.Append(FormatTime(frame.GameSeconds)).Append("  ").AppendLine(update);

        private void RefreshFeed()
        {
            string log = activity.ToString();
            if (feed.text == log)
                return;
            feed.text = log;
            feed.ForceMeshUpdate();
            feedScroll.content.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, feed.preferredHeight);
            feedScroll.verticalNormalizedPosition = 0f;
        }

        private static Sprite MobaSprite(string name)
        {
            mobaSprites ??= Resources.LoadAll<Sprite>("UI/moba").ToDictionary(sprite => sprite.name);
            return mobaSprites[name];
        }

        internal static string FormatTime(int seconds) => FormattableString.Invariant($"{seconds / 60:00}:{seconds % 60:00}");
        private static string LaneName(LegacyMobaLane lane) => lane switch
        {
            LegacyMobaLane.TopLane => "上路",
            LegacyMobaLane.MidLane => "中路",
            LegacyMobaLane.BotLane => "下路",
            _ => ""
        };

        private static string EventName(LegacyMobaEventType kind) => kind switch
        {
            LegacyMobaEventType.Kill => "对线交锋",
            LegacyMobaEventType.Gank => "支援",
            _ => "团战"
        };

        internal sealed class Score
        {
            private readonly Text kills, towers, dragons;

            internal Score(Transform stat, int side)
            {
                kills = stat.Find($"kill/kill{side}").GetComponent<Text>();
                towers = stat.Find($"tower{side}").GetComponentInChildren<Text>(true);
                dragons = stat.Find($"dragon{side}").GetComponentInChildren<Text>(true);
            }

            internal void Show(Totals totals)
            {
                kills.text = totals.Kills.ToString();
                towers.text = totals.Towers.ToString();
                dragons.text = totals.Dragons.ToString();
            }
        }

        internal sealed class PlayerRow
        {
            private readonly GameObject selected, dead;
            private readonly Transform health;
            private readonly Text kills, deaths, assists, level, gold, deadWait;

            internal PlayerRow(Transform row, string champion, string name, string position, Sprite portrait, Action select)
            {
                row.Find("txt_name").GetComponent<Text>().text = name;
                row.Find("lv/position").GetComponent<Text>().text = position;
                row.Find("tip/txt_tip").GetComponent<Text>().text = "";
                row.Find(champion).GetComponent<Image>().sprite = portrait;
                health = row.Find("hp/img_hp");
                level = row.Find("lv/lv").GetComponent<Text>();
                gold = row.Find("eco/txt_tip").GetComponent<Text>();
                kills = row.Find("stat/K/txt_kill").GetComponent<Text>();
                deaths = row.Find("stat/D/txt_dead").GetComponent<Text>();
                assists = row.Find("stat/A/txt_assist").GetComponent<Text>();
                dead = row.Find("dead").gameObject;
                deadWait = dead.transform.Find("Text").GetComponent<Text>();
                selected = row.Find("selected").gameObject;
                if (!row.TryGetComponent<Button>(out var button))
                    button = row.gameObject.AddComponent<Button>();
                button.transition = Selectable.Transition.None;
                button.onClick.AddListener(() => select());
            }

            internal void Selected(bool value) => selected.SetActive(value);

            internal void Show(LegacyMobaLiveFrame.Player player)
            {
                health.localScale = new Vector3(Mathf.Clamp01(player.Health), 1, 1);
                level.text = $"LV{player.Level}";
                gold.text = ((int)player.Gold).ToString();
                kills.text = player.Kills.ToString();
                deaths.text = player.Deaths.ToString();
                assists.text = player.Assists.ToString();
                dead.SetActive(player.Health <= 0f);
                deadWait.text = player.RespawnSeconds > 0 ? player.RespawnSeconds.ToString() : "";
            }
        }

        internal sealed class BattlefieldMap
        {
            private static readonly string[] CampNames = { "baron", "Canyon", "dragon" };
            private readonly RectTransform chart, waveLayer;
            private readonly int columns, rows;
            private readonly Image[] players, towers, inhibitors, monsters, heroPortraits, fallenHeroes;
            private readonly MapHealth[] heroHealth, towerHealth, monsterHealth;
            private readonly RectTransform selected;
            private readonly List<Image> waves = new();
            private readonly Dictionary<Vector2Int, int> occupants = new();
            private readonly Dictionary<Vector2Int, int> placed = new();
            private Image encounterMarker;
            private int selectedPlayer;

            internal BattlefieldMap(Transform parent, LegacyMobaLiveFrame initial, Sprite[] portraits, Image selectionArt)
            {
                columns = initial.Map.Columns;
                rows = initial.Map.Rows;
                chart = Rect("Battlefield", parent, 0, 1, 0, 1);
                chart.gameObject.AddComponent<AspectRatioFitter>().aspectMode = AspectRatioFitter.AspectMode.FitInParent;
                MakeMarker("Terrain", chart).sprite = Resources.Load<Sprite>("UI/moba_spectator_map");

                waveLayer = Rect("Creep Waves", chart, 0, 1, 0, 1);
                towers = CreateMarkers("Towers", "Tower", initial.Towers.Count);
                inhibitors = new Image[towers.Length];
                for (int i = 0; i < towers.Length; i++)
                {
                    int type = i % LegacyMobaBalance.Towers.Count;
                    if (type is < (int)LegacyMobaTowerType.InhibTowerTop or > (int)LegacyMobaTowerType.InhibTowerBot)
                        continue;
                    int side = initial.Towers[i].Side;
                    var crystal = MakeMarker("Inhibitor", towers[i].transform);
                    crystal.rectTransform.anchorMin = new Vector2(0.11f, 0);
                    crystal.rectTransform.anchorMax = new Vector2(0.89f, 0.42f);
                    crystal.sprite = MobaSprite($"inhib{side + 1}");
                    crystal.transform.SetAsFirstSibling();
                    inhibitors[i] = crystal;
                }
                towerHealth = towers.Select(marker => new MapHealth(marker.transform)).ToArray();
                monsters = CreateMarkers("Camps", "Camp", initial.Monsters.Count);
                monsterHealth = monsters.Select(marker => new MapHealth(marker.transform)).ToArray();
                for (int i = 0; i < monsters.Length; i++)
                {
                    var type = LegacyMobaBalance.Monsters[i % LegacyMobaBalance.Monsters.Count].Type;
                    int index = (int)type;
                    string icon = index < CampNames.Length ? CampNames[index] :
                        type is LegacyMobaMonsterType.BlueSentinel or LegacyMobaMonsterType.RedBrambleback ? "creeps1" : "creeps2";
                    monsters[i].sprite = MobaSprite(icon);
                }

                selected = MakeMarker("Selected Hero", chart).rectTransform;
                var selectedImage = selected.GetComponent<Image>();
                selectedImage.sprite = selectionArt.sprite;
                selectedImage.color = selectionArt.color;
                players = CreateMarkers("Heroes", "Hero", portraits.Length);
                heroPortraits = new Image[players.Length];
                fallenHeroes = new Image[players.Length];
                heroHealth = new MapHealth[players.Length];
                for (int i = 0; i < players.Length; i++)
                {
                    int side = i / LegacyOpeningMobaTactics.StarterCount;
                    players[i].sprite = MobaSprite($"playerBg{side + 1}");
                    var portrait = Rect("Portrait", players[i].transform, 0.14f, 0.86f, 0.14f, 0.86f).gameObject.AddComponent<Image>();
                    portrait.sprite = portraits[i];
                    portrait.preserveAspect = true;
                    portrait.raycastTarget = false;
                    heroPortraits[i] = portrait;
                    fallenHeroes[i] = MakeMarker("Fallen Hero", players[i].transform);
                    fallenHeroes[i].sprite = MobaSprite("dead");
                    heroHealth[i] = new MapHealth(players[i].transform);
                }
            }

            internal void Select(int player)
            {
                selectedPlayer = player;
                UpdateSelection();
            }

            internal void MarkEncounter(Vector2Int? tile, Sprite sprite)
            {
                if (tile == null)
                {
                    encounterMarker?.gameObject.SetActive(false);
                    return;
                }
                encounterMarker ??= MakeMarker("Current Encounter", chart);
                encounterMarker.sprite = sprite;
                encounterMarker.gameObject.SetActive(true);
                Place(encounterMarker.rectTransform, tile.Value, 1.8f);
            }

            internal void Show(LegacyMobaLiveFrame frame)
            {
                for (int i = 0; i < towers.Length; i++)
                {
                    var tower = frame.Towers[i];
                    int type = i % LegacyMobaBalance.Towers.Count;
                    bool nexus = type == (int)LegacyMobaTowerType.Nexus;
                    int side = tower.Side + 1;
                    towers[i].sprite = MobaSprite(nexus ? $"base{side}" : $"tower{side}{(tower.Health <= 0 ? "dead" : "")}");
                    Place(towers[i].rectTransform, tower.Position, nexus ? 1.10f : 0.83f);
                    towerHealth[i].Show(tower.Health, always: false);
                    if (inhibitors[i] != null)
                        inhibitors[i].gameObject.SetActive(tower.Health > 0);
                }
                for (int i = 0; i < monsters.Length; i++)
                {
                    var monster = frame.Monsters[i];
                    UpdateMarker(monsters[i], monster, i % LegacyMobaBalance.Monsters.Count < CampNames.Length ? 0.78f : 0.46f);
                    monsterHealth[i].Show(monster.Health, always: false);
                }
                for (int i = 0; i < frame.Waves.Count; i++)
                {
                    if (i == waves.Count)
                        waves.Add(MakeMarker($"Wave {i + 1}", waveLayer));
                    var wave = frame.Waves[i];
                    waves[i].sprite = MobaSprite($"creeps{wave.Side + 1}");
                    var offset = new Vector2(wave.Side == 0 ? -0.28f : 0.28f, -0.28f);
                    UpdateMarker(waves[i], wave, 0.35f, offset);
                }
                for (int i = frame.Waves.Count; i < waves.Count; i++)
                    waves[i].gameObject.SetActive(false);

                occupants.Clear();
                placed.Clear();
                foreach (var hero in frame.Players)
                    if (hero.Health > 0f)
                        occupants[hero.Position] = occupants.GetValueOrDefault(hero.Position) + 1;
                for (int i = 0; i < players.Length; i++)
                {
                    var hero = frame.Players[i];
                    bool alive = hero.Health > 0f;
                    players[i].enabled = alive;
                    heroPortraits[i].enabled = alive;
                    fallenHeroes[i].enabled = !alive;
                    heroHealth[i].Show(hero.Health, always: true);
                    if (!alive)
                    {
                        Place(players[i].rectTransform, hero.Position, 0.84f);
                        continue;
                    }
                    int count = occupants[hero.Position];
                    int index = placed.GetValueOrDefault(hero.Position);
                    placed[hero.Position] = index + 1;
                    if (count == 1)
                    {
                        Place(players[i].rectTransform, hero.Position, 1.10f);
                        continue;
                    }

                    int width = count <= 4 ? 2 : 3;
                    int height = (count + width - 1) / width;
                    var spread = new Vector2(index % width - (width - 1) * 0.5f, index / width - (height - 1) * 0.5f) * 0.59f;
                    Place(players[i].rectTransform, hero.Position, 0.70f, spread);
                }

                UpdateSelection();
            }

            private void UpdateSelection()
            {
                var active = players[selectedPlayer];
                selected.gameObject.SetActive(active.enabled);
                selected.anchorMin = active.rectTransform.anchorMin;
                selected.anchorMax = active.rectTransform.anchorMax;
            }

            private sealed class MapHealth
            {
                private static Sprite healthSprite, frameSprite;
                private readonly Image frame, health;

                internal MapHealth(Transform unit)
                {
                    healthSprite ??= Resources.Load<Sprite>("UI/moba_live_health");
                    frameSprite ??= Resources.Load<Sprite>("UI/moba_live_health_frame");
                    frame = Rect("HPBar", unit, -0.06f, 1.06f, 0.86f, 1.16f).gameObject.AddComponent<Image>();
                    frame.raycastTarget = false;
                    health = Rect("hp", frame.transform, 0.10f, 0.90f, 0.24f, 0.76f).gameObject.AddComponent<Image>();
                    health.sprite = healthSprite;
                    health.type = Image.Type.Filled;
                    health.fillMethod = Image.FillMethod.Horizontal;
                    health.raycastTarget = false;
                    frame.sprite = frameSprite;
                }

                internal void Show(float fraction, bool always)
                {
                    frame.gameObject.SetActive(fraction > 0 && (always || fraction < 1));
                    health.fillAmount = fraction;
                }
            }

            private void UpdateMarker(Image image, Marker marker, float size, Vector2 offset = default)
            {
                bool alive = marker.Health > 0f;
                image.gameObject.SetActive(alive);
                if (alive)
                    Place(image.rectTransform, marker.Position, size, offset);
            }

            private Image[] CreateMarkers(string layer, string label, int count)
            {
                var container = Rect(layer, chart, 0, 1, 0, 1);
                var images = new Image[count];
                for (int i = 0; i < count; i++)
                    images[i] = MakeMarker($"{label} {i + 1}", container);
                return images;
            }

            private static Image MakeMarker(string name, Transform parent)
            {
                var image = Rect(name, parent, 0, 1, 0, 1).gameObject.AddComponent<Image>();
                image.preserveAspect = true;
                image.raycastTarget = false;
                return image;
            }

            private void Place(RectTransform marker, Vector2Int tile, float size, Vector2 offset = default)
            {
                float half = size * 0.5f;
                float x = Mathf.Clamp(tile.x + 0.5f + offset.x, half, columns - half);
                float y = Mathf.Clamp(tile.y + 0.5f + offset.y, half, rows - half);
                marker.anchorMin = new Vector2((x - half) / columns, (y - half) / rows);
                marker.anchorMax = new Vector2((x + half) / columns, (y + half) / rows);
            }
        }

        private static RectTransform Rect(string name, Transform parent, float left, float right, float bottom, float top)
        {
            var rect = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
            rect.SetParent(parent, false);
            rect.anchorMin = new Vector2(left, bottom);
            rect.anchorMax = new Vector2(right, top);
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            return rect;
        }
    }
}
