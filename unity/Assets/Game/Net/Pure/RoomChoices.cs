#nullable enable
using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using NotMyBag.Rules;

namespace NotMyBag.Net
{
    /// <summary>
    /// What everybody in a room sees: who each person is, and how the match will be. The host keeps it and sends it whole after each change.
    /// Colours are always six different ones, also for the seats of passengers.
    /// </summary>
    public sealed class RoomChoices
    {
        public const int Seats = 6, Characters = 4, LongestName = 32;

        public struct Person
        {
            public bool IsHere, IsReady;
            /// <summary>From Steam, through PersonName, or empty. Never the same for two people who are here.</summary>
            public string Name;
            public int Character;
            /// <summary>Which of the six colours and shapes.</summary>
            public int Colour;
        }

        public Person[] People { get; } = Enumerable.Range(0, Seats).Select(i => new Person { Name = "", Character = i % Characters, Colour = i }).ToArray();

        /// <summary>Bells and trays.</summary>
        public bool HasService { get; set; } = true;

        /// <summary>The numbers that the screens count with. The rest are the usual ones, whatever the host has.</summary>
        public RulesConfig Rules { get; private set; } = new RulesConfig();

        public RoomChoices() { }

        /// <param name="rules">Of the host.</param>
        public RoomChoices(RulesConfig rules) => Rules = Read(Numbers(rules));

        /// <summary>One person changes what is theirs.</summary>
        /// <returns>False when somebody who is here has that colour. The rest is taken anyway.</returns>
        public bool Take(int seat, string name, int character, int colour, bool ready)
        {
            if (seat < 0 || seat >= Seats) return false;
            var me = People[seat];
            (me.IsHere, me.IsReady) = (true, ready);
            me.Name = PersonName.Apart(PersonName.Clean(name), People.Where((p, s) => s != seat && p.IsHere).Select(p => p.Name).ToArray());
            if (character >= 0 && character < Characters) me.Character = character;
            var other = Enumerable.Range(0, Seats).FirstOrDefault(s => People[s].Colour == colour);
            var free = colour >= 0 && colour < Seats && (other == seat || !People[other].IsHere);
            if (free) (me.Colour, People[other].Colour) = (colour, me.Colour);
            People[seat] = me;
            return free;
        }

        /// <summary>Somebody left. The colour stays with the seat, because their bag stays in the round.</summary>
        public void Leave(int seat)
        {
            if (seat >= 0 && seat < Seats) (People[seat].IsHere, People[seat].IsReady) = (false, false);
        }

        /// <summary>How many people, besides the one in this seat, are still choosing.</summary>
        public int NotReady(int besides) => People.Where((p, seat) => p.IsHere && !p.IsReady && seat != besides).Count();

        public byte[] ToBytes()
        {
            using var stream = new MemoryStream();
            using var writer = new BinaryWriter(stream);
            foreach (var person in People)
            {
                writer.Write(person.IsHere);
                writer.Write(person.IsReady);
                writer.Write(person.Name);
                writer.Write((byte)person.Character);
                writer.Write((byte)person.Colour);
            }
            writer.Write(HasService);
            foreach (var number in Numbers(Rules)) writer.Write(number);
            return stream.ToArray();
        }

        public static RoomChoices FromBytes(byte[] bytes)
        {
            using var reader = new BinaryReader(new MemoryStream(bytes));
            var choices = new RoomChoices();
            for (var i = 0; i < Seats; i++)
                choices.People[i] = new Person { IsHere = reader.ReadBoolean(), IsReady = reader.ReadBoolean(), Name = reader.ReadString(), Character = reader.ReadByte(), Colour = reader.ReadByte() };
            choices.HasService = reader.ReadBoolean();
            choices.Rules = Read(Enumerable.Range(0, Numbers(choices.Rules).Length).Select(_ => reader.ReadInt32()).ToArray());
            return choices;
        }

