using UnityEngine;

namespace MiniGames.Karakterler
{
    /// <summary>
    /// Yandan çizilmiş keçe atın üstündeki (kameraya dönen) ayakta insan rig'ini "ata binmiş" gösterir.
    /// Önden çizilmiş iki bacak atın yanına yan yana sarkınca binici ata yapıştırılmış gibi duruyordu; gerçekte yandan
    /// bakınca binicinin öbür bacağı atın gövdesinin arkasında kalır. Bu bileşen:
    ///  - atın arkasında kalan bacağı (ekranda atın kuyruğu tarafındaki) gizler,
    ///  - kalan bacağı kalçanın ortasına alır (ata ata binmiş gibi tek bacak eyerin ortasından iner),
    ///  - uyluğu atın başına doğru öne, baldırı geriye kırar (üzengideki diz).
    /// At aynalanınca (yön değiştirince) taraf da değişir. Bileşen kapatılınca rig eski hâline döner.
    /// FeltCharacterAnimator kemik dönüşlerini Update'te yazar; bu bileşen LateUpdate'te üstüne ekler.
    /// </summary>
    [DisallowMultipleComponent]
    public class FeltRiderSeat : MonoBehaviour
    {
        [Tooltip("Binicinin oturduğu atın keçe rig'i (başın ekranda hangi tarafta olduğu buradan okunur).")]
        public FeltCharacterView horse;

        [Tooltip("Uyluğun atın başına doğru öne açısı (derece).")]
        [Range(0f, 45f)] public float thighForward = 22f;

        [Tooltip("Baldırın dizden geriye kırılma açısı (derece).")]
        [Range(0f, 60f)] public float kneeBend = 30f;

        private FeltCharacterRig _rig;
        private SpriteRenderer[] _legR;
        private SpriteRenderer[] _legL;
        private Vector3 _thighRRest, _thighLRest;
        private float _centerX;
        private bool _ready;

        private readonly Quaternion[] _lastSet = new Quaternion[4];
        private readonly Quaternion[] _lastBase = new Quaternion[4];
        private readonly bool[] _hasLast = new bool[4];

        /// <summary>İnsan rig'ini ata oturt (rig yoksa ya da oturan rig'se null döner).</summary>
        public static FeltRiderSeat Seat(FeltCharacterView human, FeltCharacterView horseView)
        {
            if (human == null) return null;
            FeltCharacterRig rig = human.GetComponent<FeltCharacterRig>();
            if (rig == null || rig.seated || rig.legRight.upper == null || rig.legLeft.upper == null) return null;
            FeltRiderSeat s = human.gameObject.AddComponent<FeltRiderSeat>();
            s.horse = horseView;
            return s;
        }

        private void Init()
        {
            if (_ready) return;
            _rig = GetComponent<FeltCharacterRig>();
            if (_rig == null || _rig.legRight.upper == null || _rig.legLeft.upper == null) { enabled = false; return; }
            _legR = _rig.legRight.upper.GetComponentsInChildren<SpriteRenderer>(true);
            _legL = _rig.legLeft.upper.GetComponentsInChildren<SpriteRenderer>(true);
            _thighRRest = _rig.legRight.upper.localPosition;
            _thighLRest = _rig.legLeft.upper.localPosition;
            _centerX = (_thighRRest.x + _thighLRest.x) * 0.5f;
            _ready = true;
        }

        private void LateUpdate()
        {
            Init();
            if (!_ready) return;

            // At rig'inde baş -X (ekranın solu); aynalanınca (scale.x < 0) baş ekranın sağında.
            bool headRight = horse != null && horse.transform.localScale.x < 0f;
            // Ekranın sağı rig'in +X'i = karakterin SOL tarafı (L). Atın başı tarafındaki bacak görünür kalır.
            bool keepLeft = headRight;
            float headSign = headRight ? 1f : -1f;   // +Z dönüşü ayağı ekranın sağına (+X) taşır

            SetVisible(_legL, keepLeft);
            SetVisible(_legR, !keepLeft);

            FeltCharacterRig.Limb keep = keepLeft ? _rig.legLeft : _rig.legRight;
            FeltCharacterRig.Limb hide = keepLeft ? _rig.legRight : _rig.legLeft;
            Vector3 keepRest = keepLeft ? _thighLRest : _thighRRest;
            Vector3 hideRest = keepLeft ? _thighRRest : _thighLRest;

            keep.upper.localPosition = new Vector3(_centerX, keepRest.y, keepRest.z);
            hide.upper.localPosition = hideRest;

            int k = keepLeft ? 0 : 2;
            int h = keepLeft ? 2 : 0;
            _hasLast[h] = false; _hasLast[h + 1] = false;
            Bend(keep.upper, k, headSign * thighForward);
            Bend(keep.lower, k + 1, -headSign * kneeBend);
        }

        /// <summary>Animatörün bu kare yazdığı dönüşün üstüne ek açı (animatör yazmadıysa önceki tabanı kullan, birikmesin).</summary>
        private void Bend(Transform bone, int slot, float angle)
        {
            if (bone == null) return;
            Quaternion cur = bone.localRotation;
            Quaternion baseRot = _hasLast[slot] && Quaternion.Angle(cur, _lastSet[slot]) < 0.01f ? _lastBase[slot] : cur;
            Quaternion set = baseRot * Quaternion.Euler(0f, 0f, angle);
            bone.localRotation = set;
            _lastBase[slot] = baseRot;
            _lastSet[slot] = set;
            _hasLast[slot] = true;
        }

        private static void SetVisible(SpriteRenderer[] rs, bool on)
        {
            if (rs == null) return;
            for (int i = 0; i < rs.Length; i++) if (rs[i] != null && rs[i].enabled != on) rs[i].enabled = on;
        }

        private void OnDisable()
        {
            if (!_ready) return;
            SetVisible(_legR, true);
            SetVisible(_legL, true);
            _rig.legRight.upper.localPosition = _thighRRest;
            _rig.legLeft.upper.localPosition = _thighLRest;
            for (int i = 0; i < 4; i++)
            {
                if (!_hasLast[i]) continue;
                Transform b = i == 0 ? _rig.legLeft.upper : i == 1 ? _rig.legLeft.lower : i == 2 ? _rig.legRight.upper : _rig.legRight.lower;
                if (b != null && Quaternion.Angle(b.localRotation, _lastSet[i]) < 0.01f) b.localRotation = _lastBase[i];
                _hasLast[i] = false;
            }
        }
    }
}
