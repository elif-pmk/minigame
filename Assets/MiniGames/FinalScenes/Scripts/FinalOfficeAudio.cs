using UnityEngine;

namespace MiniGames.FinalScenes
{
    /// <summary>
    /// Final ofis sahnesinin ses kancaları.
    /// Ses dosyaları sonradan eklenecektir; şimdilik herhangi bir klip atanmadıysa tamamen sessiz çalışır.
    /// Unity Inspector üzerinden AudioClip atandığında ilgili anlarda otomatik çalar.
    /// </summary>
    public class FinalOfficeAudio : MonoBehaviour
    {
        [Header("Ortam & Döngü Sesleri (Sonradan Eklenecek)")]
        public AudioClip fluorescentHumClip;
        public AudioClip officeTypingLoopClip;

        [Header("Olay Sesleri (Sonradan Eklenecek)")]
        public AudioClip managerFootstepClip;
        public AudioClip notificationDingClip;
        public AudioClip spamAlertClip;
        public AudioClip sealInteractClip;
        public AudioClip chairSitClip;
        public AudioClip blackoutCutClip;
        public AudioClip voidQuestionClip;
        public AudioClip voidPunchlineClip;

        private AudioSource _ambienceSource;
        private AudioSource _sfxSource;

        public void Initialize()
        {
            _ambienceSource = gameObject.AddComponent<AudioSource>();
            _ambienceSource.loop = true;
            _ambienceSource.playOnAwake = false;
            _ambienceSource.spatialBlend = 0f;
            _ambienceSource.volume = 0.35f;

            _sfxSource = gameObject.AddComponent<AudioSource>();
            _sfxSource.loop = false;
            _sfxSource.playOnAwake = false;
            _sfxSource.spatialBlend = 0f;
            _sfxSource.volume = 0.75f;
        }

        public void StartOfficeAmbience()
        {
            if (_ambienceSource == null || fluorescentHumClip == null) return;
            _ambienceSource.clip = fluorescentHumClip;
            _ambienceSource.volume = 0.35f;
            _ambienceSource.Play();
        }

        public void StopAllAmbienceImmediate()
        {
            if (_ambienceSource != null && _ambienceSource.isPlaying)
            {
                _ambienceSource.Stop();
            }
        }

        public void SetAmbienceVolume(float volume)
        {
            if (_ambienceSource != null)
            {
                _ambienceSource.volume = Mathf.Clamp01(volume);
            }
        }

        public void PlayNotification(float pitch = 1f)
        {
            PlayOneShot(notificationDingClip, 0.65f, pitch);
        }

        public void PlaySpamAlert(float pitch = 1f)
        {
            PlayOneShot(spamAlertClip != null ? spamAlertClip : notificationDingClip, 0.55f, pitch);
        }

        public void PlaySealInteract()
        {
            PlayOneShot(sealInteractClip, 0.7f, 1.05f);
        }

        public void PlayChairSit()
        {
            PlayOneShot(chairSitClip, 0.65f, 1f);
        }

        public void PlayBlackoutCut()
        {
            StopAllAmbienceImmediate();
            PlayOneShot(blackoutCutClip, 0.85f, 1f);
        }

        public void PlayVoidQuestion()
        {
            PlayOneShot(voidQuestionClip, 0.8f, 1f);
        }

        public void PlayVoidPunchline()
        {
            PlayOneShot(voidPunchlineClip, 0.85f, 1f);
        }

        private void PlayOneShot(AudioClip clip, float volume, float pitch)
        {
            if (_sfxSource == null || clip == null) return;
            _sfxSource.pitch = pitch;
            _sfxSource.PlayOneShot(clip, volume);
        }
    }
}
