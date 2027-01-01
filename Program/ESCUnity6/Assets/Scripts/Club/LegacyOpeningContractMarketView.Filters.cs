using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using static ESportsClub.Club.LegacyTitleGameSettings;
using UnityEngine;
using UnityEngine.UI;
using Comparison = ESportsClub.Club.LegacyOpeningContractMarket.Comparison;
using FilterKind = ESportsClub.Club.LegacyOpeningContractMarket.FilterKind;
using MarketCondition = ESportsClub.Club.LegacyOpeningContractMarket.MarketCondition;
using Object = UnityEngine.Object;

namespace ESportsClub.Club
{
    internal sealed partial class LegacyOpeningContractMarketView
    {
        private const int FilterPageSize = 5;

        private static readonly string[] EnglishFilters = { "Position", "Age", "Nation", "Value", "Ability", "League", "Contract" };
        private static readonly string[] EnglishComparisons = { "Is", "Is not", "At least", "At most", "Between", "Outside" };
        private static readonly string[] EnglishFpsAbilities = { "Aim", "Agility", "Awareness", "Reaction", "Tactics" };
        private static readonly string[] EnglishMobaAbilities = { "Laning", "Teamfights", "Last hitting", "Awareness", "Judgment" };
        private static string[] FilterNames => English ? EnglishFilters : ChineseFilters;
        private static string[] ComparisonNames => English ? EnglishComparisons : ChineseComparisons;
        private static readonly string[] ChineseFilters = { "位置", "年龄", "国籍", "身价", "能力", "联赛", "合同状态" };
        private static readonly string[] ChineseComparisons = { "等于", "不等于", "至少", "至多", "介于", "不在区间" };
        private static readonly Comparison[] ChoiceComparisons = { Comparison.Equal, Comparison.Unequal };
        private static readonly Comparison[] NumberComparisons = { Comparison.AtLeast, Comparison.AtMost, Comparison.Between, Comparison.Outside };
        private static readonly Comparison[] AgeComparisons = { Comparison.Equal, Comparison.Unequal, Comparison.AtLeast,
            Comparison.AtMost, Comparison.Between, Comparison.Outside };
        private static readonly string[] MobaPositions = { "Top", "Jungle", "Mid", "Adc", "Support" };
        private static readonly string[] FpsPositions = { "EntryFragger", "Support", "Lurker", "IGL", "Sniper" };
        private static readonly string[] MobaPositionLabels = { "上单", "打野", "中单", "ADC", "辅助" };
        private static readonly string[] MobaAbilityLabels = { "对线", "团战", "补刀", "意识", "判断" };
        private static readonly string[] FpsAbilityLabels = { "枪法", "身法", "意识", "反应", "战术能力" };

        private readonly Button filterButton;
        private readonly Text filterStatus;
        private readonly List<MarketCondition> draftFilters = new();
        private RectTransform filterDialog, filterRows, filterPanel, filterStrip, menuDismiss;
        private Text filterHeading;
        private readonly List<(Text Label, FilterKind Kind, int Ability)> filterShortcuts = new();
        private Dictionary<int, LegacyOpeningConfig> filterDivisions;
        private Transform filterItem;
        private Dropdown filterKind, filterComparison, filterOption, filterRegion, filterJoin;
        private string[] regionKeys = Array.Empty<string>();
        private InputField filterFirst, filterLast;
        private Text filterError, filterUnit, filterPageText, filterSaveText;
        private Button previousFilterPage, nextFilterPage;
        private (string Key, string Label)[] editorOptions;
        private LegacyCurrency editorCurrency;
        private int filterPage, editingFilter;
        private bool editorChanged;
        private Action returnToFreeMarket;
        private bool FreeAgentEditor => returnToFreeMarket != null;
        private Button searchFreeAgents, filterFavourites;
        private bool draftFollowed;
        private Text sharedFilterHint;
        internal Action<bool> FreeAgentSearchRequested { get; set; }
        private Action refreshFilterCaptions;

        private bool IsFps => league.GameType == LegacyOpeningConfig.Game.FPS;

        private string PositionLabel(string position)
        {
            if (IsFps)
                return LegacyOpeningFpsPresentation.RoleLabel(position);
            int index = Array.IndexOf(MobaPositions, position);
            return index >= 0 ? LegacyTitleGameSettings.Position(position, MobaPositionLabels[index]) : position;
        }

        internal void ShowFreeAgentFilters(LegacyOpeningLeague state, DateTime today, bool followed, Action onClose)
        {
            league = state;
            date = today.Date;
            renewing = false;
            returnToFreeMarket = onClose;
            followedOnly = followed;
            panel.gameObject.SetActive(false);
            root.SetAsLastSibling();
            root.gameObject.SetActive(true);
            OpenFilters();
        }

