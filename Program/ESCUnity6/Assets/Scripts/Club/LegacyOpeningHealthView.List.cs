using UnityEngine;
using UnityEngine.UI;

namespace ESportsClub.Club
{
    internal sealed partial class LegacyOpeningHealthView
    {
        // The original 1096-pixel list has eight caption slots and one unlabelled treatment action.
        private static readonly (string Path, int Left, int Width, string Chinese, string English)[] Columns =
        {
            ("name", 68, 155, "选手", "Player"),
            ("age", 225, 54, "年龄", "Age"),
            ("position", 283, 125, "位置", "Role"),
            ("style", 412, 94, "生理", "Physical"),
            ("state", 510, 94, "心理", "Mental"),
            ("overall", 608, 102, "训练效率", "Training"),
            ("injury", 714, 178, "伤病", "Injury"),
            ("recoverytime", 896, 94, "恢复时间", "Recovery")
        };

        private sealed class HealthLine
        {
            internal RectTransform Root;
            internal LegacyRosterFaceView Face;
            internal Text Name, Age, Role, Physical, Mental, Training, Injury, Recovery, ActionLabel;
            internal Button Treat;
        }

        private static void PlaceField(RectTransform rect, float left, float width, float height)
        {
            rect.anchorMin = rect.anchorMax = new Vector2(0, .5f);
            rect.pivot = new Vector2(0, .5f);
            rect.sizeDelta = new Vector2(width, height);
            rect.anchoredPosition = new Vector2(left, 0);
            rect.localScale = Vector3.one;
            rect.gameObject.SetActive(true);
        }

        private static Text Field(Transform root, string path, int column)
        {
            var label = root.Find(path).GetComponent<Text>();
            if (label.transform.parent != root)
                label.transform.SetParent(root, false);
            var cell = Columns[column];
            PlaceField(label.rectTransform, cell.Left, cell.Width, 64);
            label.raycastTarget = false;
            label.fontSize = 20;
            label.resizeTextMaxSize = 20;
            label.resizeTextMinSize = 14;
            label.resizeTextForBestFit = true;
            label.horizontalOverflow = HorizontalWrapMode.Wrap;
            label.verticalOverflow = VerticalWrapMode.Truncate;
            label.alignment = TextAnchor.MiddleCenter;
            label.color = Color.white;
            return label;
        }

        private void PrepareRow(Transform template, Transform list, int index)
        {
            var item = (RectTransform)Object.Instantiate(template, list, false);
            var row = rows[index] = new HealthLine { Root = item };
            item.anchorMin = item.anchorMax = item.pivot = new Vector2(.5f, 1);
            item.anchoredPosition = new Vector2(0, -71 - 81 * index);
            var head = (RectTransform)item.Find("person/Head");
            head.SetParent(item, false);
            PlaceField(head, 3, 60, 60);
            row.Face = LegacyRosterFaceView.Bind(head);
            row.Name = Field(item, "person/nickname", 0);
            row.Age = Field(item, "person/Age", 1);
            row.Role = Field(item, "person/Position/0/Text", 2);
            row.Physical = Field(item, "person/physical/Text", 3);
            row.Mental = Field(item, "person/mental/Text", 4);
            row.Training = Field(item, "person/Style/0/Text", 5);
            row.Injury = Field(item, "injury/name", 6);
            row.Recovery = Field(item, "injury/time", 7);
            row.Injury.name = "Health Injury Name";
            row.Recovery.name = "Health Recovery Days";
            item.Find("person").gameObject.SetActive(false);
            foreach (var graphic in item.GetComponentsInChildren<Graphic>(true))
                graphic.raycastTarget = graphic.transform == item;
            var entry = inspect[index] = item.GetComponent<Button>();
            entry.onClick.RemoveAllListeners();
            entry.onClick.AddListener(() => OpenProfile(index));
            var treat = row.Treat = LegacyOpeningCareerMenu.Bind(item, "injury/btn", "Treat Injured Player", () =>
            {
                if (IsOpen && listInput.interactable)
                    OpenTreatment(readoutMembers[index]);
            });
            treat.transform.SetParent(item, false);
            PlaceField((RectTransform)treat.transform, 994, 96, 36);
            treat.targetGraphic.raycastTarget = true;
            row.ActionLabel = treat.GetComponentInChildren<Text>(true);
            row.ActionLabel.resizeTextMaxSize = 19;
            row.ActionLabel.resizeTextMinSize = 13;
            row.ActionLabel.resizeTextForBestFit = true;
        }

        private static Button FooterButton(Transform template, Transform parent, string name, int x, int width,
            UnityEngine.Events.UnityAction callback)
        {
            var rect = (RectTransform)Object.Instantiate(template, parent, false);
            PlaceField(rect, x, width, 44);
            rect.anchorMin = rect.anchorMax = Vector2.zero;
            rect.anchoredPosition = new Vector2(x, 52);
            rect.name = name;
            var button = rect.GetComponent<Button>();
            button.onClick.RemoveAllListeners();
            button.onClick.AddListener(callback);
            var text = rect.GetComponentInChildren<Text>(true);
            text.resizeTextMaxSize = 20;
            text.resizeTextMinSize = 14;
            text.resizeTextForBestFit = true;
            return button;
        }
    }
}
