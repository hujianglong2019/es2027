using System;
using UnityEngine;
using UnityEngine.UI;
using static ESportsClub.Club.LegacyTitleGameSettings;

namespace ESportsClub.Club
{
    // UICareerSaveLoadItem uses the same two-choice subtitle panel as the shop.
    internal sealed class LegacyPlayerCareerSaveDialog : MonoBehaviour
    {
        private GameObject overlay;
        private CanvasGroup list;
        private Button remove, approve, cancel;
        private Text question;
        private Action onConfirm, onCancel;

        internal bool Open => overlay.activeSelf;

        internal void Bind(Transform panel, Font font, Button delete)
        {
            remove = delete;
            if (!panel.TryGetComponent(out list))
                list = panel.gameObject.AddComponent<CanvasGroup>();
            var box = LegacyOpeningScheduleView.Rect("Player Career Load Confirmation", transform, Vector2.zero, Vector2.one);
            overlay = box.gameObject;
            overlay.AddComponent<Image>().color = new Color(0, 0, 0, .17f);
            var dialogue = LegacyOpeningCareerMenu.Instantiate("PlayerCareer/FreeTime/store_dialogue", box,
                "Career Save Dialogue", font).transform;
            var subtitles = dialogue.Find("SubtitlesGroup");
            subtitles.Find("NameBG").gameObject.SetActive(false);
            subtitles.Find("Portrait").gameObject.SetActive(false);
            subtitles.Find("WaitInput").gameObject.SetActive(true);
            question = subtitles.Find("Speech").GetComponent<Text>();
            question.supportRichText = false;
            question.resizeTextForBestFit = true;
            question.resizeTextMinSize = 22;
            question.resizeTextMaxSize = 40;
            var options = dialogue.Find("DialogueOptionsGroup/Options");
            options.parent.gameObject.SetActive(true);
            var first = options.Find("Option");
            var second = Instantiate(first, options, false);
            approve = LegacyPlayerCareerTrainingShopView.Choice(first, "Confirm Career Save Action", Confirm);
            cancel = LegacyPlayerCareerTrainingShopView.Choice(second, "Cancel Player Career Save Confirmation", Back);
            foreach (var graphic in dialogue.GetComponentsInChildren<Graphic>(true))
                graphic.raycastTarget = graphic == approve.targetGraphic || graphic == cancel.targetGraphic;
            approve.navigation = new Navigation { mode = Navigation.Mode.Explicit, selectOnDown = cancel };
            cancel.navigation = new Navigation { mode = Navigation.Mode.Explicit, selectOnUp = approve };
            Dismiss();
        }

        private void Update()
        {
            if (Input.GetKeyDown(KeyCode.D))
                RequestDeletion();
        }

        internal void RequestDeletion()
        {
            if (!Open && remove != null && remove.isActiveAndEnabled && remove.IsInteractable())
                remove.onClick.Invoke();
        }

        internal void Show(string text, string actionName, Action confirm, Action cancelAction = null)
        {
            if (Open)
                return;
            question.text = text;
            onConfirm = confirm;
            onCancel = cancelAction;
            approve.name = actionName;
            approve.gameObject.SetActive(confirm != null);
            approve.transform.Find("Text").GetComponent<Text>().text = Localize("确定", "Confirm");
            cancel.transform.Find("Text").GetComponent<Text>().text = confirm == null
                ? Localize("返回", "Back") : Localize("取消", "Cancel");
            list.interactable = false;
            overlay.transform.SetAsLastSibling();
            overlay.SetActive(true);
            LegacyOpeningModalBackdrop.Show(overlay.transform, .83f);
            LegacyPlayerCareerTrainingShopView.Highlight(approve, false);
            LegacyPlayerCareerTrainingShopView.Highlight(cancel, true);
            // A held navigation key must not accept a destructive action.
            cancel.Select();
        }

        private void Confirm()
        {
            if (!Open || onConfirm == null)
                return;
            var callback = onConfirm;
            Dismiss();
            callback();
        }

        internal void Back()
        {
            var callback = onCancel;
            Dismiss();
            callback?.Invoke();
        }

        internal void Dismiss()
        {
            onConfirm = onCancel = null;
            list.interactable = true;
            overlay.SetActive(false);
        }
    }
}
