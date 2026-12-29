using System;
using System.IO;
using System.Linq;
using static ESportsClub.Club.LegacyTitleGameSettings;

namespace ESportsClub.Club
{
    internal sealed partial class LegacyPlayerCareerFreeTimeView
    {
        private readonly string saveDirectory;
        private LegacyPlayerCareerTitleSaves dormSaves;

        internal void ShowDorm(LegacyPlayerCareer state) =>
            ShowAt(state, LegacyPlayerCareer.FreeTime.locations.Single(scene => scene.id == 5));

        private void VisitBed() =>
            Ask(Localize("打算休息一段时间吗？", "Would you like to take a nap?"), answer =>
            {
                if (answer == 0)
                    StartDormActivity(false);
                else
                    LeaveConversation();
            }, Localize("休息一下", "Take a nap"), Localize("算了", "Cancel"));

        private void StartDormActivity(bool computer)
        {
            if (SaveSceneChoice(() => career.TryBeginDormActivity(computer)))
                LeaveConversation();
        }

        private void VisitComputer() =>
            Ask(Localize("准备用电脑做什么？", "What would you like to do on the computer?"),
                ChooseComputerActivity, Localize("逛逛论坛", "Browse the forum"),
                Localize("简单放松一下", "Unwind until evening"), Localize("保存游戏", "Save game"),
                Localize("什么都不做", "Back to the dorm"));

        private void ChooseComputerActivity(int choice)
        {
            switch (choice)
            {
                case 0:
                    if (SaveSceneChoice(career.TryBrowseForum))
                    {
                        inSceneConversation = false;
                        appointment.Hide();
                        if (career.InNpcDialogue)
                            ShowNpc(career);
                        else
                            refreshStory?.Invoke();
                    }
                    break;
                case 1:
                    StartDormActivity(true);
                    break;
                case 2:
                    ShowDormSaves();
                    break;
                default:
                    LeaveConversation();
                    break;
            }
        }

        private void ShowDormSaves()
        {
            void Failure()
            {
                dormSaves?.Hide();
                Ask(Localize("保存失败，请检查存档目录后重试。", "Save failed. Check the save folder and try again."),
                    _ => VisitComputer());
            }

            try
            {
                var entries = LegacyPlayerCareerStore.Discover(saveDirectory);
                dormSaves ??= new LegacyPlayerCareerTitleSaves(root, phoneFont, saving: true);
                appointment.Hide();
                dormSaves.ShowDestinations(entries, career.SaveFileName, target =>
                {
                    try
                    {
                        career.SaveBedroomCopy(saveDirectory, target);
                        Ask(Localize("已保存。自动保存仍使用当前存档。", "Saved. Autosave still uses the current slot."),
                            _ => VisitComputer());
                    }
                    catch (Exception error) when (error is IOException or UnauthorizedAccessException or InvalidDataException)
                    {
                        Failure();
                    }
                }, VisitComputer);
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException or InvalidDataException)
            {
                Failure();
            }
        }
    }
}
