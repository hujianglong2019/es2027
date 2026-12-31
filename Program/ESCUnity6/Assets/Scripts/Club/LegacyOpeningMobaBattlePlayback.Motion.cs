using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using static ESportsClub.Club.LegacyTitleGameSettings;
using Impact = ESportsClub.Simulation.LegacyMobaLiveFrame.BattleResult.Impact;
using Strike = ESportsClub.Simulation.LegacyMobaLiveFrame.BattleResult.Strike;

namespace ESportsClub.Club
{
    internal sealed partial class LegacyOpeningMobaBattlePlayback
    {
        // Sample the original UIMobaSimBattleItem clips on the existing playback clock.
        // An independent Animator would keep moving while the user inspects a strike.
        private sealed class Motion
        {
            internal const float ContactAt = .42f;
            private const string Folder = "UI/Club/moba_battle_motion/";
            private readonly AnimationClip attackHome = Clip("attack_home"), attackAway = Clip("attack_away"),
                hitHome = Clip("hit_home"), hitAway = Clip("hit_away"), impact = Clip("impact"), shine = Clip("hp_shine");
            private readonly Sprite normal, suppressed, counter;
            private Image mark, flash;
            private Row attacker, target;
            private AnimationClip attack, hit;
            internal bool Connected { get; private set; }

            internal Motion(Sprite[] sprites)
            {
                normal = sprites.First(s => s.name == "icon_attack_ordinary");
                suppressed = sprites.First(s => s.name == "icon_attack_be suppressed");
                counter = sprites.First(s => s.name == "icon_attack_to suppress");
            }

            private static AnimationClip Clip(string name) => Resources.Load<AnimationClip>(Folder + name);

            private static Image Overlay(string name, Transform parent, Image previous)
            {
                var image = previous != null ? previous :
                    new GameObject(name, typeof(RectTransform), typeof(Image)).GetComponent<Image>();
                image.gameObject.layer = parent.gameObject.layer;
                image.raycastTarget = false;
                image.transform.SetParent(parent, false);
                image.transform.SetAsLastSibling();
                image.gameObject.SetActive(false);
                return image;
            }

            internal void Begin(Row[] rows, Strike strike)
            {
                Reset();
                attacker = rows[strike.Attacker];
                target = rows[strike.Target];
                attack = strike.Attacker < 5 ? attackHome : attackAway;
                hit = strike.Target < 5 ? hitHome : hitAway;
                mark = Overlay("Strike Impact", target.Champion, mark);
                mark.rectTransform.sizeDelta = new Vector2(100, 100);
                mark.sprite = strike.Contact switch
                {
                    Impact.AttackerCountered => suppressed,
                    Impact.DefenderCountered => counter,
                    _ => normal
                };
                flash = Overlay("Strike HP Shine", target.Health.parent, flash);
                flash.rectTransform.anchorMin = Vector2.zero;
                flash.rectTransform.anchorMax = Vector2.one;
                flash.rectTransform.offsetMin = new Vector2(2, 1);
                flash.rectTransform.offsetMax = new Vector2(-2, -1);
                Connected = false;
            }

            internal bool Sample(float elapsed)
            {
                if (attacker == null) return false;
                if (elapsed < ContactAt)
                {
                    attack.SampleAnimation(attacker.Champion.gameObject, Mathf.Min(attack.length, elapsed));
                    return false;
                }
                bool justHit = !Connected;
                Connected = true;
                attacker.Rest();
                float after = elapsed - ContactAt;
                if (after < hit.length)
                    hit.SampleAnimation(target.Champion.gameObject, after);
                else target.Rest();
                if (after < impact.length)
                {
                    mark.gameObject.SetActive(true);
                    impact.SampleAnimation(mark.gameObject, after);
                    // The original effects container sits beside the moving portrait.
                    mark.rectTransform.anchoredPosition += target.Origin - target.Champion.anchoredPosition;
                }
                else mark.gameObject.SetActive(false);
                if (after < shine.length)
                {
                    flash.gameObject.SetActive(true);
                    shine.SampleAnimation(flash.gameObject, after);
                }
                else flash.gameObject.SetActive(false);
                if (after >= impact.length && after >= hit.length && after >= shine.length) Reset();
                return justHit;
            }

