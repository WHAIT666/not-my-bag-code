using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NotMyBag.Client;
using NotMyBag.Host;
using NotMyBag.Match;
using NotMyBag.Net;
using NotMyBag.Rules;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.Scripting;

namespace NotMyBag.Bootstrap
{
    /// <summary>
    /// The light stays in its room, there are never too many shadows, lamps never flash, and the tunnel is black.
    /// Without a graphics card it checks only what needs no picture. With one it looks at the pixels: tools/fotos.ps1.
    /// </summary>
    [Check("checkLight", "light")]
    [Preserve]
    public sealed class LightCheck : MonoBehaviour, ICheck
    {
        private const float WalkSeconds = 8f;

        private static readonly RulesConfig Short = new RulesConfig
        {
            BoardingMs = 3000, NoticeFromMs = 3000, NoticeToMs = 4000, NoticeToSealMs = 3000, TunnelFromMs = 13000, TunnelToMs = 13500, TunnelMs = 2000,
            BrakeAfterTunnelMs = 500, JourneyMs = 17500, InspectionMs = 1500, DiscussionMs = 700, VotingMs = 6000, ReplayMs = 1000, Stations = 2
        };

        private Lights _lights;
        private LightShots _shots;

        public string Problem { get; private set; }
        public string Report { get; private set; } = "";

        private static PlayerView View => PlayerLink.View;
        private static Walker Me => Walker.Mine;

        public IEnumerator Run(string argument)
        {
            GetComponent<TableHost>().DealAtOnce = true;
            GetComponent<TableHost>().Config = Short;
            GetComponent<Session>().Host(false, 6);
            yield return Until(() => Me != null && Me.Seat >= 0 && View.Bags.Count > 0, "the player never appeared");
            if (Problem != null) yield break;
            _lights = FindAnyObjectByType<Lights>();
            GetComponent<RoundView>().enabled = false;
            yield return null;
            Layers();
            // The check itself has to notice what was forgotten.
            var forgotten = GameObject.CreatePrimitive(PrimitiveType.Cube);
            if (Unlit() != 1) Fail("something without a room was not noticed");
            Destroy(forgotten);
            Flashes();
            yield return Limit();
            if (Problem != null || SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null) yield break;

            var args = Environment.GetCommandLineArgs();
            var folder = Array.IndexOf(args, "-photos");
            _shots = new LightShots(folder < 0 ? null : args[folder + 1]);
            QualitySettings.vSyncCount = 0;
            Report += $", {SystemInfo.graphicsDeviceName} {Screen.width}x{Screen.height}";
            yield return Places();
            yield return OneLamp();
            yield return Tunnel();
            yield return Trial();
            Debug.Log("[light] " + Report);
        }

        // URP drops a layer without a name and says nothing, and what has no layer of ours is never lit.
        private void Layers()
        {
            var all = Enumerable.Range(-1, TrainPlan.Rooms.Count + 1).Aggregate(0u, (bits, room) => bits | LightZones.Of(room));
            if ((RenderingLayerMask.GetDefinedRenderingLayersCombinedMaskValue() & all) != all) Fail("a layer has no name");
            // The black of the tunnel reads it.
            for (var i = 0; i < QualitySettings.count; i++)
                if (QualitySettings.GetRenderPipelineAssetAt(i) is UniversalRenderPipelineAsset asset && !asset.supportsCameraDepthTexture) Fail($"{QualitySettings.names[i]} has no depth texture");
            if (Unlit() > 0) Fail($"{Unlit()} things have no room");
        }

        private static int Unlit()
        {
            var all = Enumerable.Range(-1, TrainPlan.Rooms.Count + 1).Aggregate(0u, (bits, room) => bits | LightZones.Of(room));
            var without = FindObjectsByType<Renderer>().Where(part => (part.renderingLayerMask & all) == 0 || (part.renderingLayerMask & ~all) != 0).ToList();
            foreach (var part in without) Debug.Log($"[light] no room: {part.name} at {part.transform.position}");
            return without.Count;
        }

