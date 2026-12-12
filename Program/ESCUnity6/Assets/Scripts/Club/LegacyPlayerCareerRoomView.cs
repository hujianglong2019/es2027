using System;
using System.Globalization;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;
using static ESportsClub.Club.LegacyOpeningScheduleView;
using Object = UnityEngine.Object;

namespace ESportsClub.Club
{
    internal sealed class LegacyPlayerCareerRoomView
    {
        private static readonly Vector2 CameraSize = new(19.2f, 10.8f);
        private const string AssetsPath = "PlayerCareer/Room/";
        private readonly RectTransform root;
        private readonly CanvasGroup subtitleGroup, optionGroup, effectGroup;
        private readonly Button bed, door, next;
        private readonly Button[] choices = new Button[2];
        private readonly AudioSource music, ambience;
        private readonly Text money, date, caption, restAmount;
        private readonly GameObject dialogue, restEffect;
        private readonly Action<Func<bool>> progress;
        private LegacyPlayerCareer career;
        private float effectTime;
        private bool effectWaiting;

        internal LegacyPlayerCareerRoomView(Transform parent, Font font, Action<Func<bool>> progress)
        {
            this.progress = progress;
            root = Rect("Original Player Career Bedroom", parent, Vector2.zero, Vector2.one);
            root.gameObject.AddComponent<Image>().color = Color.black;
            var viewport = Rect("Original Bedroom Camera Frame", root, Vector2.zero, Vector2.one);
            var frame = viewport.gameObject.AddComponent<AspectRatioFitter>();
            frame.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
            frame.aspectRatio = CameraSize.x / CameraSize.y;
            var background = viewport.gameObject.AddComponent<RawImage>();
            background.texture = Resources.Load<Texture2D>(AssetsPath + "bedroom_afternoon");
            background.uvRect = new Rect(0, 0, CameraSize.x * 100 / background.texture.width, 1);
            background.raycastTarget = false;

            // Scene_LivingRoom2 stores the two interaction rectangles as BoxCollider2D geometry.
            bed = Hotspot("Use Original Player Career Bed", viewport, new Vector2(4.71f, 3.06f), new Vector2(6.98f, 2.62f),
                () => progress(() => career.Advance()));
            door = Hotspot("Leave Original Player Career Bedroom", viewport, new Vector2(17.52f, 2.53f), new Vector2(2.86f, 2f),
                () => progress(career.UseRoomExit));

            var footer = Mount("PlayerCareer/Practice/receipt_bottom", root, font);
            money = footer.transform.Find("Content/Money").GetComponent<Text>();
            date = footer.transform.Find("Content/Date").GetComponent<Text>();
            footer.GetComponentInChildren<Button>(true).gameObject.SetActive(false);
            foreach (var art in footer.GetComponentsInChildren<Graphic>(true))
                art.raycastTarget = false;

            dialogue = Mount(AssetsPath + "dialogue", root, font);
            var subtitles = dialogue.transform.Find("SubtitlesGroup");
            subtitleGroup = subtitles.GetComponent<CanvasGroup>() ?? subtitles.gameObject.AddComponent<CanvasGroup>();
            subtitles.Find("NameBG").gameObject.SetActive(false);
            subtitles.Find("Portrait").gameObject.SetActive(false);
            caption = subtitles.Find("Speech").GetComponent<Text>();
            caption.supportRichText = false;

            var options = dialogue.transform.Find("DialogueOptionsGroup");
            optionGroup = options.GetComponent<CanvasGroup>() ?? options.gameObject.AddComponent<CanvasGroup>();
            var list = options.Find("Options");
            var prototype = list.Find("Option");
            var alternate = Object.Instantiate(prototype, list, false);
            for (int index = 0; index < choices.Length; index++)
            {
                var choice = index == 0 ? prototype : alternate;
                int selected = index;
                choices[index] = Bind(choice, $"Player Career Rest Choice {index}", () => progress(() => career.Advance(selected)));
            }

            foreach (var graphic in dialogue.GetComponentsInChildren<Graphic>(true))
                graphic.raycastTarget = choices[0].targetGraphic == graphic || choices[1].targetGraphic == graphic;
            var input = Rect("Advance Player Career Rest", root, Vector2.zero, Vector2.one);
            input.gameObject.AddComponent<Image>().color = Color.clear;
            next = Bind(input, input.name, () => progress(() => career.Advance()));
            input.SetSiblingIndex(dialogue.transform.GetSiblingIndex());

            restEffect = Mount(AssetsPath + "rest_effect", root, font);
            var value = restEffect.transform.Find("Value");
            foreach (Transform section in restEffect.transform)
                section.gameObject.SetActive(section == value);
            effectGroup = value.GetComponent<CanvasGroup>() ?? value.gameObject.AddComponent<CanvasGroup>();
            value.Find("Title").GetComponent<Text>().text = "压力减少";
            restAmount = value.Find("Value").GetComponent<Text>();
            foreach (var art in restEffect.GetComponentsInChildren<Graphic>(true))
                art.raycastTarget = false;

            music = Sound("bedroom_music");
            ambience = Sound("bedroom_ambience");
            Hide();
        }

