using UnityEngine;

namespace MiniGames.Battlefield
{
    public enum TroopKind
    {
        Spear,      // azap / düşman piyadesi: mızrak
        Archer,     // okçu: yay
        Shield,     // düşman piyadesi: kalkan + kılıç
        Lancer,     // sipahi: atlı, mızrak
        HorseArcher // akıncı: atlı, sırtta yay
    }

    /// <summary>
    /// Askerlerin, çadırların, ağaçların, örtülü ölülerin low-poly ağları (önbellekli, bir kez kurulur).
    /// Asker alt ağları: 0 cüppe, 1 ten, 2 koyu (çizme, şalvar, sakal), 3 süs (börk, kuşak), 4 teçhizat (ahşap/metal), 5 at.
    /// Ağırlık merkezi ayakta; yüz +Z yönünde.
    /// </summary>
    public static class BattlefieldMeshes
    {
        public const int SubRobe = 0, SubSkin = 1, SubDark = 2, SubAccent = 3, SubGear = 4, SubHorse = 5;
        public const int SoldierSubmeshes = 6;

        private static Mesh _spear, _archer, _shield, _lancer, _horseArcher, _covered, _debris;

        public static Mesh Get(TroopKind kind)
        {
            switch (kind)
            {
                case TroopKind.Archer: return _archer != null ? _archer : (_archer = BuildFoot(1));
                case TroopKind.Shield: return _shield != null ? _shield : (_shield = BuildFoot(2));
                case TroopKind.Lancer: return _lancer != null ? _lancer : (_lancer = BuildRider(false));
                case TroopKind.HorseArcher: return _horseArcher != null ? _horseArcher : (_horseArcher = BuildRider(true));
                default: return _spear != null ? _spear : (_spear = BuildFoot(0));
            }
        }

        public static bool IsCavalry(TroopKind k)
        {
            return k == TroopKind.Lancer || k == TroopKind.HorseArcher;
        }

        private static Mesh BuildFoot(int weapon)
        {
            LowPolyBuilder b = new LowPolyBuilder(SoldierSubmeshes);
            Quaternion id = Quaternion.identity;
            // bacaklar + çizmeler
            b.Box(SubDark, new Vector3(-0.1f, 0.4f, 0f), new Vector3(0.14f, 0.72f, 0.16f));
            b.Box(SubDark, new Vector3(0.1f, 0.4f, 0f), new Vector3(0.14f, 0.72f, 0.16f));
            b.Box(SubDark, new Vector3(-0.1f, 0.06f, 0.03f), new Vector3(0.15f, 0.12f, 0.24f));
            b.Box(SubDark, new Vector3(0.1f, 0.06f, 0.03f), new Vector3(0.15f, 0.12f, 0.24f));
            // etek + gövde + kuşak
            b.Prism(SubRobe, new Vector3(0f, 0.5f, 0f), 0.27f, 0.22f, 0.46f, 6, id, 30f);
            b.Prism(SubRobe, new Vector3(0f, 0.96f, 0f), 0.22f, 0.19f, 0.48f, 6, id, 30f);
            b.Prism(SubAccent, new Vector3(0f, 0.92f, 0f), 0.228f, 0.228f, 0.1f, 6, id, 30f);
            // kollar + eller
            b.Box(SubRobe, new Vector3(-0.27f, 1.13f, 0.03f), new Vector3(0.11f, 0.48f, 0.12f), Quaternion.Euler(-10f, 0f, -6f));
            b.Box(SubRobe, new Vector3(0.27f, 1.13f, 0.03f), new Vector3(0.11f, 0.48f, 0.12f), Quaternion.Euler(-10f, 0f, 6f));
            b.Box(SubSkin, new Vector3(-0.3f, 0.87f, 0.08f), new Vector3(0.09f, 0.09f, 0.09f));
            b.Box(SubSkin, new Vector3(0.3f, 0.87f, 0.08f), new Vector3(0.09f, 0.09f, 0.09f));
            // baş, sakal, börk
            b.Box(SubSkin, new Vector3(0f, 1.6f, 0f), new Vector3(0.2f, 0.24f, 0.22f));
            b.Box(SubDark, new Vector3(0f, 1.52f, 0.1f), new Vector3(0.17f, 0.1f, 0.05f));
            if (weapon == 1) b.Prism(SubAccent, new Vector3(0f, 1.69f, 0f), 0.15f, 0.12f, 0.13f, 7, id); // sarık
            else b.Prism(SubAccent, new Vector3(0f, 1.69f, -0.01f), 0.125f, 0.09f, 0.3f, 6, Quaternion.Euler(-8f, 0f, 0f)); // börk

            switch (weapon)
            {
                case 0: // mızrak (sağ elde, dik)
                    b.Box(SubGear, new Vector3(0.31f, 1.3f, 0.1f), new Vector3(0.04f, 2.6f, 0.04f));
                    b.Prism(SubGear, new Vector3(0.31f, 2.6f, 0.1f), 0.04f, 0f, 0.22f, 4);
                    break;
                case 1: // yay (sol elde) + sadak
                    b.Box(SubGear, new Vector3(-0.33f, 1.1f, 0.14f), new Vector3(0.035f, 0.5f, 0.035f));
                    b.Box(SubGear, new Vector3(-0.33f, 1.45f, 0.08f), new Vector3(0.035f, 0.32f, 0.035f), Quaternion.Euler(-28f, 0f, 0f));
                    b.Box(SubGear, new Vector3(-0.33f, 0.75f, 0.08f), new Vector3(0.035f, 0.32f, 0.035f), Quaternion.Euler(28f, 0f, 0f));
                    b.Box(SubDark, new Vector3(0.12f, 1.12f, -0.17f), new Vector3(0.12f, 0.5f, 0.1f), Quaternion.Euler(0f, 0f, -18f));
                    break;
                default: // kalkan + kılıç
                    b.Prism(SubGear, new Vector3(-0.34f, 1.0f, 0.13f), 0.27f, 0.27f, 0.05f, 8, Quaternion.Euler(90f, 0f, 0f));
                    b.Box(SubGear, new Vector3(0.32f, 0.95f, 0.22f), new Vector3(0.04f, 0.04f, 0.7f), Quaternion.Euler(-30f, 0f, 0f));
                    break;
            }
            return b.Build("BF_FootSoldier_" + weapon);
        }

