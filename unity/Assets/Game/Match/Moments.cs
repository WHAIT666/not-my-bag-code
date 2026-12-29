using System.Collections.Generic;
using System.Linq;
using NotMyBag.Client;
using NotMyBag.Net;
using NotMyBag.Rules;
using UnityEngine;
using UnityEngine.Scripting;

namespace NotMyBag.Match
{
    /// <summary>When things began, as this window saw it, for the screens that count seconds. The host never sends the time that is left, only what changes.</summary>
    [StartsWithGame, Preserve, DefaultExecutionOrder(-10)]
    public sealed class Moments : MonoBehaviour
    {
        public const float RefusedSeconds = 2f;
        private const float SaidSeconds = 4f;

        private Phase _phase;
        private Stage _stage;
        private Session _session;
        private int _left, _trial, _bag = PlayerView.None, _ring = PlayerView.None, _from = PlayerView.None, _offer = PlayerView.None, _offered, _room = -1;
        private bool _waiting;
        private float _stageAt, _leftAt, _bagAt, _ringAt, _fromAt, _offerAt = float.NegativeInfinity, _roomAt;

        public static Moments Current { get; private set; }

        private readonly List<(PlayerView.Line Line, float At)> _said = new List<(PlayerView.Line, float)>();
        private readonly bool[] _here = new bool[RoomChoices.Seats];
        private int _lastLine, _verdicts, _gone = PlayerView.None;
        // Seconds of this window, which stop with the game.
        private float _clock, _goneAt = float.NegativeInfinity;
        private float _verdictAt = float.NegativeInfinity;

        /// <summary>What this player sees, for the phrases of the trial.</summary>
        public Witness Witness { get; } = new Witness();
        /// <summary>Phrases of the last seconds, the newest at the end.</summary>
        public IEnumerable<PlayerView.Line> Said => _said.Select(s => s.Line);
        /// <summary>The seat of whoever has just left the match, or None. Everybody is told.</summary>
        public int Gone => _clock - _goneAt < SaidSeconds ? _gone : PlayerView.None;
        /// <summary>Seconds since the last verdict.</summary>
        public float SinceVerdict => _clock - _verdictAt;

        private static RulesConfig Rules => RoomLink.Now.Rules;

        /// <summary>Seconds to act: a vote sent when it says 1 still arrives. What the host said, less the time that it took to come and that an answer takes to go. A host that stands still says nothing new, and then no second goes by.</summary>
        public int Left => Mathf.Max(0, Mathf.CeilToInt(_left - Mathf.Min(1f, _clock - _leftAt) - Mathf.Min(1f, _session.Ping / 1000f)));
        public float InStage => _clock - _stageAt;
        public float InRoom => _clock - _roomAt;

        /// <summary>From 0 to 1.</summary>
        public float Opened => Share(_bagAt, Rules.OpenMs);
        public float Offered => Share(_fromAt, Rules.OfferMs);

        public float Served(BellKind kind) => Share(_ringAt, kind == BellKind.Soup ? Rules.SoupMs : kind == BellKind.Window ? Rules.WindowMs : Rules.TogetherMs);

        /// <summary>To whom this player wants to give something. It lasts as long as an offer can, whatever the other does: a quicker answer would say that their coat is full.</summary>
        public int WaitingFor => _offer >= 0 && _clock - _offerAt < Rules.OfferMs / 1000f ? _offer : PlayerView.None;
        public bool WasRefused => _offer >= 0 && WaitingFor < 0 && _clock - _offerAt < Rules.OfferMs / 1000f + RefusedSeconds;

        private void Awake()
        {
            Current = this;
            _session = GetComponent<Session>();
            PlayerLink.ViewChanged += Remember;
            RoomLink.Changed += WhoLeft;
        }

        private void OnDestroy()
        {
            PlayerLink.ViewChanged -= Remember;
            RoomLink.Changed -= WhoLeft;
        }

        private void WhoLeft()
        {
            var people = RoomLink.Now.People;
            // When this player leaves, the whole list is gone.
            var plays = people.Any(p => p.IsHere) && PlayerLink.View.Phase != Phase.None && PlayerLink.View.Phase != Phase.Final;
            for (var seat = 0; seat < _here.Length; seat++)
            {
                if (plays && _here[seat] && !people[seat].IsHere) (_gone, _goneAt) = (seat, _clock);
                _here[seat] = people[seat].IsHere;
            }
        }

        // Every message, not only those that a frame happens to see.
        private void Remember()
        {
            var view = PlayerLink.View;
            Look();
            foreach (var line in view.Lines.Where(l => l.Id > _lastLine))
            {
                _lastLine = line.Id;
                _said.Add((line, _clock));
            }
            if (view.Phase == Phase.None) _lastLine = 0;
        }

        // What nobody told, because the wall or the back of a head was in the way, must not come back as a phrase.
        private void Look()
        {
            if (Walker.Mine == null) return;
            var (view, eyes) = (PlayerLink.View, Camera.main);
            Witness.See(view, Walker.Mine.Seat, seat =>
            {
                if (PassengerView.At(seat) is not { } at) return false;
                var place = eyes.WorldToViewportPoint(at + Vector3.up * 1.2f);
                var from = eyes.transform.position;
                return place.z > 0f && place.x > 0f && place.x < 1f && place.y > -0.2f && place.y < 1.2f && TrainPlan.Sees(from.x, from.z, at.x, at.z, view.ClosedDoors);
            });
        }

        private void Update()
        {
            Look();
            var view = PlayerLink.View;
            if (Time.timeScale > 0f) _clock += Time.unscaledDeltaTime;
            var now = _clock;
            if (_phase != view.Phase || _left != view.Left) (_phase, _left, _leftAt) = (view.Phase, view.Left, now);
            if (_stage != view.Stage || _trial != view.Trial) (_stage, _trial, _stageAt) = (view.Stage, view.Trial, now);
            if (_bag != view.MyBagInUse) (_bag, _bagAt) = (view.MyBagInUse, now);
            if (_ring != view.MyRing || _waiting != view.IsWaiting) (_ring, _waiting, _ringAt) = (view.MyRing, view.IsWaiting, now);
            if (_from != view.OfferFrom) (_from, _fromAt) = (view.OfferFrom, now);
            if (_verdicts < view.Verdicts.Count) _verdictAt = now;
            _verdicts = view.Verdicts.Count;
            _said.RemoveAll(s => now - s.At > SaidSeconds);
            var room = Walker.Mine == null ? -1 : Walker.Mine.Room;
            if (_room != room) (_room, _roomAt) = (room, now);

            if (view.MyOffer >= 0 && (view.MyOffer != _offer || WaitingFor < 0)) (_offer, _offered, _offerAt) = (view.MyOffer, view.Carried, now);
            // It was given, or there is no journey any more.
            if (_offer >= 0 && (view.Carried != _offered || (view.Phase != Phase.Journey && view.Phase != Phase.Free))) _offer = PlayerView.None;
        }

        private float Share(float since, int ms) => Mathf.Clamp01((_clock - since) * 1000f / ms);
    }
}
