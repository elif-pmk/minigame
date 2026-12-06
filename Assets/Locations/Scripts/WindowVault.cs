using System;
using System.Collections.Generic;
using Game.Core;
using UnityEngine;

namespace Game.Locations
{
    /// <summary>
    /// Parmaklıksız pencerelerden Space ile atlama: mekândaki pencereleri bulur, oyuncu pencereye yakın (~1.3 m) ve ona
    /// bakarken Space'e basarsa girdiyi kısaca kilitler ve oyuncuyu ~0.8 sn'lik bir yayla pervazın üstünden öbür tarafa
    /// taşır (kamera hafifçe yükselip iner). Her iki yönde çalışır.
    ///
    /// Pencereler mekânın Blender planından (tools/locations/*.py) gelir; mekân modeli tek parça olduğundan pencereler
    /// ayrı nesne değildir. Planı Unity'ye üç işaretçiyle (MK_*) çözülen çerçeve taşır; her pencere çalışma zamanında
    /// ışınla doğrulanır (açıklık boş, pervaz dolu) — model değişirse uymayan pencere sessizce atlanır.
    ///
    ///   HaremCorridor: koridorun avluya bakan, parmaklıksız 6 "açık revak" penceresi (pervaz 0.9 m, 1.8 m geniş).
    ///                  Hepsi kapalı iç avluya açılır (4 m duvarlarla çevrili; ayrıca güvenlik için görünmez sınır
    ///                  kutuları eklenir). Kafesli (ahşap parmaklıklı) pencereler hariç.
    ///   NightmareStable: ahırın yan pencereleri 2.0 m yükseklikte, 1.0 x 0.8 m ve ortası dikmeli → insan geçemez;
    ///                  atlanabilir pencere yok (bileşen zararsızca boş çalışır).
    ///
    /// Sahne tarafı kullanım:
    ///   _vault = WindowVault.Setup(_loc, _player, LocationName);
    ///   _vault.canVault = () => !_busy;              // diyalog / ara sahne sırasında kapat
    ///   // kendi çarpışma çözücünde: if (WindowVault.IsVaulting) { _lastPlayerPos = _player.transform.position; return; }
    /// </summary>
    [DefaultExecutionOrder(-100)] // FirstPersonController'dan önce: Space aynı karede normal zıplamayı tetiklemesin
    public class WindowVault : MonoBehaviour
    {
        /// <summary>Bir atlama sürerken true: sahnelerin çarpışma çözücüsü bu sırada oyuncuyu itmemeli.</summary>
        public static bool IsVaulting { get; private set; }

        /// <summary>Atlamaya izin verilip verilmediğini soran sahne kancası (null ise her zaman izinli).</summary>
        public Func<bool> canVault;

        /// <summary>Atlama bitince (başlangıç, bitiş) noktalarıyla çağrılır.</summary>
        public event Action<Vector3, Vector3> Vaulted;

        /// <summary>Bulunan atlanabilir pencere sayısı.</summary>
        public int WindowCount { get; private set; }

        /// <summary>Oyuncu şu an bir pencerenin önünde ve atlayabilir durumda mı (istem göstermek isteyen sahne için).</summary>
        public bool CanVaultNow { get; private set; }

        public static WindowVault Setup(LoadedLocation loc, FirstPersonController player, string locationName)
        {
            if (loc == null || loc.Root == null || player == null) return null;
            WindowVault v = loc.Root.GetComponent<WindowVault>();
            if (v == null) v = loc.Root.AddComponent<WindowVault>();
            v._loc = loc;
            v._player = player;
            v._locationName = locationName;
            v._built = false;
            return v;
        }

        private LoadedLocation _loc;
        private FirstPersonController _player;
        private string _locationName;

        // ------------------------------------------------------------------
        // Ayarlar
        // ------------------------------------------------------------------

