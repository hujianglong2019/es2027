using System;
using System.Collections.Generic;
using System.Linq;
using static ESportsClub.Club.LegacyTitleGameSettings;
using UnityEngine;
using UnityEngine.UI;
using static ESportsClub.Club.LegacyOpeningScheduleView;
using static ESportsClub.Club.LegacyOpeningSocialPanel;
using Member = ESportsClub.Club.LegacyOpeningLeague.LeagueMember;
using static ESportsClub.Club.LegacyOpeningCommunicationView;

namespace ESportsClub.Club
{
    internal sealed class LegacyOpeningTrainingTargets
    {
        private LegacyOpeningLeague league;
        private Member trainee;
        private readonly Func<int, string> targetName;
        private readonly bool single;
        private readonly string prefix;
        private Action<List<int>> accept;
        private Action cancel;
        private readonly Action refreshLabels;
        private RectTransform heroPanel, heroContent;
        private LegacyOpeningMobaPickSelector details;
        private Text heroHeading;
        private Button confirmHeroes, cancelHeroes;
        private readonly List<RectTransform> heroChoices = new();
        private readonly List<int> pendingTargets = new();
        private readonly Toggle[] levels = new Toggle[7], roles = new Toggle[7];
        private int levelFilter, roleFilter, replaceSlot;

        internal LegacyOpeningTrainingTargets(RectTransform root, Font font, Func<int, string> targetName, bool single)
        {
            this.single = single;
            this.targetName = targetName;
            prefix = single ? "Research" : "Communication";
            heroPanel = LoadPanel("communication_heroes", root, "UICommunicationTrainHeroSelect", font);
            heroHeading = Copy(heroPanel, "MemberText");
            heroHeading.name = $"{prefix} Hero Selection Heading";
            Place(heroHeading.transform, 243, 73, 1100, 45);
            heroHeading.alignment = TextAnchor.MiddleLeft;
            heroPanel.Find("CharacterDetail").gameObject.SetActive(false);
            heroContent = heroPanel.Find("Heros/Scroll View").GetComponent<ScrollRect>().content;
            heroContent.Find("BigItem").gameObject.SetActive(false);
            cancelHeroes = Wire(heroPanel.Find("btnClose"), $"Cancel {prefix} Heroes", () => EndHeroSelection(false));
            confirmHeroes = Wire(heroPanel.Find("btnOK"), $"Close {prefix} Heroes", () => EndHeroSelection(true));
            for (int i = 0; i <= 6; i++)
            {
                int index = i;
                levels[i] = BindChoice(heroPanel.Find("ToggleLevel").GetChild(i), $"{prefix} Level {i}",
                    () => { levelFilter = index; FilterHeroes(); });
                roles[i] = BindChoice(heroPanel.Find("TouggleType").GetChild(i), $"{prefix} Role {i}",
                    () => { roleFilter = index; FilterHeroes(); });
            }
            details = UnityEngine.Object.Instantiate(Resources.Load<LegacyOpeningMobaPickSelector>("UI/Club/moba_pick_preferences"),
                heroPanel, false);
            details.PrepareTrainingDetails((RectTransform)heroPanel.Find("HeroMember"));
            heroPanel.gameObject.SetActive(false);
            refreshLabels = BindCaptions(heroPanel.gameObject);
        }

        internal void Hide() => heroPanel.gameObject.SetActive(false);
        private static Text Caption(Selectable button) => button.GetComponentInChildren<Text>(true);
        internal Sprite Icon(LegacyOpeningLeague state, int target) => target < 0
            ? details.RolePortrait(LegacyOpeningCommunication.TrainingRole(-target))
            : LegacyRosterPortraits.ResolveHero(state.DevelopmentRules.GetChampion(target).Image);

        private int HeroTarget(int slot) => slot < 6 ? -slot - 1 : league.DevelopmentRules.Champions[slot - 6].Id;

        internal void Open(LegacyOpeningLeague state, Member member, IEnumerable<int> previous, int slot, int initial,
            Action<List<int>> apply, Action onCancel = null)
        {
            league = state;
            trainee = member;
            accept = apply;
            cancel = onCancel;
            pendingTargets.Clear();
            if (previous != null)
                pendingTargets.AddRange(previous);
            refreshLabels();
            heroPanel.SetAsLastSibling();
            replaceSlot = slot < pendingTargets.Count ? slot : -1;
            levelFilter = roleFilter = 0;
            var portrait = heroPanel.Find("Member");
            LegacyOpeningTeamBuildingView.ShowPortrait(portrait, member);
            Copy(portrait, "id").text = MemberName(member);
            Caption(confirmHeroes).text = Localize("确定", "Confirm");
            Caption(cancelHeroes).text = Localize("取消", "Cancel");
            for (int i = 0; i <= 6; i++)
            {
                var label = Caption(levels[i]);
                label.text = i == 0 ? Localize("全部等级", "All levels") : details.MasteryName(6 - i);
                if (i > 0)
                    label.transform.parent.GetComponent<Image>().color = LegacyOpeningMobaPickSelector.MasteryColor(6 - i);
                Caption(roles[i]).text = i == 0 ? Localize("全部定位", "All roles") : Role(i);
            }
            int count = league.DevelopmentRules.Champions.Count + 6;
            while (heroChoices.Count < count)
            {
                int index = heroChoices.Count;
                var card = Clone(heroContent.Find("BigItem/Item"), heroContent, $"{prefix} Hero {index}");
                heroChoices.Add(card);
                Wire(card, card.name, () => ToggleHero(index));
            }
            heroPanel.gameObject.SetActive(true);
            if (!single) LegacyOpeningModalBackdrop.Show(heroPanel, .82f);
            FilterHeroes();
            details.ShowTrainingDetail(league, member, replaceSlot < 0 ? initial : pendingTargets[replaceSlot]);
        }