            internal void Reset()
            {
                if (attacker == null) return;
                attacker.Rest();
                target.Rest();
                mark.gameObject.SetActive(false);
                flash.gameObject.SetActive(false);
                attacker = target = null;
            }
        }

        private Motion motion;

        private Image retreatBanner;
        private Vector2 retreatTarget;
        private float retreatDelay;

        // UIMobaSimBattleOptionViewer.EndBattle holds at the centre for one second,
        // then moves to the withdrawing side's order and leaves just the text there.
        private void ShowFightingRetreat(bool animate)
        {
            if (frame.Battle.Withdrawal < 0 || frame.Battle.Hits.Count == 0)
                return;
            var bar = (RectTransform)orders.transform;
            if (retreatBanner == null)
            {
                bool home = frame.Battle.Withdrawal == 0;
                var slot = (RectTransform)bar.Find(home ? "Self" : "Op");
                retreatTarget = bar.anchoredPosition + slot.anchoredPosition;
                var source = Resources.Load<RectTransform>("UI/Club/moba_battle_retreat");
                retreatBanner = Instantiate(source.Find("Image").GetComponent<Image>(), transform, false);
                retreatBanner.name = "Retreat Banner";
                retreatBanner.raycastTarget = false;
                retreatBanner.transform.SetSiblingIndex(detail.GetSiblingIndex());
                var label = Instantiate(title, retreatBanner.transform, false);
                label.name = "Text";
                label.raycastTarget = false;
                label.rectTransform.anchoredPosition = Vector2.zero;
                label.rectTransform.sizeDelta = slot.sizeDelta;
                label.fontSize = label.resizeTextMaxSize = 36;
                label.color = source.Find("Text").GetComponent<Text>().color;
                label.text = home ? Localize("我方撤退成功", "Our team withdrew") : Localize("对方撤退成功", "Opponent withdrew");
            }
            retreatDelay = 1;
            retreatBanner.rectTransform.anchoredPosition = animate ? bar.anchoredPosition + Vector2.down * 345 : retreatTarget;
            retreatBanner.enabled = animate;
            retreatBanner.gameObject.SetActive(true);
        }

        private void MoveRetreatBanner()
        {
            if (retreatBanner == null || !retreatBanner.enabled)
                return;
            retreatDelay -= Time.unscaledDeltaTime;
            if (retreatDelay > 0)
                return;
            var rect = retreatBanner.rectTransform;
            rect.anchoredPosition = Vector2.MoveTowards(rect.anchoredPosition, retreatTarget, 1000 * Time.unscaledDeltaTime);
            if ((rect.anchoredPosition - retreatTarget).sqrMagnitude < 9)
            {
                rect.anchoredPosition = retreatTarget;
                retreatBanner.enabled = false;
            }
        }

        private void DisplayHealth(Strike strike, bool after)
        {
            visiblePlayers = after ? strike.Players : current == 1 ? frame.Battle.Opening :
                frame.Battle.Hits[current - 2].Players;
            var target = visiblePlayers[strike.Target];
            caption.text = (after ? Describe(strike, names) : Pair(strike, names)) + "\n" +
                Localize("目标剩余生命值 ", "Target HP ") +
                $"{Mathf.Max(0, Mathf.CeilToInt(target.Health))}/{Mathf.CeilToInt(target.Max)}";
            for (int i = 0; i < rows.Length; i++)
            {
                if (rows[i] == null) continue;
                var (health, max, level) = visiblePlayers[i];
                rows[i].Show(names[i], level, health / max, i == strike.Attacker, i == strike.Target, false);
            }
        }
    }
}
