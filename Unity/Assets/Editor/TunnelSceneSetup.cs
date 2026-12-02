using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace DawnPassenger
{
    public static class TunnelSceneSetup
    {
        private const string ScenePath = "Assets/Tunnel.unity";
        private const string EntranceScenePath = "Assets/TunnelEntrance.unity";

        [MenuItem("Tools/Midnight Road Rule No. 7/Open Tunnel Prototype")]
        public static void OpenTunnel() => OpenScene(ScenePath, false);

        [MenuItem("Tools/Midnight Road Rule No. 7/Open Tunnel Entrance")]
        public static void OpenEntrance() => OpenScene(EntranceScenePath, true);

        private static void OpenScene(string path, bool entrance)
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                return;

            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(path) != null)
            {
                EditorSceneManager.OpenScene(path);
                return;
            }

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var practice = new GameObject(entrance ? "Tunnel Entrance" : "Tunnel Practice", typeof(TunnelPractice));
            if (entrance) practice.AddComponent<TunnelEntrance>();
            if (!EditorSceneManager.SaveScene(scene, path))
                throw new System.InvalidOperationException("Could not save " + path);
            if (!entrance) EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(path, true) };
        }
    }
}
