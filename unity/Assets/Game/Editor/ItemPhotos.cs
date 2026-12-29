using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace NotMyBag.Editor
{
    /// <summary>Pictures of what people carry: the twelve items, the bags and the trays. Opened by tools/objetos.ps1.</summary>
    public static partial class RigPhotos
    {
        static readonly string[] Large = { "bucket", "coal", "clock", "ham", "chicken", "bust" }, Small = { "cheese", "bottle", "inkwell", "alarm", "fish", "frog" };
        // Between the hands of the clip carry_large, from the right one, as in Match/ItemModels.cs.
        static readonly Vector3 Held = new(-.12f, .03f, .04f);

        public static void RunItems()
        {
            var code = 1;
            try
            {
                var args = Environment.GetCommandLineArgs();
                string Arg(string key) => Array.IndexOf(args, key) is var i && i >= 0 ? args[i + 1] : "";
                _folder = Arg("-artPhotos");
                _clips = RigLine.AllClips().ToDictionary(c => c.name);
                var only = Arg("-only").Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries);
                foreach (var (name, take) in new (string, Action)[] { ("objetos", Twelve), ("longe", FarAway), ("malas", SixBags), ("tabuleiro", Trays), ("servico", Pieces) })
                    if (only.Length == 0 || only.Contains(name)) take();
                code = 0;
            }
            catch (Exception e) { Debug.LogException(e); }
            EditorApplication.Exit(code);
        }

        static GameObject Thing(string path, Vector3 at, float yaw = 0, bool stands = false)
        {
            var thing = UnityEngine.Object.Instantiate(Resources.Load<GameObject>("Art/" + path) ?? throw new Exception($"no model called {path}"), at, Quaternion.Euler(0, yaw, 0));
            if (stands) thing.transform.position += Vector3.up * (at.y - thing.GetComponentsInChildren<Renderer>().Min(r => r.bounds.min.y));
            return thing;
        }

        static void Twelve()
        {
            foreach (var (name, turn) in new[] { ("objetos-lado-a-lado", 0f), ("objetos-34", -35f) })
            {
                Stage(new Vector3(0, .4f, 0), 1.5f);
                ArtPhoto.Slab(new Vector3(0, .09f, -.42f), new Vector3(3.4f, .18f, .5f), "wood_walnut");
                for (var i = 0; i < 6; i++)
                {
                    Thing("Items/" + Large[i], new Vector3(1.25f - i * .5f, .18f, -.40f), turn, true);
                    Thing("Items/" + Small[i], new Vector3(.75f - i * .3f, 0, .22f), turn, true);
                }
                Look(new Vector3(0, 1.0f, 4.6f), new Vector3(0, .29f, -.1f), 20);
                Save(Shoot(2800, 1100), name);
                if (turn != 0) continue;
                for (var k = 0; k < 2; k++)
                {
                    Look(new Vector3(.75f - k * 1.5f, .9f, 3.2f), new Vector3(.75f - k * 1.5f, .30f, -.2f), 20);
                    Save(Shoot(1800, 1200), "objetos-perto-" + (k + 1));
                }
            }
        }

        /// <summary>The six large ones in people's hands, 12 m from the game's camera.</summary>
        static void FarAway()
        {
            foreach (var black in new[] { false, true })
            foreach (var (wide, high) in new[] { (1920, 1080), (1280, 720) })
            {
                Stage(new Vector3(0, .9f, 0), 2.4f, !black);
                for (var i = 0; i < 6; i++)
                {
                    var puppet = Put("puppet_" + Passengers[i % 4], i, new Vector3(2.6f - i * 1.04f, 0, 0), 0, "carry_large");
                    var item = Thing("Items/" + Large[i], Vector3.zero);
                    item.transform.SetParent(puppet.GetComponentsInChildren<Transform>().First(t => t.name == "Prop.R"), false);
                    item.transform.localPosition = Held;
                    if (black) foreach (var part in item.GetComponentsInChildren<Renderer>()) part.sharedMaterials = part.sharedMaterials.Select(_ => new Material(Shader.Find("Universal Render Pipeline/Unlit")) { color = Color.black }).ToArray();
                    if (black) foreach (var skin in puppet.GetComponentsInChildren<SkinnedMeshRenderer>()) skin.enabled = false;
                }
                Look(new Vector3(0, 1.58f, 12), new Vector3(0, 1.1f, 0), 70);
                var seen = Shoot(wide, high);
                var (w, h, times) = (high * 400 / 1080, high * 120 / 1080, 6480 / high);
                Save(Crop(seen, (wide - w) / 2, high / 2 - h / 2, w, h, times), $"grandes-12m-{high}{(black ? "-silhueta" : "")}");
                if (black || high < 1080) continue;
                for (var k = 0; k < 2; k++)
                {
                    Look(new Vector3(1.56f - k * 3.12f, 1.35f, 5.4f), new Vector3(1.56f - k * 3.12f, .92f, 0), 24);
                    Save(Shoot(2000, 1300), "grandes-nas-maos-" + (k + 1));
                }
            }
        }

        static void SixBags()
        {
            foreach (var open in new[] { false, true })
            {
                Stage(new Vector3(0, .3f, 0), 1.6f);
                for (var i = 0; i < 6; i++)
                {
                    var bag = Thing("Bags/bag_" + i, new Vector3(.95f - i % 3 * .95f, i / 3 == 0 ? .55f : 0, i / 3 == 0 ? -.65f : .25f), -14);
                    if (i < 3) ArtPhoto.Slab(bag.transform.position + new Vector3(0, -.275f, 0), new Vector3(.96f, .55f, .55f), "wood_dark");
                    var marked = i is 1 or 4;
                    foreach (var part in bag.GetComponentsInChildren<Transform>(true)) if (part.name.StartsWith("chalk")) part.gameObject.SetActive(marked && !open);
                    if (open) bag.transform.Find("lid").localRotation = Quaternion.Euler(-75, 0, 0);
                }
                Look(new Vector3(0, 2.1f, 4.6f), new Vector3(0, open ? .58f : .45f, -.1f), 32);
                Save(Shoot(2400, 1500), open ? "malas-abertas" : "malas-fechadas");
                if (open) continue;
                Look(new Vector3(0, 1.58f, 8), new Vector3(0, .8f, 0), 70);
                Save(Crop(Shoot(1920, 1080), 960 - 200, 540 - 130, 400, 180, 4), "malas-8m");
                Look(new Vector3(-.1f, 1.2f, 2.3f), new Vector3(0, .15f, .25f), 28);
                Save(Shoot(1800, 1100), "mala-perto");
            }
        }

        static void Pieces()
        {
            Stage(new Vector3(0, .4f, 0), 1.5f);
            for (var i = 0; i < 6; i++) Thing("Service/napkin_" + i, new Vector3(.62f - i * .2f, 0, .62f), -10 + i * 4).transform.Find("shelf").gameObject.SetActive(false);
            Thing("Service/passenger_hand", new Vector3(1.05f, .55f, -.4f), -25);
            Thing("Service/bell_lamp", new Vector3(.62f, .5f, -.4f), -25);
            Thing("Service/sheet_heap", new Vector3(.05f, .4f, -.45f), -12);
            ArtPhoto.Slab(new Vector3(.05f, .2f, -.45f), new Vector3(.6f, .4f, .35f), "paint_green");
            foreach (var (x, id) in new[] { (-.55f, "clock"), (-1.05f, "ham") })
            {
                var stand = Thing("Service/evidence_stand", new Vector3(x, 0, -.35f), 14);
                foreach (Transform part in stand.transform) if (part.name.StartsWith("for_")) part.gameObject.SetActive(part.name == "for_" + id);
                Thing("Items/" + id, new Vector3(x, .045f, -.35f), 14, true);
            }
            Thing("Service/soup", new Vector3(-.75f, 0, .62f), 0);
            Look(new Vector3(0, 1.3f, 4.2f), new Vector3(0, .32f, 0), 32);
            Save(Shoot(2400, 1300), "servico");
        }

        static void Trays()
        {
            Stage(new Vector3(0, 1, 0), 1.5f);
            foreach (var (x, lift, on) in new[] { (1.1f, 0f, (string)null), (0f, .3f, "soup"), (-1.1f, .3f, "ham") })
            {
                var puppet = Put("puppet_" + Passengers[x > 0 ? 1 : x < 0 ? 0 : 3], x > 0 ? 1 : x < 0 ? 0 : 3, new Vector3(x, 0, 0), 0, "carry_tray");
                var tray = Thing("Service/tray_cloche", Vector3.zero);
                tray.transform.SetParent(puppet.GetComponentsInChildren<Transform>().First(t => t.name == "Tray"), false);
                if (lift > 0) tray.transform.Find("lid").SetLocalPositionAndRotation(new Vector3(.40f, .20f, 0), Quaternion.Euler(0, 0, -38));
                if (on == null) continue;
                var thing = Thing(on == "soup" ? "Service/soup" : "Items/" + on, Vector3.zero);
                thing.transform.SetParent(tray.transform, false);
                if (on != "soup") thing.transform.SetLocalPositionAndRotation(new Vector3(0, .09f, 0), Quaternion.Euler(-90, 90, 0));
            }
            Look(new Vector3(0, 1.45f, 4.6f), new Vector3(0, 1.0f, 0), 26);
            Save(Shoot(2200, 1400), "tabuleiros");
        }
    }
}
