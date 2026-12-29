using System;
using NotMyBag.Client;
using NotMyBag.Match;
using NotMyBag.Text;

namespace NotMyBag.UI
{
    /// <summary>The ready-made phrases in the language of whoever reads them.</summary>
    public static class Phrases
    {
        /// <param name="about">None writes dots in the place of the name.</param>
        public static string Of(Phrase phrase, int about, int room, Func<int, string> nameOf)
        {
            var person = about < 0 ? "…" : Page.Short(nameOf(about));
            var place = room < 0 ? "…" : Say.Of(TrainPlan.Rooms[room].At);
            switch (phrase)
            {
                case Phrase.NotMine: return Say.Of("roda.not_mine");
                case Phrase.ItWas: return Say.Of("roda.it_was", ("person", person));
                case Phrase.SawTouching: return Say.Of("roda.saw_touching", ("person", person));
                case Phrase.LookAtHands: return Say.Of("roda.look_hands", ("person", person));
                case Phrase.ComeHere: return Say.Of("roda.come_here");
                case Phrase.TakeThis: return Say.Of("roda.take_this");
                case Phrase.TrustMe: return Say.Of("roda.trust_me");
                case Phrase.Careful: return Say.Of("roda.careful");
                case Phrase.SawInRoom: return Say.Of("roda.saw_in_room", ("person", person), ("place", place));
                case Phrase.HasDirtyHands: return Say.Of("roda.dirty_hands", ("person", person));
                default: return Say.Of("roda.was_serving", ("place", place));
            }
        }

        /// <summary>Who said it, and what.</summary>
        public static string Caption(PlayerView.Line line, int me, Func<int, string> nameOf) =>
            Say.Of("roda.caption", ("person", line.Who == me ? Say.Of("geral.you") : Page.Short(nameOf(line.Who))), ("phrase", Of(line.Phrase, line.About, line.Room, nameOf)));
    }
}
