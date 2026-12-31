using UnityEngine;
using UnityEngine.UI;
using static ESportsClub.Club.LegacyOpeningSocialPanel;
using Member = ESportsClub.Club.LegacyOpeningLeague.LeagueMember;

namespace ESportsClub.Club
{
    internal sealed partial class LegacyOpeningTeamRelationsView
    {
        private static readonly Color[] RelationColors =
        {
            Color.red, new(1, .5586207f, 0), new(.9034482f, 1, 0), new(0, 1, .6689656f), new(.1586206f, 1, 0)
        };
        internal static Color RelationColor(int state) => RelationColors[state + 2];

        private readonly RectTransform[] nodes = new RectTransform[LegacyOpeningRecruitment.RosterLimit];
        private readonly RectTransform[] arrows = new RectTransform[LegacyOpeningRecruitment.RosterLimit - 1];
        private readonly RectTransform[] marks = new RectTransform[LegacyOpeningRecruitment.RosterLimit - 1];
        private readonly ScrollRect memberScroll, graph;
        private readonly Transform tabs;

        private static void PrepareStars(Transform strip)
        {
            var front = strip.Find("starMask");
            if (front.TryGetComponent<Mask>(out var mask))
                mask.enabled = false;
            front.GetComponent<Image>().enabled = false;
            foreach (var track in new[] { front, strip.Find("bg") })
            {
                var first = (RectTransform)track.GetChild(0);
                float width = ((RectTransform)track).sizeDelta.x / 5;
                for (int i = 0; i < 5; i++)
                {
                    var star = i == 0 ? first : Clone(first, track, "Star " + i);
                    Place(star, width * i, 0, width, width);
                    var image = star.GetComponent<Image>();
                    image.raycastTarget = false;
                    if (track == front)
                    {
                        image.type = Image.Type.Filled;
                        image.fillMethod = Image.FillMethod.Horizontal;
                        image.fillOrigin = (int)Image.OriginHorizontal.Left;
                    }
                }
            }
        }

        private void UpdateStars(Transform strip, Member member)
        {
            float score = member.Draft.GetOverallRating(league.RatingMagnification) / 20f;
            var front = strip.Find("starMask");
            for (int i = 0; i < 5; i++)
                front.GetChild(i).GetComponent<Image>().fillAmount = Mathf.Clamp01(score - i);
        }

        private void BuildGraph()
        {
            var content = graph.content;
            // The source prefab starts at half scale. ShowGraph fits the actual
            // roster to the viewport, so applying that initial zoom a second time
            // would shrink labels and move the center into the top-left quadrant.
            graph.viewport.gameObject.AddComponent<LegacyOpeningRelationZoom>().Bind(graph);
            var players = content.Find("Players");
            var edges = content.Find("Arrows");
            var texts = content.Find("RelationTexts");
            edges.SetAsFirstSibling();
            var person = players.Find("Player");
            var arrow = edges.Find("Arrow");
            var relation = texts.Find("Relation");
            person.gameObject.SetActive(false);
            arrow.gameObject.SetActive(false);
            relation.gameObject.SetActive(false);
            for (int i = 0; i < nodes.Length; i++)
            {
                int slot = i;
                var node = nodes[i] = Clone(person, players, $"Team Graph Member {i}");
                Wire(node, node.name, () => InspectMember(roster[slot]));
                var head = node.Find("Head");
                foreach (string layer in new[] { "Image", "Image (1)" })
                {
                    var portrait = (RectTransform)head.Find(layer);
                    portrait.localScale = Vector3.one * .61f;
                    portrait.anchoredPosition = new Vector2(0, 9);
                }
                var backing = head.Find("Image (1)");
                backing.SetAsFirstSibling();
                backing.localScale = Vector3.one * .89f;
                backing.gameObject.SetActive(true);
                var nickname = Copy(head, "nickname");
                Place(nickname.transform, -5, -3, 210, 36);
                nickname.fontSize = nickname.resizeTextMaxSize = 30;
                nickname.alignment = TextAnchor.MiddleCenter;
                var stars = (RectTransform)head.Find("overall");
                stars.localScale = Vector3.one * 1.45f;
                stars.anchoredPosition = new Vector2(0, -57);
                PrepareStars(stars);
                if (i >= arrows.Length)
                    continue;
                arrows[i] = Clone(arrow, edges, $"Team Relation Arrow {i}");
                marks[i] = Clone(relation, texts, $"Team Relation Label {i}");
                marks[i].GetComponent<Image>().raycastTarget = false;
                var label = Copy(marks[i], "Text");
                label.name = $"Team Relation Pair {i}";
                label.resizeTextMaxSize = 27;
                label.fontSize = 27;
            }
        }

