using System;
using System.IO;
using UnityEngine;

namespace ESportsClub.Club
{
    internal sealed class ClubSaveStore
    {
        private readonly string path;

        internal ClubSaveStore(string directory)
        {
            path = Path.Combine(directory, "club-profile.json");
        }

        internal ClubProfile Load()
        {
            string json;
            try
            {
                json = File.ReadAllText(path);
            }
            catch (FileNotFoundException)
            {
                return null;
            }
            catch (DirectoryNotFoundException)
            {
                return null;
            }

            ClubProfile profile = JsonUtility.FromJson<ClubProfile>(json);
            if (profile == null || !profile.IsValid())
                throw new InvalidDataException($"Invalid or unsupported club save: '{path}'.");
            return profile;
        }

        internal void Create(ClubProfile profile) => Write(profile, null);

        internal void Update(ClubProfile previous, ClubProfile profile) => Write(profile, previous);

        private void Write(ClubProfile profile, ClubProfile previous)
        {
            if (profile == null || profile.version != ClubProfile.CurrentVersion || !profile.IsValid())
                throw new InvalidDataException("Cannot save an invalid club profile.");

            string directory = Path.GetDirectoryName(path);
            Directory.CreateDirectory(directory);
            using var writeLock = File.Open(path + ".lock", FileMode.OpenOrCreate, FileAccess.Write, FileShare.None);
            if (previous != null && JsonUtility.ToJson(Load()) != JsonUtility.ToJson(previous))
                throw new IOException("The club profile has changed. Reopen the game before retrying.");

            string temporary = $"{path}.{Guid.NewGuid():N}.tmp";
            try
            {
                File.WriteAllText(temporary, JsonUtility.ToJson(profile, true));
                if (previous == null)
                {
                    File.Move(temporary, path);
                }
                else
                {
                    string backup = Path.Combine(directory, "club-profile.v1.json");
                    bool keepBackup = previous.version == ClubProfile.LegacyVersion && !File.Exists(backup);
                    File.Replace(temporary, path, keepBackup ? backup : null);
                }
            }
            finally
            {
                if (File.Exists(temporary))
                    File.Delete(temporary);
            }
        }
    }
}
