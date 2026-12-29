using System;
using NotMyBag.Audio;
using UnityEngine;
using UnityEngine.TextCore.Text;
using UnityEngine.UIElements;

namespace NotMyBag.UI
{
    public enum Letter { S, M, L, XL }

    /// <summary>Text that arrives ready, in the language of the player.</summary>
    public sealed class Words : Label
    {
        /// <param name="isName">Names of people may end in dots. Nothing else may be cut.</param>
        public Words(string text, Letter letter = Letter.S, bool isName = false, string look = null) : base(text)
        {
            // Somebody may be called <size=300> on Steam.
            enableRichText = false;
            AddToClassList("words");
            AddToClassList("words-" + letter.ToString().ToLowerInvariant());
            if (isName) AddToClassList("name");
            Font = letter == Letter.L || letter == Letter.XL ? Look.TitleFont : Look.Font;
            style.unityFontDefinition = FontDefinition.FromSDFFont(Font);
            if (look != null) AddToClassList(look);
        }

        public FontAsset Font { get; }
        public bool IsName => ClassListContains("name");
    }

    /// <summary>One of the boxes of docs/ECRAS.md, looking like an enamel plate with a brass line.</summary>
    public class Box : VisualElement
    {
        private const float Bite = 12f, Edge = 6f;

        public Color Colour { get; set; }
        public Color Line { get; set; } = Look.Brass;
        /// <summary>A thick edge, for the inspector.</summary>
        public Color? Rim { get; set; }
        protected float Tear { get; set; }
        /// <summary>How much time is left, from 1 to 0, in a line below. 0 for no line.</summary>
        public float Left { get; set; }

        public Box(Color colour)
        {
            Colour = colour;
            AddToClassList("box");
            generateVisualContent += c => Paint(c.painter2D);
        }

        /// <summary>Place and size in the 1920 x 1080 of docs/ECRAS.md.</summary>
        /// <param name="low">Keeps its distance to the bottom in taller windows.</param>
        public Box At(float x, float y, float width, float height, bool low = false)
        {
            style.position = Position.Absolute;
            (style.left, style.width, style.height) = (x, width, height);
            if (low) style.bottom = Stage.Height - y - height; else style.top = y;
            return this;
        }

        /// <summary>One line of text below another, in the space that is left.</summary>
        public Box Column(params VisualElement[] lines)
        {
            var column = new VisualElement();
            column.AddToClassList("column");
            foreach (var line in lines) column.Add(line);
            Add(column);
            return this;
        }

        public Box With(VisualElement piece, float gap = 18f)
        {
            piece.style.marginRight = gap;
            Add(piece);
            return this;
        }

        protected virtual void Paint(Painter2D pen)
        {
            var all = new Rect(0f, 0f, layout.width, layout.height);
            Draw.Ticket(pen, all, Bite, Tear);
            pen.fillColor = Colour;
            pen.Fill();
            if (!enabledInHierarchy) return;
            var rim = focusController?.focusedElement == this ? Look.Cream : Rim;
            Draw.Ticket(pen, Draw.Inside(all, rim.HasValue ? Edge / 2f : Edge), Bite, Tear);
            (pen.strokeColor, pen.lineWidth) = (rim ?? Line, rim.HasValue ? Edge : 2f);
            pen.Stroke();
            var y = layout.height - Edge;
            if (Left > 0f) Draw.Line(pen, Look.Cream, Edge, new Vector2(18f, y), new Vector2(18f + (layout.width - 36f) * Left, y));
        }
    }

    /// <summary>A box to choose and press, with a mouse, a keyboard or a controller. The chosen one is velvet with a cream edge and an arrow.</summary>
    public class Press : Box
    {
        private readonly Color _still;

        public event Action Pressed;
        /// <summary>False where something else is on the left, such as a number.</summary>
        public bool HasArrow { get; set; } = true;

        public Press(Color colour, Action pressed = null) : base(colour)
        {
            _still = colour;
            Pressed = pressed;
            focusable = true;
            AddToClassList("press");
            // The mouse chooses what it touches, so there is never one thing chosen and another lit.
            RegisterCallback<PointerEnterEvent>(_ => Focus());
            RegisterCallback<FocusInEvent>(e =>
            {
                Light(true);
                // Not for the first one of a page, which nobody chose.
                if (e.relatedTarget != null) SoundPlayer.Current?.Play("ui_move");
            });
            RegisterCallback<FocusOutEvent>(_ => Light(false));
            RegisterCallback<ClickEvent>(_ => Submit());
            RegisterCallback<NavigationSubmitEvent>(_ => Submit());
        }

        public Press(string text, Color colour, Action pressed = null, Letter letter = Letter.M) : this(colour, pressed) => Add(new Words(text, letter));

        protected virtual void Submit()
        {
            SoundPlayer.Current?.Play("ui_select");
            Pressed?.Invoke();
        }

        private void Light(bool on)
        {
            Colour = on ? Look.Bordeaux : _still;
            MarkDirtyRepaint();
        }

        protected override void Paint(Painter2D pen)
        {
            base.Paint(pen);
            var y = layout.height / 2f;
            if (HasArrow && focusController?.focusedElement == this) Draw.Fill(pen, Look.Cream, new Vector2(15f, y - 12f), new Vector2(27f, y), new Vector2(15f, y + 12f));
        }
    }
}
