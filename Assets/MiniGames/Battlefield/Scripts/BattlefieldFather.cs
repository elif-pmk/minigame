using System.Collections;
using Game.Core;
using MiniGames.DivanCall;
using MiniGames.Karakterler;
using UnityEngine;
using UnityEngine.Rendering;

namespace MiniGames.Battlefield
{
    /// <summary>
    /// Baba meydanda — 2026-12-05 kullanıcı kararı: "Baba savaşta ölsün."
    ///  - Şafak: yaşlı bey komuta tepesinde, beylik sancağının dibinde atının üstündedir; yorgun, arada öksürür. Komutayı oğluna
    ///    bırakmıştır; tek sözü: "Bu saatte konuşma. Bekle. Irmak acele edeni sever."
    ///  - Hat yarılınca: "Turgut'u orada bırakmam." — önden iner (Alp Ağa: "Beyim! Durun—!"). Kuşatmanın içinde kılıç sallar.
    ///  - Düşman bozulduğu anda (Rescue) baba attan düşer; her sonuçta (iyi / pahali / agir), şehzade hücuma kalksa da kalmasa da.
    ///    Hücumda: "Bey! …Bey düştü!" — iç ses "Baba." Tepede kalınca: babanın atı boş döner — iç ses "Ben tepedeydim."
    ///  - Savaş sonrası: ırmak kıyısında kendi kaftanıyla örtülü naaşı (yüzü hiç görünmez), kavuğu yanında, yağız atı boş.
    ///    Turgut "Beni çıkarmaya indi.", Alp Ağa ilk kez "Beyim." der, herkes eğilir; iç ses "Ben istemedim ki." (Chapter II'nin
    ///    "Ben istemedim ki."si). Ardından NightmareFather (babanın ruhu) — değişmedi.
    /// </summary>
    public partial class BattlefieldManager
    {
        private BattlefieldRider _father;
        private bool _fatherCharging;
        private float _fatherCoughAt;
        private Vector3 _fatherBodyPos;

        private void CreateFather()
        {
            Vector3 spot = BattlefieldWorld.CommandSpot;
            // beylik sancağının dibinde, şehzadenin sağ gerisinde
            _father = BattlefieldRider.Create("Baba", RiderStyle.OldBey, spot + new Vector3(5.4f, 0f, -0.6f), -6f, _figRoot);
            AttachFeltRider(_father, FeltCharacterId.Baba, FeltCharacterId.At4);   // yağız at
            _fatherCoughAt = Time.time + 10f;
        }

        private void FatherTick(float dt)
        {
            if (_father == null || _inAftermath || _father.Fallen) return;
            if (_fatherCharging)
            {
                if (!_father.IsMoving)
                {
                    // kuşatmanın içinde kılıç sallar
                    float s = 0.5f + 0.5f * Mathf.Sin(Time.time * 5.5f);
                    _father.SetArm(Mathf.Lerp(-60f, -150f, s));
                    _father.FacePoint(_bp);
                }
                return;
            }
            if (Time.time >= _fatherCoughAt)
            {
                _fatherCoughAt = Time.time + Random.Range(18f, 32f);
                _father.Cough(1.4f);
            }
        }

        // ------------------------------------------------------------------
        // Şafak ve hücum
        // ------------------------------------------------------------------

        private IEnumerator FatherDawnRoutine()
        {
            if (_father == null) yield break;
            _father.Cough(1.5f);
            yield return new WaitForSeconds(0.8f);
            _father.FacePoint(_rider.transform.position);
            yield return SayWait(BattlefieldHud.SpeakerFather, "“Bu saatte konuşma. Bekle. Irmak acele edeni sever.”", 4.2f, _father, 0.6f);
            _father.FacePoint(BattlefieldWorld.CommandSpot + new Vector3(5f, 0f, 30f));
        }

        private IEnumerator FatherChargesRoutine()
        {
            if (_father == null) yield break;
            _callouts.Clear();
            _father.FacePoint(_bp);
            yield return SayWait(BattlefieldHud.SpeakerFather, "“Turgut'u orada bırakmam.”", 2.4f, _father, 0.1f);
            _father.SetArm(-150f);
            _father.RidePath(new[]
            {
                BattlefieldWorld.CommandSpot + new Vector3(5f, 0f, 12f),
                BattlefieldWorld.Ground(_bp + _toUs * 3.5f + _sideIn * 1.5f)
            }, 9.5f);
            _fatherCharging = true;
            _audio.Play("kos", 0.5f);
            _alp.FacePoint(_father.transform.position);
            yield return SayWait(BattlefieldHud.SpeakerAlp, "“Beyim! Durun—!”", 1.8f, _alp, 0.5f);
        }

        /// <summary>Düşman bozulduğu an (Rescue): baba attan düşer.</summary>
        private void FatherFalls()
        {
            if (_father == null || _father.Fallen) return;
            _fatherCharging = false;
            _father.Stop();
            _father.SetArm(-40f);
            _father.Fall();
            _audio.PlayAt("hit", _father.transform.position + Vector3.up, 0.8f);
        }

        /// <summary>Tepede kalındıysa: babanın atı boş döner.</summary>
        private IEnumerator FatherHorseReturnsRoutine()
        {
            if (_father == null) yield break;
            yield return new WaitForSeconds(1.0f);
            Vector3 back = BattlefieldWorld.CommandSpot + new Vector3(7.5f, 0f, 6f);
            _father.RidePath(new[] { _father.transform.position + _toUs * 10f, back }, 6.5f);
            _callouts.Clear();
            yield return SayWait(BattlefieldHud.SpeakerHerald, "“…Beyin atı. Boş geliyor.”", 3.0f, _herald, 1.0f);
            _lala.FacePoint(_father.transform.position);
            yield return SayWait(BattlefieldHud.SpeakerThoughtPrince, "“Ben tepedeydim.”", 3.0f, null, 1.2f);
        }

