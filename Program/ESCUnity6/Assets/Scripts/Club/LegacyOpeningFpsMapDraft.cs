using System;
using System.Collections.Generic;
using System.Linq;
using ESportsClub.Simulation;
using UnityEngine;
using UnityEngine.UI;

namespace ESportsClub.Club
{
    internal sealed class LegacyOpeningFpsMapDraft
    {
        private const int TurnCount = 4;
        private const int OpponentSeconds = 3;
        private static readonly Color SelectionText = new(.2827586f, 1, 0);
        private readonly GameObject root;
        private readonly CanvasGroup input;
        private readonly LegacyOpeningLeague league;
        private readonly LegacyOpeningLeague.LeagueTeam[] teams;
        private readonly LegacyFpsMapDefinition[] maps;
        private readonly Image[] orderBackgrounds = new Image[TurnCount];
        private readonly Text[] orderText = new Text[TurnCount];
        private readonly GameObject[] orderIndicators = new GameObject[TurnCount];
        private readonly MapCard[] cards;
        private readonly MapCard selected;
        private readonly Text message;
        private readonly Button skip, start;
        private readonly int firstSide;
        private readonly System.Random random;
        private readonly int[] usedBy;
        private GameObject comparison;
        private int turn, selectedIndex = -1;
        private float remaining;

        internal LegacyOpeningFpsMapDraft(Transform parent, LegacyOpeningLeague league,
            LegacyOpeningLeague.PlayerFixture fixture, int seed, Action<int> launch)
        {
            this.league = league;
            teams = new[] { league.GetMatchTeam(fixture.Team1Id), league.GetMatchTeam(fixture.Team2Id) };
            maps = LegacyFpsBattlefield.AvailableMaps.ToArray();
            if (fixture.BestOf != 1 || maps.Length < TurnCount)
                throw new InvalidOperationException("The original FPS BO1 map selection needs four or more maps.");
            random = new System.Random(seed);
            firstSide = random.Next(2);
            usedBy = Enumerable.Repeat(-1, maps.Length).ToArray();

            root = LegacyOpeningFpsPresentation.Load("fps_map_draft", parent);
            root.name = "FPS Map Draft";
            input = root.AddComponent<CanvasGroup>();
            input.ignoreParentGroups = true;
            var page = root.transform;
            LegacyOpeningFpsPresentation.Badge(page, "BlueTeam", teams[0], league);
            LegacyOpeningFpsPresentation.Badge(page, "RedTeam", teams[1], league);
            var (player, opponent) = league.GetFpsLineups(fixture);
            BindMembers(page.Find("Members1"), player);
            BindMembers(page.Find("Members2"), opponent);

            message = LegacyOpeningFpsPresentation.Label(page, "Msg");
            skip = page.Find("BtnPass").GetComponent<Button>();
            skip.onClick.AddListener(SkipRemaining);
            start = page.Find("BtnContinue").GetComponent<Button>();
            start.onClick.AddListener(() =>
            {
                if (comparison == null && selectedIndex >= 0)
                    launch(maps[selectedIndex].MapId);
            });

            var orderTemplate = page.Find("BanPick/Item");
            for (int i = 0; i < TurnCount; i++)
            {
                var item = i == 0 ? orderTemplate : UnityEngine.Object.Instantiate(orderTemplate, orderTemplate.parent, false);
                orderBackgrounds[i] = item.Find("Panel").GetComponent<Image>();
                orderText[i] = LegacyOpeningFpsPresentation.Label(item, "Panel/Text");
                orderText[i].text = i == TurnCount - 1 ? "选择" : "禁用";
                orderIndicators[i] = item.Find("Panel/Image").gameObject;
                item.Find("Panel/Random").gameObject.SetActive(false);
                LegacyOpeningFpsPresentation.Badge(item, "Panel/Team", teams[Side(i)], league, named: false);
                item.Find("Panel/Team").gameObject.SetActive(true);
            }

            var mapTemplate = page.Find("MapSelect/Content/Map");
            cards = new MapCard[maps.Length];
            for (int i = 0; i < maps.Length; i++)
            {
                int index = i;
                var item = i == 0 ? mapTemplate : UnityEngine.Object.Instantiate(mapTemplate, mapTemplate.parent, false);
                item.name = $"Map {maps[i].MapId}";
                cards[i] = new MapCard(item, isResult: false);
                cards[i].SetMap(maps[i]);
                cards[i].Ban.onClick.AddListener(() => Choose(index));
                cards[i].Pick.onClick.AddListener(() => Choose(index));
                cards[i].Compare.onClick.AddListener(() => CompareMap(maps[index].MapId));
                var ratings = league.FpsMatchTacticRatings(fixture, maps[i].MapId);
                cards[i].SetRatings(ratings.Where(rating => rating.side == 0).Sum(rating => rating.power),
                    ratings.Where(rating => rating.side == 1).Sum(rating => rating.power));
            }
            selected = new MapCard(page.Find("MapSelected/MapSelected"), isResult: true);

            // This copy of the icon explains the map-card button in the original legend.
            page.Find("btnVS").GetComponent<Button>().enabled = false;
            BeginTurn();
        }

