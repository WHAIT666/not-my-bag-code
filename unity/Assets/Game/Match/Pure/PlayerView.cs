#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using NotMyBag.Rules;

namespace NotMyBag.Match
{
    public enum Phase : byte { None, Free, Boarding, Journey, Braked, Final }

    public enum BellNow : byte { Ringing, Served, Complained }

    /// <summary>Loud things that people hear from far away. The first four are what a player can do: Shout goes into the microphone, and Cry is the key for those without one.</summary>
    public enum NoiseKind : byte { Shout, Whistle, Knock, Cry, Item, Alarm, NotSoup }

    /// <summary>Everything that one player's PC is told about the match. What is not here is never sent. -1 means none.</summary>
    public sealed class PlayerView
    {
        /// <summary>Soup and Empty are what a lifted lid shows when there is no item.</summary>
        public const int None = -1, Soup = -2, Empty = -3;

        public struct Bag
        {
            /// <summary>None when nobody plays in this seat.</summary>
            public int Room;
            public int Place;
        }

        public struct Person
        {
            /// <summary>The large item in their hand. A small one goes in the coat, and only they know.</summary>
            public int InHand;
            /// <summary>The bag they are at. It does not say what they do there.</summary>
            public int AtBag;
            /// <summary>They touched something dirty.</summary>
            public bool Stained => Stains != Stain.None;
            /// <summary>Which marks, for each dirty thing leaves its own.</summary>
            public Stain Stains;
            /// <summary>They carry a tray. What is on it is for them to know.</summary>
            public bool HasTray;
            /// <summary>What everybody who looks sees on the tray for a moment: a kind, Soup or Empty. None while the lid is on.</summary>
            public int OnTray;
            /// <summary>They are serving a passenger.</summary>
            public bool IsServing;
            /// <summary>A cloud follows them: whatever they carry smells.</summary>
            public bool Smells;
            /// <summary>The seat they have just handed something to, for a moment.</summary>
            public int GaveTo;
            public GestureKind Gesture;
            /// <summary>Degrees up or down, while they point.</summary>
            public int Pitch;
        }

        /// <summary>A phrase that this player can hear. It stays in the list for a moment.</summary>
        public struct Line
        {
            /// <summary>Goes up with each phrase that this player hears.</summary>
            public int Id;
            public int Who;
            public Phrase Phrase;
            public int About, Room;
        }

        /// <summary>A noise near enough to hear. It stays in the list for a moment, so that nobody misses it.</summary>
        public struct Sound
        {
            /// <summary>Goes up with each noise of the station.</summary>
            public int Id;
            public NoiseKind Kind;
            /// <summary>Tenths of a metre.</summary>
            public int X, Z;
            /// <summary>Who made it, or None for whoever does not see them, and for items.</summary>
            public int Who;
        }

        /// <summary>A stand-in for somebody who is missing. People say where they are by themselves, much more often.</summary>
        public struct Passenger
        {
            /// <summary>Centimetres, and degrees around the vertical.</summary>
            public int Seat, X, Z, Yaw;
        }

        public struct Unrest
        {
            public int Room, Points;
        }

        /// <summary>A passenger who has rung. Those who will ring later are not here.</summary>
        public struct Ring
        {
            public int Room;
            public BellKind Kind;
            public BellNow Now;
            /// <summary>Seconds until the complaint, rounded up.</summary>
            public int Left;
            /// <summary>One bit per seat that left a napkin. 0 for whoever cannot see it.</summary>
            public int ServedBy;
        }

        /// <summary>One trial that has ended.</summary>
        public struct Verdict
        {
            public int Kind;
            /// <summary>None when nobody pays.</summary>
            public int Convicted;
        }

        public struct Truth
        {
            public int Kind, Owner;
        }

        /// <summary>Somebody put an item in a bag, or took it out.</summary>
        public struct Move
        {
            public int Who, Kind, Bag;
            /// <summary>None, or the seat it was handed to. Then there is no bag.</summary>
            public int To;
            public bool Out;
        }

        public struct Vote
        {
            public int Kind, Who, For;
        }

        /// <summary>What was in one bag, or on one person, when the inspector looked. By kind: it says nothing about owners.</summary>
        public struct Find
        {
            /// <summary>The bag, or None for somebody caught with an item on them.</summary>
            public int Bag;
            /// <summary>Who was caught, or None.</summary>
            public int Person;
            /// <summary>None when the bag was empty.</summary>
            public int Kind;
        }

