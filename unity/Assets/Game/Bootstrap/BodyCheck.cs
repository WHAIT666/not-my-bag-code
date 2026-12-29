using System;
using System.Collections;
using System.IO;
using System.Linq;
using NotMyBag.Client;
using NotMyBag.Host;
using NotMyBag.Match;
using NotMyBag.Net;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Scripting;

namespace NotMyBag.Bootstrap
{
    /// <summary>Puppets in the built game: they load, their feet hold the floor in every direction, their hands stay in sight, and a real player wears one. With a window it also leaves pictures in the folder "bodies".</summary>
    [Check("checkBody", "bodies")]
    [Preserve]
    public sealed class BodyCheck : MonoBehaviour, ICheck
    {
        private const float Step = 1f / 60f, MostSlide = 0.05f, Touching = 0.012f;

        private GameObject _stage;

        public string Problem { get; private set; }
        public string Report { get; private set; } = "";

        public IEnumerator Run(string argument)
        {
            _stage = new GameObject("Stage");
            _stage.transform.position = new Vector3(0f, 0f, 200f);
            foreach (var character in Puppet.Passengers) Try(character, 1f, 1.7f);
            Try(Puppet.Inspector, Puppet.InspectorScale, 2.1f);
            var worst = 0f;
            foreach (var (speed, crouch) in new[] { (3.5f, 0f), (5.5f, 0f), (1.8f, 1f) })
            foreach (var side in new[] { 0f, 45f, 90f, 180f, 225f })
                worst = Mathf.Max(worst, Slide(speed, crouch, side));
            if (worst > MostSlide) Fail($"the feet slide {worst * 100f:F1} cm");
            Report += $"feet slide {worst * 100f:F1} cm at most; ";
            Gestures();
            yield return Player();
        }

        private void Fail(string what) => Problem = Problem == null ? what : Problem + "; " + what;

        private void Try(string character, float scale, float height)
        {
            var puppet = Puppet.Create(character, _stage.transform, 2, scale);
            puppet.Show(default, Step);
            var skin = puppet.GetComponentsInChildren<SkinnedMeshRenderer>().First(r => r.name == "body");
            var mesh = new Mesh();
            skin.BakeMesh(mesh, true);
            var tall = skin.localToWorldMatrix.MultiplyPoint3x4(mesh.bounds.max).y;
            if (Mathf.Abs(tall - height) > 0.03f) Fail($"{character} is {tall:F2} m tall");
            if (puppet.Bone("Jaw").position.z <= puppet.Bone("Head").position.z) Fail($"{character} looks back");
            if (scale == 1f && puppet.GetComponentsInChildren<Renderer>().Count(r => r.name.StartsWith("badge_")) != 1) Fail($"{character} has not one badge");
            Report += $"{character} {tall:F2} m; ";
            DestroyImmediate(puppet.gameObject);
        }

        /// <summary>How far a sole goes over the floor while it is down, with the body moving to that side.</summary>
        private float Slide(float speed, float crouch, float side)
        {
            var body = new GameObject("Walks").transform;
            body.SetParent(_stage.transform, false);
            var puppet = Puppet.Create(Puppet.Passengers[1], body);
            var way = Quaternion.Euler(0f, side, 0f) * Vector3.forward * speed;
            var state = new PuppetState { Velocity = way, Crouch = crouch };
            var feet = new[] { "Foot.L", "Foot.R" }.Select(puppet.Bone).ToArray();
            var points = new[] { new Vector3(0f, -0.085f, -0.05f), new Vector3(0f, -0.085f, 0.13f) };
            var landed = new Vector3?[4];
            var worst = 0f;
            for (var i = 0; i < 180; i++)
            {
                body.position += way * Step;
                puppet.Show(state, Step);
                if (i < 60) continue;
                for (var k = 0; k < 4; k++)
                {
                    var at = feet[k / 2].TransformPoint(points[k % 2]);
                    if (at.y > Touching) { landed[k] = null; continue; }
                    landed[k] ??= at;
                    worst = Mathf.Max(worst, new Vector2(at.x - landed[k].Value.x, at.z - landed[k].Value.z).magnitude);
                }
            }
            DestroyImmediate(body.gameObject);
            return worst;
        }

