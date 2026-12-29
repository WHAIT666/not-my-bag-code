using System.Collections.Generic;
using NotMyBag.Client;
using NotMyBag.Match;
using UnityEngine;
using UnityEngine.Scripting;
using UnityEngine.UIElements;

namespace NotMyBag.UI
{
    /// <summary>Who is who during the journey: finds the people whose face this player really sees, after the camera has moved.</summary>
    [StartsWithGame, Preserve, DefaultExecutionOrder(200)]
    public sealed class Heads : MonoBehaviour
    {
        private const float AboveHead = 0.32f, FaceBelowTop = 0.15f, ChestBelowTop = 0.5f;

        private readonly List<(int Seat, Vector2 At)> _seen = new List<(int, Vector2)>();

        /// <summary>For the check.</summary>
        public static IReadOnlyList<(int Seat, Vector2 At)> Seen { get; private set; } = new List<(int, Vector2)>();

        private void Awake() => Seen = _seen;

        private void LateUpdate()
        {
            _seen.Clear();
            if (Walker.Mine != null && Walker.Watching == null)
                for (var seat = 0; seat < Limits.MaxSeats; seat++)
                    if (seat != Walker.Mine.Seat && Find(seat) is { } at) _seen.Add((seat, at));
            if (Front.Current != null && Front.Current.Open is JourneyPage page) page.ShowHeads(_seen, Names.Of);
        }

        private static Vector2? Find(int seat)
        {
            var me = Walker.Mine.transform.position;
            if (!(PassengerView.At(seat) is { } feet) || !Sight.MayName(PlayerLink.View, me.x, me.z, feet.x, feet.z)) return null;
            var walker = Walker.All.Find(w => w.Seat == seat);
            var top = feet + Vector3.up * (walker == null ? Walker.Height : walker.CurrentHeight);
            var at = Camera.main.WorldToViewportPoint(top + Vector3.up * AboveHead);
            if (at.z <= 0f || at.x < 0f || at.x > 1f || at.y < 0f) return null;
            // The rooms are open to each other, but there may be a wall between two people, or somebody hides behind a wardrobe.
            var eye = Camera.main.transform.position;
            bool Sees(float below) => !Physics.Linecast(eye, top + Vector3.down * below, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            return Sees(FaceBelowTop) && Sees(ChestBelowTop) ? Front.OnStage(at) : (Vector2?)null;
        }
    }

    /// <summary>A mark and a name over a head. It moves over the picture, so it has no box of its own.</summary>
    public sealed class HeadTag : VisualElement
    {
        private readonly SeatMark _mark = new SeatMark(36f);
        private readonly Words _name = new Words("");

        public HeadTag()
        {
            AddToClassList("head");
            _name.style.whiteSpace = WhiteSpace.NoWrap;
            Add(_mark);
            Add(_name);
        }

        public void Show(int seat, string name, Vector2 at)
        {
            _mark.Show(seat);
            _name.text = name;
            (style.left, style.top) = (at.x, at.y);
        }
    }
}
