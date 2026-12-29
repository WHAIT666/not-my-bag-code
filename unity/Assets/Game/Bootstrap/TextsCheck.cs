using System;
using System.Collections;
using System.IO;
using System.Linq;
using NotMyBag.Client;
using NotMyBag.Host;
using NotMyBag.Match;
using NotMyBag.Net;
using NotMyBag.Rules;
using NotMyBag.Text;
using UnityEngine;
using UnityEngine.Scripting;
using Front = NotMyBag.UI.Front;

namespace NotMyBag.Bootstrap
{
    /// <summary>
    /// The phrases are inside the game, and the language changes in the middle of a match. With -batchmode and without
    /// -nographics, it also saves pictures of a real match in each language to the folder "fotos" beside the game, all in one run.
    /// </summary>
    [Check("checkTexts", "texts")]
    [Preserve]
    [DefaultExecutionOrder(1000)]
    public sealed class TextsCheck : MonoBehaviour, ICheck
    {
        private static readonly RulesConfig Short = new RulesConfig
        {
            BoardingMs = 4000, NoticeFromMs = 6000, NoticeToMs = 7000, NoticeToSealMs = 5000, TunnelFromMs = 16000, TunnelToMs = 16500, TunnelMs = 3000,
            BrakeAfterTunnelMs = 500, JourneyMs = 21000, InspectionMs = 3000, DiscussionMs = 5000, VotingMs = 6000, ReplayMs = 5000, Stations = 1
        };

        private int _changes, _pictures;
        private bool _wantsPicture;
        private string _folder;

        public string Problem { get; private set; }
        public string Report { get; private set; } = "";

        private static PlayerView View => PlayerLink.View;

        public IEnumerator Run(string argument)
        {
            Say.Changed += () => _changes++;
            _folder = Path.Combine(Application.dataPath, "..", "fotos");
            var start = Say.Language;
            if (Say.Keys.Count < 100) Problem = $"only {Say.Keys.Count} phrases inside the game";
            foreach (var language in Say.Languages)
            {
                Say.Language = language;
                var missing = Say.Keys.FirstOrDefault(k => Say.Of(k) == k || Say.Of(k).Length == 0);
                if (missing != null) Problem = $"{missing} has no {language}";
            }
            // Accents would be the first to break on the way into the game.
            Expect(Say.Portugal, "A mala de Zoë {bag} está selada", "Falta 1 pessoa ficar pronta");
            Expect(Say.Brazil, "A mala de Zoë {bag} está lacrada", "Falta 1 pessoa ficar pronta");
            Expect(Say.English, "Sealed: Zoë {bag}'s bag", "1 person is not ready yet");
            if (Problem != null) yield break;

            // The screens open only with a graphics card.
            if (SystemInfo.graphicsDeviceType != UnityEngine.Rendering.GraphicsDeviceType.Null) Front.Current.Begin();
            var table = GetComponent<TableHost>();
            table.Config = Short;
            GetComponent<Session>().HostAlone();
            yield return Until(() => Walker.Mine != null && Walker.Mine.Seat >= 0, "the player never appeared");
            yield return Picture("sala");
            table.StartMatch();
            yield return Until(() => View.Phase == Phase.Boarding, "never boarded");
            yield return null;
            yield return Picture("embarque");
            yield return Until(() => View.Phase == Phase.Journey, "the train never left");
            PlayerLink.Mine.Request(Ask.OpenBag, Walker.Mine.Seat);
            yield return Until(() => View.IsBagOpen, "the bag never opened");
            yield return Picture("mala");
            PlayerLink.Mine.Request(Ask.Take, View.MyItem);
            yield return Until(() => View.NoticeBag >= 0, "no notice");
            yield return Picture("aviso");
            yield return Until(() => View.IsSealed, "never sealed");
            yield return Picture("selada");
            yield return Until(() => View.Phase == Phase.Braked, "never braked");
            yield return null;
            yield return Picture("travagem");
            yield return Until(() => View.Stage == Stage.Discussion || View.Stage == Stage.Replay, "no trial");
            if (View.Stage == Stage.Discussion) yield return Picture("discussao");
            yield return Until(() => View.Stage == Stage.Voting || View.Stage == Stage.Replay, "no vote");
            if (View.Stage == Stage.Voting)
            {
                PlayerLink.Mine.Request(Ask.Vote, 1);
                yield return Until(() => View.MyVote >= 0, "the vote did not count");
                yield return Picture("voto");
            }
            yield return Until(() => View.Stage == Stage.Replay, "no replay");
            yield return Picture("repeticao");
            yield return Until(() => View.Phase == Phase.Final, "the match never ended", 60f);
            yield return Picture("fim");
            GetComponent<Session>().Leave();
            Report = $"{Say.Keys.Count} phrases, {Say.Languages.Count} languages, {_changes} changes in one run, {_pictures} pictures, started in {start} with Windows in {TextFiles.WindowsLanguage}";
        }

