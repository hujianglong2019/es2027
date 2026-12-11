using System;
using System.Globalization;
using System.Linq;
using ESportsClub.Simulation;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;
using Team = ESportsClub.Club.LegacyOpeningLeague.LeagueTeam;
using static ESportsClub.Club.LegacyOpeningFpsPresentation;

namespace ESportsClub.Club
{
    internal sealed class LegacyOpeningFpsTacticManagerView
    {
        private readonly LegacyOpeningLeague league;
        private readonly Action changed;
        private readonly Transform panel;
        private readonly Transform[] maps;
        private readonly Transform[][] tacticRows;
        private int selectedMap = 1;

        internal GameObject Root { get; }

        internal LegacyOpeningFpsTacticManagerView(Transform parent, LegacyOpeningLeague league, Action changed)
        {
            this.league = league;
            this.changed = changed;
            Root = Load("fps_tactic_manager", parent);
            Root.name = "FPS Tactic Manager";
            Root.transform.localPosition = Vector3.zero;
            panel = Root.transform.Find("Tactic");
            SetText(panel, "title", "地图战术");
            SetText(panel, "TacticExp/Title", "战术经验");
            SetText(panel, "CT_Overall/Name", "反恐精英战术总评");
            SetText(panel, "T_Overall/Name", "恐怖分子战术总评");
            panel.Find("btnAddCT").gameObject.SetActive(false);
            panel.Find("btnAddT").gameObject.SetActive(false);

            var mapScroll = panel.Find("Map/Scroll View");
            maps = LegacyOpeningFpsTacticControls.CreateRows(mapScroll, "MapItem", LegacyFpsBattlefield.AvailableMaps.Count);
            for (int index = 0; index < maps.Length; index++)
            {
                var definition = LegacyFpsBattlefield.AvailableMaps[index];
                var row = maps[index];
                row.name = "Tactic Map " + definition.MapId;
                row.Find("Map").GetComponent<Image>().sprite = Resources.Load<Sprite>(definition.TextureResourcePath);
                SetText(row, "Name", MapName(definition.MapId));
                row.GetComponent<Button>().onClick.AddListener(() =>
                {
                    selectedMap = definition.MapId;
                    Refresh();
                });
            }

            tacticRows = new[]
            {
                LegacyOpeningFpsTacticControls.CreateRows(panel.Find("TacticsCT"), "Item", 5),
                LegacyOpeningFpsTacticControls.CreateRows(panel.Find("TacticsT"), "Item", 5)
            };
            BindLineup();
            Refresh();
        }

        internal void Refresh()
        {
            int exp = league.FpsTactics.Experience(selectedMap);
            SetText(panel, "TacticExp/text_value", exp.ToString(CultureInfo.InvariantCulture) + "EXP");
            LegacyOpeningFpsTacticControls.Scale(panel.Find("TacticExp/EXP/CurrentExp"), Mathf.Min(1f, exp / 10000f));
            for (int index = 0; index < maps.Length; index++)
                maps[index].GetComponent<Button>().interactable = LegacyFpsBattlefield.AvailableMaps[index].MapId != selectedMap;

            for (int side = 0; side < tacticRows.Length; side++)
            {
                bool defense = side == 0;
                var options = LegacyOpeningFpsTactics.ForMap(selectedMap).Where(tactic => tactic.IsDefense == defense).ToArray();
                float total = 0;
                for (int index = 0; index < tacticRows[side].Length; index++)
                {
                    var row = tacticRows[side][index];
                    row.gameObject.SetActive(index < options.Length);
                    if (index >= options.Length)
                        continue;
                    var option = options[index];
                    row.name = "Tactic Rating " + option.Id;
                    float power = league.FpsTacticPower(league.PlayerTeam, selectedMap, option.Id);
                    total += power;
                    SetText(row, "Name", option.Name);
                    SetText(row, "Image/Text", LegacyOpeningFpsTacticControls.Points(power));
                    LegacyOpeningFpsTacticControls.Scale(row.Find("Image/power"), power);
                    var upgrade = row.Find("Btn_Levelup").GetComponent<Button>();
                    int cost = LegacyOpeningFpsTactics.NextPointCost(power);
                    SetText(row, "Btn_Levelup/Text", "提升");
                    SetText(row, "Btn_Levelup/Text_NeedExp", cost.ToString(CultureInfo.InvariantCulture) + "EXP");
                    upgrade.interactable = exp > cost;
                    upgrade.onClick.RemoveAllListeners();
                    upgrade.onClick.AddListener(() =>
                    {
                        if (!league.ImproveFpsTactic(selectedMap, option.Id))
                            return;
                        Refresh();
                        changed?.Invoke();
                    });
                }
                var overall = panel.Find(defense ? "CT_Overall/Image" : "T_Overall/Image");
                SetText(overall, "Text", ((int)(total * 100)).ToString(CultureInfo.InvariantCulture));
                LegacyOpeningFpsTacticControls.Scale(overall.Find("power"), total / options.Length);
            }
        }

