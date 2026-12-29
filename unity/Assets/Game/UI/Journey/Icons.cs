using UnityEngine;
using UnityEngine.UIElements;

namespace NotMyBag.UI
{
    /// <summary>What bells ask for, and the gong of the inspector, on a square of 100.</summary>
    public static class Icons
    {
        public static void Soup(Painter2D pen, Rect r)
        {
            pen.BeginPath();
            pen.Arc(At(r, 50, 50), r.width * 0.4f, 0f, 180f);
            pen.ClosePath();
            pen.fillColor = Look.Cream;
            pen.Fill();
            Line(pen, r, Look.Cream, 7, 4, 50, 96, 50);
            Line(pen, r, Look.Cream, 7, 32, 94, 68, 94);
            foreach (var x in new[] { 34, 50, 66 }) Line(pen, r, Look.Cream, 6, x, 36, x + 6, 26, x - 2, 16, x + 4, 6);
        }

        public static void Window(Painter2D pen, Rect r)
        {
            Line(pen, r, Look.Cream, 8, 14, 8, 86, 8, 86, 92, 14, 92, 14, 4);
            Line(pen, r, Look.Cream, 8, 14, 48, 86, 48);
            Line(pen, r, Look.Cream, 6, 36, 62, 50, 76, 64, 62);
        }

        public static void Hands(Painter2D pen, Rect r)
        {
            pen.lineCap = LineCap.Round;
            foreach (var x in new[] { 4, 54 })
            {
                Fill(pen, r, Look.Cream, x, 48, x + 42, 48, x + 38, 92, x + 6, 92);
                for (var i = 0; i < 4; i++) Line(pen, r, Look.Cream, 8, x + 4 + i * 11, 52, x + 4 + i * 11, i == 0 || i == 3 ? 26 : 14);
            }
            pen.lineCap = LineCap.Butt;
        }

        public static void Gong(Painter2D pen, Rect r)
        {
            Line(pen, r, Look.Cream, 6, 12, 98, 12, 6, 88, 6, 88, 98);
            Line(pen, r, Look.Cream, 3, 34, 6, 34, 30);
            Line(pen, r, Look.Cream, 3, 66, 6, 66, 30);
            Draw.Disc(pen, Look.Cream, At(r, 50, 52), r.width * 0.3f);
            Draw.Disc(pen, Look.Bordeaux, At(r, 50, 52), r.width * 0.22f);
            Draw.Disc(pen, Look.Cream, At(r, 50, 52), r.width * 0.09f);
        }

        private static Vector2 At(Rect r, float x, float y) => r.position + new Vector2(x, y) * (r.width / 100f);

        private static Vector2[] Points(Rect r, float[] xy)
        {
            var points = new Vector2[xy.Length / 2];
            for (var i = 0; i < points.Length; i++) points[i] = At(r, xy[2 * i], xy[2 * i + 1]);
            return points;
        }

        private static void Fill(Painter2D pen, Rect r, Color colour, params float[] xy) => Draw.Fill(pen, colour, Points(r, xy));
        private static void Line(Painter2D pen, Rect r, Color colour, float width, params float[] xy) => Draw.Line(pen, colour, width * r.width / 100f, Points(r, xy));
    }
}