        private void Expect(string language, string bag, string one)
        {
            Say.Language = language;
            var got = Say.Of("viagem.bag_sealed", ("bag", Say.Of("geral.bag_of", ("person", "Zoë {bag}"))));
            if (got != bag) Problem = $"{language}: {got}";
            got = Say.Of("sala.missing", ("people", 1));
            if (got != one) Problem = $"{language}: {got}";
        }

        /// <summary>The same moment in each language: the picture of the camera, and the screens over it.</summary>
        private IEnumerator Picture(string moment)
        {
            if (Problem != null) yield break;
            foreach (var language in Say.Languages)
            {
                Say.Language = language;
                yield return null;
                if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null) continue;
                Directory.CreateDirectory(_folder);
                var (world, words) = (New(), New());
                (Camera.main.targetTexture, Front.Current.Stage.Target) = (world, words);
                yield return new WaitForSecondsRealtime(0.15f);
                _wantsPicture = true;
                while (_wantsPicture) yield return null;
                var (under, over) = (Read(world), Read(words));
                (Camera.main.targetTexture, Front.Current.Stage.Target) = (null, null);
                Color[] below = under.GetPixels(), above = over.GetPixels();
                // The screens come out already multiplied by how solid they are.
                for (var i = 0; i < below.Length; i++) if (above[i].a > 0f) below[i] = (above[i].linear + below[i].linear * (1f - above[i].a)).gamma;
                under.SetPixels(below);
                File.WriteAllBytes(Path.Combine(_folder, $"{moment}-{language}.png"), under.EncodeToPNG());
                foreach (var one in new UnityEngine.Object[] { under, over, world, words }) Destroy(one);
                _pictures++;
            }
        }

        private static RenderTexture New() => new RenderTexture(1920, 1080, 32, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);

        private static Texture2D Read(RenderTexture from)
        {
            var picture = new Texture2D(from.width, from.height, TextureFormat.RGBA32, false);
            RenderTexture.active = from;
            picture.ReadPixels(new Rect(0, 0, from.width, from.height), 0, 0);
            RenderTexture.active = null;
            return picture;
        }

        private void LateUpdate()
        {
            // The game takes the mouse when a match starts, but the person at this PC keeps theirs.
            if (Cursor.lockState != CursorLockMode.None) (Cursor.lockState, Cursor.visible) = (CursorLockMode.None, true);
            if (!_wantsPicture) return;
            // Without a window nobody asks the camera for a picture. What is outside is only there after its own LateUpdate, until the end of the frame.
            Camera.main.Render();
            _wantsPicture = false;
        }

        private IEnumerator Until(Func<bool> done, string problem, float seconds = 30f)
        {
            if (Problem != null) yield break;
            var end = Time.realtimeSinceStartup + seconds;
            while (!done() && Time.realtimeSinceStartup < end) yield return null;
            if (!done()) Problem = problem;
        }
    }
}
