using System.Collections.Generic;
using UnityEngine;

namespace NotMyBag.Client
{
    /// <summary>Builds the grey-box train from TrainPlan. Every window builds its own, so nothing here goes over the network.</summary>
    public sealed class Train : MonoBehaviour
    {
        private const float Slab = 0.05f;

        [SerializeField] private Material _grey;

        // One for each colour. New ones for the bags of every station would stay in memory until the game closes.
        private readonly Dictionary<Color, Material> _materials = new Dictionary<Color, Material>();

        public Lights Lights { get; private set; }
        /// <summary>From 0, off, to 1.</summary>
        public float LampPower { set => Lights.Power = value; }
        public void SetUnrest(int room, int points) => Lights.SetUnrest(room, points);

        private void Awake()
        {
            Lights = gameObject.AddComponent<Lights>();
            Lights.Build(_grey);
            var walls = Coloured(new Color(0.62f, 0.62f, 0.62f));
            foreach (var (box, room) in LightZones.WallFaces()) Add("Wall", box, walls, LightZones.Of(room));
            const float high = TrainPlan.CeilingHeight, around = TrainLayout.WallThickness;
            for (var i = 0; i < TrainPlan.Rooms.Count; i++)
            {
                var room = TrainPlan.Rooms[i];
                Add("Ceiling", new Box(room.X0, high, room.Z0, room.X1, high + Slab, room.Z1), walls, LightZones.Of(i));
                // A floor colour per room, so that people can say where they are.
                Add(room.Name, new Box(room.X0, -Slab, room.Z0, room.X1, 0, room.Z1), Coloured(Color.HSVToRGB(i / (float)TrainPlan.Rooms.Count, 0.45f, 0.55f)), LightZones.Of(i));
            }
            Add("Roof", new Box(-around, high + Slab, -around, TrainPlan.Length + around, high + 2 * Slab, TrainPlan.Width + around), walls, LightZones.Outside);
            Add("Underfloor", new Box(-around, -2 * Slab, -around, TrainPlan.Length + around, -Slab, TrainPlan.Width + around), walls, LightZones.Outside);
        }

        /// <summary>A box that stays in its room.</summary>
        public GameObject Add(string label, Box box, Color colour) =>
            Add(label, box, Coloured(colour), LightZones.At((box.X0 + box.X1) / 2, (box.Y0 + box.Y1) / 2, (box.Z0 + box.Z1) / 2, 0));

        /// <summary>A shape that nobody bumps into. It may move from room to room.</summary>
        public GameObject Shape(string label, PrimitiveType type, Color colour)
        {
            var part = GameObject.CreatePrimitive(type);
            part.name = label;
            Destroy(part.GetComponent<Collider>());
            part.GetComponent<Renderer>().sharedMaterial = Coloured(colour);
            Lights.Follow(part.GetComponent<Renderer>());
            return part;
        }

        private GameObject Add(string label, Box box, Material material, uint layers)
        {
            var part = GameObject.CreatePrimitive(PrimitiveType.Cube);
            part.name = label;
            part.transform.SetParent(transform);
            part.transform.localPosition = new Vector3(box.X0 + box.X1, box.Y0 + box.Y1, box.Z0 + box.Z1) / 2;
            part.transform.localScale = new Vector3(box.X1 - box.X0, box.Y1 - box.Y0, box.Z1 - box.Z0);
            part.GetComponent<Renderer>().sharedMaterial = material;
            part.GetComponent<Renderer>().renderingLayerMask = layers;
            return part;
        }

        private Material Coloured(Color colour)
        {
            if (!_materials.TryGetValue(colour, out var material)) _materials[colour] = material = new Material(_grey) { color = colour };
            return material;
        }
    }
}