        internal void Show(LegacyPlayerCareer state)
        {
            career = state;
            bool entering = !root.gameObject.activeSelf;
            root.gameObject.SetActive(true);
            root.SetAsLastSibling();
            if (entering && Array.Exists(Object.FindObjectsByType<AudioListener>(FindObjectsSortMode.None), listener => listener.isActiveAndEnabled))
            {
                music.volume = LegacyTitleSettingsView.MusicVolume;
                ambience.volume = LegacyTitleSettingsView.EffectVolume * .65f;
                music.Play();
                ambience.Play();
            }
            money.text = state.Money.ToString("N0", CultureInfo.InvariantCulture);
            date.text = LegacyTitleGameSettings.FormatDate(state.Date) + "    中午";

            bool free = state.Node.action == "Bedroom";
            bool result = state.Node.action == "BedroomRestEffect";
            if (result)
                restAmount.text = (-state.RestStressRelief).ToString("0.#;-0.#;0", CultureInfo.InvariantCulture);
            bed.gameObject.SetActive(free);
            door.gameObject.SetActive(free);
            dialogue.SetActive(!free && !result);
            restEffect.SetActive(result);
            effectWaiting = result;
            effectTime = 0f;
            effectGroup.alpha = 1f;

            string[] answers = state.Node.choices;
            bool choosing = answers is { Length: > 0 };
            subtitleGroup.alpha = 1f;
            optionGroup.alpha = 1f;
            optionGroup.gameObject.SetActive(choosing);
            subtitlesWait(!choosing);
            caption.text = state.Node.text;
            if (choosing)
            {
                for (int index = 0; index < choices.Length; index++)
                    choices[index].transform.Find("Text").GetComponent<Text>().text = answers[index];
                LayoutRebuilder.ForceRebuildLayoutImmediate((RectTransform)optionGroup.transform);
            }
            next.gameObject.SetActive(!free && !result && !choosing);

            void subtitlesWait(bool show) => subtitleGroup.transform.Find("WaitInput").gameObject.SetActive(show);
        }

        internal void Tick(float delta)
        {
            if (!root.gameObject.activeInHierarchy || !effectWaiting)
                return;
            effectTime += delta;
            effectGroup.alpha = 1f - Mathf.Clamp01((effectTime - 1f) / .5f);
            if (effectTime < 1.5f)
                return;
            effectWaiting = false;
            next.gameObject.SetActive(true);
            progress(() => career.Advance());
        }

        internal bool TryConfirm()
        {
            if (!next.gameObject.activeInHierarchy)
                return false;
            next.onClick.Invoke();
            return true;
        }

        internal bool TryBack()
        {
            if (door.gameObject.activeInHierarchy)
                door.onClick.Invoke();
            else if (choices[1].gameObject.activeInHierarchy)
                choices[1].onClick.Invoke();
            else
                return false;
            return true;
        }

        internal void Hide()
        {
            effectWaiting = false;
            root.gameObject.SetActive(false);
        }

        private AudioSource Sound(string clip)
        {
            var source = root.gameObject.AddComponent<AudioSource>();
            source.clip = Resources.Load<AudioClip>(AssetsPath + clip);
            source.playOnAwake = false;
            source.loop = true;
            return source;
        }

        private static GameObject Mount(string path, Transform parent, Font font)
        {
            var view = Object.Instantiate(Resources.Load<GameObject>(path), parent, false);
            foreach (var text in view.GetComponentsInChildren<Text>(true))
                text.font = font;
            return view;
        }

        private static Button Hotspot(string name, Transform viewport, Vector2 center, Vector2 size, UnityAction action)
        {
            Vector2 minimum = center - size * .5f;
            Vector2 maximum = center + size * .5f;
            var hotspot = Rect(name, viewport, minimum / CameraSize, maximum / CameraSize);
            hotspot.gameObject.AddComponent<Image>().color = Color.white;
            var button = Bind(hotspot, name, action);
            button.targetGraphic.canvasRenderer.SetAlpha(0f);
            button.colors = new ColorBlock
            {
                normalColor = new Color(1, 1, 1, 0),
                highlightedColor = new Color(1, 1, 1, .15f),
                pressedColor = new Color(1, 1, 1, .25f),
                selectedColor = new Color(1, 1, 1, .15f),
                disabledColor = Color.clear,
                colorMultiplier = 1f,
                fadeDuration = .12f
            };
            return button;
        }

        private static Button Bind(Transform target, string name, UnityAction action)
        {
            var button = target.GetComponent<Button>() ?? target.gameObject.AddComponent<Button>();
            button.targetGraphic ??= target.GetComponent<Image>() ?? target.gameObject.AddComponent<Image>();
            button.targetGraphic.raycastTarget = true;
            button.onClick.AddListener(action);
            target.name = name;
            return button;
        }
    }
}