        private void Gestures()
        {
            var puppet = Puppet.Create(Puppet.Passengers[3], _stage.transform);
            void Play(PuppetState state, float seconds) { for (var t = 0f; t < seconds; t += Step) puppet.Show(state, Step); }
            var finger = puppet.Bone("Index.R");
            Play(new PuppetState { Hands = PuppetHands.Point, Pitch = -30f }, 1f);
            var way = finger.position - puppet.Bone("UpperArm.R").position;
            if (Vector3.Angle(way, Quaternion.Euler(-30f, 0f, 0f) * Vector3.forward) > 3f) Fail($"the finger points to {way.normalized}");
            Play(default, 1f);
            var rest = finger.position;
            // Somebody busy with a small thing looks the same as somebody who only looks.
            Play(new PuppetState { AtBag = true }, 3f);
            var busy = finger.position;
            Play(new PuppetState { AtBag = true, Stains = 2 }, 1f);
            if ((finger.position - busy).magnitude > 0.001f) Fail("a hand moved at the bag for no reason that others know");
            if (!puppet.transform.Find("stain_paint").gameObject.activeSelf || puppet.transform.Find("stain_ink").gameObject.activeSelf) Fail("the wrong stain shows");
            Play(new PuppetState { AtBag = true, HasLarge = true }, 0.25f);
            if ((finger.position - busy).magnitude < 0.03f) Fail("the hands do not take a large thing out of the bag");
            Play(default, 1.5f);
            if ((finger.position - rest).magnitude > 0.05f) Fail("the hand did not come back to rest");
            puppet.Speak(1f);
            Play(default, 0.2f);
            var open = puppet.Bone("Jaw").localEulerAngles.x;
            if (open < 10f || open > 20f) Fail($"the jaw opened {open} degrees");
            DestroyImmediate(puppet.gameObject);
            Report += "gestures right; ";
        }

        /// <summary>The whole way: a player who walks, seen from outside.</summary>
        private IEnumerator Player()
        {
            GetComponent<TableHost>().DealAtOnce = true;
            GetComponent<Session>().HostAlone();
            var end = Time.realtimeSinceStartup + 20f;
            while (PlayerLink.View.Bags.Count == 0 && Time.realtimeSinceStartup < end) yield return null;
            var me = Walker.Mine;
            if (me == null || Body.Of(me) is not { } body) { Fail("the player has no body"); yield break; }
            var run = false;
            var low = false;
            me.Driver = () => new WalkInput { Yaw = 90f, Move = new Vector2(0f, 1f), Run = run, Crouch = low };
            var z = TrainPlan.CorridorWidth / 2f;
            Walker.Watching = new Pose(new Vector3(9.4f, 1.55f, 0.45f), Quaternion.LookRotation(new Vector3(-3.4f, -0.5f, 0.55f)));
            foreach (var (name, fast, down) in new[] { ("walk", false, false), ("run", true, false), ("crouch", false, true) })
            {
                (run, low) = (fast, down);
                me.PlaceAt(down ? 5.6f : fast ? 2.9f : 4.2f, z, 90f, 0f);
                yield return new WaitForSeconds(0.7f);
                if ((body.Bone("Hips").position - me.transform.position).magnitude > 1.1f) Fail("the body is not where the player is");
                var top = body.Bone("Head").position.y + 0.405f;
                if (down != top < 1.25f) Fail($"{name}: the top of the head is at {top:F2} m");
                yield return Picture(name);
            }
            yield return AtBag(me, body);
            yield return Groups();
            Walker.Watching = null;
            Report += "a player wears one";
        }

