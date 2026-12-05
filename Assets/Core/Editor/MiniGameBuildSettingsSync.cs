using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Game.Core.Editor
{
    /// <summary>
    /// Assets/MainGame/Scenes, Assets/DreamWorld/Scenes ve Assets/MiniGames/*/Scenes altındaki
    /// tüm .unity sahnelerini otomatik tarayıp EditorBuildSettings'e ekler.
    /// Böylece takım arkadaşları yeni mini-game eklediğinde Build Settings üzerinde çakışma yaşamaz.
    /// </summary>
    [InitializeOnLoad]
    public static class MiniGameBuildSettingsSync
    {
        private const string MainWorldPath = "Assets/MainGame/Scenes/MainWorld_Scene.unity";
        private const string DreamWorldPath = "Assets/DreamWorld/Scenes/DreamWorld_Scene.unity";
        // Oyun ana menüden başlar: varsa her zaman Build Settings'te 0. sırada tutulur.
        private const string MainMenuPath = "Assets/MainMenu/Scenes/MainMenu_Scene.unity";

        static MiniGameBuildSettingsSync()
        {
            EditorApplication.delayCall += SyncMissingScenesSilently;
        }

        [MenuItem("MiniGames/Ana Dünya Sahnesini Aç (MainWorld)", false, 1)]
        public static void OpenMainWorld()
        {
            OpenSceneIfExists(MainWorldPath);
        }

        [MenuItem("MiniGames/Rüya Alemi Sahnesini Aç (DreamWorld)", false, 2)]
        public static void OpenDreamWorld()
        {
            OpenSceneIfExists(DreamWorldPath);
        }

        [MenuItem("MiniGames/Ana Menü Sahnesini Aç (MainMenu)", false, 0)]
        public static void OpenMainMenu()
        {
            OpenSceneIfExists(MainMenuPath);
        }

        [MenuItem("MiniGames/Build Settings'i Otomatik Senkronize Et", false, 20)]
        public static void SyncBuildSettingsMenu()
        {
            int added = SyncAllScenes(verbose: true);
            Debug.Log("[MiniGames] Build Settings senkronize edildi. Yeni eklenen sahne sayısı: " + added);
        }

        private static void SyncMissingScenesSilently()
        {
            SyncAllScenes(verbose: false);
        }

        private static int SyncAllScenes(bool verbose)
        {
            List<string> discovered = new List<string>();
            if (File.Exists(MainWorldPath)) discovered.Add(MainWorldPath);
            if (File.Exists(DreamWorldPath)) discovered.Add(DreamWorldPath);

            if (Directory.Exists("Assets/MiniGames"))
            {
                string[] files = Directory.GetFiles("Assets/MiniGames", "*.unity", SearchOption.AllDirectories);
                Array.Sort(files, StringComparer.OrdinalIgnoreCase);
                for (int i = 0; i < files.Length; i++)
                {
                    string norm = files[i].Replace('\\', '/');
                    if (!discovered.Contains(norm))
                    {
                        discovered.Add(norm);
                    }
                }
            }

            List<EditorBuildSettingsScene> current = new List<EditorBuildSettingsScene>();
            HashSet<string> existingPaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            // Sadece hâlâ var olan sahneleri koru
            EditorBuildSettingsScene[] oldList = EditorBuildSettings.scenes;
            for (int i = 0; i < oldList.Length; i++)
            {
                if (File.Exists(oldList[i].path))
                {
                    current.Add(oldList[i]);
                    existingPaths.Add(oldList[i].path);
                }
            }

            int added = 0;
            for (int i = 0; i < discovered.Count; i++)
            {
                if (!existingPaths.Contains(discovered[i]))
                {
                    current.Add(new EditorBuildSettingsScene(discovered[i], true));
                    existingPaths.Add(discovered[i]);
                    added++;
                }
            }

            // Ana menü sahnesi build'in açılış sahnesi olsun (index 0).
            bool menuMoved = false;
            if (File.Exists(MainMenuPath))
            {
                int menuIndex = current.FindIndex(s => string.Equals(s.path, MainMenuPath, StringComparison.OrdinalIgnoreCase));
                if (menuIndex != 0 || !current[0].enabled)
                {
                    if (menuIndex > 0) current.RemoveAt(menuIndex);
                    else if (menuIndex == 0) current.RemoveAt(0);
                    else added++;
                    current.Insert(0, new EditorBuildSettingsScene(MainMenuPath, true));
                    menuMoved = true;
                }
            }

            if (added > 0 || menuMoved || current.Count != oldList.Length)
            {
                EditorBuildSettings.scenes = current.ToArray();
                if (verbose)
                {
                    Debug.Log("[MiniGames] Toplam kayıtlı sahne: " + current.Count);
                }
            }

            return added;
        }

        private static void OpenSceneIfExists(string scenePath)
        {
            if (!File.Exists(scenePath))
            {
                Debug.LogWarning("[MiniGames] Sahne bulunamadı: " + scenePath);
                return;
            }
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
        }
    }
}
