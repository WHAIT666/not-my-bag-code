using System;
using System.Collections;
using System.Linq;
using NotMyBag.Client;
using NotMyBag.Host;
using NotMyBag.Match;
using NotMyBag.Rules;
using UnityEngine;
using UnityEngine.UIElements;
using Cursor = UnityEngine.Cursor;

namespace NotMyBag.Bootstrap
{
    /// <summary>The camera of a film, after every other one has had its say.</summary>
    [DefaultExecutionOrder(5000)]
    public sealed class FilmCamera : MonoBehaviour
    {
        /// <summary>Where it stands, what it looks at and its lens in degrees, or null for the eyes of the game.</summary>
        public Func<(Vector3 At, Vector3 To, float Lens)> Shot { get; set; }
        private bool _was;

        private void LateUpdate()
        {
            if (Shot == null)
            {
                if (_was) Camera.main.fieldOfView = Settings.Now.FieldOfView;
                _was = false;
                return;
            }
            _was = true;
            var (at, to, lens) = Shot();
            Camera.main.transform.SetPositionAndRotation(at, Quaternion.LookRotation(to - at));
            Camera.main.fieldOfView = lens;
        }
    }

    public sealed partial class Tour
    {
        private const int Victim = 1, MostTakes = 40;
        private FilmCamera _film;
        private float _start;

        /// <summary>
        /// The hen goes into the bag of somebody else, the inspector finds it there, and they pay for it. Bags are drawn as always, so it is played
        /// again until the inspector picks that one. Only the votes are staged. Each shot leaves its name and time in the log, for the cutting.
        /// </summary>
        public IEnumerator Film()
        {
            yield return Begin();
            _film = gameObject.AddComponent<FilmCamera>();
            Walker.HasMouse = true;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            Mark();
            _start = Time.unscaledTime;
            for (var take = 1; take <= MostTakes; take++)
            {
                Note($"take {take}");
                var told = false;
                yield return Take(done => told = done);
                Eyes();
                if (!told) continue;
                Note("THE TAKE");
                break;
            }
            yield return new WaitForSeconds(2f);
            Application.Quit();
        }

        private void Note(string shot) => Debug.Log($"[film] {Time.unscaledTime - _start:F2} {shot}");

        private void Eyes()
        {
            _film.Shot = null;
            if (View.Phase != Phase.Braked) Walker.Watching = null;
            Words(true);
        }

        private void From(Func<(Vector3, Vector3, float)> shot)
        {
            _film.Shot = shot;
            // Their own body only shows for a camera that is not theirs.
            var (at, to, _) = shot();
            if (View.Phase != Phase.Braked) Walker.Watching = new Pose(at, Quaternion.LookRotation(to - at));
            Words(false);
        }

        private static void Words(bool shown) => UI.Front.Current.Stage.GetComponent<UIDocument>().rootVisualElement.style.display = shown ? DisplayStyle.Flex : DisplayStyle.None;

