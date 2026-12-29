using System;
using System.Collections;
using System.IO;
using System.Linq;
using NotMyBag.Client;
using NotMyBag.Text;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.Scripting;
using UnityEngine.UIElements;

namespace NotMyBag.UI
{
    /// <summary>
    /// -checkStage reads the sample screens in every size and text size, proves that Fit finds what is wrong, and goes through them with a simulated keyboard
    /// and controller. -photos needs a window and saves pictures to -photoFolder, all of them or only -photoSize 2560x1080, -textSize 150, -photoScreen menu.
    /// </summary>
    [Check("checkStage", "stage"), Check("photos", "photos"), Preserve]
    public sealed class StageCheck : MonoBehaviour, ICheck
    {
        private const string Sizes = "1280x720,1920x1080,3840x2160,2560x1080,1920x1200", FullSize = "1920x1080", TextSizes = "100,125,150";

        private Stage _stage;
        private Keyboard _keys;
        private Gamepad _pad;

        public string Problem { get; private set; }
        public string Report { get; private set; } = "";

        public IEnumerator Run(string argument)
        {
            // The photos may run while somebody uses this PC.
            AudioListener.volume = 0f;
            _stage = Stage.Open();
            yield return Everything(argument == "photos");
            if (argument != "photos")
            {
                yield return FindsProblems();
                yield return Choose();
            }
            Destroy(_stage.gameObject);
            if (argument != "photos") yield return Menus();
        }

        private IEnumerator Everything(bool photos)
        {
            var folder = Value("-photoFolder") ?? Path.Combine(Application.persistentDataPath, "photos");
            if (photos) Directory.CreateDirectory(folder);
            var (textSize, language) = (Settings.Now.TextSize, Say.Language);
            var seen = 0;
            foreach (var shape in (Value("-photoSize") ?? Sizes).Split(','))
            {
                var (width, height) = (int.Parse(shape.Split('x')[0]), int.Parse(shape.Split('x')[1]));
                var picture = new RenderTexture(width, height, GraphicsFormat.R8G8B8A8_SRGB, GraphicsFormat.D24_UNorm_S8_UInt);
                _stage.Target = picture;
                foreach (var text in (Value("-textSize") ?? TextSizes).Split(',').Select(int.Parse))
                    foreach (var spoken in Say.Languages)
                    {
                        // Every language and letter in one size. In the others, the largest letter in one language.
                        if (shape != FullSize && Value("-photoSize") == null && (text != 150 || spoken != Say.Portugal)) continue;
                        // Not saved: the photos run with the settings of whoever is at this PC.
                        Settings.Now.TextSize = text == 100 ? TextSize.Normal : text == 125 ? TextSize.Large : TextSize.Huge;
                        Say.Language = spoken;
                        foreach (var sample in Samples.All)
                        {
                            if (!sample.Name.StartsWith(Value("-photoScreen") ?? "")) continue;
                            // The keys on the screen follow the last thing touched. Once in the largest letter is enough for a controller.
                            foreach (var pad in shape == FullSize && text == 150 && spoken == Say.Portugal ? new[] { false, true } : new[] { false })
                            {
                                Controls.UsesPad = pad;
                                var screen = sample.Screen();
                                _stage.Show(screen, sample.Behind());
                                yield return Frames(4);
                                foreach (var problem in Fit.Problems(screen)) Fail($"{sample.Name} {shape} {text}% {spoken}{(pad ? " controller" : "")}: {problem}");
                                if (photos) Save(picture, Path.Combine(folder, $"{sample.Name}-{shape}-{text}-{spoken}{(pad ? "-comando" : "")}.png"), sample.Name == "menu");
                                seen++;
                            }
                            Controls.UsesPad = false;
                        }
                    }
                _stage.Target = null;
                picture.Release();
            }
            Settings.Now.TextSize = textSize;
            Say.Language = language;
            Report += $"{seen} screens fit{(photos ? " in " + folder : "")}";
        }

        private void Save(RenderTexture picture, string file, bool hasSky)
        {
            RenderTexture.active = picture;
            var copy = new Texture2D(picture.width, picture.height, GraphicsFormat.R8G8B8A8_SRGB, TextureCreationFlags.None);
            copy.ReadPixels(new Rect(0, 0, picture.width, picture.height), 0, 0);
            RenderTexture.active = null;
            Color32 sky = copy.GetPixel(4, picture.height - 4), night = Look.Night;
            if (hasSky && Mathf.Abs(sky.r - night.r) + Mathf.Abs(sky.g - night.g) + Mathf.Abs(sky.b - night.b) > 6) Fail($"night came out as {sky} in {file}");
            File.WriteAllBytes(file, copy.EncodeToPNG());
            Destroy(copy);
        }

