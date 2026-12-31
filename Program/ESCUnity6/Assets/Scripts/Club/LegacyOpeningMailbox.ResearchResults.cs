using System;
using System.Collections.Generic;
using System.Linq;
using ESportsClub.Simulation;
using UnityEngine;
using UnityEngine.UI;
using static ESportsClub.Club.LegacyOpeningTrainingView;
using static ESportsClub.Club.LegacyTitleGameSettings;
using Moba = ESportsClub.Club.LegacyOpeningMobaResearch;
using Fps = ESportsClub.Club.LegacyOpeningFpsResearch;

namespace ESportsClub.Club
{
    public sealed partial class LegacyOpeningMailbox
    {
        private Dictionary<string, Sprite> researchSymbols;
        private LegacyOpeningMobaSkillHint.Panel resultHint;

        private Sprite ResultTarget(LegacyStarterRoster.HeroSkill skill)
        {
            var rules = league.DevelopmentRules;
            return skill.HeroId > 0 && rules.ContainsChampion(skill.HeroId)
                ? LegacyRosterPortraits.ResolveHero(rules.GetChampion(skill.HeroId).Image)
                : ResearchArt.SkillClassIcon(skill.Character);
        }

        private void BindResultHint(Transform card, LegacyStarterRoster.HeroSkill skill)
        {
            resultHint ??= new LegacyOpeningMobaSkillHint.Panel(KnowledgeLayer, sender.font, league.DevelopmentRules,
                ResearchArt.Localize, ResearchArt.SkillTypeIcon, ResultTarget, researchResult: true);
            LegacyOpeningMobaSkillHint.Bind(ResearchHint(card), resultHint, skill, (skill.Stars, skill.Type), skill.HeroId <= 0);
        }

        private static Transform ResearchHint(Transform card)
        {
            var hint = card.Find("Hint");
            // The concealment eye is drawn above the portrait and its child image receives raycasts.
            hint.SetAsLastSibling();
            var area = hint.GetComponent<Image>() ?? hint.gameObject.AddComponent<Image>();
            area.color = Color.clear;
            area.enabled = area.raycastTarget = true;
            hint.gameObject.SetActive(true);
            return hint;
        }

        private static void ResearchLabel(Text text, string caption)
        {
            text.supportRichText = false;
            text.text = caption;
            LegacyOpeningExpenseDialog.FitLine(text, 12, 20);
            text.raycastTarget = false;
        }

        private static void ResultText(Transform section, string path, string caption) =>
            ResearchLabel(section.Find(path).GetComponent<Text>(), caption);

        private static void ResultIcon(Transform icon, Sprite sprite)
        {
            var image = icon.GetComponent<Image>();
            image.sprite = sprite;
            image.preserveAspect = true;
            image.enabled = sprite != null;
            image.raycastTarget = false;
        }

        private void ResearchPlayer(Transform head, int id, string name)
        {
            var player = league.AllPlayerMembers.FirstOrDefault(member => member.Id == id);
            head.gameObject.SetActive(player != null);
            if (player == null)
                return;
            LegacyOpeningFpsTacticManagerView.BindPortrait(head, player);
            ResultText(head, "head/nickname", name);
            // Keep the original child name. Each discipline reuses its paper for subsequent reports.
            var letter = showingSocial;
            LegacyOpeningSocialPanel.Wire(head, head.name, () =>
            {
                if (showingSocial != letter || !head.gameObject.activeInHierarchy) return;
                var owner = league.AllPlayerMembers.FirstOrDefault(member => member.Id == id);
                if (owner != null) ShowLetterMember(owner);
            });
        }

        private static void ResultStars(Transform card, int level)
        {
            ResultText(card, "Effect/title", Localize("星级", "Tier"));
            DrawSegments(card.Find("Effect/value"), level / 5f);
            card.Find("Hint").gameObject.SetActive(false);
            card.Find("Level").gameObject.SetActive(false);
        }

        private void RenderMobaResult(RectTransform body, Moba.Project project, string blocker)
        {
            var skill = project.Skill;
            string status = project.Status switch
            {
                Moba.State.Learned => Localize("已学习", "Learned"),
                Moba.State.Discarded => Localize("已放弃", "Discarded"),
                _ => blocker.Length > 0 ? blocker : Localize("待学习", "Ready to learn")
            };
            int days = (project.DueOn - project.StartedOn).Days;
            string message = Localize($"{project.MemberName} 用 {days} 天完成了 {skill.Stars} 星技巧研发。",
                $"{project.MemberName} completed tier {skill.Stars} skill research in {days} days.");
            ResultText(body, "Top/ContentText", message + "\n" + status);
            var main = body.Find("Content");
            main.Find("Understand").gameObject.SetActive(false);
            ResultText(main, "Text", Localize("选手", "Player"));
            ResearchPlayer(main.Find("Member"), project.MemberId, project.MemberName);
            var result = main.Find("Skill");
            result.gameObject.SetActive(true);
            int progressHeight = ShowHeroProgress(result, project);
            var card = result.Find("Result/Item");
            var rules = league.DevelopmentRules;
            bool hero = skill.HeroId > 0 && rules.ContainsChampion(skill.HeroId);
            ResultText(result, "Result/Result", Localize($"研发成果 · 占用 {league.MobaResearch.SkillPoints(skill):0.##} 点容量",
                $"New skill · Capacity cost {league.MobaResearch.SkillPoints(skill):0.##}"));
            ResultText(card, "Name", ResearchArt.Localize(rules.GetSkillNameKey(skill.EffectId)));
            ResultIcon(card.Find("Type"), ResearchArt.SkillTypeIcon(skill.Type));
            var target = ResultTarget(skill);
            ResultIcon(card.Find("Hero"), target);
            ResultStars(card, skill.Stars);
            BindResultHint(card, skill);
            card.Find("Hide").gameObject.SetActive(skill.HiddenUses > 0);
            var materials = (RectTransform)result.Find("Material");
            materials.anchoredPosition = new Vector2(0, -173 - progressHeight);
            ResultText(materials, "Text (1)", Localize("消耗理解", "Knowledge spent"));
            var cost = materials.Find("Material/Hero (3)");
            foreach (Transform child in cost.parent)
                child.gameObject.SetActive(child == cost);
            mailKnowledge.Bind(cost, KnowledgeLayer, rules, hero ? skill.HeroId : 0);
            ResultIcon(cost.Find("Hero"), target);
            ResultText(cost, "Text", hero ? ResearchArt.Localize(rules.GetChampion(skill.HeroId).NameKey)
                : LegacyOpeningMobaResearchView.RoleName(project.Target));
            ResultText(cost, "Number", "× " + Moba.Cost(skill.Stars));
            body.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, 553 + progressHeight);
        }