        private const float Reach = 1.3f;            // pencere yüzüne en fazla bu kadar yakınken
        private const float MinFacingDot = 0.55f;    // ~57° koni içinde pencereye bakarken
        private const float LateralSlack = 0.15f;    // açıklık kenarından bu kadar taşabilir
        private const float EdgeKeep = 0.4f;         // geçiş çizgisi açıklık kenarına bu kadar yaklaşmaz
        private const float LandOffset = 0.75f;      // pervaz yüzünden öbür tarafa iniş mesafesi
        private const float Lift = 0.24f;            // yayın tepesinde gövde yükselmesi
        private const float PlayerRadius = 0.3f;
        private const float ProbeHeight = 0.9f;

        // ------------------------------------------------------------------
        // Pencere planları (Blender koordinatları; Z yukarı)
        // ------------------------------------------------------------------

        /// <summary>Blender planındaki bir pencere. axisX: duvar X boyunca (y = c) uzanır; değilse Y boyunca (x = c).</summary>
        private struct WindowPlan
        {
            public bool AxisX;
            public float C, U, Width, Sill, Top, HalfThick;
            public string Label;

            public WindowPlan(bool axisX, float c, float u, float width, float sill, float top, float halfThick, string label)
            {
                AxisX = axisX; C = c; U = u; Width = width; Sill = sill; Top = top; HalfThick = halfThick; Label = label;
            }
        }

        /// <summary>Çerçeve çözümü için üç işaretçi ve Blender XY konumları.</summary>
        private struct FrameRef
        {
            public string Marker;
            public Vector2 Blender;

            public FrameRef(string marker, float x, float y)
            {
                Marker = marker; Blender = new Vector2(x, y);
            }
        }

        private class LocationPlan
        {
            public FrameRef[] Frame;
            public WindowPlan[] Windows;
            /// <summary>Dış tarafın (iniş alanı) dış duvarlarının arkasına konan güvenlik kutuları (Blender XY dikdörtgenleri).</summary>
            public Rect[] OutsideBounds;
            public float OutsideWallHeight;
        }

        private static LocationPlan GetPlan(string locationName)
        {
            switch (locationName)
            {
                case "HaremCorridor":
                {
                    // tools/locations/HaremCorridor.py: OPEN_ARCADE = dict(w=1.8, spring=2.05, apex=2.9, sill=0.9)
                    // Denizlik yüzü duvar ekseninden 0.18 m (t + 0.06 = 0.36 kalın).
                    // court_A (kol A doğu duvarı, x = 1.65): açık revaklar u = 4.8, 16.8, 22.6 (1.8/7.8/13.8/19.8 kafesli)
                    // court_B (kol B güney duvarı, y = 23.85): açık revaklar u = 3.3, 9.0, 15.0 (6/12/18 kafesli)
                    // u = 10.8 pervazsız kemer zaten yürünerek geçilen bir geçit: dahil değil.
                    const float w = 1.8f, sill = 0.9f, top = 2.05f, ht = 0.18f;
                    return new LocationPlan
                    {
                        Frame = new[]
                        {
                            new FrameRef("MK_PlayerSpawn", 0f, 1f),
                            new FrameRef("MK_Room_Laundry", -4.55f, 3.5f),
                            new FrameRef("MK_Room_HamamAntre", 16.5f, 30.15f),
                        },
                        Windows = new[]
                        {
                            new WindowPlan(false, 1.65f, 4.8f, w, sill, top, ht, "KolA_Revak_4.8"),
                            new WindowPlan(false, 1.65f, 16.8f, w, sill, top, ht, "KolA_Revak_16.8"),
                            new WindowPlan(false, 1.65f, 22.6f, w, sill, top, ht, "KolA_Revak_22.6"),
                            new WindowPlan(true, 23.85f, 3.3f, w, sill, top, ht, "KolB_Revak_3.3"),
                            new WindowPlan(true, 23.85f, 9.0f, w, sill, top, ht, "KolB_Revak_9.0"),
                            new WindowPlan(true, 23.85f, 15.0f, w, sill, top, ht, "KolB_Revak_15.0"),
                        },
                        // İç avlu: x [1.8, 19.5], y [0, 23.7]. Batısı/kuzeyi koridor duvarları (3.6 m), doğusu x = 19.65
                        // ve güneyi y = -0.15 avlu duvarları (4 m). Güvenlik kutuları bu iki dış duvarın arkasında.
                        OutsideBounds = new[]
                        {
                            Rect.MinMaxRect(19.85f, -0.7f, 20.25f, 23.6f),   // doğu duvarı arkası
                            Rect.MinMaxRect(2.0f, -0.7f, 20.25f, -0.35f),    // güney duvarı arkası
                        },
                        OutsideWallHeight = 4f,
                    };
                }
                case "NightmareStable":
                    // tools/locations/Stable.py: yan pencereler (SIDE_WINDOWS) pervazı 2.0 m, açıklık 1.0 x 0.8 m ve
                    // ortasında dikey kayıt var → insan geçemez. Uzantının uç duvarındaki "kara delik" pencere değil
                    // (yaratığın kaçış yolu, ardı boşluk). Atlanabilir pencere yok.
                    return null;
                default:
                    return null;
            }
        }

