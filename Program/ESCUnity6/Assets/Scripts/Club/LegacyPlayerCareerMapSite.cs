using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Scene = ESportsClub.Club.LegacyPlayerCareer.FreeTimeLocation;

namespace ESportsClub.Club
{
    // UICareerMain/Map/Site. A district opens another map, never a visit to its first child.
    internal sealed class LegacyPlayerCareerMapSite : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler,
        ISelectHandler, IDeselectHandler
    {
        private CanvasGroup selection, symbol, label;
        private Image icon, marker;
        private bool current, hovered, focused, revealed;
        private float startsAt;
        // Map animations must not consume the gameplay RNG used by visits and matches.
        private static readonly System.Random Stagger = new();

        internal void Bind(Scene scene, IReadOnlyDictionary<string, Sprite> sprites, Action visit)
        {
            var rect = (RectTransform)transform;
            // The original centered coordinates use a 1920 x 1080 canvas. Follow the fitted artwork.
            rect.anchorMin = rect.anchorMax = new Vector2(.5f + scene.mapX / 1920f, .5f + scene.mapY / 1080f);
            rect.anchoredPosition = Vector2.zero;
            icon = transform.Find("rect/Icon").GetComponent<Image>();
            icon.sprite = sprites[scene.mapIcon];
            symbol = icon.GetComponent<CanvasGroup>();
            label = transform.Find("rect/Name").GetComponent<CanvasGroup>();
            if (!string.IsNullOrEmpty(scene.mapBackground))
                transform.Find("Bg/Image").GetComponent<Image>().sprite = sprites[scene.mapBackground];
            selection = transform.Find("Selected").GetComponent<CanvasGroup>();
            var button = GetComponent<Button>();
            // The original hit box extends far to the left. The name plate also receives clicks.
            button.image.canvasRenderer.cullTransparentMesh = false;
            button.image.raycastPadding = new Vector4(130, 0, 0, 0);
            button.onClick.AddListener(() =>
            {
                LegacyTitleSettingsView.PlayClick();
                visit();
            });
        }

        internal void Show(Scene scene, bool here)
        {
            current = here;
            bool district = string.IsNullOrEmpty(scene.image);
            transform.Find("rect/Name/Name").GetComponent<Text>().text = scene.DisplayName;
            revealed = false;
            symbol.alpha = label.alpha = 0;
            icon.transform.localScale = Vector3.zero;
            icon.color = Color.black;
            startsAt = Time.unscaledTime + .1f + (float)Stagger.NextDouble() * .2f;
            var player = transform.Find("rect/Player").GetComponent<Image>();
            var into = transform.Find("rect/Into").GetComponent<Image>();
            player.gameObject.SetActive(false);
            into.gameObject.SetActive(false);
            marker = district ? into : here ? player : null;
            gameObject.SetActive(true);
            Refresh();
        }

        public void OnPointerEnter(PointerEventData data) { hovered = true; Refresh(); }
        public void OnPointerExit(PointerEventData data) { hovered = false; Refresh(); }
        public void OnSelect(BaseEventData data) { focused = true; Refresh(); }
        public void OnDeselect(BaseEventData data) { focused = false; Refresh(); }
        private void OnDisable() => hovered = focused = false;
        private void Refresh() => selection.gameObject.SetActive(revealed && (current || hovered || focused));

        // UICareerMapSite.ShowEffcet scales the symbol first, then reveals its plate and marker.
        private static float BounceOut(float t)
        {
            const float scale = 7.5625f;
            if (t < 1f / 2.75f) return scale * t * t;
            if (t < 2f / 2.75f)
            {
                t -= 1.5f / 2.75f;
                return scale * t * t + .75f;
            }
            if (t < 2.5f / 2.75f)
            {
                t -= 2.25f / 2.75f;
                return scale * t * t + .9375f;
            }
            t -= 2.625f / 2.75f;
            return scale * t * t + .984375f;
        }

        private void Update()
        {
            float elapsed = Time.unscaledTime - startsAt;
            if (!revealed)
            {
                float t = Mathf.Clamp01(elapsed / .5f);
                icon.transform.localScale = Vector3.one * BounceOut(t);
                symbol.alpha = t * (2f - t);
                if (t < 1f)
                    return;
                revealed = true;
                icon.color = current ? Color.white : Color.black;
                if (marker != null)
                    marker.gameObject.SetActive(true);
                Refresh();
            }
            if (label.alpha < 1f)
            {
                float t = Mathf.Clamp01((elapsed - .5f) / .2f);
                label.alpha = t * (2f - t);
            }
            if (selection.gameObject.activeSelf)
                selection.alpha = .5f + .5f * Mathf.PingPong(Time.unscaledTime, 1f);
            if (marker != null)
                marker.canvasRenderer.SetAlpha(.5f + .5f * Mathf.PingPong(Time.unscaledTime / .8f, 1f));
        }
    }
}
