using System.Collections.Generic;
using System.Linq;

namespace ESportsClub.Club
{
    internal sealed partial class LegacyPlayerCareer
    {
        static partial void CollectResearchDraftSkills(Checkpoint save, List<LegacyPlayerCareerDraftRules.DraftSkill> skills)
        {
            if (save.research.history is not { Length: > 0 } && save.research.forgottenStartingSkills is not { Length: > 0 })
                return;
            skills.Clear();
            skills.AddRange(ResearchDraftSkillsFor(save));
        }

        private bool IsLearnedTechnique(int index) =>
            current.research.history?.Any(entry => entry.index == index && !entry.forgotten) == true;

        internal LegacyPlayerCareerDraftRules.DraftSkill PracticeMatchSkill(int side, int slot)
        {
            var pick = PracticePick(side, slot);
            var selected = current.research.matchSkill;
            if (IsEveningPractice && MemberIdFor(side, slot) == 0 && selected.draftSeed == current.practice.draftSeed &&
                selected.opponent == current.practice.opponent && selected.hero == pick.HeroId && selected.index > 0)
                return GetResearchMatchSkill(pick.HeroId);
            return pick.Skill;
        }
    }
}
