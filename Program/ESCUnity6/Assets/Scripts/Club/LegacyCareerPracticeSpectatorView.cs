using System;
using System.Globalization;
using System.Linq;
using ESportsClub.Simulation;
using UnityEngine;
using UnityEngine.UI;
using static ESportsClub.Club.LegacyOpeningMobaSpectatorView;
using static ESportsClub.Club.LegacyOpeningScheduleView;

namespace ESportsClub.Club
{
    internal sealed class LegacyCareerPracticeSpectatorView : IDisposable
    {
        private static readonly string[] Positions = { "上单", "打野", "中单", "ADC", "辅助" };
        private readonly GameObject root;
        private readonly CanvasGroup interaction;
        private readonly Text clock, notice, speedText;
        private readonly Text[] money = new Text[2];
        private readonly Score[] scores = new Score[2];
        private readonly PlayerRow[] rows = new PlayerRow[10];
        private readonly BattlefieldMap map;
        private readonly LegacyCareerPracticeLog log;
        private readonly (LegacyMobaHeroActor Hero, Transform Spirit, Transform Stress)[] resources =
            new (LegacyMobaHeroActor, Transform, Transform)[10];
        private readonly string[] names = new string[10];
        private LegacyMobaLiveFrame displayed;
        private int selected;
        private bool hasNotice;
        private readonly Button pause, back, speedButton;
        private readonly Sprite playIcon, pauseIcon, encounterIcon;

        private readonly LegacyOpeningMobaSpectatorDetails details;
        private readonly LegacyCareerPracticeMatch match;
        private readonly Button tactic, statistics, economy;
        private readonly Text tacticCaption;
        private readonly GameObject cooldown;
        private readonly Text countdown;
        private LegacyCareerPracticeTacticsView tactics;
        private bool playbackPaused;
        internal bool Paused => playbackPaused || details.OverlayOpen || match.TacticsOpen;
        internal int Speed { get; private set; } = 1;

