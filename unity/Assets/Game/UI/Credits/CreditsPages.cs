using System.Collections.Generic;
using NotMyBag.Text;
using UnityEngine;
using UnityEngine.UIElements;

namespace NotMyBag.UI
{
    /// <summary>Who made the game, with what, and the licence of every part that comes from somebody else.</summary>
    public sealed class CreditsPage : Page
    {
        /// <param name="front">Null for a picture.</param>
        public CreditsPage(Front front)
        {
            Title(Say.Of("creditos.title"));
            Note(60f, 156f, 840f, 132f, Say.Of("creditos.made_by"));
            Note(60f, 300f, 840f, 324f, Say.Of("creditos.tools"));
            Note(60f, 636f, 840f, 132f, Say.Of("creditos.thanks"));
            var rows = new Rows(924f, 156f, 936f, 780f);
            foreach (var (name, text) in All)
            {
                var (what, words) = (name, text);
                var row = new Press(Look.Dusk, () => front.Go(() => new LicencePage(front, what, words)));
                row.Column(new Words(what, Letter.S, true));
                rows.Row(row, 84f);
            }
            Add(rows);
            Button(Say.Of("menu.back_one"), 60f, 828f, 660f, 96f, () => front.Back());
            Add(Help.Box(true));
        }

        /// <summary>tools/build.ps1 puts THIRD-PARTY-NOTICES.txt inside the game.</summary>
        public static List<(string Name, string Text)> All
        {
            get
            {
                var file = Resources.Load<TextAsset>("Licences");
                return file == null ? new List<(string, string)>() : Notices.Read(file.text);
            }
        }
    }

    /// <summary>One licence, as it was written. Up and down go from one paragraph to the next.</summary>
    public sealed class LicencePage : Page
    {
        public LicencePage(Front front, string name, string text)
        {
            var title = Title(name);
            title.style.width = 1800f;
            var rows = new Rows(60f, 156f, 1800f, 780f);
            foreach (var paragraph in Notices.Paragraphs(text)) rows.Row(new Paragraph(paragraph));
            Add(rows);
            Add(Help.Box(true));
        }

        /// <summary>It can be chosen only so that the list follows.</summary>
        private sealed class Paragraph : Box
        {
            public Paragraph(string text) : base(Look.Dusk)
            {
                focusable = true;
                Add(new Words(text) { style = { flexShrink = 1f } });
                RegisterCallback<FocusInEvent>(_ => MarkDirtyRepaint());
                RegisterCallback<FocusOutEvent>(_ => MarkDirtyRepaint());
            }
        }
    }
}