        // Two opposite changes of a tenth or more are a flash. docs/DESENHO.md allows three in a second, also in a noisy room when a tunnel is near.
        private void Flashes()
        {
            var most = 0;
            for (var room = 0; room < TrainPlan.Rooms.Count; room++)
            {
                var turns = new Queue<float>();
                float turn = 1f, now = 1f, waves = 0f;
                var rising = false;
                for (var i = 0; i < 60 * 600; i++)
                {
                    var since = i / 60f % 4.7f;
                    if (since >= Lights.BlinkSeconds) waves += 1f / 60f;
                    var next = Lights.Shake(room, 20, waves) * Lights.Blink(since);
                    // The last extreme moves on while the light goes the same way.
                    if (rising ? next > turn : next < turn) turn = next;
                    else if (Mathf.Abs(next - turn) >= 0.1f)
                    {
                        (rising, turn) = (!rising, next);
                        turns.Enqueue(i / 60f);
                    }
                    while (turns.Count > 0 && turns.Peek() < i / 60f - 1f) turns.Dequeue();
                    most = Mathf.Max(most, turns.Count / 2);
                    if (since >= Lights.BlinkSeconds) now = Mathf.Min(now, next);
                }
                if (now > 0.6f) Fail("the lamps of a noisy room hardly shake");
            }
            if (most > 3) Fail($"{most} flashes in a second");
            Report += $"{most} flashes in a second";
        }

        private IEnumerator Limit()
        {
            if (Problem != null) yield break;
            var most = 0;
            for (var began = Time.time; Time.time - began < WalkSeconds;)
            {
                // The whole train and back, faster than anybody runs.
                var x = Mathf.PingPong((Time.time - began) / WalkSeconds * 2f, 1f) * (TrainPlan.Length - 1f) + 0.5f;
                LightShots.Look(new Vector3(x, 1.58f, 1f), 90f, 0f);
                yield return null;
                var shadows = FindObjectsByType<Light>().Count(l => l.isActiveAndEnabled && l.shadows != LightShadows.None);
                most = Mathf.Max(most, shadows);
                if (shadows > LightZones.MaxShadows) Fail($"{shadows} lights with shadows");
            }
            if (most < LightZones.MaxShadows) Fail($"only {most} lights with shadows");
            Report += $", at most {most} lights with shadows";
        }

        private IEnumerator Places()
        {
            // Somebody between two lamps, almost ten metres from the first picture.
            Me.PlaceAt(10f, 1.2f, 270f, 0f);
            foreach (var (name, from, yaw, pitch) in LightShots.Places)
            {
                LightShots.Look(from, yaw, pitch);
                yield return _shots.Take(name, name != "corredor" ? null : pixels =>
                {
                    var (body, wall) = (Scarf(pixels, Body.Of(Me).Bone("Neck").position, 0), Around(pixels, new Vector3(10.94f, 2.4f, 1.2f), 6));
                    Report += $", somebody at 9.5 m {body}";
                    // The first seat is blue.
                    if (body.b < 60 || body.b < body.r + 30) Fail($"nobody would know who that is at 9.5 m: {body}, in front of {wall}");
                });
                yield return LightShots.Measure(ms => Report += $", {name} {ms:F2} ms");
            }
            // With no shadows at all, as on a slow PC.
            _lights.ShadowLimit = 0;
            LightShots.Look(LightShots.Places[0].From, LightShots.Places[0].Yaw, LightShots.Places[0].Pitch);
            yield return _shots.Take("corredor-sem-sombras", _ => ShadowsAre(0));
            yield return LightShots.Measure(ms => Report += $", corredor without shadows {ms:F2} ms");
            _lights.ShadowLimit = LightZones.MaxShadows;

            // Every scarf at the end of the corridor, on the real people, and a suitcase with real leather and brass.
            Me.PlaceAt(TrainPlan.Rooms[TrainPlan.Bunks].CentreX, 3f, 0f, 0f);
            var suitcase = Instantiate(Resources.Load<GameObject>("Art/suitcase"), new Vector3(3f, 0f, 1f), Quaternion.Euler(0f, 60f, 0f));
            Lights.Put(suitcase, TrainPlan.CorridorA);
            LightShots.Look(LightShots.Places[0].From, 88f, 3f);
            var seen = new List<Color32>();
            for (var first = 0; first < 6; first += 3)
            {
                var start = first;
                var dolls = Enumerable.Range(0, 3).Select(i =>
                {
                    var place = new GameObject("Somebody").transform;
                    place.SetPositionAndRotation(new Vector3(10f, 0f, 0.4f + 0.6f * i), Quaternion.Euler(0f, 270f, 0f));
                    var doll = Puppet.Create(Puppet.Passengers[(first + i) % Puppet.Passengers.Length], place, first + i);
                    Lights.Put(place.gameObject, TrainPlan.CorridorA);
                    doll.Show(new PuppetState(), 0.02f);
                    return doll;
                }).ToList();
                yield return _shots.Take($"cores-ao-fundo-{first / 3 + 1}", pixels => seen.AddRange(dolls.Select((d, i) => Scarf(pixels, d.Bone("Neck").position, start + i))));
                foreach (var doll in dolls) Destroy(doll.transform.parent.gameObject);
            }
            var closest = Enumerable.Range(0, 36).Where(i => i / 6 < i % 6).Min(i => Vector3.Distance(Rgb(seen[i / 6]), Rgb(seen[i % 6])));
            Report += $", six people at 9.5 m {string.Join(" ", seen.Select(c => ColorUtility.ToHtmlStringRGB(c)))}, the closest two {closest:F0} apart";
            if (closest < 35f) Fail($"two of the six look the same at the end of the corridor: {closest:F0}");
            LightShots.Look(new Vector3(2.1f, 1.2f, 0.7f), 70f, 40f);
            yield return _shots.Take("mala");
            Destroy(suitcase);
            yield return Hands();
        }

