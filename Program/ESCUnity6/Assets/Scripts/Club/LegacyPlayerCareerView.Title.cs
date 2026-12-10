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

        internal string LatestTitleSave()
        {
            try
            {
                var latest = LegacyPlayerCareerStore.Discover(directory).FirstOrDefault(entry => entry.Checkpoint.HasValue);
                return latest?.Checkpoint is { } checkpoint ?
                    $"{checkpoint.nickname}    {LegacyPlayerCareer.CareerDateFor(checkpoint):yyyy-MM-dd}" : "";
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException)
            {
                return "";
            }
        }

        internal void ContinueFromTitle()
        {
            Show();
            var latest = entries.FirstOrDefault(entry => entry.Checkpoint.HasValue);
            if (latest != null)
                OpenSlot(latest);
        }

        internal void LoadFromTitle(Transform menuRoot, Action<Action> openSelected)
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
            }));
        }
    }
}