        internal LegacyCareerPracticeSpectatorView(Transform parent, Font font, LegacyPlayerCareer career,
            LegacyCareerPracticeMatch match, Action close)
        {
            this.match = match;
            var initial = match.Capture();
            root = UnityEngine.Object.Instantiate(Resources.Load<GameObject>("PlayerCareer/Practice/match_spectator"),
                parent, false);
            root.name = "Original Player Career Match Spectator";
            root.transform.SetAsLastSibling();
            if (!root.TryGetComponent(out interaction))
                interaction = root.AddComponent<CanvasGroup>();
            var panel = (RectTransform)root.transform;
            var backdrop = Rect("Battlefield Background", panel, Vector2.zero, Vector2.one);
            var background = backdrop.gameObject.AddComponent<Image>();
            background.sprite = Resources.Load<Sprite>("PlayerCareer/Practice/background3");
            background.color = new Color32(129, 129, 132, 255);
            background.raycastTarget = false;
            backdrop.SetAsFirstSibling();
            var scoreboard = panel.Find("GameScoreBoard");
            LegacyCareerPracticeLoadingView.BindClub(scoreboard.Find("clubicon1"), career.TeamName, "PlayerCareer/" + career.Logo);
            var opponent = career.ActivePracticeOpponent;
            LegacyCareerPracticeLoadingView.BindClub(scoreboard.Find("clubicon2"), opponent.name, opponent.logo);
            var stat = scoreboard.Find("stat");
            clock = stat.Find("Time").GetComponent<Text>();
            encounterIcon = Array.Find(stat.Find("kill").GetComponentsInChildren<Image>(), icon => icon.sprite != null)?.sprite;
            var setup = career.PracticeChessSetup;
            var portraits = new Sprite[10];
            var starting = setup.Blue.Concat(setup.Red).ToArray();
            var championList = LegacyPlayerCareer.Training.heroes.ToDictionary(hero => hero.id);
            var localPlayer = Array.FindIndex(starting, member => member.MemberId == 0);
            for (int side = 0; side < 2; side++)
            {
                int number = side + 1;
                scores[side] = new Score(stat, number);
                money[side] = stat.Find($"money{number}/Text").GetComponent<Text>();
                var team = panel.Find($"PlayerInfo{number}");
                for (int slot = 0; slot < 5; slot++)
                {
                    int player = side * 5 + slot;
                    var row = team.Find(slot == 0 ? $"Player{number}Info" : $"Player{number}Info ({slot})");
                    // The career prefab inherited a left-facing timer from the wider manager row.
                    // Put both timers in the narrow gutter facing the map.
                    var countdown = row.Find("dead/Text").GetComponent<Text>();
                    var timer = countdown.rectTransform;
                    timer.anchorMin = timer.anchorMax = new Vector2(side == 0 ? 1f : 0f, .5f);
                    timer.anchoredPosition = new Vector2(side == 0 ? 21f : -21f, 0f);
                    timer.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, 38f);
                    countdown.resizeTextForBestFit = true;
                    countdown.resizeTextMinSize = 18;
                    countdown.resizeTextMaxSize = 24;
                    countdown.raycastTarget = false;
                    var member = starting[player];
                    var data = career.PracticeMember(member.MemberId);
                    portraits[player] = Resources.Load<Sprite>(championList[member.HeroId].portrait);
                    // The original txt_name is inactive. The card uses a portrait and a two-axis status indicator.
                    var status = row.Find("Statuts");
                    status.gameObject.SetActive(true);
                    resources[player] = ((LegacyMobaHeroActor)match.Battlefield.GetPlayers(side)[slot],
                        status.Find("Spirit/Progress/SpiritValue"), status.Find("Stress/Progress/StressValue"));
                    var playerIcon = row.Find("Icon").GetComponent<Image>();
                    playerIcon.sprite = Resources.Load<Sprite>(data.portrait);
                    playerIcon.gameObject.SetActive(playerIcon.sprite != null);
                    names[player] = member.MemberId == 0 ? career.PlayerNickname : data.nickname;
                    rows[player] = new PlayerRow(row, "champion", names[player],
                        LegacyMobaEnglish.LaneNames(Positions)[slot], portraits[player], () => SelectPlayer(player), compactLevel: true);
                }
            }
            var mapArea = Rect("Map Area", panel, new Vector2(.275f, .13f), new Vector2(.718f, .917f));
            mapArea.SetSiblingIndex(1);
            var selection = Resources.Load<GameObject>("UI/Club/moba_spectator").transform
                .Find("Map Selection Art").GetComponent<Image>();
            var markers = starting.Select(hero => Resources.Load<Sprite>($"PlayerCareer/Practice/map_hero_{hero.HeroId}")).ToArray();
            map = new BattlefieldMap(mapArea, initial, markers, selection, career: true);
            log = new LegacyCareerPracticeLog(panel, font, new[] { career.TeamName, opponent.name }, names);
            notice = log.Summary;

