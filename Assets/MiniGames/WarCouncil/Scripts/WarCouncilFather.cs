using System.Collections;
using Game.Core;
using Game.Story;
using MiniGames.Karakterler;
using UnityEngine;

namespace MiniGames.WarCouncil
{
    /// <summary>
    /// Baba (yaşlı bey) — 2026-12-05 kullanıcı kararı: "Baba savaşta ölsün."
    /// Baba yatalak değildir; ağabeyin ölümünden sonra yaşına rağmen seferi kendisi yönetir. Otağda harita masasının başında
    /// (güney ucu) alçak bir makamda bağdaş kurup oturur, yorgundur, arada öksürür, çok az konuşur ve kararı oğluna bırakır:
    ///  - Açılış: "Geldin." · "Ağabeyin olsa taşları şimdiden dizmişti." · "Ben dinleyeceğim. Sen söyle."
    ///  - Mühür: "Ben olsam…" (öksürür) "Yok. Sen koydun. Öyle olsun." · şehzadenin "Gün ağarmadan atlanın"ından sonra
    ///    "Ben de atlanacağım." — Alp Ağa: "Beyim, hekim—" — "Hekim yatsın."
    ///  - Şafak: yağız atının üstünde otağın önünde bekler, iki söz söyler ("Bin atına. Irmakta görüşürüz."), önden ırmağa sürer.
    /// Çıkarım oyununa (raporlar, taşlar, keşif, mühür) dokunmaz; hiçbir sözü planın doğru ya da yanlış olduğunu söylemez.
    /// Baba Battlefield'da hat yarılınca öne atılır ve düşer (BattlefieldFather.cs).
    /// </summary>
    public partial class WarCouncilManager
    {
        private static readonly Vector3 FatherSeatPos = new Vector3(0f, 0f, -3.85f);
        private const float FatherSeatTop = 0.5f;

        private WarFigure _father;
        private float _nextCoughAt;
        private bool _fatherRiding;

        // ------------------------------------------------------------------
        // Kurulum: makam + oturan baba
        // ------------------------------------------------------------------

        private void CreateFather()
        {
            Transform root = new GameObject("WC_Father").transform;
            root.SetParent(transform, false);

            // Alçak makam (sedir): tahta kerevet, al minder, arkada yastık
            Material wood = TrainingVisualUtils.CreateMaterial(new Color(0.30f, 0.19f, 0.10f), 0.3f);
            Material velvet = TrainingVisualUtils.CreateMaterial(new Color(0.50f, 0.08f, 0.10f), 0.15f);
            Material gold = TrainingVisualUtils.CreateMaterial(new Color(0.80f, 0.62f, 0.26f), 0.6f, 0.7f);
            Vector3 c = FatherSeatPos + new Vector3(0f, 0f, -0.05f);
            TrainingVisualUtils.CreatePart("Makam", PrimitiveType.Cube, root, c + new Vector3(0f, 0.2f, 0f), Vector3.zero, new Vector3(1.25f, 0.4f, 0.9f), wood);
            TrainingVisualUtils.CreatePart("MakamKenar", PrimitiveType.Cube, root, c + new Vector3(0f, 0.38f, 0f), Vector3.zero, new Vector3(1.29f, 0.04f, 0.94f), gold);
            TrainingVisualUtils.CreatePart("Minder", PrimitiveType.Cube, root, c + new Vector3(0f, 0.45f, 0f), Vector3.zero, new Vector3(1.05f, 0.1f, 0.78f), velvet);
            TrainingVisualUtils.CreatePart("Yastik", PrimitiveType.Cube, root, c + new Vector3(0f, 0.75f, -0.4f), new Vector3(-8f, 0f, 0f), new Vector3(1.05f, 0.5f, 0.18f), velvet);
            GameObject col = new GameObject("MakamCollider");
            col.transform.SetParent(root, false);
            col.transform.position = c + new Vector3(0f, 0.6f, 0f);
            col.AddComponent<BoxCollider>().size = new Vector3(1.25f, 1.2f, 0.95f);

            _father = WarFigure.Create("Baba", WarFigureStyle.OldBey, FatherSeatPos, root);
            _father.FacePoint(_env.MapCenter, true);
            _father.SitCrossLegged(FatherSeatTop);
            // Keçe Baba (ayakta rig): Visual makama indiği için bacaklar makamın içinde kalır, gövde minderin üstünde görünür.
            // Şafakta atlıyken (SetMounted) atın önünde çizilsin; at yürürken adım atmasın (baba hiç yürümez).
            FeltCharacterView fatherFelt = AttachFelt(_father, FeltCharacterId.Baba);
            FeltDrawAbove(fatherFelt);
            if (fatherFelt != null) fatherFelt.autoWalk = false;
            _nextCoughAt = Time.time + 14f;
        }

        private void UpdateFather()
        {
            if (_father == null) return;
            if ((_phase == Phase.Council || _phase == Phase.Leave) && Time.time >= _nextCoughAt)
            {
                _nextCoughAt = Time.time + Random.Range(22f, 38f);
                _father.Cough(1.4f);
                if (_alp != null && Random.value < 0.6f) GazeOverride(_alp, _father.HeadPosition, 1.6f);
                if (_lala != null && Random.value < 0.5f) GazeOverride(_lala, _father.HeadPosition, 1.4f);
            }
        }

        // ------------------------------------------------------------------
        // Meclis
        // ------------------------------------------------------------------

