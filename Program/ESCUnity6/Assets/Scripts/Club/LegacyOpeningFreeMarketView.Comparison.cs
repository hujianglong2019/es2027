using System;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using Candidate = ESportsClub.Club.LegacyOpeningRecruitment.Candidate;
using Offer = ESportsClub.Club.LegacyOpeningRecruitment.Offer;
using static ESportsClub.Club.LegacyTitleGameSettings;

namespace ESportsClub.Club
{
    internal sealed partial class LegacyOpeningFreeMarketView
    {
        private readonly Button compare;
        private RectTransform comparison, results;
        private enum ComparisonTab { Current, Followed, Affordable }
        private ComparisonTab comparisonTab;
        private string sortColumn;
        private bool ascending;
        private Button applyOrder;
        private Candidate[] displayedCandidates;

        internal void ShowProspect(Candidate candidate)
        {
            RevealProspect(candidate);
            int position = Array.IndexOf(Available(), candidate);
            if (position < 0)
            {
                status.text = Localize("该选手已不可签约。", "This player is no longer available.");
                return;
            }
            showFreeList = false;
            Select(candidate);
            ScrollToOffer(position);
            OpenComparison();
            if (comparison == null)
                return;
            var scroll = results.Find("Scroll View").GetComponent<ScrollRect>();
            scroll.content.anchoredPosition = Vector2.up * Mathf.Min(position * 60,
                Mathf.Max(0, scroll.content.sizeDelta.y - scroll.viewport.rect.height));
            OpenCandidateProfile(candidate, CloseComparison);
        }

        private void ScrollToOffer(int position)
        {
            ResetScroll();
            candidates.anchoredPosition = Vector2.up * Mathf.Min(position * candidateViewport.rect.height / 5f,
                Mathf.Max(0, candidates.rect.height - candidateViewport.rect.height));
        }

        private void OpenComparison()
        {
            if (!compare.IsInteractable() || comparison != null)
                return;

            comparison = Rect("Free Agent Comparison", root, 0, 0, 1, 1);
            comparison.gameObject.AddComponent<Image>().color = new Color(.035f, .05f, .08f, .95f);
            marketControls.interactable = false;
            var shell = ComparisonShell("UICenter");
            LegacyOpeningCareerMenu.Bind(shell, "Btn_Close", "Close Free Agent Comparison", CloseComparison);
            shell.Find("Title/Text").GetComponent<Text>().text = Localize("自由市场", "Free agents");
            var tabs = shell.Find("TabsBg");
            tabs.Find("1 (3)").gameObject.SetActive(false);
            tabs.Find("1 (4)").gameObject.SetActive(false);
            void Tab(ComparisonTab tab, string caption)
            {
                var button = tabs.Find($"1 ({(int)tab})").GetComponent<Button>();
                button.GetComponentInChildren<Text>(true).text = caption;
                button.onClick.AddListener(() =>
                {
                    comparisonTab = tab;
                    RefreshComparison();
                });
            }
            Tab(ComparisonTab.Current, Localize("当前名单", "Current list"));
            Tab(ComparisonTab.Followed, Localize("只看关注", "Followed only"));
            Tab(ComparisonTab.Affordable, Localize("签字费可付", "Affordable fee"));

            Label("Comparison Terms", shell, Localize("按当前合同档位估算。换人后金额将重新计算，需重新提交报价。",
                "Estimates use the current offer settings. Switching players recalculates amounts and requires a new offer."),
                18, .02f, .85f, .79f, .9f);
            applyOrder = Button("Apply Free Agent Order", shell, "", ApplyComparisonOrder,
                .80f, .85f, .98f, .90f);
            // Original UITransfers/FreeMarket/TeamMember. Show known ratings and actual contract costs,
            // never infer undisclosed potential or market value from a signing fee.
            results = (RectTransform)LegacyOpeningCareerMenu.Instantiate("UI/Club/free_market_results",
                shell, "TeamMember", font).transform;
            LayoutComparisonColumns();
            FitLabels(shell);
            void Column(string key, string title)
            {
                var header = results.Find("title/" + key);
                header.GetComponent<Text>().text = title;
                header.GetComponent<Button>().onClick.AddListener(() =>
                {
                    ascending = sortColumn == key ? !ascending : key != "follow" && key != "rating";
                    sortColumn = key;
                    RefreshComparison();
                });
            }
            Column("follow", Localize("关注", "Follow"));
            Column("rating", Localize("能力", "Rating"));
            Column("id", Localize("昵称", "Nickname"));
            Column("age", Localize("年龄", "Age"));
            Column("position", Localize("主位置", "Main role"));
            Column("style", Localize("风格数", "Styles"));
            Column("salary", Localize("月薪", "Monthly pay"));
            Column("nation", Localize("国家/地区", "Nation"));
            Column("value", Localize("身价", "Value"));
            Column("fee", Localize("签字费", "Signing fee"));
            comparisonTab = ComparisonTab.Current;
            sortColumn = null;
            RefreshComparison();
        }

