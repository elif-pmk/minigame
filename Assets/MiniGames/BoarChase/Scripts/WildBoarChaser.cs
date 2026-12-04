using System.Collections.Generic;
using Game.Core;
using UnityEngine;

namespace MiniGames.BoarChase
{
    public class WildBoarChaser : MonoBehaviour
    {
        private Transform _bodyPivot;
        private Transform _headPivot;
        private Transform _tailPivot;
        private Transform _legFL;
        private Transform _legFR;
        private Transform _legBL;
        private Transform _legBR;

        private Material _dustMat;
        private readonly List<DustPuff> _dustPuffs = new List<DustPuff>();
        private float _dustSpawnTimer;

        private float _gallopPhase;
        private float _currentSpeed;
        private bool _isLunging;
        private bool _isChargingActive;
        private float _lungeHeadBlend;
        private float _swipeTimer;
        private float _swipeSide = 1f;

        private struct DustPuff
        {
            public GameObject Go;
            public Vector3 Velocity;
            public float Life;
            public float MaxLife;
        }

        // Ölüm (ağabeyin oku) durumu
        private bool _isDead;
        private float _deathTimer;
        private float _deathFallSide = 1f;
        private Vector3 _deathSlideVelocity;

        public bool IsLunging => _isLunging;
        public bool IsDead => _isDead;
        public Transform BodyPivot => _bodyPivot;

        /// <summary>
        /// Ok isabet edince çağrılır: domuz tökezler, yana devrilip kayar ve bir daha kalkmaz.
        /// Bu çağrıdan sonra yönetici domuzun transform'unu artık sürmemelidir.
        /// </summary>
        public void KillByArrow(Vector3 slideVelocity, float fallSide)
        {
            BuildVisualsIfNeeded();
            _isDead = true;
            _deathTimer = 0f;
            _deathFallSide = fallSide >= 0f ? 1f : -1f;
            slideVelocity.y = 0f;
            _deathSlideVelocity = slideVelocity;
            _isChargingActive = false;
            _isLunging = false;
            _currentSpeed = 0f;
            _swipeTimer = 0f;
            for (int i = 0; i < 6; i++)
            {
                SpawnDustPuff();
            }
        }

        /// <summary>Yeni kovalamaca için domuzu ayağa kaldırır ve pozunu sıfırlar.</summary>
        public void ReviveForNewChase()
        {
            _isDead = false;
            _deathTimer = 0f;
            _deathSlideVelocity = Vector3.zero;
            if (_bodyPivot == null) return;
            _bodyPivot.localPosition = new Vector3(0f, 0.72f, 0f);
            _bodyPivot.localRotation = Quaternion.identity;
            if (_headPivot != null) _headPivot.localRotation = Quaternion.identity;
            if (_tailPivot != null) _tailPivot.localRotation = Quaternion.identity;
            if (_legFL != null) _legFL.localRotation = Quaternion.identity;
            if (_legFR != null) _legFR.localRotation = Quaternion.identity;
            if (_legBL != null) _legBL.localRotation = Quaternion.identity;
            if (_legBR != null) _legBR.localRotation = Quaternion.identity;
        }