        // With a limit, at least the lamp that is looked at. Without, none at all, not even one that is fading.
        private void ShadowsAre(int limit)
        {
            if (limit == 0 ? _lights.ShadowCount != 0 : _lights.ShadowCount == 0) Fail($"{_lights.ShadowCount} shadows with a limit of {limit}");
        }

        // The scarf of a seat: near the neck, the few pixels whose colour, whatever the light, is most like that of the seat.
        private static Color32 Scarf(Color32[] pixels, Vector3 neck, int seat)
        {
            const int reach = 9, count = 12;
            var at = Camera.main.WorldToViewportPoint(neck);
            var (column, row) = ((int)(at.x * LightShots.Width), (int)(at.y * LightShots.Height));
            var wanted = Rgb(Walker.SeatColour(seat)).normalized;
            var near = new List<Color32>();
            for (var y = -reach; y <= reach / 2; y++)
                for (var x = -reach; x <= reach; x++) near.Add(pixels[(row + y) * LightShots.Width + column + x]);
            var best = near.Where(c => c.r + c.g + c.b > 90).OrderByDescending(c => Vector3.Dot(Rgb(c).normalized, wanted)).Take(count).ToList();
            return new Color32((byte)best.Average(c => c.r), (byte)best.Average(c => c.g), (byte)best.Average(c => c.b), 255);
        }

        private static Vector3 Rgb(Color32 c) => new Vector3(c.r, c.g, c.b);

        // docs/MODELOS.md: stains on hands are proof, so between light and shade there may be at most three to one where hands are.
        private IEnumerator Hands()
        {
            var train = FindAnyObjectByType<Train>();
            foreach (var room in new[] { TrainPlan.CorridorA, TrainPlan.Cabin2, TrainPlan.Restaurant })
            {
                var r = TrainPlan.Rooms[room];
                var sheet = train.Shape("Sheet", PrimitiveType.Cube, new Color(0.5f, 0.5f, 0.5f));
                sheet.transform.position = new Vector3(r.CentreX, 0.95f, r.CentreZ);
                sheet.transform.localScale = new Vector3(r.X1 - r.X0 - 1f, 0.01f, 0.1f);
                sheet.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
                Camera.main.orthographic = true;
                Camera.main.orthographicSize = 3.2f;
                LightShots.Look(new Vector3(r.CentreX, 2.4f, r.CentreZ), 0f, 90f);
                yield return _shots.Take(null, pixels =>
                {
                    var light = Enumerable.Range(0, 41).Select(i => ((Color)Around(pixels, new Vector3(Mathf.Lerp(r.X0 + 0.6f, r.X1 - 0.6f, i / 40f), 0.955f, r.CentreZ), 1)).linear.g).ToList();
                    Report += $", hands in {r.Name} {light.Max() / light.Min():F1} to 1";
                    if (light.Max() > 3f * light.Min()) Fail($"hands in {r.Name}: {light.Max() / light.Min():F1} to 1");
                });
                Camera.main.orthographic = false;
                Destroy(sheet);
            }
        }

