using System;
using static ESportsClub.Club.LegacyTitleGameSettings;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Concern = ESportsClub.Club.LegacyOpeningTeamRelations.Concern;
using PotentialEntry = ESportsClub.Club.LegacyOpeningTraining.PotentialEntry;
using PotentialStage = ESportsClub.Club.LegacyOpeningTraining.PotentialStage;
using PotentialChoice = ESportsClub.Club.LegacyOpeningTraining.PotentialChoice;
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

        private static readonly Lazy<Script> AppearanceScript = new(() => ChineseScript("AppearanceDialogue"));
        private static readonly Lazy<Script> SalaryScript = new(() => ChineseScript("SalaryDialogue"));
        private static Script LoadScript(string name) => JsonUtility.FromJson<Script>(
            Resources.Load<TextAsset>("Configuration/LegacyOpening/" + name).text);
        // Keep each language's nodes separate. A language change must never overwrite
        // the resource copy or alter an in-progress conversation's reply indices.
        private static readonly Lazy<Script> EnglishAppearance = new(() => EnglishScript("AppearanceDialogue"));
        private static readonly Lazy<Script> EnglishSalary = new(() => EnglishScript("SalaryDialogue"));

        private static Script ChineseScript(string resource)
        {
            var script = LoadScript(resource);
            foreach (var node in script.nodes)
                node.text = node.text switch
                {
                    "我觉得现在的工资{0:s}和我的身价不太符合，希望可以加薪{1:s}" =>
                        "我觉得现在的月薪{0:s}配不上我的身价，希望能涨到{1:s}。",
                    "选手解除不满情绪，获得兴奋状态." => "薪资问题已解决，现合同月薪已调整。",
                    "可以尝试通过团建活动有机会消除不满，减低涨薪幅度." => "团建调解有机会降低薪资要求或消除不满。",
                    "选手维持不满情绪，不满的情绪会慢慢感染和影响全队，影响队伍的士气." =>
                        "选手仍对薪资不满。可以再谈，问题解决前无法续约。",
                    "选手从不满变成观望，下月安排足够的比赛，将消除不满情绪，如果不满足，很可能转化为愤怒的情绪." =>
                        "选手进入观望期。上月出场率达标即可解除不满，逾期未兑现承诺会转为愤怒。",
                    "选手维持不满情绪，不满的情绪会慢慢影响全队." => "选手仍对出场机会不满。可在队内关系中再谈，问题解决前无法续约。",
                    _ => node.text
                };
            return script;
        }

        private static Script EnglishScript(string resource)
        {
            var script = LoadScript(resource);
            script.title = Translate(script.title);
            script.description = Translate(script.description);
            foreach (var node in script.nodes)
            {
                node.text = Translate(node.text);
                for (int i = 0; i < node.options.Length; i++)
                    node.options[i] = Translate(node.options[i]);
            }
            return script;

            // Build 3483620 english.po with the current salary and playing-time rules.
            static string Translate(string original) => original switch
            {
                "产生不满情绪" => "Player concern",
                "我的工资有点太少了" => "My salary is too low",
                "我的出场机会太少了" => "I need more playing time",
                "我觉得现在的工资{0:s}和我的身价不太符合，希望可以加薪{1:s}" => "I think I'm worth more than {0:s} a month. Could you raise my pay to {1:s}?",
                "同意加薪" => "Approve the raise",
                "让我们再观望一段时间" => "Let's give each other some time to think about this.",
                "我需要考虑一下，我们下次再谈" => "I'll need to think about this. Let's continue our conversation next time.",
                "谢谢，这太让人兴奋了。" => "Thank you. This is truly exciting.",
                "好吧，让我们彼此观望一段时间吧" => "Okay. Let's give each other some time.",
                "我的不满依然在这里" => "I'm still unhappy about this.",
                "选手解除不满情绪，获得兴奋状态." => "Salary concern resolved. Monthly pay on the current contract has changed.",
                "可以尝试通过团建活动有机会消除不满，减低涨薪幅度." => "Team mediation may lower the requested salary or resolve the concern.",
                "选手维持不满情绪，不满的情绪会慢慢感染和影响全队，影响队伍的士气." => "The player is still unhappy with their pay. You can talk again. Renewal remains on hold.",
                "最近这段时间我的出场机会太少，希望可以增加我的出场率." => "I haven't played much lately. Can I get more time in the starting lineup?",
                "下个月会尽力安排你出场，希望你能有好的发挥." => "We'll let you play more often next month.",
                "我需要考虑一下，我们下次再谈." => "I'll need to think about this. Let's talk about this later.",
                "好的，谢谢您的信任，我非常期待后面的比赛." => "Thanks for believing in me. I'm ready for the next match.",
                "好吧，希望不要让我等太久." => "Okay. I hope I won't have to wait too long.",
                "选手从不满变成观望，下月安排足够的比赛，将消除不满情绪，如果不满足，很可能转化为愤怒的情绪." => "The player expects more starts. The club reviews playing time on the first of each month.",
                "选手维持不满情绪，不满的情绪会慢慢影响全队." => "The player still wants more playing time. Talk again in Team relationships. Renewal remains on hold.",
                _ => original
            };
        }

        private static Script ConcernScript(bool salary) => salary
            ? (English ? EnglishSalary : SalaryScript).Value
            : (English ? EnglishAppearance : AppearanceScript).Value;

        private Script ScriptFor(Dialogue dialogue) => dialogue.Potential is { } challenge
            ? PotentialScript(dialogue, challenge)
            : dialogue.Transition is { } mood
            ? MoodScript(mood, Nickname(dialogue.Member.Draft.PlayerIdentity))
            : dialogue.Kind switch
            {
                Concern.Salary => ConcernScript(true),
                Concern.Teammate => TeammateScript(dialogue),
                _ => ConcernScript(false)
            };

        private Script PotentialScript(Dialogue dialogue, PotentialEntry state)
        {
            var player = dialogue.Member;
            string goal = league.Training.DescribePotential(player, state);
            string amount = LegacyOpeningTraining.GainStars(player,
                Math.Max(0, player.Draft.Growth.PotentialGoals[state.level].Target - player.Draft.Potential));
            string fixedGain = LegacyOpeningTraining.GainStars(player, LegacyOpeningTraining.FixedGain(player));
            if (state.stage != PotentialStage.Offered)
            {
                bool success = state.stage == PotentialStage.Success;
                return new Script
                {
                    start = 1,
                    title = success ? Localize("潜力突破成功", "Breakthrough") : Localize("潜力突破失败", "Challenge expired"),
                    description = goal,
                    nodes = new[]
                    {
                        Line(1, "player", success ? Localize("太好了，我感觉我找到了成长的方向，我的未来大有可为！",
                            "I know how to keep improving now. This opens up so many possibilities!") :
                            Localize("很遗憾，我没能突破自己的潜力上限。", "I'm disappointed I couldn't break through my limit."), 2),
                        Line(2, "hint", success ? Localize($"选手的潜力提升了 {amount} 星。达成挑战 {goal}",
                            $"Goal met! Potential increased by {amount} stars. {goal}") :
                            Localize("已超过挑战期限，选手无法继续突破。", "Time ran out. No more breakthroughs are available."))
                    }
                };
            }
            // PotentialCome branches 21/22/23 lead to the original player replies and outcome hints.
            return new Script
            {
                start = 1,
                title = Localize("潜力突破", "Potential breakthrough"),
                description = Localize("成长瓶颈", "Growth limit"),
                nodes = new[]
                {
                    Line(1, "player", Localize($"最近我的能力遇到了瓶颈，想挑战这个目标。\n{goal}",
                        $"I need a new challenge.\n{goal}"), 2),
                    new Node
                    {
                        id = 2, speaker = "club", text = "",
                        options = new[]
                        {
                            Localize($"接受挑战，达成后潜力提升 {amount} 星。", $"Take the challenge for +{amount} stars."),
                            Localize($"直接提升 {fixedGain} 星，结束突破", $"Take +{fixedGain} stars now. No more challenges."),
                            Localize("你已经够努力了。放弃突破", "Decline all further breakthroughs.")
                        },
                        next = new[] { 3, 4, 5 }
                    },
                    Line(3, "player", Localize("谢谢，我会给自己设定一个目标，突破现在的瓶颈。",
                        "Thanks. I'll set myself a goal and push past this limit."), 6),
                    Line(4, "player", Localize("我会继续努力的。", "I'll keep trying."), 7),
                    Line(5, "player", Localize("好的，我会尽力做好我该做的。", "Okay. I'll make the most of what I can do."), 8),
                    Line(6, "hint", Localize($"挑战目标 {goal}", goal)),
                    Line(7, "hint", Localize($"潜力提升 {fixedGain} 星，不再进行突破。",
                        $"Potential increased by {fixedGain} stars. No further challenges.")),
                    Line(8, "hint", Localize("潜力不变，不再进行突破。", "Potential stays the same. No further challenges."))
                }
            };

            static Node Line(int id, string speaker, string text, int next = 0) => new()
            {
                id = id, speaker = speaker, text = text, options = Array.Empty<string>(),
                next = next == 0 ? Array.Empty<int>() : new[] { next }
            };
        }

        private Script TeammateScript(Dialogue dialogue)
        {
            string sold = league.ContractMarket.LastSoldTeammate(dialogue.ClaimId, dialogue.Day);
            string requirement = league.ContractMarket.DescribeTeammateClaim(dialogue.ClaimId);
            return RosterScript(sold, requirement, dialogue.CupLevel);
        }

        private static Script RosterScript(string sold, string requirement, int level)
        {
            string opening = sold.Length == 0
                ? Localize($"我对队内阵容不满，我的要求是{requirement}", $"I'm unhappy with the lineup. {requirement}.")
                : Localize($"我非常不满选手{sold}离队，我的要求是{requirement}", $"I'm upset that {sold} left. {requirement}.");
            string cup = LegacyOpeningTeamRelations.CupTarget(level);
            return new Script
            {
                start = 1, title = Localize("选手不满", "Player concern"), description = sold.Length == 0 ?
                    Localize("阵容要求", "Squad requirement") : Localize("出售队友", "Teammate sold"),
                nodes = new[]
                {
                    Line(1, "player", opening, 2),
                    new Node
                    {
                        id = 2, speaker = "club", text = "",
                        options = English ? new[] { "We'll strengthen the squad.", "We'll prove ourselves by winning a cup.", "Let's talk later." } :
                            new[] { "我们会补强阵容", "我们会拿个杯赛冠军证明实力", "下次再谈" },
                        next = new[] { 3, 4, 5 }
                    },
                    Line(3, "player", Localize("好的，希望能尽快补强这个位置的能力",
                        "Good. I hope we can strengthen that position soon."), 6),
                    Line(4, "player", Localize("好吧，希望能证明我们能取得好的成绩，我就不会再有这样的不满了",
                        "Prove we can get results and I'll drop the issue."), 7),
                    Line(5, "player", Localize("好吧，但我真的不希望这样",
                        "Okay, but I'm really not happy about it."), 8),
                    Line(6, "hint", Localize($"60 天内补强阵容以满足要求，可解除不满。选手的要求为{requirement}。",
                        $"Meet the roster requirement within 60 days to resolve this concern. {requirement}.")),
                    Line(7, "hint", Localize($"60 天内取得{cup}或更高级别的杯赛冠军，可解除不满。",
                        $"Win {cup} or a higher-tier cup within 60 days to resolve this concern.")),
                    Line(8, "hint", Localize("选手仍对阵容不满。可在队内关系中再谈，逾期会转为愤怒。",
                        "The player is still unhappy with the squad. Talk again in Team relationships before the deadline to avoid anger."))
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
                Concern.Salary => Localize("工资", "pay"),
                Concern.Appearance => Localize("出场次数", "playing time"),
                _ => Localize("阵容要求", "the squad requirement")
            };
            var (title, speech, result) = transition.change switch
            {
                LegacyOpeningTeamRelations.MoodChange.Relieved => ("消除不满",
                    "太棒了，你能做到这些，让我非常满意", $"选手对{cause}不满消除"),
                LegacyOpeningTeamRelations.MoodChange.BrokenPromise => ("观望变为愤怒",
                    $"对于{cause}我观望了这么长时间，你没有兑现你的承诺，这让我很愤怒",
                    $"{name}因承诺未兑现而愤怒，无法再就此事谈话。"),
                _ => ("不满变为愤怒",
                    $"对于{cause}我表达了不满情绪这么长时间，你依然毫无作为，让我真的很失望",
                    $"{name}因诉求迟迟未处理而愤怒，无法再就此事谈话。")
            };
            if (English)
                (title, speech, result) = transition.change switch
                {
                    LegacyOpeningTeamRelations.MoodChange.Relieved => ("Concern resolved",
                        "Thanks for following through. I'm really happy with this.", $"{name} is satisfied with the outcome on {cause}."),
                    LegacyOpeningTeamRelations.MoodChange.BrokenPromise => ("Broken promise",
                        $"I've waited so long for you to keep your promise about {cause}. I'm furious.",
                        $"{name} is angry about the broken promise and won't discuss this issue again."),
                    _ => ("Concern ignored",
                        $"I told you about {cause} a long time ago and you've done nothing. You've really let me down.",
                        $"{name} is angry about being ignored and won't discuss this issue again.")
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
        private Action returnToRenewal, refreshPotentialProfile;
        private bool fromRelations;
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
            button.gameObject.SetActive(false);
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
            backdrop.color = new Color(0, 0, 0, 0.12f);
            animation = (RectTransform)modal.Find("Animation");
            lineTemplate = (RectTransform)animation.Find("Item");
            foreach (var message in lineTemplate.GetComponentsInChildren<TMP_Text>(true))
            {
                message.fontSizeMax = message.fontSize;
                message.fontSizeMin = 14;
                message.enableAutoSizing = true;
            }
            done = Bind(animation, "Button_Cancel", "Confirm Player Dialogue", () =>
            {
                if (!IsOpen || !done.gameObject.activeSelf)
                    return;
                modal.gameObject.SetActive(false);
                var refresh = refreshPotentialProfile;
                refreshPotentialProfile = null;
                if (current.Potential is { stage: PotentialStage.Success or PotentialStage.Expired } result &&
                    league.Training.ReplyPotential(current.Member.Id, result, PotentialChoice.Acknowledge, league.TeamRelations.CurrentConcernDate))
                {
                    changed();
                    refresh?.Invoke();
                }
                if (current.Transition != null && league.TeamRelations.TryDismissMoodTransition(current.Transition))
                    changed();
                var resume = returnToRenewal;
                returnToRenewal = null;
                resume?.Invoke();
            });
            lineTemplate.gameObject.SetActive(false);
            var caption = done.GetComponentInChildren<Text>(true);
            caption.resizeTextForBestFit = true;
            caption.resizeTextMinSize = 12;
            caption.resizeTextMaxSize = caption.fontSize;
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

        internal void OpenPotentialResult(LegacyOpeningLeague state, int memberId, Action refresh)
        {
            if (IsOpen)
                return;
            // The same player may also be waiting for an answer about pay or playing time.
            foreach (var item in state.TeamRelations.PlayerDialogues)
                if (item.Member.Id == memberId && item.Potential is { stage: PotentialStage.Success })
                {
                    league = state;
                    refreshPotentialProfile = refresh;
                    Open(item);
                    return;
                }
        }

        internal void OpenAdvice(LegacyOpeningLeague state, int memberId)
        {
            if (IsOpen)
                return;
            foreach (var item in state.TeamRelations.PlayerDialogues)
                if (item.Member.Id == memberId)
                {
                    league = state;
                    Open(item);
                    return;
                }
        }

        internal void OpenSalary(LegacyOpeningLeague state, int memberId)
        {
            if (IsOpen || state.TeamRelations.SalaryDialogueFor(memberId) is not { } dialogue)
                return;
            league = state;
            Open(dialogue, relations: true);
        }

        internal void OpenLineup(LegacyOpeningLeague state, int memberId)
        {
            if (IsOpen || state.TeamRelations.LineupDialogueFor(memberId) is not { } dialogue)
                return;
            league = state;
            Open(dialogue, relations: true);
        }

        internal void OpenRenewalConcern(LegacyOpeningLeague state, int memberId, Action resume)
        {
            if (IsOpen || state.TeamRelations.RenewalDialogueFor(memberId) is not { } dialogue)
            {
                resume();
                return;
            }
            league = state;
            returnToRenewal = resume;
            Open(dialogue);
        }

        private void Open(Dialogue dialogue, bool relations = false)
        {
            fromRelations = relations;
            current = dialogue;
            hoveredButton = hoveredList = false;
            listing.gameObject.SetActive(false);
            modal.SetAsLastSibling();
            modal.gameObject.SetActive(true);
            LegacyOpeningModalBackdrop.Show(modal, 1f);
            var bounds = ((RectTransform)modal.parent).rect;
            float scale = Mathf.Clamp(Mathf.Min(bounds.width / 745f, bounds.height / 804f), 0.1f, 1);
            animation.localScale = new Vector3(scale, scale, 1);
            foreach (var row in lines)
                row.gameObject.SetActive(false);
            lineCount = 0;
            done.gameObject.SetActive(false);
            done.GetComponentInChildren<Text>(true).text = Localize("确定", "OK");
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
                if (returnToRenewal != null)
                {
                    done.GetComponentInChildren<Text>(true).text = Localize("返回合同", "Back to contract");
                    done.gameObject.SetActive(true);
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
            if (answer >= 0 && node.next.Length == 0)
            {
                bool applied = current.Potential is { } pending
                    ? league.Training.ReplyPotential(current.Member.Id, pending, (PotentialChoice)answer, league.TeamRelations.CurrentConcernDate)
                    : current.Kind switch
                {
                    Concern.Salary => league.TeamRelations.TryAnswerSalary(current, answer),
                    Concern.Teammate => league.TeamRelations.TryAnswerTeammate(current, answer),
                    _ => league.TeamRelations.TryAnswerAppearance(current, answer == 0)
                };
                if (applied)
                {
                    if (current.Kind == Concern.Appearance && answer == 0 && current.Potential is null)
                        text = league.TeamRelations.RenewalPromise(current.Member, league.TeamRelations.CurrentConcernDate);
                    if (fromRelations)
                    {
                        var (lineup, pay) = league.TeamRelations.ConcernSummaries(current.Member.Id);
                        string other = current.Kind == Concern.Salary ? lineup : pay;
                        if (other.Length != 0)
                            text += Localize("\n另一项诉求 · ", "\nStill open · ") + other;
                    }
                    changed();
                }
                else
                    text = Localize("选手情况已变，本次答复未生效。", "The player's situation changed. Your reply was not applied.");
            }
            yield return TypeLine(label, text);
            if (node.next.Length != 0)
                yield return Speak(currentScript.At(node.next[0]), answer);
            else
                done.gameObject.SetActive(true);
        }

        private void Reply(Transform row, Node node, int option)
        {
            var club = row.Find("Player2");
            if (!IsOpen || !club.gameObject.activeInHierarchy || club.Find("communicate").gameObject.activeSelf)
                return;
            done.gameObject.SetActive(false);
            done.GetComponentInChildren<Text>(true).text = fromRelations
                ? Localize("返回队内关系", "Back to relationships") : Localize("确定", "OK");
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
            // Use elapsed UI time so a paused match or slow frames cannot delay every word.
            double start = Time.realtimeSinceStartupAsDouble;
            int visible = -1;
            while (true)
            {
                int word = (int)((Time.realtimeSinceStartupAsDouble - start) * 10);
                if (word >= info.wordCount)
                    break;
                if (word != visible)
                {
                    label.maxVisibleCharacters = word == 0 ? 0 : info.wordInfo[word - 1].lastCharacterIndex + 1;
                    visible = word;
                }
                yield return null;
            }
            label.maxVisibleCharacters = info.characterCount;
            yield return new WaitForSecondsRealtime(0.5f);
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
