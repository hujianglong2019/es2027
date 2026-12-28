using System;
using System.Globalization;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using static ESportsClub.Club.LegacyOpeningSocialPanel;
using static ESportsClub.Club.LegacyTitleGameSettings;
using Object = UnityEngine.Object;

namespace ESportsClub.Club
{
    internal sealed partial class LegacyOpeningTeamHomeView
    {
        private RectTransform editor;

        private void CloseEditor()
        {
            if (editor == null)
                return;
            editor.gameObject.SetActive(false);
            Object.Destroy(editor.gameObject);
            editor = null;
        }

        private void EditTeams()
        {
            if (editor != null)
                return;
            editor = LoadPanel("team_edit", root, "UITeamEdit", font);
            editor.gameObject.AddComponent<Image>().color = new Color(0, 0, 0, .75f);
            var panel = (RectTransform)editor.Find("panel");
            panel.localScale = Vector3.one * Mathf.Clamp(Mathf.Min(root.rect.width / 1320, root.rect.height / 920), .1f, 1);
            var drafts = teams.Select(league.StageClubEdit).ToArray();
            var teamBar = panel.Find("teams");
            var slots = teamBar.Cast<Transform>().Where(item => item.name.StartsWith("clubicon", StringComparison.Ordinal))
                .Cast<RectTransform>().OrderBy(item => item.anchoredPosition.x).ToArray();
            var selection = (RectTransform)teamBar.Find("select");
            selection.GetComponent<Image>().raycastTarget = false;
            int selected = index;
            int pageCount = (teams.Length + slots.Length - 1) / slots.Length;
            int Page() => selected / slots.Length;

            Copy(panel, "Title/Title").text = Localize("编辑战队", "Edit teams");
            Copy(panel, "Scroll View/title").text = Localize("选择队徽", "Choose a badge");
            var label = Copy(panel, "editpanel/Text");
            label.text = Localize("战队名称", "Team name");
            var target = label.transform.Find("NickNameInput");
            var input = target.gameObject.AddComponent<InputField>();
            input.name = "Team Name Input";
            input.targetGraphic = target.GetComponent<Image>();
            input.targetGraphic.raycastTarget = true;
            var text = Copy(target, "Text Area/Text");
            text.resizeTextForBestFit = false;
            text.fontSize = 21;
            text.alignment = TextAnchor.MiddleLeft;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            input.textComponent = text;
            var placeholder = Copy(target, "Text Area/Placeholder");
            placeholder.text = Localize("请输入战队名称", "Enter a team name");
            placeholder.alignment = TextAnchor.MiddleLeft;
            input.placeholder = placeholder;
            var warning = Object.Instantiate(placeholder, panel.Find("editpanel"), false);
            warning.name = "Team Edit Warning";
            warning.gameObject.SetActive(true);
            warning.rectTransform.anchorMin = warning.rectTransform.anchorMax = new Vector2(0, 1);
            warning.rectTransform.pivot = new Vector2(0, 1);
            warning.rectTransform.anchoredPosition = new Vector2(117, -76);
            warning.rectTransform.sizeDelta = new Vector2(1000, 36);
            warning.color = new Color32(255, 167, 121, 255);

            var ticks = new GameObject[LegacyClubBadgeView.TeamBadgeCount];
            string Filename(int id) => id.ToString(CultureInfo.InvariantCulture) + ".png";
            void PreviewBadge()
            {
                var entry = drafts[selected];
                LegacyClubBadgeView.BindOriginal(slots[selected % slots.Length]).ShowFigure(entry.badge, league.IdentityEditConfig.Colors);
                for (int i = 0; i < ticks.Length; i++)
                    ticks[i].SetActive(entry.badge == Filename(i + 1));
            }

            Button previous = null, next = null;
            previous = Wire(teamBar.Find("Last"), "Previous Team Edit Page", () => SelectDraft(selected - slots.Length));
            next = Wire(teamBar.Find("Next"), "Next Team Edit Page",
                () => SelectDraft(Math.Min(drafts.Length - 1, selected + slots.Length)));
            void SelectDraft(int position)
            {
                if (position < 0 || position >= drafts.Length)
                    return;
                selected = position;
                for (int i = 0; i < slots.Length; i++)
                {
                    int current = Page() * slots.Length + i;
                    slots[i].gameObject.SetActive(current < drafts.Length);
                    if (current < drafts.Length)
                        LegacyClubBadgeView.BindOriginal(slots[i]).ShowFigure(drafts[current].badge, league.IdentityEditConfig.Colors);
                }
                selection.anchoredPosition = slots[position % slots.Length].anchoredPosition;
                previous.interactable = Page() > 0;
                next.interactable = Page() + 1 < pageCount;
                Copy(teamBar, "page").text = $"{Page() + 1}/{pageCount}";
                input.SetTextWithoutNotify(drafts[position].name);
                warning.text = "";
                PreviewBadge();
            }
            for (int i = 0; i < slots.Length; i++)
            {
                int slot = i;
                Wire(slots[i], "Edit Team Slot " + i, () => SelectDraft(Page() * slots.Length + slot));
            }
            input.onValueChanged.AddListener(value =>
            {
                drafts[selected].name = value;
                warning.text = "";
            });

            // UITeamEditClubItemBig lays out eleven badges per authored row.
            const int columns = 11;
            var gallery = panel.Find("Scroll View").GetComponent<ScrollRect>();
            gallery.viewport.anchorMin = Vector2.zero;
            gallery.viewport.anchorMax = Vector2.one;
            gallery.viewport.offsetMin = gallery.viewport.offsetMax = Vector2.zero;
            gallery.horizontal = false;
            gallery.content.sizeDelta = new Vector2(0, 128 * ((ticks.Length + columns - 1) / columns));
            var template = panel.Find("BigItem");
            for (int start = 0; start < ticks.Length; start += columns)
            {
                var row = Clone(template, gallery.content, "Badge Row " + start / columns);
                row.anchoredPosition = new Vector2(0, -64 - 128 * (start / columns));
                var first = (RectTransform)row.Find("Item");
                var origin = first.anchoredPosition;
                for (int col = 0; col < columns && start + col < ticks.Length; col++)
                {
                    int id = start + col + 1;
                    var item = col == 0 ? first : Clone(first, row, "Item");
                    item.anchoredPosition = origin + Vector2.right * (105 * col);
                    var picture = item.Find("productIcon").GetComponent<Image>();
                    picture.sprite = LegacyClubBadgeView.TeamBadge(Filename(id));
                    picture.preserveAspect = true;
                    ticks[id - 1] = item.Find("select").gameObject;
                    Wire(item, "Choose Team Badge " + id, () =>
                    {
                        drafts[selected].badge = Filename(id);
                        PreviewBadge();
                    });
                }
            }
            gallery.verticalNormalizedPosition = 1;

            void Apply()
            {
                int invalid = league.ApplyClubEdits(drafts, day);
                if (invalid >= 0)
                {
                    SelectDraft(invalid);
                    warning.text = string.IsNullOrWhiteSpace(input.text)
                        ? Localize("战队名称不能为空。", "Enter a team name.")
                        : Localize("请更换战队名称。", "Please choose a different team name.");
                    input.ActivateInputField();
                    return;
                }
                int selectedId = Club.Id;
                CloseEditor();
                Show(league, day, selectedId);
                clubChanged();
            }
            Copy(panel, "btnConfirm/Text").text = Localize("确认", "Apply");
            Copy(panel, "btnCancel/Text").text = Localize("取消", "Cancel");
            Wire(panel.Find("btnConfirm"), "Apply Team Edits", Apply);
            Wire(panel.Find("btnCancel"), "Cancel Team Edits", CloseEditor);
            SelectDraft(selected);
        }
    }
}