        public void BuildVisualsIfNeeded()
        {
            if (_bodyPivot != null) return;

            Transform existing = transform.Find("BoarBodyPivot");
            if (existing != null)
            {
                _bodyPivot = existing;
                CacheParts();
                return;
            }

            Material furDark = TrainingVisualUtils.CreateMaterial(new Color(0.20f, 0.14f, 0.10f), 0.14f);
            Material furBristle = TrainingVisualUtils.CreateMaterial(new Color(0.11f, 0.08f, 0.06f), 0.10f);
            Material snoutMat = TrainingVisualUtils.CreateMaterial(new Color(0.38f, 0.27f, 0.23f), 0.25f);
            Material tuskMat = TrainingVisualUtils.CreateMaterial(new Color(0.95f, 0.92f, 0.80f), 0.55f);
            Material hoofMat = TrainingVisualUtils.CreateMaterial(new Color(0.10f, 0.09f, 0.09f), 0.35f);
            Material eyeMat = TrainingVisualUtils.CreateMaterial(new Color(0.18f, 0.06f, 0.03f), 0.85f);

            _dustMat = TrainingVisualUtils.CreateMaterial(new Color(0.56f, 0.46f, 0.34f), 0.05f);

            // Gövde Pivotu
            GameObject bodyGo = new GameObject("BoarBodyPivot");
            bodyGo.transform.SetParent(transform, false);
            bodyGo.transform.localPosition = new Vector3(0f, 0.72f, 0f);
            _bodyPivot = bodyGo.transform;

            // Kalın Kaslı Gövde & Omuz Kamburu
            TrainingVisualUtils.CreatePart("TorsoMain", PrimitiveType.Sphere, _bodyPivot,
                new Vector3(0f, 0.04f, -0.04f), Vector3.zero, new Vector3(0.92f, 0.82f, 1.48f), furDark);
            TrainingVisualUtils.CreatePart("ShoulderHump", PrimitiveType.Sphere, _bodyPivot,
                new Vector3(0f, 0.16f, 0.34f), Vector3.zero, new Vector3(0.86f, 0.78f, 0.84f), furDark);

            // Sırt Yelesi (Sert Kıllar)
            for (int i = 0; i < 5; i++)
            {
                float z = 0.46f - i * 0.22f;
                float h = Mathf.Lerp(0.32f, 0.16f, i / 4f);
                TrainingVisualUtils.CreatePart("Mane_" + i, PrimitiveType.Cube, _bodyPivot,
                    new Vector3(0f, 0.44f - i * 0.025f, z), new Vector3(-18f, 0f, 0f), new Vector3(0.14f, h, 0.18f), furBristle);
            }

            // Kafa Pivotu (Toslama anında aşağı eğilir)
            GameObject headGo = new GameObject("BoarHeadPivot");
            headGo.transform.SetParent(_bodyPivot, false);
            headGo.transform.localPosition = new Vector3(0f, 0.04f, 0.68f);
            _headPivot = headGo.transform;

            // Baş & Uzun Burun
            TrainingVisualUtils.CreatePart("Skull", PrimitiveType.Sphere, _headPivot,
                new Vector3(0f, 0.02f, 0.16f), Vector3.zero, new Vector3(0.64f, 0.56f, 0.66f), furDark);
            TrainingVisualUtils.CreatePart("Snout", PrimitiveType.Cylinder, _headPivot,
                new Vector3(0f, -0.06f, 0.48f), new Vector3(96f, 0f, 0f), new Vector3(0.32f, 0.24f, 0.28f), snoutMat);
            TrainingVisualUtils.CreatePart("SnoutDisc", PrimitiveType.Cylinder, _headPivot,
                new Vector3(0f, -0.08f, 0.68f), new Vector3(90f, 0f, 0f), new Vector3(0.30f, 0.04f, 0.24f), snoutMat);

            // Kıvrık Fildişi Azı Dişleri (Sol & Sağ)
            TrainingVisualUtils.CreatePart("Tusk_Left_Base", PrimitiveType.Cylinder, _headPivot,
                new Vector3(-0.20f, -0.06f, 0.54f), new Vector3(42f, -26f, 24f), new Vector3(0.065f, 0.18f, 0.065f), tuskMat);
            TrainingVisualUtils.CreatePart("Tusk_Left_Tip", PrimitiveType.Cube, _headPivot,
                new Vector3(-0.26f, 0.08f, 0.63f), new Vector3(12f, -20f, 28f), new Vector3(0.048f, 0.16f, 0.048f), tuskMat);

            TrainingVisualUtils.CreatePart("Tusk_Right_Base", PrimitiveType.Cylinder, _headPivot,
                new Vector3(0.20f, -0.06f, 0.54f), new Vector3(42f, 26f, -24f), new Vector3(0.065f, 0.18f, 0.065f), tuskMat);
            TrainingVisualUtils.CreatePart("Tusk_Right_Tip", PrimitiveType.Cube, _headPivot,
                new Vector3(0.26f, 0.08f, 0.63f), new Vector3(12f, 20f, -28f), new Vector3(0.048f, 0.16f, 0.048f), tuskMat);

            // Doğal koyu yaban domuzu gözleri (yapay ışık yok)
            TrainingVisualUtils.CreatePart("Eye_Left", PrimitiveType.Sphere, _headPivot,
                new Vector3(-0.22f, 0.10f, 0.34f), Vector3.zero, new Vector3(0.10f, 0.09f, 0.09f), eyeMat);
            TrainingVisualUtils.CreatePart("Eye_Right", PrimitiveType.Sphere, _headPivot,
                new Vector3(0.22f, 0.10f, 0.34f), Vector3.zero, new Vector3(0.10f, 0.09f, 0.09f), eyeMat);

            // Sivri Kulaklar
            TrainingVisualUtils.CreatePart("Ear_Left", PrimitiveType.Cube, _headPivot,
                new Vector3(-0.24f, 0.28f, 0.08f), new Vector3(18f, -15f, 28f), new Vector3(0.14f, 0.24f, 0.07f), furBristle);
            TrainingVisualUtils.CreatePart("Ear_Right", PrimitiveType.Cube, _headPivot,
                new Vector3(0.24f, 0.28f, 0.08f), new Vector3(18f, 15f, -28f), new Vector3(0.14f, 0.24f, 0.07f), furBristle);

            // Kısa Kuyruk
            GameObject tailGo = new GameObject("BoarTailPivot");
            tailGo.transform.SetParent(_bodyPivot, false);
            tailGo.transform.localPosition = new Vector3(0f, 0.12f, -0.74f);
            _tailPivot = tailGo.transform;
            TrainingVisualUtils.CreatePart("Tail", PrimitiveType.Cylinder, _tailPivot,
                new Vector3(0f, -0.10f, -0.10f), new Vector3(-45f, 0f, 0f), new Vector3(0.05f, 0.16f, 0.05f), furBristle);

            // 4 Koşan Bacak
            _legFL = CreateLeg("Leg_FL", new Vector3(-0.30f, -0.18f, 0.44f), furDark, hoofMat);
            _legFR = CreateLeg("Leg_FR", new Vector3(0.30f, -0.18f, 0.44f), furDark, hoofMat);
            _legBL = CreateLeg("Leg_BL", new Vector3(-0.30f, -0.18f, -0.44f), furDark, hoofMat);
            _legBR = CreateLeg("Leg_BR", new Vector3(0.30f, -0.18f, -0.44f), furDark, hoofMat);
        }

