using System;
using UnityEngine;
using UnityEngine.UI;
using static ESportsClub.Club.LegacyTitleGameSettings;

namespace ESportsClub.Club
{
    internal sealed class LegacyManagerTutorialOverlay : MonoBehaviour
    {
        private const string ResourcesPath = "UI/ManagerTutorial/";
        private static readonly Color Shade = new(0, 0, 0, .72f);
        private static readonly Color Accent = new(1, .76f, .19f, 1);

        internal sealed class Step
        {
            internal readonly string Text;
            private readonly RectTransform target;
            private readonly Func<RectTransform> resolveTarget;
            internal readonly Action OnTarget;
            internal readonly Func<bool> Wait;
            internal readonly Action Prepare;

            internal RectTransform Target => resolveTarget == null ? target : resolveTarget();

            internal Step(string text, RectTransform target = null, Action onTarget = null, Func<bool> wait = null) =>
                (Text, this.target, OnTarget, Wait) = (text, target, onTarget, wait);

            internal Step(string text, Func<RectTransform> target, Action prepare = null) =>
                (Text, resolveTarget, Prepare) = (text, target, prepare);
        }

        private Step[] steps;
        private int index;
        private RectTransform root;
        private CanvasGroup group;
        private Font font;
        private Sprite portrait;
        private LegacyClubBadgeView badge;
        private string secretary;
        private Action onFinished;
        private Func<bool> waiting;
        private GameObject visual;

        internal bool BlocksInput => gameObject.activeInHierarchy && waiting == null;

        internal static LegacyManagerTutorialOverlay Show(Transform parent, Font font, LegacyOpeningLeague league,
            string name, LegacyClubBadgeView badge, Action onFinished, params Step[] steps)
        {
            var rect = CreateRect(name, parent);
            var overlay = rect.gameObject.AddComponent<LegacyManagerTutorialOverlay>();
            overlay.root = rect;
            overlay.group = overlay.gameObject.AddComponent<CanvasGroup>();
            overlay.font = font;
            overlay.badge = badge;
            overlay.secretary = league.Secretary.Name == LegacyOpeningLeague.DefaultSecretaryName ? Localize("幻月", "Huanyue") : league.Secretary.Name;
            string figure = System.IO.Path.GetFileNameWithoutExtension(league.Secretary.Portrait);
            overlay.portrait = Resources.Load<Sprite>(ResourcesPath + figure + "_halflength") ??
                Resources.Load<Sprite>(ResourcesPath + "secretary_1_halflength");
            overlay.onFinished = onFinished;
            overlay.steps = steps;
            overlay.Render();
            return overlay;
        }

        private void Update()
        {
            if (waiting != null)
            {
                if (!waiting())
                {
                    waiting = null;
                    group.alpha = 1;
                    group.blocksRaycasts = true;
                    group.interactable = true;
                    transform.SetAsLastSibling();
                    Advance();
                }
                return;
            }
            if (steps[index].OnTarget == null && Input.anyKeyDown && !Input.GetMouseButtonDown(0) &&
                !Input.GetMouseButtonDown(1))
                Advance();
        }

