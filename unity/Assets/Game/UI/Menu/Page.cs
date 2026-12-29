using System;
using NotMyBag.Client;
using NotMyBag.Net;
using UnityEngine;
using UnityEngine.UIElements;

namespace NotMyBag.UI
{
    /// <summary>One screen. It is made again when the language changes, so it asks for its words only as it is made or in Refresh.</summary>
    public abstract class Page : VisualElement
    {
        // docs/ECRAS.md promises whole names up to 16 letters.
        private const int LongestInPhrase = 17;

        /// <summary>The train behind the menus is a picture to look at only on the first one.</summary>
        public virtual bool HasClearPicture => false;

        /// <summary>Several times a second while the page is open.</summary>
        public virtual void Refresh() { }

        /// <summary>In every frame, for keys.</summary>
        public virtual void Tick() { }

        /// <summary>The keys are for this page alone now, and the menu must not move with them.</summary>
        public virtual bool HasKeys => false;

        /// <summary>Another page takes its place, or none.</summary>
        public virtual void Closed() { }

        /// <summary>Esc or B. True when the page used it itself.</summary>
        public virtual bool Back() => false;

        protected Box Title(string text)
        {
            var title = new Box(Look.Dusk).At(60f, 48f, 1080f, 84f);
            title.Add(new Words(text, Letter.L, true));
            Add(title);
            return title;
        }

        /// <summary>Several lines of plain words.</summary>
        protected Words Note(float x, float y, float width, float height, string text = "", bool low = false, Color? colour = null)
        {
            var words = new Words(text);
            Add(new Box(colour ?? Look.Dusk).At(x, y, width, height, low).Column(words));
            return words;
        }

        protected Press Button(string text, float x, float y, float width, float height, Action pressed, Color? colour = null, bool low = false, Letter letter = Letter.M)
        {
            var button = new Press(text, colour ?? Look.Dusk, pressed, letter);
            Add(button.At(x, y, width, height, low));
            return button;
        }

        /// <summary>A name in the middle of a phrase. A whole box for the name takes it as it is, and shortens it by itself.</summary>
        public static string Short(string name) => name.Length <= LongestInPhrase ? name : PersonName.Cut(name, LongestInPhrase - 1).TrimEnd() + "…";

        /// <summary>What people would call out, where there is room for one word: the first name, or "Pass. 2". The colour and the shape tell two of them apart.</summary>
        public static string First(string name)
        {
            var words = name.Split(' ');
            var fits = Settings.Now.TextSize == TextSize.Normal ? 13 : Settings.Now.TextSize == TextSize.Large ? 11 : 9;
            if (name.Length <= fits || words.Length < 2) return name;
            return int.TryParse(words[words.Length - 1], out _) ? PersonName.Cut(words[0], 4) + ". " + words[words.Length - 1] : words[0];
        }

        /// <summary>The first name in a phrase that has only two short lines.</summary>
        public static string Brief(string name)
        {
            var (first, fits) = (First(name), Settings.Now.TextSize == TextSize.Huge ? 9 : 13);
            return first.Length <= fits ? first : PersonName.Cut(first, fits - 1) + "…";
        }

        /// <summary>Shows or hides a box that keeps its place.</summary>
        protected static void Shown(VisualElement box, bool shown) => box.style.display = shown ? DisplayStyle.Flex : DisplayStyle.None;
    }
}
