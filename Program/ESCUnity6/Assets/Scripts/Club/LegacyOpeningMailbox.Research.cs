using System;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using static ESportsClub.Club.LegacyTitleGameSettings;
using Moba = ESportsClub.Club.LegacyOpeningMobaResearch;
using Fps = ESportsClub.Club.LegacyOpeningFpsResearch;

namespace ESportsClub.Club
{
    public sealed partial class LegacyOpeningMailbox
    {
        internal LegacyOpeningMobaDraftBoard ResearchArt { private get; set; }
        internal event Action<int> ResearchSpaceRequested;
        private RectTransform researchPaper, mobaResult, fpsResult;
        private GameObject researchSpaceDialog;
        private ScrollRect researchScroll;
        private Button viewProject, collectResult;

        private Sprite ResearchSender(SocialMail item, out LegacyOpeningLeague.LeagueMember player)
        {
            player = null;
            if (item.ResearchId is not int id)
                return null;
            var fps = league.GameType == LegacyOpeningConfig.Game.FPS ? league.FpsResearch.Find(id) : null;
            if (fps != null && (!fps.IsSkill || string.IsNullOrWhiteSpace(fps.coachName)))
            {
                player = league.AllPlayerMembers.FirstOrDefault(candidate => candidate.Id == fps.memberId);
                return player == null ? SecretaryPortrait : null;
            }
            int coachId = fps?.coachId ?? league.MobaResearch.Projects.Single(p => p.Id == id).CoachId;
            return league.TrainingCoach(coachId) is { } coach
                ? LegacyRosterPortraits.ResolveStaff(coach.Portrait) : SecretaryPortrait;
        }

        private void CreateResearchLetter()
        {
            researchPaper = CreateMailPaper("Research Result Letter");
            var viewport = new GameObject("Research Result Viewport", typeof(RectTransform), typeof(Image),
                typeof(RectMask2D)).GetComponent<RectTransform>();
            viewport.SetParent(researchPaper, false);
            FitBody(viewport);
            viewport.GetComponent<Image>().color = Color.clear;
            researchScroll = researchPaper.gameObject.AddComponent<ScrollRect>();
            researchScroll.viewport = viewport;
            researchScroll.horizontal = false;
            researchScroll.movementType = ScrollRect.MovementType.Clamped;
            researchScroll.scrollSensitivity = 28;

            var footer = LoadSponsorPart("SponsorMailControls", researchPaper);
            footer.anchorMin = Vector2.zero;
            footer.anchorMax = Vector2.right;
            footer.sizeDelta = new Vector2(0, 50);
            footer.anchoredPosition = new Vector2(0, -50.5f);
            collectResult = footer.GetComponentInChildren<Button>(true);
            collectResult.name = "Acknowledge Social Mail";
            viewProject = Instantiate(collectResult, footer, false);
            viewProject.transform.Find("ShineBG").gameObject.SetActive(false);
            collectResult.onClick.AddListener(CollectResearchResult);
            viewProject.onClick.AddListener(() =>
            {
                if (showingSocial?.ResearchId is int id)
                    SocialResearchRequested?.Invoke(id);
            });
        }

        private RectTransform ResearchContent(ref RectTransform content, string type)
        {
            if (content == null)
            {
                content = (RectTransform)LegacyOpeningCareerMenu.Instantiate("UI/Club/mail_content_research_" + type,
                    researchScroll.viewport, "Original " + type.ToUpperInvariant() + " Research Result", sender.font).transform;
                content.anchorMin = content.anchorMax = content.pivot = new Vector2(.5f, 1);
                content.sizeDelta = new Vector2(1056, content.sizeDelta.y);
            }
            content.gameObject.SetActive(true);
            researchScroll.content = content;
            return content;
        }

