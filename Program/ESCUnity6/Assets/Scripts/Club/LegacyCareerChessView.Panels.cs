using System.Linq;
using ESportsClub.Simulation;
using UnityEngine;
using UnityEngine.UI;
using static ESportsClub.Club.LegacyTitleGameSettings;

namespace ESportsClub.Club
{
    internal sealed partial class LegacyCareerChessView
    {
        private readonly RectTransform skillPanel;
        private readonly Text skillTitle, effectTitle, effectDetail;

        private Button LoadCommand(string path, string name, Font font, UnityEngine.Events.UnityAction click)
        {
            var command = LegacyOpeningCareerMenu.Instantiate("PlayerCareer/Chess/" + path, root, name, font);
            command.SetActive(true);
            foreach (var graphic in command.GetComponentsInChildren<Graphic>(true))
                graphic.raycastTarget = false;
            var caption = command.transform.Find("Text").GetComponent<Text>();
            caption.gameObject.SetActive(true);
            caption.resizeTextForBestFit = true;
            caption.resizeTextMinSize = 12;
            caption.resizeTextMaxSize = 18;
            var button = command.GetComponent<Button>();
            button.enabled = true;
            button.targetGraphic = command.GetComponent<Image>();
            button.targetGraphic.raycastTarget = true;
            button.onClick.AddListener(click);
            return button;
        }

