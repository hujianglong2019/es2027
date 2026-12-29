using System;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using static ESportsClub.Club.LegacyOpeningPlayerContractSheet;
using static ESportsClub.Club.LegacyOpeningScheduleView;
using static ESportsClub.Club.LegacyOpeningSocialPanel;
using static ESportsClub.Club.LegacyTitleGameSettings;
using Listing = ESportsClub.Club.LegacyOpeningContractMarket.Listing;
using Member = ESportsClub.Club.LegacyOpeningLeague.LeagueMember;
using Object = UnityEngine.Object;

namespace ESportsClub.Club
{
    internal sealed partial class LegacyOpeningTeamHomeView
    {
        private RectTransform memberLayer;
        private LegacyOpeningScoutSearchView rivalSearch;
        private LegacyOpeningRosterEditor memberEditor;
        private Image rivalRow;
        private Color rowColor;
        private float originalScale;

        internal void SetRivalMarketOpen(bool open)
        {
            if (memberLayer == null) return;
            var controls = LegacyOpeningFreeMarketView.ProfileControls(root);
            controls.interactable = !open;
        }

        private void CloseMemberSide()
        {
            if (memberLayer == null) return;
            SetRivalMarketOpen(false);
            memberEditor?.Destroy();
            memberEditor = null;
            rivalSearch?.Close();
            rivalSearch = null;
            if (rivalRow != null) rivalRow.color = rowColor;
            rivalRow = null;
            memberLayer.gameObject.SetActive(false);
            Object.Destroy(memberLayer.gameObject);
            memberLayer = null;
            frame.localScale = Vector3.one * originalScale;
            PositionForProfile(false);
        }

        private void FitMemberSide(RectTransform side)
        {
            originalScale = frame.localScale.x;
            float gap = 8;
            float total = frame.rect.width + gap + side.rect.width;
            float scale = Mathf.Min(originalScale, (Mathf.Max(32, root.rect.width) - 16) / total);
            frame.localScale = side.localScale = Vector3.one * scale;
            float shift = Mathf.Max(0, (frame.rect.width * .5f + gap + side.rect.width) * scale + 8 - root.rect.width * .5f);
            frame.anchoredPosition = Vector2.left * shift;
            side.anchoredPosition = Vector2.right * ((total + gap) * .5f * scale - shift);
        }

        private void BindMemberEditor(RectTransform side, RectTransform overlay, Member member, string button,
            Action<int> applied, LegacyOpeningLeague.ContractDeparture released = null)
        {
            var edit = side.Find("Free Agent Information/Scroll View/Viewport/Content/person/editBtn");
            edit.gameObject.SetActive(true);
            edit.Find("Text").GetComponent<Text>().text = Localize("编辑", "Edit");
            Wire(edit, button, () =>
            {
                if (overlay == null || overlay != memberLayer || !overlay.gameObject.activeInHierarchy) return;
                memberEditor ??= new LegacyOpeningRosterEditor(root, LegacyOpeningFreeMarketView.ProfileControls(overlay), applied);
                memberEditor.Open(league, member.Id, released == null ? member.TeamId : null, released);
            });
        }

        internal void ShowReleased(LegacyOpeningLeague.ContractDeparture released, Action changed)
        {
            if (!IsOpen || !Own || released.Day != day || !released.Record.terminated) return;
            CloseMemberSide();
            var member = released.Member;
            var draft = member.Draft;
            var overlay = memberLayer = Rect("Team Released Profile", root, Vector2.zero, Vector2.one);
            var side = (RectTransform)LegacyOpeningCareerMenu.Instantiate("UI/Club/player_side", overlay,
                "Released Team Member", font).transform;
            var role = league.GameType == LegacyOpeningConfig.Game.FPS
                ? LegacyOpeningFpsPresentation.RoleLabel(draft.Positions[0])
                : LegacyOpeningCoachView.TrainingPositionName(draft.Positions[0]);
            var division = league.LeagueOptions.First(item => item.Id == league.GetEnrolledLeagueId(day));
            var body = PrepareProfile(side, font, league, day, draft, role, division.Abbreviation, out var scroll);
            var deal = body.Find("contract");
            deal.Find("contractSelf").gameObject.SetActive(false);
            var contract = deal.Find("contract");
            contract.gameObject.SetActive(true);
            foreach (Transform child in contract)
                child.gameObject.SetActive(child.name == "freeAgent");
            ContractText(contract, "freeAgent", Localize("自由选手", "Free agent"));
            string value = FormatMoney(league.ContractMarket.SquadPlayerValue(member));
            ContractText(contract, "freeAgent/value", Localize("身价 ", "Value ") + value).fontStyle = FontStyle.Normal;
            LegacyOpeningFreeMarketView.BindScoutingSide(overlay, font, league, body, scroll, draft, member.Id,
                new LegacyOpeningScouting.Report(1, 1, 0, 0), null,
                Localize($"体力　{draft.Endurance}\n30 天内不可回签", $"Stamina    {draft.Endurance}\nCannot re-sign for 30 days"), null);
            LegacyOpeningCareerMenu.Bind(side, "Btn_Close", "Close Released Member", CloseMemberSide);
            FitMemberSide(side);
            BindMemberEditor(side, overlay, member, "Edit Released Member", id =>
            {
                changed();
                ShowReleased(released, changed);
            }, released);
        }

