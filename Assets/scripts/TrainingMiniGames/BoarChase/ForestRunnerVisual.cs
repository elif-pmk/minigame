using TrainingMiniGames.Core;
using UnityEngine;

namespace TrainingMiniGames.BoarChase
{
    public class ForestRunnerVisual : MonoBehaviour
    {
        private Transform _rigRoot;
        private Transform _headPivot;
        private Transform _cloakPivot;
        private Transform _armL;
        private Transform _armR;
        private Transform _legL;
        private Transform _legR;

        private float _runPhase;
        private float _forwardSpeed;
        private float _lateralLean;
        private bool _isGrounded = true;
        private bool _isStumbling;
        private bool _isKnockedDown;
        private bool _glancingBack;

        public void BuildVisualsIfNeeded()
        {
            if (_rigRoot != null) return;

            Transform existing = transform.Find("RunnerRig");
            if (existing != null)
            {
                _rigRoot = existing;
                CacheParts();
                return;
            }

            Material tunicMat = TrainingVisualUtils.CreateMaterial(new Color(0.22f, 0.36f, 0.48f), 0.22f);
            Material cloakMat = TrainingVisualUtils.CreateMaterial(new Color(0.56f, 0.16f, 0.15f), 0.18f);
            Material pantsMat = TrainingVisualUtils.CreateMaterial(new Color(0.24f, 0.20f, 0.16f), 0.16f);
            Material leatherMat = TrainingVisualUtils.CreateMaterial(new Color(0.30f, 0.19f, 0.11f), 0.24f);
            Material skinMat = TrainingVisualUtils.CreateMaterial(new Color(0.88f, 0.72f, 0.58f), 0.20f);
            Material hairMat = TrainingVisualUtils.CreateMaterial(new Color(0.20f, 0.13f, 0.08f), 0.18f);

            GameObject rigGo = new GameObject("RunnerRig");
            rigGo.transform.SetParent(transform, false);
            _rigRoot = rigGo.transform;

            // Gövde
            TrainingVisualUtils.CreatePart("Torso", PrimitiveType.Cube, _rigRoot,
                new Vector3(0f, 1.15f, 0f), Vector3.zero, new Vector3(0.46f, 0.62f, 0.28f), tunicMat);
            TrainingVisualUtils.CreatePart("Belt", PrimitiveType.Cube, _rigRoot,
                new Vector3(0f, 0.88f, 0f), Vector3.zero, new Vector3(0.49f, 0.11f, 0.31f), leatherMat);
            TrainingVisualUtils.CreatePart("Backpack", PrimitiveType.Cube, _rigRoot,
                new Vector3(0f, 1.18f, -0.20f), Vector3.zero, new Vector3(0.32f, 0.38f, 0.16f), leatherMat);

            // Rüzgârda Savrulan Pelerin
            GameObject cloakGo = new GameObject("CloakPivot");
            cloakGo.transform.SetParent(_rigRoot, false);
            cloakGo.transform.localPosition = new Vector3(0f, 1.44f, -0.16f);
            _cloakPivot = cloakGo.transform;
            TrainingVisualUtils.CreatePart("CloakMesh", PrimitiveType.Cube, _cloakPivot,
                new Vector3(0f, -0.40f, -0.06f), new Vector3(12f, 0f, 0f), new Vector3(0.48f, 0.82f, 0.05f), cloakMat);

            // Baş
            GameObject headGo = new GameObject("HeadPivot");
            headGo.transform.SetParent(_rigRoot, false);
            headGo.transform.localPosition = new Vector3(0f, 1.52f, 0f);
            _headPivot = headGo.transform;
            TrainingVisualUtils.CreatePart("Head", PrimitiveType.Sphere, _headPivot,
                new Vector3(0f, 0.16f, 0f), Vector3.zero, new Vector3(0.32f, 0.34f, 0.32f), skinMat);
            TrainingVisualUtils.CreatePart("HairCap", PrimitiveType.Sphere, _headPivot,
                new Vector3(0f, 0.21f, -0.03f), Vector3.zero, new Vector3(0.34f, 0.24f, 0.34f), hairMat);

            // Kollar
            _armL = CreateLimb("Arm_L", new Vector3(-0.31f, 1.38f, 0f), new Vector3(0.14f, 0.52f, 0.14f), tunicMat, skinMat, false);
            _armR = CreateLimb("Arm_R", new Vector3(0.31f, 1.38f, 0f), new Vector3(0.14f, 0.52f, 0.14f), tunicMat, skinMat, false);

            // Bacaklar
            _legL = CreateLimb("Leg_L", new Vector3(-0.14f, 0.82f, 0f), new Vector3(0.17f, 0.72f, 0.18f), pantsMat, leatherMat, true);
            _legR = CreateLimb("Leg_R", new Vector3(0.14f, 0.82f, 0f), new Vector3(0.17f, 0.72f, 0.18f), pantsMat, leatherMat, true);
        }

        private Transform CreateLimb(string name, Vector3 pos, Vector3 scale, Material mainMat, Material endMat, bool isLeg)
        {
            GameObject pivot = new GameObject(name);
            pivot.transform.SetParent(_rigRoot, false);
            pivot.transform.localPosition = pos;

            TrainingVisualUtils.CreatePart("Shaft", PrimitiveType.Cube, pivot.transform,
                new Vector3(0f, -scale.y * 0.45f, 0f), Vector3.zero, scale, mainMat);

            if (isLeg)
            {
                TrainingVisualUtils.CreatePart("Boot", PrimitiveType.Cube, pivot.transform,
                    new Vector3(0f, -scale.y + 0.04f, 0.06f), Vector3.zero, new Vector3(0.18f, 0.16f, 0.28f), endMat);
            }
            else
            {
                TrainingVisualUtils.CreatePart("Hand", PrimitiveType.Sphere, pivot.transform,
                    new Vector3(0f, -scale.y + 0.02f, 0f), Vector3.zero, new Vector3(0.12f, 0.12f, 0.12f), endMat);
            }

            return pivot.transform;
        }

