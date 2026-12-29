using System;
using System.Collections.Generic;
using System.Linq;
using NotMyBag.Client;
using NotMyBag.Match;
using NotMyBag.Rules;
using UnityEngine;
using UnityEngine.Scripting;

// Nothing in the scene uses this module, so the build would leave it out.
[assembly: AlwaysLinkAssembly]

namespace NotMyBag.Audio
{
    /// <summary>Plays what Cues asks for, from a fixed set of sources, so that nothing is created while people play.</summary>
    [StartsWithGame, Preserve]
    public sealed class SoundPlayer : MonoBehaviour
    {
        private const int Voices = 24;
        private const float BehindDoorHz = 1100f, OpenHz = 22000f, HeadHeight = 1.6f, ThingHeight = 0.9f, WidestPan = 0.85f, ThunderAfterFlash = 1.6f, ThunderRests = 20f, Lingers = 0.4f;
        private static readonly RulesConfig Rules = new RulesConfig();
        private static readonly string[] Characters = { "widow", "salesman", "maestro", "nurse" };

        private sealed class Voice
        {
            public AudioSource Source;
            public AudioLowPassFilter Filter;
            public SoundInfo Info;
            public Cue Cue;
            public Group Group;
            public float ExtraDb, StartedAt, WantedAt;
            public string Key;
        }

        private readonly List<Voice> _voices = new List<Voice>();
        private readonly Dictionary<string, AudioClip[]> _clips = new Dictionary<string, AudioClip[]>();
        private readonly Dictionary<string, float> _again = new Dictionary<string, float>();       // sounds that come back at random: when
        private readonly Dictionary<Walker, (MetaVoiceChat.MetaVc Talks, AudioSource Source, AudioLowPassFilter Filter, VoiceLevel Level)> _people = new Dictionary<Walker, (MetaVoiceChat.MetaVc, AudioSource, AudioLowPassFilter, VoiceLevel)>();
        private readonly Mix _mix = new Mix();
        private Outside _outside;
        private bool _flashed;
        private float _thunderAt = -1f, _thunderedAt = float.NegativeInfinity;
        private readonly System.Random _random = new System.Random();
        private PlayerView _before = new PlayerView();

        public static SoundPlayer Current { get; private set; }

        /// <summary>For each group, from 0 to 1. The options screen changes them.</summary>
        public Func<Group, float> VolumeOf { get; set; } = _ => 1f;
        /// <summary>From 0 to 1, for each seat.</summary>
        public Func<int, float> VolumeOfPerson { get; set; } = _ => 1f;
        /// <summary>0 to 3: which character plays in a seat.</summary>
        public Func<int, int> CharacterOf { get; set; } = seat => Mathf.Max(0, seat) % Characters.Length;

        /// <summary>What the menus want to hear, or null.</summary>
        public string Music { get; set; }

        private void Awake()
        {
            Current = this;
            // Checks run on the PC of somebody who is doing something else. Only these are about sound, and they record instead of playing.
            var records = Environment.GetCommandLineArgs().Any(a => a == "-checkSound" || a == "-checkListenAlone" || a == "-checkListenHost" || a == "-filmSound");
            if (!records && (Application.isBatchMode || Environment.GetCommandLineArgs().Any(a => a == "-mute" || a == "-tour" || a.StartsWith("-check"))))
            {
                enabled = false;
                return;
            }
            for (var i = 0; i < Voices; i++)
            {
                var thing = new GameObject("Sound");
                thing.transform.SetParent(transform);
                var source = thing.AddComponent<AudioSource>();
                source.playOnAwake = false;
                source.spatialBlend = 0f;
                _voices.Add(new Voice { Source = source, Filter = thing.AddComponent<AudioLowPassFilter>() });
            }
            PlayerLink.ViewChanged += Listen;
            Hands.TriedSealed += Locked;
            StartCoroutine(Load());
        }

        /// <summary>Whether every sound is in memory.</summary>
        public bool IsReady { get; private set; }

        // While the opening is on the screen, a few in each picture. The first latch of the match must not wait for the disk.
        private System.Collections.IEnumerator Load()
        {
            foreach (var sound in SoundList.All)
            {
                Clips(sound);
                yield return null;
            }
            IsReady = true;
        }

        private void OnDestroy()
        {
            PlayerLink.ViewChanged -= Listen;
            Hands.TriedSealed -= Locked;
        }

        private void Locked() => Play("bag_locked");

        private void Listen()
        {
            var now = PlayerLink.View;
            if (Walker.Mine != null) foreach (var cue in Cues.Between(_before, now, Walker.Mine.Seat)) Play(cue);
            _before = now;
        }

        /// <summary>For menus.</summary>
        public void Play(string sound) => Play(new Cue(sound));

