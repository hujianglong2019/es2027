using System;
using UnityEngine;
using UnityEngine.UI;

namespace ESportsClub.Club
{
    public sealed class LegacyOpeningMobaDraftHero : MonoBehaviour
    {
        [SerializeField] private Image portrait, levelBackground, levelFrame;
        [SerializeField] private Text heroName, levelLabel;
        [SerializeField] private Button ban, pick;
        private int heroId;
        internal Image Portrait => portrait;

        internal void Show(int id, Sprite image, string displayName, string mastery, Color color)
        {
            heroId = id;
            portrait.sprite = image;
            if (heroName != null)
                heroName.text = displayName;
            levelLabel.text = mastery;
            levelFrame.color = color;
            foreach (var graphic in levelBackground.GetComponentsInChildren<Image>(true))
                graphic.color = color;
            gameObject.SetActive(true);
        }

        internal void BindChoice(Action<int> choose)
        {
            ban.onClick.AddListener(() => choose(heroId));
            pick.onClick.AddListener(() => choose(heroId));
        }

        internal void ShowChoice(bool isBan, bool available)
        {
            ban.gameObject.SetActive(isBan);
            pick.gameObject.SetActive(!isBan);
            ban.interactable = pick.interactable = available;
        }
    }
}
