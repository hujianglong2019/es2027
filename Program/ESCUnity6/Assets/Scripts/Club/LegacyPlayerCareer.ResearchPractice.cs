using System.Collections.Generic;
using System.Linq;

namespace ESportsClub.Club
{
    internal sealed partial class LegacyPlayerCareer
    {
        static partial void CollectResearchDraftSkills(Checkpoint save, List<LegacyPlayerCareerDraftRules.DraftSkill> skills)
        {
            if (!HasResearchChangesFor(save))
                return;
            skills.Clear();
            skills.AddRange(ResearchDraftSkillsFor(save));
        }

        private bool IsLearnedTechnique(int index)
        {
            if (current.research.history?.Any(entry => entry.index == index && !entry.forgotten) == true)
                return true;
            if (current.imported?.customPlayerSkills != true)
                return false;
            var skill = ImportedPlayer(current, 0).skills.FirstOrDefault(item => item.index == index);
            return skill.index > 0 && !LegacyPlayerCareerDraftRules.GetRole(PlayerRole.id).skills.Any(item =>
                item.index == index && item.id == skill.attack && item.level == skill.level &&
                item.hero == skill.hero && item.character == skill.character && item.effect == skill.effect);
        }

        internal LegacyPlayerCareerDraftRules.DraftSkill PracticeMatchSkill(int side, int slot)
        {
            var pick = PracticePick(side, slot);
            var selected = current.research.matchSkill;
            if (IsFollowUpMatch && MemberIdFor(side, slot) == 0 && selected.draftSeed == current.practice.draftSeed &&
                selected.opponent == current.practice.opponent && selected.hero == pick.HeroId && selected.index > 0)
                return GetResearchMatchSkill(pick.HeroId);
            return pick.Skill;
        }
    }
}
