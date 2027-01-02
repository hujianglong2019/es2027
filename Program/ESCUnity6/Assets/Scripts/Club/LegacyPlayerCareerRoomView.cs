using System;
using System.Globalization;
using System.IO;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;
using static ESportsClub.Club.LegacyOpeningScheduleView;
using Object = UnityEngine.Object;

namespace ESportsClub.Club
{
    internal sealed partial class LegacyPlayerCareerRoomView
    {
        private static readonly Vector2 CameraSize = new(19.2f, 10.8f);

        internal static void FrameDorm(RawImage background)
        {
            background.GetComponent<AspectRatioFitter>().aspectRatio = CameraSize.x / CameraSize.y;
            background.uvRect = BedroomFrame(background.texture);
        }

        // The original bedroom camera starts at the left edge of the wider illustration.
        internal static Rect BedroomFrame(Texture image) => new Rect(0, 0, CameraSize.x * 100 / image.width, 1);

        private const string AssetsPath = "PlayerCareer/Room/";
        private readonly RectTransform root;
        private readonly CanvasGroup subtitleGroup, optionGroup, effectGroup;
        private readonly Button bed, door, computer, relax, next;
        private readonly string directory;
        private readonly Font font;
        private LegacyPlayerCareerTitleSaves saves;
        private bool usingComputer;
        private readonly Button[] choices = new Button[2];
        private readonly AudioSource music, ambience;
        private readonly Text money, date, caption, restAmount, restTitle;
        private readonly GameObject dialogue, restEffect;
        private readonly Action<Func<bool>> progress;
        private LegacyPlayerCareer career;
        private float effectTime;
        private readonly LegacyPlayerCareerTraitResult traitResult;
        private bool effectWaiting;

        internal LegacyPlayerCareerRoomView(Transform parent, Font font, string directory, Action<Func<bool>> progress)
        {
            this.font = font;
            this.directory = directory;
            this.progress = progress;
            root = Rect("Original Player Career Bedroom", parent, Vector2.zero, Vector2.one);
            root.gameObject.AddComponent<Image>().color = Color.black;
            var viewport = Rect("Original Bedroom Camera Frame", root, Vector2.zero, Vector2.one);
            var frame = viewport.gameObject.AddComponent<AspectRatioFitter>();
            frame.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
            background = viewport.gameObject.AddComponent<RawImage>();
            background.raycastTarget = false;

            // Scene_LivingRoom2 stores the interaction rectangles as BoxCollider2D geometry.
            bed = Hotspot("Use Original Player Career Bed", viewport, new Vector2(4.71f, 3.06f), new Vector2(6.98f, 2.62f),
                () => progress(() => career.Advance()));
            door = Hotspot("Leave Original Player Career Bedroom", viewport, new Vector2(17.52f, 2.53f), new Vector2(2.86f, 2f),
                () => progress(career.UseRoomExit));
            computer = Hotspot("Use Original Player Career Computer", viewport, new Vector2(11.58f, 3.55f),
                new Vector2(1.9f, 4.14f), () => ShowComputer(LegacyTitleGameSettings.Localize(
                    "准备用电脑做什么？", "What would you like to do on the computer?")));
            var icon = Rect("Computer Icon", computer.transform, new Vector2(.31f, .82f), new Vector2(.69f, .995f))
                .gameObject.AddComponent<RawImage>();
            icon.texture = Resources.Load<Texture2D>(AssetsPath + "icon_computer");
            icon.raycastTarget = false;

            footer = Mount("PlayerCareer/Practice/receipt_bottom", root, font);
            money = footer.transform.Find("Content/Money").GetComponent<Text>();
            date = footer.transform.Find("Content/Date").GetComponent<Text>();
            footer.GetComponentInChildren<Button>(true).gameObject.SetActive(false);
            foreach (var art in footer.GetComponentsInChildren<Graphic>(true))
                art.raycastTarget = false;

            dialogue = LegacyOpeningCareerMenu.Instantiate(AssetsPath + "dialogue", root, "Original Career Room Dialogue", font);
            var subtitles = dialogue.transform.Find("SubtitlesGroup");
            if (!subtitles.TryGetComponent<CanvasGroup>(out subtitleGroup))
                subtitleGroup = subtitles.gameObject.AddComponent<CanvasGroup>();
            subtitles.Find("NameBG").gameObject.SetActive(false);
            subtitles.Find("Portrait").gameObject.SetActive(false);
            caption = subtitles.Find("Speech").GetComponent<Text>();
            caption.supportRichText = false;

            var options = dialogue.transform.Find("DialogueOptionsGroup");
            if (!options.TryGetComponent<CanvasGroup>(out optionGroup))
                optionGroup = options.gameObject.AddComponent<CanvasGroup>();
            var list = options.Find("Options");
            var prototype = list.Find("Option");
            var alternate = Object.Instantiate(prototype, list, false);
            // The introductory bedroom and existing in-room saves still use these hotspots.
            relax = Bind(Object.Instantiate(prototype, list, false), "Relax at Player Career Computer",
                () => progress(() => career.Advance(2)));
            relax.transform.SetAsFirstSibling();
            for (int index = 0; index < choices.Length; index++)
            {
                var choice = index == 0 ? prototype : alternate;
                int selected = index;
                choices[index] = Bind(choice, $"Player Career Rest Choice {index}", () => Choose(selected));
            }

            foreach (var graphic in dialogue.GetComponentsInChildren<Graphic>(true))
                graphic.raycastTarget = graphic == relax.targetGraphic ||
                    choices[0].targetGraphic == graphic || choices[1].targetGraphic == graphic;
            var input = Rect("Advance Player Career Rest", root, Vector2.zero, Vector2.one);
            input.gameObject.AddComponent<Image>().color = Color.clear;
            next = Bind(input, input.name, () =>
            {
                if (traitResult.Visible)
                    ShowRelief();
                else
                    AdvanceRoom();
            });
            input.SetSiblingIndex(dialogue.transform.GetSiblingIndex());

            restEffect = Mount(AssetsPath + "rest_effect", root, font);
            var value = restEffect.transform.Find("Value");
            foreach (Transform section in restEffect.transform)
                section.gameObject.SetActive(section == value);
            if (!value.TryGetComponent<CanvasGroup>(out effectGroup))
                effectGroup = value.gameObject.AddComponent<CanvasGroup>();
            traitResult = new LegacyPlayerCareerTraitResult(restEffect.transform.Find("Ability"));
            restTitle = value.Find("Title").GetComponent<Text>();
            restAmount = value.Find("Value").GetComponent<Text>();
            foreach (var art in restEffect.GetComponentsInChildren<Graphic>(true))
                art.raycastTarget = false;

            music = Sound("bedroom_music");
            ambience = Sound("bedroom_ambience");
            Hide();
        }

