using System;
using System.IO;
using UnityEngine;
using GameText = ESportsClub.Club.LegacyTitleGameSettings;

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
                ReportCareerFileError(error, GameText.Localize("无法读取本地存档目录。", "Could not read the local save folder."));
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
                return ReportCareerFileError(error, GameText.Localize("当前职业恢复存档写入失败。", "Could not update the career recovery save."));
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
                ReportCareerFileError(error, GameText.Localize("自动存档写入失败。", "Could not update the autosave."));
            }
        }
    }
}
