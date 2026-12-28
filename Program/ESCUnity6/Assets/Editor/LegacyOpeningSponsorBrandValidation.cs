using System;
using System.Collections;
using System.Linq;
using System.Reflection;
using ESportsClub.Club;
using UnityEngine;

namespace ESportsClub.Editor
{
    public static class LegacyOpeningSponsorBrandValidation
    {
        public static void Run()
        {
            const string language = "ESC2027.Language";
            bool existed = PlayerPrefs.HasKey(language);
            int prior = PlayerPrefs.GetInt(language, 0);
            try
            {
                foreach (int value in new[] { 0, 1, 0 })
                {
                    PlayerPrefs.SetInt(language, value);
                    LegacyOpeningRegularSeasonValidation.ValidateSponsorBrands(value == 1);
                }
                Debug.Log("Original sponsor brands passed: 28 names, cup and league offers, logos and mail in both languages.");
            }
            finally
            {
                if (existed) PlayerPrefs.SetInt(language, prior);
                else PlayerPrefs.DeleteKey(language);
            }
        }
    }

    internal static partial class LegacyOpeningRegularSeasonValidation
    {
        internal static void ValidateSponsorBrands(bool english)
        {
            const BindingFlags hidden = BindingFlags.Static | BindingFlags.NonPublic;
            var assembly = typeof(LegacyOpeningLeague).Assembly;
            var league = assembly.GetType("ESportsClub.Club.LegacyOpeningLeagueSponsors", true);
            var cups = assembly.GetType("ESportsClub.Club.LegacyOpeningCupSponsors", true);
            var label = league.GetMethod("SponsorLabel", hidden);
            var mail = typeof(LegacyOpeningMailbox).GetMethod("SponsorName", hidden);
            var logo = typeof(LegacyOpeningMailbox).GetMethod("SponsorLogo", hidden);
            // Release Build 3483620 strings.lua and english.po, in key order (1..27 and 101).
            var expected = (english
                ? "basketball fire|bee club|black fighter|fei qiu|FC|flame|hua xun|JIATONG|MENGXIANG|N-FOOD|Online 8|R-TEAM|hua cheng|Vera|wei du|xiao fei niao|YUNTI|hai yue|hao chuang|hu xiu|hui pai|mu you|to LLUSETER|ABSTURT|tai yan sheng|da ping guo|shi gu|xin gui"
                : "basketball fire|bee club|black fighter|飞球科技|FC|flame|华讯网络|JIATONG|MENGXIANG|N-FOOD|Online 8|R-TEAM|华诚网络|Vera|维度网络|小飞鸟科技|YUNTI|海越|浩创|湖秀科技|辉派|木优科技|to LLUSETER|ABSTURT|太阳神集团|大苹果王国|市谷集团|新贵电子").Split('|');
            string Brand(int id) => expected[id == 101 ? 27 : id - 1];
            foreach (int id in Enumerable.Range(1, 27).Append(101))
            {
                string key = "sponsorname" + id;
                var sprite = (Sprite)logo.Invoke(null, new object[] { key });
                Require((string)label.Invoke(null, new object[] { id }) == Brand(id) &&
                    (string)mail.Invoke(null, new object[] { id }) == Brand(id) &&
                    sprite != null && sprite.name == key, $"Mismatch in brand {id}, its logo or its mail label.");
            }

            IDictionary All(Type type, string field, string entries)
            {
                object lazy = type.GetField(field, hidden).GetValue(null);
                return (IDictionary)ReadRegionalCup(ReadRegionalCup(lazy, "Value"), entries);
            }
            void Check(object offer, int brandId)
            {
                Require((string)ReadRegionalCup(offer, "Icon") == "sponsorname" + brandId &&
                    (string)ReadRegionalCup(offer, "DisplayName") == Brand(brandId),
                    $"Brand {brandId} must be paired with its own localized offer and logo.");
            }
            var catalog = All(cups, "Rules", "Offers");
            int different = 0;
            foreach (object offer in catalog.Values)
            {
                int brandId = (int)ReadRegionalCup(offer, "BrandId");
                Check(offer, brandId);
                if (brandId != (int)ReadRegionalCup(offer, "SponsorId"))
                    different++;
            }
            Require(catalog.Count == 105 && different == 40 &&
                (int)ReadRegionalCup(catalog[22], "BrandId") == 8 && (int)ReadRegionalCup(catalog[22], "SponsorId") == 1,
                "Use the displayed brand for cup mail and offers without changing sponsor or contract identity.");
            var contracts = All(league, "Original", "Contracts");
            Require(contracts.Count > 0, "Expected original league sponsor contracts.");
            foreach (object offer in contracts.Values)
                Check(offer, (int)ReadRegionalCup(offer, "SponsorId"));
        }
    }
}
