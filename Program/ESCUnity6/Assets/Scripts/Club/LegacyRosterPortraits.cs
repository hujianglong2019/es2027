using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEngine;

namespace ESportsClub.Club
{
    public static class LegacyRosterPortraits
    {
        internal const int PlayerPortraitCount = 23;
        private static readonly Regex GeneratedFigure = new(
            @"\A(head[1-6])_(hair[1-6])_(glass[0-3])_(bread[0-4])_(eyebrow[1-4])_(eyes[1-6])\z");
        private static readonly Regex StaffFile = new(@"\A(coach|observers|secretary)_([1-9][0-9]?)\.png\z",
            RegexOptions.CultureInvariant | RegexOptions.IgnoreCase);
        private static readonly Regex HeroFile = new(@"\Achampion[0-9]{3}\.png\z", RegexOptions.CultureInvariant);
        private static Dictionary<string, Sprite> faces, flags;

        public readonly struct Face
        {
            public readonly Sprite Head, Hair, Beard, Brows, Eyes, Glasses;

            internal Face(Sprite head, Sprite hair, Sprite beard, Sprite brows, Sprite eyes, Sprite glasses)
            {
                Head = head;
                Hair = hair;
                Beard = beard;
                Brows = brows;
                Eyes = eyes;
                Glasses = glasses;
            }
        }

        public static Face ResolveFace(string figure)
        {
            var parts = GeneratedFigure.Match(figure ?? string.Empty).Groups;
            if (!parts[0].Success)
                throw new ArgumentException($"Invalid original generated figure '{figure}'.", nameof(figure));

            faces ??= LoadAtlas("UI/head");
            string head = parts[1].Value;
            string glasses = parts[3].Value;
            string beard = parts[4].Value;
            Sprite Layer(string name) => RequiredFaceSprite($"{head}_{name}");

            // The original atlas omits glasses variant 3 for head types 4 to 6.
            bool noGlasses = glasses == "glass0" || (glasses == "glass3" && head[4] >= '4');
            return new Face(RequiredFaceSprite(head), Layer(parts[2].Value),
                beard == "bread0" ? null : Layer(beard),
                Layer(parts[5].Value), Layer(parts[6].Value), noGlasses ? null : Layer(glasses));
        }

        internal static string OriginalStaff(LegacyOpeningStaff.Role role, string filename)
        {
            if (IsStaffPortrait(role, filename) || LegacyImportedArtwork.Staff(filename) != null)
                return filename;
            return role switch
            {
                LegacyOpeningStaff.Role.Coach => "coach_1.png",
                LegacyOpeningStaff.Role.Observer => "observers_1.png",
                _ => "secretary_1.png"
            };
        }

        // Keep the generated layers available whenever the original external photo is absent.
        internal static string OriginalPlayer(string filename) =>
            IsPlayerPortrait(filename) || LegacyImportedArtwork.Player(filename) != null ? filename : "";

        public static Sprite ResolveStaff(string filename)
        {
            if (!TryStaffPortrait(filename, out _))
                return LegacyImportedArtwork.Staff(filename) ?? throw new ArgumentException($"Invalid original staff portrait filename '{filename}'.", nameof(filename));

            string key = $"UI/Club/StaffPortraits/{filename.Substring(0, filename.Length - 4).ToLowerInvariant()}";
            var portrait = Resources.Load<Sprite>(key);
            return portrait != null ? portrait : throw new InvalidOperationException($"Missing original staff portrait '{key}'.");
        }

        internal static bool IsStaffPortrait(LegacyOpeningStaff.Role role, string filename) =>
            TryStaffPortrait(filename, out var actual) && actual == role;

        private static bool TryStaffPortrait(string filename, out LegacyOpeningStaff.Role role)
        {
            var parts = StaffFile.Match(filename ?? "").Groups;
            role = parts[1].Value.ToLowerInvariant() switch
            {
                "coach" => LegacyOpeningStaff.Role.Coach,
                "observers" => LegacyOpeningStaff.Role.Observer,
                _ => LegacyOpeningStaff.Role.Secretary
            };
            return int.TryParse(parts[2].Value, NumberStyles.None, CultureInfo.InvariantCulture, out int number) &&
                number <= (role == LegacyOpeningStaff.Role.Secretary ? 5 : 15);
        }

        internal static string PlayerPortraitFilename(int number) =>
            number.ToString(CultureInfo.InvariantCulture) + ".png";

        internal static bool IsPlayerPortrait(string filename) =>
            filename != null && filename.EndsWith(".png", StringComparison.Ordinal) &&
            int.TryParse(filename.AsSpan(0, filename.Length - 4), NumberStyles.None, CultureInfo.InvariantCulture, out int number) &&
            number is >= 1 and <= PlayerPortraitCount && PlayerPortraitFilename(number) == filename;

        public static Sprite ResolvePlayer(string filename)
        {
            if (!IsPlayerPortrait(filename))
                return LegacyImportedArtwork.Player(filename) ?? throw new ArgumentException($"Invalid original player portrait filename '{filename}'.", nameof(filename));
            string key = $"UI/Club/PlayerPortraits/{filename.Substring(0, filename.Length - 4)}";
            var portrait = Resources.Load<Sprite>(key);
            return portrait != null ? portrait : throw new InvalidOperationException($"Missing original player portrait '{key}'.");
        }

        internal static Sprite ResolveHero(string filename)
        {
            if (!HeroFile.IsMatch(filename ?? string.Empty))
                throw new ArgumentException($"Invalid original hero portrait filename '{filename}'.", nameof(filename));

            string key = $"UI/Club/HeroPortraits/{filename.Substring(0, filename.Length - 4)}";
            var portrait = Resources.Load<Sprite>(key);
            return portrait != null ? portrait : throw new InvalidOperationException($"Missing original hero portrait '{key}'.");
        }

        internal static void ShowNationFlag(UnityEngine.UI.Image image, string nation)
        {
            // A country name may be a child of this image. Keep the label active
            // and clear both the old sprite and the default white quad on reuse.
            image.enabled = TryFindNationFlag(nation, out var flag);
            image.sprite = flag;
        }

        public static bool TryFindNationFlag(string nation, out Sprite flag)
        {
            if (string.IsNullOrWhiteSpace(nation))
                throw new ArgumentException("An original nation code is required.", nameof(nation));

            flags ??= LoadAtlas("UI/nation");
            return flags.TryGetValue(nation.ToLowerInvariant(), out flag);
        }

        private static Sprite RequiredFaceSprite(string name) =>
            faces.TryGetValue(name, out var sprite) ? sprite :
                throw new InvalidOperationException($"Missing required original face sprite '{name}' in UI/head.");

        private static Dictionary<string, Sprite> LoadAtlas(string path)
        {
            var sprites = Resources.LoadAll<Sprite>(path);
            if (sprites.Length == 0)
                throw new InvalidOperationException($"Missing original portrait atlas '{path}'.");
            return sprites.ToDictionary(sprite => sprite.name, StringComparer.Ordinal);
        }
    }
}
