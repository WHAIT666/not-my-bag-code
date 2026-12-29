using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace NotMyBag.Editor
{
    /// <summary>
    /// Writes UI/Resources/Panel.asset. It has to be a file, because only then does Unity put into the game the data to divide words of every language.
    /// Run once, in the copy of artifacts/build, with -executeMethod NotMyBag.Editor.PanelMaker.Make, and bring the file and its .meta back.
    /// </summary>
    public static class PanelMaker
    {
        private const string Folder = "Assets/Game/UI/Resources/";

        public static void Make()
        {
            var panel = ScriptableObject.CreateInstance<PanelSettings>();
            panel.themeStyleSheet = AssetDatabase.LoadAssetAtPath<ThemeStyleSheet>(Folder + "Kit.tss");
            panel.scaleMode = PanelScaleMode.ScaleWithScreenSize;
            panel.referenceResolution = new Vector2Int(1920, 1080);
            panel.screenMatchMode = PanelScreenMatchMode.Expand;
            AssetDatabase.CreateAsset(panel, Folder + "Panel.asset");
            AssetDatabase.SaveAssets();
            EditorApplication.Exit(panel.themeStyleSheet == null ? 1 : 0);
        }
    }
}
