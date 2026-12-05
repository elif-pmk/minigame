using Game.Core;
using UnityEngine;

namespace MiniGames.Archery
{
    /// <summary>
    /// Birinci şahıs Türk (kompozit, "kepaze" değil gerçek savaş) yayı: kısa, güçlü kıvrık; sırtı laklı koyu kızıl-kahve,
    /// karnı boynuz rengi, uçlarda öne kıvrılan sert "kasan"lar (siyah), deri sargılı kabza ve altın bilezikler.
    /// Sol el kabzayı tutar; sağ el başparmakla (kemik zihgir yüzüklü) kirişi çeker. Gerildikçe kollar esner, kasanlar döner,
    /// kiriş köprüden kalkar. Bırakışta kısa yay düşüşü ve titreşim; yeni ok aşağıdan kayarak takılır.
    /// </summary>
    public class ArcheryBowVisual : MonoBehaviour
    {
        private Transform _bowPivot;
        private Transform _nockedArrow;
        private LineRenderer _stringLine;
        private Transform _rightHand;

        // Kolların (üst kol; alt kol aynalanır) dinlenme noktaları: (y, z) — z + hedefe doğru, kiriş -z tarafında
        private static readonly Vector2[] LimbRest =
        {
            new Vector2(0.070f, 0.000f),   // kabzanın üstü
            new Vector2(0.150f, -0.012f),
            new Vector2(0.230f, -0.040f),
            new Vector2(0.300f, -0.080f),
            new Vector2(0.355f, -0.120f),  // diz (kiriş köprüsü)
            new Vector2(0.410f, -0.104f),  // kasan
            new Vector2(0.462f, -0.066f)   // uç (kiriş burada bağlı)
        };
        private const int KneeIndex = 4;
        private const float BraceZ = -0.124f;
        private const float MaxPull = 0.36f;

        private Transform[] _upperSeg;
        private Transform[] _lowerSeg;
        private Transform[] _upperBelly;
        private Transform[] _lowerBelly;
        private readonly Vector3[] _upperPts = new Vector3[7];
        private readonly Vector3[] _lowerPts = new Vector3[7];

        private Vector3 _restLocalPos = new Vector3(-0.25f, -0.27f, 0.64f);
        private Vector3 _drawLocalPos = new Vector3(-0.15f, -0.12f, 0.66f);

        private float _drawAmount;
        private float _poseDraw;          // gövde/kol duruşu: yumuşak takip
        private float _stringDraw;        // kiriş: gerilirken birebir, bırakınca bir anda
        private float _twitchTimer;
        private Vector2 _twitchDirection;
        private bool _arrowVisible = true;
        private float _releaseTimer;
        private float _nockInTimer;

        public Vector3 ArrowSpawnWorldPos => _nockedArrow != null
            ? _nockedArrow.TransformPoint(new Vector3(0f, 0f, ArcheryArrow.ArrowLength - 0.1f))
            : transform.position + transform.forward * 0.8f;