        // UITeamHome opens UITeamMember alongside the same team, without pushing the transfer screen.
        internal void ShowRival(Member member, Action<Listing> review, Action changed)
        {
            if (!IsOpen || Own || member.TeamId != TeamId) return;
            int slot = Array.FindIndex(Club.Members.ToArray(), item => item.Id == member.Id);
            if (slot < 0) return;
            CloseMemberSide();
            var team = Club;
            var division = league.LeagueOptions.First(item => item.Id == league.GetEnrolledLeagueId(day));
            var report = league.Scouting.GetSpectatorReport(member.Id, day);
            var market = league.ContractMarket;
            var quote = market.FindOffer(team.Id, member.Id, day);
            var overlay = Rect("Team Rival Profile", root, Vector2.zero, Vector2.one);
            memberLayer = overlay;
            bool Active() => overlay != null && overlay == memberLayer && overlay.gameObject.activeInHierarchy &&
                team.Id == TeamId && !Own;

            void Investigate()
            {
                if (!Active()) return;
                var controls = LegacyOpeningFreeMarketView.ProfileControls(overlay);
                int first = league.DefaultObserverId(day);
                rivalSearch = new LegacyOpeningScoutSearchView(root, controls, font, league, day, first, id =>
                {
                    changed();
                    if (Active()) ShowRival(member, review, changed);
                }, rival: member);
            }

            var side = (RectTransform)LegacyOpeningContractMarketView.RivalProfile(overlay, font, league,
                day, team, member, report, quote, division.Abbreviation, false, Investigate, out var contract);
            side.name = "Rival Team Member";
            LegacyOpeningCareerMenu.Bind(side, "Btn_Close", "Close Rival Member", CloseMemberSide);
            FitMemberSide(side);
            rivalRow = page.Find("TeamMembers/Scroll View/Viewport/Content/Team Member " + slot).GetComponent<Image>();
            rowColor = rivalRow.color;
            rivalRow.color = new Color(.12f, .33f, .4f, .7f);

            BindMemberEditor(side, overlay, member, "Edit Rival Member", id =>
            {
                if (!Active()) return;
                changed();
                RefreshAfterProfile();
                var current = Club.Members.FirstOrDefault(candidate => candidate.Id == id);
                if (current != null) ShowRival(current, review, changed);
            });

            var followNode = (RectTransform)contract.Find("btnNegotiateContract");
            followNode.gameObject.SetActive(true);
            followNode.anchoredPosition += Vector2.left * 145;
            Button follow = null;
            follow = Wire(followNode, "Follow Rival Member", () =>
            {
                if (!Active()) return;
                LegacyOpeningHomeView.StyleMarketFollow(follow, market.ToggleFollow(member.Id));
                changed();
            });
            LegacyOpeningHomeView.StyleMarketFollow(follow, market.IsFollowed(member.Id));
            var offer = contract.Find("btnNegotiateTransfer");
            offer.gameObject.SetActive(true);
            var view = Wire(offer, "Review Rival Offer", () =>
            {
                if (!Active() || quote == null || !market.CurrentOffer(quote, day)) return;
                review(quote);
            });
            view.interactable = quote != null;
            view.GetComponentInChildren<Text>(true).text = quote != null
                ? Localize("查看报价", "View quote") : Localize("暂不可转会", "Unavailable");
        }
    }
}