        private IEnumerator FatherOpeningRoutine()
        {
            if (_father == null) yield break;
            const string W = PoisonRumors.StageWar;
            _father.Cough(1.4f);
            yield return new WaitForSeconds(0.9f);
            yield return SayWait(WarCouncilHud.SpeakerFather, _father, "Geldin.", 1.8f);
            yield return SayWait(WarCouncilHud.SpeakerFather, _father, R("baba", W, 2));
            _father.LookDown(2.4f);
            yield return new WaitForSeconds(0.9f);
            if (mainCamera != null)
            {
                GazeOverride(_alp, mainCamera.transform.position, 2.6f);
                GazeOverride(_turgut, mainCamera.transform.position, 2.2f);
            }
            yield return SayWait(WarCouncilHud.SpeakerFather, _father, "Ben dinleyeceğim. " + R("baba", W, 1));
            _nextCoughAt = Time.time + 18f;
        }

        private IEnumerator FatherSealRoutine()
        {
            if (_father == null) yield break;
            GazeOverride(_father, _env.MapCenter, 3.6f);
            yield return new WaitForSeconds(0.6f);
            yield return SayWait(WarCouncilHud.SpeakerFather, _father, "<i>(haritaya uzun uzun bakar)</i> Ben olsam…", 2.8f);
            _father.Cough(1.5f);
            yield return new WaitForSeconds(1.0f);
            yield return SayWait(WarCouncilHud.SpeakerFather, _father, "Yok. Sen koydun. Öyle olsun.", 3.0f);
            _father.Nod(1.0f);
        }

        private IEnumerator FatherRidesTooRoutine()
        {
            if (_father == null) yield break;
            yield return SayWait(WarCouncilHud.SpeakerFather, _father, "Ben de atlanacağım.", 2.4f);
            GazeOverride(_alp, _father.HeadPosition, 3f);
            GazeOverride(_lala, _father.HeadPosition, 3f);
            yield return SayWait(WarCouncilHud.SpeakerAlp, _alp, "Beyim, hekim—", 2.0f);
            yield return SayWait(WarCouncilHud.SpeakerFather, _father, "Hekim yatsın.", 2.4f);
        }

        // ------------------------------------------------------------------
        // Şafak: baba atının üstünde, sonra önden ırmağa sürer
        // ------------------------------------------------------------------

        private void PlaceFatherForDawn()
        {
            if (_father == null || _env.FatherHorse == null) return;
            Transform horse = _env.FatherHorse;
            horse.gameObject.SetActive(true);
            horse.position = _env.FatherHorsePos;
            horse.rotation = Quaternion.Euler(0f, 180f, 0f);
            _father.StopWalking();
            _father.SetMounted(true);
            _father.SetVisible(true);
            SyncFatherToHorse();
        }

        private void SyncFatherToHorse()
        {
            Transform horse = _env.FatherHorse;
            if (_father == null || horse == null) return;
            _father.transform.position = horse.TransformPoint(new Vector3(0f, 1.52f, -0.05f));
            _father.FacePoint(_father.transform.position + horse.forward, true);
        }

        private IEnumerator DawnFatherRoutine()
        {
            if (_father == null || _env.FatherHorse == null) yield break;
            yield return WaitQuiet();
            _father.Cough(1.6f);
            yield return SayWait(WarCouncilHud.SpeakerFather, _father, "<i>(öksürür)</i> Uyuyabildin mi?", 2.6f);
            yield return SayWait(WarCouncilHud.SpeakerHero, null, "Biraz, baba.", 2.0f);
            yield return SayWait(WarCouncilHud.SpeakerFather, _father, "Ben ilk seferimden önce hiç uyumadım.", 3.0f);
            yield return SayWait(WarCouncilHud.SpeakerFather, _father, "Bin atına. Irmakta görüşürüz.", 2.8f);
            if (!_fatherRiding) StartCoroutine(FatherRideOutRoutine());
        }

        private IEnumerator FatherRideOutRoutine()
        {
            _fatherRiding = true;
            Transform horse = _env.FatherHorse;
            Vector3[] path =
            {
                new Vector3(3.8f, 0f, 13.6f), new Vector3(3.4f, 0f, 19f), new Vector3(2.4f, 0f, 30f), new Vector3(1.6f, 0f, 47f)
            };
            float yaw = horse.eulerAngles.y;
            float phase = 0f;
            int wp = 0;
            const float speed = 2.1f;
            while (wp < path.Length && horse != null)
            {
                Vector3 pos = horse.position;
                pos.y = 0f;
                Vector3 to = path[wp] - pos;
                to.y = 0f;
                if (to.magnitude < 0.3f)
                {
                    wp++;
                    continue;
                }
                float targetYaw = Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg;
                yaw = Mathf.MoveTowardsAngle(yaw, targetYaw, 110f * Time.deltaTime);
                Quaternion rot = Quaternion.Euler(0f, yaw, 0f);
                pos += rot * Vector3.forward * speed * Time.deltaTime;
                phase += Time.deltaTime * 7f;
                horse.position = pos + Vector3.up * Mathf.Abs(Mathf.Sin(phase)) * 0.05f;
                horse.rotation = rot;
                SyncFatherToHorse();
                if (pos.z > 44f) break;
                yield return null;
            }
            if (horse != null) horse.gameObject.SetActive(false);
            if (_father != null) _father.SetVisible(false);
        }
    }
}
