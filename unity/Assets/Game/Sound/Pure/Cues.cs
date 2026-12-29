#nullable enable
using System.Collections.Generic;
using System.Linq;
using NotMyBag.Client;
using NotMyBag.Match;
using NotMyBag.Rules;

namespace NotMyBag.Audio
{
    /// <summary>One sound to play now. Voices have {0} in the name, for the character of whoever speaks.</summary>
    public readonly struct Cue
    {
        public Cue(string sound, int who = PlayerView.None, float x = 0f, float z = 0f, float reach = 0f, float after = 0f) { Sound = sound; Who = who; X = x; Z = z; Reach = reach; After = after; }
        public string Sound { get; }
        /// <summary>The seat it comes from, or None for a place.</summary>
        public int Who { get; }
        public float X { get; }
        public float Z { get; }
        /// <summary>Metres, when it is not the usual one of this sound.</summary>
        public float Reach { get; }
        /// <summary>Seconds to wait before it sounds.</summary>
        public float After { get; }
        public override string ToString() => $"{Sound} {Who} {X:F1} {Z:F1}";
    }

    /// <summary>A sound that goes on for as long as this is in the list. With seconds, it comes again and again at random between the two.</summary>
    public readonly struct Held
    {
        public Held(Cue cue, float fromSeconds = 0f, float toSeconds = 0f) { Cue = cue; FromSeconds = fromSeconds; ToSeconds = toSeconds; }
        public Cue Cue { get; }
        public float FromSeconds { get; }
        public float ToSeconds { get; }
    }

    /// <summary>
    /// What a player hears, worked out only from what the host told them: a sound can never say more than the view does.
    /// Steps, menus, the weather and the creaks of the train are not here, because they do not come from the match.
    /// </summary>
    public static class Cues
    {
        private const float BellAgainReach = 6f, VerdictSeconds = 1f, ItemSeconds = 0.4f;

        private static readonly string[] Voices = { "not_mine", "it_was", "saw_touching", "look_hands", "come_here", "take_this", "trust_me", "look_out", "trial_saw", "trial_hands", "trial_served" };

        public static List<Cue> Between(PlayerView before, PlayerView now, int me)
        {
            var cues = new List<Cue>();
            void Play(string sound) => cues.Add(new Cue(sound));
            void By(string sound, int who) => cues.Add(new Cue(sound, who));
            void At(string sound, (float X, float Z) place, float reach = 0f) => cues.Add(new Cue(sound, PlayerView.None, place.X, place.Z, reach));

            foreach (var line in now.Lines.Where(l => l.Id > Last(before.Lines.Select(b => b.Id)))) By("voice_{0}_" + Voices[(int)line.Phrase], line.Who);
            if (now.Deal != before.Deal)
            {
                if (now.MyItem != PlayerView.None && now.Phase == Phase.Boarding) Play("ui_card");
                if (now.Coins.Count > 0) Play("replay_coins");
                return cues;
            }

            if (now.Phase == Phase.Journey && before.Phase == Phase.Boarding) Play("train_depart");
            if (now.Phase == Phase.Braked && before.Phase == Phase.Journey) Play("train_brake");
            if (now.IsTunnelNear && !before.IsTunnelNear) Play("train_tunnel_near");
            if (now.IsDark && !before.IsDark) { Play("train_whistle"); Play("train_tunnel_in"); }
            if (!now.IsDark && before.IsDark && now.Phase == Phase.Journey) Play("train_tunnel_out");
            if (now.NoticeBag >= 0 && before.NoticeBag < 0) Play("inspector_gong");
            if (now.IsSealed && !before.IsSealed && now.NoticeBag >= 0) At("bag_seal", PlaceOf(now, now.NoticeBag));
            for (var d = 0; d < TrainPlan.Doorways.Count; d++)
                if (((now.ClosedDoors ^ before.ClosedDoors) >> d & 1) != 0) At((now.ClosedDoors >> d & 1) != 0 ? "door_close" : "door_open", (TrainPlan.Doorways[d].X, TrainPlan.Doorways[d].Z));

            Bags(before, now, me, By, At);
            Trays(before, now, me, By);
            Service(before, now, At);
            foreach (var sound in now.Sounds.Where(s => s.Id > Last(before.Sounds.Select(b => b.Id))))
            {
                // A shout into the microphone is already heard as a voice.
                if (sound.Kind == NoiseKind.Shout) continue;
                var name = sound.Kind switch
                {
                    NoiseKind.Whistle => "noise_whistle", NoiseKind.Knock => "noise_knock", NoiseKind.Cry => "voice_{0}_shout", NoiseKind.NotSoup => "service_not_soup",
                    NoiseKind.Alarm => "item_alarm", _ => "item_cuckoo"
                };
                // The place too, for somebody who is not in sight.
                cues.Add(new Cue(name, sound.Who, sound.X / 10f, sound.Z / 10f));
            }
            if (now.MyNoise > before.MyNoise) Play("noise_point");
            Trials(before, now, cues);
            return cues;
        }

