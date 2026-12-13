using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Concern = ESportsClub.Club.LegacyOpeningTeamRelations.Concern;
using Dialogue = ESportsClub.Club.LegacyOpeningTeamRelations.AppearanceDialogue;
using static ESportsClub.Club.LegacyOpeningCareerMenu;

namespace ESportsClub.Club
{
    internal sealed class LegacyOpeningAppearanceDialogueView
    {
        [Serializable]
        private sealed class Script
        {
            public int start;
            public string title, description;
            public Node[] nodes;
            internal Node At(int id) => nodes.Single(node => node.id == id);
        }

        [Serializable]
        private sealed class Node
        {
            public int id;
            public string speaker, text;
            public string[] options;
            public int[] next;
        }

        private static readonly Lazy<Script> AppearanceScript = new(() => LoadScript("AppearanceDialogue"));
        private static readonly Lazy<Script> SalaryScript = new(() => LoadScript("SalaryDialogue"));
        private static Script LoadScript(string name) => JsonUtility.FromJson<Script>(
            Resources.Load<TextAsset>("Configuration/LegacyOpening/" + name).text);
        private Script ScriptFor(Dialogue dialogue) => dialogue.Transition is { } mood
            ? MoodScript(mood, Nickname(dialogue.Member.Draft.PlayerIdentity))
            : dialogue.Kind switch
            {
                Concern.Salary => SalaryScript.Value,
                Concern.Teammate => TeammateScript(dialogue),
                _ => AppearanceScript.Value
            };

        private Script TeammateScript(Dialogue dialogue)
        {
            string sold = league.ContractMarket.LastSoldTeammate(dialogue.ClaimId, dialogue.Day);
            string requirement = league.ContractMarket.DescribeTeammateClaim(dialogue.ClaimId);
            string opening = sold.Length == 0 ? $"我对队内阵容不满，我的要求是{requirement}" :
                $"我非常不满选手{sold}离队，我的要求是{requirement}";
            string cup = dialogue.CupLevel switch { 1 => "城市杯", 2 => "地区杯", 3 => "洲际杯", _ => "全球杯" };
            return new Script
            {
                start = 1, title = "选手不满", description = "出售队友",
                nodes = new[]
                {
                    Line(1, "player", opening, 2),
                    new Node
                    {
                        id = 2, speaker = "club", text = "",
                        options = new[] { "我们正在寻找更好的选手加入我们", "他对战队不重要", "下次再谈" },
                        next = new[] { 3, 4, 5 }
                    },
                    Line(3, "player", "好的，希望能尽快补强这个位置的能力", 6),
                    Line(4, "player", "好吧，希望能证明我们能取得好的成绩，我就不会再有这样的不满了", 7),
                    Line(5, "player", "好吧，但我真的不希望这样", 8),
                    Line(6, "hint", $"60 天内补强阵容以满足要求，可解除不满。选手的要求为{requirement}。"),
                    Line(7, "hint", $"60 天内取得{cup}或更高级别的杯赛冠军，可解除不满。"),
                    Line(8, "hint", "选手维持不满情绪，继续搁置可能使不满转为愤怒。")
                }
            };

            static Node Line(int id, string speaker, string text, int next = 0) => new()
            {
                id = id, speaker = speaker, text = text, options = Array.Empty<string>(),
                next = next == 0 ? Array.Empty<int>() : new[] { next }
            };
        }

        private static Script MoodScript(LegacyOpeningTeamRelations.MoodTransition transition, string name)
        {
            string cause = transition.cause switch
            {
                Concern.Salary => "工资",
                Concern.Appearance => "出场次数",
                _ => "出售队友"
            };
            var (title, speech, result) = transition.change switch
            {
                LegacyOpeningTeamRelations.MoodChange.Relieved => ("消除不满",
                    "太棒了，你能做到这些，让我非常满意", $"选手对{cause}不满消除"),
                LegacyOpeningTeamRelations.MoodChange.BrokenPromise => ("观望变为愤怒",
                    $"对于{cause}我观望了这么长时间，你没有兑现你的承诺，这让我很愤怒",
                    $"{name}选手情绪：观望情绪转化成愤怒，选手的情绪无法再调解"),
                _ => ("不满变为愤怒",
                    $"对于{cause}我表达了不满情绪这么长时间，你依然毫无作为，让我真的很失望",
                    $"{name}选手情绪：不满情绪转化成愤怒，选手的情绪无法再调解")
            };
            return new Script
            {
                start = 1, title = title, description = cause,
                nodes = new[]
                {
                    new Node { id = 1, speaker = "player", text = speech, options = Array.Empty<string>(), next = new[] { 2 } },
                    new Node { id = 2, speaker = "hint", text = result, options = Array.Empty<string>(), next = Array.Empty<int>() }
                }
            };
        }