        private void OpenFilters()
        {
            if (filterDialog == null)
                BuildFilters();
            refreshFilterCaptions();
            filterDivisions = league.TransferDivisions().ToDictionary(division => division.LeagueId);
            var size = root.rect.size;
            filterPanel.localScale = Vector3.one * (size.x > 0 && size.y > 0 ? Mathf.Min(1, size.x / 1120f, size.y / 728f) : 1);
            if (!FreeAgentEditor)
                offerControls.interactable = false;
            draftFollowed = renewing ? followedSquad : followedOnly;
            filterFavourites.name = renewing ? "Followed Squad Only" : "Followed Free Agents Only";
            filterFavourites.gameObject.SetActive(FreeAgentEditor || renewing);
            filterFavourites.GetComponentInChildren<Text>(true).text = Localize("只看关注", "Followed only");
            filterFavourites.transform.Find("Background/Checkmark").gameObject.SetActive(draftFollowed);
            searchFreeAgents.gameObject.SetActive(!renewing && !FreeAgentEditor && FreeAgentSearchRequested != null);
            searchFreeAgents.GetComponentInChildren<Text>(true).text = followedOnly
                ? Localize("查已关注的自由选手", "Find followed free agents") : Localize("搜索自由选手", "Find free agents");
            sharedFilterHint.text = renewing
                ? Localize("与转会市场共用条件。只搜索本队在约选手。", "Shared market rules. Only your squad is searched.")
                : Localize("转会市场与本队共用条件。自由选手不属于任何联赛。",
                    "Rules are shared with your squad. Free agents have no league.");
            filterHeading.text = renewing ? Localize("筛选本队选手", "Filter squad members") : FreeAgentEditor
                ? Localize("筛选自由选手", "Filter free agents")
                : followedOnly
                ? Localize("筛选已关注的选手", "Filter followed players") : includeUnlisted
                ? Localize("筛选所有选手", "Filter all players") : directOffers
                ? Localize("未挂牌转会筛选", "Filter unlisted players") : Localize("挂牌转会筛选", "Filter listed players");
            filterStrip.Find("title").GetComponent<Text>().text = Localize("条件", "Conditions");
            filterStrip.Find("title2").GetComponent<Text>().text = Localize("选手能力", "Player abilities");
            filterStrip.Find("Clear Listed Transfer Filters/Text").GetComponent<Text>().text = Localize("重置条件", "Reset filters");
            filterStrip.Find("Apply Listed Transfer Filters/Text").GetComponent<Text>().text = Localize("搜索选手", "Search players");
            foreach (var (label, kind, ability) in filterShortcuts)
                label.text = ability < 0 ? FilterNames[(int)kind] : AbilityNames[ability];
            HideFilterMenus();
            SetDropdown(filterKind, FilterNames, 0);
            SetDropdown(filterJoin, new[] { Localize("同时满足", "AND"), Localize("满足其一", "OR") }, 0);
            draftFilters.Clear();
            draftFilters.AddRange(league.ContractMarket.CaptureFilters());
            filterPage = 0;
            EditCondition(-1);
            filterDialog.SetAsLastSibling();
            filterDialog.gameObject.SetActive(true);
            filterKind.Select();
        }

