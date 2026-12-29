using System;
using System.Collections.Generic;
using System.Linq;
using ESportsClub.Simulation;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using static ESportsClub.Club.LegacyTitleGameSettings;
using Object = UnityEngine.Object;

namespace ESportsClub.Club
{
    internal sealed class LegacyOpeningFpsDaggerView
    {
        private const float RevealDuration = .8f;
        private const float IntroductionDuration = RevealDuration + .5f;
        private const float ChoiceRevealDuration = 1f;
        private const float ScoreExitDuration = 1.5f;
        private const int ChoiceSeconds = 10;
        private static string StartLabel => Localize("开始正式比赛", "Start match");
        private static string CtLabel => LegacyOpeningFpsPresentation.SideName(true);
        private static string TLabel => LegacyOpeningFpsPresentation.SideName(false);
        private const string CtKnife = "dagger-CT";
        private const string TKnife = "dagger-T";

        private enum Phase { Intro, Strikes, Winner, RevealChoice, Choose, Closing, Done }
        private readonly GameObject root, win, lose, cover;
        private readonly RectTransform arena, screen, report, choices;
        private readonly Button ct, t, start, compare;
        private readonly GameObject ctIcon, tIcon;
        private readonly Text scoreFirst, scoreSecond, counter;
        private readonly TMP_Text log;
        private readonly Toggle configureOpeningRound;
        private readonly LegacyFpsKnifeRound knife;
        private readonly LegacyOpeningLeague.LeagueTeam first, second;
        private readonly string[][] names;
        private readonly AudioSource audio;
        private readonly AudioClip strikeSound;
        private readonly Action<bool, bool> launch;
        private float remaining = IntroductionDuration;
        private int nextStrike, firstKills, secondKills;
        private bool firstOnDefense, counterStopped;
        private Phase phase;
        internal int? OpeningTacticId { get; private set; }

