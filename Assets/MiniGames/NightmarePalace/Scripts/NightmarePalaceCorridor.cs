using System.Collections.Generic;
using UnityEngine;

namespace MiniGames.NightmarePalace
{
    /// <summary>
    /// Güvenli alan (oda, dua köşesi, avlu ya da girişteki ışıklı daire).
    /// Merkezden koridora doğru olan eksene göre dikdörtgen içerme testi yapar.
    /// </summary>
    public class NightmarePalaceSafeArea
    {
        public string Name;
        public Vector3 Center;
        /// <summary>Oda merkezinden koridora doğru yatay birim vektör.</summary>
        public Vector3 Axis = Vector3.forward;
        public float HalfAlong = 3f;
        public float HalfAcross = 2.85f;
        /// <summary>Yaratığın kapı önünde duracağı koridor merkez çizgisi noktası.</summary>
        public Vector3 DoorPoint;
        /// <summary>İçerme testi yoksa (avlu, ışıklı daire) true.</summary>
        public bool NoBox;

        public bool Contains(Vector3 p)
        {
            if (NoBox) return false;
            Vector3 d = p - Center;
            d.y = 0f;
            float a = Vector3.Dot(d, Axis);
            Vector3 across = new Vector3(Axis.z, 0f, -Axis.x);
            float c = Vector3.Dot(d, across);
            return Mathf.Abs(a) <= HalfAlong && Mathf.Abs(c) <= HalfAcross;
        }
    }

    /// <summary>
    /// L şeklindeki koridorun düz çizgi modeli: kol A (girişten köşeye) ve kol B (köşeden çıkışa).
    /// Yönler işaretçilerden hesaplanır (FBX dönüşünden bağımsız). Yaratık daima merkez çizgisi üzerinde yürür;
    /// iki kol arasında geçerken köşe noktasından döner. Oyuncu koridor şeridi dışındaysa güvendedir.
    /// </summary>
    public class NightmarePalaceCorridor
    {
        public const float HalfWidth = 1.5f;

        public Vector3 Corner { get; private set; }
        public Vector3 DirA { get; private set; }
        public Vector3 DirB { get; private set; }

        private readonly float _aMin;
        private readonly float _aMax;
        private readonly float _bMin;
        private readonly float _bMax;
        private readonly float _spiderAMin;
        private readonly float _spiderBMax;
        private readonly float _groundY;

        public readonly List<NightmarePalaceSafeArea> Rooms = new List<NightmarePalaceSafeArea>();
        public NightmarePalaceSafeArea Courtyard;
        public NightmarePalaceSafeArea SafeCircle;
        public float SafeRadius = 1.35f;

        private readonly NightmarePalaceSafeArea _unknownArea = new NightmarePalaceSafeArea { Name = "Unknown", NoBox = true };

        /// <param name="p01">Kol A üzerindeki ilk devriye noktası.</param>
        /// <param name="p03">Kol A üzerindeki son devriye noktası.</param>
        /// <param name="p04">Kol B üzerindeki ilk devriye noktası.</param>
        /// <param name="p06">Kol B üzerindeki son devriye noktası.</param>
        /// <param name="cornerHint">Kollar paralel çıkarsa kullanılacak köşe (MK_SpiderStart).</param>
        /// <param name="entrance">Giriş (MK_PlayerSpawn).</param>
        /// <param name="exit">Çıkış (MK_Exit).</param>
        /// <param name="safeCenter">Işıklı daire (MK_SafeZone).</param>
        /// <param name="safeKeepOut">Yaratığın ışıklı daireye en fazla yaklaşabileceği mesafe (kol boyunca).</param>
        public NightmarePalaceCorridor(Vector3 p01, Vector3 p03, Vector3 p04, Vector3 p06, Vector3 cornerHint,
            Vector3 entrance, Vector3 exit, Vector3 safeCenter, float safeKeepOut)
        {
            _groundY = p01.y;
            DirA = SafeDir(Flat(p03 - p01), Vector3.forward);
            DirB = SafeDir(Flat(p06 - p04), Vector3.right);

            float denom = Cross2(DirA, DirB);
            Vector3 corner;
            if (Mathf.Abs(denom) < 0.2f)
            {
                corner = cornerHint;
            }
            else
            {
                float t = Cross2(Flat(p04 - p01), DirB) / denom;
                corner = p01 + DirA * t;
            }
            corner.y = _groundY;
            Corner = corner;

            _aMin = AlongA(entrance) - 1.2f;
            _aMax = HalfWidth;
            _bMin = -HalfWidth;
            _bMax = Mathf.Max(2f, AlongB(exit) + 0.6f);

            _spiderAMin = Mathf.Min(-1f, AlongA(safeCenter) + safeKeepOut);
            _spiderBMax = Mathf.Max(1f, AlongB(exit) - 1.3f);

            SafeCircle = new NightmarePalaceSafeArea
            {
                Name = "SafeZone",
                Center = new Vector3(safeCenter.x, _groundY, safeCenter.z),
                NoBox = true
            };
            SafeCircle.DoorPoint = ProjectSpider(safeCenter);
        }

        // ------------------------------------------------------------------
        // Temel geometri
        // ------------------------------------------------------------------

        public float AlongA(Vector3 p) => Vector3.Dot(Flat(p - Corner), DirA);
        public float AlongB(Vector3 p) => Vector3.Dot(Flat(p - Corner), DirB);
        private float LatA(Vector3 p) => Vector3.Dot(Flat(p - Corner), new Vector3(DirA.z, 0f, -DirA.x));
        private float LatB(Vector3 p) => Vector3.Dot(Flat(p - Corner), new Vector3(DirB.z, 0f, -DirB.x));