        private static void Bags(PlayerView before, PlayerView now, int me, System.Action<string, int> by, System.Action<string, (float, float), float> at)
        {
            // Counted by the host, so that somebody who comes into sight with a bag open does not open it again.
            for (var bag = 0; bag < now.Bags.Count && now.Phase != Phase.Braked; bag++)
            {
                var heard = now.Latches ^ before.Latches;
                if ((heard >> (Limits.MaxSeats + bag) * 2 & 3) != 0) at("bag_close", PlaceOf(now, bag), 0f);
                if ((heard >> bag * 2 & 3) != 0) at("bag_latch", PlaceOf(now, bag), 0f);
            }
            if (now.IsBagOpen && !(before.IsBagOpen && before.MyBagInUse == now.MyBagInUse)) at("bag_lid_open", PlaceOf(now, now.MyBagInUse), 0f);
            else if (now.IsBagOpen && now.Contents.Count != before.Contents.Count) at(now.Contents.Count > before.Contents.Count ? "bag_put" : "bag_take", PlaceOf(now, now.MyBagInUse), 0f);

            var tookSmall = now.Carried >= 0 && before.Carried < 0 && ItemKinds.All[now.Carried].Size == ItemSize.Small;
            if (now.MyTray != Tray.Item && !now.IsShown && (tookSmall || (before.IsShown && now.Carried >= 0) || (before.MyTray == Tray.Item && now.MyTray == Tray.Empty && now.Carried >= 0))) by("item_pocket", me);
            for (var seat = 0; seat < now.People.Count && seat < before.People.Count; seat++)
            {
                var to = now.People[seat].GaveTo;
                if (to >= 0 && before.People[seat].GaveTo != to && (seat == me || to == me)) by("item_pass", seat);
            }
            if (before.MyOffer >= 0 && now.MyOffer < 0 && now.Carried == before.Carried && now.Phase == Phase.Journey) by("item_refused", me);
        }

        private static void Trays(PlayerView before, PlayerView now, int me, System.Action<string, int> by)
        {
            for (var seat = 0; seat < now.People.Count && seat < before.People.Count; seat++)
            {
                var (was, isNow) = (before.People[seat], now.People[seat]);
                // Out of sight is not the same as gone, but their own tray is always known.
                var (had, has) = seat == me ? (before.MyTray != Tray.None, now.MyTray != Tray.None) : (was.HasTray, isNow.HasTray);
                if (has && !had && (seat == me || CounterChange(before, now) < 0)) by("tray_pick", seat);
                if (had && !has && !was.IsServing && now.Phase != Phase.Braked && (seat == me || CounterChange(before, now) > 0)) by("tray_return", seat);
                if (has && had && was.OnTray == PlayerView.None && isNow.OnTray != PlayerView.None) by("tray_lid", seat);
            }
            if (before.MyTray == Tray.Empty && now.MyTray == Tray.Soup) by("tray_fill", me);
        }

        // Somebody who walks into sight with a tray did not just pick it up. The number of trays at the counter tells, for those who see it.
        private static int CounterChange(PlayerView before, PlayerView now) => before.TraysLeft == PlayerView.None || now.TraysLeft == PlayerView.None ? 0 : now.TraysLeft - before.TraysLeft;

        private static void Service(PlayerView before, PlayerView now, System.Action<string, (float, float), float> at)
        {
            // A bell that nobody served before the brake is over.
            if (now.Phase == Phase.Braked) return;
            for (var i = 0; i < now.Rings.Count; i++)
            {
                var ring = now.Rings[i];
                var place = TrainPlan.ServicePlace(ring.Room, ring.Kind);
                if (i >= before.Rings.Count)
                {
                    at("service_bell", place, 0f);
                    at("service_curtain", place, 0f);
                    continue;
                }
                var was = before.Rings[i];
                if (was.Now != BellNow.Ringing) continue;
                if (ring.Now == BellNow.Complained) at("service_complaint", place, 0f);
                else if (ring.Now == BellNow.Served) { at("service_coin", place, 0f); at("service_curtain", place, 0f); }
                else if ((was.Left > 10 && ring.Left <= 10) || (was.Left > 5 && ring.Left <= 5)) at("service_bell", place, BellAgainReach);
            }
        }

