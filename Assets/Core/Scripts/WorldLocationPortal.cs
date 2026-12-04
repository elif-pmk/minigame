using System;
using System.Collections.Generic;
using UnityEngine;

namespace Game.Core
{
    /// <summary>
    /// Ana Dünya veya Rüya Alemi'ndeki bir mini-game (veya alem geçişi) lokasyonunu temsil eden 3D işaretçi.
    /// </summary>
    public class WorldLocationPortal : MonoBehaviour
    {
        public string LocationId;
        public string DisplayName;
        public string Description;
        public string OwnerName;
        public string TargetSceneName;
        public bool IsRealmTransition;
        public float InteractRadius = 3.4f;

        private Transform _floatingOrb;
        private Vector3 _orbBasePos;

        public static WorldLocationPortal Create(
            Transform parent,
            string id,
            string displayName,
            string description,
            string ownerName,
            string targetSceneName,
            Vector3 position,
            Color accentColor,
            float interactRadius,
            bool isRealmTransition)
        {
            GameObject go = new GameObject("Location_" + id);
            go.transform.SetParent(parent, false);
            go.transform.position = position;

            WorldLocationPortal portal = go.AddComponent<WorldLocationPortal>();
            portal.LocationId = id;
            portal.DisplayName = displayName;
            portal.Description = description;
            portal.OwnerName = ownerName;
            portal.TargetSceneName = targetSceneName;
            portal.InteractRadius = Mathf.Max(2.2f, interactRadius);
            portal.IsRealmTransition = isRealmTransition;
            portal.BuildVisual(accentColor, isRealmTransition);
            return portal;
        }

        private void BuildVisual(Color accentColor, bool isRealmTransition)
        {
            Material baseStone = TrainingVisualUtils.CreateMaterial(
                isRealmTransition ? new Color(0.24f, 0.20f, 0.36f) : new Color(0.42f, 0.44f, 0.46f),
                0.28f);
            Material accentMat = TrainingVisualUtils.CreateMaterial(
                accentColor,
                0.55f,
                0.2f,
                accentColor * 0.45f);

            // Zemin halkası
            TrainingVisualUtils.CreatePart("Pad", PrimitiveType.Cylinder, transform,
                new Vector3(0f, 0.08f, 0f), Vector3.zero, new Vector3(3.4f, 0.08f, 3.4f), baseStone);

            // İki yan sütun ve üst kemer
            TrainingVisualUtils.CreatePart("Pillar_L", PrimitiveType.Cylinder, transform,
                new Vector3(-1.45f, 1.85f, 0f), Vector3.zero, new Vector3(0.32f, 1.85f, 0.32f), baseStone);
            TrainingVisualUtils.CreatePart("Pillar_R", PrimitiveType.Cylinder, transform,
                new Vector3(1.45f, 1.85f, 0f), Vector3.zero, new Vector3(0.32f, 1.85f, 0.32f), baseStone);
            TrainingVisualUtils.CreatePart("ArchTop", PrimitiveType.Cube, transform,
                new Vector3(0f, 3.65f, 0f), Vector3.zero, new Vector3(3.6f, 0.38f, 0.50f), accentMat);

            // Ortada süzülen işaretçi küre / kristal
            GameObject orb = TrainingVisualUtils.CreatePart("FloatingMarker", PrimitiveType.Sphere, transform,
                new Vector3(0f, 2.15f, 0f), Vector3.zero,
                isRealmTransition ? new Vector3(0.85f, 1.25f, 0.85f) : new Vector3(0.65f, 0.65f, 0.65f),
                accentMat);
            _floatingOrb = orb.transform;
            _orbBasePos = _floatingOrb.localPosition;
        }

        private void Update()
        {
            if (_floatingOrb == null) return;
            float bob = Mathf.Sin(Time.time * 2.4f + transform.position.x * 0.2f) * 0.22f;
            _floatingOrb.localPosition = _orbBasePos + new Vector3(0f, bob, 0f);
            _floatingOrb.Rotate(Vector3.up, 42f * Time.deltaTime, Space.Self);
        }
    }

    /// <summary>
    /// Tüm Resources/MiniGames/ klasörlerindeki MiniGameDefinition asset'lerini otomatik keşfeder.
    /// </summary>
    public static class MiniGameRegistry
    {
        public static List<MiniGameDefinition> LoadForRealm(MiniGameRealm realm)
        {
            MiniGameDefinition[] all = Resources.LoadAll<MiniGameDefinition>("MiniGames");
            List<MiniGameDefinition> result = new List<MiniGameDefinition>();
            if (all != null)
            {
                for (int i = 0; i < all.Length; i++)
                {
                    if (all[i] != null && all[i].realm == realm)
                    {
                        result.Add(all[i]);
                    }
                }
            }
            result.Sort((a, b) => string.Compare(a.miniGameId, b.miniGameId, StringComparison.Ordinal));
            return result;
        }
    }
}
