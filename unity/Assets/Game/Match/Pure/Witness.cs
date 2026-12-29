#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;

namespace NotMyBag.Match
{
    /// <summary>One ready-made phrase, with whom and where.</summary>
    public readonly struct Said
    {
        public Said(Phrase phrase, int about = PlayerView.None, int room = PlayerView.None) => (Phrase, About, Room) = (phrase, about, room);
        public Phrase Phrase { get; }
        public int About { get; }
        public int Room { get; }
        public int Packed => Saying.Pack(Phrase, About, Room);
        public Said With(int about) => Saying.NeedsPerson(Phrase) ? new Said(Phrase, about, Room) : this;
    }

    /// <summary>
    /// Remembers what one player saw during a journey, for the three phrases that they get at the trial. Hearing a latch behind a wall is
    /// not seeing: only who was in front of the camera counts, so no phrase can say more than they know. They may still change the name, and lie.
    /// </summary>
    public sealed class Witness
    {
        private readonly List<(int Who, int Bag, int Room)> _atBags = new List<(int, int, int)>();
        private int _deal = -1, _served = PlayerView.None;

        /// <param name="isInPicture">Whether this player has that seat in front of the camera, with nothing in between.</param>
        public void See(PlayerView view, int me, Func<int, bool> isInPicture)
        {
            if (_deal != view.Deal)
            {
                (_deal, _served) = (view.Deal, PlayerView.None);
                _atBags.Clear();
            }
            if (view.Phase != Phase.Journey) return;
            if (view.MyRing >= 0 && view.MyRing < view.Rings.Count && !view.IsWaiting) _served = view.Rings[view.MyRing].Room;
            for (var who = 0; who < view.People.Count; who++)
            {
                var bag = view.People[who].AtBag;
                if (who == me || bag < 0 || bag >= view.Bags.Count || view.IsDark || !isInPicture(who)) continue;
                // The last time counts, so it goes to the end.
                _atBags.Remove((who, bag, view.Bags[bag].Room));
                _atBags.Add((who, bag, view.Bags[bag].Room));
            }
        }

        /// <summary>Always three, and never about oneself.</summary>
        public List<Said> Three(PlayerView view, int me)
        {
            var said = new List<Said>();
            // Somebody at the bag where the item was found says more than anybody else.
            var there = _atBags.Where(a => a.Bag == view.Accused && a.Who != view.Accused).Concat(Enumerable.Reverse(_atBags)).ToList();
            if (there.Count > 0) said.Add(new Said(Phrase.SawInRoom, there[0].Who, there[0].Room));
            for (var who = 0; who < view.People.Count && said.All(s => s.Phrase != Phrase.HasDirtyHands); who++)
                if (who != me && view.People[who].Stained) said.Add(new Said(Phrase.HasDirtyHands, who));
            if (_served >= 0) said.Add(new Said(Phrase.WasServing, PlayerView.None, _served));

            var other = view.Accused >= 0 && view.Accused != me ? view.Accused : Enumerable.Range(0, view.Bags.Count).Where(s => s != me && view.Bags[s].Room >= 0).DefaultIfEmpty(PlayerView.None).First();
            foreach (var plain in new[] { new Said(Phrase.NotMine), new Said(Phrase.TrustMe), new Said(Phrase.LookAtHands, other) })
                if (said.Count < 3 && (plain.About >= 0 || !Saying.NeedsPerson(plain.Phrase))) said.Add(plain);
            return said;
        }
    }
}