        // ------------------------------------------------------------------
        // Çalışma zamanı pencereleri (Unity dünya)
        // ------------------------------------------------------------------

        private struct Window
        {
            public Vector3 Center;     // duvar ekseninde, zemin hizasında açıklık ortası
            public Vector3 Normal;     // duvara dik (yatay, birim)
            public Vector3 Tangent;    // duvar boyunca (yatay, birim)
            public float HalfWidth;
            public float HalfThick;
            public string Label;
        }

        private readonly List<Window> _windows = new List<Window>();
        private bool _built;
        private int _candidate = -1;
        private Vector3 _candidateInto;

        private Vector3 _origin;
        private Vector3 _ex = Vector3.right;
        private Vector3 _ey = Vector3.forward;
        private float _scale = 1f;
        private float _groundY;

        // Atlama durumu
        private bool _vaulting;
        private float _t;
        private float _duration;
        private Vector3 _start, _mid, _end;
        private CursorLockMode _prevCursor;
        private bool _prevCursorVisible;
        private bool _weLocked;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            IsVaulting = false;
        }

        private void Build()
        {
            _built = true;
            _windows.Clear();
            WindowCount = 0;
            if (_loc == null || _loc.Root == null) return;

            LocationPlan plan = GetPlan(_locationName);
            if (plan == null || plan.Windows == null || plan.Windows.Length == 0) return;
            if (!SolveFrame(plan.Frame))
            {
                Debug.LogWarning("[WindowVault] " + _locationName + ": çerçeve işaretçileri bulunamadı, pencere atlama kapalı.");
                return;
            }

            Physics.SyncTransforms();
            foreach (WindowPlan wp in plan.Windows)
            {
                Vector2 cB = wp.AxisX ? new Vector2(wp.U, wp.C) : new Vector2(wp.C, wp.U);
                Vector2 nB = wp.AxisX ? Vector2.up : Vector2.right;
                Vector2 tB = wp.AxisX ? Vector2.right : Vector2.up;
                Window w = new Window
                {
                    Center = W(cB),
                    Normal = Dir(nB),
                    Tangent = Dir(tB),
                    HalfWidth = wp.Width * 0.5f * _scale,
                    HalfThick = wp.HalfThick * _scale,
                    Label = wp.Label,
                };

                // Doğrulama: açıklık ortası boş, pervaz altı dolu olmalı (model değiştiyse pencereyi atla).
                float openY = _groundY + (wp.Sill + wp.Top) * 0.5f * _scale;
                float sillY = _groundY + wp.Sill * 0.5f * _scale;
                float probe = w.HalfThick + 0.6f;
                bool openClear = !LocationRayHit(w.Center, w.Normal, openY, probe);
                bool sillSolid = LocationRayHit(w.Center, w.Normal, sillY, probe);
                if (!openClear || !sillSolid)
                {
                    Debug.LogWarning("[WindowVault] " + _locationName + "/" + wp.Label + " doğrulanamadı (açık=" + openClear +
                                     ", pervaz=" + sillSolid + "), atlanıyor.");
                    continue;
                }
                _windows.Add(w);
            }
            WindowCount = _windows.Count;

            if (WindowCount > 0 && plan.OutsideBounds != null && plan.OutsideBounds.Length > 0) BuildOutsideBounds(plan.OutsideBounds, plan.OutsideWallHeight);
            Debug.Log("[WindowVault] " + _locationName + ": " + WindowCount + " atlanabilir pencere.");
        }

