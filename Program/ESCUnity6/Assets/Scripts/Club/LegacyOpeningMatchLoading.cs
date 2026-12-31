using System;
using UnityEngine;
using UnityEngine.UI;
using static ESportsClub.Club.LegacyTitleGameSettings;

namespace ESportsClub.Club
{
    // UILoadingMatch follows the draft. UIFinishMatch is the separate simulation/score panel.
    internal sealed class LegacyOpeningMatchLoading
    {
        private readonly GameObject root;
        private readonly RectTransform board;
        private readonly Slider progress;
        private readonly Image background;
        private float elapsed;

        private LegacyOpeningMatchLoading(Transform parent, Font font, LegacyOpeningLeague league,
            int first, int second, bool fps, int seed)
        {
            root = LegacyOpeningCareerMenu.Instantiate("UI/Club/match_loading", parent, "UILoadingMatch", font);
            root.transform.SetAsLastSibling();
            board = (RectTransform)root.transform.Find("GameBoard");
            board.anchoredPosition = new Vector2(0, 277);
            background = root.transform.Find("img_bg").GetComponent<Image>();
            background.raycastTarget = true;
            progress = board.Find("progress").GetComponent<Slider>();
            progress.interactable = false;
            progress.transition = Selectable.Transition.None;
            progress.SetValueWithoutNotify(0);
            Caption(board, "txt_vs", "VS");
            Caption(board, "txt_loading", Localize("载入比赛 …", "Loading match …"));
            var tip = Caption(board, "txt_hintInfo", LoadingTip(fps, seed));
            tip.horizontalOverflow = HorizontalWrapMode.Wrap;
            tip.verticalOverflow = VerticalWrapMode.Truncate;
            for (int side = 1; side <= 2; side++)
            {
                var team = league.GetMatchTeam(side == 1 ? first : second);
                var badge = LegacyClubBadgeView.BindOriginal(board.Find($"clubicon{side}"));
                badge.ShowFigure(team.BadgeFigure, league.IdentityEditConfig.Colors);
                Caption(board, $"txt_team{side}", team.Name);
            }
            LegacyOpeningModalBackdrop.Show(root.transform, .76f);
        }

        internal static LegacyOpeningMatchLoading Moba(Transform parent, Font font, LegacyOpeningLeague league,
            LegacyOpeningMobaMatchInput input)
        {
            var view = new LegacyOpeningMatchLoading(parent, font, league, input.Player.TeamId,
                input.Opponent.TeamId, false, input.Seed);
            for (int side = 1; side <= 2; side++)
            {
                var players = side == 1 ? input.Player.Starters : input.Opponent.Starters;
                for (int i = 0; i < 5; i++)
                    view.BindMember(side, i, players[i].Nickname, players[i].Figure, players[i].CustomFigure);
            }
            return view;
        }

        internal static LegacyOpeningMatchLoading Fps(Transform parent, Font font, LegacyOpeningLeague league,
            LegacyOpeningLeague.PlayerFixture fixture, int seed)
        {
            var (first, second) = league.GetFpsLineups(fixture);
            var view = new LegacyOpeningMatchLoading(parent, font, league, fixture.Team1Id, fixture.Team2Id, true, seed);
            for (int side = 1; side <= 2; side++)
            {
                var players = side == 1 ? first : second;
                for (int i = 0; i < 5; i++)
                {
                    var identity = players[i].Draft.PlayerIdentity;
                    view.BindMember(side, i, string.IsNullOrWhiteSpace(identity.Nickname) ? identity.Name : identity.Nickname,
                        identity.Figure, identity.CustomFigure);
                }
            }
            return view;
        }

        private void BindMember(int side, int index, string name, string figure, string custom)
        {
            var head = board.Find($"players_team{side}").GetChild(index).Find("Head");
            LegacyRosterFaceView.Bind(head).Show(figure, custom ?? "");
            FitMemberName(Caption(head, "name", name), false);
        }

        internal static void FitMemberName(Text label, bool simulating)
        {
            // The loading and simulation prefabs space portraits 136 and 115 units apart respectively.
            label.rectTransform.anchoredPosition = new Vector2(0, simulating ? -84 : -90);
            label.rectTransform.sizeDelta = new Vector2(simulating ? 110 : 128, 48);
            label.supportRichText = false;
            label.resizeTextForBestFit = true;
            label.resizeTextMinSize = 12;
            label.resizeTextMaxSize = 16;
            label.horizontalOverflow = HorizontalWrapMode.Wrap;
            label.verticalOverflow = VerticalWrapMode.Truncate;
            label.lineSpacing = .94f;
        }

        private static Text Caption(Transform parent, string path, string message)
        {
            var label = parent.Find(path).GetComponent<Text>();
            label.supportRichText = false;
            label.resizeTextForBestFit = true;
            label.resizeTextMinSize = 12;
            label.resizeTextMaxSize = Math.Max(15, label.fontSize);
            label.text = message;
            return label;
        }

        internal bool Advance(float delta)
        {
            if (elapsed >= .6f)
                return true;
            // Preserve the original progress stops. A long frame while constructing the lineup
            // must not consume the whole transition, nor advance the first knife exchange.
            elapsed += Mathf.Clamp(delta, 0, .1f);
            board.anchoredPosition = new Vector2(0, Mathf.MoveTowards(277, -180, elapsed * 1200));
            background.color = new Color(0, 0, 0, Mathf.Lerp(0, .55f, elapsed * 2));
            progress.SetValueWithoutNotify(elapsed switch
            {
                >= .6f => 1, >= .5f => .9f, >= .4f => .8f, >= .2f => .3f, >= .1f => .1f, _ => 0
            });
            return false;
        }

        internal void Close()
        {
            if (root == null)
                return;
            root.SetActive(false);
            UnityEngine.Object.Destroy(root);
        }

        internal static string LoadingTip(bool fps, int seed)
        {
            // Loading is presentational only. Never draw from the match simulation's RNG.
            var random = new System.Random(seed);
            if (!fps)
            {
                var tips = LegacyPlayerCareerLoadPanel.LoadingTips(true);
                return tips[random.Next(tips.Length)];
            }
            return random.Next(10) switch
            {
                0 => Localize("对手战术占优时，可以先用较弱的战术消耗对方。", "Against a stronger tactic, consider saving your best plan for a later round."),
                1 => Localize("战术强度按比例消耗。初始强度越高，单次损耗通常越大。", "Tactics lose a share of their strength. A stronger plan usually loses more each time."),
                2 => Localize("预计对手会打经济局时，可以考虑降低本回合的采购预算。", "Expect an enemy eco round? Consider spending less on equipment."),
                3 => Localize("总评落后时，也能靠战术和经济安排争取胜利。", "Tactics and smart spending can offset a lower team rating."),
                4 => Localize("枪械和选手特点都会影响交火结果。", "Weapons and individual player strengths can turn a firefight around."),
                5 => Localize("赢下刀局后，先比较攻守战术，再决定从哪边开局。", "Win the knife round? Compare both sides' tactics before choosing where to start."),
                6 => Localize("购买长枪前，先看清每名队员能负担的装备。", "Check each player's budget before calling for rifles."),
                7 => Localize("换边时经济和战术会重置。上半场最后一局可以考虑全力投入。", "Money and tactics reset at halftime. Consider spending freely in the last round of the half."),
                8 => Localize("平时训练能提高选手实力，每回合都能受益。", "Training improves player ability and can help in every round."),
                _ => Localize("集中训练一个战术有助于开局，均衡训练则能为后续回合保留更多选择。", "Specializing can help in the opener. Training several tactics gives you more options later.")
            };
        }
    }
}