        public void BuildVisuals(Transform cameraTransform)
        {
            if (_bowPivot != null) return;

            transform.SetParent(cameraTransform, false);
            transform.localPosition = Vector3.zero;
            transform.localRotation = Quaternion.identity;

            GameObject pivotGo = new GameObject("BowPivot");
            pivotGo.transform.SetParent(transform, false);
            pivotGo.transform.localPosition = _restLocalPos;
            _bowPivot = pivotGo.transform;

            Material lacquer = TrainingVisualUtils.CreateMaterial(new Color(0.34f, 0.12f, 0.08f), 0.55f);
            Material horn = TrainingVisualUtils.CreateMaterial(new Color(0.56f, 0.50f, 0.42f), 0.45f);
            Material siyahWood = TrainingVisualUtils.CreateMaterial(new Color(0.20f, 0.12f, 0.08f), 0.4f);
            Material gripLeather = TrainingVisualUtils.CreateMaterial(new Color(0.17f, 0.11f, 0.07f), 0.2f);
            Material gold = TrainingVisualUtils.CreateMaterial(new Color(0.74f, 0.57f, 0.26f), 0.6f, 0.75f);
            Material bone = TrainingVisualUtils.CreateMaterial(new Color(0.86f, 0.82f, 0.70f), 0.5f);
            Material skin = TrainingVisualUtils.CreateMaterial(new Color(0.78f, 0.60f, 0.47f), 0.18f);
            Material sleeve = TrainingVisualUtils.CreateMaterial(new Color(0.20f, 0.27f, 0.24f), 0.1f);
            Material cuff = TrainingVisualUtils.CreateMaterial(new Color(0.66f, 0.52f, 0.26f), 0.35f, 0.3f);

            // Kabza: deri sargı, iki altın bilezik
            TrainingVisualUtils.CreatePart("Grip", PrimitiveType.Cylinder, _bowPivot,
                Vector3.zero, Vector3.zero, new Vector3(0.036f, 0.075f, 0.042f), gripLeather);
            TrainingVisualUtils.CreatePart("GripBandTop", PrimitiveType.Cylinder, _bowPivot,
                new Vector3(0f, 0.072f, 0f), Vector3.zero, new Vector3(0.04f, 0.006f, 0.046f), gold);
            TrainingVisualUtils.CreatePart("GripBandBottom", PrimitiveType.Cylinder, _bowPivot,
                new Vector3(0f, -0.072f, 0f), Vector3.zero, new Vector3(0.04f, 0.006f, 0.046f), gold);

            // Kollar: sırt (lak) + karın (boynuz) şeritleri; kasanlar koyu ahşap; köprüde kemik
            int segs = LimbRest.Length - 1;
            _upperSeg = new Transform[segs];
            _lowerSeg = new Transform[segs];
            _upperBelly = new Transform[KneeIndex];
            _lowerBelly = new Transform[KneeIndex];
            for (int i = 0; i < segs; i++)
            {
                Material m = i < KneeIndex ? lacquer : siyahWood;
                _upperSeg[i] = TrainingVisualUtils.CreatePart("UpperLimb_" + i, PrimitiveType.Cylinder, _bowPivot, Vector3.zero, Vector3.zero, Vector3.one, m).transform;
                _lowerSeg[i] = TrainingVisualUtils.CreatePart("LowerLimb_" + i, PrimitiveType.Cylinder, _bowPivot, Vector3.zero, Vector3.zero, Vector3.one, m).transform;
                if (i < KneeIndex)
                {
                    _upperBelly[i] = TrainingVisualUtils.CreatePart("UpperBelly_" + i, PrimitiveType.Cylinder, _bowPivot, Vector3.zero, Vector3.zero, Vector3.one, horn).transform;
                    _lowerBelly[i] = TrainingVisualUtils.CreatePart("LowerBelly_" + i, PrimitiveType.Cylinder, _bowPivot, Vector3.zero, Vector3.zero, Vector3.one, horn).transform;
                }
            }
            // Kiriş köprüleri (kemik) ve uçlardaki altın süs, kollarla birlikte güncellenmez: dize bağlanır (aşağıda)
            _bridgeTop = TrainingVisualUtils.CreatePart("BridgeTop", PrimitiveType.Cube, _bowPivot, Vector3.zero, Vector3.zero, new Vector3(0.03f, 0.012f, 0.018f), bone).transform;
            _bridgeBottom = TrainingVisualUtils.CreatePart("BridgeBottom", PrimitiveType.Cube, _bowPivot, Vector3.zero, Vector3.zero, new Vector3(0.03f, 0.012f, 0.018f), bone).transform;

            // Kiriş (ipek/sinir): 5 nokta — uç, köprü, gez, köprü, uç
            GameObject stringGo = new GameObject("BowString");
            stringGo.transform.SetParent(_bowPivot, false);
            _stringLine = stringGo.AddComponent<LineRenderer>();
            _stringLine.useWorldSpace = false;
            _stringLine.positionCount = 5;
            _stringLine.startWidth = 0.0045f;
            _stringLine.endWidth = 0.0045f;
            _stringLine.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            Shader unlit = Shader.Find("Universal Render Pipeline/Unlit");
            if (unlit == null) unlit = Shader.Find("Sprites/Default");
            Material strMat = new Material(unlit);
            Color strColor = new Color(0.80f, 0.74f, 0.60f);
            if (strMat.HasProperty("_BaseColor")) strMat.SetColor("_BaseColor", strColor);
            if (strMat.HasProperty("_Color")) strMat.SetColor("_Color", strColor);
            _stringLine.sharedMaterial = strMat;

            // Yaya takılı ok (Türk usulü: okun yeri kabzanın SAĞI). Gez yerel z = 0, temren +z.
            GameObject arrowGo = new GameObject("NockedArrow");
            arrowGo.transform.SetParent(_bowPivot, false);
            _nockedArrow = arrowGo.transform;
            GameObject model = new GameObject("Model");
            model.transform.SetParent(_nockedArrow, false);
            model.transform.localPosition = new Vector3(0f, 0f, ArcheryArrow.ArrowLength);
            ArcheryArrow.BuildModel(model.transform);
            DisableShadows(arrowGo);

            // Sol el kabzada + kaftan kolu
            TrainingVisualUtils.CreatePart("LeftFist", PrimitiveType.Sphere, _bowPivot,
                new Vector3(-0.012f, -0.004f, -0.006f), Vector3.zero, new Vector3(0.072f, 0.098f, 0.078f), skin);
            TrainingVisualUtils.CreatePart("LeftThumb", PrimitiveType.Capsule, _bowPivot,
                new Vector3(0.022f, 0.028f, 0.012f), new Vector3(70f, 0f, -20f), new Vector3(0.022f, 0.026f, 0.022f), skin);
            Transform leftArm = new GameObject("LeftArm").transform;
            leftArm.SetParent(_bowPivot, false);
            leftArm.localPosition = new Vector3(-0.03f, -0.035f, -0.04f);
            leftArm.localRotation = Quaternion.FromToRotation(Vector3.up, new Vector3(-0.22f, -0.32f, -1f).normalized);
            TrainingVisualUtils.CreatePart("Cuff", PrimitiveType.Cylinder, leftArm,
                new Vector3(0f, 0.035f, 0f), Vector3.zero, new Vector3(0.088f, 0.018f, 0.088f), cuff);
            TrainingVisualUtils.CreatePart("Sleeve", PrimitiveType.Capsule, leftArm,
                new Vector3(0f, 0.26f, 0f), Vector3.zero, new Vector3(0.085f, 0.24f, 0.085f), sleeve);

            // Sağ el: başparmak kirişte (zihgirli), parmaklar başparmağı kilitler; kol kameranın sağına geri uzanır
            _rightHand = new GameObject("RightHand").transform;
            _rightHand.SetParent(_bowPivot, false);
            TrainingVisualUtils.CreatePart("RightFist", PrimitiveType.Sphere, _rightHand,
                new Vector3(0.03f, -0.018f, -0.03f), Vector3.zero, new Vector3(0.066f, 0.074f, 0.084f), skin);
            TrainingVisualUtils.CreatePart("ThumbRing", PrimitiveType.Cylinder, _rightHand,
                new Vector3(0.006f, 0.0f, -0.008f), new Vector3(0f, 0f, 90f), new Vector3(0.03f, 0.012f, 0.03f), bone);
            Transform rightArm = new GameObject("RightArm").transform;
            rightArm.SetParent(_rightHand, false);
            rightArm.localPosition = new Vector3(0.05f, -0.03f, -0.06f);
            rightArm.localRotation = Quaternion.FromToRotation(Vector3.up, new Vector3(0.75f, -0.35f, -0.55f).normalized);
            TrainingVisualUtils.CreatePart("Cuff", PrimitiveType.Cylinder, rightArm,
                new Vector3(0f, 0.02f, 0f), Vector3.zero, new Vector3(0.082f, 0.018f, 0.082f), cuff);
            TrainingVisualUtils.CreatePart("Sleeve", PrimitiveType.Capsule, rightArm,
                new Vector3(0f, 0.24f, 0f), Vector3.zero, new Vector3(0.08f, 0.22f, 0.08f), sleeve);

            DisableShadows(_bowPivot.gameObject);
            UpdateBowState(0f, true, Vector3.zero);
        }