        private bool Finished => turn == TurnCount;
        private bool PlayerTurn => !Finished && Side(turn) == 0;
        private bool Picking => turn == TurnCount - 1;
        private int Side(int index) => (firstSide + index) % 2;

        internal void Advance(float deltaTime)
        {
            if (comparison != null || Finished || PlayerTurn)
                return;
            remaining -= deltaTime;
            if (remaining <= 0)
                ChooseAutomatically();
            else
                UpdateMessage();
        }

        internal void Dispose()
        {
            if (comparison != null)
            {
                comparison.SetActive(false);
                UnityEngine.Object.Destroy(comparison);
            }
            root.SetActive(false);
            UnityEngine.Object.Destroy(root);
        }

        private void CompareMap(int mapId)
        {
            if (comparison != null)
                return;
            comparison = LegacyOpeningFpsTacticComparison.ShowBeforeMatch(root.transform.parent, league,
                teams[0], teams[1], mapId, firstOnDefense: true, () =>
                {
                    comparison = null;
                    input.interactable = true;
                    input.blocksRaycasts = true;
                });
            input.interactable = false;
            input.blocksRaycasts = false;
        }

        private void Choose(int index)
        {
            if (comparison == null && PlayerTurn && usedBy[index] < 0)
                Apply(index);
        }

        private void ChooseAutomatically()
        {
            int[] remainingMaps = Enumerable.Range(0, maps.Length).Where(index => usedBy[index] < 0).ToArray();
            Apply(remainingMaps[random.Next(remainingMaps.Length)]);
        }

        private void Apply(int index)
        {
            usedBy[index] = turn;
            if (Picking)
                selectedIndex = index;
            turn++;
            BeginTurn();
        }

        private void SkipRemaining()
        {
            while (comparison == null && !Finished)
                ChooseAutomatically();
        }

        private void BeginTurn()
        {
            remaining = OpponentSeconds;
            for (int i = 0; i < TurnCount; i++)
            {
                bool active = i == turn;
                bool pick = i == TurnCount - 1;
                orderText[i].color = active ? SelectionText : Color.white;
                orderIndicators[i].SetActive(active);
                orderBackgrounds[i].rectTransform.anchoredPosition = new Vector2(0, active ? 0 : -17);
                orderBackgrounds[i].color = pick
                    ? new Color32(21, 64, 154, active ? (byte)255 : (byte)128)
                    : new Color32(154, 21, 41, active ? (byte)255 : (byte)128);
            }
            for (int i = 0; i < cards.Length; i++)
            {
                int assigned = usedBy[i];
                bool available = assigned < 0;
                cards[i].ShowAssignment(available ? null : teams[Side(assigned)], league, assigned == TurnCount - 1);
                cards[i].Ban.gameObject.SetActive(available && PlayerTurn && !Picking);
                cards[i].Pick.gameObject.SetActive(available && PlayerTurn && Picking);
            }
            if (selectedIndex >= 0)
                selected.SetMap(maps[selectedIndex]);
            selected.ShowAssignment(Finished ? teams[Side(TurnCount - 1)] : null, league, Finished);

            start.gameObject.SetActive(Finished);
            skip.gameObject.SetActive(!Finished);
            UpdateMessage();
        }

