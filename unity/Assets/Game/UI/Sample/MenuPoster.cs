using System;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;

namespace NotMyBag.UI
{
    /// <summary>The train at the platform, at night, as a railway poster of the 1930s: flat colours and one vanishing point. Behind the sample menu.</summary>
    public sealed class MenuPoster : VisualElement
    {
        private const float Focal = 900f, Eye = 1.6f, Side = 2.4f, Roof = 3.5f, Near = 1.05f, Far = 60f, Step = 2.6f;

        private static readonly Color Lamp = new Color32(0xE2, 0xB8, 0x6A, 255), Hill = new Color32(0x14, 0x24, 0x2C, 255), Floor = new Color32(0x2A, 0x20, 0x22, 255),
            Pool = new Color32(0x6E, 0x4C, 0x32, 255), Top = new Color32(0x16, 0x1A, 0x22, 255);

        /// <param name="veiled">Behind a page with many things to choose, which would fight with the picture.</param>
        public MenuPoster(bool veiled = false)
        {
            pickingMode = PickingMode.Ignore;
            generateVisualContent += c =>
            {
                var r = contentRect;
                Paint(c.painter2D, r);
                if (veiled) Draw.Fill(c.painter2D, new Color(Look.Night.r, Look.Night.g, Look.Night.b, 0.82f), r.min, new Vector2(r.xMax, r.y), r.max, new Vector2(r.x, r.yMax));
            };
        }

        private static void Paint(Painter2D pen, Rect r)
        {
            // The vanishing point stays in the same place of the 16:9 in the middle.
            var eye = new Vector2(r.center.x - 60f, r.center.y + 70f);
            Vector2 At(float x, float y, float z) => eye + new Vector2(x, Eye - y) * (Focal / z);
            Vector2 OnTrain(float along, float y) => At(Side, y, along);

            Draw.Fill(pen, Look.Night, r.min, new Vector2(r.xMax, r.y), r.max, new Vector2(r.x, r.yMax));
            Draw.Disc(pen, Look.Cream, eye + new Vector2(262f, -318f), 112f);
            Draw.Fill(pen, Hill, new Vector2(r.x, eye.y), new Vector2(r.x, eye.y - 90f), eye + new Vector2(-620f, -190f), eye + new Vector2(-380f, -80f), eye + new Vector2(-170f, -130f), eye + new Vector2(140f, -20f), eye + new Vector2(140f, 0f));
            Draw.Fill(pen, Floor, new Vector2(r.x, eye.y), eye, new Vector2(r.xMax, eye.y), r.max, new Vector2(r.x, r.yMax));

            // The side of the train, in bands that all run to the same point.
            void Band(Color colour, float low, float high) => Draw.Fill(pen, colour, OnTrain(Near, low), OnTrain(Near, high), OnTrain(Far, high), OnTrain(Far, low));
            Band(Top, 0f, Roof);
            Band(Look.Green, 0.35f, 3.1f);
            Band(Look.Bordeaux, 2.6f, 2.95f);
            Band(Look.Brass, 2.56f, 2.6f);
            Band(Look.Brass, 2.95f, 2.99f);
            Band(Look.Brass, 1.02f, 1.06f);

            for (var i = 14; i >= 0; i--)
            {
                var (from, to) = (1.5f + i * Step, 1.5f + i * Step + 1.7f);
                Draw.Fill(pen, Pool, At(Side - 0.4f, 0f, from), At(Side - 0.4f, 0f, to), At(Side - 2.2f, 0f, to + 0.5f), At(Side - 2.2f, 0f, from + 0.5f));
                Draw.Fill(pen, Look.Brass, OnTrain(from - 0.05f, 1.2f), OnTrain(from - 0.05f, 2.45f), OnTrain(to + 0.05f, 2.45f), OnTrain(to + 0.05f, 1.2f));
                Draw.Fill(pen, Lamp, OnTrain(from, 1.25f), OnTrain(from, 2.4f), OnTrain(to, 2.4f), OnTrain(to, 1.25f));
                foreach (var edge in new[] { from, to })
                {
                    var inwards = edge == from ? 1f : -1f;
                    Draw.Fill(pen, Look.Bordeaux, OnTrain(edge, 2.4f), OnTrain(edge + inwards * 0.42f, 2.4f), OnTrain(edge + inwards * 0.2f, 2.1f), OnTrain(edge + inwards * 0.07f, 1.8f), OnTrain(edge + inwards * 0.1f, 1.25f), OnTrain(edge, 1.25f));
                }
                if (i % 3 != 2) Passenger(pen, i, (x, y) => OnTrain((from + to) / 2f + x, 1.25f + y));
            }
            Draw.Line(pen, Look.Brass, 4f, At(Side - 0.55f, 0f, Near), At(Side - 0.55f, 0f, Far));

            Bag(pen, eye + new Vector2(110f, 130f));
        }

