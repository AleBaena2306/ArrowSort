using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace ArrowSort.EditorTools
{
    // ARROW SORT > Setup > Configurar proyecto: identidad, orientación vertical, escena principal y configuración.
    // Se puede repetir sin riesgo (no duplica nada).
    public static class ArrowSortSetup
    {
        private const string ScenePath = "Assets/ArrowSort/Scenes/Main.unity";
        private const string ConfigPath = "Assets/ArrowSort/Resources/ArrowSortConfig.asset";
        private const string PackageId = "com.KovusPride.ArrowSort";

        [MenuItem("ARROW SORT/Setup/Configurar proyecto", priority = 0)]
        public static void SetupProject()
        {
            // 1. Identidad y orientación (vertical, sin girar)
            PlayerSettings.companyName = "Kovu's Pride";
            PlayerSettings.productName = "Arrow Sort";
            if (string.IsNullOrEmpty(PlayerSettings.bundleVersion) || PlayerSettings.bundleVersion == "1.0" || PlayerSettings.bundleVersion == "0.1")
                PlayerSettings.bundleVersion = "0.01";
            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, PackageId);
            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.iOS, PackageId);
            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Standalone, PackageId);
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.Portrait;
            PlayerSettings.allowedAutorotateToLandscapeLeft = false;
            PlayerSettings.allowedAutorotateToLandscapeRight = false;
            PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
            PlayerSettings.runInBackground = false;

            // 2. Configuración del juego
            if (AssetDatabase.LoadAssetAtPath<ArrowSortConfig>(ConfigPath) == null)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(ConfigPath));
                AssetDatabase.CreateAsset(ScriptableObject.CreateInstance<ArrowSortConfig>(), ConfigPath);
                Debug.Log($"[ArrowSort] Creado {ConfigPath}");
            }

            // 3. Escena principal (cámara ortográfica con el fondo del prototipo; el juego se monta por código)
            if (!File.Exists(ScenePath))
            {
                if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
                var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                var camGo = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener)) { tag = "MainCamera" };
                var cam = camGo.GetComponent<Camera>();
                cam.orthographic = true;
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = new Color32(0xFF, 0xD2, 0x3F, 0xFF);
                camGo.transform.position = new Vector3(0, 0, -10);
                Directory.CreateDirectory(Path.GetDirectoryName(ScenePath));
                EditorSceneManager.SaveScene(scene, ScenePath);
            }
            else EditorSceneManager.OpenScene(ScenePath);

            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
            AssetDatabase.SaveAssets();

            Debug.Log($"[ArrowSort] Proyecto configurado: {PackageId}, vertical, escena {ScenePath}.");
            EditorUtility.DisplayDialog("ARROW SORT · Setup",
                "Proyecto listo.\n\n" +
                $"• Paquete: {PackageId} · vertical.\n" +
                $"• Escena principal: {ScenePath}.\n" +
                "• Tests del núcleo: Window > General > Test Runner > EditMode > Run All.\n" +
                "• Builds: ARROW SORT > Build.", "Vale");
        }
    }
}
