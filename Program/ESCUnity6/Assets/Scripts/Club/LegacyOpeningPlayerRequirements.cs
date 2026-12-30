using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using static ESportsClub.Club.LegacyTitleGameSettings;
using Member = ESportsClub.Club.LegacyOpeningLeague.LeagueMember;

namespace ESportsClub.Club
{
    // The roster and transfer views both use UITeamMember's original claim rows.
    internal sealed class LegacyOpeningPlayerRequirements
    {
        private readonly RectTransform teamClaims;
        private readonly List<RectTransform> claimRows = new();

        internal LegacyOpeningPlayerRequirements(RectTransform section)
        {
            teamClaims = section;
            claimRows.Add((RectTransform)section.Find("content/Item"));
        }

        internal void Show(LegacyOpeningContractMarket market, LegacyStarterRoster.Starter draft, Member member, DateTime day)
        {
            var ids = member?.TeamClaims ?? draft.Growth.TeamClaims;
            bool Met(int id) => member == null
                ? market.PlayerClaimMet(draft, id, day)
                : market.ClaimAchieved(member, id, day);

            var title = teamClaims.Find("Title").GetComponent<Text>();
            title.text = Localize("战队要求", "Team requirements");
            FitCaption(title);
            var content = (RectTransform)teamClaims.Find("content");
            float height = ((RectTransform)content.Find("empty")).sizeDelta.y;
            while (claimRows.Count < ids.Count)
                claimRows.Add(UnityEngine.Object.Instantiate(claimRows[0], content, false));
            for (int i = 0; i < claimRows.Count; i++)
            {
                var row = claimRows[i];
                row.gameObject.SetActive(i < ids.Count);
                if (!row.gameObject.activeSelf)
                    continue;
                int id = ids[i];
                var label = row.Find("content").GetComponent<Text>();
                label.text = market.PlayerRequirement(draft, id);
                var rect = label.rectTransform;
                rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.up;
                rect.anchoredPosition = new Vector2(60f, -10f);
                rect.sizeDelta = new Vector2(360f, 30f);
                float lines = Mathf.Max(31f, Mathf.Ceil(label.preferredHeight));
                LegacyRosterFoldout.SetHeight(rect, lines);
                LegacyOpeningPublicityView.ApplySprite(rect.Find("icon").GetComponent<Image>(),
                    Met(id) ? "face_1" : "face_3");
                row.anchoredPosition = new Vector2(0, -height);
                LegacyRosterFoldout.SetHeight(row, lines + 20f);
                height += row.sizeDelta.y;
            }
            LegacyRosterFoldout.SetHeight(content, height);
            teamClaims.GetComponentInChildren<LegacyRosterFoldout>(true).ResizeExpanded(37f + height, reset: true);
        }
    }
}
