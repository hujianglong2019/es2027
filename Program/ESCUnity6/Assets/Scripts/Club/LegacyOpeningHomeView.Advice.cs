using System;
using System.Linq;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using static ESportsClub.Club.LegacyTitleGameSettings;
using Role = ESportsClub.Club.LegacyOpeningStaff.Role;

namespace ESportsClub.Club
{
    public sealed partial class LegacyOpeningHomeView
    {
        private Transform advice;
        private RectTransform adviceHint;
        private Sprite[] adviceIcons;
        private bool showingAdvice;

        private void HideAdvice()
        {
            showingAdvice = false;
            if (advice != null)
                advice.gameObject.SetActive(false);
            if (adviceHint != null)
                adviceHint.gameObject.SetActive(false);
        }

        private void LateUpdate()
        {
            RefreshPreparationCover();
            UpdatePageHistory();
            // UIGameAdvise is rebuilt on return to the unobstructed club, not every frame.
            if (league == null || league.Stage != LegacyOpeningLeague.OpeningStage.Confirmed || HasOpenPanel)
            {
                if (showingAdvice)
                    HideAdvice();
                return;
            }
            if (showingAdvice)
                return;
            if (advice == null)
            {
                advice = LegacyOpeningCareerMenu.Instantiate("UI/Club/game_advice", transform, "UIGameAdvise", funds.font).transform;
                advice.SetAsFirstSibling();
                foreach (var graphic in advice.GetComponentsInChildren<Graphic>(true))
                    graphic.raycastTarget = false;
            }
            advice.gameObject.SetActive(true);
            showingAdvice = true;
            ShowPlayerAdvice(PrepareAdvice("Player", Localize("选手建议", "Player advice")));
            var observers = PrepareAdvice("Staff", Localize("职员建议", "Staff advice"));
            var club = PrepareAdvice("Club", Localize("俱乐部建议", "Club advice"));

            int count = 0;
            foreach (var appointment in league.ObserversOn(currentDate))
            {
                var staff = appointment.Staff;
                if (league.Scouting.ActiveCountFor(currentDate, staff.Id) != 0 || league.Scouting.CurrentSeek(staff.Id) != null)
                    continue;
                var card = AdviceCard(observers, count++, "Search Players " + staff.Id, AdviceIcon("scouting"),
                    Localize("分析师空闲，可以派出搜寻选手。", "This analyst is available to search for players."), () =>
                    {
                        OpenScouting();
                        scouting?.SearchWith(staff.Id);
                    });
                LegacyOpeningStaffCenterView.ShowStaffHead(card.Find("Head"), staff);
            }
            count = 0;
            void ClubCard(string name, Sprite icon, string message, Action open)
            {
                var card = AdviceCard(club, count++, name, icon, message, open);
                var badge = LegacyClubBadgeView.BindOriginal(card.Find("clubicon"));
                badge.ShowNamedBadge(league.PlayerClub.Name, league.PlayerClub.BadgeFigure, league.IdentityEditConfig.Colors);
                // UIGameAdviseClub forwards the club name to UITeam. The rest of the card runs the advice.
                var label = badge.ClubNameLabel;
                var link = label.GetComponent<Button>() ?? label.gameObject.AddComponent<Button>();
                link.targetGraphic = label;
                label.raycastTarget = true;
                link.onClick.RemoveAllListeners();
                link.onClick.AddListener(() =>
                {
                    if (showingAdvice && !HasOpenPanel && link.isActiveAndEnabled && link.IsInteractable())
                        PlayAdvice(OpenTeamHome);
                });
            }

            if (league.Construction.CanBuildNow)
                ClubCard("Build Facility", AdviceIcon("construction"), Localize("可建造或升级俱乐部设施。", "Build or upgrade a club facility."), OpenFacility);
            foreach (var role in new[] { Role.Coach, Role.Observer })
            {
                if (league.StaffOn(role, currentDate).Count() >= league.StaffCapacity(role, currentDate))
                    continue;
                var model = league.StaffRecruitment;
                var method = model.Methods.LastOrDefault(m => m.Role == role && model.IsAvailable(m, currentDate));
                if (method == null || model.ActiveFor(role) != null)
                    continue;
                adviceIcons ??= Resources.LoadAll<Sprite>("UI/common2");
                ClubCard(role == Role.Coach ? "Recruit Coach" : "Recruit Analyst",
                    adviceIcons.First(sprite => sprite.name == method.Icon),
                    role == Role.Coach ? Localize("有空缺的教练职位，可以招聘教练。", "There is a vacancy for a coach.")
                        : Localize("有空缺的分析师职位，可以招聘分析师。", "There is a vacancy for an analyst."),
                    () => GetStaffCenter().ShowRecruitment(league, currentDate, role));
            }
        }

