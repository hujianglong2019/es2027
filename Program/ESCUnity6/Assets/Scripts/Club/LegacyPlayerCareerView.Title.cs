using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace ESportsClub.Club
{
    internal sealed partial class LegacyPlayerCareerView
    {
        private LegacyPlayerCareerTitleSaves titleSaves;
        private Transform titleSaveParent;

        private static string SaveCaption(LegacyPlayerCareer.Checkpoint save, string format)
        {
            var day = LegacyPlayerCareer.CareerDateFor(save);
            return $"{save.nickname}    {day.ToString(format, System.Globalization.CultureInfo.InvariantCulture)}    " +
                LegacyPlayerCareer.TimeLabel(day, save.node);
        }

        internal string LatestTitleSave()
        {
            try
            {
                var latest = LegacyPlayerCareerStore.Discover(directory).FirstOrDefault(entry => entry.Checkpoint.HasValue);
                return latest?.Checkpoint is { } checkpoint ?
                    SaveCaption(checkpoint, "yyyy-MM-dd") : "";
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException)
            {
                return "";
            }
        }

        internal void ImportStoryCopy(string path, string identity)
        {
            Show();
            try
            {
                OpenSlot(LegacyPlayerCareerStore.ImportOriginal(directory, path, identity));
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException or ArgumentException or InvalidDataException)
            {
                notice.text = LegacyTitleGameSettings.Localize("无法导入，请检查原版副本和本地存档。已有存档未被覆盖。",
                    "Could not import. Check the original copy and local slots. Existing saves were not overwritten.");
            }
        }

        internal void ContinueFromTitle()
        {
            Show();
            var latest = entries.FirstOrDefault(entry => entry.Checkpoint.HasValue);
            if (latest != null)
                OpenSlot(latest);
        }

        internal void LoadFromTitle(Transform menuRoot, Action<Action> openSelected, string[] originals)
        {
            IReadOnlyList<LegacyPlayerCareerStore.Entry> saves;
            try
            {
                saves = LegacyPlayerCareerStore.Discover(directory);
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException)
            {
                saves = Array.Empty<LegacyPlayerCareerStore.Entry>();
                Debug.LogWarning($"Story saves could not be listed: {error.Message}");
            }
            if (titleSaves == null || titleSaveParent != menuRoot)
            {
                titleSaves?.Hide();
                titleSaveParent = menuRoot;
                titleSaves = new LegacyPlayerCareerTitleSaves(menuRoot, font);
            }
            titleSaves.Show(saves, entry => openSelected(() =>
            {
                Show();
                OpenSlot(entry);
            }), refreshStorySaves, originals: originals,
                importCopy: (path, identity) => openSelected(() => ImportStoryCopy(path, identity)));
        }
    }
}
