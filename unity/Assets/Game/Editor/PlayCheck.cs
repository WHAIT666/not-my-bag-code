using System;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace NotMyBag.Editor
{
    /// <summary>
    /// Runs one check of the game inside the Editor, without building it: a minute instead of ten, to try pictures and shaders. Boot reads
    /// the same arguments there. Only for trying: the check that counts runs in the built game. Used by tools/fora.ps1.
    /// </summary>
    public static class PlayCheck
    {
        private const string Asked = "NotMyBag.Editor.PlayCheck.Run";

        public static void Run()
        {
            EditorSceneManager.OpenScene(EditorBuildSettings.scenes.First(s => s.enabled).path);
            // Without a game window in sight no frame ever ends.
            EditorWindow.GetWindow(Type.GetType("UnityEditor.GameView,UnityEditor")).Show();
            EditorApplication.EnterPlaymode();
        }

        // Entering play mode loads the code again, so whoever listens has to start again too.
        [InitializeOnLoadMethod]
        private static void Listen()
        {
            if (!Environment.GetCommandLineArgs().Contains(Asked)) return;
            Application.logMessageReceived += (text, _, _) =>
            {
                if (!text.StartsWith("[check] ", StringComparison.Ordinal) || text.StartsWith("[check] rules", StringComparison.Ordinal)) return;
                EditorApplication.delayCall += () => EditorApplication.Exit(text.Contains(" FAILED") ? 1 : 0);
            };
        }
    }
}
