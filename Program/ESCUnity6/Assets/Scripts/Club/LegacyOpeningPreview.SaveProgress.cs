using System;
using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using static ESportsClub.Club.LegacyTitleGameSettings;

namespace ESportsClub.Club
{
    public sealed partial class LegacyOpeningPreview
    {
        private bool savingProfile;

        // UISaveLoadProgress covers explicit manager saves only. Calendar autosaves and
        // recovery snapshots remain silent and never delay advancing the club.
        private void SaveWithProgress(Func<bool> write, Action<bool> finished)
        {
            if (loadingProfile || savingProfile || closeRequested)
                return;
            savingProfile = true;
            UnityEngine.EventSystems.EventSystem.current?.SetSelectedGameObject(null);
            StartCoroutine(SaveManagerProfile(write, finished));
        }

        private IEnumerator SaveManagerProfile(Func<bool> write, Action<bool> finished)
        {
            GameObject view = null;
            bool ok;
            try
            {
                view = LegacyOpeningCareerMenu.Instantiate("UI/Club/save_progress", transform,
                    "Manager Save Progress", status.font);
                var strip = (RectTransform)view.transform.Find("process");
                var line = (RectTransform)strip.Find("ProcessSaveGame");
                var tip = strip.Find("SaveGameTip").GetComponent<Text>();
                tip.text = Localize("正在保存游戏…", "Saving game…");
                // Centre the legacy 1920-wide strip on expanded canvases. The black
                // input shield still spans the entire screen, including the margins.
                strip.anchorMin = strip.anchorMax = new Vector2(.5f, 1f);
                strip.anchoredPosition = new Vector2(0, -209);
                line.sizeDelta = new Vector2(0, line.sizeDelta.y);
                var target = new Vector2(0, -539);
                float elapsed = 0;
                while (elapsed < .45f)
                {
                    yield return null;
                    elapsed += Time.unscaledDeltaTime;
                    strip.anchoredPosition = Vector2.MoveTowards(strip.anchoredPosition, target, 1200 * Time.unscaledDeltaTime);
                }
                // The local store commits atomically. Never display a filled bar until
                // the actual write has succeeded, including overwrite conflict checks.
                ok = write();
                if (ok)
                    line.sizeDelta = new Vector2(strip.rect.width, line.sizeDelta.y);
                else
                    tip.text = Localize("未能保存游戏，请重试。", "Could not save. Please try again.");
                yield return new WaitForSecondsRealtime(ok ? .3f : 1.6f);
            }
            finally
            {
                if (view != null)
                {
                    view.SetActive(false);
                    Destroy(view);
                }
                savingProfile = false;
            }
            finished(ok);
        }
    }
}
