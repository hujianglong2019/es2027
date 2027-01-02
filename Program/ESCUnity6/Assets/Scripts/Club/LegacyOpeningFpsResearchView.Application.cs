using System;
using System.Collections.Generic;
using System.Linq;
using ESportsClub.Simulation;
using UnityEngine;
using UnityEngine.UI;
using static ESportsClub.Club.LegacyOpeningBusinessView;
using static ESportsClub.Club.LegacyOpeningScheduleView;
using static ESportsClub.Club.LegacyOpeningSocialPanel;
using static ESportsClub.Club.LegacyOpeningTrainingView;
using static ESportsClub.Club.LegacyTitleGameSettings;
using Member = ESportsClub.Club.LegacyOpeningLeague.LeagueMember;
using Research = ESportsClub.Club.LegacyOpeningFpsResearch;
using Form = ESportsClub.Club.LegacyOpeningResearchForm;

namespace ESportsClub.Club
{
    internal sealed partial class LegacyOpeningFpsResearchView
    {
        private Form mapApplication, skillApplication;
        private int cardIndex;
        private Form Application => researchingSkills ? skillApplication : mapApplication;
        private Research.Knowledge[] options;
        private LegacyOpeningStaff[] staff;
        private LegacyOpeningStaffCenterView coachSidebar;

        private void OpenApplication(bool skills)
        {
            if (CurrentMember() == null)
                return;
            researchingSkills = skills;
            overview.gameObject.SetActive(false);
            if (skills)
            {
                skillApplication ??= new Form(original, regular, "fps_skill_research", "FPS Skill Application",
                    new[] { "Player", "Map", "Skill", "Konwledge", "Coach", "Summary" }, SubmitApplication, ShowOverview);
                skillApplication.Begin(Localize("技巧研发", "Skill research"), Localize("选择选手", "Select a player"),
                    Localize("选择地图理解", "Select map knowledge"), Localize("选择技巧", "Select a skill"),
                    Localize("所需技巧理解", "Required techniques"), Localize("选择教练", "Select a coach"),
                    Localize("研发概览", "Summary"));
            }
            else
            {
                mapApplication ??= new Form(original, regular, "fps_map_research", "FPS Map Application",
                    new[] { "Player", "Map", "MapKonwledge", "MapKonwledgeNeed", "Summary" }, SubmitApplication, ShowOverview);
                mapApplication.Begin(Localize("地图理解研发", "Map research"), Localize("选择选手", "Select a player"),
                    Localize("选择地图", "Select a map"), Localize("研发目标", "Select target tier"),
                    Localize("所需地图理解", "Required map knowledge"), Localize("研发概览", "Summary"));
            }
            staff = league.CoachesOn(day).Select(item => item.Staff).ToArray();
            SetCaption(Application.Confirm, "开始研发", "Research");
            SelectApplicant(memberIndex);
        }

        private void SelectApplicant(int index)
        {
            SelectPlayer(index);
            cardIndex = coachIndex = skillFamily = 0;
            options = MaterialCards(CurrentMember().Id);
            RefreshApplication();
        }

        private void InspectApplicant(int index)
        {
            // The original portrait opens the player sidebar even when OnClickMember
            // returns early for the same player. Keep the current materials and skill.
            if (index == memberIndex)
                SelectPlayer(index);
            else
                SelectApplicant(index);
        }

        private void SelectApplicationMap(int index)
        {
            // The two original forms rebuild their targets on a map change. Clicking
            // the same skill material again keeps its chosen skill and coach.
            if (researchingSkills && cardIndex == index)
                return;
            cardIndex = index;
            SelectApplicationTarget(0);
        }

        private void SelectApplicationTarget(int index)
        {
            skillFamily = index;
            if (researchingSkills)
            {
                coachIndex = 0;
                if (coachSidebar?.IsOpen == true)
                    SelectPlayer(memberIndex);
            }
            RefreshApplication();
        }

        private void SelectApplicationCoach(int index)
        {
            coachIndex = index;
            RefreshApplication();
            OpenResearchCoach(staff[index].Id);
        }