        private void ApplyComparisonOrder()
        {
            if (comparison == null || !applyOrder.gameObject.activeInHierarchy || !applyOrder.IsInteractable() || comparisonTab != ComparisonTab.Current)
                return;
            // Preserve the displayed ranking even when the next player has different contract settings.
            comparisonRanks = sortColumn == null ? null : displayedCandidates
                .Select((candidate, rank) => (candidate, rank)).ToDictionary(pair => pair.candidate, pair => pair.rank);
            followOrder = FollowOrder.Default;
            CloseComparison();
            var available = Available();
            int position = Array.IndexOf(available, selected);
            if (position < 0)
            {
                ResetScroll();
                Select(available.FirstOrDefault());
                status.text = Localize("该选手已不可签约。", "This player is no longer available.");
                return;
            }
            Refresh();
            ScrollToOffer(position);
        }

        private void LayoutComparisonColumns()
        {
            // Keep the fee and signing controls fixed. Item starts 13 px inside the original table.
            var title = results.Find("title");
            var item = results.Find("Item");
            foreach (string key in new[] { "style", "value" })
            {
                UnityEngine.Object.Instantiate(title.Find("salary"), title, false).name = key;
                UnityEngine.Object.Instantiate(item.Find("salary"), item, false).name = key;
            }
            void Place(Transform node, float x, float width)
            {
                var rect = (RectTransform)node;
                rect.anchoredPosition = new Vector2(x, rect.anchoredPosition.y);
                rect.sizeDelta = new Vector2(width, rect.sizeDelta.y);
            }
            void Pair(string key, string cell, float x, float width)
            {
                Place(title.Find(key), x, width);
                Place(item.Find(cell), x - 13, width);
            }
            Place(title.Find("follow"), 39, 68);
            Place(item.Find("follow"), 26, 33.4f);
            Pair("rating", "rating", 110, 58);
            Pair("id", "nickName", 204, 112);
            Pair("age", "Age", 290, 42);
            Pair("position", "position", 362, 84);
            Pair("style", "style", 440, 54);
            Pair("salary", "salary", 526, 100);
            Place(title.Find("nation"), 615, 60);
            Place(item.Find("Nation"), 602, 41);
            Pair("value", "value", 708, 108);
        }

        private long? KnownValue(Candidate candidate) => league.ContractMarket.KnownFreeAgentValue(candidate, date);

        private void CloseComparison()
        {
            if (comparison == null)
                return;

            comparison.gameObject.SetActive(false);
            UnityEngine.Object.Destroy(comparison.gameObject);
            comparison = results = null;
            displayedCandidates = null;
            applyOrder = null;
            marketControls.interactable = true;
        }

        private void RefreshComparison(bool resetScroll = true)
        {
            var tabs = (RectTransform)results.parent.Find("TabsBg");
            LayoutRebuilder.ForceRebuildLayoutImmediate(tabs);
            var highlight = (RectTransform)tabs.Find("Btn_Select");
            var current = (RectTransform)tabs.Find($"1 ({(int)comparisonTab})");
            highlight.anchoredPosition = current.anchoredPosition;
            highlight.sizeDelta = current.sizeDelta;
            foreach (Transform header in results.Find("title"))
            {
                var arrow = header.GetChild(0);
                arrow.gameObject.SetActive(header.name == sortColumn);
                arrow.localEulerAngles = new Vector3(0, 0, ascending ? 90 : -90);
            }

            var choice = Choice();
            var rows = Available().Select(c => (candidate: c, offer: league.Recruitment.Quote(c, date, choice)))
                .Where(row => comparisonTab switch
                {
                    ComparisonTab.Followed => IsFollowed(row.candidate),
                    ComparisonTab.Affordable => league.Recruitment.CanAfford(row.offer),
                    _ => true
                });
            IComparable Key((Candidate candidate, Offer offer) row)
            {
                var player = row.candidate.Player;
                return sortColumn switch
                {
                    "follow" => IsFollowed(row.candidate),
                    "rating" => player.GetOverallRating(league.RatingMagnification),
                    "id" => player.PlayerIdentity.Nickname,
                    "age" => date.Year - player.PlayerIdentity.BirthDate.Year,
                    "position" => RoleIndex(player),
                    "style" => player.Development.Styles.Count,
                    "salary" => row.offer.Terms.MonthlySalary,
                    "nation" => player.PlayerIdentity.Nation,
                    // Original UITransferFreeMarket assigns zero to undisclosed values before sorting.
                    "value" => KnownValue(row.candidate) ?? 0L,
                    "fee" => row.offer.SigningFee,
                    _ => 0
                };
            }
            if (sortColumn != null)
                rows = ascending ? rows.OrderBy(Key) : rows.OrderByDescending(Key);
            var visible = rows.ToArray();
            displayedCandidates = visible.Select(row => row.candidate).ToArray();
            applyOrder.gameObject.SetActive(comparisonTab == ComparisonTab.Current);
            applyOrder.interactable = visible.Length > 0 && (sortColumn != null || comparisonRanks != null);
            applyOrder.GetComponentInChildren<Text>(true).text = sortColumn == null && comparisonRanks != null
                ? Localize("恢复默认排序", "Reset order") : Localize("按此顺序返回", "Use this order");
            var scroll = results.Find("Scroll View").GetComponent<ScrollRect>();
            scroll.StopMovement();
            Clear(scroll.content);
            scroll.content.sizeDelta = new Vector2(0, visible.Length * 60);
            float offset = resetScroll ? 0 : Mathf.Clamp(scroll.content.anchoredPosition.y, 0,
                Mathf.Max(0, scroll.content.sizeDelta.y - scroll.viewport.rect.height));
            scroll.content.anchoredPosition = new Vector2(0, offset);
            results.Find("FilterResult/FindResult").GetComponent<Text>().text =
                Localize($"人数 {visible.Length}    余额 {Dollars(league.Balance)}    点击列名排序，点击选手对比首发",
                    $"Players: {visible.Length}    Balance: {Dollars(league.Balance)}    Click a heading to sort or a player to compare with starters");
            var empty = results.Find("Text").GetComponent<Text>();
            empty.gameObject.SetActive(visible.Length == 0);
            empty.text = comparisonTab == ComparisonTab.Current
                ? Localize("当前名单已空，请关闭比较并调整筛选。", "This list is empty. Close the comparison and adjust the filters.") :
                comparisonTab == ComparisonTab.Followed ? Localize("当前名单中没有已关注的选手。", "No followed players on this list.") :
                Localize("没有符合条件的选手，请返回当前名单。", "No matches. Return to the current list.");
            for (int i = 0; i < visible.Length; i++)
                AddComparisonRow(scroll.content, i, visible[i].candidate, visible[i].offer);
        }