        /// <summary>One thing wrong at a time. A test that never fails proves nothing.</summary>
        private IEnumerator FindsProblems()
        {
            Box With(string text, float width, float y = 0f)
            {
                var box = new Box(Look.Night).At(0f, y, width, 60f);
                box.Column(new Words(text));
                return box;
            }
            var wrong = new (string What, string Expected, Box[] Boxes)[]
            {
                ("nothing", null, new[] { With("Bem", 300f), With("Também", 300f, 60f) }),
                ("a cut text", "needs", new[] { With("Vi Bernardo Martins nas Bagagens", 300f) }),
                ("a long word", "needs", new[] { With("Desembaraçadamente", 150f) }),
                ("two boxes", "is over", new[] { With("Um", 300f), With("Dois", 300f, 40f) }),
                ("a box outside", "leaves the screen", new[] { With("Fora", 300f, 1060f) }),
                ("an unknown sign", "no drawing", new[] { With("\u0378", 300f) })
            };
            foreach (var (what, expected, boxes) in wrong)
            {
                var screen = new VisualElement();
                foreach (var box in boxes) screen.Add(box);
                _stage.Show(screen);
                yield return Frames(4);
                var found = Fit.Problems(screen);
                if (expected == null ? found.Count > 0 : !found.Any(f => f.Contains(expected))) Fail($"with {what} Fit said: {string.Join(" | ", found)}");
            }
            Report += $", {wrong.Length - 1} mistakes found";
        }

        private IEnumerator Choose()
        {
            (_keys, _pad) = (InputSystem.AddDevice<Keyboard>(), InputSystem.AddDevice<Gamepad>());
            void Expect(VisualElement chosen, string after) { if (_stage.Chosen != chosen) Fail($"{after} chose \"{_stage.Chosen?.Q<Words>()?.text}\""); }
            var pieces = Samples.Pieces();
            _stage.Show(pieces);
            yield return Frames(5);
            var (slide, choice, toggle) = (pieces.Q<Slide>(), pieces.Q<Choice>(), pieces.Q<Switch>());
            yield return Pad(GamepadButton.DpadRight);
            yield return Key(UnityEngine.InputSystem.Key.RightArrow);
            if (slide.Value != 9) Fail($"the slide is at {slide.Value}");
            Expect(slide, "moving the slide");
            yield return Tap(() => InputSystem.QueueStateEvent(_pad, new GamepadState { leftStick = Vector2.down }), () => InputSystem.QueueStateEvent(_pad, new GamepadState()));
            yield return Pad(GamepadButton.DpadLeft);
            if (choice.Index != 2) Fail($"the choice is at {choice.Index}");
            yield return Key(UnityEngine.InputSystem.Key.DownArrow);
            yield return Pad(GamepadButton.South);
            if (toggle.On) Fail("the switch did not change");

            var rows = pieces.Q<Rows>().Query<Press>().ToList();
            rows[0].Focus();
            for (var i = 1; i < rows.Count; i++)
            {
                yield return i % 2 == 0 ? Key(UnityEngine.InputSystem.Key.DownArrow) : Pad(GamepadButton.DpadDown);
                Expect(rows[i], $"row {i}");
                var list = pieces.Q<Rows>().worldBound;
                if (rows[i].worldBound.yMin < list.yMin - 1f || rows[i].worldBound.yMax > list.yMax + 1f) Fail($"row {i} is out of sight");
            }
            // The wheel: the number of somebody is their number in the vote, whoever is missing.
            var wheel = new WheelState { IsOpen = true, People = { 1, 3 } };
            if (wheel.Choose((int)Match.Phrase.SawTouching) != null || wheel.Choose(0) != null || wheel.Choose(2) != null || !(wheel.Choose(3) is { About: 3 })) Fail("the wheel chose somebody else");
            // Nobody is chosen when a vote starts, and the person at this PC cannot be.
            var voted = -1;
            var vote = new TrialPage(() => Samples.Court(Match.Stage.Voting, 6), true, seat => voted = seat);
            _stage.Show(vote, null, -1);
            yield return Frames(6);
            yield return Pad(GamepadButton.South);
            if (_stage.Chosen != null || voted >= 0) Fail($"a vote for {voted} before anybody was chosen");
            yield return Pad(GamepadButton.DpadRight);
            yield return Pad(GamepadButton.DpadRight);
            yield return Pad(GamepadButton.South);
            if (voted != 2) Fail($"the controller voted for {voted} instead of 2");
            _stage.Show(pieces);
            yield return Frames(5);
            rows[2].Focus();
            rows[2].Blur();
            yield return Frames(5);
            if (pieces.panel.focusController.focusedElement != rows[2]) Fail("the choice was lost");
        }

