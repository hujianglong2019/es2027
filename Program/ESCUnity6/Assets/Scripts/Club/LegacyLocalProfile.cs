using System;
using System.IO;
using UnityEngine;

namespace ESportsClub.Club
{
    // Opt-in on the ordinary Windows player. Only a GUID is accepted, never a path.
    // A bad launch argument or an unusable profile must not open the default saves.
    internal sealed class LegacyLocalProfile
    {
        private const string Option = "-previewProfile";

        [Serializable]
        private sealed class Preferences
        {
            public int language, currency, timeformat;
            public int autosave = 1, tutorial = 1;
            public string display;
        }

        internal static readonly LegacyLocalProfile Selected = AtLaunch();
        internal static string SaveDirectory => Selected == null ? Application.persistentDataPath : Selected.Folder;
        internal string Folder { get; }
        private readonly string path;
        private readonly Preferences preferences = new();

        private static LegacyLocalProfile AtLaunch()
        {
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR && !ES2027_STANDALONE_CHECK
            return Open(Environment.GetCommandLineArgs(),
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData));
#else
            return null;
#endif
        }

        internal static LegacyLocalProfile Open(string[] args, string root)
        {
            int index = Array.FindIndex(args, arg => arg.StartsWith(Option, StringComparison.OrdinalIgnoreCase));
            if (index < 0)
                return null;
            if (!string.Equals(args[index], Option, StringComparison.OrdinalIgnoreCase) || index + 1 >= args.Length ||
                !Guid.TryParseExact(args[index + 1], "N", out Guid id) || id == Guid.Empty ||
                Array.FindIndex(args, index + 1, arg => arg.StartsWith(Option, StringComparison.OrdinalIgnoreCase)) >= 0)
                throw new ArgumentException("Expected one -previewProfile followed by a 32-digit profile ID.");
            if (string.IsNullOrWhiteSpace(root) || !Path.IsPathRooted(root))
                throw new IOException("Windows local application data is unavailable.");

            foreach (string child in new[] { "ES2027", "PreviewProfiles", id.ToString("N") })
            {
                root = Path.Combine(root, child);
                var folder = Directory.CreateDirectory(root);
                if ((folder.Attributes & FileAttributes.ReparsePoint) != 0)
                    throw new IOException("A preview profile cannot use a linked directory.");
            }
            return new LegacyLocalProfile(root);
        }

        private LegacyLocalProfile(string folder)
        {
            Folder = folder;
            path = Path.Combine(folder, "preferences.json");
            if (!File.Exists(path))
                return;
            if ((File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0)
                throw new IOException("A preview profile cannot use a linked settings file.");
            try
            {
                JsonUtility.FromJsonOverwrite(File.ReadAllText(path), preferences);
            }
            catch (ArgumentException)
            {
                preferences = new Preferences();
                Debug.LogWarning("Could not read preview preferences. Using preview defaults.");
            }
        }

        internal static int ReadInt(string key, int fallback) =>
            Selected == null ? PlayerPrefs.GetInt(key, fallback) : Selected.GetInt(key, fallback);

        internal int GetInt(string key, int fallback) => key switch
        {
            LegacyTitleGameSettings.LanguageKey => preferences.language,
            "currency" => preferences.currency,
            "timeformat" => preferences.timeformat,
            "autosave" => preferences.autosave,
            "tutorial" => preferences.tutorial,
            _ => fallback
        };

        internal void StoreGame(LegacyCurrency currency, LegacyDateOrder order, LegacyAutoSaveFrequency saves,
            bool tutorial, bool english)
        {
            preferences.language = english ? 1 : 0;
            preferences.currency = (int)currency;
            preferences.timeformat = (int)order;
            preferences.autosave = (int)saves;
            SetTutorial(tutorial);
        }

        internal void SetTutorial(bool enabled)
        {
            preferences.tutorial = enabled ? 1 : 0;
            Write();
        }

        internal string Display => preferences.display;

        internal void StoreDisplay(string json)
        {
            preferences.display = json;
            Write();
        }

        private void Write()
        {
            string temporary = Path.Combine(Folder, Guid.NewGuid().ToString("N") + ".tmp");
            try
            {
                File.WriteAllText(temporary, JsonUtility.ToJson(preferences));
                if (File.Exists(path))
                    File.Replace(temporary, path, null);
                else
                    File.Move(temporary, path);
            }
            finally
            {
                if (File.Exists(temporary))
                    File.Delete(temporary);
            }
        }
    }
}