        internal void Show(LegacyPlayerCareer state)
        {
            saves?.Hide();
            usingComputer = false;
            relax.gameObject.SetActive(false);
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
            var node = state.RoomNode;
            bool firstNight = node.action == "Rest";
            bool evening = firstNight || state.InEveningDorm;
            background.texture = Resources.Load<Texture2D>(AssetsPath + (evening ? "bedroom_evening" : "bedroom_afternoon"));
            FrameDorm(background);
            traitResult.Hide();
            caption.supportRichText = false;
            effectGroup.gameObject.SetActive(true);
            footer.SetActive(!evening);
            choices[1].gameObject.SetActive(true);
            if (firstNight)
            {
                ShowNight(NightPage.Room);
                return;
            }
            night = NightPage.Inactive;
            if (nightActions != null)
                nightActions.SetActive(false);
            money.text = state.Money.ToString("N0", CultureInfo.InvariantCulture);
            date.text = LegacyTitleGameSettings.FormatDate(state.Date) + "    " + (evening
                ? LegacyTitleGameSettings.Localize("晚上", "Evening") : LegacyTitleGameSettings.Localize("中午", "Noon"));
            restTitle.text = LegacyTitleGameSettings.Localize("压力减少", "Stress relief");

            bool free = node.action == "Bedroom";
            bool result = node.action == "BedroomRestEffect";
            if (result)
                restAmount.text = (-state.RestStressRelief).ToString("0.#;-0.#;0", CultureInfo.InvariantCulture);
            bed.gameObject.SetActive(free);
            computer.gameObject.SetActive(free);
            door.gameObject.SetActive(free);
            dialogue.SetActive(!free && !result);
            restEffect.SetActive(result);
            effectWaiting = result;
            effectTime = 0f;
            effectGroup.alpha = 1f;

            string[] answers = node.choices;
            bool choosing = answers is { Length: > 0 };
            subtitleGroup.alpha = 1f;
            optionGroup.alpha = 1f;
            optionGroup.gameObject.SetActive(choosing);
            subtitlesWait(!choosing);
            caption.text = LegacyPlayerCareerView.StoryLine(node.id, node.text);
            if (choosing)
            {
                for (int index = 0; index < choices.Length; index++)
                {
                    choices[index].name = $"Player Career Rest Choice {index}";
                    choices[index].transform.Find("Text").GetComponent<Text>().text =
                        LegacyPlayerCareerView.StoryChoice(node.id, index, answers[index]);
                }
                LayoutRebuilder.ForceRebuildLayoutImmediate((RectTransform)optionGroup.transform);
            }
            next.gameObject.SetActive(!free && !result && !choosing);
            if (result && state.HasCalendarDay && state.RoomReceipt.dorm == LegacyPlayerCareer.DormActivity.Computer)
            {
                var receipt = state.RoomReceipt;
                footer.SetActive(false);
                effectGroup.gameObject.SetActive(false);
                caption.supportRichText = true;
                caption.text = traitResult.Show(state, receipt.trait, receipt.gain);
                dialogue.SetActive(true);
                next.gameObject.SetActive(true);
            }
            else if (result && state.InEveningDorm)
                ShowRelief();

            void subtitlesWait(bool show) => subtitleGroup.transform.Find("WaitInput").gameObject.SetActive(show);
        }