        private void OpenResearchCoach(int id)
        {
            sidebar.Show(league, day, null);
            coachSidebar ??= new LegacyOpeningStaffCenterView(original, regular, ResearchCoachChanged, null)
                { EmbeddedProfile = true };
            coachSidebar.OpenProfile(league, day, id);
        }

        private void ResearchCoachChanged()
        {
            if (overview.gameObject.activeInHierarchy)
            {
                var position = timeline.verticalNormalizedPosition;
                RenderProjects(null);
                timeline.verticalNormalizedPosition = position;
                changed();
                return;
            }
            // An edit replaces the staff record. Dismissing a coach must not silently
            // assign the application to whoever now occupies that slot.
            int selected = staff[coachIndex].Id;
            staff = league.CoachesOn(day).Select(item => item.Staff).ToArray();
            coachIndex = Array.FindIndex(staff, person => person.Id == selected);
            RefreshApplication();
            changed();
        }

        private static void Grid(Transform section, int count, Action<RectTransform, int> setup)
        {
            var grid = section.Find("Row1") ?? section.Find("Items");
            ResizeCells(grid, grid.GetChild(0), count);
            for (int i = 0; i < count; i++)
            {
                var item = (RectTransform)grid.GetChild(i);
                foreach (var child in item.GetComponentsInChildren<Button>(true))
                    if (child.transform != item)
                        child.enabled = false;
                setup(item, i);
            }
        }

        private static void SelectableIcon(Transform item, Sprite image, string caption, bool selected, int stars = 0)
        {
            Icon(item.Find("Icon/Icon"), image);
            CopyText(item, "Name", caption);
            item.Find("Select").gameObject.SetActive(selected);
            item.Find("Conflict")?.gameObject.SetActive(false);
            var gauge = item.Find("value") ?? item.Find("value (1)");
            if (gauge == null)
                return;
            gauge.gameObject.SetActive(stars > 0);
            if (stars > 0)
                DrawSegments(gauge, stars / 5f);
        }

        private static int Rows(Transform section, int count, string emptyText = "")
        {
            var grid = section.Find("Row1") ?? section.Find("Items");
            var empty = section.Find("No");
            grid.gameObject.SetActive(count > 0);
            section.Find("Cover")?.gameObject.SetActive(false);
            if (empty != null)
            {
                empty.gameObject.SetActive(count == 0);
                SetValue(empty.GetComponent<Text>(), emptyText);
            }
            return count == 0 ? 116 : Form.GridHeight(grid, count);
        }

        private void RefreshApplication()
        {
            var form = Application;
            var player = CurrentMember();
            var roster = league.AllPlayerMembers.ToArray();
            form.ShowPlayers(roster, memberIndex, InspectApplicant, m => Model.Active(m.Id) != null);
            for (int i = 0; i < roster.Length; i++)
                form.Players[i].GetComponent<Button>().interactable = Model.Active(roster[i].Id) == null;
            if (researchingSkills)
                ShowSkillApplication(form, player);
            else
                ShowMapApplication(form, player);
        }

        private void ShowMapApplication(Form form, Member player)
        {
            mapId = mapIds[cardIndex];
            level = skillFamily + 2;
            Grid(form[1], mapIds.Length, (card, i) =>
            {
                int id = mapIds[i];
                Wire(card, "FPS Application Map " + id, () => SelectApplicationMap(i));
                SelectableIcon(card, planImages[id], Research.MapName(id), i == cardIndex);
            });
            Grid(form[2], 4, (card, i) =>
            {
                Wire(card, "FPS Application Tier " + (i + 2), () => SelectApplicationTarget(i));
                SelectableIcon(card, planImages[mapId], Research.MapName(mapId), level == i + 2, i + 2);
            });
            int have = Model.Count(player.Id, mapId, level - 1);
            Grid(form[3], 1, (card, _) =>
                Ingredient(card, planImages[mapId], Research.MapName(mapId), have, Research.MaterialCost, level - 1));
            form.SetRows(Rows(form[1], mapIds.Length), Rows(form[2], 4), Rows(form[3], 1),
                have >= Research.MaterialCost ? 165 : 0);
            string price = $"{Research.MapName(mapId)} · {Tier(level - 1)} × {Research.MaterialCost} → {Tier(level)}";
            Summarize(form, player, Model.StartBlocker(player.Id, mapId, level), price, Research.ResearchDays, 4);
        }

