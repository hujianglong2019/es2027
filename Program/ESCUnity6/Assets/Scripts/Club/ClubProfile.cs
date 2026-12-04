using System;

namespace ESportsClub.Club
{
    [Serializable]
    internal sealed class ClubProfile
    {
        internal const int CurrentVersion = 1;
        internal const int MaxNameLength = 20;
        internal const int FrameCount = 2;
        internal const int PatternCount = 6;
        internal const int LogoCount = 14;

        public int version;
        public string clubName;
        public int frame;
        public int pattern;
        public int logo;
        public long initialFunds;

        internal static bool IsValidName(string value)
        {
            if (string.IsNullOrWhiteSpace(value) || value.Length > MaxNameLength || value != value.Trim())
                return false;

            for (int i = 0; i < value.Length; i++)
            {
                char character = value[i];
                if (char.IsControl(character) || character is '\u2028' or '\u2029' || char.IsLowSurrogate(character))
                    return false;
                if (char.IsHighSurrogate(character) && (i + 1 == value.Length || !char.IsLowSurrogate(value[++i])))
                    return false;
            }

            return true;
        }

        internal bool IsValid() =>
            version == CurrentVersion && IsValidName(clubName) &&
            frame >= 1 && frame <= FrameCount && pattern >= 1 && pattern <= PatternCount &&
            logo >= 1 && logo <= LogoCount && initialFunds > 0;
    }
}