        private static Mesh BuildRider(bool horseArcher)
        {
            LowPolyBuilder b = new LowPolyBuilder(SoldierSubmeshes);
            AddHorse(b, Vector3.zero);
            Quaternion id = Quaternion.identity;
            // eyer örtüsü
            b.Box(SubAccent, new Vector3(0f, 1.5f, -0.05f), new Vector3(0.6f, 0.06f, 0.62f));
            // binici: uyluk (yanlara), baldır (aşağı), gövde, kollar, baş
            b.Box(SubDark, new Vector3(-0.24f, 1.48f, 0.08f), new Vector3(0.13f, 0.14f, 0.42f), Quaternion.Euler(0f, 0f, -20f));
            b.Box(SubDark, new Vector3(0.24f, 1.48f, 0.08f), new Vector3(0.13f, 0.14f, 0.42f), Quaternion.Euler(0f, 0f, 20f));
            b.Box(SubDark, new Vector3(-0.3f, 1.18f, 0.2f), new Vector3(0.11f, 0.5f, 0.12f));
            b.Box(SubDark, new Vector3(0.3f, 1.18f, 0.2f), new Vector3(0.11f, 0.5f, 0.12f));
            b.Prism(SubRobe, new Vector3(0f, 1.52f, -0.04f), 0.24f, 0.2f, 0.62f, 6, id, 30f);
            b.Prism(SubAccent, new Vector3(0f, 1.62f, -0.04f), 0.235f, 0.235f, 0.09f, 6, id, 30f);
            b.Box(SubRobe, new Vector3(-0.26f, 1.86f, 0.08f), new Vector3(0.1f, 0.42f, 0.11f), Quaternion.Euler(-35f, 0f, -8f));
            b.Box(SubRobe, new Vector3(0.26f, 1.86f, 0.08f), new Vector3(0.1f, 0.42f, 0.11f), Quaternion.Euler(-35f, 0f, 8f));
            b.Box(SubSkin, new Vector3(0f, 2.3f, -0.02f), new Vector3(0.2f, 0.24f, 0.22f));
            b.Box(SubDark, new Vector3(0f, 2.22f, 0.08f), new Vector3(0.17f, 0.1f, 0.05f));
            if (horseArcher)
            {
                b.Prism(SubAccent, new Vector3(0f, 2.4f, -0.02f), 0.13f, 0.1f, 0.24f, 6); // börk
                // sırtta yay ve sadak
                b.Box(SubGear, new Vector3(0.05f, 1.95f, -0.22f), new Vector3(0.035f, 0.9f, 0.035f), Quaternion.Euler(0f, 0f, 40f));
                b.Box(SubDark, new Vector3(-0.14f, 1.9f, -0.22f), new Vector3(0.12f, 0.45f, 0.1f), Quaternion.Euler(0f, 0f, -20f));
            }
            else
            {
                // miğfer (sivri) + mızrak
                b.Prism(SubGear, new Vector3(0f, 2.4f, -0.02f), 0.13f, 0f, 0.26f, 6);
                b.Box(SubGear, new Vector3(0.34f, 2.15f, 0.25f), new Vector3(0.04f, 0.04f, 3.0f), Quaternion.Euler(-62f, 0f, 0f));
            }
            return b.Build(horseArcher ? "BF_HorseArcher" : "BF_Lancer");
        }