        private void ShowPlayerAdvice(Transform rows)
        {
            // The original shows the lowest active AdviseType on each player.
            var pending = league.TeamRelations.PlayerDialogues.Select(reply => reply.Member.Id).ToHashSet();
            int index = 0;
            foreach (var player in league.AllPlayerMembers)
            {
                int memberId = player.Id;
                Transform card;
                if (pending.Contains(memberId))
                {
                    card = AdviceCard(rows, index++, "Dialogue " + memberId, AdviceIcon("communication"),
                        Localize("我有话想和你说。", "I'd like to talk."), () =>
                        {
                            // UIGameAdvisePlayer keeps the sender's profile under the conversation.
                            OpenRosterPanel(() => roster.ShowProfileOverview(player));
                            appearanceDialogue ??= CreatePlayerDialogueView();
                            appearanceDialogue.OpenAdvice(league, memberId);
                        });
                }
                else if (league.TeamRelations.WaitingAdvice(memberId) is { } waiting)
                {
                    string prompt = waiting.Kind switch
                    {
                        LegacyOpeningTeamRelations.Concern.Salary => Localize("查看这名选手的加薪诉求。", "Review this player's pay request."),
                        LegacyOpeningTeamRelations.Concern.Teammate => Localize("查看这名选手的补强诉求。", "Review this player's squad request."),
                        _ => Localize("查看这名选手的出场诉求。", "Review this player's playing time request.")
                    };
                    card = AdviceCard(rows, index++, "Concern " + memberId, null, prompt,
                        () => OpenTeamRelationsForPlayer(memberId));
                    var face = card.Find("Anim/Icon").GetComponent<Image>();
                    face.gameObject.SetActive(true);
                    face.color = Color.white;
                    LegacyOpeningPublicityView.ApplySprite(face, "face_2");
                    int days = waiting.Days;
                    var tip = card.Find("Anim/bg/Tip");
                    tip.gameObject.SetActive(days > 0);
                    tip.Find("Msg").GetComponent<Text>().text = Localize($"{days}天", days == 1 ? "1 day" : $"{days} days");
                }
                else if (league.Training.NeedsTraining(player, currentDate))
                {
                    card = AdviceCard(rows, index++, "Train " + memberId, AdviceIcon("training"),
                        Localize("我的基础能力很久没有提高了，请帮我安排训练。", "My abilities haven't improved in a while. Could I get some training?"),
                        () => OpenMemberTraining(memberId));
                }
                else if (league.GameType == LegacyOpeningConfig.Game.MOBA &&
                    league.MobaResearch.NextSkill(player) is { } skill)
                {
                    adviceIcons ??= Resources.LoadAll<Sprite>("UI/common2");
                    card = AdviceCard(rows, index++, "Research " + memberId, adviceIcons.First(sprite => sprite.name == "icon_artifice"),
                        Localize("这名选手的英雄理解已足够，可以研发下一星级的技巧。",
                            "This player has enough hero knowledge to research the next skill level."),
                        () => { OpenMobaResearch(); research?.FocusPlayer(memberId, skill.HeroId, skill.Level); });
                }
                else if (league.Training.PotentialFor(memberId) is { stage: LegacyOpeningTraining.PotentialStage.Active } challenge)
                {
                    card = AdviceCard(rows, index++, "Potential " + memberId, null,
                        league.Training.DescribePotential(player, challenge),
                        () => OpenRosterPanel(() => roster.ShowProfileOverview(player)));
                    var tip = card.Find("Anim/bg/Tip");
                    tip.gameObject.SetActive(true);
                    var label = tip.Find("Msg").GetComponent<Text>();
                    label.resizeTextForBestFit = true;
                    label.resizeTextMinSize = 12;
                    label.resizeTextMaxSize = Mathf.Max(14, label.fontSize);
                    label.text = Localize("突破中", "Goal");
                }
                else
                    continue;

                var identity = player.Draft.PlayerIdentity;
                var head = card.Find("Anim/bg/Head");
                LegacyOpeningContractPortrait.Show(head, identity);
                head.Find("name").GetComponent<Text>().text = identity.Nickname;
            }
        }