        // In the same order in both.
        private static int[] Numbers(RulesConfig r) => new[]
        {
            r.Stations, r.BoardingMs, r.NoticeToSealMs, r.OpenMs, r.BellPatienceMs, r.SoupMs, r.WindowMs, r.TogetherMs, r.OfferMs, r.InspectionMs, r.DiscussionMs, r.VotingMs, r.ReplayMs,
            r.NoisePointsPerPlayer, r.BagCapacity, r.FewestPlayers, r.OwnerVoteIgnoredFrom, r.GuessMs
        };

        private static RulesConfig Read(int[] n) => new RulesConfig
        {
            Stations = n[0], BoardingMs = n[1], NoticeToSealMs = n[2], OpenMs = n[3], BellPatienceMs = n[4], SoupMs = n[5], WindowMs = n[6], TogetherMs = n[7], OfferMs = n[8], InspectionMs = n[9],
            DiscussionMs = n[10], VotingMs = n[11], ReplayMs = n[12], NoisePointsPerPlayer = n[13], BagCapacity = n[14], FewestPlayers = n[15], OwnerVoteIgnoredFrom = n[16], GuessMs = n[17]
        };
    }

    /// <summary>
    /// Makes a name from Steam safe to read in the middle of a phrase. Some people are called by signs that nobody sees, that turn the rest of the
    /// line around or that cover the lines above, and two may have the same name.
    /// </summary>
    public static class PersonName
    {
        // They are letters or marks for Unicode, and draw nothing.
        private const string Blank = "\u115f\u1160\u3164\uffa0\u2800\u034f\u17b4\u17b5";
        private const char Joiner = '\u200d', NonJoiner = '\u200c';
        private const int MostMarks = 3;

        /// <returns>Empty when there is nothing to see.</returns>
        public static string Clean(string name)
        {
            var text = new StringBuilder();
            var marks = 0;
            for (var i = 0; i < name.Length; i++)
            {
                var size = char.IsSurrogatePair(name, i) ? 2 : 1;
                var kind = CharUnicodeInfo.GetUnicodeCategory(name, i);
                var follows = text.Length > 0 && text[text.Length - 1] != ' ';
                var isMark = kind == UnicodeCategory.NonSpacingMark || kind == UnicodeCategory.EnclosingMark;
                marks = isMark ? marks + 1 : 0;
                if (char.IsWhiteSpace(name[i]) || Blank.IndexOf(name[i]) >= 0)
                {
                    if (follows && text.Length < RoomChoices.LongestName) text.Append(' ');
                }
                // Joiners hold emoji and Persian words together. The other signs of this kind turn the line around, or are nothing.
                else if (kind == UnicodeCategory.Format ? follows && (name[i] == Joiner || name[i] == NonJoiner)
                    : isMark ? follows && marks <= MostMarks
                    : kind != UnicodeCategory.Control && kind != UnicodeCategory.Surrogate && kind != UnicodeCategory.PrivateUse)
                {
                    if (text.Length + size > RoomChoices.LongestName) break;
                    text.Append(name, i, size);
                }
                i += size - 1;
            }
            return text.ToString().TrimEnd(' ', Joiner, NonJoiner);
        }

        /// <summary>The beginning, without half of a sign: half an emoji cannot be sent nor drawn.</summary>
        public static string Cut(string name, int most) => name.Length <= most ? name : name.Substring(0, most > 0 && char.IsHighSurrogate(name[most - 1]) ? most - 1 : most);

        /// <summary>The name, or with a number after it when somebody else has it already.</summary>
        public static string Apart(string name, string[] others)
        {
            var tried = name;
            for (var i = 2; name != "" && others.Any(o => string.Equals(o, tried, StringComparison.OrdinalIgnoreCase)); i++) tried = $"{Cut(name, RoomChoices.LongestName - 4).TrimEnd()} ({i})";
            return tried;
        }
    }
}