        public void Play(Cue cue, float extraDb = 0f, string key = null)
        {
            if (!enabled) return;
            // The voice of somebody out of sight says nothing: it is any of them.
            var name = cue.Sound.Contains("{0}") ? string.Format(cue.Sound, Characters[cue.Who < 0 ? _random.Next(Characters.Length) : CharacterOf(cue.Who)]) : cue.Sound;
            var info = SoundList.ByName[name];
            var clips = Clips(info);
            if (clips.Length == 0) return;
            var free = _voices.Find(v => !v.Source.isPlaying) ?? _voices.Where(v => v.Key == null).OrderBy(v => v.StartedAt).FirstOrDefault();
            if (free == null) return;
            (free.Info, free.Cue, free.Group, free.ExtraDb, free.StartedAt, free.WantedAt, free.Key) = (info, cue, Mix.GroupOf(name), extraDb, Time.unscaledTime, Time.unscaledTime, key);
            free.Source.clip = clips[_random.Next(clips.Length)];
            free.Source.loop = info.Loops;
            Place(free);
            if (cue.After > 0f) free.Source.PlayDelayed(cue.After); else free.Source.Play();
            // What nobody hears here must not push the train down, or that would tell of it.
            if (free.Source.volume > 0f) _mix.Sounds(free.Group, Time.unscaledTime);
        }

        private AudioClip[] Clips(SoundInfo info)
        {
            if (!_clips.TryGetValue(info.Name, out var clips))
                _clips[info.Name] = clips = Enumerable.Range(1, info.Takes).Select(i => Resources.Load<AudioClip>("Sounds/" + (info.Takes == 1 ? info.Name : $"{info.Name}_{i}"))).Where(c => c != null).ToArray();
            return clips;
        }

        private void Update()
        {
            PlacePeople();
            _mix.Advance(Time.unscaledTime, Time.unscaledDeltaTime);
            // The pause of somebody alone stops the train too.
            var going = Walker.Mine == null || Time.timeScale == 0f ? new List<Held>() : Cues.Going(PlayerLink.View, Walker.Mine.Seat, seat => Walker.All.Find(w => w.Seat == seat)?.Room ?? -1);
            Weather(going);
            if (Music != null) going.Add(new Held(new Cue(Music)));
            if (Music != null && Walker.Mine == null) going.Add(new Held(new Cue("train_idle_loop")));
            Keep(going);
            foreach (var voice in _voices) if (voice.Source.isPlaying) Place(voice);
        }

        // The night is the same for everybody, and in the tunnel nobody hears it.
        private void Weather(List<Held> going)
        {
            if (_outside == null) _outside = FindAnyObjectByType<Outside>();
            if (_outside == null || Walker.Mine == null || Time.timeScale == 0f || PlayerLink.View.IsDark) return;
            var weather = _outside.Weather;
            if (weather == Client.Weather.Rain || weather == Client.Weather.Storm) going.Add(new Held(new Cue("weather_rain_loop")));
            if (weather == Client.Weather.Snow || weather == Client.Weather.Fog) going.Add(new Held(new Cue("weather_wind_loop")));
            var flashes = _outside.Flash > 0.05f;
            // Not every flash is near enough to hear: one after each of them was too much.
            if (flashes && !_flashed && _thunderAt < 0f && Time.unscaledTime - _thunderedAt > ThunderRests) _thunderAt = Time.unscaledTime + ThunderAfterFlash;
            _flashed = flashes;
            if (_thunderAt < 0f || Time.unscaledTime < _thunderAt) return;
            Play("weather_thunder");
            _thunderedAt = Time.unscaledTime;
            _thunderAt = -1f;       // until the next strike
        }

        private void Keep(List<Held> going)
        {
            var wanted = going.ToDictionary(h => h.Cue.ToString());
            // Somebody at the edge of a doorway comes in and out of sight many times a second, and their sound must not start again each time.
            foreach (var voice in _voices)
            {
                if (voice.Key == null) continue;
                if (wanted.ContainsKey(voice.Key)) voice.WantedAt = Time.unscaledTime;
                if (voice.Source.isPlaying && Time.unscaledTime - voice.WantedAt < Lingers) continue;
                voice.Source.Stop();
                voice.Key = null;
            }
            foreach (var key in _again.Keys.Where(k => !wanted.ContainsKey(k) && !_voices.Any(v => v.Key == k)).ToList()) _again.Remove(key);
            foreach (var (key, held) in wanted)
            {
                if (held.ToSeconds > 0f)
                {
                    if (!_again.TryGetValue(key, out var at)) _again[key] = Time.unscaledTime + Between(0f, held.ToSeconds);
                    else if (Time.unscaledTime >= at)
                    {
                        Play(held.Cue);
                        _again[key] = Time.unscaledTime + Between(held.FromSeconds, held.ToSeconds);
                    }
                }
                else if (!_voices.Any(v => v.Key == key) && !_again.ContainsKey(key))
                {
                    Play(held.Cue, 0f, key);
                    // What does not loop is played once for as long as it is wanted.
                    if (!SoundList.ByName[held.Cue.Sound].Loops) _again[key] = float.MaxValue;
                }
            }
        }

