#nullable enable
namespace NotMyBag.Match
{
    /// <summary>What a player can ask the host. New ones go at the end: the number travels.</summary>
    public enum Ask : byte { Door, OpenBag, CloseBag, Take, Put, Vote, TakeTray, ReturnTray, Cover, Uncover, Lift, Serve, Give, Accept, Noise, Gesture, Say }

    public enum Stage : byte { None, Opening, Discussion, Voting, Replay, Over, Guessing }

    public enum GestureKind : byte { None, Point, ShowHands, Shrug }

    /// <summary>Ready-made words for people without a microphone. The last three are for the trial.</summary>
    public enum Phrase : byte { NotMine, ItWas, SawTouching, LookAtHands, ComeHere, TakeThis, TrustMe, Careful, SawInRoom, HasDirtyHands, WasServing }

    /// <summary>The index of Ask.Say: what is said, about whom and about which room. Both can be PlayerView.None.</summary>
    public static class Saying
    {
        public static int Pack(Phrase phrase, int about = PlayerView.None, int room = PlayerView.None) => (int)phrase | about + 1 << 8 | room + 1 << 16;

        public static (Phrase Phrase, int About, int Room) Unpack(int index) => ((Phrase)(index & 255), (index >> 8 & 255) - 1, (index >> 16 & 255) - 1);

        public static bool NeedsPerson(Phrase phrase) => phrase == Phrase.ItWas || phrase == Phrase.SawTouching || phrase == Phrase.LookAtHands || phrase == Phrase.SawInRoom || phrase == Phrase.HasDirtyHands;

        public static bool NeedsRoom(Phrase phrase) => phrase == Phrase.SawInRoom || phrase == Phrase.WasServing;
    }

    public static class Limits
    {
        public const int MaxSeats = 6;
        /// <summary>One more person may sit here and only look. They have no bag, no body and no voice.</summary>
        public const int WatcherSeat = MaxSeats;
        public const float DoorReach = 1.8f;
        /// <summary>Ask.Door carries above this bit what the player wants: 1 for open, 2 for closed, 0 for the other way round.</summary>
        public const int DoorWantedBit = 8;
    }

    /// <summary>What the screens may ask of the host of the match when it is on this PC. The table itself is out of their reach, because it knows every secret.</summary>
    public interface IHost
    {
        bool IsHosting { get; }
        void StartMatch();
        /// <summary>Ends the match for everybody, who then wait for another one.</summary>
        void BackToRoom();
        /// <summary>Goes on to the next stage of the trials. Does nothing with enough people to play.</summary>
        void Skip();
    }
}
