using System;
using System.Collections;
using System.Linq;
using System.Reflection;
using ESportsClub.Club;
using UnityEditor;
using UnityEngine;

namespace ESportsClub.Editor
{
    public static class LegacyPlayerCareerThirdNoonValidation
    {
        [MenuItem("Tools/ESports Club/Validate Original April 10 Noon Dialogue")]
        public static void Run()
        {
            const BindingFlags instance = BindingFlags.Instance | BindingFlags.NonPublic;
            const BindingFlags statics = BindingFlags.Static | BindingFlags.NonPublic;
            var careerType = typeof(LegacyOpeningPreview).Assembly.GetType("ESportsClub.Club.LegacyPlayerCareer", true);
            var nodes = ((IEnumerable)careerType.GetProperty("ThirdNoonNodes", statics).GetValue(null)).Cast<object>().ToArray();
            var career = careerType.GetConstructors(instance).Single().Invoke(new object[] { null, null });
            var substitute = careerType.GetMethod("Substitute", instance);
            string[] ids = { "noon3:start", "noon3:4", "noon3:6", "noon3:8", "noon3:free" };
            string[] rendered =
            {
                "\u73b0\u5728\u662f\u81ea\u7531\u65f6\u95f4\uff0c\u53ef\u4ee5\u53bb\u505a\u4f60\u60f3\u505a\u7684\u4e8b\u60c5\u4e86\u3002",
                "\u54e6\uff0c\u5bf9\u4e86\uff0c\u5362\u660e\u60f3\u4f60\u4e86\uff0c\u4f60\u8fc7\u53bb\u770b\u770b\u4ed6\u5427\uff0c\u4ed6\u5e94\u8be5\u6709\u4e1c\u897f\u60f3\u7ed9\u4f60\uff01",
                "\u6211\u53d1\u73b0\u4f60\u7684\u6f5c\u529b\uff0c\u4e5f\u662f\u591a\u4e8f\u4e86\u5362\u660e\u3002",
                "\u4f60\u5728\u4ed6\u7684\u7f51\u5427\u7684\u540d\u6c14\u53ef\u771f\u4e0d\u5c0f\u554a\uff01"
            };

            Require(nodes.Length >= ids.Length && nodes.Take(ids.Length).Select(node => Read<string>(node, "id")).SequenceEqual(ids),
                "The original coach scene must load its four ordered lines and free-period handoff.");
            for (int index = 0; index < rendered.Length; index++)
            {
                var node = nodes[index];
                string caption = (string)substitute.Invoke(career, new object[] { Read<string>(node, "text") });
                Require(Read<int>(node, "actor") == 16 && caption == rendered[index] &&
                    Read<string[]>(node, "next").SequenceEqual(new[] { ids[index + 1] }) &&
                    string.IsNullOrEmpty(Read<string>(node, "action")),
                    $"Original coach line {index + 1} must keep its speaker, rendered name and direct successor.");
            }
            Require(Read<string>(nodes[4], "action") == "ThirdNoonFree" && Read<string[]>(nodes[4], "next").SequenceEqual(new[] { "noon3:room" }),
                "After the coach, noon remains free. The original dialogue does not grant an item or begin the evening.");
            Debug.Log("April 10 noon dialogue matched the original graph, resolved Lu Ming, and stopped at free time.");
            if (Application.isBatchMode)
                EditorApplication.Exit(0);
        }

        private static T Read<T>(object node, string field) => (T)node.GetType().GetField(field).GetValue(node);

        private static void Require(bool condition, string message)
        {
            if (!condition)
                throw new InvalidOperationException(message);
        }
    }
}
