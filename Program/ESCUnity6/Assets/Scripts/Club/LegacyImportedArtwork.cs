using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace ESportsClub.Club
{
    internal static class LegacyImportedArtwork
    {
        private static readonly Dictionary<string, Sprite> Sprites = new();
        internal static Sprite Badge(string name) => Load("ClubData", name);
        internal static Sprite Staff(string name) => Load("StaffData", name);
        internal static Sprite Player(string name) => Load("TeamMemberData", name);

        // Custom images in Unity 5 were stored by PNG basename. Do not turn
        // a filename from a save into a path outside the player's import directory.
        internal static bool IsPngName(string name)
        {
            if (string.IsNullOrWhiteSpace(name) || name.Length is < 5 or > 128 ||
                !name.EndsWith(".png", StringComparison.OrdinalIgnoreCase))
                return false;
            var stem = name[..^4];
            if (stem != stem.Trim() || stem.EndsWith(".", StringComparison.Ordinal) ||
                stem.Contains("..", StringComparison.Ordinal))
                return false;
            foreach (char ch in stem)
                if (!char.IsLetterOrDigit(ch) && ch is not ('-' or '_' or ' ' or '.' or '(' or ')'))
                    return false;
            string basename = stem.Split('.')[0].Trim().ToUpperInvariant();
            return basename is not ("CON" or "PRN" or "AUX" or "NUL") &&
                !(basename.Length == 4 && char.IsDigit(basename[3]) && basename[..3] is "COM" or "LPT");
        }

        private static Sprite Load(string category, string name)
        {
            if (!IsPngName(name))
                return null;
            string key = category + "/" + name;
            if (Sprites.TryGetValue(key, out var found))
                return found;
            Texture2D texture = null;
            try
            {
                var folder = new DirectoryInfo(Path.Combine(LegacyLocalProfile.SaveDirectory, "OriginalCopies", category));
                var file = new FileInfo(Path.Combine(folder.FullName, name));
                if (!file.Exists || file.Length is < 33 or > 2097152 ||
                    ((file.Attributes | folder.Attributes | folder.Parent.Attributes) & FileAttributes.ReparsePoint) != 0)
                    return null;
                byte[] data = File.ReadAllBytes(file.FullName);
                // Check the PNG signature and IHDR dimensions before Unity allocates pixels.
                uint Word(int i) => ((uint)data[i] << 24) | ((uint)data[i + 1] << 16) |
                    ((uint)data[i + 2] << 8) | data[i + 3];
                if (data.Length < 33 || Word(0) != 0x89504e47 || Word(4) != 0x0d0a1a0a ||
                    Word(8) != 13 || Word(12) != 0x49484452 || Word(16) is 0 or > 2048 || Word(20) is 0 or > 2048)
                    return null;
                texture = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                if (!ImageConversion.LoadImage(texture, data, true))
                    return null;
                var sprite = Sprite.Create(texture, new Rect(0, 0, texture.width, texture.height),
                    new Vector2(.5f, .5f), 100f, 0, SpriteMeshType.FullRect);
                sprite.name = name;
                Sprites.Add(key, sprite);
                texture = null;
                return sprite;
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException or ArgumentException or UnityException)
            {
                return null;
            }
            finally
            {
                if (texture != null)
                    UnityEngine.Object.Destroy(texture);
            }
        }
    }
}