        private readonly MonoBehaviour owner;
        private readonly RectTransform button, listing, listContent, listTemplate, modal, animation, lineTemplate;
        private readonly ScrollRect scroll;
        private readonly Button done;
        private readonly Text captionCount;
        private readonly Action changed;
        private readonly List<Button> listRows = new();
        private readonly List<RectTransform> lines = new();
        private LegacyOpeningLeague league;
        private Dialogue[] notices = Array.Empty<Dialogue>();
        private Dialogue current;
        private Script currentScript;
        private Coroutine listHide;
        private bool hoveredButton, hoveredList;
        private int lineCount;

        internal bool IsOpen => modal.gameObject.activeInHierarchy;

        internal LegacyOpeningAppearanceDialogueView(MonoBehaviour owner, Font font, Action changed)
        {
            this.owner = owner;
            this.changed = changed;
            var parent = owner.transform;
            button = Load("player_concerns_button", parent, "Original Player Dialogue Notifications", font);
            captionCount = button.Find("unread/Text").GetComponent<Text>();
            SetPointer(button, EventTriggerType.PointerEnter, () =>
            {
                hoveredButton = true;
                ShowList();
            });
            SetPointer(button, EventTriggerType.PointerExit, () =>
            {
                hoveredButton = false;
                DelayHide();
            });
            button.GetComponent<Button>().onClick.AddListener(ShowList);

            listing = Load("player_concerns_list", parent, "Original Player Dialogue List", font);
            scroll = listing.Find("Scroll View").GetComponent<ScrollRect>();
            listContent = scroll.content;
            listTemplate = (RectTransform)listing.Find("Scroll View/Item");
            SetPointer(listing, EventTriggerType.PointerEnter, () => hoveredList = true);
            SetPointer(listing, EventTriggerType.PointerExit, () =>
            {
                hoveredList = false;
                DelayHide();
            });

            modal = Load("player_concerns_dialog", parent, "Original Player Dialogue", font);
            var backdrop = modal.gameObject.AddComponent<Image>();
            backdrop.color = new Color(0, 0, 0, 0.45f);
            animation = (RectTransform)modal.Find("Animation");
            lineTemplate = (RectTransform)animation.Find("Item");
            done = Bind(animation, "Button_Cancel", "Confirm Player Dialogue", () =>
            {
                modal.gameObject.SetActive(false);
                if (current.Transition != null && league.TeamRelations.TryDismissMoodTransition(current.Transition))
                    changed();
            });
            lineTemplate.gameObject.SetActive(false);
            listing.gameObject.SetActive(false);
            modal.gameObject.SetActive(false);
        }

        internal void Refresh(LegacyOpeningLeague state)
        {
            league = state;
            notices = state.TeamRelations.PlayerDialogues.ToArray();
            button.gameObject.SetActive(notices.Length > 0);
            captionCount.text = notices.Length.ToString();
            if (notices.Length == 0)
                listing.gameObject.SetActive(false);
            else if (listing.gameObject.activeSelf)
                RefreshRows();
        }

        private void ShowList()
        {
            if (notices.Length == 0 || IsOpen)
                return;
            // Keep the original popup just below its HUD button on different canvas sizes.
            listing.anchorMin = listing.anchorMax = Vector2.one;
            listing.pivot = new Vector2(0.5f, 1);
            var viewport = ((RectTransform)listing.parent).rect;
            float scale = Mathf.Min(1, viewport.height / 870f);
            listing.localScale = new Vector3(scale, scale, 1);
            listing.anchoredPosition = new Vector2(
                Mathf.Clamp(button.anchoredPosition.x + 119.3f, -viewport.width + 182.2f * scale, -182.2f * scale),
                button.anchoredPosition.y - button.rect.height / 2);
            listing.SetAsLastSibling();
            listing.gameObject.SetActive(true);
            RefreshRows();
            scroll.verticalNormalizedPosition = 1f;
        }

