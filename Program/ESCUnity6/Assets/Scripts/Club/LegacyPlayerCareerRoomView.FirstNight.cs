using UnityEngine;
using UnityEngine.UI;
using static ESportsClub.Club.LegacyTitleGameSettings;
using Object = UnityEngine.Object;

namespace ESportsClub.Club
{
    internal sealed partial class LegacyPlayerCareerRoomView
    {
        // Only the bedroom is a checkpoint. Prompts and the receipt never become save slots.
        private enum NightPage { Inactive, Room, Bed, BedOptions, Rested, Relief, Computer, SaveOption, Saved }

        private readonly RawImage background;
        private readonly GameObject footer;
        private GameObject nightActions;
        private Button nightBed, nightComputer;
        private NightPage night;

        private void BuildNightActions()
        {
            nightActions = Mount("PlayerCareer/FreeTime/scene_actions", root, font);
            var item = nightActions.transform.Find("Item");
            var pc = Object.Instantiate(item, item.parent, false);
            Button Setup(Transform target, string title, string icon, float height, NightPage page)
            {
                target.gameObject.SetActive(true);
                ((RectTransform)target).anchoredPosition = Vector2.up * height;
                var image = target.Find("Image").GetComponent<Image>();
                image.sprite = Resources.Load<Sprite>(icon);
                image.preserveAspect = true;
                image.raycastTarget = false;
                return Bind(target, "Use Original Player Career " + title, () =>
                {
                    LegacyTitleSettingsView.PlayClick();
                    ShowNight(page);
                });
            }
            nightBed = Setup(item, "Bed", "PlayerCareer/FreeTime/icon_bed", 0, NightPage.Bed);
            nightComputer = Setup(pc, "Computer", "PlayerCareer/Room/icon_computer", 108, NightPage.Computer);
        }

        private void AdvanceRoom()
        {
            switch (night)
            {
                case NightPage.Computer: ShowNight(NightPage.SaveOption); break;
                case NightPage.Bed: ShowNight(NightPage.BedOptions); break;
                case NightPage.Saved: ShowNight(NightPage.Room); break;
                case NightPage.Rested: ShowNight(NightPage.Relief); break;
                case NightPage.Relief:
                case NightPage.Inactive: progress(() => career.Advance()); break;
            }
        }

        private void ShowNight(NightPage page, string message = "")
        {
            if (nightActions == null)
                BuildNightActions();
            night = page;
            bed.gameObject.SetActive(false);
            door.gameObject.SetActive(false);
            computer.gameObject.SetActive(false);
            nightActions.SetActive(page == NightPage.Room);
            nightBed.GetComponentInChildren<Text>(true).text = Localize("床", "Bed");
            nightComputer.GetComponentInChildren<Text>(true).text = Localize("电脑", "Computer");
            bool options = page is NightPage.BedOptions or NightPage.SaveOption;
            usingComputer = page == NightPage.SaveOption;
            next.gameObject.SetActive(page != NightPage.Room && !options);
            dialogue.SetActive(page != NightPage.Room);
            subtitleGroup.alpha = optionGroup.alpha = 1;
            subtitleGroup.transform.Find("WaitInput").gameObject.SetActive(true);
            optionGroup.gameObject.SetActive(options);
            relax.gameObject.SetActive(false);
            caption.text = page switch
            {
                NightPage.Computer or NightPage.SaveOption => Localize("准备用电脑做什么？", "What would you like to do on the computer?"),
                NightPage.Bed or NightPage.BedOptions => Localize("打算休息一段时间吗？", "Get some rest?"),
                NightPage.Rested => Localize("好好的休息了一下。", "You had a good rest."),
                NightPage.Relief => Localize("休息最多可减少30点压力。", "Rest relieves up to 30 stress."),
                _ => message
            };
            if (options)
            {
                choices[0].name = usingComputer ? "Player Career Computer Choice 0" : "Player Career Rest Choice 0";
                choices[0].transform.Find("Text").GetComponent<Text>().text = usingComputer
                    ? Localize("保存游戏", "Save game") : Localize("休息一下", "Get some rest");
                choices[1].gameObject.SetActive(!usingComputer);
                choices[1].name = "Player Career Rest Choice 1";
                choices[1].transform.Find("Text").GetComponent<Text>().text = Localize("算了", "Never mind");
                LayoutRebuilder.ForceRebuildLayoutImmediate((RectTransform)optionGroup.transform);
            }
            effectWaiting = page == NightPage.Relief;
            restEffect.SetActive(effectWaiting);
            if (!effectWaiting)
                return;
            // The tutorial shows the value of a night's rest. Starting stress is already at its floor.
            restTitle.text = Localize("休息减压", "Rest bonus");
            restAmount.text = "-30";
            effectGroup.alpha = 1;
            effectTime = 0;
        }
    }
}
