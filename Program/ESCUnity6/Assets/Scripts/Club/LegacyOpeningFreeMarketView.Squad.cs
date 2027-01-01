using System;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using Candidate = ESportsClub.Club.LegacyOpeningRecruitment.Candidate;
using Offer = ESportsClub.Club.LegacyOpeningRecruitment.Offer;
using Object = UnityEngine.Object;
using static ESportsClub.Club.LegacyTitleGameSettings;

namespace ESportsClub.Club
{
    internal sealed partial class LegacyOpeningFreeMarketView
    {
        // "Squad & contract" keeps the offer, placement and current team visible together.
        // Use the same player card, contract menu and term values as the full negotiation.
        private readonly Dropdown[] squadClauses = new Dropdown[5];
        private readonly Transform squadPortrait;
        private (Candidate Player, DateTime Day, LegacyCurrency Currency, LegacyDateOrder Order,
            bool English, long Salary, float Multiplier) menuContext;

        private static RectTransform Part(Transform source, Transform parent, string name,
            float left, float bottom, float right, float top)
        {
            var rect = (RectTransform)Object.Instantiate(source, parent, false);
            rect.name = name;
            rect.anchorMin = new Vector2(left, bottom);
            rect.anchorMax = new Vector2(right, top);
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            rect.gameObject.SetActive(true);
            foreach (var graphic in rect.GetComponentsInChildren<Graphic>(true))
                graphic.raycastTarget = false;
            return rect;
        }

        private Transform ContractHeader()
        {
            var player = Resources.Load<GameObject>("UI/Club/player_contract").transform.Find("Player");
            Part(player.Find("bg"), contract, "Squad Contract Header", -.012f, .846f, 1.012f, 1);
            var head = Part(player.Find("head"), contract, "Contract Candidate Portrait", .012f, .855f, .133f, .991f);
            head.Find("name").gameObject.SetActive(false);
            return head;
        }

        private void SquadMember(Button button, LegacyStarterRoster.Starter player, int index)
        {
            var source = Resources.Load<GameObject>("UI/Club/moba_tactics").transform.Find("Player/Item/person");
            var caption = button.GetComponentInChildren<Text>(true);
            caption.alignment = TextAnchor.MiddleLeft;
            caption.rectTransform.offsetMin = new Vector2(76, 0);
            caption.rectTransform.offsetMax = new Vector2(-6, 0);
            // The face layers have fixed pixel dimensions. Scale the stack as a unit.
            var template = (RectTransform)source.Find("Head");
            var portrait = Part(template, button.transform, "Player Portrait", 0, .5f, 0, .5f);
            portrait.anchoredPosition = new Vector2(22, 0);
            portrait.sizeDelta = template.sizeDelta;
            portrait.localScale = Vector3.one * .5f;
            LegacyOpeningContractPortrait.Show(portrait, player.PlayerIdentity);
            var flag = Part(source.Find("Nation"), button.transform, "Player Nation", 0, .32f, 0, .68f);
            flag.offsetMin = new Vector2(45, 0);
            flag.offsetMax = new Vector2(70, 0);
            LegacyRosterPortraits.ShowNationFlag(flag.GetComponent<Image>(), player.PlayerIdentity.Nation);
            button.image.color = index % 2 == 0 ? new Color32(98, 157, 171, 64) : new Color32(73, 102, 127, 64);
        }

        private Dropdown SquadClause(int index, float bottom, float top)
        {
            var menu = LegacyOpeningCareerMenu.Instantiate("UI/Club/player_contract_role", contract,
                "Squad Clause " + index, font).GetComponent<Dropdown>();
            var rect = (RectTransform)menu.transform;
            rect.anchorMin = new Vector2(.456f, bottom);
            rect.anchorMax = new Vector2(.924f, top);
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            menu.captionText.name = "Contract Value " + index;
            foreach (var text in new[] { menu.captionText, menu.itemText })
            {
                text.supportRichText = false;
                text.resizeTextMaxSize = 18;
                text.resizeTextMinSize = 12;
                text.resizeTextForBestFit = true;
                text.verticalOverflow = VerticalWrapMode.Truncate;
            }
            menu.ClearOptions();
            menu.onValueChanged.AddListener(value =>
            {
                if (menu.IsInteractable() && value != options[index])
                    Change(index, value - options[index]);
            });
            return menu;
        }

        private static string SquadClauseText(int index, Offer offer) => index switch
        {
            0 => Dollars(offer.Terms.MonthlySalary),
            1 => FormatContractSeasons(offer.Terms.Seasons) +
                Localize($" · {FormatDate(offer.Terms.EndDate)} 到期", $" · Ends {FormatDate(offer.Terms.EndDate)}"),
            2 => Dollars(offer.Terms.Penalty),
            3 => Dollars(offer.SigningFee),
            4 => Dollars(offer.Terms.MatchBonus),
            _ => throw new ArgumentOutOfRangeException(nameof(index))
        };

        private void RefreshSquadClauses(Offer offer, bool usable)
        {
            // Settings can change while the same candidate and day remain selected.
            var context = (selected, date, Currency, DateOrder, English, offer.BaseSalary, league.Publicity.PlayerSalary(date));
            bool refill = menuContext != context;
            menuContext = context;
            for (int i = 0; i < squadClauses.Length; i++)
            {
                var menu = squadClauses[i];
                if (refill)
                {
                    var entries = LegacyOpeningPlayerContractSheet.ClauseOffers(league, i + 1, Choice(),
                        choice => league.Recruitment.Quote(selected, date, choice));
                    menu.ClearOptions();
                    menu.AddOptions(entries.Select(entry => SquadClauseText(i, entry)).ToList());
                }
                menu.SetValueWithoutNotify(options[i]);
                menu.RefreshShownValue();
                menu.interactable = usable;
            }
        }

        private bool RatingKnown(Candidate player) =>
            league.Scouting.ProspectReport(player, date).Knowledge > 0;
    }
}