        private void BuildFilters()
        {
            filterDialog = Rect("Listed Transfer Filters", root, 0, 0, 1, 1);
            Tint(filterDialog, new Color(0.025f, 0.035f, 0.06f, 0.92f));
            var body = filterPanel = LegacyOpeningFreeMarketView.ComparisonShell("Listed Transfer Filter Panel", filterDialog, root, font);
            body.Find("TabsBg").gameObject.SetActive(false);
            LegacyOpeningCareerMenu.Bind(body, "Btn_Close", "Dismiss Listed Transfer Filters", CloseFilters);
            filterHeading = body.Find("Title/Text").GetComponent<Text>();
            filterHeading.name = "Filter Heading";
            LegacyOpeningFreeMarketView.FitLabels(body);
            FilterAction("New Listed Transfer Condition", body, "新条件", () => { if (CommitEditor()) EditCondition(-1); }, 0.04f, 0.35f, 0.22f, 0.42f);
            filterRows = Rect("Listed Transfer Conditions", body, 0.04f, 0.44f, 0.96f, 0.82f);
            previousFilterPage = FilterAction("Previous Filter Page", body, "上一页", () => ChangeFilterPage(-1), 0.62f, 0.35f, 0.73f, 0.42f);
            filterPageText = Label("Filter Pages", body, "", 16, 0.74f, 0.35f, 0.84f, 0.42f, TextAnchor.MiddleCenter);
            nextFilterPage = FilterAction("Next Filter Page", body, "下一页", () => ChangeFilterPage(1), 0.85f, 0.35f, 0.96f, 0.42f);
            // The same item is available when the full transfer market hasn't been opened (squad and free agents).
            filterItem = Resources.Load<GameObject>("UI/Club/player_market").transform
                .Find("Filter/Scroll View").GetComponent<ScrollRect>().content.GetChild(0);
            filterKind = FilterDropdown(body, "FilterType", "Listed Filter Kind", 0.04f, 0.225f, 0.17f, 0.30f, FilterNames);
            filterComparison = FilterDropdown(body, "FilterOperate", "Listed Filter Comparison", 0.18f, 0.225f, 0.32f, 0.30f);
            filterOption = FilterDropdown(body, "Content_Text/string_Dropdown1", "Listed Filter Option", 0.33f, 0.225f, 0.54f, 0.30f);
            filterRegion = FilterDropdown(body, "Content_Text/string_Dropdown2", "Listed Filter Region", 0.55f, 0.225f, 0.76f, 0.30f);
            filterFirst = FilterInput(body, "Content_Text/Content_InputField1", "Listed Filter First", 0.55f, 0.65f);
            filterLast = FilterInput(body, "Content_Text/Content_InputField2", "Listed Filter Last", 0.66f, 0.76f);
            filterJoin = FilterDropdown(body, "AndOr", "Listed Filter Join", 0.40f, 0.35f, 0.60f, 0.42f, "同时满足", "满足其一");
            filterSaveText = FilterAction("Save Listed Transfer Condition", body, Localize("添加条件", "Add rule"), () =>
            {
                editorChanged = true;
                if (CommitEditor())
                    EditCondition(-1);
            }, 0.78f, 0.225f, 0.96f, 0.30f, true).GetComponentInChildren<Text>();
            filterUnit = Label("Listed Filter Unit", body, "", 15, 0.04f, 0.16f, 0.96f, 0.21f);
            filterError = Label("Listed Filter Error", body, "", 16, 0.04f, 0.10f, 0.70f, 0.15f);
            FilterAction("Cancel Listed Transfer Filters", body, "取消", CloseFilters, 0.78f, 0.025f, 0.96f, 0.095f);
            sharedFilterHint = Label("Shared Market Filters", body, "", 16, .04f, .025f, .515f, .095f);
            searchFreeAgents = FilterAction("Search Free Agents With Filters", body, "", () =>
            {
                HideFilterMenus();
                if (CommitEditor()) ApplyFilters(findFreeAgents: true);
            }, .525f, .025f, .765f, .095f);
            var favourites = (RectTransform)LegacyOpeningCareerMenu.Instantiate("UI/Club/market_favourites", body,
                "Followed Free Agents Only", font).transform;
            favourites.anchorMin = new Vector2(.54f, .035f);
            favourites.anchorMax = new Vector2(.75f, .085f);
            favourites.offsetMin = favourites.offsetMax = Vector2.zero;
            LegacyOpeningFreeMarketView.FitLabels(favourites);
            filterFavourites = favourites.GetComponent<Button>();
            filterFavourites.onClick.AddListener(() =>
            {
                draftFollowed = !draftFollowed;
                favourites.Find("Background/Checkmark").gameObject.SetActive(draftFollowed);
            });
            BuildFilterStrip(body);
            refreshFilterCaptions = BindCaptions(filterDialog.gameObject);
            filterKind.onValueChanged.AddListener(_ => { SetConditionFields(null); MarkEdited(); });
            filterComparison.onValueChanged.AddListener(_ => { RefreshNumericFields(); MarkEdited(); });
            filterOption.onValueChanged.AddListener(_ => { SetRegions(null); RefreshNumericFields(); MarkEdited(); });
            filterRegion.onValueChanged.AddListener(_ => { RefreshNumericFields(); MarkEdited(); });
            filterJoin.onValueChanged.AddListener(_ => MarkEdited());
            filterFirst.onValueChanged.AddListener(_ => MarkEdited());
            filterLast.onValueChanged.AddListener(_ => MarkEdited());
        }

        private string[] AbilityNames => IsFps ? (English ? EnglishFpsAbilities : FpsAbilityLabels) :
            (English ? EnglishMobaAbilities : MobaAbilityLabels);

