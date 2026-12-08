using System;
using System.Collections.Generic;
using System.Linq;
using ESportsClub.Simulation;
using UnityEngine;
using UnityEngine.UI;
using Marker = ESportsClub.Simulation.LegacyMobaLiveFrame.Marker;
using Totals = ESportsClub.Club.LegacyOpeningMobaResult.TeamTotals;

namespace ESportsClub.Club
{
    internal sealed class LegacyOpeningMobaSpectatorView
    {
        private static readonly Color Surface = new(0.058f, 0.09f, 0.15f);
        private static readonly Color Panel = new(0.102f, 0.16f, 0.23f);
        private static readonly Color Muted = new(0.68f, 0.78f, 0.87f);
        private static readonly Color TextColor = new(0.93f, 0.96f, 1f);
        private static readonly Color[] TeamColors = { new(0.27f, 0.72f, 1f), new(1f, 0.45f, 0.40f) };
        private static readonly string[] PositionNames = { "上单", "打野", "中单", "下路", "辅助" };

        private readonly GameObject root;
        private readonly Text clock, phase, feed, blueScore, redScore;
        private readonly string[] teamNames, playerNames;
        private readonly PlayerRow[] rows;
        private readonly BattlefieldMap map;
        private readonly Queue<string> activity = new();
        private readonly LegacyMobaPlayback playback;
        private readonly (Button Button, Text Label) tacticsButton;
        private LegacyMobaLiveFrame previous;

        internal LegacyOpeningMobaSpectatorView(Transform parent, Font font, LegacyOpeningLeague league,
            LegacyOpeningMobaMatchInput input, LegacyMobaPlayback playback, LegacyMobaLiveFrame initial)
        {
            this.playback = playback;
            var overlay = Rect("MOBA Spectator", parent, 0, 1, 0, 1);
            root = overlay.gameObject;
            root.AddComponent<Image>().color = Surface;
            root.AddComponent<CanvasGroup>().ignoreParentGroups = true;
            root.transform.SetAsLastSibling();
            var backdrop = Rect("Match Background", overlay, 0, 1, 0, 1).gameObject.AddComponent<Image>();
            backdrop.sprite = Resources.Load<Sprite>("UI/BG Match");
            backdrop.enabled = backdrop.sprite != null;
            backdrop.color = new Color(0.30f, 0.43f, 0.64f, 0.18f);
            backdrop.raycastTarget = false;

            teamNames = new[]
            {
                league.Teams.First(team => team.Id == input.Fixture.Team1Id).Name,
                league.Teams.First(team => team.Id == input.Fixture.Team2Id).Name
            };
            Label("Blue Club", overlay, font, teamNames[0], 25, 0.03f, 0.42f, 0.933f, 0.986f).color = TeamColors[0];
            Label("Red Club", overlay, font, teamNames[1], 25, 0.58f, 0.97f, 0.933f, 0.986f).color = TeamColors[1];
            blueScore = Label("Blue Score", overlay, font, "", 18, 0.03f, 0.42f, 0.887f, 0.936f);
            redScore = Label("Red Score", overlay, font, "", 18, 0.58f, 0.97f, 0.887f, 0.936f);
            clock = Label("Match Clock", overlay, font, "", 32, 0.43f, 0.57f, 0.927f, 0.989f);
            phase = Label("Phase", overlay, font, "", 17, 0.39f, 0.61f, 0.883f, 0.93f);
            phase.color = Muted;

            var starters = input.Player.Starters.Concat(input.Opponent.Starters).ToArray();
            playerNames = new string[starters.Length];
            var portraits = new Sprite[starters.Length];
            rows = new PlayerRow[starters.Length];
            var blueRoster = Rect("Blue Lineup", overlay, 0.024f, 0.225f, 0.152f, 0.861f);
            var redRoster = Rect("Red Lineup", overlay, 0.775f, 0.976f, 0.152f, 0.861f);
            int startersPerSide = input.Player.Starters.Count;
            for (int i = 0; i < starters.Length; i++)
            {
                var starter = starters[i];
                int side = i / startersPerSide;
                int slot = i % startersPerSide;
                playerNames[i] = string.IsNullOrWhiteSpace(starter.Nickname) ? PositionNames[slot] : starter.Nickname;
                portraits[i] = LegacyRosterPortraits.ResolveHero(league.DevelopmentRules.GetChampion(starter.HeroId).Image);
                rows[i] = new PlayerRow(side == 0 ? blueRoster : redRoster, font, side, slot, playerNames[i], portraits[i]);
            }

            var mapArea = Rect("Map Area", overlay, 0.235f, 0.765f, 0.149f, 0.865f);
            map = new BattlefieldMap(mapArea, initial, portraits);
            Label("Activity Title", overlay, font, "赛中战况", 18, 0.025f, 0.14f, 0.097f, 0.144f, TextAnchor.MiddleLeft);
            feed = Label("Activity Feed", overlay, font, "", 17, 0.025f, 0.50f, 0.020f, 0.100f, TextAnchor.LowerLeft);
            feed.color = Muted;
            tacticsButton = MakeButton("Open Live Tactics", overlay, font, "战术暂停", 0.505f, 0.612f);
            var pause = MakeButton("Pause Playback", overlay, font, "暂停", 0.62f, 0.714f);
            var speed = MakeButton("Playback Speed", overlay, font, "速度 X1", 0.723f, 0.833f);
            var finish = MakeButton("Finish Match", overlay, font, "快速结算", 0.842f, 0.976f);
            var tactics = new LegacyOpeningMobaLiveTacticsView(overlay, font, selection =>
            {
                bool revised = selection != null && !selection.SequenceEqual(playback.Instructions);
                playback.CloseTactics(selection);
                pause.Button.interactable = speed.Button.interactable = finish.Button.interactable = true;
                pause.Label.text = "暂停";
                RefreshTacticsButton(previous.GameSeconds);
                if (revised)
                    Record(previous, "已调整赛中战术");
            });
            tacticsButton.Button.onClick.AddListener(() =>
            {
                if (!playback.TryOpenTactics(previous.GameSeconds))
                    return;
                pause.Button.interactable = speed.Button.interactable = finish.Button.interactable = false;
                pause.Label.text = "继续";
                RefreshTacticsButton(previous.GameSeconds);
                tactics.Open(playback.Instructions);
            });
            pause.Button.onClick.AddListener(() =>
            {
                playback.TogglePause();
                pause.Label.text = playback.Paused ? "继续" : "暂停";
            });
            speed.Button.onClick.AddListener(() =>
            {
                playback.CycleSpeed();
                speed.Label.text = $"速度 X{playback.Speed}";
            });
            finish.Button.onClick.AddListener(() =>
            {
                playback.Finish();
                pause.Button.interactable = speed.Button.interactable = finish.Button.interactable = false;
                tacticsButton.Button.interactable = false;
                finish.Label.text = "正在结算";
            });
        }