        private void AddComparisonRow(RectTransform content, int index, Candidate candidate, Offer offer)
        {
            var row = (RectTransform)UnityEngine.Object.Instantiate(results.Find("Item"), content, false);
            row.name = "Compare Candidate " + candidate.Sequence;
            row.anchoredPosition = new Vector2(13, -60 * index);
            row.GetComponent<Image>().color = CandidateRowColor(candidate, index);
            var player = candidate.Player;
            var identity = player.PlayerIdentity;
            Text Cell(string path) => row.Find(path).GetComponent<Text>();
            Cell("nickName").text = identity.Nickname;
            Cell("Age").text = (date.Year - identity.BirthDate.Year).ToString();
            Cell("position").text = Role(player);
            Cell("style").text = player.Development.Styles.Count.ToString();
            Cell("rating").text = $"{player.GetOverallRating(league.RatingMagnification):0.0}";
            var flag = row.Find("Nation").GetComponent<Image>();
            LegacyRosterPortraits.ShowNationFlag(flag, identity.Nation);
            flag.rectTransform.anchoredPosition += Vector2.up * 9;
            Label("Nation Code", flag.transform, identity.Nation, 14, -.45f, -.95f, 1.45f, 0, TextAnchor.MiddleCenter);
            Cell("salary").text = Dollars(offer.Terms.MonthlySalary);
            Cell("value").text = KnownValue(candidate) is long marketValue ? Dollars(marketValue) : Localize("身价未知", "Unknown");
            Cell("fee").text = Dollars(offer.SigningFee);
            if (!league.Recruitment.CanAfford(offer))
            {
                string shortfall = Dollars(offer.SigningFee - league.Balance);
                Cell("fee").text += Localize($"\n还差 {shortfall}", $"\nShort {shortfall}");
                Cell("fee").color = new Color(1, .55f, .45f);
            }
            Cell("signbtn/Text").text = !CanOffer(candidate) ? Localize("机会已用完", "No offers left") :
                candidate == selected ? Localize("返回合同", "Back to offer") : Localize("套用档位", "Use settings");
            row.Find("follow/Image").gameObject.SetActive(IsFollowed(candidate));
            row.Find("follow").GetComponent<Button>().onClick.AddListener(() =>
            {
                if (!row.gameObject.activeInHierarchy)
                    return;
                ToggleFreeFollow(candidate);
                if (comparison != null)
                    RefreshComparison(false);
            });
            void Pick()
            {
                if (!row.gameObject.activeInHierarchy)
                    return;
                CloseComparison();
                showFreeList = false;
                var available = Available();
                int position = Array.IndexOf(available, candidate);
                if (position < 0)
                {
                    Select(available.FirstOrDefault());
                    status.text = Localize("该选手已不可签约。", "This player is no longer available.");
                    return;
                }
                if (selected != candidate)
                {
                    bool hadPlacement = plannedSlot >= 0;
                    SelectCandidate(candidate, keepSettings: true);
                    if (status.text.Length == 0)
                        status.text = hadPlacement
                            ? Localize("金额已重算，已取消原首发预选。请核对后报价。", "Amounts recalculated. Starting slot cleared. Review and submit a new offer.")
                            : Localize("金额已重算，请核对后报价。", "Amounts recalculated. Review and submit a new offer.");
                }
                else
                    Refresh();
                ScrollToOffer(position);
            }
            row.GetComponent<Button>().onClick.AddListener(() =>
            {
                if (row.gameObject.activeInHierarchy)
                    OpenCandidateProfile(candidate, Pick);
            });
            row.Find("signbtn").GetComponent<Button>().onClick.AddListener(Pick);
            row.gameObject.SetActive(true);
        }

        internal static CanvasGroup ProfileControls(RectTransform profile)
        {
            // A missing component can be a Unity null object in the Editor.
            return profile.TryGetComponent<CanvasGroup>(out var controls)
                ? controls : profile.gameObject.AddComponent<CanvasGroup>();
        }

        private RectTransform ComparisonShell(string name) =>
            ComparisonShell(name, comparison, root, font);