        private Transform _bridgeTop;
        private Transform _bridgeBottom;

        private static void DisableShadows(GameObject root)
        {
            Renderer[] rs = root.GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < rs.Length; i++) rs[i].shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        public void SetDrawState(float drawAmount, bool showArrow, Vector3 aimWorldPoint)
        {
            float d = Mathf.Clamp01(drawAmount);
            if (showArrow && !_arrowVisible) _nockInTimer = 0.32f;   // yeni ok aşağıdan kayarak takılır
            _drawAmount = d;
            _arrowVisible = showArrow;
            UpdateBowState(_drawAmount, _arrowVisible, aimWorldPoint);
        }

        public void TriggerSabotageTwitch(Vector2 direction)
        {
            _twitchDirection = direction.sqrMagnitude > 0.01f ? direction.normalized : Vector2.right;
            _twitchTimer = 0.24f;
        }

        /// <summary>Bırakış: kiriş bir anda öne gelir, yay elde hafifçe öne düşer ve titrer.</summary>
        public void TriggerRelease()
        {
            _releaseTimer = 0.55f;
            _stringDraw = 0f;
        }

        private void UpdateBowState(float draw, bool showArrow, Vector3 aimWorldPoint)
        {
            if (_bowPivot == null) return;
            float dt = Time.deltaTime;

            // Kiriş: gerilirken birebir; bırakınca anında (aşağıda titreşim)
            _stringDraw = draw >= _stringDraw ? draw : Mathf.MoveTowards(_stringDraw, draw, dt * 14f);
            // Duruş: yumuşak takip (kollar kalkar / iner)
            _poseDraw = Mathf.Lerp(_poseDraw, draw > 0.01f ? Mathf.Max(0.55f, draw) : 0f, 1f - Mathf.Exp(-dt * 7f));

            Vector3 basePos = Vector3.Lerp(_restLocalPos, _drawLocalPos, _poseDraw);

            // Tam gerilmede hafif kas titremesi
            if (draw > 0.75f)
            {
                float shake = (draw - 0.75f) * 0.012f;
                basePos.x += Mathf.Sin(Time.time * 23f) * shake;
                basePos.y += Mathf.Cos(Time.time * 29f) * shake;
            }

            // Bırakış sonrası: yay öne ve aşağı "düşer", sonra yerine döner
            Vector3 releaseEuler = Vector3.zero;
            if (_releaseTimer > 0f)
            {
                _releaseTimer = Mathf.Max(0f, _releaseTimer - dt);
                float k = 1f - _releaseTimer / 0.55f;
                float drop = Mathf.Sin(Mathf.Clamp01(k * 1.6f) * Mathf.PI) * Mathf.Exp(-k * 2.5f);
                basePos += new Vector3(0f, -0.03f, 0.035f) * drop;
                releaseEuler = new Vector3(9f * drop, 0f, -3f * drop);
            }

            // Kasıtlı ıskalama anında bilek kayması
            Vector3 twitchEuler = Vector3.zero;
            if (_twitchTimer > 0f)
            {
                _twitchTimer = Mathf.Max(0f, _twitchTimer - dt);
                float t = _twitchTimer / 0.24f;
                float kick = Mathf.Sin(t * Mathf.PI);
                twitchEuler = new Vector3(-_twitchDirection.y * 10f * kick, _twitchDirection.x * 12f * kick, -8f * kick);
            }

            _bowPivot.localPosition = basePos;

            // Türk okçusu yayı hafif yatık tutar (üst uç sağa); gerdikçe dikleşir.
            float cant = Mathf.Lerp(-16f, -7f, _poseDraw);
            Quaternion targetRot = Quaternion.Euler(Mathf.Lerp(10f, 0f, _poseDraw), Mathf.Lerp(14f, 2f, _poseDraw), cant);
            if (aimWorldPoint != Vector3.zero && transform.parent != null && _poseDraw > 0.02f)
            {
                Vector3 localAimDir = transform.parent.InverseTransformDirection((aimWorldPoint - _bowPivot.position).normalized);
                if (localAimDir.sqrMagnitude > 0.001f)
                {
                    Quaternion aimRot = Quaternion.LookRotation(localAimDir, Vector3.up) * Quaternion.Euler(0f, 0f, cant);
                    targetRot = Quaternion.Slerp(targetRot, aimRot, _poseDraw);
                }
            }
            _bowPivot.localRotation = targetRot * Quaternion.Euler(twitchEuler + releaseEuler);

            // Kollar ve kiriş
            float sd = _stringDraw;
            float vibrate = _releaseTimer > 0f ? Mathf.Sin(_releaseTimer * 120f) * 0.012f * (_releaseTimer / 0.55f) : 0f;
            BuildLimbPoints(sd, 1f, _upperPts);
            BuildLimbPoints(sd, -1f, _lowerPts);
            PlaceLimb(_upperPts, _upperSeg, _upperBelly);
            PlaceLimb(_lowerPts, _lowerSeg, _lowerBelly);
            _bridgeTop.localPosition = _upperPts[KneeIndex] + new Vector3(0f, 0f, -0.006f);
            _bridgeBottom.localPosition = _lowerPts[KneeIndex] + new Vector3(0f, 0f, -0.006f);

            float pull = MaxPull * sd;
            Vector3 nock = new Vector3(0f, 0f, BraceZ - pull + vibrate);
            Vector3 topTip = _upperPts[_upperPts.Length - 1];
            Vector3 botTip = _lowerPts[_lowerPts.Length - 1];
            // Kiriş, gerilmenin başında dizdeki köprüye yaslanır; gerildikçe köprüden kalkıp uçtan doğrudan gize gider.
            float contact = Mathf.Clamp01(1f - sd * 3.2f);
            Vector3 topKnee = KneeContact(topTip, nock, _upperPts[KneeIndex], contact);
            Vector3 botKnee = KneeContact(botTip, nock, _lowerPts[KneeIndex], contact);

            if (_stringLine != null)
            {
                _stringLine.SetPosition(0, topTip);
                _stringLine.SetPosition(1, topKnee);
                _stringLine.SetPosition(2, nock);
                _stringLine.SetPosition(3, botKnee);
                _stringLine.SetPosition(4, botTip);
            }

            // Takılı ok: gezi kirişte, kabzanın sağından geçer
            if (_nockedArrow != null)
            {
                _nockedArrow.gameObject.SetActive(showArrow);
                Vector3 arrowPos = new Vector3(0.024f, 0.012f, nock.z);
                if (_nockInTimer > 0f)
                {
                    _nockInTimer = Mathf.Max(0f, _nockInTimer - dt);
                    float k = Mathf.SmoothStep(0f, 1f, _nockInTimer / 0.32f);
                    arrowPos += new Vector3(0.03f, -0.16f, -0.05f) * k;
                }
                _nockedArrow.localPosition = arrowPos;
                _nockedArrow.localRotation = Quaternion.identity;
            }

            // Sağ el gezin hemen arkasında; ok yokken de kirişte durur
            if (_rightHand != null)
            {
                _rightHand.localPosition = new Vector3(0.012f, 0.004f, nock.z - 0.012f) + (sd < 0.02f ? new Vector3(0.02f, -0.05f, -0.04f) : Vector3.zero);
                _rightHand.localRotation = Quaternion.Euler(0f, 0f, -8f * sd);
            }
        }