        private static void Trials(PlayerView before, PlayerView now, List<Cue> cues)
        {
            void Play(string sound, float after = 0f) => cues.Add(new Cue(sound, after: after));
            // The next trial opens in the same instant as the verdict of this one, and nobody would hear which verdict it was.
            var wait = now.Verdicts.Count > before.Verdicts.Count ? VerdictSeconds : 0f;
            // With a secret guess first, the item is already on the table when the discussion starts.
            var first = now.Stage == Stage.Guessing || (now.Stage == Stage.Discussion && before.Stage != Stage.Guessing);
            if (first && (before.Stage != now.Stage || before.Trial != now.Trial))
            {
                Play("inspector_lantern", wait);
                Play("trial_open", wait);
                if (now.TrialKind >= 0) Play(ItemKinds.All[now.TrialKind].Size == ItemSize.Large ? "item_down_large" : "item_down_small", wait + ItemSeconds);
            }
            if (now.Stage == Stage.Voting && before.Stage != Stage.Voting) Play("trial_vote");
            if (now.MyVote != before.MyVote && now.MyVote >= 0 && now.Stage == before.Stage) Play("trial_vote_cast");
            if (now.Verdicts.Count > before.Verdicts.Count) Play(now.Verdicts[^1].Convicted >= 0 ? "trial_stamp" : "trial_tie");
            if (now.Stage == Stage.Replay && before.Stage != Stage.Replay && now.Verdicts.Any(v => v.Convicted >= 0 && now.Truths.Any(t => t.Kind == v.Kind && t.Owner != v.Convicted))) Play("replay_innocent");
        }

        /// <summary>What goes on for as long as things stay as they are.</summary>
        /// <param name="roomOf">The room of a seat, from where its player is drawn.</param>
        public static List<Held> Going(PlayerView view, int me, System.Func<int, int> roomOf)
        {
            var held = new List<Held>();
            void Loop(string sound, int who = PlayerView.None) => held.Add(new Held(new Cue(sound, who)));
            if (view.Phase == Phase.Journey || view.Phase == Phase.Free) Loop(view.IsDark ? "train_wheels_tunnel_loop" : "train_wheels_loop"); else Loop("train_idle_loop");
            // Each PC draws its own, so it says nothing of the brake.
            if (view.Phase == Phase.Journey && !view.IsDark) held.Add(new Held(new Cue("train_creak"), 10f, 25f));
            if (view.Stage == Stage.Discussion || view.Stage == Stage.Voting) Loop("music_trial");
            if (view.Phase == Phase.Final) Loop("music_end");
            if (view.Stage == Stage.Opening) held.Add(new Held(new Cue("inspector_step"), 0.6f, 0.9f));

            for (var seat = 0; seat < view.People.Count; seat++)
            {
                var person = view.People[seat];
                if (person.Smells) Loop("item_flies_loop", seat);
                if (person.IsServing && view.Rings.FindIndex(r => r.Now == BellNow.Ringing && r.Room == roomOf(seat)) is var at && at >= 0)
                    Loop(view.Rings[at].Kind == BellKind.Soup ? "serve_soup" : view.Rings[at].Kind == BellKind.Window ? "serve_window" : "serve_bed", seat);
                if (person.InHand >= 0 && Living(person.InHand) is { } sound) held.Add(new Held(new Cue(sound, seat), 3f, 7f));
            }
            for (var bag = 0; bag < view.Bags.Count; bag++)
                if ((view.Shaking >> bag & 1) != 0 && view.MyBagInUse != bag) held.Add(new Held(new Cue("bag_alive", PlayerView.None, PlaceOf(view, bag).X, PlaceOf(view, bag).Z), 4f, 7f));
            if (view.IsBagOpen)
                foreach (var kind in view.Contents)
                    if (Living(kind) is { } sound) held.Add(new Held(new Cue(sound, PlayerView.None, PlaceOf(view, view.MyBagInUse).X, PlaceOf(view, view.MyBagInUse).Z), 3f, 7f));
            return held;
        }

        private static string? Living(int kind) => ItemKinds.All[kind].Id switch { "chicken" => "item_chicken", "frog" => "item_frog", "bucket" => "item_bucket", _ => null };

        private static (float X, float Z) PlaceOf(PlayerView view, int bag) => TrainPlan.BagPlace(view.Bags[bag].Room, view.Bags[bag].Place);

        private static int Last(IEnumerable<int> ids) => ids.DefaultIfEmpty(0).Max();
    }
}