        private void ShowSkillApplication(Form form, Member player)
        {
            Grid(form[1], options.Length, (card, i) =>
            {
                var option = options[i];
                Wire(card, "FPS Skill Material " + i, () => SelectApplicationMap(i));
                SelectableIcon(card, planImages[option.mapId], Research.MapName(option.mapId), i == cardIndex, option.level);
            });
            int height = Rows(form[1], options.Length, Localize("暂无地图理解", "No map knowledge available"));
            if (options.Length == 0)
            {
                form.SetRows(height, 0, 0, 0, 0);
                SetValue(form.Note, Localize("需要选手拥有地图理解", "This player needs map knowledge"));
                form.Confirm.interactable = false;
                return;
            }

            mapId = options[cardIndex].mapId;
            level = options[cardIndex].level;
            bool hasTechniques = true;
            Grid(form[3], 2, (card, i) =>
            {
                int id = i == 0 ? Research.M4Knowledge : Research.PeekKnowledge;
                hasTechniques &= Ingredient(card, TechniqueIcon(id), Research.TechniqueName(id),
                    Model.TechniqueCount(player.Id, id), i == 0 ? level : Research.PeekCost(level));
            });
            Grid(form[2], Research.SkillFamilies, (card, i) =>
            {
                int skill = Research.SkillId(i, level);
                Wire(card, "FPS Application Skill " + i, () => SelectApplicationTarget(i));
                SelectableIcon(card, SkillIcon(skill), ShortName(Research.SkillName(skill)), i == skillFamily);
                card.Find("Conflict")?.gameObject.SetActive(!hasTechniques);
                CopyText(card, "Icon/LV", Tier(level));
            });
            Grid(form[4], staff.Length, (card, i) =>
            {
                Wire(card, "FPS Application Coach " + i, () => SelectApplicationCoach(i));
                Icon(card.Find("Head"), LegacyRosterPortraits.ResolveStaff(staff[i].Portrait));
                CopyText(card, "Head/Name", staff[i].Name);
                card.Find("Select").gameObject.SetActive(i == coachIndex);
                card.Find("busy").gameObject.SetActive(false);
            });
            int skillId = Research.SkillId(skillFamily, level);
            int trainer = staff.ElementAtOrDefault(coachIndex)?.Id ?? 0;
            form.SetRows(height, Rows(form[2], Research.SkillFamilies), Rows(form[3], 2),
                hasTechniques ? Rows(form[4], staff.Length, Localize("暂无在任教练", "No coaches available")) : 0,
                hasTechniques && trainer != 0 ? 165 : 0);
            string plan = $"{Research.MapName(mapId)} · {Tier(level)} · {Research.SkillName(skillId)} · " +
                (staff.ElementAtOrDefault(coachIndex)?.Name ?? "—");
            Summarize(form, player, Model.SkillStartBlocker(player.Id, mapId, skillId, trainer, day), plan,
                Model.SkillDays(player.Id, level, trainer, day), 5);
        }

        private static string ShortName(string text) => text.Substring(text.LastIndexOf('·') + 1).Trim();

        private static bool Ingredient(RectTransform card, Sprite icon, string name, int count, int cost, int tier = 0)
        {
            SelectableIcon(card, icon, name, false, tier);
            card.Find("Conflict").gameObject.SetActive(count < cost);
            card.Find("Icon/LVBG").gameObject.SetActive(count >= cost);
            card.Find("Icon/LVBG2").gameObject.SetActive(count < cost);
            CopyText(card, "Icon/LV", $"{count}/{cost}");
            return count >= cost;
        }

        private void Summarize(Form form, Member player, string blocker, string info, int days, int section)
        {
            string end = days > 0 ? Duration(days) + " · " + FormatDate(day.AddDays(days)) : "";
            string text = $"{LegacyOpeningCommunicationView.MemberName(player)} · {info}\n{end}";
            CopyText(form[section], "Content", text);
            SetValue(form.Note, blocker.Length == 0 ? end : blocker);
            form.Confirm.interactable = blocker.Length == 0;
        }

