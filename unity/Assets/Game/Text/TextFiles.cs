using System.Globalization;
using System.IO;
using UnityEngine;

namespace NotMyBag.Text
{
    /// <summary>Gives the phrases to Say before anything else runs. tools/build.ps1 puts content/texts inside the game.</summary>
    public static class TextFiles
    {
        /// <summary>The language of Windows, such as "pt-PT". Unity's own answer does not tell Portugal from Brazil.</summary>
        public static string WindowsLanguage => CultureInfo.CurrentUICulture.Name;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Load()
        {
#if UNITY_EDITOR
            // The project itself has no copy of the texts, so the Editor reads them where they are written.
            var folder = Path.Combine(Application.dataPath, "..", "..", "content", "texts");
            if (Directory.Exists(folder)) foreach (var file in Directory.GetFiles(folder, "*.json")) Say.Load(File.ReadAllText(file));
#endif
            foreach (var file in Resources.LoadAll<TextAsset>("Texts")) Say.Load(file.text);
        }
    }
}
