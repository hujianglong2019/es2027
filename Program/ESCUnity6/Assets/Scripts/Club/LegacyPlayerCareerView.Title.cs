using System;
using System.IO;
using System.Linq;
using UnityEngine.Events;

namespace ESportsClub.Club
{
    internal sealed partial class LegacyPlayerCareerView
    {
        private LegacyOpeningTitleSaves titleSaves;
        private Action returnToMenu;

        internal string LatestTitleSave()
        {
            try
            {
                var latest = LegacyPlayerCareerStore.Discover(directory).FirstOrDefault(entry => entry.Checkpoint.HasValue);
                return latest?.Checkpoint is { } checkpoint ?
                    $"{checkpoint.nickname}    {LegacyPlayerCareer.DateFor(checkpoint.node):yyyy-MM-dd}" : "";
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

        internal void LoadFromTitle()
        {
            Show();
            titleSaves ??= new LegacyOpeningTitleSaves(root, font, "Player Career Title Saves",
                "Player Career Title Save Slot", "Confirm Player Career Title Load", "Cancel Player Career Title Load",
                () => { Hide(); returnToMenu(); });
            titleSaves.Show(entries.Select(entry =>
            {
                var checkpoint = entry.Checkpoint;
                return new LegacyOpeningTitleSaves.Slot(checkpoint?.nickname ?? "\u9009\u624b\u751f\u6daf",
                    checkpoint.HasValue ? LegacyPlayerCareer.DateFor(checkpoint.Value.node) : null, entry.Modified,
                    checkpoint.HasValue ? (UnityAction)(() => OpenSlot(entry)) : null);
            }).ToArray());
        }
    }
}