        // Only the lamp of cabin 2, and nothing else in the world that gives light. Seen from above, without the ceiling.
        private IEnumerator OneLamp()
        {
            const int lit = TrainPlan.Cabin2;
            var ambient = RenderSettings.ambientLight;
            var night = Camera.main.backgroundColor;
            (RenderSettings.ambientLight, Camera.main.backgroundColor, RenderSettings.reflectionIntensity) = (Color.black, Color.black, 0f);
            var off = FindObjectsByType<Light>().Where(l => l.type == LightType.Directional).Select(l => l.gameObject)
                .Concat(FindObjectsByType<Renderer>().Where(r => r.name == "Ceiling" || r.name == "Roof" || (r.name == "Lamp" && TrainPlan.RoomAt(r.transform.position.x, r.transform.position.z) != lit)).Select(r => r.gameObject)).ToList();
            foreach (var one in off) one.SetActive(false);
            var room = TrainPlan.Rooms[lit];
            Me.PlaceAt(room.CentreX, room.CentreZ + 0.8f, 0f, 0f);
            Camera.main.orthographic = true;
            Camera.main.orthographicSize = 3.2f;
            // The camera chooses the shadows, so it stays over this cabin.
            LightShots.Look(new Vector3(room.CentreX, 9f, TrainPlan.Width / 2f), 0f, 90f);

            var lamp = new Vector3(room.CentreX, TrainPlan.CeilingHeight - 0.12f, room.CentreZ);
            foreach (var shadows in new[] { LightZones.MaxShadows, 0 })
            {
                _lights.ShadowLimit = shadows;
                yield return _shots.Take("um-candeeiro-portas-abertas" + (shadows == 0 ? "-sem-sombras" : ""), pixels => { ShadowsAre(shadows); OnlyHere(pixels, lit, at => shadows > 0 && SeesLamp(at, lamp)); });
                // The same through the door to the corridor, on the wall across it.
                Camera.main.orthographic = false;
                LightShots.Look(new Vector3(room.CentreX, 1.2f, 1.7f), 180f, 10f);
                yield return _shots.Take("um-candeeiro-visto-do-corredor" + (shadows == 0 ? "-sem-sombras" : ""), pixels =>
                {
                    ShadowsAre(shadows);
                    int lit2 = 0, dark = 0;
                    for (var x = room.CentreX - 1.6f; x < room.CentreX + 1.6f; x += 0.05f)
                        for (var y = 0.1f; y < 0.9f; y += 0.05f)
                        {
                            var c = Around(pixels, new Vector3(x, y, 0f), 0);
                            // Dark wood gives little back.
                            if (shadows > 0 && SeesLamp(new Vector3(x, y, 0.02f), lamp)) lit2 += c.r > 4 ? 1 : 0;
                            else if (c.r + c.g + c.b > 0) Fail($"light on the corridor wall at {x:F2} {y:F2}: {c}, limit {shadows}");
                            else dark++;
                        }
                    if (shadows > 0 && lit2 < 50) Fail($"no light went out of the open door: {lit2} points");
                    Report += $", corridor wall {lit2} lit {dark} black";
                });
                Camera.main.orthographic = true;
                LightShots.Look(new Vector3(room.CentreX, 9f, TrainPlan.Width / 2f), 0f, 90f);
            }
            foreach (var door in Enumerable.Range(0, TrainPlan.Doorways.Count).Where(i => TrainPlan.Doorways[i].A == lit || TrainPlan.Doorways[i].B == lit))
            {
                var d = TrainPlan.Doorways[door];
                Me.PlaceAt(d.WallAlongX ? d.X : room.CentreX + Mathf.Sign(d.X - room.CentreX) * 1.1f, d.WallAlongX ? d.Z + 0.7f : d.Z, 0f, 0f);
                yield return new WaitForSeconds(0.3f);
                PlayerLink.Mine.Request(Ask.Door, door);
                yield return Until(() => (View.ClosedDoors >> door & 1) != 0, $"door {door} never closed");
            }
            Me.PlaceAt(room.CentreX, room.CentreZ + 0.8f, 0f, 0f);
            foreach (var shadows in new[] { LightZones.MaxShadows, 0 })
            {
                _lights.ShadowLimit = shadows;
                yield return _shots.Take("um-candeeiro" + (shadows == 0 ? "-sem-sombras" : ""), pixels => { ShadowsAre(shadows); OnlyHere(pixels, lit, _ => false); });
            }

            _lights.ShadowLimit = LightZones.MaxShadows;
            Camera.main.orthographic = false;
            foreach (var one in off) one.SetActive(true);
            (RenderSettings.ambientLight, Camera.main.backgroundColor, RenderSettings.reflectionIntensity) = (ambient, night, 1f);
        }