        private void ShowResearchLetter()
        {
            if (showingSocial?.ResearchId is not int id)
                return;
            if (researchPaper == null)
                CreateResearchLetter();
            else
                CloseLetterMember();
            researchPaper.gameObject.SetActive(true);
            if (mobaResult != null)
                mobaResult.gameObject.SetActive(false);
            if (fpsResult != null)
                fpsResult.gameObject.SetActive(false);
            bool fps = league.GameType == LegacyOpeningConfig.Game.FPS;
            bool ready, replace;
            int memberId;
            string blocker;
            if (fps)
            {
                var project = league.FpsResearch.Find(id);
                memberId = project.memberId;
                ready = project.state == Fps.State.Ready;
                replace = league.FpsResearch.CanMakeRoom(project);
                blocker = ready ? league.FpsResearch.ClaimBlocker(project) : "";
                RenderFpsResult(ResearchContent(ref fpsResult, "fps"), project, blocker);
            }
            else
            {
                var project = league.MobaResearch.Projects.Single(p => p.Id == id);
                memberId = project.MemberId;
                ready = project.Status == Moba.State.Ready;
                replace = league.MobaResearch.CanMakeRoom(project);
                blocker = ready ? league.MobaResearch.LearnBlocker(id) : "";
                RenderMobaResult(ResearchContent(ref mobaResult, "moba"), project, blocker);
            }
            bool action = ready && (blocker.Length == 0 || replace);
            viewProject.interactable = league.AllPlayerMembers.Any(member => member.Id == memberId);
            viewProject.name = fps ? "View FPS Research From Mail" : "View MOBA Research From Mail";
            ((RectTransform)viewProject.transform).anchoredPosition = new Vector2(action ? -178 : -5, 0);
            ResearchLabel(viewProject.GetComponentInChildren<Text>(true), Localize("查看研发", "Research"));
            collectResult.gameObject.SetActive(action);
            collectResult.interactable = action;
            collectResult.name = replace ? "Make Room From Research Mail" : "Acknowledge Social Mail";
            ResearchLabel(collectResult.GetComponentInChildren<Text>(true), replace ? Localize("腾出容量", "Make room")
                : fps ? Localize("领取", "Claim") : Localize("学习", "Learn"));
            LayoutRebuilder.ForceRebuildLayoutImmediate(researchScroll.content);
            researchScroll.StopMovement();
            researchScroll.content.anchoredPosition = Vector2.zero;
            socialGroups[showingSocial.Key].SetReadState(true, selected: true);
            RefreshUnreadCount();
        }

        internal void RefreshResearchLetter()
        {
            if (showingSocial?.ResearchId == null)
                return;
            ShowResearchLetter();
            PresentMailHeader(socialGroups[showingSocial.Key]);
        }

        private void AskForResearchSpace(int id, bool fps)
        {
            if (researchSpaceDialog != null && researchSpaceDialog.activeSelf)
                return;

            string owner, item, cost;
            if (fps)
            {
                var model = league.FpsResearch;
                var project = model.Find(id);
                owner = project.memberName;
                string reward = project.IsSkill ? Fps.SkillName(project.skillId) : Localize("地图理解", "Map knowledge");
                item = $"{Fps.MapName(project.mapId)} · {reward}";
                cost = model.ClaimBlocker(project);
            }
            else
            {
                var model = league.MobaResearch;
                var project = model.Projects.Single(p => p.Id == id);
                owner = project.MemberName;
                var data = league.AllPlayerMembers.Single(m => m.Id == project.MemberId).Draft.Development;
                float required = data.SkillCost + model.SkillPoints(project.Skill) - data.Capacity;
                item = ResearchArt.Localize(league.DevelopmentRules.GetSkillNameKey(project.Skill.EffectId));
                cost = Localize($"技巧容量不足，还需腾出 {required:0.##} 点。",
                    required == 1 ? "Free 1 more skill point to learn this skill." :
                    $"Free {required:0.##} more skill points to learn this skill.");
            }

            // The inbox is only one column wide. The original top-level UIDialog covers the full home.
            var source = showingSocial;
            researchSpaceDialog = LegacyOpeningResearchForm.ConfirmAction((RectTransform)transform.parent, sender.font,
                "Mail", owner, item, Localize("选择遗忘项", "Choose items"),
                cost + Localize("\n现在前往遗忘列表吗？取消会保留成果。",
                    " Choose what to forget now? Cancel to keep the result for later."), () =>
                {
                    if (!isActiveAndEnabled || showingSocial != source || showingSocial?.ResearchId != id)
                        return;
                    bool needed = fps ? league.FpsResearch.CanMakeRoom(league.FpsResearch.Find(id)) :
                        league.MobaResearch.CanMakeRoom(league.MobaResearch.Projects.FirstOrDefault(p => p.Id == id));
                    if (needed)
                        ResearchSpaceRequested?.Invoke(id);
                    else
                        RefreshResearchLetter();
                });
        }

        private void CollectResearchResult()
        {
            if (showingSocial?.ResearchId is not int id || !collectResult.IsInteractable() ||
                !collectResult.gameObject.activeInHierarchy)
                return;
            bool fps = league.GameType == LegacyOpeningConfig.Game.FPS;
            bool replace = fps ? league.FpsResearch.CanMakeRoom(league.FpsResearch.Find(id))
                : league.MobaResearch.CanMakeRoom(league.MobaResearch.Projects.FirstOrDefault(p => p.Id == id));
            if (replace)
            {
                AskForResearchSpace(id, fps);
                return;
            }
            bool collected = fps ? league.FpsResearch.TryClaim(id) : league.MobaResearch.TryLearn(id, out _);
            RefreshResearchLetter();
            if (collected)
                SocialNoticeChanged?.Invoke();
        }
    }
}