        private void CacheParts()
        {
            if (_rigRoot == null) return;
            _headPivot = _rigRoot.Find("HeadPivot");
            _cloakPivot = _rigRoot.Find("CloakPivot");
            _armL = _rigRoot.Find("Arm_L");
            _armR = _rigRoot.Find("Arm_R");
            _legL = _rigRoot.Find("Leg_L");
            _legR = _rigRoot.Find("Leg_R");
        }

        public void SetAnimationState(
            float forwardSpeed,
            float lateralVelocity,
            bool isGrounded,
            bool isStumbling,
            bool isKnockedDown,
            bool glancingBack)
        {
            _forwardSpeed = forwardSpeed;
            _lateralLean = Mathf.Clamp(-lateralVelocity * 3.8f, -18f, 18f);
            _isGrounded = isGrounded;
            _isStumbling = isStumbling;
            _isKnockedDown = isKnockedDown;
            _glancingBack = glancingBack;
        }

        private void Update()
        {
            if (_rigRoot == null) return;
            float dt = Time.deltaTime;

            if (_isKnockedDown)
            {
                _rigRoot.localPosition = Vector3.Lerp(_rigRoot.localPosition, new Vector3(0f, 0.25f, 0f), dt * 7f);
                _rigRoot.localRotation = Quaternion.Slerp(_rigRoot.localRotation, Quaternion.Euler(82f, 18f, 0f), dt * 7f);
                return;
            }

            float speedNorm = Mathf.Clamp01(_forwardSpeed / 12f);
            if (_forwardSpeed > 0.25f)
            {
                _runPhase += dt * (8.5f + _forwardSpeed * 0.92f);
            }

            float forwardLean = Mathf.Lerp(2f, 17f, speedNorm) + (_isStumbling ? 16f : 0f);
            float bounce = (_isGrounded && _forwardSpeed > 0.3f) ? Mathf.Abs(Mathf.Sin(_runPhase)) * 0.11f * speedNorm : 0f;
            float stumbleRoll = _isStumbling ? Mathf.Sin(Time.time * 28f) * 14f : 0f;

            _rigRoot.localPosition = Vector3.Lerp(_rigRoot.localPosition, new Vector3(0f, bounce, 0f), dt * 16f);
            _rigRoot.localRotation = Quaternion.Slerp(
                _rigRoot.localRotation,
                Quaternion.Euler(forwardLean, 0f, _lateralLean + stumbleRoll),
                dt * 12f);

            if (!_isGrounded)
            {
                // Zıplama pozu
                if (_legL != null) _legL.localRotation = Quaternion.Slerp(_legL.localRotation, Quaternion.Euler(-48f, 0f, 0f), dt * 14f);
                if (_legR != null) _legR.localRotation = Quaternion.Slerp(_legR.localRotation, Quaternion.Euler(28f, 0f, 0f), dt * 14f);
                if (_armL != null) _armL.localRotation = Quaternion.Slerp(_armL.localRotation, Quaternion.Euler(-65f, 0f, -16f), dt * 14f);
                if (_armR != null) _armR.localRotation = Quaternion.Slerp(_armR.localRotation, Quaternion.Euler(-65f, 0f, 16f), dt * 14f);
            }
            else if (_forwardSpeed > 0.3f)
            {
                float legSwing = Mathf.Sin(_runPhase) * 54f * speedNorm;
                float armSwing = Mathf.Sin(_runPhase) * 58f * speedNorm;

                if (_legL != null) _legL.localRotation = Quaternion.Euler(legSwing, 0f, 0f);
                if (_legR != null) _legR.localRotation = Quaternion.Euler(-legSwing, 0f, 0f);
                if (_armL != null) _armL.localRotation = Quaternion.Euler(-armSwing, 0f, 0f);
                if (_armR != null) _armR.localRotation = Quaternion.Euler(armSwing, 0f, 0f);
            }
            else
            {
                if (_legL != null) _legL.localRotation = Quaternion.Slerp(_legL.localRotation, Quaternion.identity, dt * 10f);
                if (_legR != null) _legR.localRotation = Quaternion.Slerp(_legR.localRotation, Quaternion.identity, dt * 10f);
                if (_armL != null) _armL.localRotation = Quaternion.Slerp(_armL.localRotation, Quaternion.identity, dt * 10f);
                if (_armR != null) _armR.localRotation = Quaternion.Slerp(_armR.localRotation, Quaternion.identity, dt * 10f);
            }

            // Pelerin dalgalanması
            if (_cloakPivot != null)
            {
                float cloakLift = Mathf.Lerp(6f, 44f, speedNorm) + Mathf.Sin(_runPhase * 1.4f) * 9f * speedNorm;
                _cloakPivot.localRotation = Quaternion.Euler(cloakLift, 0f, -_lateralLean * 0.6f);
            }

            // Domuz çok yaklaştığında veya introda omzunun üzerinden arkaya bakış!
            if (_headPivot != null)
            {
                Quaternion targetHeadRot = _glancingBack ? Quaternion.Euler(4f, 138f, 0f) : Quaternion.identity;
                _headPivot.localRotation = Quaternion.Slerp(_headPivot.localRotation, targetHeadRot, dt * 8f);
            }
        }
    }
}
