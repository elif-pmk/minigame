using System.Collections.Generic;
using TrainingMiniGames.Archery;
using TrainingMiniGames.Sword;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace TrainingMiniGames.Editor
{
    public static class TrainingScenesEditorTool
    {
        private const string ArcheryScenePath = "Assets/Scenes/ArcheryTraining_Scene.unity";
        private const string SwordScenePath = "Assets/Scenes/SwordTraining_Scene.unity";

        [MenuItem("MiniGames/Sahneleri Oluştur ve Güncelle (Okçuluk + Kılıç)", false, 1)]
        public static void BuildAndSaveBothTrainingScenes()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            {
                return;
            }

            BuildArcheryScene();
            BuildSwordScene();
            RegisterScenesInBuildSettings();

            EditorSceneManager.OpenScene(ArcheryScenePath, OpenSceneMode.Single);
            Debug.Log("[MiniGames] Okçuluk ve Kılıç İdmanı sahneleri oluşturuldu ve Build Settings'e eklendi.");
        }

        [MenuItem("MiniGames/Okçuluk Sahnesini Aç", false, 20)]
        public static void OpenArcheryScene()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            if (!System.IO.File.Exists(ArcheryScenePath))
            {
                BuildArcheryScene();
                RegisterScenesInBuildSettings();
            }
            EditorSceneManager.OpenScene(ArcheryScenePath, OpenSceneMode.Single);
        }

        [MenuItem("MiniGames/Kılıç İdmanı Sahnesini Aç", false, 21)]
        public static void OpenSwordScene()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            if (!System.IO.File.Exists(SwordScenePath))
            {
                BuildSwordScene();
                RegisterScenesInBuildSettings();
            }
            EditorSceneManager.OpenScene(SwordScenePath, OpenSceneMode.Single);
        }

        private static void BuildArcheryScene()
        {
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            ConfigureLightingAndSkybox();

            Camera cam = CreateMainCamera(new Vector3(0f, 1.85f, -14f), new Vector3(0f, 1.85f, 0f), 52f);
            CreateDirectionalLight(new Vector3(42f, -35f, 0f), new Color(1f, 0.95f, 0.85f), 1.15f);

            GameObject managerGo = new GameObject("ArcheryMiniGameManager");
            ArcheryMiniGameManager manager = managerGo.AddComponent<ArcheryMiniGameManager>();
            manager.mainCamera = cam;
            manager.BuildArenaHierarchyIfNeeded();

            EditorSceneManager.SaveScene(scene, ArcheryScenePath);
        }

        private static void BuildSwordScene()
        {
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            ConfigureLightingAndSkybox();

            Camera cam = CreateMainCamera(new Vector3(0f, 1.78f, -2.05f), new Vector3(0f, 1.55f, 0.55f), 56f);
            CreateDirectionalLight(new Vector3(48f, -28f, 0f), new Color(1f, 0.93f, 0.82f), 1.15f);

            GameObject managerGo = new GameObject("SwordMiniGameManager");
            SwordMiniGameManager manager = managerGo.AddComponent<SwordMiniGameManager>();
            manager.mainCamera = cam;
            manager.BuildArenaHierarchyIfNeeded();

            EditorSceneManager.SaveScene(scene, SwordScenePath);
        }

        private static Camera CreateMainCamera(Vector3 position, Vector3 lookTarget, float fov)
        {
            GameObject camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            camGo.transform.position = position;
            camGo.transform.LookAt(lookTarget);

            Camera cam = camGo.AddComponent<Camera>();
            cam.fieldOfView = fov;
            cam.nearClipPlane = 0.1f;
            cam.farClipPlane = 500f;
            camGo.AddComponent<AudioListener>();
            camGo.AddComponent<UniversalAdditionalCameraData>();
            return cam;
        }

        private static void CreateDirectionalLight(Vector3 euler, Color color, float intensity)
        {
            GameObject lightGo = new GameObject("Directional Light");
            lightGo.transform.eulerAngles = euler;

            Light light = lightGo.AddComponent<Light>();
            light.type = LightType.Directional;
            light.color = color;
            light.intensity = intensity;
            light.shadows = LightShadows.Soft;
            lightGo.AddComponent<UniversalAdditionalLightData>();
            RenderSettings.sun = light;
        }

        private static void ConfigureLightingAndSkybox()
        {
            string skyboxPath = AssetDatabase.GUIDToAssetPath("364592f1b6ac3eb4099e4b9e4bcbd7b2");
            if (!string.IsNullOrEmpty(skyboxPath))
            {
                Material skyMat = AssetDatabase.LoadAssetAtPath<Material>(skyboxPath);
                if (skyMat != null)
                {
                    RenderSettings.skybox = skyMat;
                }
            }
            RenderSettings.ambientIntensity = 1.0f;
        }

        private static void RegisterScenesInBuildSettings()
        {
            List<EditorBuildSettingsScene> scenes = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            EnsureSceneInList(scenes, ArcheryScenePath);
            EnsureSceneInList(scenes, SwordScenePath);
            EditorBuildSettings.scenes = scenes.ToArray();
        }

        private static void EnsureSceneInList(List<EditorBuildSettingsScene> list, string path)
        {
            for (int i = 0; i < list.Count; i++)
            {
                if (list[i].path == path)
                {
                    list[i].enabled = true;
                    return;
                }
            }
            list.Add(new EditorBuildSettingsScene(path, true));
        }
    }
}
