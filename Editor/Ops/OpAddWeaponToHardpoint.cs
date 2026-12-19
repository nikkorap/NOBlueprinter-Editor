using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace Blueprinter
{
    [CreateAssetMenu(menuName = "Blueprinter/OpAddWeaponToHardpoint", fileName = "OpAddWeaponToHardpoint")]
    public class OpAddWeaponToHardpoint : OpCore
    {
        [HideInInspector] public string weaponJsonKey;
        public List<string> weaponJsonKeys = new List<string>();
        public List<AircraftTarget> aircraft = new List<AircraftTarget>();

        [Serializable]
        public class AircraftTarget
        {
            [HideInInspector] public string aircraftJsonKey;
            public List<string> aircraftJsonKeys = new List<string>();
            public List<int> hardpointIndices = new List<int>();
        }

        [Serializable]
        private class PayloadDto
        {
            public string weaponJsonKey;
            public List<AircraftTargetDto> aircraft;
        }

        [Serializable]
        private class AircraftTargetDto
        {
            public string aircraftJsonKey;
            public List<int> hardpointIndices;
        }

        public override string opId => "OpAddWeaponToHardpoint";
        public override bool IsEmpty => aircraft == null || aircraft.Count == 0;

        public override object BuildPayload()
        {
            if (aircraft == null || aircraft.Count == 0)
            {
                Debug.LogError($"[Blueprinter] [{opId}] No aircraft targets");
                return null;
            }

            var targets = new List<AircraftTargetDto>();
            foreach (var target in aircraft)
            {
                if (target == null)
                    return null;

                var keys = GetKeys(target.aircraftJsonKeys, target.aircraftJsonKey);
                if (target.hardpointIndices == null || target.hardpointIndices.Count == 0)
                {
                    Debug.LogError($"[Blueprinter] [{opId}] No hardpoints for '{string.Join(", ", keys)}'");
                    return null;
                }

                if (target.hardpointIndices.Exists(index => index < 0))
                {
                    Debug.LogError($"[Blueprinter] [{opId}] Invalid hardpoint for '{string.Join(", ", keys)}'");
                    return null;
                }

                foreach (var key in keys)
                {
                    if (!RequireValue(key, nameof(AircraftTarget.aircraftJsonKeys)))
                        return null;

                    targets.Add(new AircraftTargetDto
                    {
                        aircraftJsonKey = key,
                        hardpointIndices = target.hardpointIndices
                    });
                }
            }

            var payloads = new List<PayloadDto>();
            foreach (var key in GetKeys(weaponJsonKeys, weaponJsonKey))
            {
                if (!RequireValue(key, nameof(weaponJsonKeys)))
                    return null;

                payloads.Add(new PayloadDto
                {
                    weaponJsonKey = key,
                    aircraft = targets
                });
            }

            return payloads.ToArray();
        }

        private static IEnumerable<string> GetKeys(List<string> keys, string legacyKey)
        {
            if (keys != null && keys.Count > 0)
                return keys;

            return new[] { legacyKey };
        }
    }

    [CustomEditor(typeof(OpAddWeaponToHardpoint))]
    public class OpAddWeaponToHardpointEditor : UnityEditor.Editor
    {
        public override void OnInspectorGUI()
        {
            serializedObject.Update();

            var weapons = serializedObject.FindProperty("weaponJsonKeys");
            var legacyWeapon = serializedObject.FindProperty("weaponJsonKey");
            var aircraft = serializedObject.FindProperty("aircraft");
            var index = OpReferenceIndex.Load();

            MigrateKeys(weapons, legacyWeapon);
            DrawKeys(weapons, "Weapon", index?.Weapons, value => value);
            EditorGUILayout.Space();

            var removeIndex = -1;
            for (var aircraftIndex = 0; aircraftIndex < aircraft.arraySize; aircraftIndex++)
            {
                var target = aircraft.GetArrayElementAtIndex(aircraftIndex);
                var aircraftKeys = target.FindPropertyRelative("aircraftJsonKeys");
                var legacyAircraft = target.FindPropertyRelative("aircraftJsonKey");
                var hardpointIndices = target.FindPropertyRelative("hardpointIndices");

                MigrateKeys(aircraftKeys, legacyAircraft);

                EditorGUILayout.BeginHorizontal();
                target.isExpanded = EditorGUILayout.Foldout(target.isExpanded, $"Aircraft Target {aircraftIndex + 1}", true);
                if (GUILayout.Button("Remove", GUILayout.Width(70)))
                    removeIndex = aircraftIndex;
                EditorGUILayout.EndHorizontal();

                if (!target.isExpanded)
                    continue;

                EditorGUI.indentLevel++;
                DrawKeys(aircraftKeys, "Aircraft", index?.Aircraft, entry => entry.jsonKey);

                // Shared indices use the first aircraft as the named hardpoint reference.
                var referenceKey = aircraftKeys.arraySize > 0 ? aircraftKeys.GetArrayElementAtIndex(0).stringValue : string.Empty;
                var hardpointNames = index?.Aircraft.Find(entry => entry.jsonKey == referenceKey)?.hardpointNames;
                if (hardpointNames != null && hardpointNames.Count > 0)
                {
                    EditorGUILayout.LabelField($"Known Hardpoints ({referenceKey})", EditorStyles.boldLabel);
                    for (var hardpointIndex = 0; hardpointIndex < hardpointNames.Count; hardpointIndex++)
                    {
                        var selectedIndex = -1;
                        for (var i = 0; i < hardpointIndices.arraySize; i++)
                        {
                            if (hardpointIndices.GetArrayElementAtIndex(i).intValue != hardpointIndex)
                                continue;

                            selectedIndex = i;
                            break;
                        }

                        var selected = selectedIndex >= 0;
                        var next = EditorGUILayout.ToggleLeft(hardpointNames[hardpointIndex], selected);
                        if (next == selected)
                            continue;

                        if (next)
                            hardpointIndices.GetArrayElementAtIndex(hardpointIndices.arraySize++).intValue = hardpointIndex;
                        else
                            hardpointIndices.DeleteArrayElementAtIndex(selectedIndex);

                        var sortedIndices = new List<int>();
                        for (var i = 0; i < hardpointIndices.arraySize; i++)
                            sortedIndices.Add(hardpointIndices.GetArrayElementAtIndex(i).intValue);
                        sortedIndices.Sort();
                        for (var i = 0; i < sortedIndices.Count; i++)
                            hardpointIndices.GetArrayElementAtIndex(i).intValue = sortedIndices[i];
                    }
                }

                EditorGUILayout.PropertyField(hardpointIndices, new GUIContent("Hardpoint Indices"), true);
                EditorGUI.indentLevel--;
                EditorGUILayout.Space();
            }

            if (removeIndex >= 0)
                aircraft.DeleteArrayElementAtIndex(removeIndex);

            if (GUILayout.Button("Add Aircraft Target"))
            {
                var targetIndex = aircraft.arraySize;
                aircraft.arraySize++;
                var target = aircraft.GetArrayElementAtIndex(targetIndex);
                target.FindPropertyRelative("aircraftJsonKey").stringValue = string.Empty;
                target.FindPropertyRelative("aircraftJsonKeys").arraySize = 0;
                target.FindPropertyRelative("hardpointIndices").arraySize = 0;
                target.isExpanded = true;
            }

            serializedObject.ApplyModifiedProperties();
        }

        private static void MigrateKeys(SerializedProperty keys, SerializedProperty legacyKey)
        {
            // Migrate the old field when this asset is edited; unopened assets still build.
            if (!string.IsNullOrEmpty(legacyKey.stringValue))
            {
                if (keys.arraySize == 0)
                {
                    keys.arraySize = 1;
                    keys.GetArrayElementAtIndex(0).stringValue = legacyKey.stringValue;
                }

                legacyKey.stringValue = string.Empty;
            }
        }

        private static void DrawKeys<T>(SerializedProperty keys, string label, IList<T> entries, Func<T, string> getValue)
        {
            if (entries != null && entries.Count > 0)
            {
                var options = new string[entries.Count + 1];
                options[0] = "Select...";
                for (var i = 0; i < entries.Count; i++)
                    options[i + 1] = getValue(entries[i]);

                var selected = EditorGUILayout.Popup($"Add Known {label}", 0, options);
                if (selected > 0)
                {
                    var newIndex = keys.arraySize;
                    keys.arraySize++;
                    keys.GetArrayElementAtIndex(newIndex).stringValue = options[selected];
                    keys.isExpanded = true;
                }
            }

            EditorGUILayout.PropertyField(keys, new GUIContent($"{label} JSON Keys"), true);
        }
    }
}
