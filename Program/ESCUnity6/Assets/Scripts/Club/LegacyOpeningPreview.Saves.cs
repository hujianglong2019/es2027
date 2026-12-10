using System;
using System.IO;
using UnityEngine;

namespace ESportsClub.Club
{
    public sealed partial class LegacyOpeningPreview
    {
        private LegacyOpeningSave recoverySave, automaticSave;
        private LegacyAutoSaveSchedule autoSaveSchedule;
        private string activeSaveName;

        private void ActivateSaveSlot(LegacyOpeningSave source, string name, LegacyOpeningSave recovered = null)
        {
            if (source != save)
            {
                recoverySave = recovered;
                automaticSave = null;
            }
            save = source;
            activeSaveName = name;
        }

        private LegacyOpeningCareerLibrary.Entry ReadLatestRecovery()
        {
            try
            {
                return careerLibrary.LatestRecoveryOrSave();
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException)
            {
                ReportCareerFileError(error, "\u65e0\u6cd5\u8bfb\u53d6\u672c\u5730\u5b58\u6863\u76ee\u5f55\u3002");
                return null;
            }
        }

        private LegacyOpeningSave PrepareCareerStore(string fileName)
        {
            var store = careerLibrary.Open(fileName);
            store.PrepareOverwrite();
            return store;
        }

        private bool TrySaveRecovery(DateTime day)
        {
            if (save == null)
                return false;
            if (!useOriginalEntry)
                return TrySaveCheckpoint(day);

            try
            {
                recoverySave ??= PrepareCareerStore(LegacyOpeningCareerLibrary.RecoveryFileFor(save.FileName));
                recoverySave.WriteNamed(CaptureCurrentCareer(day), activeSaveName);
                return true;
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException)
            {
                return ReportCareerFileError(error, "\u5f53\u524d\u804c\u4e1a\u6062\u590d\u5b58\u6863\u5199\u5165\u5931\u8d25\u3002");
            }
        }

        private void SaveOnCalendarAdvance(DateTime previous, DateTime day)
        {
            if (save == null || !autoSaveSchedule.ShouldSave(previous, day))
                return;
            try
            {
                string name = LegacyOpeningCareerLibrary.AutomaticFileFor(save.FileName);
                automaticSave ??= name == save.FileName ? save : PrepareCareerStore(name);
                automaticSave.WriteNamed(CaptureCurrentCareer(day), activeSaveName);
                autoSaveSchedule.MarkSaved();
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException)
            {
                ReportCareerFileError(error, "\u81ea\u52a8\u5b58\u6863\u5199\u5165\u5931\u8d25\u3002");
            }
        }
    }
}