        internal void Show(LegacyMobaLiveFrame frame)
        {
            clock.text = FormatTime(frame.GameSeconds);
            phase.text = frame.Phase switch
            {
                LegacyMobaEventPhase.Early => "对线期",
                LegacyMobaEventPhase.Middle => "中期",
                LegacyMobaEventPhase.Late => "后期",
                _ => "优势防守"
            };
            blueScore.text = FormatScore(frame.Blue, frame.BlueGold);
            redScore.text = FormatScore(frame.Red, frame.RedGold);
            RefreshTacticsButton(frame.GameSeconds);

            map.Show(frame);
            for (int i = 0; i < rows.Length; i++)
                rows[i].Show(frame.Players[i]);

            if (frame.ActiveEncounter is { Finished: false } active &&
                (previous?.ActiveEncounter is not { } prior || prior.Type != active.Type || prior.Lane != active.Lane ||
                    prior.Side != active.Side || prior.ScheduledSeconds != active.ScheduledSeconds))
                Record(frame, $"{teamNames[active.Side]} · {LaneName(active.Lane)}{EventName(active.Type)}集结");
            if (previous != null)
            {
                for (int i = 0; i < rows.Length; i++)
                {
                    int kills = frame.Players[i].Kills - previous.Players[i].Kills;
                    if (kills > 0)
                        Record(frame, $"{playerNames[i]} 获得 {kills} 次击杀");
                }
                RecordObjectives(frame, 0, frame.Blue, previous.Blue);
                RecordObjectives(frame, 1, frame.Red, previous.Red);
            }
            feed.text = string.Join("\n", activity);
            previous = frame;
        }

