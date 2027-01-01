#if ES2027_STANDALONE_CHECK && UNITY_STANDALONE_WIN && !UNITY_EDITOR
using System;
using System.Collections;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using static ESportsClub.Club.LegacyTitleGameSettings;

namespace ESportsClub.Club
{
    public sealed partial class LegacyOpeningLeague
    {
        // Only the detached, post-settlement copy is changed. No fixture data or result names are rewritten.
        internal LeagueMember[] PrepareFormerParticipants(LegacyOpeningMatchMail.Notice notice, DateTime day)
        {
            var roster = AllPlayerMembers.ToArray();
            var players = notice.followers.Select(row => row.memberId).Distinct()
                .Select(id => roster.SingleOrDefault(m => m.Id == id)).Where(m => m != null).Take(3).ToArray();
            if (players.Length < 3) throw new InvalidOperationException("Three recorded participants are required.");
            var match = MatchMail.FindFixture(notice);
            var destination = Teams.First(t => t.Id != PlayerTeam.Id && t.Id != match.Team2Id);
            var receiving = GetTransferRoster(destination.Id).Teams.Single(t => t.Id == destination.Id);
            int? vacancy = receiving.Members.Count >= LegacyOpeningRecruitment.RosterLimit
                ? receiving.Members.Last().Id : null;
            var released = DepartureRecord(players[0], day);
            released.read = true;
            if (!RemoveContractPlayer(players[0], day))
                throw new InvalidOperationException("Cannot release a result participant.");
            AddContractDeparture(players[0], released);

            var transferred = players[1];
            if (!RemoveRegisteredPlayer(transferred, day))
                throw new InvalidOperationException("Cannot transfer a result participant.");
            RecordAiRosterChange(destination.Id, day, vacancy, new LeagueMember(transferred.Id, destination.Id,
                transferred.Draft, transferred.Contract, transferred.Experience, transferred.Personality,
                transferred.TeamClaims, NoRelations));
            if (CurrentMatchParticipant(match, transferred.Id, day).Club?.Id != destination.Id)
                throw new InvalidOperationException("A third club must be found on the transfer timeline.");

            var retired = players[2];
            if (!RemoveRegisteredPlayer(retired, day))
                throw new InvalidOperationException("Cannot retire a result participant.");
            retiredPlayers.Add(new RetirementNotice(retired, day, day.Year - retired.Draft.PlayerIdentity.BirthDate.Year, true));
            return players;
        }
    }

    public sealed partial class LegacyOpeningPreview
    {
        private IEnumerable InspectFormerParticipants(LegacyOpeningLeague restored, LegacyOpeningMatchMail.Notice notice,
            Action<string> press, Func<string, Button> button, Func<string, IEnumerable> capture, Action<bool, string> require)
        {
            var day = home.CurrentDate;
            var players = restored.PrepareFormerParticipants(notice, day);
            var reference = restored.Balance;
            var view = Instantiate(Resources.Load<LegacyOpeningHomeView>("UI/Club/game_main"), transform, false);
            home.gameObject.SetActive(false);
            try
            {
                view.Show(restored, day);
                yield return null;
                if (button("Close Mailbox") == null)
                {
                    var nav = view.GetComponentsInChildren<LegacyOpeningHomeNav>().Single(n => n.name == "email");
                    ClickStandalone(nav.GetComponentInChildren<Button>());
                    yield return null;
                }
                LegacyOpeningMailGroup Letter(string name, string subject = null) =>
                    view.GetComponentsInChildren<LegacyOpeningMailGroup>(true).Single(g => g.name == name &&
                        (subject == null || g.Subject == subject) && g.Row != null && g.Row.gameObject.activeInHierarchy);
                var states = new[] { Localize("自由选手", "Free agent"), Localize("已转会", "Transferred"), Localize("已退役", "Retired") };
                foreach (int index in new[] { 0, 2 })
                {
                    var source = index == 0 ? Letter("Contract Departure Mail") :
                        Letter("Retirement Mail", Localize("队内选手退役", "Player retirement"));
                    ScrollTo(source.Row);
                    yield return null;
                    ClickStandalone(source.Row.GetComponent<Button>());
                    foreach (var step in capture(index == 0 ? "ExpiryLetter" : "RetirementLetter")) yield return step;
                    var panel = button("Close Departure Sidebar").transform.parent;
                    require(source.Read && panel.Find("Title/Text").GetComponent<Text>().text == players[index].Draft.PlayerIdentity.Nickname &&
                        panel.GetComponentsInChildren<Text>().Any(t => t.text == states[index]),
                        "Open the player named by this letter, with today's contract status.");
                    press("Close Departure Sidebar");
                    yield return null;
                    require(!panel.gameObject.activeInHierarchy && button("Open Departure Player")?.IsInteractable() == true,
                        "Closing a profile keeps the same departure letter open.");
                    press("Open Departure Player");
                    yield return null;
                    require(panel.gameObject.activeInHierarchy && restored.Balance == reference, "Reopen the same player's profile.");
                }
                var group = Letter("Match Result Mail Row");
                ScrollTo(group.Row);
                yield return null;
                ClickStandalone(group.Row.GetComponent<Button>());
                yield return null;
                var receipt = view.GetComponentsInChildren<Transform>().Single(t => t.name == "Content_GameEndResult");
                var scroll = receipt.GetComponentInParent<ScrollRect>();
                require(button("Close Departure Sidebar") == null && button("Open Departure Player") == null,
                    "Changing to a match receipt dismisses the departure profile and its action.");
                var screens = new[] { "FreeAgent", "NewClub", "Retired" };
                for (int i = 0; i < players.Length; i++)
                {
                    var player = players[i];
                    var link = (RectTransform)receipt.Find("Exp/Mask0/Match XP " + player.Id + "/name");
                    require(link != null && link.GetComponent<Button>().isActiveAndEnabled,
                        "The historical player must be reachable by id: " + screens[i]);
                    ScrollTo(link);
                    yield return null;
                    float position = scroll.verticalNormalizedPosition;
                    ClickStandalone(link.GetComponent<Button>());
                    foreach (var step in capture("Past" + screens[i])) yield return step;
                    var close = button("Close Team Member");
                    require(close != null && close.transform.parent.Find("Title/Text").GetComponent<Text>().text ==
                        player.Draft.PlayerIdentity.Nickname && view.GetComponentsInChildren<Text>().Any(t => t.text == states[i]),
                        "Show the player's current status instead of the replacement: " + screens[i]);
                    if (i == 0)
                        require(view.GetComponentsInChildren<Text>().Any(t => t.text == Localize("无生效合同", "No active contract")),
                            "A free player must not show the old team's active salary.");
                    press("Close Team Member");
                    yield return null;
                    require(receipt.gameObject.activeInHierarchy && !notice.Pending &&
                        Mathf.Abs(scroll.verticalNormalizedPosition - position) < .005f && restored.Balance == reference,
                        "Return to the same paid result at the same scroll position.");
                }
                foreach (var step in capture("PastBack")) yield return step;
            }
            finally
            {
                view.gameObject.SetActive(false);
                Destroy(view.gameObject);
                home.gameObject.SetActive(true);
            }
        }
    }
}
#endif
