using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace NotMyBag.Editor
{
    /// <summary>Called by tools/build.ps1, which opens the Editor with its window. Exits with code 0 or 1.</summary>
    public static class Builder
    {
        public static void BuildWindows()
        {
            var code = 1;
            try
            {
                var args = Environment.GetCommandLineArgs();
                var output = args[Array.IndexOf(args, "-gameOutput") + 1];
                // An Editor that was closed in the middle of an import ignores that file for ever after, and says so only in its log.
                AssetDatabase.ImportAsset("Assets/Texts", ImportAssetOptions.ForceUpdate | ImportAssetOptions.ImportRecursive);
                // Drawn by art/icone.py. Unity makes the small ones out of it.
                PlayerSettings.SetIcons(NamedBuildTarget.Unknown, new[] { AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Game/Icon/icon.png") }, IconKind.Any);
                var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
                {
                    scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray(),
                    locationPathName = Path.Combine(output, "NotMyBag.exe"),
                    target = BuildTarget.StandaloneWindows64
                });
                Debug.Log($"[build] {report.summary.result}, {report.summary.totalErrors} errors");
                code = report.summary.result == BuildResult.Succeeded ? 0 : 1;
            }
            catch (Exception e)
            {
                Debug.LogException(e);
            }
            EditorApplication.Exit(code);
        }
    }
}
