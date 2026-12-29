using NotMyBag.Client;
using UnityEngine;
using UnityEngine.Scripting;

namespace NotMyBag.Match
{
    /// <summary>Sliding doors that disappear into the wall, moved by what the host says.</summary>
    [StartsWithGame, Preserve]
    public sealed class Doors : MonoBehaviour
    {
        private const float Thickness = 0.06f, MetresPerSecond = 4.5f;

        private readonly GameObject[] _panels = new GameObject[TrainPlan.Doorways.Count];
        private Train _train;
        private readonly float[] _open = new float[TrainPlan.Doorways.Count];       // how far into the wall, in metres

        /// <summary>True when the door is closed and stops the player of this window.</summary>
        public bool Blocks(int doorway) => _panels[doorway] != null && _panels[doorway].GetComponent<Collider>().enabled;

        private void Start()
        {
            _train = FindAnyObjectByType<Train>();
            for (var i = 0; i < _panels.Length; i++)
            {
                var d = TrainPlan.Doorways[i];
                _open[i] = TrainPlan.DoorWidth;
                if (!d.HasDoor) continue;
                float dx = d.WallAlongX ? TrainPlan.DoorWidth / 2 : Thickness / 2, dz = d.WallAlongX ? Thickness / 2 : TrainPlan.DoorWidth / 2;
                _panels[i] = _train.Add("Door", new Box(d.X - dx, 0, d.Z - dz, d.X + dx, TrainPlan.DoorHeight, d.Z + dz), new Color(0.35f, 0.22f, 0.12f));
                _panels[i].GetComponent<Collider>().enabled = false;
            }
        }

        private void Update()
        {
            var shut = 0;
            for (var i = 0; i < _panels.Length; i++)
            {
                if (_panels[i] == null) continue;
                var closed = (PlayerLink.View.ClosedDoors >> i & 1) != 0;
                _open[i] = Mathf.MoveTowards(_open[i], closed ? 0f : TrainPlan.DoorWidth, MetresPerSecond * Time.deltaTime);
                if (_open[i] == 0f) shut |= 1 << i;
                var d = TrainPlan.Doorways[i];
                var along = d.WallAlongX ? Vector3.right : Vector3.forward;
                _panels[i].transform.localPosition = new Vector3(d.X, TrainPlan.DoorHeight / 2, d.Z) + along * _open[i];
                // A door that closes on somebody lets them walk out first.
                var hits = _panels[i].GetComponent<Collider>();
                hits.enabled = closed && (hits.enabled || !IsInTheWay(d));
            }
            _train.Lights.ClosedDoors = shut;
        }

        private static bool IsInTheWay(Doorway d)
        {
            if (Walker.Mine == null) return false;
            var at = Walker.Mine.transform.position;
            float across = d.WallAlongX ? at.z - d.Z : at.x - d.X, along = d.WallAlongX ? at.x - d.X : at.z - d.Z;
            return Mathf.Abs(across) < Walker.Radius + Thickness && Mathf.Abs(along) < TrainPlan.DoorWidth / 2 + Walker.Radius;
        }
    }
}