        // ------------------------------------------------------------------
        // Savaş sonrası: naaş ve ilk "Beyim."
        // ------------------------------------------------------------------

        private void BuildFatherBody()
        {
            if (_father != null)
            {
                _father.HideFallenRider();
                _father.gameObject.SetActive(false);
            }

            // kendi kaftanıyla örtülü naaş (yüz görünmez), başı doğuya
            _fatherBodyPos = BattlefieldWorld.Ground(0.4f, 43.3f);
            GameObject body = new GameObject("BabaninNaasi");
            body.transform.SetParent(_afterRoot, false);
            body.transform.position = _fatherBodyPos;
            body.transform.rotation = Quaternion.Euler(0f, 90f, 0f);
            body.transform.localScale = new Vector3(1.05f, 1.05f, 1.08f);
            body.AddComponent<MeshFilter>().sharedMesh = BattlefieldMeshes.Covered();
            MeshRenderer mr = body.AddComponent<MeshRenderer>();
            mr.sharedMaterial = BattlefieldMaterials.Get(new Color(0.40f, 0.07f, 0.11f), 0.15f);
            mr.shadowCastingMode = ShadowCastingMode.On;

            Material gold = BattlefieldMaterials.Get(new Color(0.80f, 0.63f, 0.26f), 0.5f, 0.6f);
            Material white = BattlefieldMaterials.Get(new Color(0.96f, 0.95f, 0.92f), 0.1f);
            Material red = BattlefieldMaterials.Get(new Color(0.62f, 0.10f, 0.10f), 0.2f);
            Material steel = BattlefieldMaterials.Get(new Color(0.62f, 0.63f, 0.66f), 0.6f, 0.8f);
            TrainingVisualUtils.CreatePart("Sirma", PrimitiveType.Cube, body.transform, new Vector3(0f, 0.255f, -0.05f), Vector3.zero, new Vector3(0.5f, 0.012f, 0.04f), gold);
            // yanına konmuş kavuk ve kınındaki kılıç
            TrainingVisualUtils.CreatePart("Kavuk", PrimitiveType.Sphere, body.transform, new Vector3(0.12f, 0.15f, 1.12f), new Vector3(0f, 0f, 70f), new Vector3(0.36f, 0.22f, 0.35f), white);
            TrainingVisualUtils.CreatePart("KavukKulah", PrimitiveType.Cylinder, body.transform, new Vector3(0.22f, 0.17f, 1.12f), new Vector3(0f, 0f, 70f), new Vector3(0.14f, 0.06f, 0.14f), red);
            TrainingVisualUtils.CreatePart("Kilic", PrimitiveType.Cube, body.transform, new Vector3(-0.58f, 0.03f, 0.05f), new Vector3(0f, 4f, 0f), new Vector3(0.05f, 0.03f, 1.0f), steel);
            TrainingVisualUtils.CreatePart("KilicKabza", PrimitiveType.Cube, body.transform, new Vector3(-0.58f, 0.04f, 0.6f), Vector3.zero, new Vector3(0.14f, 0.03f, 0.03f), gold);

            // yağız atı boş bekler
            BattlefieldRider horse = BattlefieldRider.Create("BabaninAti", RiderStyle.OldBey, new Vector3(6.6f, 0f, 45.4f), -110f, _afterRoot, true);
            horse.FacePoint(_fatherBodyPos, true);
            AttachFeltRider(horse, FeltCharacterId.Baba, FeltCharacterId.At4);   // binicisiz: yalnızca boş yağız at
        }

        private IEnumerator FatherBodyRoutine()
        {
            _audio.SetWind(0.3f);
            yield return LookAtSmooth(_fatherBodyPos + Vector3.up * 0.15f, 1.8f);
            yield return new WaitForSeconds(1.6f);
            yield return SayWait(BattlefieldHud.SpeakerThoughtPrince, "“Yüzünü örtmüşler.”", 3.0f, null, 1.0f);

            _turgutFoot.FacePoint(_fatherBodyPos, false);
            yield return SayWaitFigure(BattlefieldHud.SpeakerTurgut, "“Beni çıkarmaya indi.”", 2.8f, _turgutFoot, 1.0f);

            _alpFoot.FacePoint(_walker.transform.position, false);
            _lalaFoot.FacePoint(_walker.transform.position, false);
            yield return LookAtSmooth(_alpFoot.HeadPosition, 1.4f);
            yield return new WaitForSeconds(0.9f);
            // ilk gerçek "Beyim."
            yield return SayWaitFigure(BattlefieldHud.SpeakerAlp, "“Beyim.”", 2.4f, _alpFoot, 0.2f);
            _alpFoot.Bow(2.0f);
            _lalaFoot.Bow(2.0f, 0.7f);
            _turgutFoot.Bow(2.0f, 0.6f);
            if (_groom != null) _groom.Bow(2.0f);
            for (int i = 0; i < _asides.Count; i++)
            {
                if (_asides[i].A != null) _asides[i].A.Bow(2.0f, 0.5f);
                if (_asides[i].B != null) _asides[i].B.Bow(2.0f, 0.5f);
            }
            yield return new WaitForSeconds(2.0f);
            yield return SayWait(BattlefieldHud.SpeakerThought, "“Ben istemedim ki.”", 3.0f, null, 1.2f);
            _audio.SetWind(0.42f);
        }
    }
}