        public Phase Phase;
        /// <summary>Changes with every deal, so that a window knows when to put its player next to their bag.</summary>
        public int Deal;
        /// <summary>The bag that the inspector asked for.</summary>
        public int NoticeBag = None;
        public bool IsSealed, IsDark;
        /// <summary>The last seconds before the tunnel. Everybody is told at once, for their lamps to blink together.</summary>
        public bool IsTunnelNear;
        /// <summary>Empty until the brake. Bags in the order they were opened, and then people.</summary>
        public List<Find> Finds = new List<Find>();

        /// <summary>Whole seconds until the train leaves, the bag is sealed or this part of the trial ends. The clock of a window that heard of it late would promise too many.</summary>
        public int Left;

        /// <summary>From 1. 0 outside a match.</summary>
        public int Station, Stations;
        /// <summary>Drawn by the host for each match, only for the weather and the land outside. The same for everybody, and no part of the rules.</summary>
        public int Night;
        public Stage Stage;
        /// <summary>From 0, with how many there are.</summary>
        public int Trial, Trials;
        /// <summary>The item on trial, and whose bag or hands it was found in.</summary>
        public int TrialKind = None, Accused = None;
        public int MyVote = None;
        public List<Verdict> Verdicts = new List<Verdict>();
        // These three only exist from the replay on, because they name the owners.
        public List<Truth> Truths = new List<Truth>();
        public List<Move> Moves = new List<Move>();
        public List<Vote> Votes = new List<Vote>();
        /// <summary>By seat: what the station before this one gave or cost. Only while boarding the next one, and at the end.</summary>
        public List<int> Coins = new List<int>();
        /// <summary>Their own coins of that station, by CoinsFor. They add up to the ones in Coins. Empty for whoever did not play it.</summary>
        public List<int> MyCoins = new List<int>();
        /// <summary>By seat, for the whole match so far. Told together with Coins, because whoever was away cannot add them up. At the end, NotShown for a chair that has no place in the picture.</summary>
        public List<int> Totals = new List<int>();
        public const int NotShown = short.MinValue;
        /// <summary>The seat of whoever had others convicted for their items most often, and of whoever was convicted without guilt most often. Only at the end.</summary>
        public int BestLiar = None, Victim = None;
        /// <summary>One bit for each seat whose person had left when the match ended. They keep their coins and cannot win. Only at the end.</summary>
        public int Away;

        /// <summary>One bit per doorway.</summary>
        public int ClosedDoors;
        /// <summary>Three bits per bag: how many people out of sight have it open, near enough for the latch to be heard. Never who.</summary>
        public int HeardAt;
        /// <summary>Two bits per bag, that go round with each latch near enough to hear at the moment it opens, and then two per bag for each time one closes. Counted for each player apart, and never who.</summary>
        public int Latches;
        /// <summary>By the seat of the owner. Empty until the bags are dealt.</summary>
        public List<Bag> Bags = new List<Bag>();
        /// <summary>The rule of this station. Everybody is told while they board.</summary>
        public Special Special;
        public List<Passenger> Passengers = new List<Passenger>();
        /// <summary>By seat. Says none about people behind closed doors.</summary>
        public List<Person> People = new List<Person>();

        /// <summary>The item that this player must hide.</summary>
        public int MyItem = None;
        public int Carried = None;
        public int MyBagInUse = None;
        /// <summary>False during the two seconds that it takes to open.</summary>
        public bool IsBagOpen;
        /// <summary>What the open bag holds, by kind, so that the order says nothing.</summary>
        public List<int> Contents = new List<int>();

        /// <summary>In the order they rang.</summary>
        public List<Ring> Rings = new List<Ring>();
        public Tray MyTray;
        /// <summary>The bell that this player is serving: its place in Rings.</summary>
        public int MyRing = None;
        /// <summary>Two people are needed, and the other is not here yet.</summary>
        public bool IsWaiting;
        /// <summary>A passenger found the item instead of soup, and it is in the hand for all to see.</summary>
        public bool IsShown;
        public int MyTips;
        /// <summary>Trays at the counter, or None for whoever cannot see it.</summary>
        public int TraysLeft = None;

        /// <summary>One bit per bag, by seat: something alive moves inside. A closed bag holds the smell in.</summary>
        public int Shaking;
        public List<Sound> Sounds = new List<Sound>();
        public List<Line> Lines = new List<Line>();
        /// <summary>Noise that will draw the inspector, in the rooms whose lamp this player sees. Only those above zero.</summary>
        public List<Unrest> Lamps = new List<Unrest>();
        /// <summary>How many of their points of noise this player has spent.</summary>
        public int MyNoise;
        /// <summary>Who wants to hand something to this player, and to whom this player wants to.</summary>
        public int OfferFrom = None, MyOffer = None;

