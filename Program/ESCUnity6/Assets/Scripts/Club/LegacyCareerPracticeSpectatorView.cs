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
        private readonly string[] names = new string[10];
        private LegacyMobaLiveFrame displayed;
        private int selected;
        private bool hasNotice;
        private readonly Button pause, back, speedButton;
        private readonly Sprite playIcon, pauseIcon, encounterIcon;

        internal bool Paused { get; private set; }
        internal int Speed { get; private set; } = 1;

        internal LegacyCareerPracticeSpectatorView(Transform parent, Font font, LegacyPlayerCareer career,
            LegacyMobaLiveFrame initial, Action close)
        {
            root = UnityEngine.Object.Instantiate(Resources.Load<GameObject>("PlayerCareer/Practice/match_spectator"),
                parent, false);
            root.name = "Original Player Career Match Spectator";
            root.transform.SetAsLastSibling();
            if (!root.TryGetComponent(out interaction))
                interaction = root.AddComponent<CanvasGroup>();
            var panel = (RectTransform)root.transform;
            var backdrop = Rect("Battlefield Background", panel, Vector2.zero, Vector2.one);
            backdrop.gameObject.AddComponent<Image>().color = new Color32(35, 35, 35, 255);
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
                    var member = starting[player];
                    var data = career.PracticeMember(member.MemberId);
                    portraits[player] = Resources.Load<Sprite>(championList[member.HeroId].portrait);
                    var playerName = row.Find("txt_name").GetComponent<Text>();
                    playerName.gameObject.SetActive(true);
                    playerName.supportRichText = false;
                    playerName.verticalOverflow = VerticalWrapMode.Overflow;
                    if (side == 1)
                    {
                        playerName.rectTransform.anchoredPosition += Vector2.right * 153f;
                        playerName.alignment = TextAnchor.MiddleLeft;
                    }
                    row.Find("Statuts").gameObject.SetActive(false);
                    var playerIcon = row.Find("Icon").GetComponent<Image>();
                    playerIcon.sprite = Resources.Load<Sprite>(data.portrait);
                    playerIcon.gameObject.SetActive(playerIcon.sprite != null);
                    names[player] = member.MemberId == 0 ? career.PlayerNickname : data.nickname;
                    rows[player] = new PlayerRow(row, "champion", names[player],
                        LegacyMobaEnglish.LaneNames(Positions)[slot], portraits[player], () => SelectPlayer(player));
                }
            }
            var mapArea = Rect("Map Area", panel, new Vector2(.28f, .10f), new Vector2(.72f, .83f));
            mapArea.SetSiblingIndex(1);
            var selection = Resources.Load<GameObject>("UI/Club/moba_spectator").transform
                .Find("Map Selection Art").GetComponent<Image>();
            map = new BattlefieldMap(mapArea, initial, portraits, selection);
            notice = Label("Career Match Activity", panel, font, "", 23, new Vector2(.24f, .08f), new Vector2(.76f, .12f));
            notice.raycastTarget = false;
            notice.supportRichText = false;
            notice.resizeTextForBestFit = true;
            notice.resizeTextMinSize = 14;
            notice.resizeTextMaxSize = 23;

            var controls = UnityEngine.Object.Instantiate(Resources.Load<GameObject>("PlayerCareer/Practice/match_controls"), panel, false);
            var bar = controls.transform.Find("bg");
            pause = bar.Find("Btn_Play").GetComponent<Button>();
            speedButton = bar.Find("Btn_PlaySpeed").GetComponent<Button>();
            speedText = speedButton.transform.Find("Text").GetComponent<Text>();
            var playbackSprites = Resources.LoadAll<Sprite>("UI/fps").ToDictionary(sprite => sprite.name);
            pauseIcon = playbackSprites["btn_pause"];
            playIcon = playbackSprites["btn_play"];
            pause.onClick.AddListener(() => { Paused = !Paused; RefreshControls(); });
            speedButton.onClick.AddListener(() => { Speed = Speed % 4 + 1; RefreshControls(); });
            var toolbar = bar.Find("BTN");
            foreach (string button in new[] { "Btn_Finish", "Btn_Statistic", "Btn_Economic", "Btn_Tactic" })
                toolbar.Find(button).gameObject.SetActive(false);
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
            SelectPlayer(Math.Max(0, localPlayer));
        }

        private void RefreshControls()
        {
            pause.image.sprite = Paused ? playIcon : pauseIcon;
            speedText.text = $"X{Speed}";
        }

        private void SelectPlayer(int index)
        {
            for (int i = 0; i < rows.Length; i++)
                rows[i].Selected(i == index);
            map.Select(index);
            selected = index;
            RefreshPlayerStats();
        }

        internal void Show(LegacyMobaLiveFrame frame)
        {
            clock.text = FormatTime(frame.GameSeconds);
            scores[0].Show(frame.Blue);
            scores[1].Show(frame.Red);
            money[0].text = FormatGold(frame.BlueGold);
            money[1].text = FormatGold(frame.RedGold);
            for (int i = 0; i < rows.Length; i++)
                rows[i].Show(frame.Players[i]);
            map.Show(frame);
            displayed = frame;
            RefreshPlayerStats();
        }

        private void RefreshPlayerStats()
        {
            if (hasNotice || displayed == null)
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
            pause.interactable = speedButton.interactable = !hasNotice;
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

        private static string FormatGold(float gold) => (gold / 1000f).ToString("0.0", CultureInfo.InvariantCulture) + "k";

        public void Dispose()
        {
            root.SetActive(false);
            UnityEngine.Object.Destroy(root);
        }
    }
}