        internal LegacyOpeningFpsDaggerView(Transform parent, LegacyOpeningLeague league, LegacyOpeningLeague.PlayerFixture fixture,
            int seed, int mapId, Action<bool, bool> launch)
        {
            this.launch = launch;
            knife = new LegacyFpsKnifeRound(seed);
            firstOnDefense = knife.FirstOnDefense;
            first = league.GetMatchTeam(fixture.Team1Id);
            second = league.GetMatchTeam(fixture.Team2Id);
            var (player, opponent) = league.GetFpsLineups(fixture);
            names = new[] { PlayerNames(player), PlayerNames(opponent) };

            // The knife round is played over the selected map, before the live simulation starts.
            arena = LegacyOpeningScheduleView.Rect("Knife Arena", parent, Vector2.zero, Vector2.one);
            var battlefield = LegacyFpsBattlefield.AvailableMaps.Single(map => map.MapId == mapId);
            LegacyOpeningFpsSpectatorView.CreateBattlefield(arena, battlefield.TextureResourcePath);
            var hud = Resources.Load<GameObject>("UI/Club/fps_spectator");
            var board = Object.Instantiate(hud.transform.Find("GameScoreBoard"), arena, false);
            LegacyOpeningFpsPresentation.Badge(board, "clubicon1", first, league, named: false);
            LegacyOpeningFpsPresentation.Badge(board, "clubicon2", second, league, named: false);
            Label(board, "txt_team1").text = first.Name;
            Label(board, "txt_team2").text = second.Name;
            Label(board, "txt_team1Score").text = Label(board, "txt_team2Score").text = "0";
            Label(board, "txt_team1Side").text = Label(board, "txt_team2Side").text = "";
            Label(board, "txt_roundTime").text = Localize("刀局", "Knife round");

            root = LegacyOpeningFpsPresentation.Load("fps_knife_round", parent);
            root.name = "FPS Knife Round";
            root.AddComponent<CanvasGroup>().ignoreParentGroups = true;
            screen = (RectTransform)root.transform;
            report = (RectTransform)screen.Find("DaggerPanel");
            choices = (RectTransform)screen.Find("ChooseSidePanel");
            LegacyOpeningFpsPresentation.Badge(report, "clubicon1", first, league, named: false);
            LegacyOpeningFpsPresentation.Badge(report, "clubicon2", second, league, named: false);
            Label(report, "txt_team1").text = first.Name;
            Label(report, "txt_team2").text = second.Name;
            Label(report, "Title1").text = Localize("刀局", "Knife round");
            Label(report, "Title2").text = Localize("刀局事件", "Round events");
            scoreFirst = Label(report, "Score/Score1");
            scoreSecond = Label(report, "Score/Score2");
            scoreFirst.text = scoreSecond.text = "0";
            log = report.Find("TextMeshPro Text").GetComponent<TMP_Text>();
            log.text = Localize("刀局即将开始…\n", "Knife round starting…\n");
            log.raycastTarget = false;

            var ctNode = choices.Find("CT");
            var tNode = choices.Find("T");
            ct = ctNode.GetComponent<Button>();
            t = tNode.GetComponent<Button>();
            ctNode.GetComponentInChildren<Text>(true).text = CtLabel;
            tNode.GetComponentInChildren<Text>(true).text = TLabel;
            ctIcon = ctNode.Find("Normal").gameObject;
            tIcon = tNode.Find("Normal").gameObject;
            win = choices.Find("Win").gameObject;
            lose = choices.Find("Lose").gameObject;
            cover = choices.Find("Cover").gameObject;
            configureOpeningRound = choices.Find("Toggle").GetComponent<Toggle>();
            configureOpeningRound.gameObject.name = "Opening Round Settings";
            var setup = Label(configureOpeningRound.transform, "Label");
            setup.text = Localize("首回合开始前设置战术和采购", "Set tactics and buys before round 1");
            setup.resizeTextForBestFit = true;
            setup.resizeTextMinSize = 16;
            setup.resizeTextMaxSize = 22;
            configureOpeningRound.SetIsOnWithoutNotify(false);
            string setupPrompt = setup.text;
            configureOpeningRound.onValueChanged.AddListener(enabled =>
            {
                if (!enabled)
                {
                    OpeningTacticId = null;
                    setup.text = setupPrompt;
                }
            });
            choices.gameObject.SetActive(false);

            ct.onClick.AddListener(() => SelectSide(true));
            t.onClick.AddListener(() => SelectSide(false));
            start = choices.Find("Start").GetComponent<Button>();
            start.onClick.AddListener(() => BeginFinish(RevealDuration));
            counter = Label(start.transform, "Text");
            counter.text = StartLabel;
            compare = choices.Find("Btn_VS").GetComponent<Button>();
            Label(compare.transform, "Text").text = Localize("战术对比", "Compare tactics");
            compare.onClick.AddListener(() =>
            {
                if (phase != Phase.Choose)
                    return;
                counterStopped = true;
                // A comparison can open before the score panel finishes sliding off screen.
                report.gameObject.SetActive(false);
                counter.text = StartLabel;
                choices.gameObject.SetActive(false);
                LegacyOpeningFpsTacticComparison.ShowOpeningChoice(screen, league, first, second, mapId, firstOnDefense,
                    OpeningTacticId, option =>
                    {
                        if (option != null && option.IsDefense == firstOnDefense)
                        {
                            OpeningTacticId = option.Id;
                            configureOpeningRound.isOn = true;
                            setup.text = Localize($"首回合设置 · {option.Name}", $"Round 1 setup · {option.Name}");
                        }
                        choices.gameObject.SetActive(true);
                    });
            });
            audio = root.AddComponent<AudioSource>();
            audio.playOnAwake = false;
            strikeSound = Resources.Load<AudioClip>("Audio/knife_hit1");
            if (!Object.FindObjectsByType<AudioListener>(FindObjectsSortMode.None).Any(listener => listener.isActiveAndEnabled))
                root.AddComponent<AudioListener>();
            RenderPosition();
        }

        internal void Advance(float delta)
        {
            if (phase == Phase.Done || (phase == Phase.Choose && counterStopped) || delta <= 0f)
                return;
            // The loading overlay has closed by the first call to Advance.
            if (phase == Phase.Intro && remaining == IntroductionDuration)
                LegacyOpeningModalBackdrop.Show(screen, .9f);
            remaining -= delta;
            while (remaining <= 0f && phase != Phase.Done)
            {
                switch (phase)
                {
                    case Phase.Intro:
                        log.text += Localize("刀局开始。\n", "Knife round started.\n");
                        phase = Phase.Strikes;
                        remaining += knife.FirstStrikeDelay;
                        break;
                    case Phase.Strikes:
                        if (nextStrike < knife.Kills.Count)
                            DrawStrike(knife.Kills[nextStrike++]);
                        else
                        {
                            log.text += $"{Escape(knife.WinnerSide == 0 ? first.Name : second.Name)}" + Localize(" 获胜！", " wins!");
                            phase = Phase.Winner;
                            remaining += 1;
                        }
                        break;
                    case Phase.Winner:
                        RevealChoice();
                        phase = Phase.RevealChoice;
                        remaining += ChoiceRevealDuration;
                        break;
                    case Phase.RevealChoice:
                        start.interactable = compare.interactable = true;
                        phase = Phase.Choose;
                        remaining += ChoiceSeconds;
                        break;
                    case Phase.Choose:
                        BeginFinish(remaining + RevealDuration);
                        break;
                    case Phase.Closing:
                        phase = Phase.Done;
                        launch(firstOnDefense, configureOpeningRound.isOn);
                        return;
                }
            }
            if (phase == Phase.Choose)
                counter.text = $"{StartLabel}({Math.Max(0, Mathf.CeilToInt(remaining) - 1)})";
            RenderPosition();
        }