        /// <summary>The lit room has light, and the others are black, except where they see the lamp through an open door.</summary>
        private void OnlyHere(Color32[] pixels, int lit, Func<Vector3, bool> seesLamp)
        {
            int black = 0, through = 0;
            for (var x = 0.03f; x < 11f; x += 0.05f)
                for (var z = 0.03f; z < TrainPlan.Width; z += 0.05f)
                {
                    var room = TrainPlan.RoomAt(x, z);
                    var at = new Vector3(x, 0f, z);
                    // Under the wall there is no floor to see.
                    if (Mathf.Abs(z - TrainPlan.CorridorWidth) < 0.07f || TrainPlan.Rooms.Any(r => Mathf.Abs(x - r.X0) < 0.07f || Mathf.Abs(x - r.X1) < 0.07f)) continue;
                    var c = Around(pixels, at, 0);
                    if (room == lit) continue;
                    if (seesLamp(at)) through += c.r > 8 ? 1 : 0;
                    else if (c.r + c.g + c.b > 0) Fail($"light at {x:F2} {z:F2}, in {TrainPlan.Rooms[room].Name}: {c}, limit {_lights.ShadowLimit}");
                    else black++;
                }
            var middle = Around(pixels, new Vector3(TrainPlan.Rooms[lit].CentreX - 0.8f, 0f, TrainPlan.Rooms[lit].CentreZ), 3);
            if (middle.r < 80) Fail($"the lit room is {middle}");
            Report += $", one lamp: {black} points of the other rooms black, {through} lit through doors";
        }

        // Allows for the soft edge of a shadow.
        private static bool SeesLamp(Vector3 at, Vector3 lamp)
        {
            const float soft = 0.2f;
            foreach (var step in new[] { Vector3.zero, Vector3.left, Vector3.right, Vector3.forward, Vector3.back })
                if (!TrainPlan.Walls().Any(w => Crosses(w, at + step * soft, lamp))) return true;
            return false;
        }

        private static bool Crosses(Box w, Vector3 from, Vector3 to) =>
            new Bounds(new Vector3(w.X0 + w.X1, w.Y0 + w.Y1, w.Z0 + w.Z1) / 2f, new Vector3(w.X1 - w.X0, w.Y1 - w.Y0, w.Z1 - w.Z0)).IntersectRay(new Ray(from, to - from), out var far) && far < (to - from).magnitude;

