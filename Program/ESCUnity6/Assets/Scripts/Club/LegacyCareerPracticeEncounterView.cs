using System;
using System.Collections.Generic;
using System.Linq;
using ESportsClub.Simulation;
using UnityEngine;
using UnityEngine.UI;

namespace ESportsClub.Club
{
    internal sealed class LegacyCareerPracticeEncounterView : IDisposable
    {
        private static readonly string[] Positions = { "上单", "打野", "中单", "ADC", "辅助" };
        private readonly GameObject root;
        private readonly (RectTransform Rect, Vector2 Start, Vector2 End, float Delay)[] slide;
        private readonly RectTransform warning;
        private readonly CanvasGroup buttonGroup;
        private float elapsed;

        internal LegacyCareerPracticeEncounterView(Transform parent, LegacyPlayerCareer career,
            LegacyCareerChessEventInput encounter, LegacyMobaLiveFrame frame, Action start, Action retreat)
        {
            root = UnityEngine.Object.Instantiate(Resources.Load<GameObject>("PlayerCareer/Practice/match_encounter"),
                parent, false);
            root.name = "Original Player Career Encounter";
            root.transform.SetAsLastSibling();
            var title = root.transform.Find("BgTitle/Title").GetComponent<Text>();
            string lane = encounter.Lane switch
            {
                LegacyCareerChessLane.Top => "上路",
                LegacyCareerChessLane.Bottom => "下路",
                _ => "中路"
            };
            string kind = encounter.Kind switch
            {
                LegacyCareerChessEventKind.Gank => "突袭",
                LegacyCareerChessEventKind.Teamfight => "团战",
                _ => "攻击"
            };
            bool blueAttacks = encounter.AttackingSide == 0;
            title.text = blueAttacks ? $"我方在{lane}向对方发起{kind}" : $"对方在{lane}向我方发起{kind}";
            var heroes = LegacyPlayerCareer.Training.heroes.ToDictionary(hero => hero.id);
            ShowTeam(root.transform.Find("Blue"), encounter.Blue, 0);
            ShowTeam(root.transform.Find("Red"), encounter.Red, 1);
            var buttons = root.transform.Find("Buttons");
            bool canWithdraw = blueAttacks && encounter.Kind != LegacyCareerChessEventKind.Teamfight;
            var confirm = buttons.Find("BtnConfirm").GetComponent<Button>();
            confirm.gameObject.SetActive(!canWithdraw);
            confirm.onClick.AddListener(start.Invoke);
            var attack = buttons.Find("BtnAttack").GetComponent<Button>();
            attack.gameObject.SetActive(canWithdraw);
            attack.GetComponentInChildren<Text>(true).text = encounter.Blue.Any(actor => actor.IsManual) ?
                "攻击" : "攻击并查看结果";
            attack.onClick.AddListener(start.Invoke);
            var back = buttons.Find("BtnBack").GetComponent<Button>();
            back.gameObject.SetActive(canWithdraw && retreat != null);
            if (retreat != null)
                back.onClick.AddListener(retreat.Invoke);
            warning = (RectTransform)root.transform.Find("Bg/BgWarning");
            buttonGroup = buttons.GetComponent<CanvasGroup>();
            slide = new[]
            {
                Slide("Bg/LineLongTop", 0, .2f),
                Slide("Bg/LineLongBot", 0, .2f),
                Slide("BgTitle", 0, .4f),
                Slide("Blue", -508.51f, .5f),
                Slide("Red", 508.51f, .5f)
            };
            Advance(0f);

            (RectTransform, Vector2, Vector2, float) Slide(string path, float endX, float delay)
            {
                var node = (RectTransform)root.transform.Find(path);
                return (node, node.anchoredPosition, new Vector2(endX, node.anchoredPosition.y), delay);
            }

            void ShowTeam(Transform team, IReadOnlyList<LegacyCareerChessParticipant> members, int side)
            {
                var template = (RectTransform)team.Find("Item");
                bool useLayout = team.TryGetComponent<LayoutGroup>(out _);
                for (int index = 0; index < members.Count; index++)
                {
                    var actor = members[index];
                    var state = frame.Players[side * 5 + actor.Position];
                    var card = UnityEngine.Object.Instantiate(template, team, false);
                    card.name = $"Participant {side + 1}-{actor.Position + 1}";
                    if (!useLayout)
                        card.anchoredPosition -= Vector2.up * index * (template.rect.height + 7f);
                    var player = career.PracticeMember(actor.MemberId);
                    var name = card.Find("txt_name").GetComponent<Text>();
                    name.text = actor.MemberId == 0 ? career.PlayerNickname : player.nickname;
                    name.alignment = TextAnchor.MiddleCenter;
                    name.resizeTextForBestFit = true;
                    name.gameObject.SetActive(true);
                    card.Find("Hero/Icon").GetComponent<Image>().sprite = Resources.Load<Sprite>(heroes[actor.HeroId].portrait);
                    card.Find("Hero/Level").GetComponent<Text>().text = $"LV{state.Level}";
                    card.Find("PositionBg/position").GetComponent<Text>().text = Positions[actor.Position];
                    card.Find("hp/img_hp").localScale = new Vector3(Mathf.Clamp01(state.Health), 1f, 1f);
                    card.Find("hpText").GetComponent<Text>().text = Mathf.CeilToInt(actor.Health).ToString();
                    card.Find("Statuts").gameObject.SetActive(false);
                    card.gameObject.SetActive(true);
                }
            }
        }

        internal void Advance(float delta)
        {
            if (elapsed >= .8f)
                return;
            elapsed += delta;
            foreach (var move in slide)
                move.Rect.anchoredPosition = Vector2.Lerp(move.Start, move.End, (elapsed - move.Delay) / .3f);
            float scale = Mathf.Clamp01(elapsed / .3f);
            warning.localScale = new Vector3(scale, scale, 1f);
            buttonGroup.interactable = elapsed >= .8f;
            buttonGroup.alpha = Mathf.Clamp01((elapsed - .5f) / .3f);
        }

        public void Dispose()
        {
            root.SetActive(false);
            UnityEngine.Object.Destroy(root);
        }
    }
}