        internal void Dispose()
        {
            phase = Phase.Done;
            root.SetActive(false);
            arena.gameObject.SetActive(false);
            Object.Destroy(arena.gameObject);
            Object.Destroy(root);
        }

        private void DrawStrike(LegacyFpsKnifeRound.Kill strike)
        {
            int side = strike.Side;
            string icon = side == 0 ? CtKnife : TKnife;
            log.text += $"{Escape(names[side][strike.KillerSlot])}    <sprite name=\"{icon}\">   " +
                Escape(names[1 - side][strike.DeadSlot]) + Localize("。\n", ".\n");
            if (side == 0)
                scoreFirst.text = (++firstKills).ToString();
            else
                scoreSecond.text = (++secondKills).ToString();
            if (strikeSound != null)
                audio.PlayOneShot(strikeSound, .2f * LegacyTitleSettingsView.EffectVolume);
            remaining += strike.DelayAfter;
        }

        private void RevealChoice()
        {
            bool playerWon = knife.WinnerSide == 0;
            win.SetActive(playerWon);
            lose.SetActive(!playerWon);
            cover.SetActive(!playerWon);
            win.GetComponent<Text>().text = Localize("刀局获胜，请选边", "You won. Choose a side.");
            lose.GetComponent<Text>().text = Localize("对手赢得了刀局并选择了", "Opponent won and chose ") + (firstOnDefense ? TLabel : CtLabel);
            choices.gameObject.SetActive(true);
            SetSideButtons();
        }

        private void SelectSide(bool defense)
        {
            if (knife.WinnerSide != 0 || phase is not (Phase.RevealChoice or Phase.Choose))
                return;
            if (firstOnDefense != defense && OpeningTacticId.HasValue)
            {
                OpeningTacticId = null;
                Label(configureOpeningRound.transform, "Label").text = Localize("已换边 · 首回合重新选战术",
                    "Side changed · Choose again in round 1");
            }
            firstOnDefense = defense;
            SetSideButtons();
        }

        private void SetSideButtons()
        {
            ct.interactable = knife.WinnerSide == 0 && !firstOnDefense;
            t.interactable = knife.WinnerSide == 0 && firstOnDefense;
            // The original Normal images start transparent and fade in via animation.
            var selected = firstOnDefense ? ctIcon : tIcon;
            (firstOnDefense ? tIcon : ctIcon).SetActive(false);
            selected.SetActive(true);
            var image = selected.GetComponent<Image>();
            image.color = Color.white;
            image.canvasRenderer.SetAlpha(0f);
            image.CrossFadeAlpha(1f, .2f, true);
        }

        private void BeginFinish(float duration)
        {
            if (phase != Phase.Choose)
                return;
            phase = Phase.Closing;
            remaining = duration;
            ct.interactable = t.interactable = start.interactable = compare.interactable = configureOpeningRound.interactable = false;
            counter.text = StartLabel;
        }

        private void RenderPosition()
        {
            float screenX = phase == Phase.Intro
                ? Mathf.Lerp(-2000, 0, Mathf.SmoothStep(0, 1, (IntroductionDuration - remaining) / RevealDuration))
                : phase == Phase.Closing ? Mathf.Lerp(-2000, 0, Mathf.SmoothStep(0, 1, remaining / RevealDuration)) : 0;
            screen.anchoredPosition = new Vector2(screenX, 0);
            if (phase is Phase.RevealChoice or Phase.Choose)
            {
                float elapsed = ChoiceRevealDuration - remaining + (phase == Phase.Choose ? ChoiceSeconds : 0);
                report.anchoredPosition = new Vector2(Mathf.Lerp(0, -1400, elapsed / ScoreExitDuration), 0);
                choices.anchoredPosition = new Vector2(Mathf.Lerp(1400, 0, Mathf.SmoothStep(0, 1, elapsed / ChoiceRevealDuration)), 0);
            }
            else if (phase == Phase.Closing)
            {
                report.anchoredPosition = new Vector2(-1400, 0);
                choices.anchoredPosition = Vector2.zero;
            }
        }

        private static string[] PlayerNames(IReadOnlyList<LegacyOpeningLeague.LeagueMember> members) =>
            members.Select(member => member.Draft.PlayerIdentity.Nickname).ToArray();

        private static string Escape(string name) => name.Replace('<', '＜').Replace('>', '＞');
        private static Text Label(Transform parent, string path) => LegacyOpeningFpsPresentation.Label(parent, path);

    }
}
