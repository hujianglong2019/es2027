using System;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using static ESportsClub.Club.LegacyTitleGameSettings;
using static ESportsClub.Club.LegacyOpeningPlayerContractSheet;
using Social = ESportsClub.Club.LegacyOpeningSocialPanel;

namespace ESportsClub.Club
{
    internal sealed partial class LegacyOpeningFreeMarketView
    {
        internal static void BindCandidateRelations(RectTransform profile, Font font, LegacyOpeningLeague league, DateTime date,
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
            ConnectRelationships(profile, font, league, date, draft, id, report, rival, open);
        }

        private static void ConnectRelationships(RectTransform profile, Font font, LegacyOpeningLeague league, DateTime date,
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
                // Keep lifetime tied to the originating profile even when it is a small contract panel.
                var frame = profile.GetComponentInParent<LegacyOpeningHomeView>();
                var anchor = frame != null ? (RectTransform)frame.transform :
                    (RectTransform)profile.GetComponentInParent<Canvas>().rootCanvas.transform;
                layer.anchorMin = layer.anchorMax = layer.pivot = new Vector2(.5f, .5f);
                layer.sizeDelta = Vector2.Max(anchor.rect.size, new Vector2(1920, 1080));
                layer.position = anchor.TransformPoint(anchor.rect.center);
                layer.localScale = Vector3.one * (anchor.lossyScale.x / profile.lossyScale.x);
                layer.gameObject.AddComponent<CanvasGroup>().ignoreParentGroups = true;
                layer.gameObject.AddComponent<Image>().color = new Color(0, 0, 0, .76f);
                var panel = Social.LoadPanel("team_relations", layer, "Candidate Relationships", font);
                var tabs = Social.Shell(panel, font, Localize("团队建设", "Team Building"),
                    "Candidate Relationship Title", "Close Candidate Relationships", () =>
                    {
                        if (layer == null || !layer.gameObject.activeSelf)
                            return;
                        layer.gameObject.SetActive(false);
                        UnityEngine.Object.Destroy(layer.gameObject);
                        controls.interactable = true;
                        open.Select();
                    });
                tabs.Find("Btn_Select").gameObject.SetActive(false);
                var paper = Rect("Relationship Surface", panel, 0, 0, 1, 1);
                paper.SetAsFirstSibling();
                paper.gameObject.AddComponent<Image>().color = new Color32(24, 27, 40, 255);
                ShowRelationships(panel, font, league, date, draft, id, rival, report);
            });
        }

        private static void ShowRelationships(RectTransform panel, Font font, LegacyOpeningLeague league, DateTime date,
            LegacyStarterRoster.Starter draft, int id, LegacyOpeningLeague.LeagueMember rival, LegacyOpeningScouting.Report report)
        {
            var team = league.AllPlayerMembers.ToArray();
            var model = league.TeamRelations;
            var template = Resources.Load<GameObject>("UI/Club/market_relationships").transform;
            var page = panel.Find("Relation");
            page.Find("TeamBuildingPanel").gameObject.SetActive(false);
            page.Find("Emotion").gameObject.SetActive(false);
            var activity = page.Find("Activity");
            Social.Copy(activity, "Text").text = Localize("团建活动", "Team activities");
            var locked = activity.Find("Lock");
            var padlock = locked.Find("Image").GetComponent<Image>().sprite;
            locked.gameObject.SetActive(false);
            foreach (Transform item in activity.Find("Items"))
            {
                item.gameObject.SetActive(true);
                item.Find("Doing").gameObject.SetActive(false);
                item.Find("Empty").gameObject.SetActive(true);
                var add = item.Find("Empty/Add").GetComponent<Button>();
                add.interactable = false;
                add.GetComponent<Image>().sprite = padlock;
                add.GetComponent<Image>().preserveAspect = true;
            }

            var strip = page.Find("Member");
            Social.Copy(strip, "Text").text = Localize("选手", "Players");
            strip.Find("i").gameObject.SetActive(false);
            var scroll = strip.Find("ScrollView").GetComponent<ScrollRect>();
            var list = scroll.content;
            list.GetComponent<HorizontalLayoutGroup>().enabled = false;
            list.GetComponent<ContentSizeFitter>().enabled = false;
            const float step = 119;
            list.sizeDelta = new Vector2(step * (team.Length + 1), 127);
            scroll.horizontal = true;
            scroll.vertical = false;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            var tabs = new RectTransform[team.Length + 1];

            var map = page.Find("Relation");
            map.Find("i").gameObject.SetActive(false);
            var heading = Social.Copy(map, "Text");
            Social.Place(heading.transform, 6, 0, 215, 38);
            heading.text = Localize("关系网", "Relationship Map");
            heading.alignment = TextAnchor.MiddleLeft;
            heading.resizeTextMaxSize = 19;
            var pan = map.Find("Scroll View").GetComponent<ScrollRect>();
            pan.viewport.gameObject.AddComponent<LegacyOpeningRelationZoom>().Bind(pan);
            var content = pan.content;
            foreach (Transform placeholder in content)
                placeholder.gameObject.SetActive(false);
            int focus = 0;
            content.localScale = Vector3.one;
            content.anchoredPosition = Vector2.zero;
            var graph = Rect("Relationship Graph", content, 0, 0, 1, 1);
            LegacyOpeningSalaryEmotionView mood = null;
            mood = new LegacyOpeningSalaryEmotionView(map, font, null, null, RefreshMood);
            var edges = Rect("Connections", graph, 0, 0, 1, 1);
            var nodes = new RectTransform[team.Length + 1];
            var labels = new Text[nodes.Length];
            Color[] colors = { Color.red, new(1, .5586207f, 0), new(.9034482f, 1, 0),
                new(0, 1, .6689656f), new(.1586206f, 1, 0) };
            var owner = (RectTransform)panel.parent;
            Transform candidate = null, memberSide = null;
            LegacyOpeningPlayerDetail detail = null;
            LegacyOpeningLeague.LeagueMember inspected = null;
            LegacyOpeningMobaPickSelector memberPool = null;

            for (int i = 0; i <= LegacyOpeningRecruitment.RosterLimit; i++)
            {
                var tab = (RectTransform)list.Find(i == 0 ? "Target" : i == 1 ? "M1" : $"M1 ({i - 1})");
                tab.gameObject.SetActive(i < tabs.Length);
                if (i >= tabs.Length)
                    continue;
                tabs[i] = tab;
                int index = i;
                var player = i == 0 ? draft : team[i - 1].Draft;
                Social.Place(tab, step * i, 0, step, 127);
                var head = (RectTransform)tab.Find("Head");
                head.anchoredPosition = new Vector2(58, -46);
                head.GetComponent<Button>().enabled = false;
                LegacyOpeningTeamBuildingView.ShowDraftPortrait(head, player);
                var name = Social.Copy(head, "nickname");
                name.text = player.PlayerIdentity.Nickname;
                name.resizeTextMinSize = 11;
                var stars = head.Find("Overall");
                stars.gameObject.SetActive(i > 0 || report.FullKnowledge);
                if (stars.gameObject.activeSelf)
                    LegacyRosterStars.Bind(stars).Show(player.GetPotentialRating(league.RatingMagnification),
                        player.GetOverallRating(league.RatingMagnification));
                foreach (var graphic in tab.GetComponentsInChildren<Graphic>(true))
                    graphic.raycastTarget = false;
                Social.Wire(tab, $"Relationship Roster {i}", () =>
                {
                    Focus(index);
                    Inspect(index);
                });
            }

            for (int i = 0; i < nodes.Length; i++)
            {
                int index = i;
                var player = i == 0 ? draft : team[i - 1].Draft;
                var node = nodes[i] = (RectTransform)UnityEngine.Object.Instantiate(template.Find("Players/Player"), graph, false);
                node.name = "Relationship Player " + i;
                node.anchorMin = node.anchorMax = new Vector2(.5f, .5f);
                node.sizeDelta = new Vector2(124, 110);
                node.localScale = Vector3.one * (team.Length >= 8 ? .9f : 1);
                var head = (RectTransform)node.Find("Head");
                head.localScale = Vector3.one * .3f;
                head.anchoredPosition = Vector2.up * 24;
                var ring = (RectTransform)head.Find("Image (1)");
                ring.SetAsFirstSibling();
                ring.sizeDelta = new Vector2(220, 220);
                ring.GetComponent<Image>().color = new Color32(255, 210, 104, 255);
                LegacyOpeningTeamBuildingView.ShowDraftPortrait(head.Find("Image"), player);
                var stars = (RectTransform)head.Find("overall");
                stars.gameObject.SetActive(i > 0 || report.FullKnowledge);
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
                    if (!button.isActiveAndEnabled || !button.IsInteractable())
                        return;
                    LegacyTitleSettingsView.PlayClick();
                    Inspect(index);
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
                Place(name.rectTransform, -21, 124, 24);
                name.supportRichText = false;
                name.resizeTextForBestFit = true;
                name.resizeTextMinSize = 11;
                name.resizeTextMaxSize = 18;
                name.font = font;
                name.fontSize = 18;
                name.alignment = TextAnchor.MiddleCenter;
                name.text = player.PlayerIdentity.Nickname;
                if (i == 0)
                    name.color = new Color32(255, 210, 104, 255);
                var badge = (RectTransform)UnityEngine.Object.Instantiate(template.Find("RelationTexts/Relation"), node, false);
                badge.name = "Relation";
                Place(badge, -49, 115, 30);
                var label = labels[i] = badge.Find("Text").GetComponent<Text>();
                label.font = font;
                label.fontSize = label.resizeTextMaxSize = 19;
                label.resizeTextMinSize = 12;
                label.resizeTextForBestFit = true;
                label.supportRichText = false;
                label.rectTransform.anchorMin = Vector2.zero;
                label.rectTransform.anchorMax = Vector2.one;
                label.rectTransform.offsetMin = label.rectTransform.offsetMax = Vector2.zero;
                foreach (var graphic in node.GetComponentsInChildren<Graphic>(true))
                    graphic.raycastTarget = graphic == hit;
            }
            Focus(0);
            Inspect(0);

            void FitSide(Transform window)
            {
                var rect = (RectTransform)window;
                rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(.5f, .5f);
                rect.anchoredPosition = new Vector2(715, -8);
                rect.sizeDelta = new Vector2(465, 875);
                LegacyOpeningCareerMenu.Bind(window, "Btn_Close", "Close Relationship Profile",
                    () => window.gameObject.SetActive(false)).transform.SetAsLastSibling();
            }

            void Inspect(int index)
            {
                inspected = index == 0 ? null : team[index - 1];
                if (index == 0)
                {
                    if (memberSide != null)
                        memberSide.gameObject.SetActive(false);
                    if (candidate == null)
                    {
                        candidate = LegacyOpeningCareerMenu.Instantiate("UI/Club/player_side", owner,
                            "Relationship Candidate Profile", font).transform;
                        FitSide(candidate);
                        var body = PrepareProfile(candidate, font, league, date, draft,
                            LegacyOpeningCoachView.TrainingPositionName(draft.Positions[0]),
                            rival == null ? Localize("自由选手", "Free agent") : Localize("转会目标", "Transfer target"),
                            out var profileScroll);
                        BindScoutingSide(owner, font, league, date, body, profileScroll, draft, id, report, rival,
                            Localize("签约前关系预览", "Relationship preview"), null, preview: true);
                    }
                    candidate.gameObject.SetActive(true);
                    return;
                }

                candidate.gameObject.SetActive(false);
                if (memberSide == null)
                {
                    detail = LegacyOpeningFpsTacticManagerView.CreateProfile(owner, out var window);
                    memberSide = window.transform;
                    memberSide.name = "Relationship Club Profile";
                    FitSide(memberSide);
                    var profileScroll = (RectTransform)detail.GetComponentInParent<ScrollRect>(true).transform;
                    profileScroll.anchoredPosition = new Vector2(232.5f, -460);
                    profileScroll.sizeDelta = new Vector2(435, 803);
                    BindCaptions(window)();
                    if (league.GameType == LegacyOpeningConfig.Game.MOBA)
                    {
                        var more = detail.GetComponentInChildren<LegacyOpeningHeroPool>(true)
                            .transform.Find("DetailBtn").GetComponent<Button>();
                        more.interactable = true;
                        more.onClick.AddListener(() => OpenMemberPool(more));
                    }
                }
                memberSide.gameObject.SetActive(true);
                Social.Copy(memberSide, "Title/Text").text = LegacyOpeningCommunicationView.MemberName(inspected);
                detail.SetVisible(true);
                detail.SetClubAndLeague(league.PlayerClub, league.GetDomesticLeagueName(league.GetEnrolledLeagueId(date)),
                    league.IdentityEditConfig.Colors);
                detail.Show(inspected, league, LegacyOpeningCoachView.TrainingPositionName, date);
                detail.ShowOverview();
            }

            void OpenMemberPool(Button more)
            {
                // UITeamMemberHeroPool follows the inspected portrait, not the graph centre.
                if (!more.isActiveAndEnabled || !more.IsInteractable() || inspected == null ||
                    !league.AllPlayerMembers.Contains(inspected)) return;
                var controls = ProfileControls(owner);
                if (memberPool == null)
                {
                    memberPool = UnityEngine.Object.Instantiate(
                        Resources.Load<LegacyOpeningMobaPickSelector>("UI/Club/moba_pick_preferences"), owner, false);
                    memberPool.name = "Relationship Member Hero Pool";
                    memberPool.GetComponent<Image>().raycastTarget = true;
                    ProfileControls((RectTransform)memberPool.transform).ignoreParentGroups = true;
                    memberPool.Closed += () =>
                    {
                        controls.interactable = true;
                        if (more.isActiveAndEnabled) more.Select();
                    };
                }
                controls.interactable = false;
                memberPool.InspectPool(league, inspected);
            }

            float Distance(int from, int to)
            {
                if (from != 0 && to != 0)
                    return model.RelationValue(team[from - 1].Id, team[to - 1].Id);
                return model.CandidateDistance(team[(from == 0 ? to : from) - 1], id,
                    rival?.Personality ?? draft.Growth.Personality, rival, from == 0);
            }

            void RefreshMood()
            {
                float extra = 620 * (focus == 0 ? mood.ShowCandidate() : mood.Show(model, team[focus - 1].Id));
                ((RectTransform)pan.transform).offsetMax = new Vector2(0, -40 - extra);
                content.sizeDelta = new Vector2(715, 557 - extra);
                graph.localScale = Vector3.one * ((557 - extra) / 557);
            }

            void Focus(int center)
            {
                // The roster changes the centre. A graph click only inspects, preserving pan and zoom.
                Clear(edges);
                focus = center;
                RefreshMood();
                pan.StopMovement();
                content.localScale = Vector3.one;
                content.anchoredPosition = Vector2.zero;
                scroll.StopMovement();
                float width = scroll.viewport.rect.width;
                float left = step * center;
                float x = Mathf.Clamp(-list.anchoredPosition.x, left + step - width, left);
                list.anchoredPosition = new Vector2(-Mathf.Clamp(x, 0, Mathf.Max(0, list.sizeDelta.x - width)), 0);
                for (int i = 0; i < tabs.Length; i++)
                    tabs[i].Find("Image").gameObject.SetActive(i == center);
                int ordinal = 0;
                for (int i = 0; i < nodes.Length; i++)
                {
                    var node = nodes[i];
                    node.Find("Head/Image (1)").gameObject.SetActive(i == center);
                    var badge = node.Find("Relation").GetComponent<Image>();
                    if (i == center)
                    {
                        node.anchoredPosition = Vector2.zero;
                        labels[i].text = i == 0 ? Localize("候选人", "Candidate") : Localize("本队选手", "Club player");
                        badge.color = new Color32(80, 114, 158, 255);
                        continue;
                    }
                    // Keep the original order, 150 degree origin and one mark per five points.
                    float angle = (150 - 360f * ordinal++ / team.Length) * Mathf.Deg2Rad;
                    float value = Distance(i, center);
                    int state = (int)LegacyOpeningTeamRelations.ClassifyRelation(value);
                    int marks = 1 + (int)(value / 5);
                    Color color = colors[state + 2];
                    labels[i].text = LegacyOpeningTeamActivityCard.RelationName(state);
                    badge.color = Color.Lerp(color, Color.black, .45f);
                    var end = node.anchoredPosition = new Vector2(Mathf.Cos(angle) * (241 + 2 * marks),
                        Mathf.Sin(angle) * (188 + 1.2f * marks));
                    var line = (RectTransform)UnityEngine.Object.Instantiate(template.Find("Arrows/Arrow"), edges, false);
                    line.name = "Link " + i;
                    line.anchorMin = line.anchorMax = line.pivot = new Vector2(.5f, .5f);
                    line.anchoredPosition = end * .5f;
                    line.localRotation = Quaternion.Euler(0, 0, Mathf.Atan2(end.y, end.x) * Mathf.Rad2Deg);
                    line.sizeDelta = new Vector2(24 * marks + 20, 53);
                    line.localScale = Vector3.one * Mathf.Min(.54f, (end.magnitude - 116) / (line.sizeDelta.x + 40));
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
    }
}