        /// <summary>The host says that this player is at a bag, and BodyView turns the body to it, whatever way the player looks.</summary>
        private IEnumerator AtBag(Walker me, Body body)
        {
            var bag = PlayerLink.View.Bags[me.Seat];
            var (x, z) = TrainPlan.BagPlace(bag.Room, bag.Place);
            me.Driver = () => new WalkInput { Yaw = 100f };
            me.PlaceAt(x, z - 0.95f, 100f, 0f);
            Walker.Watching = new Pose(new Vector3(x + 1.5f, 1.35f, z - 1.75f), Quaternion.LookRotation(new Vector3(-1.5f, -0.75f, 1.05f)));
            yield return new WaitForSeconds(0.6f);
            PlayerLink.Mine.Request(Ask.OpenBag, me.Seat);
            yield return new WaitForSeconds(1.3f);
            if (body.Bone("Hips").position.y > 0.6f) Fail("the body does not bend to the bag");
            var front = body.Bone("Root").forward;
            if (Vector3.Angle(front, Vector3.forward) > 10f) Fail($"the body at the bag looks to {front}");
            yield return Picture("bag");
            PlayerLink.Mine.Request(Ask.CloseBag);
            yield return new WaitForSeconds(0.5f);
        }

        /// <summary>For people to look at: four who sit in judgement, and three in the corridor.</summary>
        private IEnumerator Groups()
        {
            if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null) yield break;
            var room = TrainPlan.Rooms[TrainPlan.Restaurant];
            var bench = FurnitureList.All.First(p => p.Model == "trial_bench").Box;
            var z = TrainPlan.CorridorWidth / 2f;
            yield return Group("trial", new Pose(new Vector3(room.CentreX, 1.6f, room.Z0 + 0.15f), Quaternion.Euler(6f, 0f, 0f)), Enumerable.Range(0, 4)
                .Select(i => (new Pose(new Vector3(room.CentreX + (i - 1.5f) * 1.05f, 0f, (bench.Z0 + bench.Z1) / 2f - 0.03f), Quaternion.Euler(0f, 180f, 0f)), new PuppetState { Sits = true, Stains = i == 1 ? 7 : 0, Hands = i == 2 ? PuppetHands.Point : PuppetHands.None })).ToArray());
            yield return Group("corridor", new Pose(new Vector3(1f, 1.58f, z), Quaternion.Euler(4f, 90f, 0f)), new[]
            {
                (new Pose(new Vector3(3.4f, 0f, z + 0.45f), Quaternion.Euler(0f, 290f, 0f)), new PuppetState { Hands = PuppetHands.ShowHands, Stains = 7 }),
                (new Pose(new Vector3(4.4f, 0f, z - 0.4f), Quaternion.Euler(0f, 262f, 0f)), new PuppetState { HasTray = true }),
                (new Pose(new Vector3(6f, 0f, z + 0.1f), Quaternion.Euler(0f, 270f, 0f)), new PuppetState { Velocity = new Vector3(-5.5f, 0f, 0f) })
            });
        }

        private IEnumerator Group(string name, Pose from, (Pose At, PuppetState State)[] people)
        {
            Walker.Watching = from;
            Walker.Mine.PlaceAt(TrainPlan.Length - 1.5f, TrainPlan.CorridorWidth / 2f, 90f, 0f);
            var puppets = people.Select((p, i) => Puppet.Create(Puppet.Passengers[i], new GameObject("Person").transform, i)).ToArray();
            for (var end = Time.time + 1f; Time.time < end;)
            {
                for (var i = 0; i < puppets.Length; i++)
                {
                    puppets[i].transform.parent.SetPositionAndRotation(people[i].At.position, people[i].At.rotation);
                    puppets[i].Show(people[i].State, Time.deltaTime);
                }
                yield return null;
            }
            yield return Picture(name);
            foreach (var puppet in puppets) Destroy(puppet.transform.parent.gameObject);
        }

        private static IEnumerator Picture(string name)
        {
            if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null) yield break;
            var folder = Path.Combine(Application.dataPath, "..", "bodies");
            Directory.CreateDirectory(folder);
            ScreenCapture.CaptureScreenshot(Path.Combine(folder, name + ".png"));
            // It is written at the end of the frame.
            yield return null;
            yield return null;
        }
    }
}