        private void ShowGraph(float reserved)
        {
            float height = 533 - 620 * reserved;
            Place(graph.transform, 0, 84 + 620 * reserved, 736, height);
            var offsets = new Vector2[roster.Length];
            // On a crowded ring a nearby player's caption can cover the next player's name.
            // Account for the 210-wide portrait and its relation tag before fitting the graph.
            float innerRadius = roster.Length >= 8 ? 165f / Mathf.Sin(Mathf.PI / (roster.Length - 1)) : 0;
            Vector2 min = Vector2.zero, max = Vector2.zero;
            int others = 0;
            for (int i = 0; i < nodes.Length; i++)
            {
                var node = nodes[i];
                node.gameObject.SetActive(i < roster.Length);
                if (i >= roster.Length)
                    continue;
                var member = roster[i];
                bool center = member.Id == focusedMember;
                var head = node.Find("Head");
                LegacyOpeningTeamBuildingView.ShowPortrait(head.Find("Image"), member);
                SetNickname(head, member);
                head.Find("Image (1)").GetComponent<Image>().color = center
                    ? new Color(.12f, .28f, .33f, .88f) : new Color(.11f, .12f, .18f, .76f);
                UpdateStars(head.Find("overall"), member);
                if (center)
                    continue;
                // UITeamRelation uses the teammate's distance to the selected player, not the reverse.
                float value = model.RelationValue(member.Id, focusedMember);
                int state = (int)LegacyOpeningTeamRelations.ClassifyRelation(value);
                int segments = 1 + (int)(value / 5);
                float angle = 150f - others * 360f / (roster.Length - 1);
                Vector2 direction = new(Mathf.Cos(angle * Mathf.Deg2Rad), Mathf.Sin(angle * Mathf.Deg2Rad));
                offsets[i] = direction * Mathf.Max(innerRadius, 270 + 24 * segments);
                min = Vector2.Min(min, offsets[i]);
                max = Vector2.Max(max, offsets[i]);
                var arrow = arrows[others];
                arrow.gameObject.SetActive(true);
                arrow.localEulerAngles = new Vector3(0, 0, angle);
                arrow.sizeDelta = new Vector2(segments * 24 + 20, 53);
                var ticks = arrow.Find("Rects");
                while (ticks.childCount < segments)
                    Clone(ticks.GetChild(0), ticks, "Rect");
                var color = RelationColor(state);
                for (int tick = 0; tick < ticks.childCount; tick++)
                {
                    var part = (RectTransform)ticks.GetChild(tick);
                    part.gameObject.SetActive(tick < segments);
                    part.anchoredPosition = Vector2.right * ((tick - (segments - 1) * .5f) * 24);
                    part.GetComponent<Image>().color = color;
                    part.GetComponent<Image>().raycastTarget = false;
                }
                var mark = marks[others];
                mark.gameObject.SetActive(true);
                mark.GetComponent<Image>().color = Color.Lerp(color, Color.black, .45f);
                mark.GetComponentInChildren<Text>(true).text = RelationName(state);
                others++;
            }
            for (int i = others; i < arrows.Length; i++)
            {
                arrows[i].gameObject.SetActive(false);
                marks[i].gameObject.SetActive(false);
            }
            // Reserve room for the outer portraits and their labels before applying the wheel zoom.
            Vector2 span = max - min + new Vector2(260, 310);
            float scale = Mathf.Clamp(Mathf.Min(715 / span.x, (height - 18) / span.y), .4f, .85f);
            Vector2 bounds = Vector2.Max(new Vector2(715, height - 18), span * scale);
            graph.content.sizeDelta = bounds;
            Vector2 origin = new Vector2(bounds.x, -bounds.y) / 2 - (min + max) * (.5f * scale);
            others = 0;
            for (int i = 0; i < roster.Length; i++)
            {
                Vector2 offset = offsets[i] * scale;
                nodes[i].localScale = Vector3.one * scale;
                nodes[i].anchoredPosition = origin + offset;
                if (roster[i].Id == focusedMember)
                    continue;
                arrows[others].localScale = Vector3.one * scale;
                arrows[others].anchoredPosition = origin + offset / 2;
                marks[others].localScale = Vector3.one * Mathf.Clamp(.72f, scale, scale * 1.3f);
                marks[others].anchoredPosition = origin + offset - Vector2.up * (103 * scale);
                others++;
            }
            graph.StopMovement();
            graph.content.localScale = Vector3.one;
            graph.content.anchoredPosition = new Vector2(Mathf.Clamp(357 - origin.x, Mathf.Min(0, 715 - bounds.x), 0),
                Mathf.Clamp(-origin.y - (height - 18) / 2, 0, Mathf.Max(0, bounds.y - height + 18)));
        }
    }
}
