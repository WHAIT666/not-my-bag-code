using System;
using System.Linq;
using NotMyBag.Audio;
using NotMyBag.Client;
using NotMyBag.Match;
using NotMyBag.Text;
using UnityEngine;
using UnityEngine.UIElements;

namespace NotMyBag.UI
{
    /// <summary>The menu inside a match. The match goes on unless this player is alone, and it says which.</summary>
    public sealed class PausePage : Page
    {
        private readonly Front _front;
        private readonly Words _note;

        /// <param name="front">Null for a picture.</param>
        /// <param name="isStopped">Only for a picture.</param>
        public PausePage(Front front, bool isStopped = false)
        {
            _front = front;
            Title(Say.Of("pausa.title"));
            Button(Say.Of("pausa.go_on"), 60f, 276f, 660f, 96f, () => _front.Resume(), Look.Green);
            Button(Say.Of("pausa.people"), 60f, 384f, 660f, 96f, () => _front.Go(() => new PeoplePage(_front, null)));
            Button(Say.Of("opcoes.title"), 60f, 492f, 660f, 96f, () => _front.Go(() => new OptionsPage(_front)));
            Button(Say.Of("menu.quit"), 60f, 600f, 660f, 96f, () => _front.Go(() => new ConfirmPage(_front, Say.Of(!_front.Host.IsHosting ? "pausa.leave_sure" : Walker.All.Count > 1 ? "sala.leave_sure" : "pausa.leave_alone"), Say.Of("pausa.leave"), () => _front.Rooms.Leave())));
            _note = Note(60f, 156f, 1080f, 84f, Say.Of(isStopped ? "pausa.stopped" : "pausa.goes_on"));
            Add(Help.Box(true));
        }

        // Somebody may come in while it is open.
        public override void Refresh() => _note.text = Say.Of(_front.IsStopped ? "pausa.stopped" : "pausa.goes_on");

        public override bool Back()
        {
            _front.Resume();
            return true;
        }
    }

    /// <summary>What somebody reads who comes in the middle of a station, or who only watches.</summary>
    public sealed class JoinedPage : Page
    {
        private readonly Front _front;

        /// <param name="front">Null for a picture.</param>
        public JoinedPage(Front front, string why)
        {
            _front = front;
            Note(480f, 324f, 960f, 240f, why);
            Button(Say.Of("geral.understood"), 480f, 576f, 960f, 96f, () => _front.Resume(), Look.Green);
        }

        public override bool Back()
        {
            _front.Resume();
            return true;
        }
    }

    /// <summary>Everybody in the match, with how loud each one sounds here. 0% is silence, and nobody else notices.</summary>
    public sealed class PeoplePage : Page
    {
        /// <param name="names">Only for a picture.</param>
        public PeoplePage(Front front, string[] names)
        {
            Title(Say.Of("pausa.people"));
            var seats = names != null ? Enumerable.Range(1, names.Length - 1).ToList() : Walker.All.Where(w => w != Walker.Mine && w.Seat >= 0 && w.Seat < Limits.MaxSeats).Select(w => w.Seat).OrderBy(s => s).ToList();
            var row = 0;
            foreach (var seat in seats)
            {
                var slide = new Slide("", 10, Volumes.People[seat] / 10, i => $"{i * 10}%", i => Volumes.People[seat] = i * 10);
                // The mark and the name take the place of the words of an option.
                slide.Q<Words>().RemoveFromHierarchy();
                var who = new Box(Color.clear) { Line = Color.clear };
                who.AddToClassList("who");
                who.With(new Mark(seat, 72f)).Column(new Words(names != null ? names[seat] : Names.Of(seat), Letter.M, true));
                slide.Insert(0, who);
                Add(slide.At(60f, 156f + row++ * 108f, 1500f, 96f));
            }
            if (row == 0) Note(60f, 156f, 1500f, 96f, Say.Of("pausa.nobody"));
            Button(Say.Of("menu.back_one"), 60f, 828f, 660f, 96f, () => front.Back());
            Add(Help.Box(true));
        }
    }
}