        // UITransfers/PlayerMarket/Filter/condition. Reuse both original menus and their
        // hidden row templates. Selecting a shortcut opens the existing ordered rule editor.
        private void BuildFilterStrip(RectTransform body)
        {
            menuDismiss = Rect("Dismiss Filter Menus", body, 0, 0, 1, 1);
            var shade = Tint(menuDismiss, Color.clear);
            var dismiss = menuDismiss.gameObject.AddComponent<Button>();
            dismiss.targetGraphic = shade;
            dismiss.onClick.AddListener(HideFilterMenus);
            filterStrip = (RectTransform)LegacyOpeningCareerMenu.Instantiate("UI/Club/market_filter_conditions",
                body, "Market Filter Conditions", font).transform;
            filterStrip.anchoredPosition = new Vector2(-523, -72);
            LegacyOpeningCareerMenu.Bind(filterStrip, "btnReset", "Clear Listed Transfer Filters", () =>
            {
                draftFilters.Clear();
                if (FreeAgentEditor || renewing)
                    draftFollowed = false;
                ApplyFilters();
            });
            LegacyOpeningCareerMenu.Bind(filterStrip, "btnSearch", "Apply Listed Transfer Filters", () =>
            {
                HideFilterMenus();
                if (CommitEditor()) ApplyFilters();
            });
            void Menu(string path, bool abilities)
            {
                var list = filterStrip.Find(path + "/Scroll View").GetComponent<ScrollRect>();
                var template = list.content.Find("Item").GetComponent<Button>();
                LegacyOpeningCareerMenu.Bind(filterStrip, path, path, () =>
                {
                    bool open = !list.gameObject.activeSelf;
                    HideFilterMenus();
                    list.gameObject.SetActive(open);
                    menuDismiss.gameObject.SetActive(open);
                });
                void Add(FilterKind kind, int ability)
                {
                    var item = Object.Instantiate(template, list.content, false);
                    item.name = ability < 0 ? "Market Condition " + kind : "Market Ability " + ability;
                    filterShortcuts.Add((item.transform.Find("year").GetComponent<Text>(), kind, ability));
                    item.onClick.AddListener(() =>
                    {
                        HideFilterMenus();
                        if (!CommitEditor()) return;
                        EditCondition(-1);
                        filterKind.value = (int)kind;
                        if (ability >= 0) filterOption.value = ability;
                        MarkEdited();
                        if (filterOption.gameObject.activeSelf) filterOption.Select();
                        else filterFirst.Select();
                    });
                    item.gameObject.SetActive(true);
                }
                if (abilities)
                    for (int i = 0; i < AbilityNames.Length; i++) Add(FilterKind.Ability, i);
                else
                    foreach (FilterKind kind in Enum.GetValues(typeof(FilterKind)))
                        if (kind != FilterKind.Ability) Add(kind, -1);
            }
            Menu("condition", false);
            Menu("attribute", true);
            LegacyOpeningFreeMarketView.FitLabels(filterStrip);
        }

        private void HideFilterMenus()
        {
            filterStrip.Find("condition/Scroll View").gameObject.SetActive(false);
            filterStrip.Find("attribute/Scroll View").gameObject.SetActive(false);
            menuDismiss.gameObject.SetActive(false);
        }

        private Button FilterAction(string name, RectTransform panel, string caption, Action click,
            float left, float bottom, float right, float top, bool primary = false)
        {
            var button = LegacyOpeningFreeMarketView.FilterAction(panel, font, primary ? "btnSearch" : "btnReset",
                name, left, right, click);
            FitMarketRow((RectTransform)button.transform, left, bottom, right, top);
            button.GetComponentInChildren<Text>().text = caption;
            return button;
        }

        private Dropdown FilterDropdown(RectTransform parent, string path, string name, float left, float bottom,
            float right, float top, params string[] options)
        {
            var control = Object.Instantiate(filterItem.Find(path).GetComponent<Dropdown>(), parent, false);
            control.name = name;
            FitMarketRow((RectTransform)control.transform, left, bottom, right, top);
            control.captionText.raycastTarget = false;
            control.GetComponent<Image>().raycastTarget = true;
            foreach (var label in control.GetComponentsInChildren<Text>(true))
            {
                label.font = font;
                label.fontSize = label.resizeTextMaxSize = 16;
                label.resizeTextForBestFit = true;
                label.resizeTextMinSize = 12;
            }
            EnableMarketOptions(control);
            SetDropdown(control, options, 0);
            return control;
        }

        private static void EnableMarketOptions(Dropdown control)
        {
            // Some imported option backgrounds are disabled and others are inactive.
            // The non-interactive label alone cannot carry a click to the Toggle.
            var item = control.itemText.transform.parent.GetComponent<Toggle>();
            var face = item.transform.Find("Item Background").GetComponent<Image>();
            face.gameObject.SetActive(true);
            face.enabled = face.raycastTarget = true;
            face.color = new Color32(38, 43, 58, 255);
            item.targetGraphic = face;
            control.itemText.raycastTarget = false;

            var cell = (RectTransform)item.transform;
            float rowHeight = cell.rect.height;
            float padding = Mathf.Max(0, ((RectTransform)cell.parent).rect.height - rowHeight);
            int rows = Mathf.RoundToInt((control.template.rect.height - padding) / rowHeight);
            control.template.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, padding + Mathf.Max(1, rows) * rowHeight);
        }

