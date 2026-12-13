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

        public int MemberId => memberId;
        public int EnduranceBefore => enduranceBefore;
        public int EnduranceAfter => enduranceAfter;
        public float ExperienceBefore => experienceBefore;
        public float ExperienceAfter => experienceAfter;

        internal LegacyOpeningMatchDevelopment(int memberId, int enduranceBefore, int enduranceAfter,
            float experienceBefore, float experienceAfter) =>
            (this.memberId, this.enduranceBefore, this.enduranceAfter, this.experienceBefore, this.experienceAfter) =
                (memberId, enduranceBefore, enduranceAfter, experienceBefore, experienceAfter);

        internal static IReadOnlyList<LegacyOpeningMatchDevelopment> Restore(
            LegacyOpeningMatchDevelopment[] saved, IEnumerable<int> starters)
        {
            if (saved is not { Length: > 0 })
                return Array.Empty<LegacyOpeningMatchDevelopment>();

            var remaining = starters?.ToHashSet();
            if (remaining == null || saved.Any(entry => !remaining.Remove(entry.MemberId) ||
                entry.EnduranceBefore < 0 || entry.EnduranceAfter != Math.Max(0, entry.EnduranceBefore - 1) ||
                !float.IsFinite(entry.ExperienceBefore) || !float.IsFinite(entry.ExperienceAfter) ||
                entry.ExperienceBefore < 0 || entry.ExperienceAfter < entry.ExperienceBefore))
                throw new InvalidDataException("Invalid saved match development.");

            return Array.AsReadOnly(saved);
        }
    }
}
