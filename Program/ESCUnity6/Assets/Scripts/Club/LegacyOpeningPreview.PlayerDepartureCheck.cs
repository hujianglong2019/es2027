#if ES2027_STANDALONE_CHECK && UNITY_STANDALONE_WIN && !UNITY_EDITOR
using System;
using System.Collections;
using System.IO;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ESportsClub.Club
{
    public sealed partial class LegacyOpeningPreview
    {
        private IEnumerator InspectPlayerDeparture(Action<string> press, Func<string, Button> button,
            Func<string, IEnumerable> capture, Action<bool, string> require)
        {
            var day = home.CurrentDate;
            var initial = league.AllPlayerMembers.ToArray();
            int index = 1;
            int id = initial[index].Id;
            long cash = league.Balance;
            long penalty = league.ContractAt(initial[index], day).Penalty;
            require(penalty > 0 && penalty <= cash && !league.NeedsStartingPlayers, "Start from five signed players.");
            ClickStandalone(home.transform.Find("Team/Button").GetComponent<Button>());
            yield return null;
            press("Team Member " + index);
            yield return null;
            TMP_InputField Nickname() => home.GetComponentInChildren<LegacyOpeningPlayerEditView>()
                .GetComponentsInChildren<TMP_InputField>().Single(input => input.name == "NickNameInput");
            ClickStandalone(home.GetComponentInChildren<LegacyOpeningPlayerDetail>()
                .GetComponentsInChildren<Button>().Single(item => item.name == "editBtn"));
            yield return new WaitForSecondsRealtime(.25f);
            Nickname().text = "Exit602";
            press("Apply Player Identity");
            foreach (var step in capture("BeforeRelease")) yield return step;
            require(button("Team Member " + index).transform.Find("person/nickname").GetComponent<Text>().text == "Exit602",
                "Refresh the visible squad while the edited profile is open.");
            for (int attempt = 0; attempt < 2; attempt++)
            {
                var control = home.GetComponentInChildren<LegacyOpeningPlayerDetail>()
                    .GetComponentsInChildren<Button>().Single(item => item.name == "btnTerminate");
                ClickStandalone(control);
                yield return null;
                var ok = home.GetComponentsInChildren<Button>().SingleOrDefault(b => b.name == "BtnOK" &&
                    b.transform.parent.name == "btn" && b.transform.IsChildOf(home.transform.Find("Opening Contract Market")));
                if (ok != null)
                {
                    ClickStandalone(ok);
                    yield return null;
                }
                if (attempt == 0)
                {
                    foreach (var step in capture("ReleaseFee")) yield return step;
                    require(button("Confirm Player Termination").IsInteractable(), "Review the termination fee.");
                    press("Cancel Player Termination");
                    foreach (var step in capture("ReleaseCancel")) yield return step;
                    require(league.Balance == cash && league.AllPlayerMembers.Count() == initial.Length &&
                        !league.RecentlyTerminated(id, day) && button("Close Team Member").IsInteractable(),
                        "Cancellation must return to this player without spending.");
                    continue;
                }
                press("Confirm Player Termination");
                foreach (var step in capture("ReleaseResult")) yield return step;
                require(league.Balance == cash - penalty && league.RecentlyTerminated(id, day) &&
                    league.NeedsStartingPlayers && button("Confirm Player Termination") == null,
                    "Charge once and leave a real vacancy.");
                press("Cancel Player Termination");
            }
            foreach (var step in capture("AfterRelease")) yield return step;
            var former = home.transform.Find("Club Team Home/Team Released Profile/Released Team Member");
            require(former != null && former.Find("Title/Text").GetComponent<Text>().text == "Exit602" &&
                former.GetComponentsInChildren<Text>().Any(t => t.text == LegacyTitleGameSettings.Localize("自由选手", "Free agent")) &&
                button("Team Member 4") == null && button("Close Team Member") == null && button("btnTerminate") == null &&
                !button("Contract Scout Player").IsInteractable(), "Keep the departed player's free-agent sheet alongside four starters.");
            press("Edit Released Member");
            yield return new WaitForSecondsRealtime(.25f);
            require(Nickname().text == "Exit602" && button("Edit Player Slot 1") == null, "Edit only the former player.");
            Nickname().text = "Free602";
            press("Apply Player Identity");
            foreach (var step in capture("ReleaseEdited")) yield return step;
            press("Close Released Member");
            foreach (var step in capture("ReleaseTeam")) yield return step;
            require(button("Team Member 1").transform.Find("person/nickname").GetComponent<Text>().text ==
                initial[2].Draft.PlayerIdentity.Nickname && button("Team Open Transfers").IsInteractable(),
                "Release must shift the lineup and keep the recruitment button available.");
            var restored = recoverySave.Load().Restore().League;
            var departed = restored.ContractDepartures.Single(entry => entry.Member.Id == id);
            require(restored.Balance == cash - penalty && departed.Member.Draft.PlayerIdentity.Nickname == "Free602" &&
                restored.RecentlyTerminated(id, day.AddDays(29)) && !restored.RecentlyTerminated(id, day.AddDays(30)) &&
                restored.AllPlayerMembers.Select(m => m.Id).SequenceEqual(initial.Where(m => m.Id != id).Select(m => m.Id)),
                "Retain the correct receipt, former identity, roster and 30-day restriction after reload.");
        }
    }
}
#endif
