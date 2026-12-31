using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using static ESportsClub.Club.LegacyTitleGameSettings;
using Object = UnityEngine.Object;
using Comparison = ESportsClub.Club.LegacyOpeningContractMarket.Comparison;
using FilterKind = ESportsClub.Club.LegacyOpeningContractMarket.FilterKind;
using Condition = ESportsClub.Club.LegacyOpeningContractMarket.MarketCondition;

namespace ESportsClub.Club
{
    internal sealed partial class LegacyOpeningContractMarketView
    {
        // Keep edits separate from the saved query until Search is pressed.
        private sealed class MarketRule
        {
            internal readonly Condition Data;
            internal string First, Last;

            internal MarketRule(Condition value)
            {
                Data = value;
                First = value.First.ToString(CultureInfo.InvariantCulture);
                Last = value.Last.ToString(CultureInfo.InvariantCulture);
            }

            internal bool ReadNumbers()
            {
                if (Data.Kind is not (FilterKind.Age or FilterKind.Ability or FilterKind.Value))
                    return Data.Valid;
                if (!long.TryParse(First, out long first) || first < (Data.Kind == FilterKind.Age ? 1 : 0))
                    return false;
                long last = 0;
                if (Data.Compare is Comparison.Between or Comparison.Outside &&
                    (!long.TryParse(Last, out last) || last < first))
                    return false;
                Data.First = first;
                Data.Last = last;
                return Data.Valid;
            }
        }

        private List<MarketRule> pendingRules;
        private void AddRule(FilterKind kind, int ability)
        {
            HideMarketMenu();
            var value = new Condition
            {
                Kind = kind,
                Currency = Currency,
                Compare = kind is FilterKind.Age or FilterKind.Value or FilterKind.Ability
                    ? Comparison.AtLeast : Comparison.Equal,
                First = kind == FilterKind.Age ? 20 : 0,
                Last = kind == FilterKind.Age ? 30 : 0
            };
            if (ability >= 0) value.Option = ability.ToString(CultureInfo.InvariantCulture);
            pendingRules.Add(new MarketRule(value));
            DrawRules();
            LayoutRebuilder.ForceRebuildLayoutImmediate(rules);
            rules.GetComponentInParent<ScrollRect>().verticalNormalizedPosition = 0;
        }

        private void SearchRules(bool advanced)
        {
            HideMarketMenu();
            int invalid = pendingRules.FindIndex(rule => !rule.ReadNumbers());
            if (invalid >= 0)
            {
                marketCount.text = Localize($"请检查第 {invalid + 1} 条条件的数值或范围", $"Check the values in rule {invalid + 1}");
                return;
            }
            if (advanced)
            {
                OpenFilters();
                draftFilters.Clear();
                draftFilters.AddRange(pendingRules.Select(row => row.Data.Copy()));
                EditCondition(-1);
                return;
            }
            var market = league.ContractMarket;
            market.RestoreFilters(pendingRules.Select(row => row.Data));
            pendingRules = null;
            if (!includeUnlisted && market.FreeAgentsOnly && FreeAgentSearchRequested != null)
            {
                Close();
                FreeAgentSearchRequested(followedOnly);
            }
            else
            {
                ResetMarketPage();
                Select(null, null);
            }
            changed();
        }

        private void DrawRules()
        {
            for (int i = rules.childCount - 1; i > 0; i--)
            {
                var old = rules.GetChild(i).gameObject;
                old.SetActive(false);
                Object.Destroy(old);
            }
            pendingRules ??= league.ContractMarket.CaptureFilters().Select(saved => new MarketRule(saved)).ToList();
            var template = rules.GetChild(0);
            for (int i = 0; i < pendingRules.Count; i++)
                BindRule((RectTransform)Object.Instantiate(template, rules, false), pendingRules[i], i);
        }

