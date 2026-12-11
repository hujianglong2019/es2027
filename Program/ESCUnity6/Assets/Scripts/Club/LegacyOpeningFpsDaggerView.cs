using System;
using System.Collections.Generic;
using System.Linq;
using ESportsClub.Simulation;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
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
        private const string StartLabel = "开始正式比赛";
        private const string CtLabel = "反恐精英";
        private const string TLabel = "恐怖分子";
        private const string CtKnife = "dagger-CT";
        private const string TKnife = "dagger-T";

        private enum Phase { Intro, Strikes, Winner, RevealChoice, Choose, Closing, Done }
        private readonly GameObject root, win, lose, cover;
        private readonly RectTransform screen, report, choices;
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
            Label(report, "Title1").text = "刀局";
            Label(report, "Title2").text = "刀局事件";
            scoreFirst = Label(report, "Score/Score1");
            scoreSecond = Label(report, "Score/Score2");
            scoreFirst.text = scoreSecond.text = "0";
            log = report.Find("TextMeshPro Text").GetComponent<TMP_Text>();
            log.text = "刀局即将开始…\n";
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
            configureOpeningRound.SetIsOnWithoutNotify(false);
            choices.gameObject.SetActive(false);

            ct.onClick.AddListener(() => SelectSide(true));
            t.onClick.AddListener(() => SelectSide(false));
            start = choices.Find("Start").GetComponent<Button>();
            start.onClick.AddListener(() => BeginFinish(RevealDuration));
            counter = Label(start.transform, "Text");
            counter.text = StartLabel;
            compare = choices.Find("Btn_VS").GetComponent<Button>();
            Label(compare.transform, "Text").text = "战术对比";
            compare.onClick.AddListener(() =>
            {
                if (phase != Phase.Choose)
                    return;
                counterStopped = true;
                counter.text = StartLabel;
                choices.gameObject.SetActive(false);
                LegacyOpeningFpsTacticComparison.ShowBeforeMatch(screen, league, first, second, mapId, firstOnDefense,
                    () => choices.gameObject.SetActive(true));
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
            remaining -= delta;
            while (remaining <= 0f && phase != Phase.Done)
            {
                switch (phase)
                {
                    case Phase.Intro:
                        log.text += "刀局开始。\n";
                        phase = Phase.Strikes;
                        remaining += knife.FirstStrikeDelay;
                        break;
                    case Phase.Strikes:
                        if (nextStrike < knife.Kills.Count)
                            DrawStrike(knife.Kills[nextStrike++]);
                        else
                        {
                            log.text += $"{Escape(knife.WinnerSide == 0 ? first.Name : second.Name)} 获胜！";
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
            Object.Destroy(root);
        }

        private void DrawStrike(LegacyFpsKnifeRound.Kill strike)
        {
            int side = strike.Side;
            string icon = side == 0 ? CtKnife : TKnife;
            log.text += $"{Escape(names[side][strike.KillerSlot])}    <sprite name=\"{icon}\">   " +
                $"{Escape(names[1 - side][strike.DeadSlot])}。\n";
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
            win.GetComponent<Text>().text = "刀局获胜，请选边";
            lose.GetComponent<Text>().text = $"对手赢得了刀局并选择了{(firstOnDefense ? TLabel : CtLabel)}";
            choices.gameObject.SetActive(true);
            SetSideButtons();
        }

        private void SelectSide(bool defense)
        {
            if (knife.WinnerSide != 0 || phase is not (Phase.RevealChoice or Phase.Choose))
                return;
            firstOnDefense = defense;
            SetSideButtons();
        }

        private void SetSideButtons()
        {
            ct.interactable = knife.WinnerSide == 0 && !firstOnDefense;
            t.interactable = knife.WinnerSide == 0 && firstOnDefense;
            ctIcon.SetActive(firstOnDefense);
            tIcon.SetActive(!firstOnDefense);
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