        private IEnumerator Tunnel()
        {
            GetComponent<Outside>().Dark = true;
            Me.PlaceAt(3.5f, 1.2f, 270f, 0f);
            LightShots.Look(LightShots.Places[0].From, 88f, 3f);
            yield return _shots.Take("tunel", pixels =>
            {
                var (body, side) = (Around(pixels, new Vector3(3.5f, 1.2f, 1.2f), 10), Around(pixels, new Vector3(3.5f, 1.2f, 0.7f), 4));
                Report += $", tunnel: somebody at 3 m {body} beside {side}";
                if (body.b < 12 || body.b < side.b + 6) Fail("nobody can be seen at 3 m in the tunnel");
            });

            // A lamp far brighter than ours. In the corridor for the picture, and then in the open, where walls do not hide it from the corners.
            var lamp = Instantiate(FindObjectsByType<Renderer>().First(r => r.name == "Lamp" && r.transform.position.x < 2f));
            foreach (var light in lamp.GetComponentsInChildren<Light>()) light.enabled = false;
            // TrainModels hides it inside the glass of its own lamp.
            lamp.enabled = true;
            lamp.material.SetColor("_EmissionColor", Color.white * 100f);
            lamp.transform.localScale = Vector3.one * 0.3f;
            var open = new Vector3(17f, 1.58f, -40f);
            foreach (var (name, from, metres, edge) in new[]
            {
                ("tunel-lampada-a-3-m", LightShots.Places[0].From, 3f, Vector2.zero), ("tunel-lampada-a-8-m", LightShots.Places[0].From, 8f, Vector2.zero),
                (null, open, 3f, Vector2.zero), (null, open, 8f, Vector2.zero), (null, open, 8f, new Vector2(0.97f, 0f)), (null, open, 8f, new Vector2(0.97f, 0.95f)), (null, open, 8f, new Vector2(-0.97f, -0.95f))
            })
            {
                LightShots.Look(from, name == null ? 180f : 90f, 0f);
                // This goes on before the camera moves in the next frame.
                yield return null;
                yield return null;
                var eye = Camera.main;
                var direction = eye.ViewportPointToRay(new Vector3(0.5f + edge.x / 2f, 0.5f + edge.y / 2f, 0f)).direction;
                // Its nearest side is at that distance.
                lamp.transform.position = eye.transform.position + direction * (metres + 0.15f);
                yield return _shots.Take(name, pixels =>
                {
                    var at = Around(pixels, lamp.transform.position, 0);
                    var brightest = name == null ? pixels.Max(p => Mathf.Max(p.r, p.g, p.b)) : at.r;
                    if (metres < 5f ? at.r < 200 : brightest > 0) Fail($"a lamp at {metres} m in the tunnel, {edge} from the middle, is {brightest}");
                });
            }
            Report += ", a lamp at 8 m black";
            Destroy(lamp.gameObject);
            GetComponent<Outside>().Dark = false;
        }

        // A short station with stand-ins, to see the light of the trial and what appears only in a round.
        private IEnumerator Trial()
        {
            Walker.Watching = null;
            GetComponent<RoundView>().enabled = true;
            GetComponent<TableHost>().StartMatch();
            yield return Until(() => View.Phase == Phase.Journey && View.IsDark, "no tunnel", 30f);
            yield return Until(() => View.Stage == Stage.Voting && View.Accused >= 0, "nobody was accused", 30f);
            if (View.Accused < 0) yield break;
            // Its own camera and torch.
            yield return _shots.Take("julgamento");
            Layers();
        }

        /// <summary>The mean colour of the pixels around a place in the world.</summary>
        private static Color32 Around(Color32[] pixels, Vector3 place, int reach)
        {
            var at = Camera.main.WorldToViewportPoint(place);
            int x = Mathf.Clamp((int)(at.x * LightShots.Width), reach, LightShots.Width - 1 - reach), y = Mathf.Clamp((int)(at.y * LightShots.Height), reach, LightShots.Height - 1 - reach);
            var sum = Vector4.zero;
            for (var i = -reach; i <= reach; i++)
                for (var j = -reach; j <= reach; j++) sum += (Vector4)(Color)pixels[(y + j) * LightShots.Width + x + i];
            return (Color)(sum / ((2 * reach + 1) * (2 * reach + 1)));
        }

        private IEnumerator Until(Func<bool> done, string problem, float seconds = 15f)
        {
            for (var end = Time.realtimeSinceStartup + seconds; !done() && Time.realtimeSinceStartup < end;) yield return null;
            if (!done()) Fail(problem);
        }

        private void Fail(string problem)
        {
            if (Problem == null) Problem = problem;
            else Debug.Log($"[light] also: {problem}");
        }
    }
}
