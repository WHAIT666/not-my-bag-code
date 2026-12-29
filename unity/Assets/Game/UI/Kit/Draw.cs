using System;
using NotMyBag.Client;
using UnityEngine;
using UnityEngine.UIElements;

namespace NotMyBag.UI
{
    /// <summary>Shapes drawn by code, sharp at any size.</summary>
    public static class Draw
    {
        public static void Fill(Painter2D pen, Color colour, params Vector2[] points)
        {
            Path(pen, points);
            pen.ClosePath();
            pen.fillColor = colour;
            pen.Fill();
        }

        public static void Line(Painter2D pen, Color colour, float width, params Vector2[] points)
        {
            Path(pen, points);
            (pen.strokeColor, pen.lineWidth) = (colour, width);
            pen.Stroke();
        }

        public static void Disc(Painter2D pen, Color colour, Vector2 centre, float radius)
        {
            pen.BeginPath();
            pen.Arc(centre, radius, 0f, 360f);
            pen.fillColor = colour;
            pen.Fill();
        }

        private static void Path(Painter2D pen, Vector2[] points)
        {
            pen.BeginPath();
            pen.MoveTo(points[0]);
            for (var i = 1; i < points.Length; i++) pen.LineTo(points[i]);
        }

        /// <summary>The outline of an old railway ticket: a bite out of each corner.</summary>
        /// <param name="tear">Where the stub ends, with a bite above and below. 0 without a stub.</param>
        public static void Ticket(Painter2D pen, Rect r, float bite, float tear = 0f)
        {
            pen.BeginPath();
            pen.MoveTo(new Vector2(r.x + bite, r.y));
            if (tear > 0f) pen.Arc(new Vector2(tear, r.y), bite, 180f, 0f, ArcDirection.CounterClockwise);
            pen.LineTo(new Vector2(r.xMax - bite, r.y));
            pen.Arc(new Vector2(r.xMax, r.y), bite, 180f, 90f, ArcDirection.CounterClockwise);
            pen.LineTo(new Vector2(r.xMax, r.yMax - bite));
            pen.Arc(new Vector2(r.xMax, r.yMax), bite, 270f, 180f, ArcDirection.CounterClockwise);
            if (tear > 0f) pen.Arc(new Vector2(tear, r.yMax), bite, 360f, 180f, ArcDirection.CounterClockwise);
            pen.LineTo(new Vector2(r.x + bite, r.yMax));
            pen.Arc(new Vector2(r.x, r.yMax), bite, 360f, 270f, ArcDirection.CounterClockwise);
            pen.LineTo(new Vector2(r.x, r.y + bite));
            pen.Arc(new Vector2(r.x, r.y), bite, 90f, 0f, ArcDirection.CounterClockwise);
            pen.ClosePath();
        }

        /// <summary>Whose it is: colour and shape together, on night with a cream edge, so that no colour touches brass or cream.</summary>
        /// <param name="crossed">Taken, or gone from the match.</param>
        public static void Mark(Painter2D pen, Rect r, int colour, bool crossed)
        {
            var size = r.width;
            Ticket(pen, r, size * 0.14f);
            pen.fillColor = Look.Cream;
            pen.Fill();
            Ticket(pen, Inside(r, size * 0.05f), size * 0.14f);
            pen.fillColor = Look.Night;
            pen.Fill();
            Shape(pen, colour, r.center, size * 0.3f);
            if (crossed) Line(pen, Look.Cream, size * 0.09f, r.min + new Vector2(size * 0.16f, size * 0.84f), r.min + new Vector2(size * 0.84f, size * 0.16f));
        }

        public static Rect Inside(Rect r, float by) => new Rect(r.x + by, r.y + by, r.width - 2f * by, r.height - 2f * by);

        /// <summary>The shape that always goes with a colour: circle, square, star, triangle, tall diamond, heart.</summary>
        public static void Shape(Painter2D pen, int which, Vector2 c, float r)
        {
            var colour = Walker.Colour(which);
            Vector2 At(float x, float y) => c + new Vector2(x, y) * r;
            switch (which)
            {
                case 0: Disc(pen, colour, c, r * 0.9f); break;
                case 1: Fill(pen, colour, At(-0.8f, -0.8f), At(0.8f, -0.8f), At(0.8f, 0.8f), At(-0.8f, 0.8f)); break;
                case 2:
                    var star = new Vector2[10];
                    for (var i = 0; i < 10; i++)
                    {
                        var angle = Mathf.PI * (i / 5f - 0.5f);
                        star[i] = At(Mathf.Cos(angle) * (i % 2 == 0 ? 1.1f : 0.46f), Mathf.Sin(angle) * (i % 2 == 0 ? 1.1f : 0.46f) + 0.08f);
                    }
                    Fill(pen, colour, star);
                    break;
                case 3: Fill(pen, colour, At(0f, -0.95f), At(1.05f, 0.85f), At(-1.05f, 0.85f)); break;
                case 4: Fill(pen, colour, At(0f, -1.2f), At(0.6f, 0f), At(0f, 1.2f), At(-0.6f, 0f)); break;
                default:
                    pen.BeginPath();
                    pen.MoveTo(At(0f, 1f));
                    pen.BezierCurveTo(At(-1.7f, -0.25f), At(-0.75f, -1.45f), At(0f, -0.5f));
                    pen.BezierCurveTo(At(0.75f, -1.45f), At(1.7f, -0.25f), At(0f, 1f));
                    pen.fillColor = colour;
                    pen.Fill();
                    break;
            }
        }
    }

    /// <summary>A place for a drawing.</summary>
    public class Drawing : VisualElement
    {
        public Drawing(float width, float height, Action<Painter2D, Rect> draw)
        {
            (style.width, style.height, style.flexShrink) = (width, height, 0f);
            generateVisualContent += c => draw(c.painter2D, contentRect);
        }
    }

    /// <summary>The colour and shape of a seat, as they are when it is drawn.</summary>
    public sealed class Mark : Drawing
    {
        public Mark(int seat, float size, bool crossed = false) : base(size, size, (pen, r) => Draw.Mark(pen, r, Walker.ColourOf(seat), crossed)) { }
    }

    /// <summary>The mark of whoever it is about now, or nothing.</summary>
    public sealed class SeatMark : VisualElement
    {
        private readonly float _size;
        private int _seat = -1, _colour = -1;

        public SeatMark(float size)
        {
            _size = size;
            AddToClassList("seat");
            style.display = DisplayStyle.None;
            style.flexShrink = 0f;
        }

        public void Show(int seat)
        {
            var colour = seat < 0 ? -1 : Walker.ColourOf(seat);
            if (_seat == seat && _colour == colour) return;
            (_seat, _colour) = (seat, colour);
            Clear();
            style.display = seat < 0 ? DisplayStyle.None : DisplayStyle.Flex;
            if (seat >= 0) Add(new Mark(seat, _size));
        }
    }

    /// <summary>Night over the game, for a menu that opens in the middle of it.</summary>
    public sealed class Veil : VisualElement
    {
        public Veil() => style.backgroundColor = new Color(Look.Night.r, Look.Night.g, Look.Night.b, 0.6f);
    }
}
