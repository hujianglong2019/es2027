using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace ESportsClub.Club
{
    [Serializable]
    public struct LegacyOpeningMatchDevelopment
    {
        [SerializeField] private int memberId, enduranceBefore, enduranceAfter;
        [SerializeField] private float experienceBefore, experienceAfter;
        // These limits were not stored by earlier builds. Never substitute a current player's limits.
        [SerializeField] private int enduranceLimit, experienceLimit;
        [SerializeField] private int heroGain, roleTarget, roleGain;
        internal int EnduranceLimit => enduranceLimit;
        internal int ExperienceLimit => experienceLimit;
        internal int HeroGain => heroGain;
        internal int RoleTarget => roleTarget;
        internal int RoleGain => roleGain;

        public int MemberId => memberId;
        public int EnduranceBefore => enduranceBefore;
        public int EnduranceAfter => enduranceAfter;
        public float ExperienceBefore => experienceBefore;
        public float ExperienceAfter => experienceAfter;

        internal LegacyOpeningMatchDevelopment(int memberId, int enduranceBefore, int enduranceAfter,
            float experienceBefore, float experienceAfter, int enduranceLimit, int experienceLimit)
        {
            this = default;
            (this.memberId, this.enduranceBefore, this.enduranceAfter, this.experienceBefore, this.experienceAfter) =
                (memberId, enduranceBefore, enduranceAfter, experienceBefore, experienceAfter);
            (this.enduranceLimit, this.experienceLimit) = (enduranceLimit, experienceLimit);
        }

        internal LegacyOpeningMatchDevelopment WithUnderstanding((int Hero, int Role, int Common) gain)
        {
            var copy = this;
            copy.heroGain = gain.Hero;
            copy.roleTarget = gain.Common > 0 ? gain.Role : 0;
            copy.roleGain = gain.Common;
            return copy;
        }

        internal static IReadOnlyList<LegacyOpeningMatchDevelopment> Restore(
            LegacyOpeningMatchDevelopment[] saved, IEnumerable<int> starters)
        {
            if (saved is not { Length: > 0 })
                return Array.Empty<LegacyOpeningMatchDevelopment>();

            var remaining = starters?.ToHashSet();
            if (remaining == null || saved.Any(entry => !remaining.Remove(entry.MemberId) ||
                entry.EnduranceBefore < 0 || entry.EnduranceAfter != Math.Max(0, entry.EnduranceBefore - 1) ||
                !float.IsFinite(entry.ExperienceBefore) || !float.IsFinite(entry.ExperienceAfter) ||
                entry.ExperienceBefore < 0 || entry.ExperienceAfter < entry.ExperienceBefore ||
                entry.EnduranceLimit < 0 || entry.ExperienceLimit < 0 ||
                (entry.EnduranceLimit > 0 && entry.EnduranceBefore > entry.EnduranceLimit) ||
                (entry.ExperienceLimit > 0 && entry.ExperienceAfter > entry.ExperienceLimit) ||
                entry.HeroGain is < 0 or > 1000 || entry.RoleGain is < 0 or > 1000 ||
                (entry.RoleGain == 0 ? entry.RoleTarget != 0 : entry.RoleTarget is < -6 or >= 0)))
                throw new InvalidDataException("Invalid saved match development.");

            return Array.AsReadOnly(saved);
        }
    }
}