        private Transform CreateLeg(string legName, Vector3 localPos, Material legMat, Material hoofMat)
        {
            GameObject pivot = new GameObject(legName);
            pivot.transform.SetParent(_bodyPivot, false);
            pivot.transform.localPosition = localPos;

            TrainingVisualUtils.CreatePart("UpperLeg", PrimitiveType.Cylinder, pivot.transform,
                new Vector3(0f, -0.24f, 0f), Vector3.zero, new Vector3(0.18f, 0.28f, 0.18f), legMat);
            TrainingVisualUtils.CreatePart("Hoof", PrimitiveType.Cube, pivot.transform,
                new Vector3(0f, -0.50f, 0.03f), Vector3.zero, new Vector3(0.16f, 0.12f, 0.20f), hoofMat);
            return pivot.transform;
        }

        private void CacheParts()
        {
            if (_bodyPivot == null) return;
            _headPivot = _bodyPivot.Find("BoarHeadPivot");
            _tailPivot = _bodyPivot.Find("BoarTailPivot");
            _legFL = _bodyPivot.Find("Leg_FL");
            _legFR = _bodyPivot.Find("Leg_FR");
            _legBL = _bodyPivot.Find("Leg_BL");
            _legBR = _bodyPivot.Find("Leg_BR");
            if (_dustMat == null)
            {
                _dustMat = TrainingVisualUtils.CreateMaterial(new Color(0.56f, 0.46f, 0.34f), 0.05f);
            }
        }

        public void SetMotionState(float forwardSpeed, bool activeChase, bool lunging)
        {
            if (_isDead) return;
            _currentSpeed = forwardSpeed;
            _isChargingActive = activeChase;
            _isLunging = lunging;
        }

        public void TriggerNearMissSwipe(float side)
        {
            _swipeSide = side >= 0f ? 1f : -1f;
            _swipeTimer = 0.42f;
            for (int i = 0; i < 4; i++)
            {
                SpawnDustPuff();
            }
        }

        public void ClearDustPuffs()
        {
            for (int i = 0; i < _dustPuffs.Count; i++)
            {
                if (_dustPuffs[i].Go != null) Destroy(_dustPuffs[i].Go);
            }
            _dustPuffs.Clear();
        }