        private void ShowComputer(string message)
        {
            if (night != NightPage.Inactive)
            {
                ShowNight(NightPage.Saved, message);
                return;
            }
            usingComputer = true;
            relax.gameObject.SetActive(true);
            relax.transform.Find("Text").GetComponent<Text>().text =
                LegacyTitleGameSettings.Localize("简单放松一下（到晚上）", "Unwind until evening");
            bed.gameObject.SetActive(false);
            door.gameObject.SetActive(false);
            computer.gameObject.SetActive(false);
            dialogue.SetActive(true);
            caption.text = message;
            subtitleGroup.transform.Find("WaitInput").gameObject.SetActive(false);
            optionGroup.gameObject.SetActive(true);
            for (int i = 0; i < choices.Length; i++)
            {
                choices[i].name = $"Player Career Computer Choice {i}";
                choices[i].transform.Find("Text").GetComponent<Text>().text = i == 0
                    ? LegacyTitleGameSettings.Localize("保存游戏", "Save game")
                    : LegacyTitleGameSettings.Localize("返回宿舍", "Back to dorm");
            }
            LayoutRebuilder.ForceRebuildLayoutImmediate((RectTransform)optionGroup.transform);
        }

        private void Choose(int selected)
        {
            if (night == NightPage.BedOptions)
            {
                ShowNight(selected == 0 ? NightPage.Rested : NightPage.Room);
                return;
            }
            if (!usingComputer)
            {
                progress(() => career.Advance(selected));
                return;
            }
            if (selected == 1)
            {
                Show(career);
                return;
            }
            TrySaveAction(() =>
            {
                var entries = LegacyPlayerCareerStore.Discover(directory);
                saves ??= new LegacyPlayerCareerTitleSaves(root, font, saving: true);
                saves.ShowDestinations(entries, career, (target, number) => TrySaveAction(() =>
                {
                    career.SaveBedroomCopy(directory, target, number);
                    ShowComputer(LegacyTitleGameSettings.Localize("已保存。自动保存仍使用当前存档。",
                        "Saved. Autosave still uses the current slot."));
                }), () =>
                {
                    if (night != NightPage.Inactive)
                        ShowNight(NightPage.Room);
                    else
                        dialogue.SetActive(true);
                });
                dialogue.SetActive(false);
            });
        }

        private void TrySaveAction(Action action)
        {
            try
            {
                action();
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException or InvalidDataException)
            {
                ShowComputer(LegacyTitleGameSettings.Localize("保存失败，请检查存档目录后重试。",
                    "Save failed. Check the save folder and try again."));
            }
        }

        private void ShowRelief()
        {
            traitResult.Hide();
            caption.supportRichText = false;
            bool evening = career.InEveningDorm;
            dialogue.SetActive(evening);
            next.gameObject.SetActive(evening);
            footer.SetActive(!evening);
            if (evening)
            {
                // The value panel fades out, but the original subtitle waits for input.
                string amount = career.RestStressRelief.ToString("0.#", CultureInfo.InvariantCulture);
                caption.text = LegacyTitleGameSettings.Localize($"压力减少 {amount}。", $"Stress decreased by {amount}.");
            }
            effectTime = 0f;
            effectGroup.gameObject.SetActive(true);
        }
        internal void Tick(float delta)
        {
            if (!root.gameObject.activeInHierarchy || saves?.KeepCareerSlotFocus() == true || !effectWaiting)
                return;
            if (traitResult.Visible)
            {
                if (traitResult.Tick(delta))
                    ShowRelief();
                return;
            }
            effectTime += delta;
            effectGroup.alpha = 1f - Mathf.Clamp01((effectTime - 1f) / .5f);
            if (effectTime < 1.5f)
                return;
            effectWaiting = false;
            if (night == NightPage.Relief || career.InEveningDorm)
            {
                restEffect.SetActive(false);
                return;
            }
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
            if (saves?.TryBack() == true)
                return true;
            if (night != NightPage.Inactive && root.gameObject.activeInHierarchy)
            {
                if (night == NightPage.Room)
                    return false;
                if (night is not (NightPage.Rested or NightPage.Relief))
                    ShowNight(NightPage.Room);
                return true;
            }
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
            saves?.Hide();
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