        private static void SetDropdown(Dropdown control, IEnumerable<string> options, int selected)
        {
            control.ClearOptions();
            control.AddOptions(options.ToList());
            control.SetValueWithoutNotify(Math.Max(0, selected));
            control.RefreshShownValue();
        }

        private InputField FilterInput(RectTransform parent, string path, string name, float left, float right)
        {
            var input = Object.Instantiate(filterItem.Find(path).GetComponent<InputField>(), parent, false);
            input.name = name;
            FitMarketRow((RectTransform)input.transform, left, .225f, right, .30f);
            input.contentType = InputField.ContentType.IntegerNumber;
            input.characterLimit = 18;
            input.GetComponent<Image>().raycastTarget = true;
            input.textComponent.font = font;
            input.textComponent.raycastTarget = false;
            input.textComponent.supportRichText = false;
            input.textComponent.alignment = TextAnchor.MiddleCenter;
            if (input.placeholder != null) input.placeholder.gameObject.SetActive(false);
            return input;
        }

        private void EditCondition(int index)
        {
            editingFilter = index;
            var condition = index >= 0 ? draftFilters[index] : null;
            filterKind.SetValueWithoutNotify((int)(condition?.Kind ?? FilterKind.Position));
            filterJoin.SetValueWithoutNotify(condition?.Or == true ? 1 : 0);
            filterJoin.interactable = index != 0 && draftFilters.Count != 0;
            filterSaveText.text = condition == null ? Localize("添加条件", "Add rule") : Localize("更新条件", "Update");
            SetConditionFields(condition);
            editorChanged = false;
            filterError.text = "";
            DrawConditions();
        }

        private void SetConditionFields(MarketCondition condition)
        {
            var kind = (FilterKind)filterKind.value;
            var comparisons = Comparisons(kind);
            SetDropdown(filterComparison, comparisons.Select(value => ComparisonNames[(int)value]),
                Array.IndexOf(comparisons, condition?.Compare ?? comparisons[0]));
            editorOptions = Options(kind);
            if (condition?.Option != null && !editorOptions.Any(item => item.Key == condition.Option))
                editorOptions = editorOptions.Append((condition.Option, condition.Label)).ToArray();
            SetDropdown(filterOption, editorOptions.Select(option => OptionLabel(kind, option.Key, option.Label)),
                Array.FindIndex(editorOptions, option => option.Key == (condition?.Option ??
                    (FreeAgentEditor && kind == FilterKind.Contract ? "FreeAgent" : null))));
            filterOption.gameObject.SetActive(editorOptions.Length != 0);
            var optionBox = (RectTransform)filterOption.transform;
            optionBox.anchorMax = new Vector2(kind == FilterKind.League ? 0.76f : 0.54f, optionBox.anchorMax.y);
            SetRegions(condition?.Region);
            editorCurrency = condition?.Currency ?? LegacyTitleGameSettings.Currency;
            filterFirst.SetTextWithoutNotify(condition?.First.ToString(CultureInfo.InvariantCulture) ?? "");
            filterLast.SetTextWithoutNotify(condition?.Last.ToString(CultureInfo.InvariantCulture) ?? "");
            filterUnit.text = kind != FilterKind.Value ? "" : renewing
                ? Localize($"按本队选手当前身价筛选，单位 {editorCurrency}。", $"Current squad market values in {editorCurrency}.")
                : Localize($"身价输入单位 {editorCurrency}。未完全考察的选手按 0 筛选。",
                    $"Value in {editorCurrency}. Players without a full scouting report count as 0.");
            RefreshNumericFields();
        }

        private static Comparison[] Comparisons(FilterKind kind) => kind switch
        {
            FilterKind.Age => AgeComparisons,
            FilterKind.Value or FilterKind.Ability => NumberComparisons,
            _ => ChoiceComparisons
        };

        private IEnumerable<LegacyStarterRoster.Identity> FilterIdentities()
        {
            if (renewing)
                return league.AllPlayerMembers.Select(member => member.Draft.PlayerIdentity);
            var free = league.Recruitment.Market(date).Select(candidate => candidate.Player.PlayerIdentity);
            if (FreeAgentEditor) return free;
            if (CombinedList)
                return league.DirectTransferSellers(date).SelectMany(entry => entry.Team.Members)
                    .Concat(league.AllPlayerMembers).Select(member => member.Draft.PlayerIdentity).Concat(free);
            return MarketOffers().Select(row => row.Player.Draft.PlayerIdentity).Concat(free);
        }

