using NotMyBag.Client;
using NotMyBag.Host;
using NotMyBag.Match;

namespace NotMyBag.Rules.Tests;

/// <summary>
/// Outside the round people have the number of their chair, and inside it their place among those who play. In every other test the two are
/// the same number, so nobody would see one used for the other. Here the same people play the same match in the first chairs and in chairs with
/// gaps, and each has to be told the same.
/// </summary>
public class SeatsTests
{
    private sealed class Row
    {
        public readonly Table Table;
        public readonly int[] Seats;
        public readonly (float X, float Z)[] Where;

        public Row(int[] seats, int seed)
        {
            Seats = seats;
            Where = seats.Select(_ => (5f, 1f)).ToArray();
            Table = new Table(new RulesConfig { Stations = 2, SpecialsFromStation = 2, ItemKinds = 7, FastestMmPerSecond = 0 }, new Random(seed).NextDouble);
            foreach (var seat in seats) Table.Sit(seat, 5f, 1f, "chair of " + Array.IndexOf(seats, seat));
            Table.StartMatch(0);
        }

        public int Seat(int player) => player >= 0 && player < Seats.Length ? Seats[player] : player;

        public void Go(int player, float x, float z, int now)
        {
            Where[player] = (x, z);
            Table.MoveTo(Seats[player], x, z, now);
        }

        public bool Do(int player, Ask ask, int index, int now) => Table.Do(Seats[player], ask, index, Where[player].X, Where[player].Z, now);

        /// <summary>What this person is told, with everybody numbered as in the first chairs.</summary>
        public PlayerView Told(int player)
        {
            var view = Table.View(Seats[player]);
            int Of(int seat) => seat < 0 ? seat : Array.IndexOf(Seats, seat) is var p && p >= 0 ? p : 99;
            int Bits(int bits, int each, int from = 0) => Enumerable.Range(0, Seats.Length).Sum(p => (bits >> (from + Seats[p]) * each & (1 << each) - 1) << (from + p) * each);
            void Numbered<T>(List<T> list, Func<T, T> change) { for (var i = 0; i < list.Count; i++) list[i] = change(list[i]); }
            void Chairs<T>(List<T> list)
            {
                if (list.Count == 0) return;
                Assert.Equal(Seats[^1] + 1, list.Count);
                var kept = Seats.Select(s => list[s]).ToList();
                list.Clear();
                list.AddRange(kept);
            }
            foreach (var empty in Enumerable.Range(0, Seats[^1]).Except(Seats).Where(s => view.Bags.Count > 0))
                Assert.Equal((PlayerView.None, PlayerView.None, PlayerView.None, false, Stain.None), (view.Bags[empty].Room, view.People[empty].InHand, view.People[empty].AtBag, view.People[empty].HasTray, view.People[empty].Stains));
            Chairs(view.Bags);
            Chairs(view.People);
            Chairs(view.Coins);
            Chairs(view.Totals);
            Numbered(view.People, p => { (p.AtBag, p.GaveTo) = (Of(p.AtBag), Of(p.GaveTo)); return p; });
            Numbered(view.Finds, f => { (f.Bag, f.Person) = (Of(f.Bag), Of(f.Person)); return f; });
            Numbered(view.Verdicts, v => { v.Convicted = Of(v.Convicted); return v; });
            Numbered(view.Truths, t => { t.Owner = Of(t.Owner); return t; });
            Numbered(view.Moves, m => { (m.Who, m.Bag, m.To) = (Of(m.Who), Of(m.Bag), Of(m.To)); return m; });
            Numbered(view.Votes, v => { (v.Who, v.For) = (Of(v.Who), Of(v.For)); return v; });
            Numbered(view.Sounds, s => { s.Who = Of(s.Who); return s; });
            Numbered(view.Lines, l => { (l.Who, l.About) = (Of(l.Who), Of(l.About)); return l; });
            Numbered(view.Rings, r => { r.ServedBy = Bits(r.ServedBy, 1); return r; });
            (view.BestLiar, view.Victim, view.Away) = (Of(view.BestLiar), Of(view.Victim), Bits(view.Away, 1));
            (view.NoticeBag, view.Accused, view.MyVote, view.MyBagInUse, view.OfferFrom, view.MyOffer) = (Of(view.NoticeBag), Of(view.Accused), Of(view.MyVote), Of(view.MyBagInUse), Of(view.OfferFrom), Of(view.MyOffer));
            (view.Shaking, view.HeardAt, view.Latches) = (Bits(view.Shaking, 1), Bits(view.HeardAt, 3), Bits(view.Latches, 2) | Bits(view.Latches, 2, Table.MaxSeats));
            return view;
        }
    }