        /// <summary>Üç işaretçiden Blender XY -> Unity dönüşümünü çözer (eksen dönüşümü, ayna, ölçek ne olursa olsun).</summary>
        private bool SolveFrame(FrameRef[] refs)
        {
            if (refs == null || refs.Length < 3) return false;
            Transform s = _loc.Find(refs[0].Marker);
            Transform l = _loc.Find(refs[1].Marker);
            Transform h = _loc.Find(refs[2].Marker);
            if (s == null || l == null || h == null) return false;

            Vector2 sB = refs[0].Blender, lB = refs[1].Blender, hB = refs[2].Blender;
            Vector3 S = s.position;
            Vector3 d1 = l.position - S;
            Vector3 d2 = h.position - S;
            d1.y = 0f;
            d2.y = 0f;
            float a = lB.x - sB.x, b = lB.y - sB.y;
            float c = hB.x - sB.x, d = hB.y - sB.y;
            float det = a * d - b * c;
            if (Mathf.Abs(det) < 0.001f) return false;

            Vector3 ex = (d1 * d - d2 * b) / det;
            Vector3 ey = (d2 * a - d1 * c) / det;
            if (ex.magnitude < 0.3f || ex.magnitude > 3f || ey.magnitude < 0.3f || ey.magnitude > 3f) return false;

            _ex = ex;
            _ey = ey;
            _scale = (ex.magnitude + ey.magnitude) * 0.5f;
            _groundY = S.y;
            _origin = S - ex * sB.x - ey * sB.y;
            _origin.y = _groundY;
            return true;
        }

        private Vector3 W(Vector2 b)
        {
            return _origin + _ex * b.x + _ey * b.y;
        }

        private Vector3 Dir(Vector2 b)
        {
            Vector3 v = _ex * b.x + _ey * b.y;
            v.y = 0f;
            return v.sqrMagnitude > 0.0001f ? v.normalized : Vector3.forward;
        }

        private bool IsLocationCollider(Collider c)
        {
            return c != null && !c.isTrigger && c.transform.IsChildOf(_loc.Root.transform);
        }

        /// <summary>Pencere ortasından geçen, duvara dik ışın (iki yönlü) mekân collider'ına çarpıyor mu?</summary>
        private bool LocationRayHit(Vector3 center, Vector3 normal, float y, float halfLen)
        {
            Vector3 from = new Vector3(center.x, y, center.z) - normal * halfLen;
            RaycastHit[] hits = Physics.RaycastAll(from, normal, halfLen * 2f, ~0, QueryTriggerInteraction.Ignore);
            foreach (RaycastHit hit in hits)
            {
                if (IsLocationCollider(hit.collider)) return true;
            }
            hits = Physics.RaycastAll(from + normal * halfLen * 2f, -normal, halfLen * 2f, ~0, QueryTriggerInteraction.Ignore);
            foreach (RaycastHit hit in hits)
            {
                if (IsLocationCollider(hit.collider)) return true;
            }
            return false;
        }

