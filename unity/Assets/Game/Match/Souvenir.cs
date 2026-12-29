using System.Collections.Generic;
using System.Linq;
using NotMyBag.Client;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Scripting;

namespace NotMyBag.Match
{
    /// <summary>
    /// Something else on the sideboard of the restaurant at every station, as if somebody on board bought one at each stop. The number of the
    /// night chooses it, as it chooses the weather, so it says nothing about the round. Never one of the twelve items.
    /// </summary>
    [StartsWithGame, Preserve]
    public sealed class Souvenir : MonoBehaviour
    {
        private const float Wide = 0.3f, High = 0.33f;
        // More than the stations of a match, so that none comes twice.
        private static readonly (string Path, float Yaw)[] All =
        {
            ("Outside/church", 18f), ("Furniture/birdcage", 0f), ("Outside/station_clock", -14f), ("Outside/house_a", -20f), ("Furniture/portrait", 12f), ("Outside/tree_pine_a", 0f)
        };

        private GameObject _shown;
        private Transform _spot;
        private int _which = -1;
        private readonly List<Material> _own = new List<Material>();

        /// <summary>For the checks.</summary>
        public static string Of(int night, int station) => All[(night + station) % All.Length].Path;

        private void Update()
        {
            var view = PlayerLink.View;
            var which = (view.Night + view.Station) % All.Length;
            if (_which == which) return;
            if (_spot == null) _spot = FindObjectsByType<Transform>().FirstOrDefault(t => t.name == "spot" && t.parent != null && t.parent.name.StartsWith("sideboard"));
            if (_spot == null) return;
            _which = which;
            if (_shown != null) Destroy(_shown);
            // They do not go away with it.
            foreach (var material in _own) Destroy(material);
            _own.Clear();
            _shown = ItemModels.Make(All[which].Path, false);
            if (_shown == null) return;
            var box = ItemModels.BoundsOf(_shown);
            var size = Mathf.Min(Wide / Mathf.Max(box.size.x, box.size.z), High / box.size.y);
            _shown.transform.localScale = Vector3.one * size;
            _shown.transform.rotation = _spot.rotation * Quaternion.Euler(0f, All[which].Yaw, 0f);
            box = ItemModels.BoundsOf(_shown);
            _shown.transform.position += _spot.position - new Vector3(box.center.x, box.min.y, box.center.z);
            Lights.Put(_shown, TrainPlan.Restaurant);
            foreach (var part in _shown.GetComponentsInChildren<Renderer>())
            {
                part.shadowCastingMode = ShadowCastingMode.On;
                // The windows of a house shine out there. A small one in here must be dark in a tunnel.
                foreach (var material in part.materials)
                {
                    material.SetColor("_EmissionColor", Color.black);
                    _own.Add(material);
                }
            }
        }
    }
}
