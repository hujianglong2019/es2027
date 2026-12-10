using System;
using System.IO;
using UnityEngine;
using UnityEngine.UI;

namespace ESportsClub.Club
{
    internal sealed class LegacyStartupSequence : MonoBehaviour
    {
        internal const string ResourcePath = "UI/LegacyStartup/";
        private GameObject craftsman;
        private GameObject gameLogo;
        private Animator activeAnimator;
        private Animator gameAnimator;
        private AudioSource sound;
        private Action finished;

        internal static LegacyStartupSequence Show(Transform parent, Action onFinished, bool? weGame = null)
        {
            if (!Array.Exists(FindObjectsByType<AudioListener>(FindObjectsSortMode.None), listener => listener.isActiveAndEnabled))
                parent.gameObject.AddComponent<AudioListener>();
            var cover = new GameObject("Original Startup", typeof(RectTransform), typeof(Image),
                typeof(AudioSource), typeof(LegacyStartupSequence));
            var rect = (RectTransform)cover.transform;
            rect.SetParent(parent, false);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            cover.GetComponent<Image>().color = Color.black;
            var sequence = cover.GetComponent<LegacyStartupSequence>();
            sequence.finished = onFinished;
            sequence.Begin(weGame ?? File.Exists(Path.Combine(Application.streamingAssetsPath, "WeGame")));
            return sequence;
        }

        private void Begin(bool weGame)
        {
            sound = GetComponent<AudioSource>();
            sound.playOnAwake = false;
            sound.spatialBlend = 0;
            craftsman = Mount("UISplash");
            activeAnimator = craftsman.transform.Find("Image").GetComponent<Animator>();
            gameLogo = Mount("UIStartGame");
            gameLogo.SetActive(false);
            Transform platform = gameLogo.transform.Find(weGame ? "WeGame" : "Steam");
            platform.gameObject.SetActive(true);
            gameAnimator = (weGame ? platform.Find("Publisher") : platform).GetComponent<Animator>();
            PlaySound("craftsman");
        }

        private GameObject Mount(string name)
        {
            var panel = Instantiate(Resources.Load<GameObject>(ResourcePath + name), transform);
            panel.name = name;
            return panel;
        }

        private void PlaySound(string name)
        {
            var clip = Resources.Load<AudioClip>(ResourcePath + name);
            if (clip != null)
                sound.PlayOneShot(clip);
        }

        private void Update()
        {
            if (activeAnimator == null || activeAnimator.GetCurrentAnimatorStateInfo(0).normalizedTime < 1)
                return;

            if (activeAnimator != gameAnimator)
            {
                craftsman.SetActive(false);
                gameLogo.SetActive(true);
                activeAnimator = gameAnimator;
                PlaySound("gamelogo");
                return;
            }

            gameObject.SetActive(false);
            Destroy(gameObject);
            var callback = finished;
            finished = null;
            callback?.Invoke();
        }
    }
}