        private bool LandingFree(Vector3 groundPoint)
        {
            Vector3 c = new Vector3(groundPoint.x, _groundY + ProbeHeight, groundPoint.z);
            foreach (Collider col in Physics.OverlapSphere(c, PlayerRadius, ~0, QueryTriggerInteraction.Ignore))
            {
                if (IsLocationCollider(col)) return false;
            }
            return true;
        }

        /// <summary>
        /// İniş alanının dış duvarlarının ARKASINA (mekân köküne, sahnelerin "yalnızca mekân collider'ları" filtresi
        /// görsün diye) görünmez BoxCollider'lar: model duvarlarında bir aralık olsa bile oyuncu haritadan kaçamaz.
        /// Kutular duvarın dış yüzünün ötesinde durur; yürünebilir alanı daraltmaz.
        /// </summary>
        private void BuildOutsideBounds(Rect[] boxesB, float height)
        {
            Transform old = _loc.Root.transform.Find("WindowVault_Bounds");
            if (old != null) Destroy(old.gameObject);

            GameObject root = new GameObject("WindowVault_Bounds");
            root.transform.SetParent(_loc.Root.transform, true);
            float h = Mathf.Max(3f, height) * _scale;
            Quaternion rot = Quaternion.LookRotation(Dir(Vector2.up), Vector3.up);
            foreach (Rect r in boxesB)
            {
                GameObject go = new GameObject("Bound");
                go.transform.SetParent(root.transform, true);
                Vector3 c = W(r.center);
                go.transform.position = new Vector3(c.x, _groundY + h * 0.5f, c.z);
                go.transform.rotation = rot;   // yerel Z = Blender +Y, yerel X = Blender ±X (kutu simetrik)
                BoxCollider bc = go.AddComponent<BoxCollider>();
                bc.size = new Vector3(r.width * _scale, h, r.height * _scale);
            }
        }

        // ------------------------------------------------------------------
        // Döngü
        // ------------------------------------------------------------------

        private void Update()
        {
            if (_vaulting)
            {
                StepVault(Time.deltaTime);
                return;
            }

            CanVaultNow = false;
            _candidate = -1;
            if (_player == null || _loc == null) return;
            if (!_built) Build();
            if (WindowCount == 0) return;
            if (!IsVaultAllowed()) return;

            FindCandidate();
            CanVaultNow = _candidate >= 0;
            if (CanVaultNow && GameInput.JumpPressed)
            {
                BeginVault(_windows[_candidate], _candidateInto);
            }
        }

        private bool IsVaultAllowed()
        {
            if (Time.timeScale <= 0f) return false;
            if (_player.IsInputLocked || !_player.isActiveAndEnabled) return false;
            if (!_player.IsGrounded) return false;
            if (DialogueInput.IsLineActive || MissionBriefing.BlocksInput) return false;
            if (canVault != null)
            {
                try
                {
                    if (!canVault()) return false;
                }
                catch (Exception e)
                {
                    Debug.LogException(e);
                    return false;
                }
            }
            return true;
        }

        private void FindCandidate()
        {
            Vector3 p = _player.transform.position;
            Vector3 fwd = _player.ForwardFlat;
            float best = float.MaxValue;
            for (int i = 0; i < _windows.Count; i++)
            {
                Window w = _windows[i];
                Vector3 rel = p - w.Center;
                rel.y = 0f;
                float d = Vector3.Dot(rel, w.Normal);
                float lat = Vector3.Dot(rel, w.Tangent);
                if (Mathf.Abs(lat) > w.HalfWidth + LateralSlack) continue;
                float dist = Mathf.Abs(d) - w.HalfThick;
                if (dist > Reach || dist < -0.05f) continue;
                Vector3 into = d >= 0f ? -w.Normal : w.Normal;
                float facing = Vector3.Dot(fwd, into);
                if (facing < MinFacingDot) continue;
                float score = dist - facing;
                if (score < best)
                {
                    best = score;
                    _candidate = i;
                    _candidateInto = into;
                }
            }
        }

