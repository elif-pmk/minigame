using System;
using Game.Core;
using UnityEngine;

namespace Game.Locations
{
    /// <summary>
    /// SÖZLEŞME İSKELETİ (Locations ajanı içini dolduracak; imzalar sabit).
    /// Parmaklıksız pencerelerden Space ile atlama: mekândaki pencereleri bulur, oyuncu pencereye yakın ve ona bakarken
    /// Space'e basarsa oyuncuyu pencere pervazının üstünden öbür tarafa taşır. Pencere dışı yürünebilir ve sınırlıdır
    /// (mekân köküne eklenen görünmez collider'lar).
    /// Sahne tarafı kullanım:
    ///   _vault = WindowVault.Setup(_loc, _player, LocationName);
    ///   _vault.canVault = () => !_busy;              // diyalog / ara sahne sırasında kapat
    ///   // kendi çarpışma çözücünde: if (WindowVault.IsVaulting) { _lastPlayerPos = _player.transform.position; return; }
    /// </summary>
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
            return v;
        }

        private LoadedLocation _loc;
        private FirstPersonController _player;
        private string _locationName;

        private void OnDestroy()
        {
            IsVaulting = false;
        }

        // Ajan için: kullanılmayan uyarısı çıkmasın diye.
        private void RaiseVaulted(Vector3 a, Vector3 b) { Vaulted?.Invoke(a, b); }
    }
}