        private void RefreshRows()
        {
            while (listRows.Count < notices.Length)
            {
                int slot = listRows.Count;
                var row = UnityEngine.Object.Instantiate(listTemplate, listContent, false);
                row.name = "Open Player Dialogue " + slot;
                var option = row.GetComponent<Button>();
                option.onClick.RemoveAllListeners();
                option.onClick.AddListener(() =>
                {
                    if (slot < notices.Length)
                        Open(notices[slot]);
                });
                row.anchoredPosition = new Vector2(listTemplate.anchoredPosition.x, -80 * slot);
                listRows.Add(option);
            }
            for (int index = 0; index < listRows.Count; index++)
            {
                var row = listRows[index].transform;
                row.gameObject.SetActive(index < notices.Length);
                if (index >= notices.Length)
                    continue;
                var identity = notices[index].Member.Draft.PlayerIdentity;
                LegacyOpeningContractPortrait.Show(row.Find("Head"), identity);
                row.Find("communicate/title").GetComponent<Text>().text = Nickname(identity);
                var script = ScriptFor(notices[index]);
                row.Find("communicate/msg").GetComponent<Text>().text = script.title + " , " + script.description;
            }
            listContent.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, 80 * notices.Length);
        }

        private void DelayHide()
        {
            if (listHide != null)
                owner.StopCoroutine(listHide);
            listHide = owner.StartCoroutine(HideUnlessHovered());
        }

        private IEnumerator HideUnlessHovered()
        {
            yield return new WaitForSecondsRealtime(0.5f);
            if (!hoveredButton && !hoveredList)
                listing.gameObject.SetActive(false);
            listHide = null;
        }

        internal void OpenSalary(LegacyOpeningLeague state, int memberId)
        {
            if (IsOpen || state.TeamRelations.SalaryDialogueFor(memberId) is not { } dialogue)
                return;
            league = state;
            Open(dialogue);
        }

        private void Open(Dialogue dialogue)
        {
            current = dialogue;
            hoveredButton = hoveredList = false;
            listing.gameObject.SetActive(false);
            modal.SetAsLastSibling();
            modal.gameObject.SetActive(true);
            var bounds = ((RectTransform)modal.parent).rect;
            float scale = Mathf.Clamp(Mathf.Min(bounds.width / 745f, bounds.height / 804f), 0.1f, 1);
            animation.localScale = new Vector3(scale, scale, 1);
            foreach (var row in lines)
                row.gameObject.SetActive(false);
            lineCount = 0;
            done.gameObject.SetActive(false);
            currentScript = ScriptFor(dialogue);
            owner.StartCoroutine(Speak(currentScript.At(currentScript.start)));
        }

        private IEnumerator Speak(Node node, int answer = -1)
        {
            var row = NewLine(node.speaker);
            if (node.options.Length != 0)
            {
                var club = row.Find("Player2");
                club.Find("communicate").gameObject.SetActive(false);
                var choices = club.GetComponentsInChildren<Button>(true);
                for (int index = 0; index < choices.Length; index++)
                {
                    var choice = choices[index];
                    choice.gameObject.SetActive(index < node.options.Length);
                    if (index >= node.options.Length)
                        continue;
                    int option = index;
                    choice.name = "Player Dialogue Reply " + index;
                    choice.onClick.RemoveAllListeners();
                    choice.onClick.AddListener(() =>
                    {
                        LegacyTitleSettingsView.PlayClick();
                        Reply(row, node, option);
                    });
                    choice.GetComponentInChildren<TMP_Text>().text = node.options[option];
                }
                yield break;
            }

            var label = node.speaker == "player" ? row.Find("Player1/communicate/msg").GetComponent<TMP_Text>() :
                row.Find("Tip/msg").GetComponent<TMP_Text>();
            string text = node.text;
            if (current.Kind == Concern.Salary && node.id == currentScript.start)
            {
                string Money(long value) => LegacyTitleGameSettings.FormatMoney(value).Replace(",", string.Empty);
                var contract = league.ContractAt(current.Member, league.TeamRelations.CurrentConcernDate);
                text = string.Format(text, Money(contract.MonthlySalary), Money(current.Salary));
            }
            yield return TypeLine(label, text);
            if (node.next.Length != 0)
                yield return Speak(currentScript.At(node.next[0]), answer);
            else
            {
                if (answer >= 0 && (current.Kind switch
                {
                    Concern.Salary => league.TeamRelations.TryAnswerSalary(current, answer),
                    Concern.Teammate => league.TeamRelations.TryAnswerTeammate(current, answer),
                    _ => league.TeamRelations.TryAnswerAppearance(current, answer == 0)
                }))
                    changed();
                done.gameObject.SetActive(true);
            }
        }

