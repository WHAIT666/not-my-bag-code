#nullable enable
using System.Collections.Generic;
using System.Linq;
using NotMyBag.Rules;

namespace NotMyBag.Match
{
    public enum Hint : byte { None, Goal, Hide, Carry, Notice, Ask, Bell, Noise, Dark, Brake, Sealed, Dirty, Tray, Talk }

    /// <summary>
    /// One line about a rule, the first time that it matters to this player since the game started. The five that say what the game is about
    /// belong to the first station: Goal, Hide, Carry, Notice and Ask. The others wait for the second. While one is on the screen the rest
    /// wait for their turn, and its time only runs while it can be read.
    /// </summary>
    public sealed class Hints
    {
        public const float Seconds = 7f, SilentSeconds = 60f;
        // Less than this, and nobody has read it: it comes again later.
        private const float ReadSeconds = 3f;
        private const int EachStation = 3;

        // In this order when more than one is true. The first three also fill the first station.
        private static readonly Hint[] Journey = { Hint.Notice, Hint.Hide, Hint.Carry, Hint.Bell, Hint.Noise, Hint.Dark, Hint.Brake, Hint.Sealed, Hint.Dirty, Hint.Tray };

        private readonly HashSet<Hint> _seen = new HashSet<Hint>();
        private int _deal = -1, _given;
        private bool _heard, _wasDark;
        private float _shown, _silent;

        /// <summary>What is on the screen, or None.</summary>
        public Hint Now { get; private set; }

        /// <param name="view">Only what this player was told.</param>
        /// <param name="canRead">False while something else has the place of the hint, such as an open bag or somebody who speaks.</param>
        /// <param name="speaks">This player uses their voice or a phrase.</param>
        public Hint Step(PlayerView view, int me, float seconds, bool canRead = true, bool speaks = false)
        {
            if (_deal != view.Deal) (_deal, _given, _heard, _wasDark) = (view.Deal, 0, false, false);
            _heard |= view.Sounds.Any(s => s.Kind < NoiseKind.Item);
            _wasDark |= view.IsDark;
            if (speaks) _seen.Add(Hint.Talk);
            else if (view.Phase == Phase.Journey && canRead) _silent += seconds;

            if (Now != Hint.None)
            {
                if (canRead) _shown += seconds;
                // The one of the start stays for as long as they board.
                if (!IsTrue(Now, view, me) || (_shown >= Seconds && Now != Hint.Goal)) End();
                else if (Now != Hint.Notice && !_seen.Contains(Hint.Notice) && IsTrue(Hint.Notice, view, me)) End();
            }
            if (Now == Hint.None) Begin(Next(view, me));
            return Now;
        }

        private Hint Next(PlayerView view, int me)
        {
            foreach (var hint in new[] { Hint.Goal, Hint.Ask }) if (!_seen.Contains(hint) && IsTrue(hint, view, me)) return hint;
            // The notice does not wait for another station: it is about these seconds.
            foreach (var hint in Journey)
                if (!_seen.Contains(hint) && (_given < EachStation || hint == Hint.Notice) && IsTrue(hint, view, me)) return hint;
            return !_seen.Contains(Hint.Talk) && IsTrue(Hint.Talk, view, me) ? Hint.Talk : Hint.None;
        }

        private void Begin(Hint hint)
        {
            if (hint == Hint.None) return;
            (Now, _shown) = (hint, 0f);
            _seen.Add(hint);
            if (Journey.Contains(hint)) _given++;
        }

        private void End()
        {
            if (_shown < ReadSeconds)
            {
                _seen.Remove(Now);
                if (Journey.Contains(Now)) _given--;
            }
            Now = Hint.None;
        }

        private bool IsTrue(Hint hint, PlayerView view, int me)
        {
            // Whoever only watches has nothing to hide.
            if (view.MyItem == PlayerView.None) return false;
            if (hint == Hint.Goal) return view.Phase == Phase.Boarding;
            if (hint == Hint.Ask) return view.Phase == Phase.Braked && view.Stage == Stage.Discussion;
            if (view.Phase != Phase.Journey) return false;
            switch (hint)
            {
                case Hint.Hide: return true;
                case Hint.Carry: return view.Carried != PlayerView.None;
                case Hint.Notice: return view.NoticeBag >= 0 && !view.IsSealed;
                case Hint.Talk: return _silent >= SilentSeconds;
            }
            if (view.Station < 2) return false;
            switch (hint)
            {
                case Hint.Bell: return view.MyTips == 0 && view.Rings.Any(r => r.Now == BellNow.Ringing);
                // With this rule it is the other way round.
                case Hint.Noise: return _heard && view.Special != Special.Suspicious;
                case Hint.Dark: return view.IsDark;
                case Hint.Brake: return _wasDark && !view.IsDark;
                case Hint.Sealed: return view.IsSealed;
                case Hint.Dirty: return me < view.People.Count && view.People[me].Stained;
                default: return view.MyTray != Tray.None;
            }
        }
    }
}
