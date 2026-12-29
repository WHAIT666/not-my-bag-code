using UnityEngine;
using UnityEngine.UIElements;

namespace NotMyBag.UI
{
    /// <summary>The twelve items, drawn by code on a square of 100, in ink on paper or in brass and cream on a plate. In the order of ItemKinds.</summary>
    public sealed class ItemPicture : Drawing
    {
        private struct Inks { public Color Line, Fill, Deep, Back; }

        private static readonly Inks OnPaper = new Inks { Line = Look.Night, Fill = Look.Bordeaux, Deep = Look.Walnut, Back = Look.Cream };
        private static readonly Inks OnPlate = new Inks { Line = Look.Cream, Fill = Look.Brass, Deep = Look.Walnut, Back = Look.Night };

        private readonly int[] _kind;

        /// <summary>None for nothing at all.</summary>
        public int Kind { set { if (_kind[0] != value) { _kind[0] = value; MarkDirtyRepaint(); } } }

        public ItemPicture(int kind, float size, bool onPaper = false) : this(new[] { kind }, size, onPaper) { }

        private ItemPicture(int[] kind, float size, bool onPaper) : base(size, size, (pen, r) => new Sheet(pen, r, onPaper ? OnPaper : OnPlate).Item(kind[0])) => _kind = kind;