        private void EndHeroSelection(bool apply)
        {
            if (apply && single && pendingTargets.Count != 1)
                return;
            Hide();
            if (apply)
                accept(new List<int>(pendingTargets));
            else
                cancel?.Invoke();
        }

        private void ToggleHero(int slot)
        {
            int target = HeroTarget(slot);
            if (!pendingTargets.Remove(target))
            {
                if (single && pendingTargets.Count == 1)
                    pendingTargets[0] = target;
                else if (replaceSlot >= 0 && replaceSlot < pendingTargets.Count)
                    pendingTargets[replaceSlot] = target;
                else if (pendingTargets.Count < 3)
                    pendingTargets.Add(target);
            }
            replaceSlot = -1;
            details.ShowTrainingDetail(league, trainee, target);
            RefreshHeroSelection();
        }

        private void FilterHeroes()
        {
            ResetScroll(heroPanel.Find("Heros/Scroll View"));
            for (int i = 0; i < levels.Length; i++)
            {
                levels[i].SetIsOnWithoutNotify(i == levelFilter);
                roles[i].SetIsOnWithoutNotify(i == roleFilter);
            }
            var member = trainee;
            var pool = league.DevelopmentRules.GetHeroPool(member.Draft.Development).ToDictionary(item => item.Hero.Id);
            int visible = 0;
            for (int i = 0; i < heroChoices.Count; i++)
            {
                var card = heroChoices[i];
                card.gameObject.SetActive(false);
                if (i >= pool.Count + 6)
                    continue;
                int target = HeroTarget(i);
                bool role = target < 0;
                if (role && roleFilter > 0 && -target != roleFilter)
                    continue;
                if (!role && ((levelFilter > 0 && pool[target].Level != 6 - levelFilter) ||
                    (roleFilter > 0 && !pool[target].Hero.Roles.Contains(LegacyOpeningCommunication.TrainingRole(roleFilter)))))
                    continue;
                card.gameObject.SetActive(true);
                card.anchoredPosition = new Vector2(93 + visible % 10 * 120, -95 - visible / 10 * 180);
                visible++;
                card.Find("HeroIcon").gameObject.SetActive(!role);
                card.Find("CharacterIcon").gameObject.SetActive(role);
                var face = card.Find(role ? "CharacterIcon" : "HeroIcon");
                face.Find("Icon").GetComponent<Image>().sprite = Icon(league, target);
                Copy(face, "Name").text = targetName(target);
                int amount = league.Communication.HeroUnderstanding(trainee.Id, target);
                if (role)
                {
                    if (face.Find("Knowledge") == null)
                    {
                        var caption = Clone(card.Find("HeroIcon/Exp"), face, "Knowledge");
                        caption.anchoredPosition = new Vector2(14, -80);
                    }
                    Copy(face, "Knowledge").text = amount.ToString();
                }
                else
                {
                    int level = pool[target].Level;
                    Copy(face, "TextLevel").text = details.MasteryName(level);
                    face.Find("Bg").GetComponent<Image>().color = LegacyOpeningMobaPickSelector.MasteryColor(level);
                    Copy(face, "Exp").text = amount.ToString();
                }
            }
            SetHeight(heroContent, (visible + 9) / 10 * 180 + 10);
            RefreshHeroSelection();
        }

        private void RefreshHeroSelection()
        {
            int count = pendingTargets.Count;
            confirmHeroes.interactable = !single || count == 1;
            string summary = single ? Localize("研发目标", "Research target") : Localize($"集训目标 {count}/3", $"Training targets {count}/3");
            heroHeading.text = $"{MemberName(trainee)} · {summary}    " +
                string.Join(Localize("、", ", "), pendingTargets.Select(targetName));
            for (int i = 0; i < heroChoices.Count; i++)
            {
                var card = heroChoices[i];
                if (!card.gameObject.activeSelf)
                    continue;
                bool selected = pendingTargets.Contains(HeroTarget(i));
                bool enabled = single || selected || count < 3 || replaceSlot >= 0;
                card.GetComponent<Button>().interactable = enabled;
                card.Find("Selected").gameObject.SetActive(selected);
                card.Find("NotAvaliable").gameObject.SetActive(!enabled);
                card.Find("HeroIcon/select").gameObject.SetActive(selected);
                card.Find("CharacterIcon/select").gameObject.SetActive(selected);
            }
        }
    }
}