        private float Between(float from, float to) => Mathf.Lerp(from, to, (float)_random.NextDouble());

        private void Place(Voice voice)
        {
            var (db, pan, hz) = (0f, 0f, OpenHz);
            var isMine = Walker.Mine != null && voice.Cue.Who == Walker.Mine.Seat;
            var speaker = voice.Cue.Who >= 0 && !isMine ? PassengerView.At(voice.Cue.Who) : null;
            var isPlace = voice.Cue.X != 0f || voice.Cue.Z != 0f;
            if (speaker != null || isPlace)
            {
                var at = speaker != null ? speaker.Value + Vector3.up * HeadHeight : new Vector3(voice.Cue.X, ThingHeight, voice.Cue.Z);
                (db, pan, hz) = From(at, voice.Cue.Reach > 0f ? voice.Cue.Reach : voice.Info.Reach);
            }
            voice.Source.panStereo = pan;
            voice.Filter.cutoffFrequency = hz;
            if (voice.Source.clip.channels > 1) db += Mix.OneChannelDb;
            voice.Source.volume = Mix.ToLinear(db + voice.ExtraDb + _mix.Db(voice.Group)) * VolumeOf(voice.Group);
            // Out little by little: a loop that stops at once clicks.
            if (voice.Key != null) voice.Source.volume *= Mathf.Clamp01(1f - (Time.unscaledTime - voice.WantedAt) / Lingers);
        }

        /// <summary>How something sounds from where the player looks.</summary>
        /// <param name="reach">Metres. 0 for what reaches the whole train.</param>
        private static (float Db, float Pan, float Hz) From(Vector3 at, float reach)
        {
            var camera = Camera.main.transform;
            var towards = at - camera.position;
            var metres = new Vector2(towards.x, towards.z).magnitude;
            var pan = metres < 0.3f ? 0f : Mathf.Clamp(Vector3.Dot(camera.right, towards.normalized), -WidestPan, WidestPan);
            // On trial everybody is at the table, whatever the distance.
            if (Walker.Watching != null) return (0f, pan, OpenHz);
            var db = reach > 0f ? Mix.Distance(metres, reach) : Mathf.Max(Mix.WholeTrainFloor, Mix.Distance(metres, 20f));
            int here = TrainPlan.RoomAt(camera.position.x, camera.position.z), there = TrainPlan.RoomAt(at.x, at.z);
            var closed = here >= 0 && there >= 0 && (TrainPlan.OpenTo(here, PlayerLink.View.ClosedDoors) >> there & 1) == 0;
            return (db, pan, closed ? BehindDoorHz : OpenHz);
        }

        // The voices of the others come from their own sources. The host sends silence to whoever is too far, and this makes the way there smooth.
        private void PlacePeople()
        {
            foreach (var walker in Walker.All)
            {
                if (walker == Walker.Mine) continue;
                if (!_people.TryGetValue(walker, out var person))
                {
                    var talks = walker.GetComponent<MetaVoiceChat.MetaVc>();
                    var source = walker.GetComponentInChildren<AudioSource>();
                    if (talks == null || source == null) continue;
                    source.spatialBlend = 0f;
                    var level = talks.audioOutput.gameObject.AddComponent<VoiceLevel>();
                    level.optionalNextOutputFilter = talks.audioOutput.optionalFirstOutputFilter;
                    talks.audioOutput.optionalFirstOutputFilter = level;
                    person = _people[walker] = (talks, source, source.gameObject.AddComponent<AudioLowPassFilter>(), level);
                }
                var moves = PlayerLink.View.Phase == Phase.Journey || PlayerLink.View.Phase == Phase.Free;
                var (db, pan, hz) = moves ? From(walker.transform.position + Vector3.up * HeadHeight, PlayerLink.View.IsDark ? Rules.VoiceInTunnelMm / 1000f : Rules.VoiceHeardMm / 1000f) : (0f, 0f, OpenHz);
                person.Source.panStereo = pan;
                person.Filter.cutoffFrequency = hz;
                person.Source.volume = Mix.ToLinear(db + _mix.Db(Group.Voices)) * VolumeOf(Group.Voices) * VolumeOfPerson(walker.Seat);
                // Mouths move only for those who are heard.
                var body = Body.Of(walker);
                if (body != null) body.Speak(person.Talks.isSpeaking && person.Source.volume > 0.05f ? person.Level.Loudness : 0f);
                if (person.Talks.isSpeaking && person.Source.volume > 0.05f) _mix.Sounds(Group.Voices, Time.unscaledTime);
            }
            foreach (var gone in _people.Keys.Where(w => w == null).ToList()) _people.Remove(gone);
        }
    }
}
