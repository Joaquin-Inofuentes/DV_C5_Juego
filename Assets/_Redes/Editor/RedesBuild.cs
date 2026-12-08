using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace Redes.EditorTools
{
    /// <summary>Command line build: -executeMethod Redes.EditorTools.RedesBuild.BuildWindows</summary>
    public static class RedesBuild
    {
        private const string ScenePath = "Assets/_Redes/Scenes/Game.unity";
        private const string OutputPath = "Builds/RedesGame_Win64/RedesGame.exe";

        public static void BuildWindows()
        {
            Directory.CreateDirectory(Path.GetDirectoryName(OutputPath));

            var options = new BuildPlayerOptions
            {
                scenes = new[] { ScenePath },
                locationPathName = OutputPath,
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.None
            };

            BuildReport report = BuildPipeline.BuildPlayer(options);
            bool succeeded = report.summary.result == BuildResult.Succeeded;
            Debug.Log($"[REDES][BUILD] {report.summary.result} errors={report.summary.totalErrors} size={report.summary.totalSize / 1024 / 1024} MB -> {Path.GetFullPath(OutputPath)}");
            EditorApplication.Exit(succeeded ? 0 : 1);
        }
    }
}