        private void RefreshTacticsButton(int gameSeconds)
        {
            int remaining = playback.TacticsCooldownAt(gameSeconds);
            tacticsButton.Button.interactable = !playback.TacticsOpen && !playback.FastForward && remaining == 0;
            tacticsButton.Label.text = remaining > 0 ? $"战术 {FormatTime(remaining)}" : "战术暂停";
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

        private void Record(LegacyMobaLiveFrame frame, string update)
        {
            if (activity.Count == 3)
                activity.Dequeue();
            activity.Enqueue($"{FormatTime(frame.GameSeconds)}  {update}");
        }

        private static string FormatTime(int seconds) => FormattableString.Invariant($"{seconds / 60:00}:{seconds % 60:00}");
        private static string FormatScore(Totals totals, float gold) => FormattableString.Invariant(
            $"击杀 {totals.Kills}    塔 {totals.Towers}    龙 {totals.Dragons}    金币 {(int)gold:N0}");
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

        private sealed class PlayerRow
        {
            private readonly Image portrait;
            private readonly RectTransform health;
            private readonly Text kda;

            internal PlayerRow(Transform parent, Font font, int side, int slot, string name, Sprite sprite)
            {
                float top = 1f - slot * 0.20f;
                var row = Rect($"Player {slot + 1}", parent, 0, 1, top - 0.185f, top);
                row.gameObject.AddComponent<Image>().color = Panel;
                portrait = Rect("Portrait", row, 0.018f, 0.27f, 0.10f, 0.90f).gameObject.AddComponent<Image>();
                portrait.sprite = sprite;
                portrait.preserveAspect = true;
                Label("Name", row, font, name, 18, 0.30f, 0.97f, 0.58f, 0.93f, TextAnchor.MiddleLeft);
                kda = Label("KDA", row, font, "", 16, 0.30f, 0.97f, 0.26f, 0.57f, TextAnchor.MiddleLeft);
                kda.color = Muted;
                var bar = Rect("Health", row, 0.30f, 0.95f, 0.12f, 0.22f);
                bar.gameObject.AddComponent<Image>().color = Surface;
                health = Rect("Remaining", bar, 0, 1, 0, 1);
                health.gameObject.AddComponent<Image>().color = TeamColors[side];
            }

            internal void Show(LegacyMobaLiveFrame.Player player)
            {
                bool alive = player.Health > 0f;
                portrait.color = alive ? Color.white : Color.grey;
                health.anchorMax = new Vector2(Mathf.Clamp01(player.Health), 1f);
                kda.text = FormattableString.Invariant($"{player.Kills}/{player.Deaths}/{player.Assists}");
            }
        }

        private sealed class BattlefieldMap
        {
            private static readonly Color LaneColor = new(0.28f, 0.36f, 0.40f);
            private static readonly Color JungleColor = new(0.14f, 0.28f, 0.26f);
            private static readonly Color Neutral = new(0.91f, 0.70f, 0.32f);
            private readonly RectTransform chart, waveLayer;
            private readonly int columns, rows;
            private readonly Image[] players, towers, monsters;
            private readonly List<Image> waves = new();
            private readonly Dictionary<Vector2Int, int> occupants = new();
            private readonly Dictionary<Vector2Int, int> placed = new();

            internal BattlefieldMap(Transform parent, LegacyMobaLiveFrame initial, Sprite[] portraits)
            {
                columns = initial.Map.Columns;
                rows = initial.Map.Rows;
                chart = Rect("Battlefield", parent, 0, 1, 0, 1);
                chart.gameObject.AddComponent<Image>().color = new Color(0.065f, 0.14f, 0.20f);
                var aspect = chart.gameObject.AddComponent<AspectRatioFitter>();
                aspect.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
                aspect.aspectRatio = (float)columns / rows;
                var terrain = Rect("Terrain", chart, 0, 1, 0, 1);
                foreach (var tile in initial.Map.WalkableTiles)
                {
                    var cell = MakeMarker($"Tile {tile.Position.x},{tile.Position.y}", terrain);
                    cell.color = tile.Region == LegacyMobaMap.Region.Lane ? LaneColor : JungleColor;
                    Place(cell.rectTransform, tile.Position, 0.94f);
                }

                waveLayer = Rect("Creep Waves", chart, 0, 1, 0, 1);
                towers = CreateMarkers("Towers", "Tower", initial.Towers.Count);
                monsters = CreateMarkers("Camps", "Camp", initial.Monsters.Count);
                players = CreateMarkers("Heroes", "Hero", portraits.Length);
                for (int i = 0; i < players.Length; i++)
                {
                    players[i].color = TeamColors[i / LegacyOpeningMobaTactics.StarterCount];
                    var portrait = Rect("Portrait", players[i].transform, 0.10f, 0.90f, 0.10f, 0.90f).gameObject.AddComponent<Image>();
                    portrait.sprite = portraits[i];
                    portrait.preserveAspect = true;
                    portrait.raycastTarget = false;
                }
            }

            internal void Show(LegacyMobaLiveFrame frame)
            {
                for (int i = 0; i < towers.Length; i++)
                {
                    var tower = frame.Towers[i];
                    bool nexus = i % LegacyMobaBalance.Towers.Count == (int)LegacyMobaTowerType.Nexus;
                    UpdateMarker(towers[i], tower, nexus ? 0.73f : 0.52f, TeamColors[tower.Side], persistDestroyed: true);
                }
                for (int i = 0; i < monsters.Length; i++)
                    UpdateMarker(monsters[i], frame.Monsters[i], 0.40f, Neutral);
                for (int i = 0; i < frame.Waves.Count; i++)
                {
                    if (i == waves.Count)
                        waves.Add(MakeMarker($"Wave {i + 1}", waveLayer));
                    var wave = frame.Waves[i];
                    var offset = new Vector2(wave.Side == 0 ? -0.28f : 0.28f, -0.28f);
                    UpdateMarker(waves[i], wave, 0.22f, TeamColors[wave.Side], offset: offset);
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
                    players[i].gameObject.SetActive(alive);
                    if (!alive)
                        continue;
                    int count = occupants[hero.Position];
                    int index = placed.GetValueOrDefault(hero.Position);
                    placed[hero.Position] = index + 1;
                    if (count == 1)
                    {
                        Place(players[i].rectTransform, hero.Position, 0.89f);
                        continue;
                    }

                    int width = count <= 4 ? 2 : 3;
                    int height = (count + width - 1) / width;
                    var spread = new Vector2(index % width - (width - 1) * 0.5f, index / width - (height - 1) * 0.5f) * 0.59f;
                    Place(players[i].rectTransform, hero.Position, 0.58f, spread);
                }
            }

            private void UpdateMarker(Image image, Marker marker, float size, Color color, bool persistDestroyed = false,
                Vector2 offset = default)
            {
                bool alive = marker.Health > 0f;
                image.gameObject.SetActive(alive || persistDestroyed);
                if (!image.gameObject.activeSelf)
                    return;
                image.color = alive ? Color.Lerp(Surface, color, 0.45f + Mathf.Clamp01(marker.Health) * 0.55f) : Panel;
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

        internal static (Button Button, Text Label) MakeButton(string name, Transform parent, Font font,
            string caption, float left, float right, float bottom = 0.033f, float top = 0.118f)
        {
            var bounds = Rect(name, parent, left, right, bottom, top);
            var background = bounds.gameObject.AddComponent<Image>();
            background.color = new Color(0.19f, 0.33f, 0.49f);
            var button = bounds.gameObject.AddComponent<Button>();
            button.targetGraphic = background;
            return (button, Label("Label", bounds, font, caption, 18, 0, 1, 0, 1));
        }

        internal static RectTransform Rect(string name, Transform parent, float left, float right, float bottom, float top)
        {
            var rect = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
            rect.SetParent(parent, false);
            rect.anchorMin = new Vector2(left, bottom);
            rect.anchorMax = new Vector2(right, top);
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            return rect;
        }

        internal static Text Label(string name, Transform parent, Font font, string text, int size, float left, float right,
            float bottom, float top, TextAnchor alignment = TextAnchor.MiddleCenter)
        {
            var label = Rect(name, parent, left, right, bottom, top).gameObject.AddComponent<Text>();
            label.font = font;
            label.fontSize = size;
            label.color = TextColor;
            label.alignment = alignment;
            label.supportRichText = false;
            label.resizeTextForBestFit = true;
            label.resizeTextMinSize = 12;
            label.resizeTextMaxSize = size;
            label.raycastTarget = false;
            label.text = text;
            return label;
        }
    }
}
