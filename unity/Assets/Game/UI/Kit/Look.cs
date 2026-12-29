using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.TextCore.LowLevel;
using UnityEngine.TextCore.Text;

namespace NotMyBag.UI
{
    /// <summary>The palette of docs/DESENHO.md, and the only place that names the fonts.</summary>
    public static class Look
    {
        public static readonly Color Green = Rgb(0x1F3A34), Bordeaux = Rgb(0x6B1F2A), Walnut = Rgb(0x5A3A26), Brass = Rgb(0xB08D4A), Cream = Rgb(0xE6D9BC), Night = Rgb(0x0E1626);
        /// <summary>Only for the inspector, in edges. Never under or in words.</summary>
        public static readonly Color Alarm = Rgb(0xC2384A);
        /// <summary>Behind words that lie over the picture of the game.</summary>
        public static readonly Color Dusk = new Color(Night.r, Night.g, Night.b, 0.85f);

        // To change a font: put the file and its licence in UI/Resources/Fonts, and write its name here. Of a variable font Unity takes the regular weight.
        private const string TextFile = "Fonts/Jost", TitleFile = "Fonts/LeagueGothic";
        // Of one line, by the size of the letter. Both fonts ask for more, and the boxes of docs/ECRAS.md have no room for it.
        private const float TextLine = 1.2f, TitleLine = 1.15f;
        // Capitals of the title font sit low in their line.
        private const float TitleRaise = 0.05f;
        // Of Windows, for names from Steam in other alphabets. Simplified Chinese comes before Japanese: they share signs, drawn a little differently.
        private static readonly string[] OfTheSystem = { "Segoe UI", "Microsoft YaHei", "Microsoft JhengHei", "Malgun Gothic", "Yu Gothic", "MS Gothic", "Leelawadee UI", "Nirmala UI", "Segoe UI Symbol", "Segoe UI Emoji", "Ebrima", "Sylfaen" };

        private static FontAsset _text, _title;
        private static List<FontAsset> _reserves;

        /// <summary>For everything that is read.</summary>
        public static FontAsset Font => _text != null ? _text : _text = Make(TextFile, TextLine, 0f, Reserves);
        /// <summary>Tall and narrow, for titles, codes and seconds. What it does not have comes from the other one first.</summary>
        public static FontAsset TitleFont => _title != null ? _title : _title = Make(TitleFile, TitleLine, TitleRaise, Reserves.Prepend(Font));

        private static List<FontAsset> Reserves => _reserves ??= OfTheSystem.Select(f => FontAsset.CreateFontAsset(f, "Regular")).Where(f => f != null).ToList();

        private static FontAsset Make(string file, float line, float raise, IEnumerable<FontAsset> reserves)
        {
            // Large samples, so that a title at 4K keeps its corners.
            var font = FontAsset.CreateFontAsset(Resources.Load<Font>(file), 120, 12, GlyphRenderMode.SDFAA, 2048, 2048);
            var face = font.faceInfo;
            var spare = (face.lineHeight - line * face.pointSize) / 2f;
            (face.lineHeight, face.ascentLine, face.descentLine) = (line * face.pointSize, face.ascentLine - spare - raise * face.pointSize, face.descentLine + spare - raise * face.pointSize);
            font.faceInfo = face;
            font.fallbackFontAssetTable = reserves.ToList();
            return font;
        }

        private static Color Rgb(int hex) => new Color32((byte)(hex >> 16), (byte)(hex >> 8), (byte)hex, 255);
    }
}