        private void UpdateMessage() => message.text = Finished ? "地图选择结束，请开始游戏"
            : PlayerTurn ? (Picking ? "请选择比赛地图" : "请选择禁用地图")
            : $"{(Picking ? "对方正在选择比赛地图" : "对方正在选择禁用地图")}… 剩余时间 {Mathf.CeilToInt(remaining)}";

        private static void BindMembers(Transform parent, IReadOnlyList<LegacyOpeningLeague.LeagueMember> members)
        {
            var template = parent.Find("Member");
            for (int i = 0; i < members.Count; i++)
            {
                var item = i == 0 ? template : UnityEngine.Object.Instantiate(template, parent, false);
                var member = members[i].Draft;
                var head = item.Find("Head");
                head.GetComponent<LegacyRosterFaceView>().Show(member.PlayerIdentity.Figure, member.PlayerIdentity.CustomFigure);
                var label = head.GetComponentsInChildren<Text>(true)
                    .Single(text => text.name == "name" && text.gameObject.activeSelf);
                label.text = member.PlayerIdentity.Nickname;
                label.supportRichText = false;
                LegacyOpeningFpsPresentation.Label(head, "Position").text = LegacyOpeningFpsPresentation.RoleLabel(member.Positions[0]);
                head.Find("overall")?.gameObject.SetActive(false);
                if (item.TryGetComponent<Button>(out var button))
                    button.interactable = false;
            }
        }

        private sealed class MapCard
        {
            private readonly Transform root;
            private readonly Image image;
            private readonly Text label;
            private readonly GameObject badge, banned, picked, empty;
            internal Button Ban { get; }
            internal Button Pick { get; }
            internal Button Compare { get; }

            internal MapCard(Transform root, bool isResult)
            {
                this.root = root;
                image = root.Find("Image").GetComponent<Image>();
                label = LegacyOpeningFpsPresentation.Label(root, isResult ? "mapName" : "name");
                badge = root.Find("Team").gameObject;
                root.Find("Random").gameObject.SetActive(false);
                if (isResult)
                {
                    empty = root.Find("notSelect").gameObject;
                    return;
                }
                banned = root.Find("Ban").gameObject;
                picked = root.Find("Pick").gameObject;
                Ban = root.Find("btnBan").GetComponent<Button>();
                Pick = root.Find("btnPick").GetComponent<Button>();
                Compare = root.Find("btnVS").GetComponent<Button>();
            }

            internal void SetRatings(float player, float opponent)
            {
                LegacyOpeningFpsTacticControls.Scale(root.Find("MyOverall"), Mathf.Min(player, 10f) / 10f);
                LegacyOpeningFpsTacticControls.Scale(root.Find("OppOverall"), Mathf.Min(opponent, 10f) / 10f);
            }

            internal void SetMap(LegacyFpsMapDefinition map)
            {
                image.sprite = Resources.Load<Sprite>(map.TextureResourcePath);
                label.text = map.Name;
            }

            internal void ShowAssignment(LegacyOpeningLeague.LeagueTeam team, LegacyOpeningLeague league, bool isPicked)
            {
                badge.SetActive(team != null);
                if (team != null)
                    LegacyOpeningFpsPresentation.Badge(root, "Team", team, league, named: false);
                if (empty != null)
                {
                    empty.SetActive(team == null);
                    image.gameObject.SetActive(team != null);
                    label.gameObject.SetActive(team != null);
                }
                else
                {
                    banned.SetActive(team != null && !isPicked);
                    picked.SetActive(team != null && isPicked);
                }
            }
        }
    }
}
