using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using static ESportsClub.Club.LegacyOpeningSocialPanel;
using static ESportsClub.Club.LegacyTitleGameSettings;
using Member = ESportsClub.Club.LegacyOpeningLeague.LeagueMember;
using Relations = ESportsClub.Club.LegacyOpeningTeamRelations;

namespace ESportsClub.Club
{
    internal sealed partial class LegacyOpeningTeamHomeView
    {
        private LegacyOpeningTeamConditionHints conditionHints;

        private void BindConditionHints(Transform card, Member member)
        {
            conditionHints ??= new LegacyOpeningTeamConditionHints(root, frame, font);
            conditionHints.Bind(card, member, league, day, id =>
            {
                if (IsOpen && Own) OpenMood?.Invoke(id);
            });
        }

        private void HideConditionHint() => conditionHints?.Hide();
    }

    // The roster, pre-match tactics and manager BP all use UITeamMemberItemBaseinfo.
    internal sealed class LegacyOpeningTeamConditionHints
    {
        private readonly RectTransform root, frame;
        private readonly Font font;
        private RectTransform moodDetail, moraleDetail;
        private Image hintSource;
        private LegacyOpeningLeague league;
        private DateTime day;

        internal LegacyOpeningTeamConditionHints(RectTransform root, RectTransform frame, Font font)
        {
            this.root = root;
            this.frame = frame;
            this.font = font;
        }

        internal void Bind(Transform card, Member member, LegacyOpeningLeague state, DateTime currentDay,
            Action<int> open)
        {
            var mood = card.Find("Emotion").GetComponent<Image>();
            var morale = card.Find("Morale").GetComponent<Image>();
            var emotion = Attach(mood, () => ShowMoodHint(mood, member.Id));
            BindMorale(morale, member.Id, state, currentDay);
            emotion.BindClick(mood, () =>
            {
                Hide();
                if (mood.gameObject.activeInHierarchy)
                    open(member.Id);
            });
        }

        internal void BindMorale(Image icon, int memberId, LegacyOpeningLeague state, DateTime currentDay,
            Func<float> rivalMorale = null, Image hit = null, Func<bool> available = null)
        {
            league = state;
            day = currentDay;
            Attach(hit != null ? hit : icon, () =>
            {
                if (available == null || available())
                    ShowMoraleHint(icon, memberId, rivalMorale?.Invoke());
            });
        }

        private LegacyTeamMoodTarget Attach(Image icon, Action show)
        {
            icon.raycastTarget = true;
            var target = icon.GetComponent<LegacyTeamMoodTarget>() ?? icon.gameObject.AddComponent<LegacyTeamMoodTarget>();
            target.Show = () =>
            {
                Hide();
                hintSource = icon;
                show();
            };
            target.Hide = () =>
            {
                if (hintSource == icon) Hide();
            };
            return target;
        }

        internal void Hide()
        {
            hintSource = null;
            if (moodDetail != null) moodDetail.gameObject.SetActive(false);
            if (moraleDetail != null) moraleDetail.gameObject.SetActive(false);
        }

        private void PlaceHint(RectTransform hint, Image icon)
        {
            hint.gameObject.SetActive(true);
            hint.SetAsLastSibling();
            foreach (var graphic in hint.GetComponentsInChildren<Graphic>(true))
                graphic.raycastTarget = false;
            LayoutRebuilder.ForceRebuildLayoutImmediate(hint);
            var bounds = root.rect;
            float scale = Mathf.Min(frame.localScale.x, (bounds.height - 16) / hint.rect.height,
                (bounds.width - 16) / hint.rect.width);
            hint.localScale = Vector3.one * scale;
            hint.anchorMin = hint.anchorMax = hint.pivot = Vector2.one * .5f;
            Vector2 point = root.InverseTransformPoint(icon.transform.position);
            var half = hint.rect.size * (.5f * scale);
            Vector2 available = bounds.size * .5f - half - Vector2.one * 8;
            float offset = half.x + (icon.rectTransform.rect.width * .5f + 4) * scale;
            float x = point.x + offset > available.x ? point.x - offset : point.x + offset;
            hint.anchoredPosition = new Vector2(Mathf.Clamp(x, -available.x, available.x),
                Mathf.Clamp(point.y, -available.y, available.y));
        }

