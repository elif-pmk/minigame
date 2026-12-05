using System;
using System.Collections.Generic;
using UnityEngine;

namespace MiniGames.Karakterler
{
    /// <summary>
    /// Keçe (kesme parça) karakter rig'i.
    /// Her uzuv parçası bir kemiktir (Transform); pivotu eklem noktasındadır ve parçalar
    /// hiyerarşik bağlıdır: Hips > Body > (Head, Kollar), Hips > Bacaklar.
    /// Böylece üst kol dönünce ön kol da onunla birlikte hareket eder, hiçbir uzuv gövdeden kopmaz.
    ///
    /// Taraf kuralı: R/L karakterin KENDİ sağı/solu. Karakter kameraya (-Z) baktığı için
    /// R uzuvları ekranın solunda (-X) durur. "Dışa açma" açısı için <see cref="OutwardSign"/> kullan.
    ///
    /// Bu bileşen Karakterler > Rig Prefab'larını Yeniden Oluştur menüsüyle otomatik kurulur.
    /// </summary>
    [DisallowMultipleComponent]
    public class FeltCharacterRig : MonoBehaviour
    {
        [Serializable]
        public class Limb
        {
            [Tooltip("Omuz / kalça kemiği (kol için üst kol ya da sadece el, bacak için uyluk ya da tüm bacak).")]
            public Transform upper;

            [Tooltip("Dirsek / diz kemiği (ön kol, baldır). Parça yoksa boş kalır.")]
            public Transform lower;

            [Tooltip("Ayak / çizme kemiği (sadece bacaklarda). Parça yoksa boş kalır.")]
            public Transform end;

            public bool IsEmpty => upper == null && lower == null && end == null;
        }

        [Serializable]
        public struct BoneGizmo
        {
            public Transform bone;
            public Vector3 localTip;
        }

        [Header("Kimlik")]
        public string characterId;
        public bool seated;

        [Header("Gövde Kemikleri")]
        public Transform hips;
        public Transform body;
        public Transform head;

        [Header("Kollar (karakterin kendi sağı / solu)")]
        public Limb armRight = new Limb();
        public Limb armLeft = new Limb();

        [Header("Bacaklar (karakterin kendi sağı / solu)")]
        public Limb legRight = new Limb();
        public Limb legLeft = new Limb();

        [Header("Sahne Görünümü")]
        [Tooltip("Kemikleri her zaman çiz. Kapalıysa sadece karakter (veya bir parçası) seçiliyken çizilir.")]
        public bool alwaysShowBones;
        public Color boneColor = new Color(1f, 0.55f, 0.1f, 0.9f);

        [SerializeField] private List<BoneGizmo> boneGizmos = new List<BoneGizmo>();

        public IReadOnlyList<BoneGizmo> BoneGizmos => boneGizmos;

        /// <summary>R kolu/bacağı için -1, L için +1: uzvu gövdeden dışa açan Z açısının işareti.</summary>
        public static float OutwardSign(bool rightSide)
        {
            return rightSide ? -1f : 1f;
        }

        public Limb GetArm(bool rightSide)
        {
            return rightSide ? armRight : armLeft;
        }

        public Limb GetLeg(bool rightSide)
        {
            return rightSide ? legRight : legLeft;
        }

        public bool HasLegs => !legRight.IsEmpty || !legLeft.IsEmpty;

        public void SetBoneGizmos(List<BoneGizmo> gizmos)
        {
            boneGizmos = gizmos ?? new List<BoneGizmo>();
        }

#if UNITY_EDITOR
        private void OnDrawGizmos()
        {
            if (!alwaysShowBones && !IsSelectionInside()) return;

            Gizmos.color = boneColor;
            for (int i = 0; i < boneGizmos.Count; i++)
            {
                Transform bone = boneGizmos[i].bone;
                if (bone == null) continue;

                Vector3 from = bone.position;
                Vector3 to = bone.TransformPoint(boneGizmos[i].localTip);
                Vector3 dir = to - from;
                float len = dir.magnitude;
                float jointRadius = Mathf.Max(0.012f, len * 0.07f);
                Gizmos.DrawWireSphere(from, jointRadius);
                if (len < 0.01f) continue;

                Vector3 side = Vector3.Cross(dir / len, bone.forward).normalized * len * 0.12f;
                Vector3 mid = from + dir * 0.22f;
                Gizmos.DrawLine(from, mid + side);
                Gizmos.DrawLine(from, mid - side);
                Gizmos.DrawLine(mid + side, to);
                Gizmos.DrawLine(mid - side, to);
            }
        }

        private bool IsSelectionInside()
        {
            Transform sel = UnityEditor.Selection.activeTransform;
            return sel != null && sel.IsChildOf(transform);
        }
#endif
    }
}