        private void BindLineup()
        {
            var lineup = Root.transform.Find("LineUp");
            SetText(lineup, "title", "首发阵容");
            lineup.Find("positionDebuffer").gameObject.SetActive(false);
            lineup.Find("Scroll View/playerSelect").gameObject.SetActive(false);
            lineup.Find("Scroll View/Viewport/Select").gameObject.SetActive(false);
            var scroll = lineup.Find("Scroll View");
            var members = league.PlayerTeam.Members.Take(5).ToArray();
            var rows = LegacyOpeningFpsTacticControls.CreateRows(scroll, "0", members.Length);
            for (int index = 0; index < rows.Length; index++)
            {
                var row = rows[index];
                var draft = members[index].Draft;
                row.Find("positionDebuffer").gameObject.SetActive(false);
                row.Find("selected").gameObject.SetActive(false);
                SetText(row, "name/nickName", draft.PlayerIdentity.Nickname);
                SetText(row, "0/position", RoleLabel(draft.Positions[0]));
                SetText(row, "t1/index", (index + 1).ToString(CultureInfo.InvariantCulture));
                var head = row.Find("Head");
                var identity = draft.PlayerIdentity;
                bool custom = !string.IsNullOrEmpty(identity.CustomFigure);
                var face = custom ? default : LegacyRosterPortraits.ResolveFace(identity.Figure);
                SetImage("head", custom ? LegacyRosterPortraits.ResolvePlayer(identity.CustomFigure) : face.Head);
                SetImage("hair", custom ? null : face.Hair);
                SetImage("glass", custom ? null : face.Glasses);
                SetImage("bread", custom ? null : face.Beard);
                if (!custom)
                {
                    AddEyeLayer("Eyebrow", face.Brows, 2);
                    AddEyeLayer("Eyes", face.Eyes, 3);
                }

                void AddEyeLayer(string layer, Sprite sprite, int sibling)
                {
                    var image = Object.Instantiate(head.Find("glass").GetComponent<Image>(), head, false);
                    image.name = layer;
                    image.rectTransform.localScale = Vector3.one;
                    image.transform.SetSiblingIndex(sibling);
                    image.sprite = sprite;
                    image.enabled = sprite != null;
                }

                void SetImage(string layer, Sprite sprite)
                {
                    var image = head.Find(layer).GetComponent<Image>();
                    image.sprite = sprite;
                    image.enabled = sprite != null;
                }
            }
        }

        private static string MapName(int map) => map switch
        {
            1 => "Dust2", 2 => "Cache", 3 => "Mirage", 4 => "Train", _ => "Inferno"
        };

        private static void SetText(Transform parent, string path, string value) => Label(parent, path).text = value;
    }

    internal static class LegacyOpeningFpsTacticControls
    {
        internal static Transform[] CreateRows(Transform scroll, string templateName, int count)
        {
            var content = scroll.Find("Viewport/Content");
            var template = content.Find(templateName);
            template.gameObject.SetActive(false);
            var rows = new Transform[count];
            for (int index = 0; index < count; index++)
            {
                var row = Object.Instantiate(template, content, false);
                row.gameObject.SetActive(true);
                rows[index] = row;
            }
            return rows;
        }

