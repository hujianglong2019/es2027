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

        internal void Create(ClubProfile profile)
        {
            if (profile == null || !profile.IsValid())
                throw new InvalidDataException("Cannot save an invalid club profile.");

            Directory.CreateDirectory(Path.GetDirectoryName(path));
            string temporary = $"{path}.{Guid.NewGuid():N}.tmp";
            try
            {
                File.WriteAllText(temporary, JsonUtility.ToJson(profile, true));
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
