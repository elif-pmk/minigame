using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace MiniGames.Battlefield
{
    /// <summary>Tek asker (bölüğün içinde; GameObject yok, GPU instancing ile çizilir).</summary>
    public class Soldier
    {
        public Vector3 Pos;
        public float Yaw;
        public Vector3 Slot;
        public float Fall;          // 0 ayakta, 1 yerde
        public bool Dead;
        public bool Hidden;
        public float Phase;
        public float Seed;
        public float FallSide;      // -1 / 1: hangi yana düşer
        public bool HasOverride;    // hücumda: yönetici tek tek hedef verir
        public Vector3 Override;
        public float StrikeCooldown;
        public float Lunge;         // vuruşta öne atılma (görsel)
    }

    /// <summary>
    /// Bir bölük: düzen (saf), hedefe yürüyüş, moral, sancak ve instanced çizim. Ağır yapay zekâ yok: bölüğün merkezi
    /// hedefe gider, her asker kendi saf yerine yetişir. Moral düştükçe saf gevşer, askerler geri geri kayar;
    /// bozulunca (Routing) dağılıp kaçarlar. Moral sayıyla gösterilmez: sancağın eğilmesi ve askerlerin kıpırtısıyla görünür.
    /// </summary>
    public class TroopUnit
    {
        public string Name;
        public bool Enemy;
        public TroopKind Kind;
        public bool Cavalry;
        public Soldier[] S;
        public Vector3 Center;
        public float Yaw;
        public float Morale = 1f;
        public bool Broken;
        public bool Routing;
        public Vector3 RoutTarget;
        public float Engaged;       // 0..1: göğüs göğüse (askerler öne atılır)
        public BattlefieldBanner Banner;
        public Color BannerColor;
        public bool Visible = true;
        public float FaceYawOverride = float.NaN;

        private Vector3 _target;
        private float _speed;
        private bool _moving;
        private readonly Mesh _mesh;
        private readonly RenderParams[] _rp;
        private Matrix4x4[] _matrices;
        private int _initial;
        private float _bannerBack;

        public bool Moving => _moving;
        public Vector3 Target => _target;
        public int Initial => _initial;

        public int Alive
        {
            get
            {
                int n = 0;
                for (int i = 0; i < S.Length; i++) if (!S[i].Dead && !S[i].Hidden) n++;
                return n;
            }
        }

        public int DeadCount
        {
            get
            {
                int n = 0;
                for (int i = 0; i < S.Length; i++) if (S[i].Dead) n++;
                return n;
            }
        }

        public Vector3 Forward => Quaternion.Euler(0f, Yaw, 0f) * Vector3.forward;

        /// <summary>Saf: cols sütun, aralık spacing (m). colors: cüppe, süs; ten/koyu/teçhizat/at ortak.</summary>
        public TroopUnit(string name, bool enemy, TroopKind kind, int count, int cols, float spacing, Vector3 center, float yaw,
            Color robe, Color accent, Color horse, Color bannerColor, Transform bannerParent, int seed)
        {
            Name = name;
            Enemy = enemy;
            Kind = kind;
            Cavalry = BattlefieldMeshes.IsCavalry(kind);
            Center = BattlefieldWorld.Ground(center);
            Yaw = yaw;
            _target = Center;
            _initial = count;
            BannerColor = bannerColor;
            _mesh = BattlefieldMeshes.Get(kind);

            Material[] mats =
            {
                BattlefieldMaterials.Get(robe),
                BattlefieldMaterials.Get(new Color(0.78f, 0.60f, 0.46f)),
                BattlefieldMaterials.Get(enemy ? new Color(0.12f, 0.11f, 0.11f) : new Color(0.22f, 0.16f, 0.12f)),
                BattlefieldMaterials.Get(accent),
                BattlefieldMaterials.Get(Cavalry ? new Color(0.52f, 0.52f, 0.54f) : new Color(0.38f, 0.28f, 0.17f), Cavalry ? 0.5f : 0.2f, Cavalry ? 0.5f : 0f),
                BattlefieldMaterials.Get(horse)
            };
            _rp = new RenderParams[mats.Length];
            for (int i = 0; i < mats.Length; i++)
            {
                RenderParams rp = new RenderParams(mats[i]);
                rp.shadowCastingMode = ShadowCastingMode.On;
                rp.receiveShadows = true;
                rp.worldBounds = new Bounds(Vector3.zero, Vector3.one * 800f);
                _rp[i] = rp;
            }

            System.Random rng = new System.Random(seed);
            S = new Soldier[count];
            float rowSpacing = Cavalry ? spacing * 1.7f : spacing;
            int rows = Mathf.CeilToInt(count / (float)cols);
            _bannerBack = rows * rowSpacing * 0.5f;
            Quaternion rot = Quaternion.Euler(0f, yaw, 0f);
            for (int i = 0; i < count; i++)
            {
                int c = i % cols;
                int r = i / cols;
                Soldier s = new Soldier();
                s.Slot = new Vector3((c - (cols - 1) * 0.5f) * spacing + ((r & 1) == 1 ? spacing * 0.5f : 0f),
                    0f, -r * rowSpacing + (rows - 1) * rowSpacing * 0.5f);
                s.Slot += new Vector3(((float)rng.NextDouble() - 0.5f) * spacing * 0.35f, 0f, ((float)rng.NextDouble() - 0.5f) * spacing * 0.35f);
                s.Seed = (float)rng.NextDouble() * 100f;
                s.Phase = (float)rng.NextDouble() * 10f;
                s.FallSide = rng.NextDouble() < 0.5 ? -1f : 1f;
                s.Pos = BattlefieldWorld.Ground(Center + rot * s.Slot);
                s.Yaw = yaw;
                S[i] = s;
            }
            _matrices = new Matrix4x4[count];

            if (bannerParent != null)
            {
                Banner = BattlefieldBanner.Create(name + "_Sancak", bannerParent, bannerColor,
                    enemy ? new Color(0.5f, 0.45f, 0.3f) : new Color(0.85f, 0.7f, 0.3f), Cavalry ? 5.2f : 4.6f);
                SnapBanner();
            }
        }

        public void SetTarget(Vector3 target, float speed)
        {
            _target = BattlefieldWorld.Ground(target);
            _speed = Mathf.Max(0.1f, speed);
            _moving = true;
        }

        public void Teleport(Vector3 center, float yaw)
        {
            Center = BattlefieldWorld.Ground(center);
            _target = Center;
            Yaw = yaw;
            _moving = false;
            Quaternion rot = Quaternion.Euler(0f, yaw, 0f);
            for (int i = 0; i < S.Length; i++)
            {
                S[i].Pos = BattlefieldWorld.Ground(Center + rot * S[i].Slot);
                S[i].Yaw = yaw;
            }
            SnapBanner();
        }

        private void SnapBanner()
        {
            if (Banner == null) return;
            Banner.transform.position = BattlefieldWorld.Ground(Center - Forward * (_bannerBack + 0.8f));
        }

        public void FaceTowards(Vector3 p)
        {
            Vector3 d = p - Center;
            d.y = 0f;
            if (d.sqrMagnitude > 0.01f) Yaw = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
        }

        public void Rout(Vector3 towards)
        {
            Routing = true;
            Broken = true;
            RoutTarget = towards;
        }

        /// <summary>Rastgele (ya da noktaya en yakın) n askeri düşürür. Kaç kişi düştüğünü döndürür.</summary>
        public int Kill(int n, Vector3? near = null)
        {
            int killed = 0;
            for (int k = 0; k < n; k++)
            {
                int best = -1;
                float bestD = float.MaxValue;
                int start = Random.Range(0, S.Length);
                for (int j = 0; j < S.Length; j++)
                {
                    int i = (start + j) % S.Length;
                    Soldier s = S[i];
                    if (s.Dead || s.Hidden) continue;
                    if (near.HasValue)
                    {
                        float d = (s.Pos - near.Value).sqrMagnitude;
                        if (d < bestD) { bestD = d; best = i; }
                    }
                    else
                    {
                        best = i;
                        break;
                    }
                }
                if (best < 0) break;
                S[best].Dead = true;
                killed++;
            }
            return killed;
        }

        public void KillSoldier(Soldier s)
        {
            if (s == null || s.Dead) return;
            s.Dead = true;
        }

        /// <summary>Canlı askerlerin ağırlık merkezi (kimse yoksa bölük merkezi).</summary>
        public Vector3 LiveCenter()
        {
            Vector3 sum = Vector3.zero;
            int n = 0;
            for (int i = 0; i < S.Length; i++)
            {
                if (S[i].Dead || S[i].Hidden) continue;
                sum += S[i].Pos;
                n++;
            }
            return n > 0 ? sum / n : Center;
        }

        public void Tick(float dt, float time)
        {
            // Bölük merkezi hedefe yürür
            if (_moving && !Routing)
            {
                Vector3 to = _target - Center;
                to.y = 0f;
                float dist = to.magnitude;
                float step = _speed * dt;
                if (dist <= step)
                {
                    Center = _target;
                    _moving = false;
                }
                else
                {
                    Center += to / dist * step;
                    float want = Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg;
                    if (dist > 3f) Yaw = Mathf.MoveTowardsAngle(Yaw, want, 90f * dt);
                }
                Center = BattlefieldWorld.Ground(Center);
            }
            if (!float.IsNaN(FaceYawOverride) && !_moving) Yaw = Mathf.MoveTowardsAngle(Yaw, FaceYawOverride, 60f * dt);

            float waver = Mathf.Clamp01(1f - Morale);
            float spread = 1f + waver * 0.45f + (Routing ? 1.5f : 0f);
            Quaternion rot = Quaternion.Euler(0f, Yaw, 0f);
            Vector3 fwd = rot * Vector3.forward;
            float baseSpeed = Cavalry ? 6.5f : 2.6f;

            for (int i = 0; i < S.Length; i++)
            {
                Soldier s = S[i];
                if (s.Hidden) continue;
                if (s.StrikeCooldown > 0f) s.StrikeCooldown -= dt;
                if (s.Dead)
                {
                    s.Fall = Mathf.MoveTowards(s.Fall, 1f, dt * 1.8f);
                    continue;
                }

                Vector3 desired;
                float spd;
                if (s.HasOverride)
                {
                    desired = s.Override;
                    spd = baseSpeed * 1.35f;
                }
                else if (Routing)
                {
                    desired = RoutTarget + rot * (s.Slot * 2.2f);
                    spd = baseSpeed * 1.25f;
                }
                else
                {
                    // moral düştükçe saf gevşer ve geri kayar; çarpışmada ön saf öne atılır
                    float back = waver * waver * 2.5f * (0.5f + 0.5f * Mathf.Sin(time * 0.7f + s.Seed));
                    Vector3 jitter = new Vector3(Mathf.Sin(time * (0.9f + waver * 2.2f) + s.Seed) * (0.12f + waver * 0.6f), 0f,
                        Mathf.Cos(time * (0.7f + waver * 1.8f) + s.Seed * 1.3f) * (0.12f + waver * 0.5f));
                    float lunge = Engaged * Mathf.Max(0f, Mathf.Sin(time * 2.4f + s.Seed)) * 0.9f;
                    desired = Center + rot * (s.Slot * spread) + jitter - fwd * back + fwd * lunge;
                    spd = Mathf.Max(baseSpeed, _speed * 1.35f);
                }

                Vector3 d = desired - s.Pos;
                d.y = 0f;
                float dd = d.magnitude;
                bool walking = dd > 0.25f;
                if (walking)
                {
                    float st = Mathf.Min(dd, spd * dt * Mathf.Clamp01(dd / 0.8f + 0.25f));
                    s.Pos += d / dd * st;
                    float want = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
                    if (!Routing && !s.HasOverride && dd < 2f) want = Yaw;
                    s.Yaw = Mathf.MoveTowardsAngle(s.Yaw, want, 240f * dt);
                    s.Phase += dt * (Cavalry ? 9f : 7.5f) * Mathf.Clamp01(dd / 1.2f + 0.3f);
                }
                else
                {
                    float faceYaw = Yaw;
                    if (s.HasOverride) faceYaw = s.Yaw;
                    s.Yaw = Mathf.MoveTowardsAngle(s.Yaw, faceYaw, 120f * dt);
                    s.Phase += dt * 0.6f;
                }
                s.Pos.y = BattlefieldWorld.Height(s.Pos.x, s.Pos.z);
                if (s.Lunge > 0f) s.Lunge = Mathf.MoveTowards(s.Lunge, 0f, dt * 2.5f);
            }

            if (Banner != null)
            {
                Vector3 bp = LiveCenter() - fwd * (_bannerBack + 0.8f);
                bp = BattlefieldWorld.Ground(bp);
                Banner.transform.position = Vector3.Lerp(Banner.transform.position, bp, 1f - Mathf.Exp(-dt * 3f));
                Banner.Morale = Morale;
                Banner.Fallen = Broken && Routing;
                Banner.Alive = Alive > 0;
            }
        }

        public void Render(float time)
        {
            if (!Visible) return;
            int n = 0;
            for (int i = 0; i < S.Length; i++)
            {
                Soldier s = S[i];
                if (s.Hidden) continue;
                float f = s.Fall * s.Fall * (3f - 2f * s.Fall);
                Quaternion yaw = Quaternion.Euler(0f, s.Yaw, 0f);
                Vector3 pos = s.Pos;
                Quaternion rot;
                if (Cavalry)
                {
                    // atlı: yürüyüş/dörtnal sallantısı; düşünce yana yatar
                    float bob = Mathf.Abs(Mathf.Sin(s.Phase)) * 0.08f * (1f - f);
                    pos.y += bob - f * 0.25f;
                    rot = yaw * Quaternion.Euler(Mathf.Sin(s.Phase) * 2.5f * (1f - f), 0f, s.FallSide * 82f * f);
                }
                else
                {
                    float bob = Mathf.Abs(Mathf.Sin(s.Phase)) * 0.05f * (1f - f);
                    pos.y += bob;
                    rot = yaw * Quaternion.Euler(-84f * f, 0f, s.FallSide * 8f * f);
                }
                if (s.Lunge > 0f) pos += yaw * Vector3.forward * (s.Lunge * 0.4f);
                _matrices[n++] = Matrix4x4.TRS(pos, rot, Vector3.one);
            }
            if (n == 0) return;
            for (int sub = 0; sub < _rp.Length; sub++)
            {
                Graphics.RenderMeshInstanced(_rp[sub], _mesh, sub, _matrices, n, 0);
            }
        }

        /// <summary>Verilen noktaya en yakın canlı asker (yoksa null).</summary>
        public Soldier Nearest(Vector3 p, float maxDist, out float dist)
        {
            Soldier best = null;
            float bestD = maxDist * maxDist;
            for (int i = 0; i < S.Length; i++)
            {
                Soldier s = S[i];
                if (s.Dead || s.Hidden) continue;
                float dx = s.Pos.x - p.x, dz = s.Pos.z - p.z;
                float d = dx * dx + dz * dz;
                if (d < bestD) { bestD = d; best = s; }
            }
            dist = best != null ? Mathf.Sqrt(bestD) : float.MaxValue;
            return best;
        }

        /// <summary>Verilen yarıçaptaki canlı askerler.</summary>
        public void Collect(Vector3 p, float radius, List<Soldier> into)
        {
            float r2 = radius * radius;
            for (int i = 0; i < S.Length; i++)
            {
                Soldier s = S[i];
                if (s.Dead || s.Hidden) continue;
                float dx = s.Pos.x - p.x, dz = s.Pos.z - p.z;
                if (dx * dx + dz * dz <= r2) into.Add(s);
            }
        }

        public void ClearOverrides()
        {
            for (int i = 0; i < S.Length; i++) S[i].HasOverride = false;
        }

        public void SetAllHidden(bool hidden)
        {
            for (int i = 0; i < S.Length; i++) S[i].Hidden = hidden;
            if (Banner != null) Banner.gameObject.SetActive(!hidden);
        }
    }
}