        private void BindRule(RectTransform row, MarketRule rule, int index)
        {
            var data = rule.Data;
            row.name = "Market Rule " + index;
            var toggle = row.Find("Toggle").GetComponent<Toggle>();
            toggle.SetIsOnWithoutNotify(!data.Disabled);
            toggle.onValueChanged.AddListener(on => data.Disabled = !on);
            void Move(int step)
            {
                int to = index + step;
                if ((uint)to >= pendingRules.Count) return;
                (pendingRules[to], pendingRules[index]) = (pendingRules[index], pendingRules[to]);
                DrawRules();
            }
            Connect(row.Find("MoveUp"), "Move Market Rule Up " + index, () => Move(-1)).interactable = index != 0;
            Connect(row.Find("MoveDown"), "Move Market Rule Down " + index, () => Move(1)).interactable = index + 1 < pendingRules.Count;
            Connect(row.Find("btnDelete"), "Delete Market Rule " + index, () =>
            {
                pendingRules.RemoveAt(index);
                DrawRules();
            });

            var join = row.Find("AndOr").GetComponent<Dropdown>();
            SetDropdown(join, new[] { Localize("且", "AND"), Localize("或", "OR") }, data.Or ? 1 : 0);
            join.gameObject.SetActive(index > 0);
            join.onValueChanged.AddListener(value => data.Or = value == 1);
            var field = row.Find("FilterType").GetComponent<Dropdown>();
            var comparison = row.Find("FilterOperate").GetComponent<Dropdown>();
            var values = row.Find("Content_Text");
            var select = values.Find("string_Dropdown1").GetComponent<Dropdown>();
            var region = values.Find("string_Dropdown2").GetComponent<Dropdown>();
            var first = values.Find("Content_InputField1").GetComponent<InputField>();
            var last = values.Find("Content_InputField2").GetComponent<InputField>();
            foreach (var list in new[] { join, field, comparison, select, region })
            {
                EnableMarketOptions(list);
                SizeText(list.captionText);
                SizeText(list.itemText);
                list.captionText.raycastTarget = false;
                list.GetComponent<Image>().raycastTarget = true;
            }
            foreach (var input in new[] { first, last })
            {
                input.contentType = InputField.ContentType.IntegerNumber;
                input.characterLimit = 18;
                input.GetComponent<Image>().raycastTarget = true;
                input.textComponent.raycastTarget = false;
                input.textComponent.supportRichText = false;
                input.textComponent.alignment = TextAnchor.MiddleLeft;
            }
            first.onValueChanged.AddListener(text => rule.First = text);
            last.onValueChanged.AddListener(text => rule.Last = text);
            string[] Fields()
            {
                var captions = (string[])FilterNames.Clone();
                var currency = data.Kind == FilterKind.Value ? data.Currency : Currency;
                captions[(int)FilterKind.Value] += " (" + currency + ")";
                return captions;
            }
            SetDropdown(field, Fields(), (int)data.Kind);
            (string Key, string Label)[] options = Array.Empty<(string, string)>();
            string[] places = Array.Empty<string>();
            void Regions()
            {
                if (data.Kind != FilterKind.Nation) return;
                places = RegionsFor(data.Option, data.Region);
                SetDropdown(region, places.Select(key => LegacyRegionLabels.Display(data.Option, key))
                    .Prepend(Localize("全部地区", "All regions")), Array.IndexOf(places, data.Region) + 1);
            }
            void SetOption(int position)
            {
                if (options.Length == 0) return;
                var item = options[position];
                if (data.Option != item.Key) data.Region = null;
                data.Option = item.Key;
                data.Label = item.Label;
                Regions();
            }
            static void Place(Component control, bool active, int position, int count)
            {
                control.gameObject.SetActive(active);
                if (!active) return;
                var box = (RectTransform)control.transform;
                box.pivot = new Vector2(.5f, .5f);
                box.anchorMin = new Vector2((float)position / count, 0);
                box.anchorMax = new Vector2((position + 1f) / count, 1);
                box.offsetMin = new Vector2(3, 6);
                box.offsetMax = new Vector2(-3, -6);
            }
            void Arrange()
            {
                bool numbers = data.Kind is FilterKind.Age or FilterKind.Ability or FilterKind.Value;
                bool range = data.Compare is Comparison.Between or Comparison.Outside;
                bool nation = data.Kind == FilterKind.Nation;
                int offset = options.Length == 0 ? 0 : 1;
                int count = offset + (numbers ? 1 : 0) + (range || nation ? 1 : 0);
                Place(select, options.Length != 0, 0, count);
                Place(region, nation, 1, count);
                Place(first, numbers, offset, count);
                Place(last, range, offset + 1, count);
            }
            void ApplyKind()
            {
                options = Options(data.Kind);
                if (data.Option != null && !options.Any(item => item.Key == data.Option))
                    options = options.Append((data.Option, data.Label)).ToArray();
                int selected = Math.Max(0, Array.FindIndex(options, item => item.Key == data.Option));
                SetDropdown(select, options.Select(item => OptionLabel(data.Kind, item.Key, item.Label)), selected);
                SetOption(selected);
                var choices = Comparisons(data.Kind);
                SetDropdown(comparison, choices.Select(c => ComparisonNames[(int)c]), Array.IndexOf(choices, data.Compare));
                data.Compare = choices[comparison.value];
                first.SetTextWithoutNotify(rule.First);
                last.SetTextWithoutNotify(rule.Last);
                Arrange();
            }
            field.onValueChanged.AddListener(value =>
            {
                data.Kind = (FilterKind)value;
                data.Option = data.Region = data.Label = null;
                data.Compare = data.Kind is FilterKind.Age or FilterKind.Ability or FilterKind.Value
                    ? Comparison.AtLeast : Comparison.Equal;
                data.Currency = Currency;
                field.options[(int)FilterKind.Value].text = Fields()[(int)FilterKind.Value];
                field.RefreshShownValue();
                rule.First = data.Kind == FilterKind.Age ? "20" : "0";
                rule.Last = data.Kind == FilterKind.Age ? "30" : "0";
                ApplyKind();
            });
            comparison.onValueChanged.AddListener(value =>
            {
                data.Compare = Comparisons(data.Kind)[value];
                Arrange();
            });
            select.onValueChanged.AddListener(SetOption);
            region.onValueChanged.AddListener(value => data.Region = value == 0 ? null : places[value - 1]);
            ApplyKind();
            row.gameObject.SetActive(true);
        }
    }
}
