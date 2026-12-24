using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace Blueprinter
{
    public static class OpBuilder
    {
        [Serializable]
        private class EncyclopediaPayload
        {
            public AssetRef[] entries;
        }

        private static readonly string[] EncyclopediaTypeNames =
        {
            "AircraftDefinition",
            "VehicleDefinition",
            "MissileDefinition",
            "BuildingDefinition",
            "ShipDefinition",
            "SceneryDefinition",
            "UnitDefinition",
            "WeaponMount"
        };

        public static bool Build(string[] modAssetPaths, PatchManifest manifest)
        {
            var targets = new HashSet<string>(StringComparer.Ordinal);
            var replacements = new HashSet<GameObject>();
            foreach (var path in modAssetPaths)
            {
                var op = AssetDatabase.LoadAssetAtPath<OpCore>(path);
                if (op == null)
                    continue;

                if (op.IsEmpty)
                {
                    Debug.LogWarning($"[Blueprinter] [{op.opId}] No entries, skipping");
                    continue;
                }

                var payload = op.BuildPayload();
                if (payload == null)
                    return false;

                if (op is OpReplaceUnitPrefab swap && (!targets.Add(swap.targetJsonKey) || !replacements.Add(swap.replacementPrefab) || Array.IndexOf(modAssetPaths, AssetDatabase.GetAssetPath(swap.replacementPrefab)) < 0))
                {
                    Debug.LogError($"[Blueprinter] {path} requires a unique target and a unique replacement prefab in this mod");
                    return false;
                }

                // An op can return multiple payloads to emit multiple manifest entries.
                var payloads = payload as object[];
                if (payloads == null)
                    payloads = new[] { payload };

                foreach (var entry in payloads)
                {
                    manifest.Ops.Add(new Op
                    {
                        opId = op.opId,
                        payloadJson = JsonUtility.ToJson(entry)
                    });
                }
            }

            var encyclopediaEntries = BuildEncyclopediaEntries(modAssetPaths, targets, replacements);
            if (encyclopediaEntries == null)
                return false;
            if (encyclopediaEntries.Count == 0)
                return true;

            manifest.Ops.Add(new Op
            {
                opId = "OpAddToEncyclopedia",
                payloadJson = JsonUtility.ToJson(new EncyclopediaPayload
                {
                    entries = encyclopediaEntries.ToArray()
                })
            });
            return true;
        }

        private static List<AssetRef> BuildEncyclopediaEntries(IEnumerable<string> modAssetPaths, HashSet<string> targets, HashSet<GameObject> replacements)
        {
            var entries = new List<AssetRef>();

            foreach (var path in modAssetPaths)
            {
                foreach (var asset in AssetDatabase.LoadAllAssetsAtPath(path))
                {
                    if (asset == null || Array.IndexOf(EncyclopediaTypeNames, asset.GetType().Name) < 0)
                        continue;

                    if (targets.Count > 0 && asset.GetType().Name != "WeaponMount")
                    {
                        using var definition = new SerializedObject(asset);
                        if (targets.Contains(definition.FindProperty("jsonKey")?.stringValue) || replacements.Contains(definition.FindProperty("unitPrefab")?.objectReferenceValue as GameObject))
                        {
                            Debug.LogError($"[Blueprinter] {path} registers a replacement key or prefab as a new unit. Remove the duplicate definition.");
                            return null;
                        }
                    }

                    entries.Add(BlueprinterAssets.CreateAssetRef(asset));
                }
            }

            return entries;
        }
    }
}