        private readonly struct Sheet
        {
            private readonly Painter2D _pen;
            private readonly Rect _r;
            private readonly Inks _k;

            public Sheet(Painter2D pen, Rect r, Inks inks) => (_pen, _r, _k) = (pen, r, inks);

            public void Item(int kind)
            {
                switch (kind)
                {
                    case 0: Cheese(); break;
                    case 1: Bottle(); break;
                    case 2: Inkwell(); break;
                    case 3: Bucket(); break;
                    case 4: Cuckoo(); break;
                    case 5: Chicken(); break;
                    case 6: Alarm(); break;
                    case 7: Fish(); break;
                    case 8: Frog(); break;
                    case 9: Coal(); break;
                    case 10: Ham(); break;
                    case 11: Bust(); break;
                }
            }

            private void Cheese()
            {
                Fill(_k.Fill, 6, 52, 70, 22, 94, 40, 94, 52);
                Fill(_k.Line, 6, 56, 94, 56, 94, 84, 6, 84);
                Disc(_k.Back, 30, 70, 7);
                Disc(_k.Back, 58, 76, 5);
                Disc(_k.Back, 78, 66, 6);
                Disc(_k.Back, 66, 38, 5);
            }

            private void Bottle()
            {
                Fill(_k.Fill, 43, 4, 57, 4, 57, 14, 43, 14);
                Fill(_k.Line, 42, 16, 58, 16, 58, 32, 70, 46, 70, 96, 30, 96, 30, 46, 42, 32);
                Fill(_k.Back, 34, 56, 66, 56, 66, 82, 34, 82);
                Line(_k.Fill, 4, 40, 65, 60, 65);
                Line(_k.Fill, 4, 40, 73, 54, 73);
            }

            private void Inkwell()
            {
                Line(_k.Fill, 5, 58, 40, 86, 6);
                Fill(_k.Fill, 86, 4, 94, 18, 76, 32, 70, 26);
                Fill(_k.Line, 40, 40, 66, 40, 66, 52, 84, 64, 84, 92, 16, 92, 16, 64, 40, 52);
                Fill(_k.Back, 24, 70, 76, 70, 76, 74, 24, 74);
            }

            private void Bucket()
            {
                Line(_k.Line, 4, 14, 36, 22, 12, 50, 4, 78, 12, 86, 36);
                Fill(_k.Line, 12, 36, 88, 36, 78, 94, 22, 94);
                Fill(_k.Fill, 12, 36, 88, 36, 86, 48, 72, 48, 70, 68, 62, 68, 60, 50, 40, 50, 38, 60, 30, 60, 28, 48, 14, 48);
            }

            private void Cuckoo()
            {
                Line(_k.Line, 2, 38, 70, 38, 90);
                Line(_k.Line, 2, 62, 70, 62, 96);
                Fill(_k.Line, 34, 82, 42, 82, 42, 92, 38, 96, 34, 92);
                Fill(_k.Line, 58, 86, 66, 86, 66, 96, 62, 100, 58, 96);
                Fill(_k.Fill, 22, 34, 78, 34, 74, 74, 26, 74);
                Fill(_k.Line, 50, 0, 92, 36, 86, 42, 50, 12, 14, 42, 8, 36);
                Fill(_k.Fill, 50, 14, 76, 36, 24, 36);
                Fill(_k.Back, 43, 22, 57, 22, 57, 36, 43, 36);
                Fill(_k.Line, 46, 27, 52, 24, 55, 28, 61, 30, 55, 32, 48, 34);
                Disc(_k.Line, 50, 55, 16.5f);
                Disc(_k.Back, 50, 55, 14);
                Line(_k.Line, 2, 50, 45, 50, 55, 57, 59);
            }

            private void Chicken()
            {
                Line(_k.Fill, 3, 46, 78, 44, 96, 36, 96);
                Line(_k.Fill, 3, 58, 78, 58, 96, 50, 96);
                Fill(_k.Line, 4, 30, 20, 44, 40, 50, 58, 44, 64, 22, 76, 16, 84, 24, 84, 50, 72, 74, 52, 82, 28, 76, 14, 58);
                Fill(_k.Fill, 84, 26, 98, 31, 84, 36);
                foreach (var x in new[] { 66f, 74f, 82f }) Disc(_k.Fill, x, 14, 6);
                Disc(_k.Back, 77, 26, 3);
                Line(_k.Back, 3, 30, 56, 42, 68, 58, 62);
            }

            private void Alarm()
            {
                Disc(_k.Fill, 26, 22, 15);
                Disc(_k.Fill, 74, 22, 15);
                Line(_k.Line, 6, 26, 86, 18, 97);
                Line(_k.Line, 6, 74, 86, 82, 97);
                Disc(_k.Line, 50, 57, 36);
                Disc(_k.Back, 50, 57, 28);
                Line(_k.Line, 5, 50, 38, 50, 57, 64, 66);
                Line(_k.Fill, 6, 50, 8, 50, 20);
            }

            private void Fish()
            {
                Fill(_k.Fill, 82, 30, 98, 14, 98, 60, 84, 48);
                Fill(_k.Fill, 4, 62, 14, 46, 30, 42, 30, 74, 14, 74);
                Disc(_k.Back, 15, 58, 3);
                Fill(_k.Line, 26, 36, 78, 22, 90, 52, 40, 84, 24, 76);
                foreach (var y in new[] { 0f, 10f, 20f }) Line(_k.Back, 3, 38, 48 + y, 70 - y / 2f, 38 + y);
            }

            private void Frog()
            {
                Fill(_k.Fill, 28, 4, 72, 4, 72, 16, 28, 16);
                Line(_k.Line, 4, 32, 18, 22, 30, 22, 94, 78, 94, 78, 30, 68, 18);
                Disc(_k.Fill, 40, 54, 8);
                Disc(_k.Fill, 60, 54, 8);
                Fill(_k.Fill, 32, 58, 68, 58, 74, 74, 70, 86, 30, 86, 26, 74);
                Disc(_k.Back, 40, 53, 3.5f);
                Disc(_k.Back, 60, 53, 3.5f);
                Line(_k.Back, 3, 38, 70, 50, 74, 62, 70);
            }

            private void Coal()
            {
                Fill(_k.Fill, 34, 14, 48, 4, 62, 8, 70, 18, 60, 26, 40, 26);
                Fill(_k.Line, 26, 26, 74, 26, 84, 50, 88, 92, 12, 92, 16, 50);
                Line(_k.Fill, 5, 26, 28, 74, 28);
                Fill(_k.Back, 34, 56, 50, 48, 66, 56, 62, 74, 40, 76);
            }

            private void Ham()
            {
                Line(_k.Fill, 9, 62, 34, 86, 12);
                Disc(_k.Fill, 84, 8, 7);
                Disc(_k.Fill, 92, 16, 7);
                Fill(_k.Line, 60, 26, 72, 38, 70, 62, 54, 84, 30, 92, 10, 82, 6, 60, 18, 40, 40, 30);
                Disc(_k.Fill, 32, 64, 15);
                Disc(_k.Back, 32, 64, 6);
            }

            private void Bust()
            {
                Fill(_k.Fill, 24, 86, 76, 86, 80, 98, 20, 98);
                Fill(_k.Line, 12, 84, 18, 62, 40, 54, 60, 54, 82, 62, 88, 84);
                Fill(_k.Line, 40, 40, 60, 40, 60, 58, 40, 58);
                Disc(_k.Line, 50, 26, 20);
                Fill(_k.Fill, 34, 34, 50, 30, 66, 34, 60, 39, 50, 36, 40, 39);
                Fill(_k.Back, 44, 58, 56, 58, 50, 78);
            }

            private Vector2 At(float x, float y) => _r.position + new Vector2(x, y) * (_r.width / 100f);

            private Vector2[] Points(float[] xy)
            {
                var points = new Vector2[xy.Length / 2];
                for (var i = 0; i < points.Length; i++) points[i] = At(xy[2 * i], xy[2 * i + 1]);
                return points;
            }

            private void Fill(Color colour, params float[] xy) => Draw.Fill(_pen, colour, Points(xy));
            private void Line(Color colour, float width, params float[] xy) => Draw.Line(_pen, colour, width * _r.width / 100f, Points(xy));
            private void Disc(Color colour, float x, float y, float radius) => Draw.Disc(_pen, colour, At(x, y), radius * _r.width / 100f);
        }
    }
}