        /// <summary>Atı ekler (ayak tabanı = origin.y). Alt ağ: at = SubHorse, yele/kuyruk/toynak = SubDark.</summary>
        public static void AddHorse(LowPolyBuilder b, Vector3 o)
        {
            b.Box(SubHorse, o + new Vector3(0f, 1.2f, 0f), new Vector3(0.5f, 0.56f, 1.45f));
            b.Box(SubHorse, o + new Vector3(0f, 1.24f, 0.7f), new Vector3(0.46f, 0.5f, 0.34f));
            b.Box(SubHorse, o + new Vector3(0f, 1.6f, 0.9f), new Vector3(0.24f, 0.7f, 0.3f), Quaternion.Euler(38f, 0f, 0f));
            b.Box(SubHorse, o + new Vector3(0f, 1.86f, 1.22f), new Vector3(0.2f, 0.22f, 0.52f), Quaternion.Euler(28f, 0f, 0f));
            b.Box(SubDark, o + new Vector3(0f, 1.78f, 0.82f), new Vector3(0.06f, 0.62f, 0.12f), Quaternion.Euler(38f, 0f, 0f));
            b.Box(SubDark, o + new Vector3(0f, 1.12f, -0.82f), new Vector3(0.08f, 0.55f, 0.1f), Quaternion.Euler(-25f, 0f, 0f));
            for (int i = 0; i < 4; i++)
            {
                float x = (i % 2 == 0) ? -0.16f : 0.16f;
                float z = (i < 2) ? 0.55f : -0.52f;
                b.Box(SubHorse, o + new Vector3(x, 0.5f, z), new Vector3(0.12f, 0.92f, 0.14f));
                b.Box(SubDark, o + new Vector3(x, 0.05f, z + 0.01f), new Vector3(0.14f, 0.1f, 0.16f));
            }
        }

        /// <summary>Örtülü ölü: kaba kumaşla örtülmüş uzun tümsek (tek alt ağ). Kan, yara yok.</summary>
        public static Mesh Covered()
        {
            if (_covered != null) return _covered;
            LowPolyBuilder b = new LowPolyBuilder(1);
            b.Box(0, new Vector3(0f, 0.11f, 0f), new Vector3(0.62f, 0.22f, 1.7f));
            b.Box(0, new Vector3(0f, 0.2f, -0.05f), new Vector3(0.48f, 0.1f, 1.3f));
            b.Box(0, new Vector3(0f, 0.18f, 0.72f), new Vector3(0.3f, 0.14f, 0.26f));
            b.Box(0, new Vector3(-0.05f, 0.025f, 0f), new Vector3(0.9f, 0.05f, 1.95f), Quaternion.Euler(0f, 4f, 0f));
            _covered = b.Build("BF_Covered");
            return _covered;
        }

        /// <summary>Yerde kırık mızraklar, düşmüş kalkanlar (0 ahşap, 1 metal/kalkan).</summary>
        public static Mesh Debris()
        {
            if (_debris != null) return _debris;
            LowPolyBuilder b = new LowPolyBuilder(2);
            b.Box(0, new Vector3(0f, 0.03f, 0f), new Vector3(0.05f, 0.05f, 1.6f), Quaternion.Euler(0f, 20f, 0f));
            b.Box(0, new Vector3(0.35f, 0.03f, 0.5f), new Vector3(0.05f, 0.05f, 0.9f), Quaternion.Euler(0f, -50f, 0f));
            b.Prism(1, new Vector3(-0.4f, 0f, -0.3f), 0.27f, 0.27f, 0.05f, 8);
            _debris = b.Build("BF_Debris");
            return _debris;
        }