        private (string Key, string Label)[] Options(FilterKind kind) => kind switch
        {
            FilterKind.Position => (IsFps ? FpsPositions : MobaPositions).Select(code => (code, PositionLabel(code))).ToArray(),
            FilterKind.Nation => league.IdentityEditConfig.Nations.Select(nation => (nation.Code, nation.Name))
                .Concat(FilterIdentities().Select(identity => identity.Nation)
                    .Select(code => (code, code))).GroupBy(entry => entry.Item1).Select(group => group.First())
                .OrderBy(item => league.IdentityEditConfig.DisplayNation(item.Item1, item.Item2), StringComparer.Ordinal).ToArray(),
            FilterKind.Ability => (IsFps ? FpsAbilityLabels : MobaAbilityLabels)
                .Select((label, index) => (index.ToString(CultureInfo.InvariantCulture), label)).ToArray(),
            FilterKind.League => league.MarketLeagueIds.Where(filterDivisions.ContainsKey)
                .Select(id => (id.ToString(CultureInfo.InvariantCulture), filterDivisions[id].LeagueAbbreviation)).ToArray(),
            FilterKind.Contract => new[] { ("NoFreeAgent", "在约未挂牌"), ("FreeAgent", "自由选手"), ("Listing", "挂牌中") },
            _ => Array.Empty<(string, string)>()
        };

        private string[] RegionsFor(string code, string selected)
        {
            var configured = league.IdentityEditConfig.Nations.FirstOrDefault(item => item.Code == code)?.Regions;
            var identities = FilterIdentities()
                .Where(player => player.Nation == code).Select(player => player.Region?.Trim());
            return (configured ?? Array.Empty<string>()).Concat(identities).Append(selected)
                .Where(region => !string.IsNullOrWhiteSpace(region)).Distinct().ToArray();
        }
        private void SetRegions(string selected)
        {
            bool nation = (FilterKind)filterKind.value == FilterKind.Nation && editorOptions.Length > 0;
            filterRegion.gameObject.SetActive(nation);
            if (!nation)
                return;
            string code = editorOptions[filterOption.value].Key;
            regionKeys = RegionsFor(code, selected);
            var labels = regionKeys.Select(region => LegacyRegionLabels.Display(code, region));
            SetDropdown(filterRegion, labels.Prepend(Localize("全部地区", "All regions")),
                Array.IndexOf(regionKeys, selected) + 1);
            filterRegion.interactable = regionKeys.Length > 0;
        }

        private string SelectedRegion => filterRegion.gameObject.activeSelf && filterRegion.value > 0
            ? regionKeys[filterRegion.value - 1] : null;

        private void RefreshNumericFields()
        {
            var kind = (FilterKind)filterKind.value;
            var comparison = Comparisons(kind)[filterComparison.value];
            if (kind == FilterKind.League && int.TryParse(editorOptions[filterOption.value].Key, out int leagueId))
                filterUnit.text = filterDivisions.TryGetValue(leagueId, out var division) ? division.LeagueDisplayName : "";
            if (kind == FilterKind.Nation)
            {
                bool exclude = comparison == Comparison.Unequal && SelectedRegion != null;
                filterComparison.options[1].text = SelectedRegion != null ? Localize("排除异国同名地区", "Exclude elsewhere") : ComparisonNames[1];
                filterComparison.RefreshShownValue();
                filterUnit.text = exclude ? Localize("只排除其他国家中来自同名地区的选手。",
                    "Excludes only players from a region with the same name in another country.") : "";
            }
            filterFirst.gameObject.SetActive(kind is FilterKind.Age or FilterKind.Value or FilterKind.Ability);
            filterLast.gameObject.SetActive(comparison is Comparison.Between or Comparison.Outside);
        }

        private void MarkEdited()
        {
            editorChanged = true;
            filterError.text = "";
        }

        private bool CommitEditor()
        {
            if (!editorChanged)
                return true;
            var kind = (FilterKind)filterKind.value;
            var compare = Comparisons(kind)[filterComparison.value];
            long first = 0, last = 0;
            if (filterFirst.gameObject.activeSelf && (!long.TryParse(filterFirst.text, out first) || first < (kind == FilterKind.Age ? 1 : 0)))
            {
                filterError.text = Localize("请输入有效数值。", "Enter a valid number.");
                return false;
            }
            if (filterLast.gameObject.activeSelf && (!long.TryParse(filterLast.text, out last) || last < first))
            {
                filterError.text = Localize("区间上限须大于或等于下限。", "The maximum cannot be less than the minimum.");
                return false;
            }
            var (option, label) = editorOptions.Length == 0 ? (null, null) : editorOptions[filterOption.value];
            var condition = new MarketCondition
            {
                Kind = kind, Compare = compare, Option = option, Label = label, Region = SelectedRegion, First = first, Last = last,
                Currency = editorCurrency, Or = filterJoin.value == 1,
                Disabled = editingFilter >= 0 && draftFilters[editingFilter].Disabled
            };
            if (editingFilter < 0)
            {
                editingFilter = draftFilters.Count;
                draftFilters.Add(condition);
            }
            else
                draftFilters[editingFilter] = condition;
            filterPage = editingFilter / FilterPageSize;
            editorChanged = false;
            return true;
        }

