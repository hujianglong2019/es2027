using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using static ESportsClub.Club.LegacyTitleGameSettings;
using Catalog = ESportsClub.Club.LegacyOpeningFacilityCatalog;
using Project = ESportsClub.Club.LegacyOpeningConstruction.Project;

namespace ESportsClub.Club
{
    public sealed partial class LegacyOpeningMailbox
    {
        private RectTransform constructionPaper;

        private void HideConstructionLetter()
        {
            if (constructionPaper == null) return;
            constructionPaper.gameObject.SetActive(false);
            Destroy(constructionPaper.gameObject);
            constructionPaper = null;
        }

        private void ShowConstructionLetter(Project project)
        {
            var paper = constructionPaper = CreateMailPaper("Facility Completion Report");
            var scroll = CreateClubLetterScroll(paper, "facility", "Content_ClubFacilityRoomLevelUp");
            var content = scroll.content;
            var quote = project.Quote;
            var model = league.Construction;
            int home = model.GetLevel(Catalog.Home);
            string id = quote.RoomId;
            bool isBase = id == Catalog.Home;
            int level = quote.Level;
            var preview = content.Find("Info/Icon/Icon").GetComponent<Image>();
            preview.sprite = LegacyOpeningFacilityView.RoomIcon(model, id, isBase ? level : home, level);
            preview.preserveAspect = true;
            ClubLetterText(content, "Info/Desc", LegacyOpeningFacilityView.Description(model, id, isBase ? level : home));
            ClubLetterText(content, "Bg/title/Level", Catalog.DisplayName(id) + Localize($" · {level} 级", $" · Lv. {level}"));
            ClubLetterText(content, "Bg/Fee", Localize("每月维护费", "Monthly fee"));
            ClubLetterText(content, "Bg/Fee/Text", FormatMoney(LegacyOpeningFacilityMaintenance.RoomFee(id, quote.Terms.MonthlyFee)));
            ClubLetterText(content, "Bg/FuncText", isBase ? Localize("解锁设施", "Unlocks") : Localize("效果", "Effect"));
            string effect = isBase
                ? string.Join(Localize("、", ", "), model.Catalog.AvailableRooms(level)
                    .Except(model.Catalog.AvailableRooms(level - 1)).Select(Catalog.DisplayName))
                : LegacyOpeningFacilityView.RoomEffect(model, id, level);
            var description = ClubLetterText(content, "Bg/FuncText/Func", effect);
            description.horizontalOverflow = HorizontalWrapMode.Wrap;
            var channels = content.Find("MediaItems");
            var detail = (RectTransform)content.Find("detail");
            detail.gameObject.SetActive(false);
            channels.gameObject.SetActive(id == "Media");
            if (id == "Media") ShowFacilityChannels(channels, detail, paper, level);
            content.GetComponent<VerticalLayoutGroup>().enabled = true;
            content.GetComponent<ContentSizeFitter>().enabled = true;

            Button confirm = null;
            confirm = CreateFinanceMailConfirmation(paper, "Confirm Facility Completion", () =>
            {
                if (constructionPaper != paper || showingSocial?.Construction != project || !project.ConfirmReport()) return;
                RefreshConstructionReply();
                SocialNoticeChanged?.Invoke();
            });
            var manage = Instantiate(confirm, confirm.transform.parent, false);
            manage.name = "Manage Completed Facility";
            manage.onClick.RemoveAllListeners();
            manage.onClick.AddListener(() =>
            {
                if (constructionPaper == paper && showingSocial?.Construction == project) FacilityRequested?.Invoke();
            });
            manage.gameObject.SetActive(FacilityRequested != null);
            var manageRect = (RectTransform)manage.transform;
            manageRect.anchoredPosition += Vector2.left * (manageRect.rect.width + 12);
            ClubLetterText(manage.transform, manage.transform.GetChild(0).name, Localize("俱乐部建设", "Facilities"));
            var info = Instantiate(confirm.transform.GetChild(0).GetComponent<Text>(), confirm.transform.parent, false);
            info.name = "Facility Completion Details";
            info.rectTransform.anchorMin = Vector2.zero;
            info.rectTransform.anchorMax = Vector2.up;
            info.rectTransform.pivot = new Vector2(0, .5f);
            info.rectTransform.sizeDelta = new Vector2(650, 0);
            info.rectTransform.anchoredPosition = new Vector2(12, 0);
            info.alignment = TextAnchor.MiddleLeft;
            info.raycastTarget = false;
            info.color = Color.white;
            info.fontSize = 18;
            info.text = FormatDate(project.CompletionDay) + Localize("  建设费用  ", "  Construction cost  ") +
                FormatMoney(quote.Terms.Price);
            RefreshConstructionReply();
            LayoutRebuilder.ForceRebuildLayoutImmediate(content);
            scroll.verticalNormalizedPosition = 1;

            void RefreshConstructionReply()
            {
                SetFinanceMailConfirmation(confirm, project.ReportPending);
                socialGroups[showingSocial.Key].SetReadState(project.ReportRead, selected: true);
                RefreshUnreadCount();
            }
        }

        private static void ShowFacilityChannels(Transform channels, RectTransform detail, RectTransform paper, int level)
        {
            var available = LegacyOpeningPublicity.Platforms.Where(p => p.RequiredLevel == level).ToArray();
            detail.SetParent(paper, false);
            detail.SetAsLastSibling();
            foreach (var image in detail.GetComponentsInChildren<Graphic>(true)) image.raycastTarget = false;
            int index = 0;
            foreach (Transform row in channels)
            {
                row.gameObject.SetActive(index < available.Length);
                foreach (Transform card in row)
                {
                    card.gameObject.SetActive(index < available.Length);
                    if (index >= available.Length) continue;
                    var platform = available[index++];
                    card.name = "Completed Media " + platform.Id;
                    card.Find("select").gameObject.SetActive(false);
                    LegacyOpeningPublicityView.Card(card, platform);
                    var icon = card.Find("productIcon").GetComponent<Image>();
                    icon.raycastTarget = true;
                    LegacyOpeningPublicityView.Hover(card, () =>
                    {
                        LegacyOpeningPublicityView.FillDetails(detail, platform);
                        var bounds = paper.rect;
                        Vector3 position = paper.InverseTransformPoint(card.position);
                        float width = detail.rect.width;
                        float height = detail.rect.height;
                        position.x += position.x + width + 98 > bounds.xMax ? -width - 98 : 98;
                        position.x = Mathf.Clamp(position.x, bounds.xMin, bounds.xMax - width);
                        position.y = Mathf.Clamp(position.y + height / 2, bounds.yMin + height, bounds.yMax);
                        detail.localPosition = position;
                        detail.gameObject.SetActive(true);
                    }, () => detail.gameObject.SetActive(false));
                }
            }
        }
    }
}