        private void Reply(Transform row, Node node, int option)
        {
            var club = row.Find("Player2");
            foreach (var choice in club.GetComponentsInChildren<Button>(true))
                choice.gameObject.SetActive(false);
            var bubble = club.Find("communicate");
            bubble.gameObject.SetActive(true);
            owner.StartCoroutine(ContinueReply(bubble.Find("msg").GetComponent<TMP_Text>(), node, option));
        }

        private IEnumerator ContinueReply(TMP_Text label, Node node, int option)
        {
            yield return TypeLine(label, node.options[option]);
            yield return Speak(currentScript.At(node.next[option]), option);
        }

        private static IEnumerator TypeLine(TMP_Text label, string text)
        {
            label.text = text;
            label.ForceMeshUpdate();
            var info = label.textInfo;
            for (int word = 0; word < info.wordCount; word++)
            {
                label.maxVisibleCharacters = word == 0 ? 0 : info.wordInfo[word - 1].lastCharacterIndex + 1;
                yield return new WaitForSeconds(0.1f);
            }
            label.maxVisibleCharacters = info.characterCount;
            yield return new WaitForSeconds(0.5f);
        }

        private RectTransform NewLine(string speaker)
        {
            int index = lineCount++;
            if (index == lines.Count)
                lines.Add(UnityEngine.Object.Instantiate(lineTemplate, animation, false));
            var line = lines[index];
            line.name = "Player Dialogue Line " + index;
            line.anchoredPosition = lineTemplate.anchoredPosition - new Vector2(0, index * lineTemplate.rect.height);
            line.gameObject.SetActive(true);
            line.Find("Player1").gameObject.SetActive(speaker == "player");
            line.Find("Player2").gameObject.SetActive(speaker == "club");
            line.Find("Tip").gameObject.SetActive(speaker == "hint");
            if (speaker == "player")
            {
                var head = line.Find("Player1/head");
                var identity = current.Member.Draft.PlayerIdentity;
                LegacyOpeningContractPortrait.Show(head, identity);
                head.Find("name").GetComponent<Text>().text = Nickname(identity);
            }
            else if (speaker == "club")
                LegacyClubBadgeView.BindOriginal(line.Find("Player2/clubicon")).ShowNamedBadge(
                    league.PlayerClub.Name, league.PlayerClub.BadgeFigure, league.IdentityEditConfig.Colors);
            done.transform.SetAsLastSibling();
            return line;
        }

        private static string Nickname(LegacyStarterRoster.Identity identity) =>
            string.IsNullOrWhiteSpace(identity.Nickname) ? identity.Name : identity.Nickname;

        private static RectTransform Load(string name, Transform parent, string objectName, Font font) =>
            (RectTransform)Instantiate("UI/Club/" + name, parent, objectName, font).transform;

        private static void SetPointer(Transform target, EventTriggerType type, UnityEngine.Events.UnityAction action)
        {
            var trigger = target.GetComponent<EventTrigger>() ?? target.gameObject.AddComponent<EventTrigger>();
            var entry = new EventTrigger.Entry { eventID = type };
            entry.callback.AddListener(_ => action());
            trigger.triggers.Add(entry);
        }
    }
}