        internal static RectTransform ComparisonShell(string name,
            Transform comparison, RectTransform root, Font font)
        {
            var shell = (RectTransform)LegacyOpeningCareerMenu.Instantiate("UI/Club/business_publicity_shell",
                comparison, name, font).transform;
            shell.gameObject.SetActive(true);
            shell.anchoredPosition = Vector2.zero;
            shell.sizeDelta = new Vector2(1095, 710);
            var size = root.rect.size;
            float scale = size.x > 0 && size.y > 0 ? Mathf.Min(1, size.x / 1120f, size.y / 728f) : 1;
            shell.localScale = new Vector3(scale, scale, 1);
            shell.Find("Time").gameObject.SetActive(false);
            var tabs = shell.Find("TabsBg");
            // Btn_Select also has a Button in UICenter, but it is the moving highlight.
            var highlight = tabs.Find("Btn_Select");
            highlight.GetComponent<Image>().raycastTarget = false;
            foreach (var button in tabs.GetComponentsInChildren<Button>(true))
            {
                if (button.transform == highlight)
                    continue;
                var hit = button.GetComponent<Image>();
                hit.enabled = true;
                hit.color = Color.clear;
                hit.raycastTarget = true;
            }
            return shell;
        }

        internal static void BindCandidateRelations(RectTransform profile, Font font, LegacyOpeningLeague league,
            LegacyStarterRoster.Starter draft, int id, LegacyOpeningScouting.Report report,
            LegacyOpeningLeague.LeagueMember rival, float left, float bottom)
        {
            var template = Resources.Load<GameObject>("UI/Club/market_relationships").transform
                .Find("BtnView").GetComponent<Button>();
            var open = UnityEngine.Object.Instantiate(template, profile, false);
            open.name = "View Candidate Relationships";
            var rect = (RectTransform)open.transform;
            rect.anchorMin = new Vector2(left, bottom);
            rect.anchorMax = new Vector2(left + .265f, bottom + .055f);
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            ConnectRelationships(profile, font, league, draft, id, report, rival, open);
        }

        private static void ConnectRelationships(RectTransform profile, Font font, LegacyOpeningLeague league,
            LegacyStarterRoster.Starter draft, int id, LegacyOpeningScouting.Report report,
            LegacyOpeningLeague.LeagueMember rival, Button open)
        {
            open.gameObject.SetActive(true);
            open.targetGraphic.raycastTarget = true;
            open.interactable = report.CanViewRelations;
            int percent = (int)(report.Knowledge * 100);
            var caption = open.GetComponentInChildren<Text>(true);
            caption.font = font;
            caption.text = report.CanViewRelations
                ? Localize($"查看关系 · 了解 {percent}%", $"Relationships · {percent}% known")
                : Localize($"查看关系需了解 50%（现 {percent}%）", $"Relationships require 50% ({percent}% known)");
            open.onClick.RemoveAllListeners();
            open.onClick.AddListener(() =>
            {
                if (open == null || !open.isActiveAndEnabled || !open.IsInteractable() || !report.CanViewRelations)
                    return;
                LegacyTitleSettingsView.PlayClick();
                var controls = ProfileControls(profile);
                controls.interactable = false;
                var layer = Rect("Relationship Preview", profile, 0, 0, 1, 1);
                layer.gameObject.AddComponent<CanvasGroup>().ignoreParentGroups = true;
                layer.gameObject.AddComponent<Image>().color = new Color(0, 0, 0, .9f);
                var shell = ComparisonShell("Candidate Relationships", layer, profile, font);
                shell.Find("TabsBg").gameObject.SetActive(false);
                shell.Find("Title/Text").GetComponent<Text>().text = Localize("签约前关系预览", "Team relationships before signing");
                LegacyOpeningCareerMenu.Bind(shell, "Btn_Close", "Close Candidate Relationships", () =>
                {
                    if (layer == null || !layer.gameObject.activeSelf)
                        return;
                    layer.gameObject.SetActive(false);
                    UnityEngine.Object.Destroy(layer.gameObject);
                    controls.interactable = true;
                    open.Select();
                });
                ShowRelationships(shell, font, league, draft, id, rival, report.FullKnowledge);
                FitLabels(shell);
            });
        }