        private static void ResearchMaterial(Transform card, Sprite sprite, string label, int quantity, int tier = 0)
        {
            ResultIcon(card.Find("Icon/Icon"), sprite);
            ResultText(card, "Name", label + (quantity > 1 ? " × " + quantity : ""));
            foreach (string name in new[] { "Select", "Conflict", "Icon/LVBG", "Icon/LVBG2", "Icon/LV" })
                card.Find(name)?.gameObject.SetActive(false);
            var value = card.Find("value");
            if (value != null)
            {
                value.gameObject.SetActive(tier > 0);
                if (tier > 0)
                    DrawSegments(value, tier / 5f);
            }
        }

        private void RenderFpsResult(RectTransform body, Fps.Project project, string blocker)
        {
            bool skill = project.IsSkill;
            int level = project.level;
            string map = Fps.MapName(project.mapId);
            Sprite plan = project.mapId == 0 ? null :
                Resources.Load<Sprite>("UI/fps_" + LegacyFpsBattlefield.GetMapDefinition(project.mapId).Name.ToLowerInvariant());
            string status = project.state switch
            {
                Fps.State.Claimed => Localize("已领取", "Claimed"),
                Fps.State.Discarded => Localize("已放弃", "Discarded"),
                _ => blocker.Length > 0 ? blocker : Localize("待领取", "Ready to claim")
            };
            string item = skill ? Fps.SkillName(project.skillId) : Localize("地图理解", "map knowledge");
            int days = (project.DueOn - project.StartedOn).Days;
            ResultText(body, "ContentText", Localize($"{project.memberName} 用 {days} 天完成了 {map} 的 {level} 星{item}研发。",
                $"{project.memberName} completed tier {level} {item} research on {map} in {days} days.") + "\n" + status);
            ResultText(body, "Player/Title", Localize("选手", "Player"));
            ResearchPlayer(body.Find("Player/Member"), project.memberId, project.memberName);
            ShowMapProgress(body, project, plan, map);
            body.Find("SkillResult").gameObject.SetActive(skill);
            body.Find("Material").gameObject.SetActive(skill);
            body.Find("MapKnowledgeResult").gameObject.SetActive(!skill);
            body.Find("MapKnowledgeMaterial").gameObject.SetActive(!skill);
            if (skill)
            {
                researchSymbols ??= Resources.LoadAll<Sprite>("UI/fps").ToDictionary(sprite => sprite.name);
                ResultText(body, "SkillResult/Title", Localize($"研发成果 · 占用 {Fps.SkillCost(level)} 点容量",
                    $"New skill · Capacity cost {Fps.SkillCost(level)}"));
                var card = body.Find("SkillResult/Item");
                ResultText(card, "Name", item);
                ResultIcon(card.Find("Icon"), researchSymbols.GetValueOrDefault(Fps.SkillIcon(project.skillId)));
                ResultIcon(card.Find("Map"), plan);
                ResultStars(card, level);
                ResultText(body, "Material/title", Localize($"消耗 {map} {level} 星地图理解 × 1 及以下技巧理解",
                    $"Spent one tier {level} {map} map entry and the techniques below"));
                var items = body.Find("Material/Material");
                var m4 = items.Find("Konwledge");
                var peek = items.Find("Peek");
                if (peek == null)
                {
                    peek = Instantiate(m4, items, false);
                    peek.name = "Peek";
                }
                ResearchMaterial(m4, researchSymbols.GetValueOrDefault("icon_m4"), Fps.TechniqueName(Fps.M4Knowledge), level);
                ResearchMaterial(peek, researchSymbols.GetValueOrDefault("icon_peek"), Fps.TechniqueName(Fps.PeekKnowledge), Fps.PeekCost(level));
            }
            else
            {
                ResultText(body, "MapKnowledgeResult/title", Localize("研发成果", "Research result"));
                body.Find("MapKnowledgeResult/waning").gameObject.SetActive(false);
                ResearchMaterial(body.Find("MapKnowledgeResult/MapKnowlegde"), plan, map, 1, level);
                ResultText(body, "MapKnowledgeMaterial/title", Localize($"消耗 {level - 1} 星地图理解",
                    $"Tier {level - 1} map knowledge spent"));
                ResearchMaterial(body.Find("MapKnowledgeMaterial/Material/Konwledge"), plan, map, Fps.MaterialCost, level - 1);
            }
        }
    }
}
