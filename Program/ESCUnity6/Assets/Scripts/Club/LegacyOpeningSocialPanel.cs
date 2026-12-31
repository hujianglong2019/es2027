using System;
using UnityEngine;
using UnityEngine.UI;

namespace ESportsClub.Club
{
    internal static class LegacyOpeningSocialPanel
    {
        internal static RectTransform LoadPanel(string resource, Transform parent, string name, Font font)
        {
            var panel = (RectTransform)LegacyOpeningCareerMenu.Instantiate("UI/Club/" + resource, parent, name, font).transform;
            panel.gameObject.SetActive(true);
            foreach (var text in panel.GetComponentsInChildren<Text>(true))
            {
                text.supportRichText = false;
                text.resizeTextForBestFit = true;
                text.resizeTextMinSize = 13;
                text.resizeTextMaxSize = Mathf.Clamp(text.fontSize, 18, 26);
                text.raycastTarget = false;
            }
            return panel;
        }

        // The original calendar and planner sit left of center to allow for the side panel.
        internal static void PlacePanel(RectTransform panel, Vector2 position, Vector2 bounds, float scale)
        {
            panel.localScale = new Vector3(scale, scale, 1);
            var limit = Vector2.Max(Vector2.zero, (bounds - panel.rect.size * scale) * .5f);
            panel.anchoredPosition = Vector2.Min(limit, Vector2.Max(-limit, position * scale));
        }

        internal static Transform Shell(RectTransform panel, Font font, string title, string titleName,
            string closeName, Action close)
        {
            var shell = LoadPanel("business_publicity_shell", panel, "UICenter", font);
            shell.SetAsFirstSibling();
            shell.anchoredPosition = Vector2.zero;
            shell.Find("Time").gameObject.SetActive(false);
            LegacyOpeningCareerMenu.Bind(shell, "Btn_Close", closeName, () => close());
            var heading = Copy(shell, "Title/Text");
            heading.text = title;
            heading.name = titleName;
            var tabs = shell.Find("TabsBg");
            for (int i = 0; i < 5; i++)
                tabs.Find($"1 ({i})").gameObject.SetActive(false);
            return tabs;
        }

        internal static Text Copy(Transform parent, string path) => parent.Find(path).GetComponent<Text>();

        internal static Button Wire(Transform node, string name, Action action)
        {
            if (!node.TryGetComponent(out Button button))
                button = node.gameObject.AddComponent<Button>();
            var surface = node.GetComponent<Image>();
            if (surface == null)
            {
                surface = node.gameObject.AddComponent<Image>();
                surface.color = Color.clear;
            }
            // Some UICenter tabs only used their Text as a hit target. Captions no
            // longer receive raycasts, so keep the transparent button face enabled.
            if (!surface.enabled)
            {
                surface.color = Color.clear;
                surface.enabled = true;
            }
            button.targetGraphic = surface;
            surface.raycastTarget = true;
            LegacyOpeningCareerMenu.PrepareTab(button);
            button.name = name;
            button.onClick.RemoveAllListeners();
            button.onClick.AddListener(() =>
            {
                LegacyTitleSettingsView.PlayClick();
                action();
            });
            button.interactable = true;
            node.gameObject.SetActive(true);
            return button;
        }

        internal static RectTransform Clone(Transform template, Transform parent, string name)
        {
            var copy = (RectTransform)UnityEngine.Object.Instantiate(template, parent, false);
            copy.name = name;
            copy.gameObject.SetActive(true);
            return copy;
        }

        internal static void Place(Transform node, float left, float top, float width, float height)
        {
            var rect = (RectTransform)node;
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0, 1);
            rect.anchoredPosition = new Vector2(left, -top);
            rect.sizeDelta = new Vector2(width, height);
        }

        internal static void SetHeight(Transform node, float height) =>
            ((RectTransform)node).SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, height);

        internal static void ResetScroll(Transform panel)
        {
            var scroll = panel.GetComponent<ScrollRect>();
            scroll.StopMovement();
            scroll.content.anchoredPosition = Vector2.zero;
        }
    }
}