        private static void ShowRelationships(RectTransform shell, Font font, LegacyOpeningLeague league,
            LegacyStarterRoster.Starter draft, int id, LegacyOpeningLeague.LeagueMember rival, bool fullyKnown)
        {
            var team = league.AllPlayerMembers.ToArray();
            var model = league.TeamRelations;
            var template = Resources.Load<GameObject>("UI/Club/market_relationships").transform;
            var graph = Rect("Relationship Graph", shell, .02f, .075f, .98f, .915f);
            var edges = Rect("Connections", graph, 0, 0, 1, 1);
            var nodes = new RectTransform[team.Length + 1];
            var labels = new Text[nodes.Length];
            // UITeamRelation._relationArrowColor, ordered from Bad to Close.
            Color[] colors = { Color.red, new(1, .5586207f, 0), new(.9034482f, 1, 0),
                new(0, 1, .6689656f), new(.1586206f, 1, 0) };
            MarketLabel(font, "Relationship Help", shell, Localize("点击头像切换中心，查看其他人对该选手的关系。关闭后返回资料。",
                "Select a portrait to see how others relate to that player. Close to return to the profile."),
                18, .04f, .019f, .96f, .075f, TextAnchor.MiddleCenter);

            for (int i = 0; i < nodes.Length; i++)
            {
                int index = i;
                var player = i == 0 ? draft : team[i - 1].Draft;
                var node = nodes[i] = (RectTransform)UnityEngine.Object.Instantiate(template.Find("Players/Player"), graph, false);
                node.name = "Relationship Player " + i;
                node.anchorMin = node.anchorMax = new Vector2(.5f, .5f);
                node.sizeDelta = new Vector2(145, 110);
                var head = (RectTransform)node.Find("Head");
                head.localScale = Vector3.one * .3f;
                head.anchoredPosition = Vector2.up * 24;
                var ring = (RectTransform)head.Find("Image (1)");
                ring.SetAsFirstSibling();
                ring.sizeDelta = new Vector2(220, 220);
                ring.GetComponent<Image>().color = new Color32(255, 210, 104, 255);
                LegacyOpeningTeamBuildingView.ShowDraftPortrait(head.Find("Image"), player);
                var stars = (RectTransform)head.Find("overall");
                stars.gameObject.SetActive(i > 0 || fullyKnown);
                if (stars.gameObject.activeSelf)
                {
                    stars.anchorMin = stars.anchorMax = new Vector2(.5f, .5f);
                    stars.anchoredPosition = Vector2.down * 97;
                    LegacyRosterStars.Bind(stars).Show(player.GetPotentialRating(league.RatingMagnification),
                        player.GetOverallRating(league.RatingMagnification));
                }
                var button = node.GetComponent<Button>();
                var hit = node.gameObject.AddComponent<Image>();
                hit.color = Color.clear;
                button.targetGraphic = hit;
                button.onClick.AddListener(() =>
                {
                    if (button.isActiveAndEnabled && button.IsInteractable())
                        Focus(index);
                });
                void Place(RectTransform item, float y, float width, float height)
                {
                    item.SetParent(node, false);
                    item.anchorMin = item.anchorMax = item.pivot = new Vector2(.5f, .5f);
                    item.localScale = Vector3.one;
                    item.sizeDelta = new Vector2(width, height);
                    item.anchoredPosition = Vector2.up * y;
                }
                var name = head.Find("nickname").GetComponent<Text>();
                Place(name.rectTransform, -21, 145, 22);
                name.font = font;
                name.fontSize = 18;
                name.alignment = TextAnchor.MiddleCenter;
                name.text = player.PlayerIdentity.Nickname;
                if (i == 0)
                    name.color = new Color32(255, 210, 104, 255);
                var badge = (RectTransform)UnityEngine.Object.Instantiate(template.Find("RelationTexts/Relation"), node, false);
                badge.name = "Relation";
                Place(badge, -44, 107, 22);
                var label = labels[i] = badge.Find("Text").GetComponent<Text>();
                label.font = font;
                label.fontSize = 16;
                label.rectTransform.anchorMin = Vector2.zero;
                label.rectTransform.anchorMax = Vector2.one;
                label.rectTransform.offsetMin = label.rectTransform.offsetMax = Vector2.zero;
                foreach (var graphic in node.GetComponentsInChildren<Graphic>(true))
                    graphic.raycastTarget = graphic == hit;
            }
            Focus(0);

            float Distance(int from, int to)
            {
                if (from != 0 && to != 0)
                    return model.RelationValue(team[from - 1].Id, team[to - 1].Id);
                return model.CandidateDistance(team[(from == 0 ? to : from) - 1], id,
                    rival?.Personality ?? draft.Growth.Personality, rival, from == 0);
            }

            void Focus(int center)
            {
                Clear(edges);
                int ordinal = 0;
                for (int i = 0; i < nodes.Length; i++)
                {
                    var node = nodes[i];
                    node.Find("Head/Image (1)").gameObject.SetActive(i == center);
                    var badge = node.Find("Relation").GetComponent<Image>();
                    node.GetComponent<Button>().interactable = i != center;
                    if (i == center)
                    {
                        node.anchoredPosition = Vector2.zero;
                        labels[i].text = i == 0 ? Localize("候选人", "Candidate") : Localize("本队选手", "Club player");
                        badge.color = new Color32(80, 114, 158, 255);
                        continue;
                    }
                    // Keep the original order, 150 degree origin and one mark per five points.
                    // Fit the radial diagram into the profile without covering the footer.
                    float angle = (150 - 360f * ordinal++ / team.Length) * Mathf.Deg2Rad;
                    float value = Distance(i, center);
                    int state = (int)LegacyOpeningTeamRelations.ClassifyRelation(value);
                    int marks = 1 + (int)(value / 5);
                    Color color = colors[state + 2];
                    labels[i].text = LegacyOpeningTeamActivityCard.RelationName(state);
                    badge.color = Color.Lerp(color, Color.black, .45f);
                    var end = node.anchoredPosition = new Vector2(Mathf.Cos(angle) * (360 + 4 * marks),
                        Mathf.Sin(angle) * (195 + 2 * marks));
                    var line = (RectTransform)UnityEngine.Object.Instantiate(template.Find("Arrows/Arrow"), edges, false);
                    line.name = "Link " + i;
                    line.anchorMin = line.anchorMax = line.pivot = new Vector2(.5f, .5f);
                    line.anchoredPosition = end * .5f;
                    line.localRotation = Quaternion.Euler(0, 0, Mathf.Atan2(end.y, end.x) * Mathf.Rad2Deg);
                    line.sizeDelta = new Vector2(24 * marks + 20, 53);
                    line.localScale = Vector3.one * Mathf.Min(.54f, (end.magnitude - 132) / (line.sizeDelta.x + 40));
                    var rects = line.Find("Rects");
                    var first = (RectTransform)rects.Find("Rect");
                    for (int tick = 0; tick < marks; tick++)
                    {
                        var mark = tick == 0 ? first : UnityEngine.Object.Instantiate(first, rects, false);
                        mark.anchoredPosition = Vector2.right * ((tick - (marks - 1) * .5f) * 24);
                    }
                    foreach (var image in line.GetComponentsInChildren<Image>(true))
                    {
                        image.color = color;
                        image.raycastTarget = false;
                    }
                }
            }
        }

