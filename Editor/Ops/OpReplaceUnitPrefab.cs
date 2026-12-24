using System;
using UnityEditor;
using UnityEngine;

namespace Blueprinter
{
    [CreateAssetMenu(menuName = "Blueprinter/OpReplaceUnitPrefab", fileName = "OpReplaceUnitPrefab")]
    public sealed class OpReplaceUnitPrefab : OpCore
    {
        public string targetJsonKey;
        public GameObject replacementPrefab;
        [Tooltip("Tiebreaker for multiple mods that patch the same prefab, highest priority wins. If there's a tie, it's then done by bundle ordinal.")]
        public int priority;
        [Tooltip("exact name of the original runtime prefab, WITHOUT _PLACEHOLDER SUFFIX. (e.g. Fighter1 for the Revoker.)")]
        public string expectedPrefabName;

        public override string opId => "OpReplaceUnitPrefab";

        [Serializable]
        private class Payload
        {
            public string targetJsonKey;
            public AssetRef replacementPrefab;
            public int priority;
            public string expectedPrefabName;
        }

        public override object BuildPayload()
        {
            if (!RequireValue(targetJsonKey, nameof(targetJsonKey)))
                return null;

            var reference = RequireModAsset(replacementPrefab, nameof(replacementPrefab), nameof(GameObject));
            if (reference == null)
                return null;

            bool unit = false, identity = false;
            foreach (var component in replacementPrefab.GetComponents<Component>())
            {
                if (!component)
                    continue;

                identity |= component.GetType().FullName == "Mirage.NetworkIdentity";
                for (var type = component.GetType(); type != null; type = type.BaseType)
                    unit |= type.FullName == "Unit";
            }

            if (!unit || !identity || !AssetDatabase.IsMainAsset(replacementPrefab) || !reference.locator.EndsWith(".prefab", StringComparison.OrdinalIgnoreCase))
            {
                Debug.LogError($"[Blueprinter] [{opId}] Select a prefab with Unit and Mirage.NetworkIdentity on its root", this);
                return null;
            }

            return new Payload { targetJsonKey = targetJsonKey, replacementPrefab = reference, priority = priority, expectedPrefabName = expectedPrefabName };
        }
    }

    [CustomEditor(typeof(OpReplaceUnitPrefab))]
    public sealed class OpReplaceUnitPrefabEditor : UnityEditor.Editor
    {
        public override void OnInspectorGUI()
        {
            serializedObject.Update();
            var key = serializedObject.FindProperty("targetJsonKey");
            var index = OpReferenceIndex.Load();
            OpReferenceIndex.DrawEntries("Known Unit", key, index?.Units, value => value);
            EditorGUILayout.PropertyField(key, new GUIContent("Target JSON Key"));
            EditorGUILayout.PropertyField(serializedObject.FindProperty("replacementPrefab"));
            EditorGUILayout.PropertyField(serializedObject.FindProperty("priority"));
            EditorGUILayout.PropertyField(serializedObject.FindProperty("expectedPrefabName"));
            EditorGUILayout.HelpBox("Keep the original unit definition and only provide the replacement prefab and its dependencies. Afterwards, refresh the reference index to update the unit list.", MessageType.Info);
            serializedObject.ApplyModifiedProperties();
        }
    }
}