        private void SubmitApplication()
        {
            if (!Application.View.gameObject.activeInHierarchy || !Application.Confirm.IsInteractable())
                return;
            int id = CurrentMember().Id;
            if (researchingSkills
                ? Model.TryStartSkill(id, mapId, Research.SkillId(skillFamily, level), staff[coachIndex].Id, day)
                : Model.TryStart(id, mapId, level, day))
            {
                changed();
                ShowOverview();
            }
            else
                SelectApplicant(memberIndex);
        }

#if ES2027_STANDALONE_CHECK && UNITY_STANDALONE_WIN && !UNITY_EDITOR
        internal static System.Collections.IEnumerable CheckResearchCoach(Action<string> press,
            Func<string, Button> button, Func<string, System.Collections.IEnumerator> capture, Action<bool, string> check)
        {
            const string close = "Close Staff Contract Profile", playerClose = "Close Training Sidebar";
            const string coach = "FPS Application Coach 0", player = "FPS Skill Application Player 1";
            var skill = button("FPS Application Skill 1");
            var scroll = skill.GetComponentInParent<ScrollRect>();
            var summary = scroll.content.Find("Summary/Content").GetComponent<Text>();
            string plan = summary.text;
            string coachName = button(coach).transform.Find("Head/Name").GetComponent<Text>().text;
            string nickname = button(player).transform.Find("head/nickname").GetComponent<Text>().text;
            bool SamePlan() => summary.text == plan && button("FPS Skill Application Accept").IsInteractable() &&
                button(player).transform.Find("select").gameObject.activeInHierarchy &&
                button("FPS Skill Material 0").transform.Find("Select").gameObject.activeInHierarchy &&
                skill.transform.Find("Select").gameObject.activeInHierarchy &&
                button(coach).transform.Find("Select").gameObject.activeInHierarchy;

            check(button(close) != null && button(playerClose) == null && plan.Contains(nickname) &&
                plan.Contains(coachName) && SamePlan(), "the selected coach replaces the player alongside the application");
            var pane = (RectTransform)button(close).transform.parent;
            var content = pane.GetComponentInChildren<LegacyOpeningStaffDetail>().transform
                .Find("Coach").GetComponent<ScrollRect>().content;
            check(pane.Find("Title/Text").GetComponent<Text>().text == Localize("教练", "Coach") &&
                content.Find("Original Staff Profile Header/name/name").GetComponent<Text>().text == coachName &&
                content.Find("abilitiesandstates/Title").GetComponent<Text>().text == Localize("训练能力", "Training ability") &&
                button("Edit Profile Staff").IsInteractable(), "localized coach identity, training abilities and profile actions");
            var corners = new Vector3[4];
            ((RectTransform)scroll.transform).GetWorldCorners(corners);
            float formRight = corners[2].x;
            pane.GetWorldCorners(corners);
            check(formRight < corners[0].x, "coach sidebar must leave the application unobstructed");
            press("Open Staff Renewal Offer");
            yield return null;
            press("Close Staff Contract");
            yield return null;
            check(button(close) != null && SamePlan() && scroll.verticalNormalizedPosition < .01f,
                "return from contract to the coach and unchanged research summary");
            press(close);
            var closed = capture("CoachClosed");
            while (closed.MoveNext()) yield return closed.Current;
            check(button(close) == null && button(playerClose) == null && SamePlan() && scroll.verticalNormalizedPosition < .01f,
                "closing only the coach must retain the selected skill, materials, instructor and scroll position");
            press(coach);
            yield return null;
            scroll.verticalNormalizedPosition = 1;
            yield return null;
            press(player);
            var restored = capture("CoachReturn");
            while (restored.MoveNext()) yield return restored.Current;
            check(button(close) == null && button(playerClose) != null && SamePlan() &&
                button(playerClose).transform.parent.Find("Title/Training Member Name").GetComponent<Text>().text == nickname,
                "returning to the same player must hide the coach without resetting the chosen skill");
            scroll.verticalNormalizedPosition = 0;
            yield return null;
            press(coach);
            yield return null;
            check(button(close) != null && SamePlan(), "start the same research while inspecting the assigned coach");
        }
#endif
    }
}