        public Vector3 PointA(float t) => Corner + DirA * t;
        public Vector3 PointB(float t) => Corner + DirB * t;

        public bool IsInCorridor(Vector3 p)
        {
            const float w = HalfWidth + 0.05f;
            float a = AlongA(p);
            if (a >= _aMin && a <= _aMax && Mathf.Abs(LatA(p)) <= w) return true;
            float b = AlongB(p);
            return b >= _bMin && b <= _bMax && Mathf.Abs(LatB(p)) <= w;
        }

        /// <summary>Noktanın yaratığın yürüyebildiği merkez çizgisi üzerindeki en yakın izdüşümü.</summary>
        public Vector3 ProjectSpider(Vector3 p)
        {
            Vector3 pa = PointA(Mathf.Clamp(AlongA(p), _spiderAMin, 0f));
            Vector3 pb = PointB(Mathf.Clamp(AlongB(p), 0f, _spiderBMax));
            return FlatDistance(p, pa) <= FlatDistance(p, pb) ? pa : pb;
        }

        /// <summary>Tüm koridor şeridi (yaratık sınırı olmadan) üzerindeki en yakın merkez çizgisi noktası.</summary>
        public Vector3 ProjectCorridor(Vector3 p)
        {
            Vector3 pa = PointA(Mathf.Clamp(AlongA(p), _aMin, _aMax));
            Vector3 pb = PointB(Mathf.Clamp(AlongB(p), _bMin, _bMax));
            return FlatDistance(p, pa) <= FlatDistance(p, pb) ? pa : pb;
        }

        /// <summary>0 = kol A, 1 = kol B, -1 = köşede (iki kola da yakın).</summary>
        public int SpiderLegOf(Vector3 p)
        {
            float da = FlatDistance(p, PointA(Mathf.Clamp(AlongA(p), _spiderAMin, 0f)));
            float db = FlatDistance(p, PointB(Mathf.Clamp(AlongB(p), 0f, _spiderBMax)));
            if (da < 0.3f && db < 0.3f) return -1;
            return da <= db ? 0 : 1;
        }

        /// <summary>Yaratığın bir sonraki ara hedefi: farklı kollardaysa önce köşe.</summary>
        public Vector3 NextNavPoint(Vector3 from, Vector3 to)
        {
            int lf = SpiderLegOf(from);
            int lt = SpiderLegOf(to);
            if (lf < 0 || lt < 0 || lf == lt) return to;
            return Corner;
        }

        // ------------------------------------------------------------------
        // Güvenli alanlar
        // ------------------------------------------------------------------

        public NightmarePalaceSafeArea AddRoom(string name, Vector3 center, float halfAlong, float halfAcross)
        {
            Vector3 onCorr = ProjectCorridor(center);
            Vector3 v = Flat(onCorr - center);
            Vector3 axis;
            float dA = Vector3.Dot(v, DirA);
            float dB = Vector3.Dot(v, DirB);
            if (Mathf.Abs(dA) >= Mathf.Abs(dB)) axis = DirA * Mathf.Sign(dA == 0f ? 1f : dA);
            else axis = DirB * Mathf.Sign(dB == 0f ? 1f : dB);

            NightmarePalaceSafeArea area = new NightmarePalaceSafeArea
            {
                Name = name,
                Center = new Vector3(center.x, _groundY, center.z),
                Axis = axis,
                HalfAlong = halfAlong,
                HalfAcross = halfAcross,
                DoorPoint = ProjectSpider(center)
            };
            Rooms.Add(area);
            return area;
        }

        public void SetCourtyard(Vector3 point)
        {
            Courtyard = new NightmarePalaceSafeArea
            {
                Name = "Courtyard",
                Center = new Vector3(point.x, _groundY, point.z),
                NoBox = true,
                DoorPoint = ProjectSpider(point)
            };
        }

        public bool InSafeCircle(Vector3 p)
        {
            return FlatDistance(p, SafeCircle.Center) <= SafeRadius;
        }

        public bool IsSafe(Vector3 p)
        {
            return InSafeCircle(p) || !IsInCorridor(p);
        }

        /// <summary>Oyuncunun içinde bulunduğu güvenli alan; koridordaysa (daire dışında) null.</summary>
        public NightmarePalaceSafeArea FindArea(Vector3 p)
        {
            if (InSafeCircle(p)) return SafeCircle;
            for (int i = 0; i < Rooms.Count; i++)
            {
                if (Rooms[i].Contains(p)) return Rooms[i];
            }
            if (!IsInCorridor(p))
            {
                if (Courtyard != null) return Courtyard;
                _unknownArea.Center = new Vector3(p.x, _groundY, p.z);
                _unknownArea.DoorPoint = ProjectSpider(p);
                return _unknownArea;
            }
            return null;
        }

        // ------------------------------------------------------------------
        // Yardımcılar
        // ------------------------------------------------------------------

        public static Vector3 Flat(Vector3 v)
        {
            v.y = 0f;
            return v;
        }

        public static float FlatDistance(Vector3 a, Vector3 b)
        {
            float dx = a.x - b.x;
            float dz = a.z - b.z;
            return Mathf.Sqrt(dx * dx + dz * dz);
        }

        private static float Cross2(Vector3 a, Vector3 b)
        {
            return a.x * b.z - a.z * b.x;
        }

        private static Vector3 SafeDir(Vector3 v, Vector3 fallback)
        {
            return v.sqrMagnitude > 0.0001f ? v.normalized : fallback;
        }
    }
}