        internal static void FitLabels(Transform shell)
        {
            foreach (var label in shell.GetComponentsInChildren<Text>(true))
            {
                label.supportRichText = false;
                label.resizeTextForBestFit = true;
                label.resizeTextMinSize = 13;
                label.resizeTextMaxSize = Mathf.Clamp(label.fontSize, 18, 23);
            }
        }

        private void OpenCandidateProfile(Candidate candidate, Action pick)
        {
            var list = results.parent.gameObject;
            results.Find("Scroll View").GetComponent<ScrollRect>().StopMovement();
            list.SetActive(false);
            var shell = ComparisonShell("Free Agent Profile");
            void Back()
            {
                shell.gameObject.SetActive(false);
                UnityEngine.Object.Destroy(shell.gameObject);
                list.SetActive(true);
            }
            LegacyOpeningCareerMenu.Bind(shell, "Btn_Close", "Close Free Agent Profile", Back);
            var draft = candidate.Player;
            var members = league.PlayerTeam.Members.ToArray();
            var offer = league.Recruitment.Quote(candidate, date, Choice());
            shell.Find("Title/Text").GetComponent<Text>().text = Localize("选手资料", "Player profile");
            var tabs = (RectTransform)shell.Find("TabsBg");
            var highlight = (RectTransform)tabs.Find("Btn_Select");
            var source = Resources.Load<GameObject>("UI/Club/team_init").transform
                .Find("Detail/Member/Scroll View/Viewport/Content/person");
            var incoming = ProfilePerson(source, shell, .26f);
            var current = ProfilePerson(source, shell, .74f);
            ShowPerson(incoming, draft);
            incoming.Find("Rating").GetComponent<Text>().text += KnownValue(candidate) is long marketValue
                ? Localize($" · 身价 {Dollars(marketValue)}", $" · Value {Dollars(marketValue)}")
                : Localize(" · 身价未知", " · Value unknown");
            Label("Candidate Name", shell, draft.PlayerIdentity.Nickname, 25, .04f, .765f, .48f, .84f, TextAnchor.MiddleCenter);
            var starter = Label("Starter Name", shell, "", 25, .52f, .765f, .96f, .84f, TextAnchor.MiddleCenter);
            string pay = Dollars(offer.Terms.MonthlySalary);
            string fee = Dollars(offer.SigningFee);
            string price = Localize($"报价月薪 {pay} · 签字费 {fee}", $"Monthly offer {pay} · Signing fee {fee}");
            if (!CanOffer(candidate))
                price += "\n" + NoOffersMessage(candidate);
            else if (!league.Recruitment.CanAfford(offer))
                price += "\n" + FeeShortfall(offer.SigningFee - league.Balance);
            if (candidate.ScoutKnowledge is { } knowledge)
            {
                string deadline = FormatDate(candidate.Expires.AddDays(-1));
                price += Localize($"\n搜寻时球探了解加成 · 能力 {knowledge.Current:P0} · 潜力 {knowledge.Potential:P0}\n签约截止 {deadline}",
                    $"\nInitial scouting bonus · Ability {knowledge.Current:P0} · Potential {knowledge.Potential:P0}\nSign by {deadline}");
            }
            Label("Candidate Costs", shell, price, 19, .03f, .33f, .49f, .46f, TextAnchor.MiddleCenter);
            var difference = Label("Starter Difference", shell, "", 19, .51f, .33f, .97f, .46f, TextAnchor.MiddleCenter);
            var hint = Label("Profile Placement Hint", shell, "", 18, .04f, .155f, .69f, .211f, TextAnchor.MiddleCenter);
            BindCandidateRelations(shell, font, league, draft, league.RecruitedMemberId(candidate.Sequence),
                league.Scouting.ProspectReport(candidate, date), null, .7f, .155f);
            var controls = ProfileControls(shell);
            var knowledgeText = Label("Prospect Investigation", shell, "", 17, .03f, .215f, .755f, .33f, TextAnchor.MiddleCenter);
            Button investigate = null;
            investigate = Button("Investigate Free Agent", shell, "", OpenInvestigation, .765f, .225f, .96f, .32f);
            void OpenInvestigation()
            {
                if (shell == null || !shell.gameObject.activeInHierarchy || !controls.interactable || !investigate.IsInteractable())
                    return;
                searchPicker = new LegacyOpeningScoutSearchView(comparison, controls, font, league, date, 0, _ =>
                {
                    RefreshInvestigation();
                    if (candidate == selected)
                        Refresh();
                    changed();
                }, candidate);
            }
            void RefreshInvestigation()
            {
                var report = league.Scouting.ProspectReport(candidate, date);
                string due = report.Remaining > 0 ? FormatDate(date.AddDays(report.Remaining)) : "";
                string state = report.Remaining > 0 ? Localize("预计完成 ", "Due ") + due :
                    Localize($"已完成 {report.Completed} 次考察", $"Reports completed: {report.Completed}");
                string ability = LegacyOpeningScoutingView.Percent(report.Current);
                string potential = LegacyOpeningScoutingView.Percent(report.Potential);
                string known = Localize($"能力了解 {ability} · 潜力了解 {potential}",
                    $"Ability known {ability} · Potential known {potential}");
                if (report.Potential >= 1f)
                    known += Localize(" · 潜力评分 ", " · Potential rating ") + draft.GetPotentialRating(league.RatingMagnification).ToString("0.0");
                knowledgeText.text = state + " · " + known + "\n" + ProspectAbilities(candidate, report);
                investigate.interactable = !report.FullKnowledge;
                investigate.GetComponentInChildren<Text>().text = report.FullKnowledge ? Localize("已完全了解", "Fully scouted") :
                    report.Remaining > 0 ? Localize("管理考察", "Manage investigation") : Localize("安排考察", "Investigate");
            }
            RefreshInvestigation();
            int slot = -1;
            var plan = Button("Use Profile Slot", shell, Localize("预选此位置并查看合同", "Plan this slot and review offer"), () =>
            {
                if (!shell.gameObject.activeInHierarchy || slot < 0 || !CanOffer(candidate))
                    return;
                if (league.MobaLineupLocked || league.NeedsStartingPlayers || league.Recruitment.IsFull ||
                    league.PlayerTeam.Members.ElementAtOrDefault(slot) != members[slot])
                {
                    hint.text = Localize("阵容已变化，未预选也未扣费。请返回名单重新选择。",
                        "Lineup changed. No slot selected or fee charged. Return to the list and try again.");
                    return;
                }
                Back();
                pick();
                SetPlacement(candidate, slot, members[slot]);
                if (candidate == selected && plannedSlot == slot && !negotiated)
                    status.text = Localize("已预选首发位置，未扣费。请核对金额并提交报价。",
                        "Starting slot selected. No fee charged. Review the amounts and submit an offer.");
            }, .51f, .055f, .92f, .15f);
            Button("Review Profile Offer", shell, !CanOffer(candidate) ? Localize("查看条款", "Review terms") :
                candidate == selected ? Localize("返回合同", "Back to offer") :
                Localize("套用档位", "Use settings"), () =>
            {
                if (!shell.gameObject.activeInHierarchy)
                    return;
                Back();
                pick();
            }, .08f, .055f, .49f, .15f);
            plan.interactable = CanOffer(candidate) && !league.NeedsStartingPlayers && !league.MobaLineupLocked && !league.Recruitment.IsFull;
            hint.text = !CanOffer(candidate) ? Localize("协商机会已用完，仅可查看。", "No offers left. Review only.") :
                league.Recruitment.IsFull ? Localize("队伍已满，仅可查看。", "Roster full. Review only.") :
                league.MobaLineupLocked ? Localize("阵容已锁定，不能预选首发。", "Lineup locked. Starting slots are unavailable.") :
                league.NeedsStartingPlayers ? Localize("签约后自动补入首发 · ", "On signing, fills the vacancy at ") +
                    AssignedRole(draft, members.Length) : PlacementHint();
            void Compare(int index)
            {
                slot = index;
                var tab = (RectTransform)tabs.Find($"1 ({index})");
                highlight.anchoredPosition = tab.anchoredPosition;
                highlight.sizeDelta = tab.sizeDelta;
                var member = members[index];
                ShowPerson(current, member.Draft);
                starter.text = Localize("首发 · ", "Starter · ") + member.Draft.PlayerIdentity.Nickname;
                long salary = league.SalaryOn(member, date);
                string delta = FormatMoney(offer.Terms.MonthlySalary - salary, true);
                difference.text = Localize($"现月薪 {Dollars(salary)} · 报价月薪差额 {delta}\n候选人出任 {AssignedRole(draft, index)}",
                    $"Current monthly pay {Dollars(salary)} · Offer difference {delta}\nCandidate at {AssignedRole(draft, index)}");
            }
            for (int i = 0; i < Slots.Length; i++)
            {
                int index = i;
                var tab = tabs.Find($"1 ({i})").GetComponent<Button>();
                tab.gameObject.SetActive(i < members.Length);
                tab.GetComponentInChildren<Text>(true).text = SlotLabel(i);
                tab.onClick.AddListener(() => Compare(index));
            }
            tabs.gameObject.SetActive(members.Length > 0);
            current.gameObject.SetActive(members.Length > 0);
            if (members.Length > 0)
            {
                LayoutRebuilder.ForceRebuildLayoutImmediate(tabs);
                int preferred = candidate == selected && plannedSlot >= 0 ? plannedSlot : RoleIndex(draft);
                Compare(preferred < members.Length ? preferred : 0);
            }
            FitLabels(shell);
        }