        private static Vector3 KneeContact(Vector3 tip, Vector3 nock, Vector3 knee, float contact)
        {
            float span = nock.y - tip.y;
            float u = Mathf.Abs(span) > 0.0001f ? Mathf.Clamp01((knee.y - tip.y) / span) : 0f;
            Vector3 straight = Vector3.Lerp(tip, nock, u);
            return Vector3.Lerp(straight, knee + new Vector3(0f, 0f, -0.01f), contact);
        }

        /// <summary>Gerilme miktarına göre kol noktaları: kollar kirişe doğru esner, kasanlar katı döner.</summary>
        private static void BuildLimbPoints(float draw, float sign, Vector3[] outPts)
        {
            // Esnek kol (0..diz)
            for (int i = 0; i <= KneeIndex; i++)
            {
                Vector2 p = LimbRest[i];
                float f = Mathf.Pow(Mathf.Clamp01((p.x - LimbRest[0].x) / (LimbRest[KneeIndex].x - LimbRest[0].x)), 1.5f);
                float z = p.y - draw * 0.085f * f;
                float y = p.x - draw * 0.018f * f;
                outPts[i] = new Vector3(0f, y * sign, z);
            }
            // Kasan: dizden itibaren katı, gerildikçe kirişe doğru döner
            Quaternion rot = Quaternion.AngleAxis(-sign * draw * 32f, Vector3.right);
            Vector3 knee = outPts[KneeIndex];
            for (int i = KneeIndex + 1; i < LimbRest.Length; i++)
            {
                Vector2 rest = LimbRest[i];
                Vector2 kRest = LimbRest[KneeIndex];
                Vector3 v = new Vector3(0f, (rest.x - kRest.x) * sign, rest.y - kRest.y);
                outPts[i] = knee + rot * v;
            }
        }