        private IEnumerator Take(Action<bool> end)
        {
            for (var deal = 0; deal < 500 && (deal == 0 || ItemKinds.All[View.MyItem].Id != "chicken" || View.Special != Special.None); deal++)
            {
                var before = View.Deal;
                GetComponent<TableHost>().StartMatch();
                yield return Until(() => View.Phase == Phase.Boarding && View.Deal != before && View.MyItem >= 0, 5f);
            }
            var hen = View.MyItem;
            _goal = new Vector2(Me.transform.position.x, Me.transform.position.z);
            (_yaw, _pitch) = (0f, 30f);
            Look(0f, 30f);
            Note("this is yours");
            yield return Until(() => View.Phase == Phase.Journey, 15f);
            yield return Open(0);
            Note("take the hen");
            PlayerLink.Mine.Request(Ask.Take, hen);
            yield return new WaitForSeconds(1.2f);
            PlayerLink.Mine.Request(Ask.CloseBag);

            // Down the corridor, seen from ahead.
            var (bx, bz) = TrainPlan.BagPlace(View.Bags[Victim].Room, View.Bags[Victim].Place);
            var hall = TrainPlan.CorridorWidth / 2;
            var from = bx > TrainPlan.Length / 2 ? bx - 6f : bx + 6f;
            yield return GoTo(from, hall);
            var way = Mathf.Sign(bx - from);
            From(() => (Me.transform.position + new Vector3(way * 2.1f, 1.45f, 0.25f), Me.transform.position + Vector3.up * 1.2f, 50f));
            Note("corridor");
            yield return GoTo(bx - way * 0.6f, hall);
            Eyes();
            yield return GoToBag(Victim);
            yield return Open(Victim);
            Note("into the bag");
            PlayerLink.Mine.Request(Ask.Put);
            yield return new WaitForSeconds(1.6f);
            PlayerLink.Mine.Request(Ask.CloseBag);
            yield return new WaitForSeconds(0.6f);

            // From the floor beside the bag, while the one who did it walks out.
            var side = TrainPlan.RoomAt(bx + 1.1f, bz - 0.3f) == TrainPlan.RoomAt(bx, bz) ? 1f : -1f;
            var last = Me.transform.position;
            From(() => { last = Vector3.Lerp(last, Me.transform.position, 1f - Mathf.Exp(-6f * Time.deltaTime)); return (new Vector3(bx + side * 0.95f, 0.38f, bz - 0.1f), last + Vector3.up * 0.95f, 55f); });
            Note("walks out");
            // Out by the door, and away along the corridor.
            yield return GoTo(bx - way * 0.6f, hall);
            // The bag, which is not empty.
            From(() => (new Vector3(bx, 0.42f, bz - 1.5f), new Vector3(bx, 0.26f, bz), 35f));
            Note("the bag");
            yield return Until(() => View.NoticeBag >= 0, 40f);
            if (View.NoticeBag != Victim) { end(false); yield break; }
            Eyes();
            Note("the notice");
            yield return GoToBag(Victim);
            yield return Until(() => View.IsSealed, 20f);
            Note("sealed");
            yield return new WaitForSeconds(2.5f);
            yield return GoTo(5.5f, hall);
            Look(120f, 0f);
            yield return Until(() => View.IsDark, 60f);
            Note("tunnel");
            yield return Until(() => View.Phase == Phase.Braked, 60f);
            Note("brake");
            _yaw = 180f;
            Look(180f, 0f);
            yield return Until(() => View.Stage != Stage.Opening, 10f);
            var paid = false;
            for (var trial = 0; trial < View.Trials; trial++)
            {
                yield return Until(() => View.Trial == trial && View.Stage == Stage.Discussion, 10f);
                if (View.TrialKind != hen)
                {
                    var was = View.Trial;
                    while (View.Trial == was && View.Phase == Phase.Braked && View.Stage != Stage.Replay)
                    {
                        GetComponent<TableHost>().Skip();
                        yield return new WaitForSeconds(0.4f);
                    }
                    continue;
                }
                var (victim, mine) = (TrialView.OnBench(Victim), TrialView.OnBench(Me.Seat));
                Words(false);
                Note("trial, wide");
                yield return new WaitForSeconds(4f);
                From(() => (victim + new Vector3(0.15f, 1.32f, -1.9f), victim + new Vector3(0.1f, 1.02f, 0f), 34f));
                Note("trial, the accused");
                yield return new WaitForSeconds(3.2f);
                From(() => (mine + new Vector3(0f, 1.3f, -1.8f), mine + Vector3.up * 1.12f, 30f));
                Note("trial, the guilty one");
                yield return new WaitForSeconds(0.5f);
                PlayerLink.Mine.Request(Ask.Say, Saying.Pack(Phrase.NotMine));
                yield return new WaitForSeconds(3f);
                Eyes();
                Note("trial, words");
                yield return Until(() => View.Stage == Stage.Voting, 20f);
                yield return new WaitForSeconds(1.2f);
                PlayerLink.Mine.Request(Ask.Vote, Victim);
                Note("vote");
                // Staged: the others would vote for whoever they saw with a hen in their arms.
                yield return Until(() =>
                {
                    foreach (var seat in TrialView.Seats().Where(s => s != Victim && s != Me.Seat)) GetComponent<TableHost>().VoteAs(seat, Victim);
                    return View.Verdicts.Any(v => v.Kind == hen);
                }, 10f);
                Note("verdict");
                paid = View.Verdicts.First(v => v.Kind == hen).Convicted == Victim;
                yield return new WaitForSeconds(3.2f);
                if (paid) continue;
                end(false);
                yield break;
            }
            yield return Until(() => View.Stage == Stage.Replay, 20f);
            Note("the truth");
            yield return Until(() => View.Phase == Phase.Boarding, 40f);
            Note("coins");
            yield return new WaitForSeconds(4f);
            end(paid);
        }
    }
}
