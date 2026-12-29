using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;

namespace NotMyBag.UI
{
    /// <summary>Finds what a player could not read on a screen: words that leave their box, boxes on top of each other, signs without a drawing.</summary>
    public static class Fit
    {
        /// <summary>The name of the dot in the middle, which no box may cover, nor the ring of time around it.</summary>
        public const string Aim = "aim";
        private const float Slack = 1.5f, Smallest = 30f, Ring = 33f;

        public static List<string> Problems(VisualElement screen)
        {
            var found = new List<string>();
            foreach (var words in screen.Query<Words>().ToList().Where(w => w.text.Length > 0 && IsShown(w))) Check(words, found);
            var boxes = screen.Query<Box>().ToList().Where(IsShown).ToList();
            for (var i = 0; i < boxes.Count; i++)
            {
                if (!Holds(screen.worldBound, Seen(boxes[i]))) found.Add($"{Name(boxes[i])} leaves the screen");
                for (var j = i + 1; j < boxes.Count; j++)
                    // The wheel opens over everything else.
                    if ((boxes[i].GetFirstAncestorOfType<Wheel>() == null) == (boxes[j].GetFirstAncestorOfType<Wheel>() == null) && !boxes[i].Contains(boxes[j]) && !boxes[j].Contains(boxes[i]) && Seen(boxes[i]).Overlaps(Seen(boxes[j]))) found.Add($"{Name(boxes[i])} is over {Name(boxes[j])}");
            }
            if (screen.Q(Aim) is { } aim && IsShown(aim))
            {
                var ring = new Rect(aim.worldBound.center - Vector2.one * Ring, Vector2.one * 2f * Ring);
                foreach (var box in boxes.Where(b => b.GetFirstAncestorOfType<Wheel>() == null && Seen(b).Overlaps(ring))) found.Add($"{Name(box)} covers the aim");
            }
            return found;
        }

        private static void Check(Words words, List<string> found)
        {
            var room = words.contentRect;
            var wraps = words.resolvedStyle.whiteSpace == WhiteSpace.Normal;
            var needed = Measure(words, words.text, wraps ? room.width : float.NaN);
            // A word longer than the line would be broken in the middle.
            if (wraps) needed.x = words.text.Split(' ').Max(w => Measure(words, w, float.NaN).x);
            if (needed.y > room.height + Slack || !words.IsName && needed.x > room.width + Slack)
                found.Add($"\"{words.text}\" needs {needed.x:F0} x {needed.y:F0} and has {room.width:F0} x {room.height:F0}");
            for (var around = words.parent; around != null; around = around.parent)
            {
                if (!Holds(around.worldBound, words.worldBound) && !(around is Rows)) found.Add($"\"{words.text}\" leaves its box");
                if (around is Box) break;
            }
            if (words.resolvedStyle.fontSize < Smallest) found.Add($"\"{words.text}\" is only {words.resolvedStyle.fontSize:F0} high");
            if (!words.Font.HasCharacters(words.text, out uint[] missing, true, true)) found.Add($"\"{words.text}\" has no drawing for {string.Join(" ", missing.Select(m => $"U+{m:X4}"))}");
        }

        private static Vector2 Measure(Words words, string text, float width) =>
            words.MeasureTextSize(text, width, float.IsNaN(width) ? VisualElement.MeasureMode.Undefined : VisualElement.MeasureMode.Exactly, 0f, VisualElement.MeasureMode.Undefined);

        // The rows of a list that are out of sight are not on the screen.
        private static bool IsShown(VisualElement e) => e.resolvedStyle.display != DisplayStyle.None && e.resolvedStyle.visibility == Visibility.Visible && Seen(e).height > Slack;

        private static Rect Seen(VisualElement e)
        {
            var a = e.worldBound;
            if (!(e.GetFirstAncestorOfType<Rows>() is { } rows)) return a;
            var b = rows.worldBound;
            return Rect.MinMaxRect(Mathf.Max(a.xMin, b.xMin), Mathf.Max(a.yMin, b.yMin), Mathf.Min(a.xMax, b.xMax), Mathf.Min(a.yMax, b.yMax));
        }

        private static bool Holds(Rect outer, Rect inner) => inner.xMin > outer.xMin - Slack && inner.yMin > outer.yMin - Slack && inner.xMax < outer.xMax + Slack && inner.yMax < outer.yMax + Slack;
        private static string Name(VisualElement box) => $"the box \"{box.Q<Words>()?.text}\"";
    }
}
