using System;
using Game.Core;
using UnityEngine;

namespace MiniGames.Battlefield
{
    /// <summary>
    /// Birinci şahıs kılıç (hafif eğri, ağır). Sol tık / RT ile savrulur: yavaş kaldırış (kılıcın ağırlığı), hızlı yatay
    /// kesiş, ağır dönüş. Kesişin ortasında OnStrike çağrılır (isabet denetimi yöneticide). Savuruşlar sağdan sola /
    /// soldan sağa sırayla. Sonda "Held" duruşu: kılıç yatay, gözün önünde (ağırlığına bakılır).
    /// </summary>
    public class BattlefieldSword : MonoBehaviour
    {
        public event Action<int> OnStrike;

        private const float Windup = 0.16f;
        private const float Slash = 0.17f;
        private const float Recover = 0.32f;

        private Transform _pivot;
        private float _t = -1f;
        private int _dir = 1;
        private bool _struck;
        private float _show;       // 0 kınında (görünmez), 1 elde
        private float _showTarget;
        private float _held;       // 0 dinlenme, 1 gözün önünde yatay
        private float _heldTarget;
        private FirstPersonHorseRider _rider;

        public bool Swinging => _t >= 0f;
        public bool Shown => _showTarget > 0.5f;

        public static BattlefieldSword Create(Camera cam, FirstPersonHorseRider rider)
        {
            GameObject go = new GameObject("BF_Sword");
            go.transform.SetParent(cam.transform, false);
            BattlefieldSword s = go.AddComponent<BattlefieldSword>();
            s._rider = rider;
            s.Build();
            s.ApplyPose(0f);
            return s;
        }

        private void Build()
        {
            Material steel = BattlefieldMaterials.Get(new Color(0.76f, 0.78f, 0.80f), 0.85f, 0.9f);
            Material gold = BattlefieldMaterials.Get(new Color(0.80f, 0.64f, 0.28f), 0.6f, 0.75f);
            Material grip = BattlefieldMaterials.Get(new Color(0.16f, 0.10f, 0.07f), 0.3f);
            Material glove = BattlefieldMaterials.Get(new Color(0.30f, 0.20f, 0.12f), 0.2f);
            Material sleeve = BattlefieldMaterials.Get(new Color(0.48f, 0.10f, 0.10f), 0.15f);

            _pivot = new GameObject("SwordPivot").transform;
            _pivot.SetParent(transform, false);
            Transform p = _pivot;
            TrainingVisualUtils.CreatePart("Grip", PrimitiveType.Cube, p, new Vector3(0f, -0.06f, 0f), Vector3.zero, new Vector3(0.032f, 0.13f, 0.032f), grip);
            TrainingVisualUtils.CreatePart("Pommel", PrimitiveType.Sphere, p, new Vector3(0f, -0.13f, 0.006f), Vector3.zero, new Vector3(0.045f, 0.04f, 0.045f), gold);
            TrainingVisualUtils.CreatePart("Guard", PrimitiveType.Cube, p, new Vector3(0f, 0.012f, 0f), Vector3.zero, new Vector3(0.13f, 0.022f, 0.035f), gold);
            TrainingVisualUtils.CreatePart("Blade1", PrimitiveType.Cube, p, new Vector3(0f, 0.2f, 0f), Vector3.zero, new Vector3(0.036f, 0.36f, 0.01f), steel);
            TrainingVisualUtils.CreatePart("Blade2", PrimitiveType.Cube, p, new Vector3(0f, 0.52f, 0.016f), new Vector3(-6f, 0f, 0f), new Vector3(0.034f, 0.3f, 0.01f), steel);
            TrainingVisualUtils.CreatePart("Blade3", PrimitiveType.Cube, p, new Vector3(0f, 0.76f, 0.05f), new Vector3(-14f, 0f, 0f), new Vector3(0.03f, 0.2f, 0.009f), steel);
            TrainingVisualUtils.CreatePart("Tip", PrimitiveType.Cube, p, new Vector3(0f, 0.88f, 0.083f), new Vector3(-22f, 0f, 45f), new Vector3(0.02f, 0.06f, 0.008f), steel);
            TrainingVisualUtils.CreatePart("Fist", PrimitiveType.Cube, p, new Vector3(0f, -0.05f, 0f), Vector3.zero, new Vector3(0.085f, 0.1f, 0.09f), glove);
            TrainingVisualUtils.CreatePart("Sleeve", PrimitiveType.Cube, p, new Vector3(0.02f, -0.14f, -0.2f), new Vector3(-50f, 0f, 0f), new Vector3(0.11f, 0.11f, 0.34f), sleeve);
        }