        private void Render()
        {
            var step = steps[index];
            if (step.Prepare != null)
            {
                step.Prepare();
                transform.SetAsLastSibling();
            }
            var target = step.Target;
            if (visual != null)
            {
                visual.SetActive(false);
                Destroy(visual);
            }
            var contentLayer = CreateRect("Tutorial Step", root);
            visual = contentLayer.gameObject;
            if (target == null)
            {
                var panel = Instantiate(Resources.Load<GameObject>(ResourcesPath + "Dialogue"), contentLayer).transform;
                SetText(panel, "Text_content", step.Text);
                SetText(panel, "name/Text", secretary);
                SetText(panel, "next_tip", Localize("按任意键继续", "Press any key to continue"));
                panel.Find("people").GetComponent<Image>().sprite = portrait;
                if (badge != null)
                {
                    var marker = panel.Find("clubicon");
                    foreach (Transform child in marker)
                        child.gameObject.SetActive(false);
                    marker.GetComponent<Image>().enabled = false;
                    var copied = (RectTransform)Instantiate(badge.gameObject, marker, false).transform;
                    copied.anchorMin = Vector2.zero;
                    copied.anchorMax = Vector2.one;
                    copied.offsetMin = copied.offsetMax = Vector2.zero;
                }
                var click = CreateRect("Manager Tutorial Advance", contentLayer);
                BindClick(click, Advance);
                return;
            }

            Canvas.ForceUpdateCanvases();
            var corners = new Vector3[4];
            target.GetWorldCorners(corners);
            var min = (Vector2)root.InverseTransformPoint(corners[0]);
            var max = (Vector2)root.InverseTransformPoint(corners[2]);
            var window = root.rect;
            PlaceShade(contentLayer, new Rect(window.xMin, max.y, window.width, window.yMax - max.y));
            PlaceShade(contentLayer, new Rect(window.xMin, window.yMin, window.width, min.y - window.yMin));
            PlaceShade(contentLayer, new Rect(window.xMin, min.y, min.x - window.xMin, max.y - min.y));
            PlaceShade(contentLayer, new Rect(max.x, min.y, window.xMax - max.x, max.y - min.y));
            var focus = CreateRect(step.OnTarget == null ? "Manager Tutorial Advance" : "Manager Tutorial Highlight", contentLayer);
            Place(focus, Rect.MinMaxRect(min.x, min.y, max.x, max.y));
            BindClick(focus, step.OnTarget == null ? Advance : ActivateTarget);
            DrawFrame(focus);

            var card = (RectTransform)Instantiate(Resources.Load<GameObject>(ResourcesPath + "Hint"), contentLayer).transform;
            var focusCenter = (min + max) * .5f;
            float x = Mathf.Clamp(focusCenter.x + (focusCenter.x < 0 ? 410 : -410), window.xMin + 280, window.xMax - 280);
            float y = Mathf.Clamp(focusCenter.y + (focusCenter.y < -100 ? 235 : -235), window.yMin + 130, window.yMax - 130);
            card.anchoredPosition = new Vector2(x, y);
            SetText(card, "bg/Title/TextTitle", Localize("新手引导", "Tutorial"));
            SetText(card, "bg/TextContent", step.Text);
            SetText(card, "bg/TextContent2", step.OnTarget == null
                ? Localize("按任意键继续", "Press any key to continue") : Localize("请点击高亮部分", "Click the highlighted area"));
            card.Find("bg/Head").GetComponent<Image>().sprite = portrait;
            foreach (var graphic in card.GetComponentsInChildren<Graphic>(true))
                graphic.raycastTarget = false;
        }

        private void ActivateTarget()
        {
            var step = steps[index];
            if (step.Wait != null)
            {
                waiting = step.Wait;
                group.alpha = 0;
                group.blocksRaycasts = false;
                group.interactable = false;
                step.OnTarget();
            }
            else if (index == steps.Length - 1)
            {
                Advance();
                step.OnTarget();
            }
            else
            {
                step.OnTarget();
                Advance();
            }
        }

        private void Advance()
        {
            if (++index < steps.Length)
                Render();
            else
            {
                Cancel();
                onFinished?.Invoke();
            }
        }

        internal void Cancel()
        {
            gameObject.SetActive(false);
            Destroy(gameObject);
        }

        private void PlaceShade(RectTransform parent, Rect bounds)
        {
            var result = CreateRect("Tutorial Shade", parent);
            Place(result, bounds);
            var image = result.gameObject.AddComponent<Image>();
            image.color = Shade;
            if (steps[index].OnTarget == null)
                result.gameObject.AddComponent<Button>().onClick.AddListener(Advance);
        }

        private void SetText(Transform parent, string path, string text)
        {
            var label = parent.Find(path).GetComponent<Text>();
            label.font = font;
            if (English && !label.resizeTextForBestFit)
            {
                label.resizeTextMaxSize = label.fontSize;
                label.resizeTextMinSize = Mathf.Min(12, label.fontSize);
                label.resizeTextForBestFit = true;
            }
            label.text = text;
        }

        private static void BindClick(RectTransform target, Action click)
        {
            target.gameObject.AddComponent<Image>().color = Color.clear;
            target.gameObject.AddComponent<Button>().onClick.AddListener(() => click());
        }

        private static void DrawFrame(RectTransform focus)
        {
            Line(Vector2.zero, Vector2.right, new Vector2(0, -1), new Vector2(0, 1));
            Line(Vector2.up, Vector2.one, new Vector2(0, -1), new Vector2(0, 1));
            Line(Vector2.zero, Vector2.up, new Vector2(-1, 0), new Vector2(1, 0));
            Line(Vector2.right, Vector2.one, new Vector2(-1, 0), new Vector2(1, 0));

            void Line(Vector2 min, Vector2 max, Vector2 offsetMin, Vector2 offsetMax)
            {
                var line = CreateRect("Target Border", focus);
                line.anchorMin = min;
                line.anchorMax = max;
                line.offsetMin = offsetMin;
                line.offsetMax = offsetMax;
                var image = line.gameObject.AddComponent<Image>();
                image.color = Accent;
                image.raycastTarget = false;
            }
        }

        private static RectTransform CreateRect(string name, Transform parent)
        {
            var rect = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
            rect.SetParent(parent, false);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            return rect;
        }

        private static void Place(RectTransform view, Rect bounds)
        {
            view.anchorMin = view.anchorMax = new Vector2(.5f, .5f);
            view.anchoredPosition = bounds.center;
            view.sizeDelta = new Vector2(Mathf.Max(0, bounds.width), Mathf.Max(0, bounds.height));
        }
    }
}