        // Very serious people. The nearest one holds a hen.
        private static void Passenger(Painter2D pen, int i, Func<float, float, Vector2> at)
        {
            void Round(Color colour, float x, float y, float wide, float high) =>
                Draw.Fill(pen, colour, Enumerable.Range(0, 32).Select(k => at(x + Mathf.Cos(k * Mathf.PI / 16f) * wide, y + Mathf.Sin(k * Mathf.PI / 16f) * high)).ToArray());
            void Shape(Color colour, params float[] xy) => Draw.Fill(pen, colour, Enumerable.Range(0, xy.Length / 2).Select(k => at(xy[2 * k], xy[2 * k + 1])).ToArray());

            if (i == 0)
            {
                Shape(Look.Bordeaux, 0.2f, 0.34f, 0.2f, 0.18f, 0.4f, 0.08f, 0.56f, 0.14f, 0.62f, 0.3f, 0.62f, 0.5f, 0.55f, 0.55f, 0.49f, 0.5f, 0.46f, 0.36f, 0.34f, 0.32f);
                Shape(Look.Brass, 0.61f, 0.5f, 0.69f, 0.46f, 0.61f, 0.44f);
                foreach (var x in new[] { 0.5f, 0.545f, 0.59f }) Round(Look.Bordeaux, x, 0.56f, 0.026f, 0.036f);
                Round(Look.Cream, 0.575f, 0.49f, 0.013f, 0.015f);
            }
            Shape(Look.Night, -0.36f, 0f, -0.34f, 0.3f, -0.28f, 0.41f, -0.09f, 0.48f, -0.07f, 0.58f, 0.07f, 0.58f, 0.09f, 0.48f, 0.28f, 0.41f, 0.34f, 0.3f, 0.36f, 0f);
            Round(Look.Night, 0f, 0.69f, 0.115f, 0.15f);
            if (i == 0) Shape(Look.Night, 0.3f, 0.02f, 0.3f, 0.16f, 0.5f, 0.19f, 0.52f, 0.1f);
            switch (i % 5)
            {
                case 0:
                    Round(Look.Night, 0f, 0.8f, 0.14f, 0.13f);
                    Round(Look.Night, 0f, 0.78f, 0.21f, 0.028f);
                    break;
                case 1: Shape(Look.Night, -0.2f, 0.76f, -0.2f, 0.8f, -0.12f, 0.8f, -0.13f, 1.03f, 0.13f, 1.03f, 0.12f, 0.8f, 0.2f, 0.8f, 0.2f, 0.76f); break;
                case 3:
                    Round(Look.Night, 0f, 0.8f, 0.27f, 0.045f);
                    Round(Look.Night, 0f, 0.83f, 0.13f, 0.08f);
                    Shape(Look.Night, -0.1f, 0.84f, -0.26f, 1.04f, -0.2f, 1.06f, -0.03f, 0.88f);
                    break;
                default: Shape(Look.Night, -0.13f, 0.76f, -0.17f, 0.9f, 0.17f, 0.9f, 0.13f, 0.76f); break;
            }
        }

        /// <summary>The one that belongs to nobody.</summary>
        private static void Bag(Painter2D pen, Vector2 corner)
        {
            Vector2 At(float x, float y) => corner + new Vector2(x, y);
            void Block(Color colour, float x0, float y0, float x1, float y1) => Draw.Fill(pen, colour, At(x0, y0), At(x1, y0), At(x1, y1), At(x0, y1));
            Draw.Fill(pen, Look.Night, At(4f, 170f), At(256f, 170f), At(120f, 200f), At(-150f, 200f));
            Draw.Line(pen, Look.Brass, 9f, At(96f, 6f), At(102f, -20f), At(158f, -20f), At(164f, 6f));
            Block(Look.Bordeaux, 0f, 4f, 260f, 174f);
            Block(Look.Walnut, 38f, 4f, 60f, 174f);
            Block(Look.Walnut, 200f, 4f, 222f, 174f);
            Block(Look.Night, 0f, 52f, 260f, 55f);
            foreach (var x in new[] { 38f, 200f }) Block(Look.Brass, x - 3f, 46f, x + 25f, 64f);
            foreach (var (x, y, dx, dy) in new[] { (0f, 4f, 1f, 1f), (260f, 4f, -1f, 1f), (0f, 174f, 1f, -1f), (260f, 174f, -1f, -1f) })
                Draw.Fill(pen, Look.Brass, At(x, y), At(x + dx * 24f, y), At(x, y + dy * 24f));
            Draw.Line(pen, Look.Cream, 2f, At(110f, -18f), At(118f, 62f));
            Draw.Fill(pen, Look.Cream, At(118f, 56f), At(136f, 72f), At(148f, 138f), At(108f, 145f), At(98f, 78f));
            Draw.Disc(pen, Look.Bordeaux, At(118f, 72f), 5f);
        }
    }
}