        private string ProspectAbilities(Candidate candidate, LegacyOpeningScouting.Report report) =>
            ScoutedAbilities(league, candidate.Player, league.RecruitedMemberId(candidate.Sequence), report);

        internal static string ScoutedAbilities(LegacyOpeningLeague league, LegacyStarterRoster.Starter player,
            int id, LegacyOpeningScouting.Report? knowledge = null)
        {
            var labels = league.GameType == LegacyOpeningConfig.Game.FPS ? LegacyOpeningPlayerAbility.FpsLabels :
                new[] { Localize("对线", "Laning"), Localize("团战", "Teamfights"), Localize("补刀", "Farming"),
                    Localize("意识", "Awareness"), Localize("判断", "Judgment") };
            var estimates = ScoutedAbilityValues(player, id, knowledge);
            return string.Join(" · ", estimates.Select((value, index) => labels[index] + " " + value));
        }

        private static string[] ScoutedAbilityValues(LegacyStarterRoster.Starter player,
            int id, LegacyOpeningScouting.Report? knowledge)
        {
            if (knowledge is not { } report || report.Current >= 1f)
                return player.Abilities.Select(value => ((int)value).ToString(System.Globalization.CultureInfo.InvariantCulture)).ToArray();
            // EMTeamMemberInvestigate seeds both bounds identically, so share their two draws per attribute.
            var values = player.Abilities;
            var order = new System.Random(id);
            var bounds = new System.Random(id);
            var clear = new System.Collections.Generic.HashSet<int>();
            while (clear.Count < (int)(report.Current * values.Count))
                clear.Add(order.Next() % values.Count);
            return values.Select((value, index) =>
            {
                float estimate = value * (.9f + (float)bounds.NextDouble() * (1.1f - .9f));
                int offset = bounds.Next() % 15;
                return clear.Contains(index) ? ((int)value).ToString() :
                    report.Current + report.Potential == 0 ? Localize("未知", "Unknown") :
                    $"{Math.Max(1, (int)(estimate + (offset - 25)))}–{Math.Min(100, (int)(estimate + (offset + 5)))}";
            }).ToArray();
        }

