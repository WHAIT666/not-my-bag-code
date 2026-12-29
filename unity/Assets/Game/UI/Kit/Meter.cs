using UnityEngine;
using UnityEngine.UIElements;

namespace NotMyBag.UI
{
    /// <summary>How loud something is, as a row of lamps. A mark can show where a shout begins.</summary>
    public sealed class Meter : VisualElement
    {
        private const int Lamps = 24;

        private float _value;

        /// <summary>From 0 to 1.</summary>
        public float Value
        {
            set
            {
                if (Mathf.RoundToInt(_value * Lamps) != Mathf.RoundToInt(value * Lamps)) MarkDirtyRepaint();
                _value = value;
            }
        }

        public Meter(float width, float height)
        {
            (style.width, style.height, style.flexShrink) = (width, height, 0f);
            generateVisualContent += c =>
            {
                var step = layout.width / Lamps;
                var lit = Mathf.RoundToInt(_value * Lamps);
                for (var i = 0; i < Lamps; i++)
                    Draw.Line(c.painter2D, i < lit ? Look.Cream : Look.Brass, i < lit ? step * 0.6f : 2f, new Vector2((i + 0.5f) * step, 0f), new Vector2((i + 0.5f) * step, layout.height));
            };
        }

        /// <summary>From decibels, where 0 is the loudest that a microphone can say.</summary>
        public static float OfDb(float db) => Mathf.InverseLerp(-70f, 0f, db);
    }
}