        private void ShowActionHint(string text, string title = null, string extra = null, string description = null)
        {
            skillPanel.gameObject.SetActive(true);
            skillTitle.text = title ?? Localize("操作说明", "Command");
            detail.text = text;
            effectTitle.text = extra ?? "";
            effectDetail.text = description ?? "";
            effectTitle.transform.parent.gameObject.SetActive(!string.IsNullOrEmpty(extra));
            effectDetail.transform.parent.gameObject.SetActive(!string.IsNullOrEmpty(description));
            // The two effect rows in the original asset have distinct pivots. Lay out
            // all live rows from the same edge, after measuring each translated body.
            float offset = 0;
            void Row(Text label, bool heading)
            {
                var row = (RectTransform)label.transform.parent;
                if (!row.gameObject.activeSelf)
                    return;
                row.anchorMin = row.anchorMax = row.pivot = Vector2.up;
                // Both optional rows were authored at z = 9720, outside the UI camera.
                row.anchoredPosition3D = new Vector3(0, -offset, 0);
                row.localScale = Vector3.one;
                float height = 49;
                if (!heading)
                {
                    height = Mathf.Ceil(label.preferredHeight);
                    label.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, height);
                    height += 20;
                }
                row.sizeDelta = new Vector2(skillPanel.rect.width, height);
                offset += height;
            }
            Row(skillTitle, true);
            Row(detail, false);
            Row(effectTitle, true);
            Row(effectDetail, false);
            skillPanel.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, offset + 5);
        }

        private readonly ParticipantCard actorCard, targetCard;
        private float targetHideAt;
        private bool checkingTarget;

        // WarChessUI.Player and DetailWindow share the same information. Only Player
        // owns a detail button. Never consume a click intended for a tile under a card.
        private sealed class ParticipantCard
        {
            private readonly RectTransform card, hp;
            private readonly Image head, champion, position, mastery;
            private readonly Graphic detailHit;
            private readonly Sprite blue, red;
            private readonly Text lane, level, hpText, hero, stars;
            private readonly Text[] ability = new Text[6], value = new Text[6];
            private readonly Text spirit, stress, spiritCurrent, spiritLimit, stressCurrent, stressLimit;
            private readonly bool floating;
            private float slide;
            private bool visible;
            internal LegacyCareerChessPiece Piece { get; private set; }

            internal ParticipantCard(LegacyCareerChessView view, Font font, bool floating)
            {
                this.floating = floating;
                string asset = floating ? "detail_window" : "player";
                card = (RectTransform)LegacyOpeningCareerMenu.Instantiate("PlayerCareer/Chess/" + asset, view.root,
                    floating ? "Original Chess Target" : "Original Chess Actor", font).transform;
                card.anchorMin = card.anchorMax = card.pivot = new Vector2(floating ? 1 : 0, 0);
                foreach (var image in card.GetComponentsInChildren<Graphic>(true))
                    image.raycastTarget = false;
                foreach (var button in card.GetComponentsInChildren<Button>(true))
                    button.enabled = false;
                foreach (var text in card.GetComponentsInChildren<Text>(true))
                {
                    text.supportRichText = false;
                    text.resizeTextForBestFit = true;
                    text.resizeTextMinSize = 12;
                    text.resizeTextMaxSize = text.fontSize;
                    text.horizontalOverflow = HorizontalWrapMode.Wrap;
                }

                Text Label(string path) => card.Find(path).GetComponent<Text>();
                head = card.Find("Head").GetComponent<Image>();
                champion = card.Find("Champion/HeroIcon/Icon").GetComponent<Image>();
                position = card.Find("Position").GetComponent<Image>();
                var atlas = Resources.LoadAll<Sprite>("PlayerCareer/CareerUI");
                blue = atlas.Single(item => item.name == "bg_6");
                red = atlas.Single(item => item.name == "bg_7");
                lane = Label("Position/Text");
                hp = (RectTransform)card.Find("Champion/HP/sVlue");
                hpText = Label("Champion/HPText");
                level = Label("Champion/LevelBg/Level");
                hero = Label("Champion/HeroIcon/name");
                stars = Label("Champion/HeroIcon/TextLevel");
                mastery = card.Find("Champion/HeroIcon/Bg").GetComponent<Image>();
                hero.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, 101);
                stars.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, 101);
                spirit = Label("spirit");
                stress = Label("stress");
                spiritCurrent = Label("spirit/spiritCurrent");
                spiritLimit = Label("spirit/spiritLimit");
                stressCurrent = Label("stress/stressCurrent");
                stressLimit = Label("stress/stressLimit");
                void Meter(Text current, Text limit, Text slash)
                {
                    // The shipped prefab placed the limit before the slash, even for 100 / 0 stress.
                    Place(current.transform, .39f, 0, .78f, 1);
                    Place(slash.transform, .78f, 0, .86f, 1);
                    Place(limit.transform, .86f, 0, 1.17f, 1);
                    slash.text = "/";
                    current.alignment = TextAnchor.MiddleRight;
                    limit.alignment = TextAnchor.MiddleLeft;
                }
                Meter(spiritCurrent, spiritLimit, Label("spirit/Text"));
                Meter(stressCurrent, stressLimit, Label("stress/Text"));
                for (int i = 0; i < ability.Length; i++)
                {
                    string name = $"Champion/Ability/spirit ({i + 1})";
                    ability[i] = Label(name);
                    value[i] = Label(name + "/value");
                    // Keep the right-aligned value outside even a full-width translated caption.
                    var caption = ability[i].rectTransform;
                    caption.anchoredPosition -= new Vector2(12, 0);
                    caption.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, 96);
                    Place(value[i].transform, 1.04f, 0, 1.62f, 1);
                    value[i].alignment = TextAnchor.MiddleLeft;
                    ability[i].resizeTextMaxSize = 18;
                }
                if (!floating)
                {
                    var button = card.Find("BtnDetail").GetComponent<Button>();
                    button.enabled = true;
                    // The transparent button covers the card. Its small child only shows hover feedback.
                    detailHit = button.GetComponent<Image>();
                    button.targetGraphic = button.transform.Find("Image").GetComponent<Image>();
                    button.onClick.AddListener(view.InspectCurrentActor);
                }
                Clear();
            }

            internal void Clear()
            {
                Piece = null;
                slide = 0;
                Hide();
                card.gameObject.SetActive(false);
            }

            internal void Hide()
            {
                visible = false;
                if (detailHit != null)
                    detailHit.raycastTarget = false;
            }

            internal void Tick(float seconds)
            {
                if (!card.gameObject.activeSelf)
                    return;
                slide = Mathf.MoveTowards(slide, visible ? 1 : 0, seconds * 2f);
                if (slide <= 0 && !visible)
                {
                    Clear();
                    return;
                }
                float gap = (1 - slide) * (1 - slide);
                card.anchoredPosition = new Vector2((floating ? 1 : -1) * (card.rect.width * gap), 0);
                // A moving transparent button must not take the pointer away from
                // the board or open a profile while the player is choosing a cell.
                if (detailHit != null)
                    detailHit.raycastTarget = visible && slide >= 1f;
            }

            internal void Show(LegacyCareerChessView view, LegacyCareerChessPiece piece)
            {
                if (piece == null || !piece.IsAlive)
                {
                    Hide();
                    return;
                }
                visible = true;
                if (Piece == piece)
                    return;
                Piece = piece;
                card.gameObject.SetActive(true);
                Tick(0);
                var member = piece.Participant;
                // A replay or ladder participant need not be in the current practice roster.
                // Resolve the portrait independently of the strict roster lookup used for game rules.
                string portrait = member.MemberId == 0 ? "PlayerCareer/Practice/player_0" : null;
                if (member.MemberId != 0 && view.career != null && !view.ladder)
                {
                    var roster = member.MemberId < 0
                        ? view.career.ActivePracticeOpponent?.opponents : LegacyPlayerCareer.Practice.squad;
                    portrait = roster?.FirstOrDefault(player => player.id == member.MemberId)?.portrait;
                }
                var image = string.IsNullOrEmpty(portrait) ? null : Resources.Load<Sprite>(portrait);
                head.sprite = image != null ? image : Resources.Load<Sprite>("PlayerCareer/Training/blackRoleHead");
                head.enabled = head.sprite != null;
                position.sprite = piece.Side == 0 ? blue : red;
                lane.text = Positions[member.Position];
                champion.sprite = view.stage.Hero(member.HeroId);
                level.text = piece.HeroLevel.ToString();
                hero.text = Roster.HeroName(piece);
                stars.text = LegacyPlayerCareerResearchView.MasteryName(member.SkillStars);
                mastery.color = LegacyOpeningMobaPickSelector.MasteryColor(Mathf.Clamp(member.SkillStars, 0, 5));
                hero.color = stars.color = Color.white;
                hp.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal,
                    311 * Mathf.Clamp01(piece.Health / piece.MaximumHealth));
                hpText.text = HealthText(piece);
                spirit.text = Localize("精神", "Spirit");
                stress.text = Localize("压力", "Stress");
                spiritCurrent.text = $"{piece.Spirit:0}";
                spiritLimit.text = $"{piece.SpiritLimit:0}";
                stressCurrent.text = $"{piece.Stress:0}";
                stressLimit.text = $"{piece.StressLimit:0}";
                for (int i = 0; i < ability.Length; i++)
                {
                    ability[i].text = AbilityLabel(i + 1);
                    ability[i].gameObject.SetActive(member.Combat != null);
                }
                if (member.Combat == null)
                    return;
                var stats = view.board.InspectCombat(piece);
                value[0].text = $"{stats.Attack:0.##}";
                value[1].text = $"{stats.Power:0.##}";
                value[2].text = $"{stats.Armor:0}";
                value[3].text = $"{stats.Resist:0}";
                value[4].text = $"{stats.PhysicalPen:0.#%}";
                value[5].text = $"{stats.MagicPen:0.#%}";
            }
        }

        private void InspectTarget(LegacyCareerChessPiece piece)
        {
            if (piece != null)
            {
                checkingTarget = true;
                targetCard.Show(this, piece);
            }
            else if (checkingTarget)
            {
                checkingTarget = false;
                targetHideAt = Time.unscaledTime + 3;
            }
        }

        private void TickCards(float seconds)
        {
            if (!checkingTarget && Time.unscaledTime >= targetHideAt)
                targetCard.Hide();
            actorCard.Tick(seconds);
            targetCard.Tick(seconds);
        }

        private void ClearCards()
        {
            checkingTarget = false;
            targetHideAt = 0;
            actorCard.Clear();
            targetCard.Clear();
            skillPanel.gameObject.SetActive(false);
        }
    }
}
