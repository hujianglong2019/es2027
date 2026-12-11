using System.Linq;
using UnityEngine;
using Emotion = ESportsClub.Club.LegacyOpeningTeamRelations.EmotionState;

namespace ESportsClub.Club
{
    internal sealed class LegacyOpeningPlayerCardArt : ScriptableObject
    {
        [SerializeField] private Sprite calm, excited, low, discontent, angry;

        private static LegacyOpeningPlayerCardArt original;
        private static Sprite[] trainingPlans;

        private static LegacyOpeningPlayerCardArt Original => original != null ? original :
            original = Resources.Load<LegacyOpeningPlayerCardArt>("UI/Club/player_card_art");

        internal static Sprite EmotionIcon(Emotion emotion, bool unhappy, bool angry)
        {
            if (angry)
                return Original.angry;
            if (unhappy)
                return Original.discontent;
            return emotion switch
            {
                Emotion.Excited => Original.excited,
                Emotion.Calm => Original.calm,
                _ => Original.low
            };
        }

        internal static Sprite TrainingIcon(string planIcon)
        {
            trainingPlans ??= Resources.LoadAll<Sprite>("UI/UITrainingLogo/TrainingLogo");
            return trainingPlans.FirstOrDefault(sprite => sprite.name == planIcon);
        }
    }
}