        internal static string Points(float power) => (power * 100).ToString("F0", CultureInfo.InvariantCulture);

        internal static void Scale(Transform bar, float power) => bar.localScale = new Vector3(power, 1, 1);

        internal static void ShowEffect(Transform effect, bool defense, float total, float current)
        {
            Scale(effect.Find("TotalValue"), total);
            var bar = effect.Find("CurrentValue").GetComponent<Image>();
            Scale(bar.transform, current);
            bar.color = defense ? new Color32(82, 125, 202, 255) : new Color32(214, 83, 71, 255);
            Label(effect, "Text").text = Points(current);
        }
    }

    internal static class LegacyOpeningFpsTacticComparison
    {
        internal static void Show(Transform parent, LegacyOpeningLeague league, Team first, Team second,
            LegacyFpsMatchSimulation simulation, Action closed)
        {
            var root = Load("fps_tactic_comparison", parent);
            root.name = "FPS Tactic Comparison";
            root.transform.SetAsLastSibling();
            var panel = root.transform;
            var options = LegacyOpeningFpsTactics.ForMap(simulation.Battlefield.MapId);
            var teams = new[] { first, second };
            string[] summary = { "TacticOverAll", "TacticOverAll (1)", "TacticOverAll (2)" };
            for (int index = 0; index < teams.Length; index++)
            {
                int side = index;
                int number = side + 1;
                var header = panel.Find($"GameScoreBoard/Team{number}");
                Badge(header, "clubicon1", teams[side], league, named: false);
                Label(header, "name").text = teams[side].Name;
                var rows = LegacyOpeningFpsTacticControls.CreateRows(panel.Find($"TacticScroll View {number}"), "Item_Tactic", 5);
                string suffix = number == 1 ? "" : "2";
                var ct = panel.Find("Button_CT" + suffix).GetComponent<Button>();
                var t = panel.Find("Button_T" + suffix).GetComponent<Button>();
                ct.onClick.AddListener(() => FillRows(true));
                t.onClick.AddListener(() => FillRows(false));
                FillRows(simulation.IsNextRoundDefense(side));

                for (int group = 0; group < summary.Length; group++)
                {
                    var scoped = options.Where(option => group == 0 || option.IsDefense == ((group == 1) == (side == 0))).ToArray();
                    var bar = panel.Find(summary[group]);
                    float total = scoped.Sum(option => Power(option.Id));
                    float current = scoped.Sum(option => Current(option.Id));
                    LegacyOpeningFpsTacticControls.Scale(bar.Find($"team{number}_all"), total / 10f);
                    LegacyOpeningFpsTacticControls.Scale(bar.Find($"team{number}"), current / 10f);
                    Label(bar, $"team{number}_value").text = ((int)(current * 100)).ToString(CultureInfo.InvariantCulture);
                }

                float Power(int tactic) => league.FpsTacticPower(teams[side], simulation.Battlefield.MapId, tactic);
                float Current(int tactic) => simulation.GetCurrentTacticPower(side, tactic) ?? Power(tactic);

                void FillRows(bool defense)
                {
                    ct.interactable = !defense;
                    t.interactable = defense;
                    var sideOptions = options.Where(option => option.IsDefense == defense).ToArray();
                    for (int rowIndex = 0; rowIndex < rows.Length; rowIndex++)
                    {
                        var row = rows[rowIndex];
                        row.gameObject.SetActive(rowIndex < sideOptions.Length);
                        if (rowIndex >= sideOptions.Length)
                            continue;
                        var option = sideOptions[rowIndex];
                        Label(row, "Text").text = option.Name;
                        LegacyOpeningFpsTacticControls.ShowEffect(row.Find("Effect"), defense, Power(option.Id), Current(option.Id));
                    }
                }
            }

            Label(panel, "Btn_Finish/Text").text = "确定";
            panel.Find("Btn_Finish").GetComponent<Button>().onClick.AddListener(() =>
            {
                root.SetActive(false);
                Object.Destroy(root);
                closed();
            });
        }
    }
}