            var controls = UnityEngine.Object.Instantiate(Resources.Load<GameObject>("PlayerCareer/Practice/match_controls"), panel, false);
            var bar = controls.transform.Find("bg");
            pause = bar.Find("Btn_Play").GetComponent<Button>();
            speedButton = bar.Find("Btn_PlaySpeed").GetComponent<Button>();
            speedText = speedButton.transform.Find("Text").GetComponent<Text>();
            var playbackSprites = Resources.LoadAll<Sprite>("UI/fps").ToDictionary(sprite => sprite.name);
            pauseIcon = playbackSprites["btn_pause"];
            playIcon = playbackSprites["btn_play"];
            pause.onClick.AddListener(() => { playbackPaused = !playbackPaused; RefreshControls(); });
            speedButton.onClick.AddListener(() => { Speed = Speed % 4 + 1; RefreshControls(); });
            var toolbar = bar.Find("BTN");
            details = new LegacyOpeningMobaSpectatorDetails(panel, font, match.Input, portraits,
                starting.Select(actor => championList[actor.HeroId].DisplayName).ToArray());
            details.InspectStarter += (side, slot) => SelectPlayer(side * 5 + slot);
            details.Closed += RefreshControls;
            toolbar.Find("Btn_Finish").gameObject.SetActive(false);
            tactic = Bind("Btn_Tactic", LegacyTitleGameSettings.Localize("战术暂停", "Tactical pause"), () =>
            {
                tactics ??= new LegacyCareerPracticeTacticsView(panel, font, match, RefreshControls);
                tactics.Show();
            });
            tacticCaption = tactic.transform.Find("Text").GetComponent<Text>();
            cooldown = toolbar.Find("TacticPause").gameObject;
            countdown = cooldown.transform.Find("PauseText").GetComponent<Text>();
            statistics = Bind("Btn_Statistic", LegacyTitleGameSettings.Localize("统计", "Statistics"), details.ShowStatistics);
            economy = Bind("Btn_Economic", LegacyTitleGameSettings.Localize("经济", "Economy"), details.ShowEconomy);
            Button Bind(string path, string title, Action show)
            {
                var button = toolbar.Find(path).GetComponent<Button>();
                button.gameObject.SetActive(true);
                var caption = button.transform.Find("Text").GetComponent<Text>();
                caption.text = title;
                caption.rectTransform.sizeDelta = new Vector2(155, 38);
                caption.resizeTextForBestFit = true;
                caption.resizeTextMinSize = 14;
                caption.resizeTextMaxSize = 21;
                button.onClick.AddListener(() => { show(); RefreshControls(); });
                return button;
            }
            back = bar.Find("Btn_Back").GetComponent<Button>();
            back.gameObject.SetActive(true);
            var backText = back.transform.Find("Text").GetComponent<Text>();
            backText.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, 204f);
            backText.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, 40f);
            backText.resizeTextForBestFit = true;
            backText.resizeTextMinSize = 14;
            backText.resizeTextMaxSize = 22;
            backText.text = LegacyTitleGameSettings.Localize("返回生涯", "Back to career");
            back.onClick.AddListener(close.Invoke);
            var playRect = (RectTransform)pause.transform;
            var speedRect = (RectTransform)speedButton.transform;
            playRect.anchoredPosition -= new Vector2(150f, 0);
            speedRect.anchoredPosition -= new Vector2(150f, 0);
            RefreshControls();
            Show(initial);
            FocusPlayer(Math.Max(0, localPlayer));
        }

        internal void AdvanceTacticPrompt(float delta) => tactics?.Advance(delta);

        internal bool TryConfirm() => tactics?.TryConfirm() == true;

        internal bool TryClosePanel()
        {
            if (tactics?.TryBack() == true)
                return true;
            if (!details.OverlayOpen)
                return log.TryFold();
            details.CloseOverlay();
            RefreshControls();
            return true;
        }

        private void RefreshControls()
        {
            pause.interactable = speedButton.interactable = back.interactable = !details.OverlayOpen && !match.TacticsOpen;
            RefreshCooldown();
            pause.image.sprite = Paused ? playIcon : pauseIcon;
            speedText.text = $"X{Speed}";
        }

        private void RefreshCooldown()
        {
            int remaining = match.TacticsCooldown;
            tactic.interactable = remaining == 0 && !details.OverlayOpen && !match.TacticsOpen && !hasNotice &&
                match.PendingEncounter == null && !match.Result.HasValue;
            bool visible = remaining > 0 && !match.TacticsOpen;
            if (visible != cooldown.activeSelf)
            {
                cooldown.SetActive(visible);
                tacticCaption.enabled = !visible;
            }
            if (visible)
                countdown.text = FormatTime(remaining);
        }

        private void SelectPlayer(int index)
        {
            log.ShowingPlayer = true;
            FocusPlayer(index);
        }

        private void FocusPlayer(int index)
        {
            for (int i = 0; i < rows.Length; i++)
                rows[i].Selected(i == index);
            map.Select(index);
            selected = index;
            RefreshPlayerStats();
        }

        internal void AdvanceMap(float fraction, float elapsed) => map.Advance(fraction, elapsed);

        internal void Show(LegacyMobaLiveFrame frame, bool advancing = false)
        {
            clock.text = FormatTime(frame.GameSeconds);
            scores[0].Show(frame.Blue);
            scores[1].Show(frame.Red);
            money[0].text = FormatGold(frame.BlueGold);
            money[1].text = FormatGold(frame.RedGold);
            for (int i = 0; i < rows.Length; i++)
            {
                rows[i].Show(frame.Players[i]);
                var (hero, spirit, stress) = resources[i];
                spirit.localScale = new Vector3(Mathf.Clamp01(hero.Spirit / hero.SpiritLimit), 1, 1);
                stress.localScale = new Vector3(1, Mathf.Clamp01(hero.Stress / hero.StressLimit), 1);
            }
            map.Show(frame, advancing);
            log.Update(displayed, frame);
            displayed = frame;
            details.Update(frame);
            RefreshCooldown();
            RefreshPlayerStats();
        }

        private void RefreshPlayerStats()
        {
            if (hasNotice || displayed == null || !log.ShowingPlayer)
                return;
            var player = displayed.Players[selected];
            string cs = LegacyTitleGameSettings.Localize("补刀", "CS");
            string gold = LegacyTitleGameSettings.Localize("经济", "Gold");
            string wait = player.RespawnSeconds > 0 ? LegacyTitleGameSettings.Localize(
                $"    复活 {player.RespawnSeconds} 秒", $"    Respawn {player.RespawnSeconds}s") : "";
            notice.text = $"{names[selected]}    K/D/A {player.Kills}/{player.Deaths}/{player.Assists}" +
                $"    {cs} {player.LastHits}    {gold} {((int)player.Gold).ToString("N0", CultureInfo.InvariantCulture)}{wait}";
        }

        // Save and encounter errors must remain visible even when a different hero is selected.
        internal void ShowActivity(string text)
        {
            hasNotice = !string.IsNullOrEmpty(text);
            pause.interactable = speedButton.interactable = statistics.interactable = economy.interactable = !hasNotice;
            RefreshCooldown();
            notice.text = text;
            if (!hasNotice)
                RefreshPlayerStats();
        }

        internal void ShowEncounterFailure(bool unsupported)
        {
            SetInputEnabled(true);
            MarkEncounter(null);
            ShowActivity(unsupported
                ? LegacyTitleGameSettings.Localize("本次遭遇的战斗规则暂不支持。请返回生涯，赛前进度已保留。",
                    "Unsupported battle rules. Return to career. Your pre-match save is intact.")
                : LegacyTitleGameSettings.Localize("无法读取本次遭遇的战斗数据。请返回生涯，从赛前存档重试。",
                    "Could not load battle data. Return to career and retry from your pre-match save."));
        }

        internal void SetResultRetry(Action retry)
        {
            back.transform.Find("Text").GetComponent<Text>().text = LegacyTitleGameSettings.Localize("重试保存", "Retry save");
            back.onClick.RemoveAllListeners();
            back.onClick.AddListener(retry.Invoke);
        }

        internal void MarkEncounter(Vector2Int? position)
        {
            if (encounterIcon != null)
                map.MarkEncounter(position, encounterIcon);
        }

        internal void SetInputEnabled(bool value) => interaction.interactable = interaction.blocksRaycasts = value;

        private static string FormatGold(float gold) => gold < 1000
            ? ((int)gold).ToString(CultureInfo.InvariantCulture)
            : (gold / 1000f).ToString("0.0", CultureInfo.InvariantCulture) + "k";

        public void Dispose()
        {
            root.SetActive(false);
            UnityEngine.Object.Destroy(root);
        }
    }
}