        private void ShowMoodHint(Image icon, int id)
        {
            moodDetail ??= LoadPanel("team_emotion_hint", root, "Team Mood Hint", font);
            var emotion = league.GetPlayerCardEmotion(id);
            moodDetail.Find("Title/Image").GetComponent<Image>().sprite = icon.sprite;
            Copy(moodDetail, "Title/Text").text = emotion.Angry ? Localize("愤怒", "Angry") :
                emotion.Discontent ? Localize("不满", "Unhappy") : Relations.MoodName(emotion.Mood);
            var item = moodDetail.Find("EmotionItem");
            var reasons = league.TeamRelations.RenewalConcernSummary(id).Replace(" / ", "\n");
            var match = league.TeamRelations.MatchMoodSummary(id);
            item.gameObject.SetActive(reasons.Length + match.Length > 0);
            if (item.gameObject.activeSelf)
            {
                var content = Copy(item, "Content");
                foreach (Transform child in content.transform)
                    if (child.TryGetComponent<Text>(out var type)) type.text = Localize("原因", "Reason");
                content.text = string.Join("\n", new[] { reasons, match }.Where(s => s.Length > 0));
                content.resizeTextForBestFit = false;
                content.fontSize = 16;
            }
            PlaceHint(moodDetail, icon);
        }

        private void ShowMoraleHint(Image icon, int id, float? rivalMorale)
        {
            moraleDetail ??= LoadPanel("team_morale_hint", root, "Team Morale Hint", font);
            var self = moraleDetail.Find("Self");
            self.gameObject.SetActive(!rivalMorale.HasValue);
            moraleDetail.Find("Other").gameObject.SetActive(rivalMorale.HasValue);
            Copy(moraleDetail, "CurrentMorale/Text").text = Localize("当前士气", "Morale");
            var state = Copy(moraleDetail, "CurrentMorale/State");
            // UIMoraleDetail.Show only exposes the grade for members of another team.
            if (rivalMorale is float value)
            {
                state.text = Relations.MoraleName(Relations.ClassifyMorale(value));
                Copy(moraleDetail, "Other/Text").text = Localize("只能查看自己战队选手的士气详情",
                    "Morale details are only available for players on your team.");
                PlaceHint(moraleDetail, icon);
                return;
            }
            var model = league.TeamRelations;
            var current = model.GetMorale(id);
            var adjustment = model.GetMoraleAdjustment(id);
            var other = model.GetBaseMorale(id);
            state.text = Relations.MoraleName(model.GetMoraleState(id));
            Copy(self, "CurrentMoraleValue/Text").text = Localize("当前士气值", "Current value");
            var amount = Copy(self, "CurrentMoraleValue/Value");
            amount.color = icon.color;
            amount.text = current.ToString("0.0", CultureInfo.InvariantCulture);

            string Delta(string label, float change)
            {
                string color = change < 0 ? "#FF7777" : "#8FFF00";
                string value = change.ToString("+0.0;-0.0;0.0", CultureInfo.InvariantCulture);
                return $"{label}    <color={color}>{value}</color>";
            }

            void Section(string name, string heading, List<string> rows)
            {
                // Each original section uses the same name for its title container and value.
                foreach (Transform node in self)
                {
                    if (node.name != name) continue;
                    if (node.TryGetComponent<Text>(out var text))
                    {
                        text.supportRichText = true;
                        text.text = rows.Count == 0 ? Localize("无", "None") : string.Join("\n", rows);
                    }
                    else Copy(node, "Text").text = heading;
                }
            }
            var continuous = new List<string>();
            if (Math.Abs(adjustment - other) >= .05f)
                continuous.Add(Delta(Localize("情绪", "Mood"), adjustment - other));
            if (Math.Abs(current - adjustment) >= .05f)
                continuous.Add(Delta(Localize("耐力", "Endurance"), current - adjustment));
            Section("Fixed", Localize("固定影响", "Ongoing effects"), continuous);

            var recent = new List<string>();
            foreach (var result in model.Visible(day).Where(r => r.Day >= day.AddDays(-30)))
            {
                var change = result.MoraleChanges.FirstOrDefault(m => m.MemberId == id);
                if (Math.Abs(change.Amount) < .05f) continue;
                recent.Add(Delta(Localize($"团建 {result.Day:MM/dd}", $"Team event {result.Day:MM/dd}"), change.Amount));
                other -= change.Amount;
                if (recent.Count == 3) break;
            }
            if (Math.Abs(other) >= .05f)
                recent.Add(Delta(Localize("其他累计", "Other changes"), other));
            Section("Change", Localize("近期变化", "Recent changes"), recent);
            PlaceHint(moraleDetail, icon);
        }
    }
}
