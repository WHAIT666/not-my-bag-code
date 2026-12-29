namespace NotMyBag.Rules
{
    /// <summary>Every tunable number of the game. Defaults match docs/MECANICAS.md; content/rules.json repeats them, and a test fails when they differ.</summary>
    public sealed class RulesConfig
    {
        public int OpenMs { get; set; } = 2000;
        public int NoticeToSealMs { get; set; } = 15000;
        public int TunnelMs { get; set; } = 8000;
        /// <summary>The lamps blink this long before the tunnel.</summary>
        public int TunnelNoticeMs { get; set; } = 2000;
        public int NoiseCooldownMs { get; set; } = 5000;
        public int NoisePointsPerPlayer { get; set; } = 4;
        public int BagCapacity { get; set; } = 3;
        public int MaxTrials { get; set; } = 3;
        public int MinValidVotes { get; set; } = 2;
        public int BagsOpened { get; set; } = 2;
        public int BagsOpenedFull { get; set; } = 3;
        public int FullTablePlayers { get; set; } = 6;
        public int OwnerVoteIgnoredFrom { get; set; } = 4;
        public int HiddenSmall { get; set; } = 2;
        public int HiddenLarge { get; set; } = 4;
        /// <summary>For an item of any size that nobody found because it never left home. Below 0 it is worth the same as anywhere else.</summary>
        public int HiddenOwnBag { get; set; } = 1;
        public int FineSmall { get; set; } = 2;
        public int FineLarge { get; set; } = 3;
        public int Framed { get; set; } = 1;
        public int InnocentFine { get; set; } = 1;
        public int CorrectVote { get; set; } = 1;
        public int WrongConvictionVote { get; set; } = 1;
        public int LastStationMultiplier { get; set; } = 2;
        public int WalkMmPerSecond { get; set; } = 3500;
        public int RunMmPerSecond { get; set; } = 5500;
        public int CrouchMmPerSecond { get; set; } = 1800;
        public int BagReachMm { get; set; } = 1500;
        public int LatchHeardMm { get; set; } = 5000;

        // The round, from docs/MECANICAS.md, section 4. Each moment is drawn between two of these.
        public int BoardingMs { get; set; } = 10000;
        public int NoticeFromMs { get; set; } = 25000;
        public int NoticeToMs { get; set; } = 35000;
        public int TunnelFromMs { get; set; } = 52000;
        public int TunnelToMs { get; set; } = 60000;
        /// <summary>From the end of the tunnel to the earliest brake.</summary>
        public int BrakeAfterTunnelMs { get; set; } = 2000;
        /// <summary>The latest brake.</summary>
        public int JourneyMs { get; set; } = 85000;
        /// <summary>From the brake to the first discussion, while the inspector opens the bags.</summary>
        public int InspectionMs { get; set; } = 5000;
        public int DiscussionMs { get; set; } = 15000;
        public int VotingMs { get; set; } = 5000;
        public int ReplayMs { get; set; } = 15000;
        public int Stations { get; set; } = 5;
        /// <summary>With fewer people left, the match ends after the station.</summary>
        public int FewestPlayers { get; set; } = 3;
        /// <summary>How many of the kinds of item can come up, from the first of the list.</summary>
        public int ItemKinds { get; set; } = 12;

        // The service, from docs/MECANICAS.md, section 14. Bells 3 and 6 count from the moment the bag is sealed, and bell 4 is the end of the tunnel.
        public int Bell1FromMs { get; set; } = 4000;
        public int Bell1ToMs { get; set; } = 8000;
        public int Bell2FromMs { get; set; } = 17000;
        public int Bell2ToMs { get; set; } = 21000;
        public int Bell3FromMs { get; set; } = 1000;
        public int Bell3ToMs { get; set; } = 3000;
        public int Bell5FromMs { get; set; } = 11000;
        public int Bell5ToMs { get; set; } = 13000;
        public int Bell6FromMs { get; set; } = 6000;
        public int Bell6ToMs { get; set; } = 8000;
        public int BellsFiveFrom { get; set; } = 5;
        public int BellsSixFrom { get; set; } = 6;
        public int BellPatienceMs { get; set; } = 15000;
        public int SoupMs { get; set; } = 2000;
        public int WindowMs { get; set; } = 4000;
        public int TogetherMs { get; set; } = 3000;
        public int Tip { get; set; } = 1;
        public int TipsPerStation { get; set; } = 1;
        public int Trays { get; set; } = 2;
        public int TraysFull { get; set; } = 3;
        public int TraysFullFrom { get; set; } = 5;
        public int LidOpenMs { get; set; } = 3000;
        public int LidWaitMs { get; set; } = 5000;
        public int ShownMs { get; set; } = 3000;
        public int ServiceReachMm { get; set; } = 1500;
        public int LidReachMm { get; set; } = 1500;
        /// <summary>For how long the others see an item go under a lid, or come out.</summary>
        public int GestureMs { get; set; } = 1000;

        // Handing over, and noise.
        public int HandOverMm { get; set; } = 1500;
        public int OfferMs { get; set; } = 5000;
        /// <summary>Between two noises of the same player, heard or counted.</summary>
        public int NoiseGapMs { get; set; } = 1000;
        /// <summary>A noisy item sounds each time the clock of the journey reaches a multiple of this.</summary>
        public int ItemRingMs { get; set; } = 20000;
        /// <summary>For the test evenings: seconds for a secret guess before the discussion of each item. 0 leaves it out.</summary>
        public int GuessMs { get; set; }
        /// <summary>The host follows a player no faster than this, a third more than running, and lets a late message catch up by CatchUpMm. 0 believes everything.</summary>
        public int FastestMmPerSecond { get; set; } = 7400;
        public int CatchUpMm { get; set; } = 3000;
        /// <summary>From this station on, each one has a special rule. 0 for never.</summary>
        public int SpecialsFromStation { get; set; }
        public int BlackoutMs { get; set; } = 16000;
        public RulesConfig Copy() => (RulesConfig)MemberwiseClone();
        public int HandsMs { get; set; } = 2500;
        public int PhraseGapMs { get; set; } = 1500;
        public int VoiceHeardMm { get; set; } = 8000;
        public int VoiceInTunnelMm { get; set; } = 2000;
        public int ShoutHeardMm { get; set; } = 16000;
        public int WhistleHeardMm { get; set; } = 16000;
        public int KnockHeardMm { get; set; } = 16000;
        public int ItemRingHeardMm { get; set; } = 12000;
    }
}
