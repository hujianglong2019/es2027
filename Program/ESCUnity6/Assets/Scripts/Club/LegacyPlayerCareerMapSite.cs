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
        private CanvasGroup selection;
        private Image marker;
        private bool current, hovered, focused;

        internal void Bind(Scene scene, IReadOnlyDictionary<string, Sprite> sprites, Action visit)
        {
            var rect = (RectTransform)transform;
            // The original centered coordinates use a 1920 x 1080 canvas. Follow the fitted artwork.
            rect.anchorMin = rect.anchorMax = new Vector2(.5f + scene.mapX / 1920f, .5f + scene.mapY / 1080f);
            rect.anchoredPosition = Vector2.zero;
            var icon = transform.Find("rect/Icon").GetComponent<Image>();
            icon.sprite = sprites[scene.mapIcon];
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
            transform.Find("rect/Icon").GetComponent<Image>().color = here ? Color.white : Color.black;
            var player = transform.Find("rect/Player").GetComponent<Image>();
            var into = transform.Find("rect/Into").GetComponent<Image>();
            player.gameObject.SetActive(here);
            into.gameObject.SetActive(district);
            marker = district ? into : here ? player : null;
            gameObject.SetActive(true);
            Refresh();
        }

        public void OnPointerEnter(PointerEventData data) { hovered = true; Refresh(); }
        public void OnPointerExit(PointerEventData data) { hovered = false; Refresh(); }
        public void OnSelect(BaseEventData data) { focused = true; Refresh(); }
        public void OnDeselect(BaseEventData data) { focused = false; Refresh(); }
        private void OnDisable() => hovered = focused = false;
        private void Refresh() => selection.gameObject.SetActive(current || hovered || focused);

        private void Update()
        {
            if (selection.gameObject.activeSelf)
                selection.alpha = .5f + .5f * Mathf.PingPong(Time.unscaledTime, 1f);
            if (marker != null)
                marker.canvasRenderer.SetAlpha(.5f + .5f * Mathf.PingPong(Time.unscaledTime / .8f, 1f));
        }
    }
}