        private void Update()
        {
            if (_bodyPivot == null) return;

            float dt = Time.deltaTime;

            if (_isDead)
            {
                UpdateDeathPose(dt);
                UpdateDustPuffs(dt);
                return;
            }

            float speedNorm = Mathf.Clamp01(_currentSpeed / 12f);

            if (_isChargingActive && _currentSpeed > 0.2f)
            {
                _gallopPhase += dt * (11f + _currentSpeed * 0.95f);

                // Dörtnala gövde salınımı (ön/arka ritmik zıplama)
                float bounce = Mathf.Abs(Mathf.Sin(_gallopPhase)) * 0.14f * speedNorm;
                float pitch = Mathf.Sin(_gallopPhase) * 9.5f * speedNorm;
                float roll = Mathf.Cos(_gallopPhase * 0.5f) * 4.5f * speedNorm;

                _bodyPivot.localPosition = new Vector3(0f, 0.72f + bounce, 0f);
                _bodyPivot.localRotation = Quaternion.Euler(pitch, 0f, roll);

                float frontSwingL = Mathf.Sin(_gallopPhase) * 48f * speedNorm;
                float frontSwingR = Mathf.Sin(_gallopPhase + 0.45f) * 48f * speedNorm;
                float backSwingL = Mathf.Sin(_gallopPhase + Mathf.PI) * 46f * speedNorm;
                float backSwingR = Mathf.Sin(_gallopPhase + Mathf.PI + 0.45f) * 46f * speedNorm;

                if (_legFL != null) _legFL.localRotation = Quaternion.Euler(frontSwingL, 0f, 0f);
                if (_legFR != null) _legFR.localRotation = Quaternion.Euler(frontSwingR, 0f, 0f);
                if (_legBL != null) _legBL.localRotation = Quaternion.Euler(backSwingL, 0f, 0f);
                if (_legBR != null) _legBR.localRotation = Quaternion.Euler(backSwingR, 0f, 0f);

                // Toynak toz bulutları
                _dustSpawnTimer -= dt;
                if (_dustSpawnTimer <= 0f)
                {
                    _dustSpawnTimer = _isLunging ? 0.055f : 0.095f;
                    SpawnDustPuff();
                }
            }
            else
            {
                // Soluklanma / bekleme animasyonu
                float idleBreath = Mathf.Sin(Time.time * 5.2f) * 0.025f;
                _bodyPivot.localPosition = Vector3.Lerp(_bodyPivot.localPosition, new Vector3(0f, 0.72f + idleBreath, 0f), dt * 8f);
                _bodyPivot.localRotation = Quaternion.Slerp(_bodyPivot.localRotation, Quaternion.identity, dt * 8f);
                if (_legFL != null) _legFL.localRotation = Quaternion.Slerp(_legFL.localRotation, Quaternion.identity, dt * 8f);
                if (_legFR != null) _legFR.localRotation = Quaternion.Slerp(_legFR.localRotation, Quaternion.identity, dt * 8f);
                if (_legBL != null) _legBL.localRotation = Quaternion.Slerp(_legBL.localRotation, Quaternion.identity, dt * 8f);
                if (_legBR != null) _legBR.localRotation = Quaternion.Slerp(_legBR.localRotation, Quaternion.identity, dt * 8f);
            }

            // Toslama hamlesinde başını tehditkâr biçimde aşağı eğer ve kıl payı hamlede kafasını sallar
            _lungeHeadBlend = Mathf.MoveTowards(_lungeHeadBlend, _isLunging ? 1f : 0f, dt * 6f);
            float swipeYaw = 0f;
            if (_swipeTimer > 0f)
            {
                _swipeTimer = Mathf.Max(0f, _swipeTimer - dt);
                swipeYaw = Mathf.Sin((_swipeTimer / 0.42f) * Mathf.PI) * 38f * _swipeSide;
            }
            if (_headPivot != null)
            {
                float headPitch = Mathf.Lerp(0f, 26f, _lungeHeadBlend) + Mathf.Sin(_gallopPhase * 1.1f) * 4f * speedNorm;
                _headPivot.localRotation = Quaternion.Euler(headPitch, swipeYaw, 0f);
            }

            if (_tailPivot != null)
            {
                float tailWag = Mathf.Sin(Time.time * 16f) * 18f;
                _tailPivot.localRotation = Quaternion.Euler(0f, tailWag, 0f);
            }

            UpdateDustPuffs(dt);
        }

