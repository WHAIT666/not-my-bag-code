using System.Collections.Generic;
using NotMyBag.Client;
using UnityEngine;
using UnityEngine.Rendering;

namespace NotMyBag.Match
{
    /// <summary>A few ribbons of smoke that rise from a place. The shader of the same name moves them.</summary>
    public static class Wisps
    {
        private const int Ribbons = 6, Steps = 24;

        private static Mesh _mesh;
        // One for each look. A new one for every bowl of soup would stay in memory until the game closes.
        private static readonly Dictionary<(Color, Vector4, float), Material> Looks = new Dictionary<(Color, Vector4, float), Material>();

        /// <param name="size">Metres: height, width of a ribbon, how far apart they start, and how far they sway.</param>
        public static GameObject Make(string label, Lights lights, Color colour, Vector4 size, float speed = 1f)
        {
            var wisps = new GameObject(label);
            wisps.AddComponent<MeshFilter>().sharedMesh = _mesh != null ? _mesh : _mesh = NewMesh();
            var part = wisps.AddComponent<MeshRenderer>();
            (part.shadowCastingMode, part.receiveShadows) = (ShadowCastingMode.Off, false);
            if (!Looks.TryGetValue((colour, size, speed), out var look) || look == null)
            {
                Looks[(colour, size, speed)] = look = new Material(Resources.Load<Shader>("Wisps"));
                look.SetColor("_Colour", colour);
                look.SetVector("_Size", size);
                look.SetFloat("_Speed", speed);
            }
            part.sharedMaterial = look;
            // No lamp shines on it, but nothing may stay in the layer that nobody uses: see Lights.
            lights.Follow(part);
            return wisps;
        }

        // Not places but numbers for the shader: which ribbon, how far up, and which side.
        private static Mesh NewMesh()
        {
            var points = new Vector3[Ribbons * (Steps + 1) * 2];
            var corners = new int[Ribbons * Steps * 6];
            for (int r = 0, p = 0, c = 0; r < Ribbons; r++)
                for (var s = 0; s <= Steps; s++, p += 2)
                {
                    (points[p], points[p + 1]) = (new Vector3(r / (float)Ribbons, s / (float)Steps, -1f), new Vector3(r / (float)Ribbons, s / (float)Steps, 1f));
                    if (s == Steps) continue;
                    foreach (var corner in new[] { 0, 2, 1, 1, 2, 3 }) corners[c++] = p + corner;
                }
            return new Mesh { name = "Wisps", vertices = points, triangles = corners, bounds = new Bounds(Vector3.up, new Vector3(3f, 3f, 3f)) };
        }
    }
}