        public void Show(bool on)
        {
            _showTarget = on ? 1f : 0f;
        }

        public void ShowImmediate(bool on)
        {
            _show = _showTarget = on ? 1f : 0f;
            ApplyPose(0f);
        }

        /// <summary>Kılıcı gözün önüne kaldırır (yatay; ağırlığına bakılır).</summary>
        public void Hold(bool on)
        {
            _heldTarget = on ? 1f : 0f;
        }

        public bool TrySwing()
        {
            if (_t >= 0f || _show < 0.8f || _held > 0.1f) return false;
            _t = 0f;
            _struck = false;
            return true;
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            _show = Mathf.MoveTowards(_show, _showTarget, dt * 2.5f);
            _held = Mathf.MoveTowards(_held, _heldTarget, dt * 0.45f);
            if (_t >= 0f)
            {
                float prev = _t;
                _t += dt;
                if (!_struck && _t >= Windup + Slash * 0.45f)
                {
                    _struck = true;
                    if (OnStrike != null) OnStrike(_dir);
                }
                if (prev < Windup && _t >= Windup && _rider != null) _rider.Kick(0.6f, -2.2f * _dir); // kılıcın ağırlığı gövdeyi çeker
                if (_t >= Windup + Slash + Recover)
                {
                    _t = -1f;
                    _dir = -_dir;
                }
            }
            ApplyPose(dt);
        }

        private void ApplyPose(float dt)
        {
            if (_pivot == null) return;
            bool visible = _show > 0.01f;
            if (_pivot.gameObject.activeSelf != visible) _pivot.gameObject.SetActive(visible);
            if (!visible) return;

            // dinlenme: sağda, dik, hafif geriye yatık
            Vector3 restPos = new Vector3(0.34f, -0.40f, 0.52f);
            Quaternion restRot = Quaternion.Euler(-18f, 0f, -14f);
            Vector3 pos = restPos;
            Quaternion rot = restRot;

            if (_t >= 0f)
            {
                float d = _dir;
                Vector3 windPos = new Vector3(0.46f * d, -0.12f, 0.34f);
                Quaternion windRot = Quaternion.Euler(30f, 100f * d, -20f * d);
                Vector3 endPos = new Vector3(-0.36f * d, -0.34f, 0.5f);
                Quaternion endRot = Quaternion.Euler(82f, -75f * d, 0f);
                if (_t < Windup)
                {
                    float k = _t / Windup;
                    k = 1f - (1f - k) * (1f - k); // yavaş kalkış
                    Vector3 startPos = (d > 0f) ? restPos : new Vector3(-0.1f, -0.42f, 0.5f);
                    pos = Vector3.Lerp(startPos, windPos, k);
                    rot = Quaternion.Slerp(restRot, windRot, k);
                }
                else if (_t < Windup + Slash)
                {
                    float k = (_t - Windup) / Slash;
                    k = k * k * (3f - 2f * k);
                    // yay çizerek kes: ortada daha önde
                    pos = Vector3.Lerp(windPos, endPos, k) + new Vector3(0f, 0f, Mathf.Sin(k * Mathf.PI) * 0.28f);
                    Quaternion mid = Quaternion.Euler(80f, 0f, 0f);
                    rot = k < 0.5f ? Quaternion.Slerp(windRot, mid, k * 2f) : Quaternion.Slerp(mid, endRot, (k - 0.5f) * 2f);
                }
                else
                {
                    float k = (_t - Windup - Slash) / Recover;
                    k = k * k * (3f - 2f * k);
                    pos = Vector3.Lerp(endPos, restPos, k);
                    rot = Quaternion.Slerp(endRot, restRot, k);
                }
            }

            // gözün önünde yatay (ağırlığından yavaşça sarkar)
            if (_held > 0f)
            {
                float hk = _held * _held * (3f - 2f * _held);
                float sag = Mathf.Sin(Time.time * 0.7f) * 0.008f + hk * 0.02f;
                Vector3 heldPos = new Vector3(0.16f, -0.2f - sag, 0.5f);
                Quaternion heldRot = Quaternion.Euler(84f, -78f, -8f);
                pos = Vector3.Lerp(pos, heldPos, hk);
                rot = Quaternion.Slerp(rot, heldRot, hk);
            }

            // kınından çıkış / kına giriş: aşağıdan gelir
            float s = _show * _show * (3f - 2f * _show);
            pos += new Vector3(0f, -0.6f * (1f - s), -0.1f * (1f - s));
            _pivot.localPosition = pos;
            _pivot.localRotation = rot;
        }
    }
}
