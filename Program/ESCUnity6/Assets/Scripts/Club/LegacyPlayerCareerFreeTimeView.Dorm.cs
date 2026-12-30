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
            Ask(Localize("打算休息一段时间吗？", career.IsNoonFreeTime ? "Would you like to take a nap?" : "Turn in for the night?"), answer =>
            {
                if (answer == 0)
                    StartDormActivity(false);
                else
                    LeaveConversation();
            }, Localize("休息一下", career.IsNoonFreeTime ? "Take a nap" : "Go to bed"), Localize("算了", "Cancel"));

        private void StartDormActivity(bool computer)
        {
            if (SaveSceneChoice(() => career.TryBeginDormActivity(computer)))
                LeaveConversation();
        }

        private void VisitComputer()
        {
            string prompt = Localize("准备用电脑做什么？", "What would you like to do on the computer?");
            string relax = career.IsNoonFreeTime ? Localize("简单放松一下（到晚上）", "Unwind until evening")
                : Localize("简单放松一下", "Unwind for the night");
            string save = Localize("保存游戏", "Save game");
            string back = Localize("什么都不做", "Back to the dorm");
            // Keep the existing manual-save extension even when the original forum visit is unavailable.
            if (career.CanBrowseForum)
                Ask(prompt, ChooseComputerActivity, Localize("逛逛论坛", "Browse the forum"), relax, save, back);
            else
                Ask(prompt, index => ChooseComputerActivity(index + 1), relax, save, back);
        }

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
                dormSaves.ShowDestinations(entries, career, (target, number) =>
                {
                    try
                    {
                        career.SaveBedroomCopy(saveDirectory, target, number);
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
