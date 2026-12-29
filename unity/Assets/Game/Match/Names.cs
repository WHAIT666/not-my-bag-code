using System.Linq;
using NotMyBag.Client;
using NotMyBag.Net;
using NotMyBag.Text;

namespace NotMyBag.Match
{
    /// <summary>How to call people and their bags. Without an article: nobody knows if it is a man's name or a woman's.</summary>
    public static class Names
    {
        private static int Me => Walker.Mine == null ? PlayerView.None : Walker.Mine.Seat;

        /// <summary>The name from Steam, also of somebody who has left, whose bag stays in the round. Or the name that the game gives to one of its own players.</summary>
        public static string Of(int seat)
        {
            var view = PlayerLink.View;
            var name = seat >= 0 && seat < RoomChoices.Seats ? RoomLink.Now.People[seat].Name : "";
            // Without a clock nobody is told who the game plays, and only their bags are there.
            var isStandIn = view.Passengers.Any(p => p.Seat == seat) || (view.Phase == Phase.Free && seat >= 0 && seat < Limits.MaxSeats && Walker.All.All(w => w.Seat != seat));
            if (isStandIn) return StandIns.NameOf(seat, view.Passengers.Select(p => p.Seat), RoomLink.Now.People.Where(p => p.IsHere).Select(p => p.Name));
            return name.Length > 0 ? name : Say.Of("geral.player", ("number", seat + 1));
        }

        public static string Who(int seat) => seat == Me ? Say.Of("geral.you") : Of(seat);
        /// <summary>After a preposition.</summary>
        public static string ToWhom(int seat) => seat == Me ? Say.Of("geral.you_object") : Of(seat);
        public static string Bag(int bag) => bag == Me ? Say.Of("geral.bag_mine") : Say.Of("geral.bag_of", ("person", Of(bag)));
    }
}