        /// <summary>From the first start to a code that does not exist, and back, with a controller. Then the same code with a keyboard.</summary>
        private IEnumerator Menus()
        {
            var front = Front.Current;
            front.Begin();
            yield return Frames(20);
            if (!(front.Open is FirstTimePage)) front.Go(() => new FirstTimePage(front));
            yield return Frames(20);
            var before = Say.Language;
            yield return Pad(GamepadButton.DpadRight);
            yield return Frames(5);
            if (Say.Language == before) Fail("the language did not change");
            if (front.Stage.ChosenIndex != 0) Fail("the change of language lost the choice");
            yield return GoTo(front, Say.Of("menu.go_on"), GamepadButton.DpadDown);
            yield return Pad(GamepadButton.South);
            if (!(front.Open is MenuPage)) Fail("the first page did not lead to the menu");
            yield return Pad(GamepadButton.South);
            if (!(front.Open is JoinPage)) Fail("the menu did not lead to the rooms");
            // Not the 0: eight of them are a code that could exist, and the game would open Steam to look for it.
            yield return Pad(GamepadButton.DpadRight);
            yield return Pad(GamepadButton.DpadRight);
            for (var i = 0; i < 9; i++) yield return Pad(GamepadButton.South);
            if (!(front.Open is JoinPage join) || join.Code != "11111111")
            {
                Fail($"the controller typed \"{(front.Open as JoinPage)?.Code}\"");
                yield break;
            }
            yield return GoTo(front, Say.Of("sala.enter"), GamepadButton.DpadLeft, GamepadButton.DpadDown);
            yield return Pad(GamepadButton.South);
            if (front.Rooms.Message != Say.Of("sala.wrong_code")) Fail($"the wrong code said \"{front.Rooms.Message}\"");
            // The page ignores it at first, for the press that opened the page may be the same.
            yield return new WaitForSecondsRealtime(0.2f);
            yield return Pad(GamepadButton.East);
            if (!(front.Open is MenuPage)) Fail("B did not go back");

            // Without a keyboard nobody can press the key that an action waits for.
            front.Go(() => new OptionsPage(front, OptionsPage.List.Keys));
            yield return Frames(10);
            var options = front.Open as OptionsPage;
            foreach (var button in new[] { GamepadButton.East, GamepadButton.Start })
            {
                options.Q<Rows>().Query<Press>().ToList().First(r => !(r is Setting)).Focus();
                yield return Pad(GamepadButton.South);
                yield return new WaitForSecondsRealtime(0.25f);
                if (!options.IsWaiting) Fail("no action waited for a key");
                yield return Pad(button);
                if (options.IsWaiting || front.Open != options) Fail($"{button} did not give up waiting for a key");
                yield return new WaitForSecondsRealtime(0.25f);
            }
            yield return Pad(GamepadButton.East);
            if (!(front.Open is MenuPage)) Fail("B did not leave the options");
            yield return new WaitForSecondsRealtime(0.2f);
            yield return GoTo(front, Say.Of("menu.friends"), GamepadButton.DpadUp);

            yield return Key(UnityEngine.InputSystem.Key.Enter);
            foreach (var letter in "k7mp4oxr")
            {
                // The words of a keyboard come from Windows and not from the Input System, so here they start one step later.
                using (var typing = KeyDownEvent.GetPooled(letter, KeyCode.None, EventModifiers.None))
                {
                    typing.target = front.Stage.Chosen;
                    front.Stage.Chosen.SendEvent(typing);
                }
                yield return Frames(3);
            }
            if (front.Open is JoinPage typed && typed.Code != "K7MP40XR") Fail($"the keyboard typed \"{typed.Code}\"");
            yield return new WaitForSecondsRealtime(0.2f);
            yield return Key(UnityEngine.InputSystem.Key.Escape);
            if (!(front.Open is MenuPage)) Fail("Esc did not go back");
            InputSystem.RemoveDevice(_keys);
            InputSystem.RemoveDevice(_pad);
            // The settings of a check are for the next one to find as they were.
            File.Delete(Settings.FilePath);
            Report += ", keyboard and controller go everywhere";
        }

        private IEnumerator GoTo(Front front, string words, params GamepadButton[] ways)
        {
            for (var i = 0; i < 24 && front.Stage.Chosen?.Q<Words>()?.text != words; i++) yield return Pad(ways[i % ways.Length]);
            if (front.Stage.Chosen?.Q<Words>()?.text != words) Fail($"could not reach \"{words}\"");
        }

        private IEnumerator Key(Key key) => Tap(() => InputSystem.QueueStateEvent(_keys, new KeyboardState(key)), () => InputSystem.QueueStateEvent(_keys, new KeyboardState()));
        private IEnumerator Pad(GamepadButton button) => Tap(() => InputSystem.QueueStateEvent(_pad, new GamepadState(button)), () => InputSystem.QueueStateEvent(_pad, new GamepadState()));

        private static IEnumerator Tap(Action down, Action up)
        {
            down();
            yield return Frames(3);
            up();
            yield return Frames(3);
        }

        private static IEnumerator Frames(int count)
        {
            for (var i = 0; i < count; i++) yield return null;
        }

        private static string Value(string argument)
        {
            var all = Environment.GetCommandLineArgs();
            var at = Array.IndexOf(all, argument);
            return at >= 0 && at + 1 < all.Length ? all[at + 1] : null;
        }

        private void Fail(string problem) => Problem = Problem == null ? problem : Problem + "; " + problem;
    }
}
