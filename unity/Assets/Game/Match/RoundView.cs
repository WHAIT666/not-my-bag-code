using NotMyBag.Client;
using UnityEngine;
using UnityEngine.Scripting;

namespace NotMyBag.Match
{
    /// <summary>Shows where the round is: puts the player next to their bag, holds them still, and darkens the tunnel.</summary>
    [StartsWithGame, Preserve]
    public sealed class RoundView : MonoBehaviour
    {
        private const float FromBag = 0.95f, LookDown = 30f;

        private Outside _outside;
        private Lights _lights;
        private int _deal;
        private bool _playing;

        private void Start()
        {
            _outside = GetComponent<Outside>();
            _lights = FindAnyObjectByType<Lights>();
        }

        private void Update()
        {
            var view = PlayerLink.View;
            var me = Walker.Mine;
            Walker.Frozen = view.Phase == Phase.Boarding || view.Phase == Phase.Braked || view.Phase == Phase.Final;
            _outside.Dark = view.IsDark;
            _lights.Warned = view.IsTunnelNear || view.IsDark;
            _outside.Still = Walker.Frozen;
            _outside.Go(view.Night, view.Station);
            if (me == null)
            {
                (_deal, _playing) = (0, false);
                return;
            }
            if (_deal != view.Deal && me.Seat >= 0)
            {
                _deal = view.Deal;
                // Everybody goes to their own bag at once.
                if (view.Phase == Phase.Boarding) Effects.Cut();
                if (view.MyItem != PlayerView.None && me.Seat < view.Bags.Count)
                {
                    var (x, z) = TrainPlan.BagPlace(view.Bags[me.Seat].Room, view.Bags[me.Seat].Place);
                    me.PlaceAt(x, z - FromBag, 0f, LookDown);
                    // Out of the menu when the match starts, whoever started it. Later, somebody who went back to the menu stays there.
                    if (view.Phase == Phase.Boarding && (!_playing || view.Station == 1)) Walker.HasMouse = true;
                    _playing = view.Phase == Phase.Boarding;
                }
            }
        }
    }
}