        private static void PlaceLimb(Vector3[] pts, Transform[] segs, Transform[] belly)
        {
            for (int i = 0; i < segs.Length; i++)
            {
                Vector3 a = pts[i];
                Vector3 b = pts[i + 1];
                Vector3 d = b - a;
                float len = d.magnitude;
                if (len < 0.0001f) continue;
                Quaternion rot = Quaternion.FromToRotation(Vector3.up, d / len);
                bool siyah = i >= KneeIndex;
                // Kol kesiti yassı: yanlara geniş, önden arkaya ince; uca doğru incelir.
                float taper = Mathf.Lerp(1f, 0.62f, i / (float)(segs.Length - 1));
                float width = (siyah ? 0.022f : 0.032f) * taper;
                float thick = (siyah ? 0.02f : 0.017f) * taper;
                segs[i].localPosition = (a + b) * 0.5f;
                segs[i].localRotation = rot;
                segs[i].localScale = new Vector3(width, len * 0.5f + 0.004f, thick);
                if (belly != null && i < belly.Length && belly[i] != null)
                {
                    belly[i].localPosition = (a + b) * 0.5f + new Vector3(0f, 0f, -thick * 0.45f);
                    belly[i].localRotation = rot;
                    belly[i].localScale = new Vector3(width * 0.82f, len * 0.5f + 0.004f, thick * 0.45f);
                }
            }
        }
    }
}