        // ------------------------------------------------------------------
        // Sahne parçaları (birleştirilmiş statik ağlar)
        // ------------------------------------------------------------------

        /// <summary>Ağaç (0 gövde, 1 koyu yaprak, 2 açık yaprak).</summary>
        public static void AddTree(LowPolyBuilder b, Vector3 g, float s, float seed)
        {
            float lean = Mathf.Sin(seed * 7.1f) * 4f;
            Quaternion r = Quaternion.Euler(lean, seed * 57f, 0f);
            b.Prism(0, g + Vector3.down * 0.2f, 0.22f * s, 0.15f * s, 2.4f * s, 5, r);
            int kind = Mathf.FloorToInt(Mathf.Abs(Mathf.Sin(seed * 13.3f)) * 3f);
            if (kind == 0)
            {
                // kavak benzeri uzun
                b.Prism(1, g + r * new Vector3(0f, 1.6f * s, 0f), 1.0f * s, 0f, 5.4f * s, 6, r, seed * 40f);
            }
            else
            {
                // yuvarlak taçlı meşe
                b.Octa(1, g + r * new Vector3(0f, 3.2f * s, 0f), new Vector3(1.9f, 1.5f, 1.9f) * s);
                b.Octa(2, g + r * new Vector3(0.6f * s, 3.9f * s, 0.3f * s), new Vector3(1.3f, 1.1f, 1.3f) * s);
            }
        }

        /// <summary>Çadır (0 bez, 1 kenar şeridi, 2 direk).</summary>
        public static void AddTent(LowPolyBuilder b, Vector3 g, float s, float yaw)
        {
            Quaternion r = Quaternion.Euler(0f, yaw, 0f);
            b.Prism(0, g, 2.3f * s, 2.0f * s, 1.3f * s, 10, r);
            b.Prism(0, g + Vector3.up * 1.3f * s, 2.0f * s, 0f, 1.5f * s, 10, r);
            b.Prism(1, g + Vector3.up * 1.15f * s, 2.06f * s, 2.06f * s, 0.18f * s, 10, r);
            b.Prism(2, g + Vector3.up * 2.75f * s, 0.05f, 0.05f, 0.7f * s, 4, r);
        }

        /// <summary>Köy evi (0 duvar, 1 çatı, 2 ahşap).</summary>
        public static void AddHouse(LowPolyBuilder b, Vector3 g, float yaw, float w, float d, float h)
        {
            Quaternion r = Quaternion.Euler(0f, yaw, 0f);
            Vector3 c = g + Vector3.up * (h * 0.5f);
            b.Box(0, c, new Vector3(w, h, d), r);
            // kırma çatı
            float rh = h * 0.5f;
            Vector3 top = g + Vector3.up * (h + rh);
            Vector3 e0 = g + r * new Vector3(-w * 0.55f, h, -d * 0.55f);
            Vector3 e1 = g + r * new Vector3(w * 0.55f, h, -d * 0.55f);
            Vector3 e2 = g + r * new Vector3(w * 0.55f, h, d * 0.55f);
            Vector3 e3 = g + r * new Vector3(-w * 0.55f, h, d * 0.55f);
            Vector3 rc = g + Vector3.up * (h + rh * 0.4f);
            Vector3 ridgeA = top + r * new Vector3(-w * 0.2f, 0f, 0f);
            Vector3 ridgeB = top + r * new Vector3(w * 0.2f, 0f, 0f);
            b.QuadC(1, e0, e1, ridgeB, ridgeA, rc);
            b.QuadC(1, e3, e2, ridgeB, ridgeA, rc);
            b.TriC(1, e0, e3, ridgeA, rc);
            b.TriC(1, e1, e2, ridgeB, rc);
            b.Tri(1, e0, e1, e2, Vector3.down);
            b.Tri(1, e0, e2, e3, Vector3.down);
            // kapı
            b.Box(2, g + r * new Vector3(0f, 0.8f, d * 0.5f + 0.02f), new Vector3(0.8f, 1.6f, 0.06f), r);
        }
    }
}