        public byte[] ToBytes()
        {
            using var stream = new MemoryStream();
            using var writer = new BinaryWriter(stream);
            writer.Write((byte)Phase);
            writer.Write((byte)Deal);
            writer.Write((sbyte)NoticeBag);
            writer.Write(IsSealed);
            writer.Write(IsDark);
            writer.Write(IsTunnelNear);
            writer.Write((byte)Finds.Count);
            foreach (var find in Finds)
            {
                writer.Write((sbyte)find.Bag);
                writer.Write((sbyte)find.Person);
                writer.Write((sbyte)find.Kind);
            }
            writer.Write(ClosedDoors);
            writer.Write(HeardAt);
            writer.Write(Latches);
            writer.Write((byte)Bags.Count);
            foreach (var bag in Bags)
            {
                writer.Write((sbyte)bag.Room);
                writer.Write((byte)bag.Place);
            }
            writer.Write((byte)People.Count);
            foreach (var person in People)
            {
                writer.Write((sbyte)person.InHand);
                writer.Write((sbyte)person.AtBag);
                writer.Write((byte)person.Stains);
                writer.Write(person.HasTray);
                writer.Write((sbyte)person.OnTray);
                writer.Write(person.IsServing);
                writer.Write(person.Smells);
                writer.Write((sbyte)person.GaveTo);
                writer.Write((byte)person.Gesture);
                writer.Write((sbyte)person.Pitch);
            }
            writer.Write((sbyte)MyItem);
            writer.Write((sbyte)Carried);
            writer.Write((sbyte)MyBagInUse);
            writer.Write(IsBagOpen);
            writer.Write((byte)Contents.Count);
            foreach (var kind in Contents) writer.Write((byte)kind);

            foreach (var small in new[] { Station, Stations, (int)Stage, Trial, Trials, TrialKind, Accused, MyVote }) writer.Write((sbyte)small);
            Write(writer, Verdicts, v => new[] { v.Kind, v.Convicted });
            Write(writer, Truths, t => new[] { t.Kind, t.Owner });
            Write(writer, Moves, m => new[] { m.Who, m.Kind, m.Bag, m.Out ? 1 : 0, m.To });
            Write(writer, Votes, v => new[] { v.Kind, v.Who, v.For });
            Write(writer, Coins, c => new[] { c });
            Write(writer, Totals, c => new[] { c });
            Write(writer, MyCoins, c => new[] { c });
            Write(writer, Rings, r => new[] { r.Room, (int)r.Kind, (int)r.Now, r.Left, r.ServedBy });
            foreach (var small in new[] { (int)MyTray, MyRing, IsWaiting ? 1 : 0, IsShown ? 1 : 0, MyTips, TraysLeft, Shaking, MyNoise, OfferFrom, MyOffer, (int)Special }) writer.Write((sbyte)small);
            Write(writer, Sounds, s => new[] { s.Id, (int)s.Kind, s.X, s.Z, s.Who });
            Write(writer, Lines, l => new[] { l.Id, l.Who, (int)l.Phrase, l.About, l.Room });
            Write(writer, Passengers, p => new[] { p.Seat, p.X, p.Z, p.Yaw });
            Write(writer, Lamps, l => new[] { l.Room, l.Points });
            writer.Write((sbyte)BestLiar);
            writer.Write((sbyte)Victim);
            writer.Write((byte)Away);
            writer.Write((short)Night);
            writer.Write((byte)Math.Min(Left, byte.MaxValue));
            return stream.ToArray();
        }