    [Theory]
    [InlineData(1, 0, 2, 5)]
    [InlineData(2, 1, 2, 4, 5)]
    [InlineData(8, 1, 2, 4, 5)]
    public void The_chair_that_somebody_takes_changes_nothing(int seed, params int[] chairs)
    {
        var rows = new[] { new Row(Enumerable.Range(0, chairs.Length).ToArray(), seed), new Row(chairs, seed) };
        var (first, people, random, now) = (rows[0], chairs.Length, new Random(seed), 0);
        var done = new HashSet<Ask>();
        var heard = new HashSet<NoiseKind>();
        var taker = -1;
        for (var turn = 0; first.Table.View(0).Phase != Phase.Final; turn++)
        {
            Assert.True(turn < 60000, "the match never ended");
            var (who, other, small) = (random.Next(people), random.Next(people), random.Next(12));
            var view = first.Told(who);
            var ask = (Ask)random.Next(17);
            // Whoever is offered something takes it at once.
            if (taker >= 0) (who, ask, other, view) = (taker, Ask.Accept, first.Told(taker).OfferFrom, first.Told(taker));
            // What makes sense now comes more often, or almost nothing would be accepted.
            if (view.IsBagOpen && random.Next(3) == 0) ask = view.Carried >= 0 ? Ask.Put : Ask.Take;
            if (view.MyTray == Tray.Item) ask = random.Next(2) == 0 ? Ask.Serve : Ask.Give;
            if (view.Phase == Phase.Braked) ask = random.Next(4) == 0 ? ask : Ask.Vote;
            var (x, z) = ask == Ask.Accept && other >= 0 ? first.Where[other] : first.Where[who];
            if (random.Next(3) != 0)
            {
                if (ask == Ask.OpenBag) { (x, z) = TrainPlan.BagPlace(view.Bags[other].Room, view.Bags[other].Place); z -= 0.7f; }
                if (ask is Ask.TakeTray or Ask.ReturnTray) (x, z) = (TrainPlan.Counter.X, TrainPlan.Counter.Z + 0.3f);
                if (ask is Ask.Give or Ask.Lift) (x, z) = first.Where[other];
                if (ask == Ask.Door) (x, z) = (TrainPlan.Doorways[small].X, TrainPlan.Doorways[small].Z);
                if (ask == Ask.Serve && view.Rings.FindLastIndex(r => r.Now == BellNow.Ringing) is var at && at >= 0) (x, z) = TrainPlan.ServicePlace(view.Rings[at].Room, view.Rings[at].Kind);
            }
            var answers = rows.Select(row =>
            {
                row.Go(who, x, z, now);
                return row.Do(who, ask, ask switch
                {
                    Ask.Door => small, Ask.Take => view.Contents.Count > 0 ? view.Contents[small % view.Contents.Count] : small, Ask.Noise => small % 4, Ask.Gesture => 1 + small % 3,
                    Ask.Say => Saying.Pack(Phrase.ItWas, row.Seat(other)), _ => row.Seat(other)
                }, now);
            }).ToList();
            Assert.Equal(answers[0], answers[1]);
            if (answers[0]) done.Add(ask);
            taker = answers[0] && ask == Ask.Give ? other : -1;
            // Somebody leaves in the middle, and later comes back.
            if (turn % 700 is 350 or 600) foreach (var row in rows) if (turn % 700 == 350) row.Table.Leave(row.Seats[^1], now); else row.Table.Sit(row.Seats[^1], 5f, 1f, "chair of " + (people - 1));
            now += random.Next(4) == 0 ? 2000 : 100;
            foreach (var row in rows) row.Table.Tick(now);
            for (var p = 0; p < people; p++)
            {
                var (a, b) = (first.Told(p), rows[1].Told(p));
                heard.UnionWith(a.Sounds.Select(n => n.Kind));
                Assert.True(a.ToBytes().SequenceEqual(b.ToBytes()), $"turn {turn}, after {ask}: {World.Difference(a, b)}");
            }
            if (turn % 20 != 0) continue;
            foreach (var (a, b) in Enumerable.Range(0, people * people).Select(i => (i / people, i % people))) Assert.Equal(rows[0].Table.Hears(rows[0].Seats[a], rows[0].Seats[b]), rows[1].Table.Hears(rows[1].Seats[a], rows[1].Seats[b]));
        }
        Assert.True(done.IsSupersetOf(new[] { Ask.OpenBag, Ask.Take, Ask.Give, Ask.Accept, Ask.TakeTray, Ask.Vote }), "only these were ever accepted: " + string.Join(", ", done));
        Assert.True(heard.Overlaps(new[] { NoiseKind.Item, NoiseKind.Alarm }), "nothing ever rang by itself");
    }
}