        private Sprite AdviceIcon(string key) => navigation.First(item => item.name == key).icon;

        private Transform PrepareAdvice(string group, string title)
        {
            var section = advice.Find(group);
            section.Find("Title").GetComponent<Text>().text = title;
            section.gameObject.SetActive(false);
            var rows = section.Find("Rows");
            foreach (Transform item in rows)
                item.gameObject.SetActive(false);
            return rows;
        }

        private Transform AdviceCard(Transform rows, int index, string id, Sprite icon, string message, Action open)
        {
            // Keep the authored template hidden to avoid copying a previous binding or portrait.
            var card = rows.childCount > index + 1 ? rows.GetChild(index + 1) : Instantiate(rows.GetChild(0), rows, false);
            card.name = "Advice " + id;
            var visuals = card.Find("Anim") ?? card;
            var mark = visuals.Find("Icon").GetComponent<Image>();
            mark.sprite = icon;
            mark.color = new Color32(45, 255, 255, 255);
            mark.preserveAspect = true;
            mark.gameObject.SetActive(icon != null);
            var body = visuals == card ? card : visuals.Find("bg");
            body.Find("Tip").gameObject.SetActive(false);
            var button = card.GetComponent<Button>();
            button.targetGraphic = body.GetComponent<Image>();
            button.targetGraphic.raycastTarget = true;
            button.onClick.RemoveAllListeners();
            button.onClick.AddListener(() =>
            {
                if (!showingAdvice || HasOpenPanel || !card.gameObject.activeInHierarchy)
                    return;
                PlayAdvice(open);
            });
            if (!card.TryGetComponent(out EventTrigger hover))
                hover = card.gameObject.AddComponent<EventTrigger>();
            hover.triggers.Clear();
            var enter = new EventTrigger.Entry { eventID = EventTriggerType.PointerEnter };
            enter.callback.AddListener(_ => ShowAdviceHint(card, message));
            hover.triggers.Add(enter);
            var leave = new EventTrigger.Entry { eventID = EventTriggerType.PointerExit };
            leave.callback.AddListener(_ => { if (adviceHint != null) adviceHint.gameObject.SetActive(false); });
            hover.triggers.Add(leave);
            card.gameObject.SetActive(true);
            rows.parent.gameObject.SetActive(true);
            return card;
        }

        private void PlayAdvice(Action open)
        {
            LegacyTitleSettingsView.PlayClick();
            HideAdvice();
            open();
        }

        private void ShowAdviceHint(Transform card, string message)
        {
            if (!showingAdvice || HasOpenPanel)
                return;
            if (adviceHint == null)
            {
                adviceHint = (RectTransform)LegacyOpeningCareerMenu.Instantiate("UI/Club/SponsorMail/UIHint", transform,
                    "Advice Hint", funds.font).transform;
                adviceHint.anchorMin = adviceHint.anchorMax = adviceHint.pivot = Vector2.one * .5f;
                adviceHint.sizeDelta = new Vector2(380, 90);
                adviceHint.Find("content").GetComponent<RectTransform>().sizeDelta = adviceHint.sizeDelta;
                foreach (var graphic in adviceHint.GetComponentsInChildren<Graphic>(true))
                    graphic.raycastTarget = false;
            }
            var anchor = (Vector2)transform.InverseTransformPoint(card.position);
            float edge = ((RectTransform)transform).rect.width * .5f;
            adviceHint.anchoredPosition = anchor + Vector2.right * (anchor.x + 470 > edge ? -278 : 278);
            adviceHint.Find("content/content").GetComponent<Text>().text = message;
            adviceHint.SetAsLastSibling();
            adviceHint.gameObject.SetActive(true);
        }
    }
}