        public static PlayerView FromBytes(byte[] bytes)
        {
            using var reader = new BinaryReader(new MemoryStream(bytes));
            var view = new PlayerView
            {
                Phase = (Phase)reader.ReadByte(), Deal = reader.ReadByte(), NoticeBag = reader.ReadSByte(), IsSealed = reader.ReadBoolean(), IsDark = reader.ReadBoolean(), IsTunnelNear = reader.ReadBoolean()
            };
            for (var n = reader.ReadByte(); n > 0; n--) view.Finds.Add(new Find { Bag = reader.ReadSByte(), Person = reader.ReadSByte(), Kind = reader.ReadSByte() });
            (view.ClosedDoors, view.HeardAt, view.Latches) = (reader.ReadInt32(), reader.ReadInt32(), reader.ReadInt32());
            for (var n = reader.ReadByte(); n > 0; n--) view.Bags.Add(new Bag { Room = reader.ReadSByte(), Place = reader.ReadByte() });
            for (var n = reader.ReadByte(); n > 0; n--) view.People.Add(new Person { InHand = reader.ReadSByte(), AtBag = reader.ReadSByte(), Stains = (Stain)reader.ReadByte(), HasTray = reader.ReadBoolean(), OnTray = reader.ReadSByte(), IsServing = reader.ReadBoolean(), Smells = reader.ReadBoolean(), GaveTo = reader.ReadSByte(), Gesture = (GestureKind)reader.ReadByte(), Pitch = reader.ReadSByte() });
            view.MyItem = reader.ReadSByte();
            view.Carried = reader.ReadSByte();
            view.MyBagInUse = reader.ReadSByte();
            view.IsBagOpen = reader.ReadBoolean();
            for (var n = reader.ReadByte(); n > 0; n--) view.Contents.Add(reader.ReadByte());

            int Small() => reader.ReadSByte();
            (view.Station, view.Stations, view.Stage, view.Trial, view.Trials, view.TrialKind, view.Accused, view.MyVote) =
                (Small(), Small(), (Stage)Small(), Small(), Small(), Small(), Small(), Small());
            for (var n = reader.ReadByte(); n > 0; n--) view.Verdicts.Add(new Verdict { Kind = reader.ReadInt16(), Convicted = reader.ReadInt16() });
            for (var n = reader.ReadByte(); n > 0; n--) view.Truths.Add(new Truth { Kind = reader.ReadInt16(), Owner = reader.ReadInt16() });
            for (var n = reader.ReadByte(); n > 0; n--)
                view.Moves.Add(new Move { Who = reader.ReadInt16(), Kind = reader.ReadInt16(), Bag = reader.ReadInt16(), Out = reader.ReadInt16() != 0, To = reader.ReadInt16() });
            for (var n = reader.ReadByte(); n > 0; n--) view.Votes.Add(new Vote { Kind = reader.ReadInt16(), Who = reader.ReadInt16(), For = reader.ReadInt16() });
            for (var n = reader.ReadByte(); n > 0; n--) view.Coins.Add(reader.ReadInt16());
            for (var n = reader.ReadByte(); n > 0; n--) view.Totals.Add(reader.ReadInt16());
            for (var n = reader.ReadByte(); n > 0; n--) view.MyCoins.Add(reader.ReadInt16());
            for (var n = reader.ReadByte(); n > 0; n--)
                view.Rings.Add(new Ring { Room = reader.ReadInt16(), Kind = (BellKind)reader.ReadInt16(), Now = (BellNow)reader.ReadInt16(), Left = reader.ReadInt16(), ServedBy = reader.ReadInt16() });
            (view.MyTray, view.MyRing, view.IsWaiting, view.IsShown, view.MyTips, view.TraysLeft) = ((Tray)Small(), Small(), Small() != 0, Small() != 0, Small(), Small());
            (view.Shaking, view.MyNoise, view.OfferFrom, view.MyOffer, view.Special) = (Small(), Small(), Small(), Small(), (Special)Small());
            for (var n = reader.ReadByte(); n > 0; n--)
                view.Sounds.Add(new Sound { Id = reader.ReadInt16(), Kind = (NoiseKind)reader.ReadInt16(), X = reader.ReadInt16(), Z = reader.ReadInt16(), Who = reader.ReadInt16() });
            for (var n = reader.ReadByte(); n > 0; n--)
                view.Lines.Add(new Line { Id = reader.ReadInt16(), Who = reader.ReadInt16(), Phrase = (Phrase)reader.ReadInt16(), About = reader.ReadInt16(), Room = reader.ReadInt16() });
            for (var n = reader.ReadByte(); n > 0; n--) view.Passengers.Add(new Passenger { Seat = reader.ReadInt16(), X = reader.ReadInt16(), Z = reader.ReadInt16(), Yaw = reader.ReadInt16() });
            for (var n = reader.ReadByte(); n > 0; n--) view.Lamps.Add(new Unrest { Room = reader.ReadInt16(), Points = reader.ReadInt16() });
            (view.BestLiar, view.Victim, view.Away, view.Night, view.Left) = (Small(), Small(), reader.ReadByte(), reader.ReadInt16(), reader.ReadByte());
            return view;
        }

        private static void Write<T>(BinaryWriter writer, List<T> list, System.Func<T, int[]> numbers)
        {
            writer.Write((byte)list.Count);
            foreach (var one in list)
                foreach (var number in numbers(one)) writer.Write((short)number);
        }
    }
}
