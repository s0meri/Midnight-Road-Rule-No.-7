using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace DawnPassenger
{
    public static class CoopSceneSetup
    {
        private const string ScenePath = "Assets/FirstCoopRun.unity";

        [MenuItem("Tools/Midnight Road Rule No. 7/Open First Co-op Run")]
        public static void OpenRun()
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath) != null)
            {
                EditorSceneManager.OpenScene(ScenePath);
                return;
            }

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            new GameObject("First Co-op Run", typeof(CoopRunGame));
            if (!EditorSceneManager.SaveScene(scene, ScenePath))
                throw new InvalidOperationException("Could not save " + ScenePath);
        }

        public static void BuildMac()
        {
            OpenRun();
            var args = Environment.GetCommandLineArgs();
            var index = Array.IndexOf(args, "-dawnBuildPath");
            if (index < 0 || index + 1 >= args.Length)
                throw new ArgumentException("Supply -dawnBuildPath followed by a macOS .app path.");
            var output = Path.GetFullPath(args[index + 1]);
            Directory.CreateDirectory(Path.GetDirectoryName(output));
            var result = BuildPipeline.BuildPlayer(new[] { ScenePath }, output, BuildTarget.StandaloneOSX, BuildOptions.Development);
            if (result.summary.result != BuildResult.Succeeded)
                throw new InvalidOperationException($"Mac build failed ({result.summary.result}, {result.summary.totalErrors} errors).");
            Debug.Log("First co-op Mac build created at " + output);
        }
    }
}