        private void BeginVault(Window w, Vector3 into)
        {
            Vector3 p = _player.transform.position;
            Vector3 rel = p - w.Center;
            rel.y = 0f;
            float keep = Mathf.Max(0f, w.HalfWidth - EdgeKeep);
            float lat = Mathf.Clamp(Vector3.Dot(rel, w.Tangent), -keep, keep);
            Vector3 cross = w.Center + w.Tangent * lat;

            // İniş noktası: öbür tarafta boş bir yer (mekân collider'ı yok). Bulunamazsa atlama yapılmaz.
            Vector3 end = Vector3.zero;
            bool found = false;
            float[] offsets = { LandOffset, 0.6f, 0.95f, 1.2f };
            foreach (float off in offsets)
            {
                Vector3 cand = cross + into * (w.HalfThick + off * _scale);
                if (LandingFree(cand))
                {
                    end = cand;
                    found = true;
                    break;
                }
            }
            if (!found) return;

            float floorY = p.y;
            _start = new Vector3(p.x, floorY, p.z);
            _mid = new Vector3(cross.x, floorY, cross.z);
            _end = new Vector3(end.x, floorY, end.z);
            float horiz = Vector3.Distance(_start, _mid) + Vector3.Distance(_mid, _end);
            _duration = Mathf.Clamp(0.6f + 0.1f * horiz, 0.7f, 0.9f);
            _t = 0f;

            _prevCursor = Cursor.lockState;
            _prevCursorVisible = Cursor.visible;
            _player.SetInputLocked(true);
            _weLocked = true;
            Cursor.lockState = _prevCursor;     // SetInputLocked imleci serbest bırakır; bakış imleci kilitli kalsın
            Cursor.visible = _prevCursorVisible;
            _player.ResetVerticalVelocity();

            _vaulting = true;
            IsVaulting = true;
            CanVaultNow = false;
        }

        private void StepVault(float dt)
        {
            if (_player == null)
            {
                _vaulting = false;
                IsVaulting = false;
                return;
            }

            _t += dt / Mathf.Max(0.05f, _duration);
            float k = Mathf.Clamp01(_t);
            float e = k * k * (3f - 2f * k);    // yumuşak başla / yumuşak in
            float u = 1f - e;
            Vector3 flat = u * u * _start + 2f * u * e * _mid + e * e * _end;   // pencere ortasından geçen eğri
            float lift = Lift * Mathf.Sin(Mathf.PI * k);
            Vector3 pos = new Vector3(flat.x, _start.y + lift, flat.z);
            _player.transform.position = pos;

            Camera cam = _player.playerCamera;
            if (cam != null) cam.transform.position = pos + Vector3.up * _player.eyeHeight;

            if (k >= 1f) EndVault();
        }

        private void EndVault()
        {
            _vaulting = false;
            IsVaulting = false;
            if (_player != null)
            {
                _player.transform.position = _end;
                _player.ResetVerticalVelocity();
                Camera cam = _player.playerCamera;
                if (cam != null) cam.transform.position = _end + Vector3.up * _player.eyeHeight;
                // Yalnızca kendi koyduğumuz sert kilidi aç (sahne bu arada yumuşak kilide çevirdiyse dokunma).
                if (_weLocked && _player.IsInputLocked && !_player.IsSoftLocked)
                {
                    _player.SetInputLocked(false);
                    Cursor.lockState = _prevCursor;
                    Cursor.visible = _prevCursorVisible;
                }
            }
            _weLocked = false;
            Physics.SyncTransforms();
            RaiseVaulted(_start, _end);
        }

        private void OnDisable()
        {
            if (_vaulting) EndVault();
            CanVaultNow = false;
        }

        private void OnDestroy()
        {
            IsVaulting = false;
        }

        private void RaiseVaulted(Vector3 a, Vector3 b) { Vaulted?.Invoke(a, b); }
    }
}