        private void DrawConditions()
        {
            Clear(filterRows);
            int pages = Math.Max(1, (draftFilters.Count + FilterPageSize - 1) / FilterPageSize);
            filterPage = Math.Clamp(filterPage, 0, pages - 1);
            previousFilterPage.interactable = filterPage > 0;
            nextFilterPage.interactable = filterPage + 1 < pages;
            filterPageText.text = $"{filterPage + 1} / {pages}";
            for (int i = 0; i < FilterPageSize && filterPage * FilterPageSize + i < draftFilters.Count; i++)
            {
                int index = filterPage * FilterPageSize + i;
                var condition = draftFilters[index];
                float top = 1f - i / (float)FilterPageSize, bottom = top - 0.18f;
                var row = Rect("Filter Rule " + index, filterRows, 0, bottom, 1, top);

                // Use the actual player_market Toggle and reorder/delete controls. Keep the editor below the list
                // so an invalid draft can be corrected without replacing the last successful search.
                RectTransform Part(string path, float left, float right)
                {
                    var part = (RectTransform)Object.Instantiate(filterItem.Find(path), row, false);
                    FitMarketRow(part, left, .11f, right, .89f);
                    return part;
                }

                var toggle = Part("Toggle", .012f, .046f).GetComponent<Toggle>();
                toggle.name = "Toggle Listed Filter " + index;
                var background = (RectTransform)toggle.transform.Find("Background");
                FitMarketRow(background, .06f, .06f, .94f, .94f);
                background.GetComponent<Image>().raycastTarget = true;
                toggle.SetIsOnWithoutNotify(!condition.Disabled);
                toggle.onValueChanged.AddListener(on =>
                {
                    if (!CommitEditor())
                    {
                        toggle.SetIsOnWithoutNotify(!draftFilters[index].Disabled);
                        return;
                    }
                    draftFilters[index].Disabled = !on;
                    DrawConditions();
                });
                Connect(Part("MoveUp", .073f, .107f), "Move Listed Filter Up " + index,
                    () => MoveCondition(index, -1)).interactable = index > 0;
                Connect(Part("MoveDown", .123f, .157f), "Move Listed Filter Down " + index,
                    () => MoveCondition(index, 1)).interactable = index + 1 < draftFilters.Count;
                var edit = FilterAction("Edit Listed Filter " + index, row, Describe(condition, index), () =>
                {
                    if (CommitEditor()) EditCondition(index);
                }, .179f, .09f, .926f, .91f, index == editingFilter);
                var summary = edit.GetComponentInChildren<Text>();
                summary.alignment = TextAnchor.MiddleLeft;
                FitMarketRow(summary.rectTransform, .02f, 0, .98f, 1);
                Connect(Part("btnDelete", .939f, .991f), "Remove Listed Filter " + index, () =>
                {
                    if (!CommitEditor()) return;
                    draftFilters.RemoveAt(index);
                    EditCondition(-1);
                });
            }
        }

        // Saved keys determine the rule. Rebuild display text even when the stored fallback is in another language.
        private string OptionLabel(FilterKind kind, string key, string fallback)
        {
            if (kind == FilterKind.Nation)
                return league.IdentityEditConfig.DisplayNation(key, fallback);
            if (kind == FilterKind.Position)
                return PositionLabel(key);
            if (kind == FilterKind.League && int.TryParse(key, out int leagueId))
            {
                if (filterDivisions.TryGetValue(leagueId, out var division))
                    return division.LeagueDisplayName;
            }
            if (kind == FilterKind.Ability && int.TryParse(key, out int index) && index is >= 0 and < 5)
            {
                return AbilityNames[index];
            }
            if (kind == FilterKind.Contract)
                return key switch
                {
                    "NoFreeAgent" => Localize("在约未挂牌", "Unlisted"),
                    "FreeAgent" => Localize("自由选手", "Free agent"),
                    "Listing" => Localize("挂牌中", "Listed"),
                    _ => fallback
                };
            return fallback;
        }

