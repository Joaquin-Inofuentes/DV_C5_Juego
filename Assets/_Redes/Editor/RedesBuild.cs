using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace Redes.EditorTools
{
    /// <summary>
    /// Command line builds.
    ///   Release (delivered):  -executeMethod Redes.EditorTools.RedesBuild.BuildWindows
    ///   Test (with the bot):  -executeMethod Redes.EditorTools.RedesBuild.BuildTestWindows
    /// </summary>
    public static class RedesBuild
    {
        private const string ScenePath = "Assets/_Redes/Scenes/Game.unity";
        private const string ReleasePath = "Builds/RedesGame_Win64/RedesGame.exe";
        private const string TestPath = "Builds/_TestBuild/RedesGame.exe";
        private const string TestDefine = "REDES_AUTOTEST";

        public static void BuildWindows() => Build(ReleasePath, null);

        public static void BuildTestWindows() => Build(TestPath, new[] { TestDefine });

        private static void Build(string outputPath, string[] defines)
        {
            string folder = Path.GetDirectoryName(outputPath);
            if (Directory.Exists(folder)) Directory.Delete(folder, true);
            Directory.CreateDirectory(folder);

            var options = new BuildPlayerOptions
            {
                scenes = new[] { ScenePath },
                locationPathName = outputPath,
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.None,
                extraScriptingDefines = defines ?? new string[0]
            };

            BuildReport report = BuildPipeline.BuildPlayer(options);
            bool succeeded = report.summary.result == BuildResult.Succeeded;
            Debug.Log($"[REDES][BUILD] {report.summary.result} errors={report.summary.totalErrors} size={report.summary.totalSize / 1024 / 1024} MB -> {Path.GetFullPath(outputPath)}");
            EditorApplication.Exit(succeeded ? 0 : 1);
        }
    }
}
