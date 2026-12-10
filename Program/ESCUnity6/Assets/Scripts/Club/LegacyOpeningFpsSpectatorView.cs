using System;
using System.Collections.Generic;
using System.Linq;
using System.Globalization;
using ESportsClub.Simulation;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ESportsClub.Club
{
    internal sealed class LegacyOpeningFpsSpectatorView
    {
        private const int TeamSize = 5;
        private const float TickInterval = .25f;
        private static Dictionary<string, Sprite> atlas;
        private static readonly Color Defense = new Color32(50, 71, 143, 255);
        private static readonly Color Attack = new Color32(145, 48, 68, 255);

        private readonly LegacyFpsMatchSimulation simulation;
        private readonly GameObject root;
        private readonly Text[] scores = new Text[2], sides = new Text[2];
        private readonly Graphic[] teamHeaders = new Graphic[2];
        private readonly RosterRow[,] rows = new RosterRow[2, TeamSize];
        private readonly Image[,] markers = new Image[2, TeamSize];
        private readonly Text mainClock, playbackClock, speedLabel, roundMessage;
        private readonly Image bombOnScoreboard, bombOnMap;
        private readonly RectTransform map;
        private readonly Button play, speed, finish;
        private readonly ScrollRect scroll;
        private readonly TMP_Text logger;
        private readonly Queue<string> messages = new();
        private readonly string[] teamNames = new string[2];
        private readonly Action<LegacyFpsMatchFrame> completed;
        private readonly Action close;
        private LegacyOpeningMobaFinishView finishTransition;
        private LegacyFpsMatchFrame settled;
        private float elapsed, finishElapsed;
        private int rate = 1, selectedSide = -1, selectedSlot = -1, lastReportedRound;
        private bool paused, skipping;

        internal LegacyOpeningFpsSpectatorView(Transform parent, LegacyOpeningLeague league,
            LegacyOpeningLeague.PlayerFixture fixture,
            IReadOnlyList<LegacyOpeningLeague.LeagueMember> first, IReadOnlyList<LegacyOpeningLeague.LeagueMember> second,
            int seed, int mapId, Action<LegacyFpsMatchFrame> completed, Action close)
        {
            this.completed = completed;
            this.close = close;
            var teams = new[] { first, second };
            simulation = new LegacyFpsMatchSimulation(new LegacyFpsMatchInput(seed, Starters(first), Starters(second), mapId: mapId));
            root = LegacyOpeningFpsPresentation.Load("fps_spectator", parent);
            root.AddComponent<CanvasGroup>().ignoreParentGroups = true;
            root.name = "FPS Spectator";
            var hud = root.transform;
            var background = Overlay("Scene Background", hud);
            background.color = new Color32(35, 35, 35, 255);
            background.transform.SetAsFirstSibling();

            var sheet = Overlay("Battlefield", hud);
            map = sheet.rectTransform;
            map.anchorMin = map.anchorMax = new Vector2(.5f, .5f);
            // CSGame uses a 40-unit quad and a 23.1-unit orthographic camera at (19.5, 2.7).
            float originalScale = 1080f / (2f * 23.1f);
            map.anchoredPosition = new Vector2(-19.5f, -2.7f) * originalScale;
            map.sizeDelta = Vector2.one * (40f * originalScale);
            sheet.sprite = Resources.Load<Sprite>(simulation.Battlefield.TextureResourcePath);
            sheet.preserveAspect = true;
            sheet.raycastTarget = false;
            map.SetSiblingIndex(1);
            bombOnMap = Token("C4", map, new Vector2(20, 20));
            var score = hud.Find("GameScoreBoard");
            bombOnScoreboard = score.Find("bomb").GetComponent<Image>();
            bombOnMap.sprite = bombOnScoreboard.sprite;
            mainClock = LegacyOpeningFpsPresentation.Label(score, "txt_roundTime");

            var headerBars = Enumerable.Range(0, hud.childCount).Select(hud.GetChild)
                .Where(item => item.name == "TeamSwitch")
                .OrderByDescending(item => ((RectTransform)item).anchoredPosition.y).ToArray();

            for (int side = 0; side < 2; side++)
            {
                int teamSide = side;
                int teamNumber = side + 1;
                var team = league.GetMatchTeam(side == 0 ? fixture.Team1Id : fixture.Team2Id);
                teamNames[side] = team.Name;
                LegacyOpeningFpsPresentation.Badge(score, $"clubicon{teamNumber}", team, league, named: false);
                LegacyOpeningFpsPresentation.Label(score, $"txt_team{teamNumber}").text = team.Name;
                scores[side] = LegacyOpeningFpsPresentation.Label(score, $"txt_team{teamNumber}Score");
                sides[side] = LegacyOpeningFpsPresentation.Label(score, $"txt_team{teamNumber}Side");
                var teamHeader = headerBars[side].Find($"Bth_Team{teamNumber}").GetComponent<Button>();
                teamHeaders[side] = teamHeader.targetGraphic;
                LegacyOpeningFpsPresentation.Label(teamHeader.transform, "Text").text = team.Name;

                var template = (RectTransform)hud.Find(side == 0 ? "PlayerInfo" : "PlayerInfo2");
                template.gameObject.SetActive(false);
                for (int slot = 0; slot < TeamSize; slot++)
                {
                    int playerSlot = slot;
                    var row = UnityEngine.Object.Instantiate(template, hud, false);
                    row.name = $"Player {teamNumber}-{slot + 1}";
                    row.anchoredPosition = template.anchoredPosition - Vector2.up * (slot * (template.rect.height + 5));
                    rows[side, slot] = new RosterRow(row, teams[side][slot],
                        () => SelectPlayer(teamSide, playerSlot));
                    row.gameObject.SetActive(true);
                    markers[side, slot] = Token(row.name, map, new Vector2(25, 25));
                    var number = new GameObject("Number", typeof(RectTransform), typeof(Text)).GetComponent<Text>();
                    number.gameObject.layer = markers[side, slot].gameObject.layer;
                    number.transform.SetParent(markers[side, slot].transform, false);
                    number.font = mainClock.font;
                    number.fontSize = 14;
                    number.alignment = TextAnchor.MiddleCenter;
                    number.raycastTarget = false;
                    number.rectTransform.sizeDelta = new Vector2(25, 25);
                    number.text = (slot + 1).ToString();
                }
            }

            var controller = hud.Find("GameController");
            play = controller.Find("Btn_Play").GetComponent<Button>();
            speed = controller.Find("Btn_PlaySpeed").GetComponent<Button>();
            speedLabel = LegacyOpeningFpsPresentation.Label(speed.transform, "Text");
            playbackClock = LegacyOpeningFpsPresentation.Label(controller, "txt_timer");
            finish = hud.Find("Btn_Finish").GetComponent<Button>();
            roundMessage = LegacyOpeningFpsPresentation.Label(hud, "Tip/Tips/Panel/Text");
            var log = hud.Find("GameLogger/Scroll View");
            scroll = log.GetComponent<ScrollRect>();
            logger = log.Find("Viewport/Content/TextMeshPro Text").GetComponent<TMP_Text>();
            logger.richText = false;
            play.onClick.AddListener(() =>
            {
                paused = !paused;
                play.image.sprite = FpsSprite(paused ? "btn_play" : "btn_pause");
            });
            speed.onClick.AddListener(() =>
            {
                rate = rate % 4 + 1;
                speedLabel.text = $"X{rate}";
            });
            finish.onClick.AddListener(() =>
            {
                if (skipping)
                    return;
                skipping = true;
                finishTransition = LegacyOpeningMobaFinishView.OpenFps(hud, mainClock.font, league, fixture, first, second, seed);
                finishTransition.ShowFpsProgress(0, simulation.Capture());
                play.interactable = speed.interactable = finish.interactable = false;
            });
            Render(simulation.Capture());
        }

        private static LegacyFpsStarter[] Starters(IReadOnlyList<LegacyOpeningLeague.LeagueMember> members) =>
            members.Select(member => new LegacyFpsStarter(member.Id, member.Draft.PlayerIdentity.Nickname,
                member.Draft.Abilities)).ToArray();

        internal void Advance(float delta)
        {
            if (paused && !skipping)
                return;
            if (skipping)
            {
                finishElapsed += delta;
                finishTransition.ShowFpsProgress(finishElapsed, settled ?? simulation.Capture());
                if (finishElapsed < 1f || settled != null && finishElapsed < 1.5f)
                    return;
                if (settled != null)
                {
                    Finish(settled);
                    return;
                }
            }
            elapsed += delta * rate;
            int ticks = skipping ? 192 : Math.Min(12, (int)(elapsed / TickInterval));
            if (ticks == 0)
                return;
            elapsed = skipping ? 0 : elapsed - ticks * TickInterval;
            LegacyFpsMatchFrame frame = null;
            bool logChanged = false;
            for (int i = 0; i < ticks; i++)
            {
                simulation.AdvanceTick();
                frame = simulation.Capture();
                logChanged |= Record(frame);
                if (frame.WinnerSide.HasValue)
                    break;
            }
            if (logChanged)
            {
                logger.text = string.Join("\n", messages);
                logger.ForceMeshUpdate();
                scroll.content.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, logger.preferredHeight);
                scroll.verticalNormalizedPosition = 0;
            }
            Render(frame);
            if (!frame.WinnerSide.HasValue)
                return;
            if (skipping)
            {
                settled = frame;
                finishTransition.ShowFpsProgress(finishElapsed, frame);
                if (finishElapsed < 1.5f)
                    return;
            }
            Finish(frame);
        }

        private void Finish(LegacyFpsMatchFrame frame)
        {
            try
            {
                completed(frame);
            }
            finally
            {
                close();
            }
        }

        private bool Record(LegacyFpsMatchFrame frame)
        {
            int before = messages.Count;
            foreach (var entry in frame.Events)
            {
                if (entry.Kind == LegacyFpsMatchEventKind.Kill)
                    Log(frame.Round, $"{Name(frame, entry.Side, entry.Slot)} 击倒 {Name(frame, entry.TargetSide, entry.TargetSlot)}");
                else if (entry.Kind == LegacyFpsMatchEventKind.BombPlanted)
                    Log(frame.Round, "炸弹已安放");
                else if (entry.Kind == LegacyFpsMatchEventKind.BombDefused)
                    Log(frame.Round, "炸弹已拆除");
                else if (entry.Kind == LegacyFpsMatchEventKind.BombExploded)
                    Log(frame.Round, "炸弹已爆炸");
            }
            bool roundEnded = frame.LastRound is { } settled && settled.Round != lastReportedRound;
            if (roundEnded)
            {
                lastReportedRound = frame.LastRound.Round;
                Log(frame.LastRound.Round, $"{teamNames[frame.LastRound.WinnerSide]} 赢得本回合");
            }
            bool changed = messages.Count != before || messages.Count > 28;
            while (messages.Count > 28)
                messages.Dequeue();
            return changed;
        }

        private static string Name(LegacyFpsMatchFrame frame, int side, int slot) =>
            frame.Players.Where(player => player.Side == side && player.Slot == slot).Select(player => player.Nickname).FirstOrDefault() ?? "";

        private void Log(int round, string message) => messages.Enqueue($"[{round:00}]  {message}");

        private void Render(LegacyFpsMatchFrame frame)
        {
            int seconds = frame.BombPlanted ? frame.TicksRemaining * 40 / 80 : frame.TicksRemaining * 115 / 230;
            mainClock.text = $"{seconds / 60:00}'{seconds % 60:00}''";
            playbackClock.text = $"{seconds / 60:00}:{seconds % 60:00}";
            scores[0].text = frame.FirstScore.ToString();
            scores[1].text = frame.SecondScore.ToString();
            roundMessage.transform.parent.gameObject.SetActive(frame.LastRound?.Round == frame.Round);
            roundMessage.text = frame.LastRound == null ? "" :
                $"{((frame.LastRound.WinnerSide == 0) == frame.LastRound.FirstOnDefense ? "反恐精英" : "恐怖分子")} 胜利!";
            for (int side = 0; side < 2; side++)
            {
                bool defense = side == 0 ? frame.FirstOnDefense : !frame.FirstOnDefense;
                sides[side].text = defense ? "反恐精英" : "恐怖分子";
                teamHeaders[side].color = defense ? Defense : Attack;
            }
            bombOnMap.gameObject.SetActive(frame.BombPlanted);
            bombOnScoreboard.gameObject.SetActive(frame.BombPlanted);
            if (frame.BombPlanted)
                Position(bombOnMap, frame.BombX, frame.BombY);
            foreach (var player in frame.Players)
            {
                bool defense = player.Side == 0 ? frame.FirstOnDefense : !frame.FirstOnDefense;
                rows[player.Side, player.Slot].Show(player, defense);
                var marker = markers[player.Side, player.Slot];
                marker.sprite = FpsSprite(player.IsAlive ? (defense ? "fps_player_ct" : "fps_player_t") : "fps_player_dead");
                marker.color = selectedSlot < 0 || (selectedSide == player.Side && selectedSlot == player.Slot)
                    ? Color.white : new Color(1, 1, 1, .7f);
                Position(marker, player.X, player.Y);
            }
        }

        private void Position(Image marker, int x, int y) => marker.rectTransform.anchoredPosition =
            new Vector2((x / (float)simulation.Battlefield.Width - .5f) * map.rect.width,
                (y / (float)simulation.Battlefield.Height - .5f) * map.rect.height);

        private void SelectPlayer(int side, int slot)
        {
            bool deselect = selectedSide == side && selectedSlot == slot;
            selectedSide = deselect ? -1 : side;
            selectedSlot = deselect ? -1 : slot;
            for (int team = 0; team < 2; team++)
                for (int i = 0; i < TeamSize; i++)
                    rows[team, i].Select(team == selectedSide && i == selectedSlot);
            Render(simulation.Capture());
        }

        internal void Dispose()
        {
            root.SetActive(false);
            UnityEngine.Object.Destroy(root);
        }

        private static Sprite FpsSprite(string name)
        {
            atlas ??= Resources.LoadAll<Sprite>("UI/fps").ToDictionary(sprite => sprite.name);
            return atlas[name];
        }

        private static Image Overlay(string name, Transform parent)
        {
            var image = new GameObject(name, typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            image.gameObject.layer = parent.gameObject.layer;
            image.transform.SetParent(parent, false);
            image.rectTransform.anchorMin = Vector2.zero;
            image.rectTransform.anchorMax = Vector2.one;
            image.rectTransform.offsetMin = image.rectTransform.offsetMax = Vector2.zero;
            return image;
        }

        private static Image Token(string name, Transform parent, Vector2 size)
        {
            var image = Overlay(name, parent);
            image.rectTransform.anchorMin = image.rectTransform.anchorMax = new Vector2(.5f, .5f);
            image.rectTransform.sizeDelta = size;
            image.raycastTarget = false;
            image.preserveAspect = true;
            return image;
        }

        private sealed class RosterRow
        {
            private readonly RectTransform health, armor, gear;
            private readonly GameObject dead, selected;
            private readonly Text money, roundSpend, kills, assists, deaths;
            private readonly Image[] accents;
            private readonly Image wallet, primaryWeapon, secondaryWeapon, protection, kit;

            internal RosterRow(RectTransform root, LegacyOpeningLeague.LeagueMember member, Action select)
            {
                var person = member.Draft.PlayerIdentity;
                root.Find("head").GetComponent<LegacyRosterFaceView>().Show(person.Figure, person.CustomFigure);
                LegacyOpeningFpsPresentation.Label(root, "txt_name").text = person.Nickname;
                health = (RectTransform)root.Find("hp/img_hp");
                dead = root.Find("Dead").gameObject;
                selected = root.Find("selected").gameObject;
                money = LegacyOpeningFpsPresentation.Label(root, "stat/M/txt_money");
                roundSpend = LegacyOpeningFpsPresentation.Label(root, "stat/M/txt_moneySpend");
                armor = (RectTransform)root.Find("armor/img_hp");
                gear = (RectTransform)root.Find("gear");
                primaryWeapon = root.Find("img_weapon").GetComponent<Image>();
                secondaryWeapon = gear.Find("img_secondGun").GetComponent<Image>();
                protection = gear.Find("img_gear1").GetComponent<Image>();
                kit = gear.Find("img_gear1 (2)").GetComponent<Image>();
                kills = LegacyOpeningFpsPresentation.Label(root, "stat/K/txt_kill");
                assists = LegacyOpeningFpsPresentation.Label(root, "stat/A/txt_assist");
                deaths = LegacyOpeningFpsPresentation.Label(root, "stat/D/txt_dead");
                accents = new[] { root.GetComponent<Image>(), root.Find("img_hp_border").GetComponent<Image>(),
                    root.Find("img_icon").GetComponent<Image>() };
                wallet = root.Find("stat/M").GetComponent<Image>();
                foreach (string unsupported in new[] { "Skills", "Skill" })
                    root.Find(unsupported)?.gameObject.SetActive(false);
                var hitArea = root.GetComponent<Button>() ?? root.gameObject.AddComponent<Button>();
                hitArea.targetGraphic = accents[0];
                accents[0].raycastTarget = true;
                hitArea.transition = Selectable.Transition.None;
                hitArea.onClick.AddListener(() => select());
            }

            internal void Select(bool value) => selected.SetActive(value);

            internal void Show(LegacyFpsPlayerFrame player, bool defense)
            {
                Color color = defense ? new Color32(50, 52, 143, 77) : new Color32(143, 50, 87, 77);
                foreach (var accent in accents)
                    accent.color = color;
                wallet.color = defense ? new Color32(50, 71, 143, 77) : new Color32(143, 50, 71, 77);
                health.localScale = new Vector3(player.Health / 100f, 1, 1);
                armor.localScale = new Vector3(player.Armor / 100f, 1, 1);
                dead.SetActive(!player.IsAlive);
                gear.gameObject.SetActive(player.IsAlive);
                SetGear(primaryWeapon, player.IsAlive ? player.PrimaryWeapon : "", nativeSize: true);
                SetGear(secondaryWeapon, player.SecondaryWeapon);
                SetGear(protection, player.Armor > 0 ? (player.HasHelmet ? "KevlarVestHelmet" : "KevlarVest") : "");
                SetGear(kit, player.HasDefuseKit ? "DefuseKit" : "");
                money.text = "$" + player.Money.ToString(CultureInfo.InvariantCulture);
                roundSpend.text = "-$" + player.RoundSpend.ToString(CultureInfo.InvariantCulture);
                kills.text = player.Kills.ToString();
                assists.text = player.Assists.ToString();
                deaths.text = player.Deaths.ToString();
            }

            private static void SetGear(Image image, string sprite, bool nativeSize = false)
            {
                var value = string.IsNullOrEmpty(sprite) ? null : FpsSprite(sprite);
                image.gameObject.SetActive(value != null);
                if (image.sprite == value)
                    return;
                image.sprite = value;
                if (value != null && nativeSize)
                    image.SetNativeSize();
            }
        }
    }
}
