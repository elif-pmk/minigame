using UnityEngine;

namespace Game.Core
{
    public enum MiniGameRealm
    {
        MainWorld = 0,
        DreamWorld = 1
    }

    /// <summary>
    /// Her mini-game kendi klasöründeki Resources/MiniGames/ altına bu ScriptableObject'ten 1 adet oluşturur.
    /// Ana Dünya ve Rüya Alemi sahneleri bunları otomatik okuyup ilgili koordinata portal yerleştirir.
    /// Böylece kimse ortak sahnelere dokunmadan yeni mini-game ekleyebilir (sıfır Git conflict).
    /// </summary>
    [CreateAssetMenu(fileName = "NewMiniGame_Def", menuName = "MiniGames/MiniGame Definition", order = 1)]
    public class MiniGameDefinition : ScriptableObject
    {
        [Header("Kimlik")]
        public string miniGameId = "my_minigame";
        public string displayName = "Yeni Mini-Game";
        public string ownerName = "Elif";
        [TextArea(2, 4)]
        public string description = "Kısa açıklama.";

        [Header("Sahne & Alem")]
        [Tooltip("Build Settings'teki sahne adı (.unity uzantısız).")]
        public string sceneName = "";
        public MiniGameRealm realm = MiniGameRealm.MainWorld;

        [Header("Dünya Lokasyonu & Portal Görünümü")]
        public Vector3 worldPosition = new Vector3(0f, 0f, 20f);
        public Color portalColor = new Color(0.25f, 0.72f, 0.95f, 1f);
        public float interactRadius = 3.2f;
    }
}