        private RectTransform ProfilePerson(Transform source, Transform shell, float x) =>
            ProfilePerson(source, shell, x, font);

        internal static RectTransform ProfilePerson(Transform source, Transform shell, float x,
            Font font)
        {
            // Reuse the roster identity and portrait without binding club-only actions or hidden potential.
            var person = (RectTransform)UnityEngine.Object.Instantiate(source, shell, false);
            person.anchorMin = person.anchorMax = new Vector2(x, .76f);
            person.pivot = new Vector2(.5f, 1);
            person.anchoredPosition = Vector2.zero;
            foreach (Transform child in person)
                child.gameObject.SetActive(child.name is "Image" or "Head" or "nation" or "name" or "age");
            person.Find("Head/id").gameObject.SetActive(false);
            foreach (var label in person.GetComponentsInChildren<Text>())
                label.font = font;
            foreach (string key in new[] { "name", "nation", "age" })
                person.Find(key).GetComponent<Text>().enabled = false;
            void Widen(string path, float width)
            {
                var rect = (RectTransform)person.Find(path);
                rect.pivot = new Vector2(0, .5f);
                rect.anchoredPosition = new Vector2(path == "name/name" ? 0 : 55, 0);
                rect.sizeDelta = new Vector2(width, 30);
            }
            Widen("name/name", 300);
            Widen("nation/img_nation/nationName", 245);
            MarketLabel(font, "Rating", person, "", 19, .30f, .29f, .99f, .45f);
            MarketLabel(font, "Roles", person, "", 19, .025f, .05f, .99f, .21f);
            return person;
        }

        private void ShowPerson(RectTransform person, LegacyStarterRoster.Starter player) =>
            ShowPerson(person, player, league, date, Slots, SlotLabel, true);

        internal static void ShowPerson(RectTransform person, LegacyStarterRoster.Starter player,
            LegacyOpeningLeague league, DateTime date, string[] slots, Func<int, string> slotLabel, bool showRating)
        {
            var identity = player.PlayerIdentity;
            person.Find("Head").GetComponent<LegacyRosterFaceView>().Show(identity.Figure, identity.CustomFigure);
            LegacyRosterPortraits.ShowNationFlag(person.Find("nation/img_nation").GetComponent<Image>(), identity.Nation);
            Text Field(string path) => person.Find(path).GetComponent<Text>();
            Field("name/name").text = identity.Name;
            Field("nation/img_nation/nationName").text = LegacyRegionLabels.Origin(
                league.IdentityEditConfig.DisplayNation(identity.Nation, identity.Nation), identity.Nation, identity.Region);
            Field("age/age").text = (date.Year - identity.BirthDate.Year).ToString();
            Field("age/birth").text = FormatDate(identity.BirthDate);
            Field("Rating").text = !showRating ? Localize("能力待考察", "Rating unknown") : Localize("能力 ", "Rating ") + $"{player.GetOverallRating(league.RatingMagnification):0.0}";
            var roles = player.Positions.Select(role => Array.IndexOf(slots, role)).Where(index => index >= 0);
            Field("Roles").text = string.Join(" / ", roles.Select(slotLabel));
        }
    }
}
