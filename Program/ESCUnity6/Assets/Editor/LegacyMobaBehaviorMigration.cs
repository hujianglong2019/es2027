using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace ESportsClub.Editor
{
    internal static class LegacyMobaBehaviorMigration
    {
        private const string SourceName = "Behavior_PlayerAI";
        private const string ExternalTree = "BehaviorDesigner.Runtime.ExternalBehaviorTree";
        private const string TaskData = "mBehaviorSource.mTaskData.";
        private const int NodeCount = 39;
        private const int HashCount = 426;
        private const string Menu = "Assets/ESports Club/Convert Original MOBA AI for Editor";

        // Behavior Designer stores the sum of the field type and name hashes in each task.
        private static readonly (string Type, string Name)[] SerializedFields =
        {
            ("String", "Type"),
            ("String", "Name"),
            ("Boolean", "IsShared"),
            ("Int32", "mValue"),
            ("Int32", "ID"),
            ("String", "FriendlyName"),
            ("Boolean", "IsInstant"),
            ("Boolean", "Disabled"),
            ("Vector2", "NodeDataOffset"),
            ("String", "NodeDataComment"),
            ("Boolean", "NodeDataIsBreakpoint"),
            ("Boolean", "NodeDataCollapsed"),
            ("Int32", "NodeDataColorIndex"),
            ("List`1", "NodeDataWatchedFields"),
            ("AbortType", "abortType"),
            ("Int32", "_rangeDistance"),
            ("MobaCoreLane", "_pushLane"),
            ("Vector2", "_stayPos"),
            ("Vector2", "_savePos"),
            ("Int32", "_monsterIndex"),
            ("Int32", "_junglePathIndex"),
        };

        [MenuItem(Menu, true)]
        private static bool CanConvertSelection()
        {
            Object asset = Selection.activeObject;
            return IsSourceTree(asset) && AssetDatabase.GetAssetPath(asset).StartsWith("Assets/", StringComparison.Ordinal);
        }

        [MenuItem(Menu)]
        private static void ConvertSelection()
        {
            Object source = Selection.activeObject;
            if (!CanConvertSelection())
                throw new InvalidOperationException("Select the original Behavior_PlayerAI asset under Assets.");

            using var serialized = new SerializedObject(source);
            int[] hashes = ReadConvertedHashes(serialized);
            string sourcePath = AssetDatabase.GetAssetPath(source);
            string output = AssetDatabase.GenerateUniqueAssetPath(
                Path.ChangeExtension(sourcePath, null) + "_Unity6Editor.asset");
            var converted = Object.Instantiate(source);
            try
            {
                WriteHashes(converted, hashes);
                converted.name = Path.GetFileNameWithoutExtension(output);
                AssetDatabase.CreateAsset(converted, output);
                AssetDatabase.SaveAssetIfDirty(converted);
            }
            finally
            {
                if (!EditorUtility.IsPersistent(converted))
                    Object.DestroyImmediate(converted);
            }

            Selection.activeObject = converted;
            Debug.Log($"Converted {hashes.Length} MOBA AI field keys to {output}.", converted);
        }

        private static bool IsSourceTree(Object asset) =>
            asset != null && asset.name == SourceName && asset.GetType().FullName == ExternalTree;

        private static int[] ReadConvertedHashes(SerializedObject serialized)
        {
            SerializedProperty types = serialized.FindProperty(TaskData + "types");
            SerializedProperty parents = serialized.FindProperty(TaskData + "parentIndex");
            SerializedProperty fieldHashes = FindHashes(serialized);
            if (types?.arraySize != NodeCount || parents?.arraySize != NodeCount || fieldHashes?.arraySize != HashCount)
                throw new InvalidDataException("Unexpected node or field count for the original Behavior_PlayerAI asset.");

            var map = new Dictionary<int, int>(SerializedFields.Length);
            foreach (var (type, name) in SerializedFields)
            {
                int oldKey = unchecked(LegacyHash(type) + LegacyHash(name));
                int editorKey = unchecked(type.GetHashCode() + name.GetHashCode());
                map.Add(oldKey, editorKey);
            }

            var hashes = new int[HashCount];
            for (int index = 0; index < hashes.Length; index++)
            {
                int key = fieldHashes.GetArrayElementAtIndex(index).intValue;
                if (!map.TryGetValue(key, out hashes[index]))
                    throw new InvalidDataException($"Unrecognized legacy MOBA AI field key {key} at index {index}.");
            }

            return hashes;
        }

        private static void WriteHashes(Object asset, int[] hashes)
        {
            using var serialized = new SerializedObject(asset);
            SerializedProperty fieldHashes = FindHashes(serialized);
            for (int index = 0; index < hashes.Length; index++)
                fieldHashes.GetArrayElementAtIndex(index).intValue = hashes[index];
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        private static SerializedProperty FindHashes(SerializedObject serialized) =>
            serialized.FindProperty(TaskData + "fieldSerializationData.fieldNameHash");

        private static int LegacyHash(string value)
        {
            int hash = 0;
            foreach (char character in value)
                hash = unchecked(31 * hash + character);
            return hash;
        }
    }
}