        private string Describe(MarketCondition condition, int index)
        {
            string join = index == 0 ? "" : condition.Or ? Localize("或  ", "OR  ") : Localize("且  ", "AND  ");
            string comparison = ComparisonNames[(int)condition.Compare];
            string value = condition.Kind is FilterKind.Age or FilterKind.Value or FilterKind.Ability
                ? condition.Compare is Comparison.Between or Comparison.Outside ? $"{condition.First}–{condition.Last}" : $"{condition.First}"
                : "";
            if (condition.Kind == FilterKind.Value)
                value += " " + condition.Currency;
            string label = English && condition.Kind == FilterKind.League &&
                int.TryParse(condition.Option, out int leagueId) && filterDivisions.TryGetValue(leagueId, out var division)
                ? division.LeagueAbbreviation : OptionLabel(condition.Kind, condition.Option, condition.Label);
            if (condition.Kind == FilterKind.Nation && !string.IsNullOrEmpty(condition.Region))
            {
                string region = LegacyRegionLabels.Display(condition.Option, condition.Region);
                if (condition.Compare == Comparison.Unequal)
                    return join + Localize($"排除 {label} 以外的同名地区 {region}",
                        $"Exclude {region} outside {label}");
                return join + Localize($"国籍与地区为 {label} · {region}", $"Nation and region: {label} · {region}");
            }
            string kind = FilterNames[(int)condition.Kind];
            if (English && condition.Kind == FilterKind.Contract && condition.Option == "FreeAgent")
                return join + (condition.Compare == Comparison.Equal ? "Free agent" : "Not a free agent");
            // The position filter tests all listed roles. A match need not be the primary role.
            if (condition.Kind == FilterKind.Position)
                return join + (condition.Compare == Comparison.Equal
                    ? Localize($"擅长位置包含 {label}", $"Roles include {label}")
                    : Localize($"擅长位置不含 {label}", $"Roles exclude {label}"));
            if (condition.Kind is FilterKind.Contract or FilterKind.Nation or FilterKind.League)
            {
                if (English && condition.Kind == FilterKind.Contract)
                    label = label.ToLowerInvariant();
                return $"{join}{kind} {(English ? comparison.ToLowerInvariant() : comparison)} {label}";
            }
            string subject = condition.Kind == FilterKind.Ability ? label : kind;
            if (English)
            {
                if (condition.Compare == Comparison.Between)
                {
                    string unit = condition.Kind == FilterKind.Value ? " " + condition.Currency : "";
                    return $"{join}{subject} is between {condition.First} and {condition.Last}{unit}";
                }
                if (condition.Compare is not (Comparison.Equal or Comparison.Unequal))
                    comparison = "is " + comparison;
                comparison = comparison.ToLowerInvariant();
            }
            return $"{join}{subject} {comparison} {value}";
        }

        private void ChangeFilterPage(int direction)
        {
            if (!CommitEditor())
                return;
            filterPage += direction;
            DrawConditions();
        }

        private void MoveCondition(int index, int direction)
        {
            if (!CommitEditor())
                return;
            int target = index + direction;
            (draftFilters[index], draftFilters[target]) = (draftFilters[target], draftFilters[index]);
            filterPage = target / FilterPageSize;
            EditCondition(target);
        }

        private void ApplyFilters(bool findFreeAgents = false)
        {
            if (!filterDialog.gameObject.activeInHierarchy)
                return;
            pendingRules = null;
            var market = league.ContractMarket;
            market.RestoreFilters(draftFilters);
            if (renewing)
            {
                CloseFilters();
                ApplySquadSearch(market.HasActiveFilters, draftFollowed);
                changed();
                return;
            }
            // A free-only search from a dedicated seller tab hands off to the free market,
            // including its favourites. The all-player tab can display those results in place.
            if (FreeAgentSearchRequested != null && (FreeAgentEditor || findFreeAgents || !includeUnlisted && market.FreeAgentsOnly))
            {
                bool followed = draftFollowed;
                Close();
                FreeAgentSearchRequested(followed);
                changed();
                return;
            }
            CloseFilters();
            ResetMarketPage();
            Select(null, null);
            changed();
        }

        private void CloseFilters()
        {
            if (filterDialog == null || !filterDialog.gameObject.activeSelf)
                return;
            HideFilterMenus();
            filterDialog.gameObject.SetActive(false);
            if (returnToFreeMarket != null)
            {
                var resume = returnToFreeMarket;
                returnToFreeMarket = null;
                root.gameObject.SetActive(false);
                resume();
                return;
            }
            offerControls.interactable = true;
            if (renewing && renewalSearch.isActiveAndEnabled)
                renewalSearch.Select();
            else if (filterButton.isActiveAndEnabled)
                filterButton.Select();
        }
    }
}