        private void UpdateDeathPose(float dt)
        {
            _deathTimer += dt;

            // Koşu hızıyla öne/yana kayma (sürtünmeyle yavaşlar)
            if (_deathSlideVelocity.sqrMagnitude > 0.0001f)
            {
                Vector3 p = transform.position + _deathSlideVelocity * dt;
                p.y = 0f;
                transform.position = p;
                _deathSlideVelocity = Vector3.MoveTowards(_deathSlideVelocity, Vector3.zero, dt * 7.5f);

                _dustSpawnTimer -= dt;
                if (_dustSpawnTimer <= 0f && _deathSlideVelocity.magnitude > 0.8f)
                {
                    _dustSpawnTimer = 0.07f;
                    SpawnDustPuff();
                }
            }

            // 1) Tökezleme: burun yere çakılır  2) Yana devrilme
            float stagger = Mathf.Clamp01(_deathTimer / 0.30f);
            float staggerWave = Mathf.Sin(stagger * Mathf.PI);
            float fall = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((_deathTimer - 0.22f) / 0.55f));

            float pitch = staggerWave * 22f * (1f - fall) + 4f * fall;
            float roll = 86f * _deathFallSide * fall;
            float bodyY = Mathf.Lerp(0.72f, 0.46f, fall) - staggerWave * 0.10f * (1f - fall);
            _bodyPivot.localPosition = new Vector3(0f, bodyY, 0f);
            _bodyPivot.localRotation = Quaternion.Euler(pitch, 0f, roll);

            // Son tekmeler, sonra hareketsiz
            float kick = 0f;
            if (_deathTimer > 0.8f && _deathTimer < 2.6f)
            {
                float fade = 1f - (_deathTimer - 0.8f) / 1.8f;
                kick = Mathf.Sin(_deathTimer * 17f) * 24f * fade;
            }
            float splay = 18f * fall;
            if (_legFL != null) _legFL.localRotation = Quaternion.Euler(splay + kick, 0f, 0f);
            if (_legFR != null) _legFR.localRotation = Quaternion.Euler(splay - kick * 0.7f, 0f, 0f);
            if (_legBL != null) _legBL.localRotation = Quaternion.Euler(-splay - kick * 0.8f, 0f, 0f);
            if (_legBR != null) _legBR.localRotation = Quaternion.Euler(-splay + kick * 0.6f, 0f, 0f);

            if (_headPivot != null)
            {
                float headPitch = -staggerWave * 18f + 10f * fall;
                _headPivot.localRotation = Quaternion.Euler(headPitch, staggerWave * 14f * _deathFallSide, 0f);
            }
            if (_tailPivot != null)
            {
                _tailPivot.localRotation = Quaternion.Slerp(_tailPivot.localRotation, Quaternion.identity, dt * 4f);
            }
        }

        private void SpawnDustPuff()
        {
            if (!Application.isPlaying) return;
            if (_dustMat == null)
            {
                _dustMat = TrainingVisualUtils.CreateMaterial(new Color(0.56f, 0.46f, 0.34f), 0.05f);
            }

            Vector3 backDir = -transform.forward;
            Vector3 rightDir = transform.right;
            Vector3 spawnPos = transform.position + backDir * 0.58f + rightDir * Random.Range(-0.40f, 0.40f) + Vector3.up * 0.14f;
            GameObject puff = TrainingVisualUtils.CreatePart("BoarDust", PrimitiveType.Sphere, null,
                spawnPos, Vector3.zero, Vector3.one * Random.Range(0.20f, 0.36f), _dustMat);

            _dustPuffs.Add(new DustPuff
            {
                Go = puff,
                Velocity = backDir * Random.Range(0.7f, 1.9f) + rightDir * Random.Range(-0.8f, 0.8f) + Vector3.up * Random.Range(0.55f, 1.3f),
                Life = 0f,
                MaxLife = Random.Range(0.32f, 0.50f)
            });
        }

        private void UpdateDustPuffs(float dt)
        {
            for (int i = _dustPuffs.Count - 1; i >= 0; i--)
            {
                DustPuff p = _dustPuffs[i];
                p.Life += dt;
                if (p.Go == null || p.Life >= p.MaxLife)
                {
                    if (p.Go != null) Destroy(p.Go);
                    _dustPuffs.RemoveAt(i);
                    continue;
                }

                float t = p.Life / p.MaxLife;
                p.Go.transform.position += p.Velocity * dt;
                p.Go.transform.localScale = Vector3.one * Mathf.Lerp(0.28f, 0.01f, t);
                _dustPuffs[i] = p;
            }
        }
    }
}
