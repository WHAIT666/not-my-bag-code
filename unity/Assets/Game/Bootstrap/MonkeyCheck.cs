using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NotMyBag.Client;
using NotMyBag.Host;
using NotMyBag.Match;
using NotMyBag.Net;
using NotMyBag.Rules;
using NotMyBag.Text;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.Scripting;
using UnityEngine.UIElements;
using Cursor = UnityEngine.Cursor;
using Front = NotMyBag.UI.Front;
using MouseButton = UnityEngine.InputSystem.LowLevel.MouseButton;
using Words = NotMyBag.UI.Words;

namespace NotMyBag.Bootstrap
{
    /// <summary>
    /// Somebody who presses keys, buttons and the mouse at random, in the real game, from a seed. After every step there must be a screen, something chosen
    /// when it is a menu, a free mouse over a menu, a game that only stands still in the pause of somebody alone, nothing in the log, and a short way to the first menu.
    /// Everything that may vary comes as an argument, so that another attack needs no other build:
    /// -checkMonkey [seed] -seed n -seconds s -steps n -start menu|first|practice|room|join -devices kmp -textSize 100|125|150 -pace 0.2 -stations n
    /// -escapeEvery n -probeEvery n -soft a,b (screen focus stopped mouse left stall seats way stuck error) -clicks panel|direct|both -stall s -keepSettings -quiet. The language comes with -language, as in the game.
    /// </summary>
    [Check("checkMonkey", "monkey")]
    [Preserve]
    public sealed class MonkeyCheck : MonoBehaviour, ICheck
    {
        private const float NothingSeconds = 14f, NoFocusSeconds = 1.5f, StoppedSeconds = 0.5f, HiddenSeconds = 0.6f, MenuSeconds = 0.8f;
        private const int MostKeys = 30;

        private static readonly Key[] GameKeys =
        {
            Key.W, Key.A, Key.S, Key.D, Key.LeftShift, Key.LeftCtrl, Key.E, Key.Digit1, Key.Digit2, Key.Digit3, Key.Q, Key.T, Key.F, Key.R, Key.G, Key.Z, Key.X, Key.H, Key.C, Key.V, Key.B, Key.Escape
        };
        private static readonly Key[] MenuKeys = { Key.UpArrow, Key.DownArrow, Key.LeftArrow, Key.RightArrow, Key.Enter, Key.Enter, Key.Space, Key.Escape, Key.Tab, Key.Backspace, Key.DownArrow, Key.RightArrow };
        private static readonly Key[] OtherKeys =
        {
            Key.Digit4, Key.Digit5, Key.Digit6, Key.Digit7, Key.Digit8, Key.Digit9, Key.Digit0, Key.Y, Key.U, Key.I, Key.O, Key.P, Key.J, Key.K, Key.L, Key.N, Key.M, Key.F1, Key.F5, Key.F11,
            Key.LeftAlt, Key.RightShift, Key.RightCtrl, Key.Delete, Key.Home, Key.End, Key.PageUp, Key.PageDown, Key.NumpadEnter, Key.Numpad1, Key.Comma, Key.Period, Key.Minus, Key.Backquote
        };
        private static readonly GamepadButton[] PadButtons =
        {
            GamepadButton.South, GamepadButton.South, GamepadButton.East, GamepadButton.West, GamepadButton.North, GamepadButton.Start, GamepadButton.Select, GamepadButton.LeftShoulder, GamepadButton.RightShoulder,
            GamepadButton.LeftTrigger, GamepadButton.RightTrigger, GamepadButton.LeftStick, GamepadButton.RightStick, GamepadButton.DpadUp, GamepadButton.DpadDown, GamepadButton.DpadLeft, GamepadButton.DpadRight,
            GamepadButton.DpadDown, GamepadButton.DpadRight
        };

        private readonly List<string> _problems = new List<string>(), _bad = new List<string>(), _errors = new List<string>();
        private readonly HashSet<string> _soft = new HashSet<string>(), _warnings = new HashSet<string>();
        private readonly Dictionary<string, int> _pages = new Dictionary<string, int>(), _did = new Dictionary<string, int>();
        private readonly HashSet<Key> _held = new HashSet<Key>();
        private readonly HashSet<string> _moments = new HashSet<string>();
        private System.Random _random;
        private Keyboard _keys;
        private Mouse _mouse;
        private Gamepad _pad;
        private GamepadState _padNow;
        private Vector2 _pointer = new Vector2(960f, 540f);
        private bool _done, _watching, _quiet, _usesKeys = true, _usesMouse = true, _usesPad = true;
        private int _step, _quits, _escapes, _mostKeys, _probes, _matches, _lastDeal = -1, _clicks, _clicksThatChose;
        private float _nothingSince = -1f, _noFocusSince = -1f, _stoppedSince = -1f, _hiddenSince = -1f, _menuSince = -1f, _progressAt, _stall = 60f;
        private string _progress = "", _start = "menu", _last = "", _clickWay = "both";

        public string Problem { get; private set; }
        public string Report { get; private set; } = "";

        private static PlayerView View => PlayerLink.View;
        private static Front Screens => Front.Current;
        private static string PageName => Screens.Open == null ? "none" : Screens.Open.GetType().Name;

        public IEnumerator Run(string argument)
        {
            var seed = int.TryParse(Value("-checkMonkey"), out var first) ? first : int.TryParse(Value("-seed"), out var named) ? named : 1;
            var seconds = float.TryParse(Value("-seconds"), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var s) ? s : 40f;
            var steps = int.TryParse(Value("-steps"), out var n) ? n : int.MaxValue;
            var pace = float.TryParse(Value("-pace"), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var p) ? p : 0.2f;
            var stations = int.TryParse(Value("-stations"), out var st) ? st : 1;
            var escapeEvery = int.TryParse(Value("-escapeEvery"), out var ee) ? ee : 90;
            var probeEvery = int.TryParse(Value("-probeEvery"), out var pe) ? pe : 25;
            var devices = Value("-devices") ?? "kmp";
            (_usesKeys, _usesMouse, _usesPad) = (devices.Contains("k"), devices.Contains("m"), devices.Contains("p"));
            _quiet = Has("-quiet");
            _clickWay = Value("-clicks") ?? "both";
            foreach (var soft in (Value("-soft") ?? "").Split(',')) if (soft != "") _soft.Add(soft);
            _random = new System.Random(seed);
            var starts = new[] { "menu", "practice", "room", "practice", "first" };
            _start = Value("-start") ?? starts[_random.Next(starts.Length)];

            Application.SetStackTraceLogType(LogType.Log, StackTraceLogType.None);
            Application.targetFrameRate = 60;
            // This runs while somebody uses the PC: nothing of it may be heard, whatever the monkey presses.
            AudioListener.volume = 0f;
            Application.logMessageReceived += OnLog;
            Application.wantsToQuit += MayQuit;
            if (!Has("-keepSettings") && _start != "first") Settings.Change(_ => { });
            if (Value("-textSize") is { } size) Settings.Change(v => v.TextSize = size == "150" ? TextSize.Huge : size == "125" ? TextSize.Large : TextSize.Normal);
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            (_keys, _mouse, _pad) = (InputSystem.AddDevice<Keyboard>(), InputSystem.AddDevice<Mouse>(), InputSystem.AddDevice<Gamepad>());
            var table = GetComponent<TableHost>();
            table.Config = Pace(pace, stations);
            _stall = int.TryParse(Value("-stall"), out var stall) ? stall : (table.Config.BoardingMs + table.Config.JourneyMs + table.Config.InspectionMs + 3 * (table.Config.DiscussionMs + table.Config.VotingMs + table.Config.GuessMs) + table.Config.ReplayMs) / 1000f + 20f;
            Debug.Log($"[monkey] seed {seed}, start {_start}, {seconds} s, language {Say.Language}, text {Settings.Now.TextSize}, devices {devices}, pace {pace}, port {Session.LocalPort}");

            Screens.Begin();
            yield return Frames(10);
            _watching = true;
            if (_start == "practice") Screens.Train();
            else if (_start == "room") GetComponent<Session>().Host(false, Session.PlayingSeats);
            else if (_start == "join") GetComponent<Session>().Join(false, "127.0.0.1");

            var end = Time.realtimeSinceStartup + seconds;
            var nextEscape = escapeEvery / 2 + _random.Next(escapeEvery);
            while (Time.realtimeSinceStartup < end && _step < steps && _bad.Count == 0 && _problems.Count == 0)
            {
                _step++;
                yield return Act();
                yield return Frames(1 + _random.Next(5));
                if (probeEvery > 0 && _step % probeEvery == 0) yield return Probe();
                if (--nextEscape > 0) continue;
                nextEscape = escapeEvery / 2 + _random.Next(escapeEvery);
                yield return Escape();
                yield return Outside();
            }
            if (_bad.Count == 0 && _problems.Count == 0)
            {
                yield return Escape();
                yield return Outside();
            }
            _watching = false;
            _done = true;
            Release();
            yield return Frames(3);
            foreach (var device in new InputDevice[] { _keys, _mouse, _pad }) InputSystem.RemoveDevice(device);
            GetComponent<UI.Rooms>().Leave();
            if (!Has("-keepSettings")) File.Delete(Settings.FilePath);
            Application.logMessageReceived -= OnLog;
            foreach (var bad in _bad.Take(5)) Fail("log", bad);
            if (_problems.Count > 0) Problem = string.Join("; ", _problems.Distinct().Take(8)) + $" [seed {seed}, start {_start}, step {_step}, last: {_last}]";
            Report = $"seed {seed} from {_start}: {_step} steps, {_escapes} ways back to the menu in at most {_mostKeys} keys, {_matches} matches, {_probes} walks, {_quits} quits stopped, " +
                $"clicks {_clicksThatChose}/{_clicks}, pages {string.Join(" ", _pages.OrderBy(x => x.Key).Select(x => $"{x.Key}:{x.Value}"))}, moments {string.Join(" ", _moments.OrderBy(x => x))}, " +
                $"did {string.Join(" ", _did.OrderBy(x => x.Key).Select(x => $"{x.Key}:{x.Value}"))}, warnings {_warnings.Count}{(_warnings.Count > 0 ? ": " + string.Join(" | ", _warnings.Take(6)) : "")}";
        }

        /// <summary>Every part of a station, in a share of the time.</summary>
        public static RulesConfig Pace(float share, int stations, int guessMs = 0)
        {
            int Of(int ms) => Mathf.Max(100, Mathf.RoundToInt(ms * share));
            return new RulesConfig
            {
                BoardingMs = Of(5000), NoticeFromMs = Of(16000), NoticeToMs = Of(18000), NoticeToSealMs = Of(8000), TunnelFromMs = Of(27000), TunnelToMs = Of(29000), TunnelMs = Of(4000),
                BrakeAfterTunnelMs = Of(3000), JourneyMs = Of(42000), InspectionMs = Of(3000), DiscussionMs = Of(3000), VotingMs = Of(5000), ReplayMs = Of(4000),
                Bell1FromMs = Of(4000), Bell1ToMs = Of(6000), Bell2FromMs = Of(10000), Bell2ToMs = Of(12000), Bell5FromMs = Of(7000), Bell5ToMs = Of(9000),
                Bell3FromMs = Of(1000), Bell3ToMs = Of(3000), Bell6FromMs = Of(6000), Bell6ToMs = Of(8000), TunnelNoticeMs = Of(2000), Stations = stations, GuessMs = guessMs
            };
        }

        // ---------------------------------------------------------------- what the monkey does

        private IEnumerator Act()
        {
            var menu = IsMenu(Screens.Open);
            var dice = _random.Next(100);
            var ways = new List<Func<IEnumerator>>();
            if (_usesKeys)
            {
                ways.Add(() => Tap(Pick(menu ? MenuKeys : GameKeys)));
                ways.Add(() => Tap(Pick(menu ? MenuKeys : GameKeys)));
                ways.Add(() => Tap(Pick(GameKeys)));
                ways.Add(() => Tap(Pick(dice < 50 ? MenuKeys : OtherKeys)));
                ways.Add(HoldKey);
                ways.Add(Type);
            }
            if (_usesPad)
            {
                ways.Add(() => Press(Pick(PadButtons)));
                ways.Add(() => Press(Pick(PadButtons)));
                ways.Add(Stick);
            }
            if (_usesMouse)
            {
                ways.Add(ClickSomething);
                ways.Add(ClickSomething);
                ways.Add(ClickAnywhere);
                ways.Add(Look);
                ways.Add(RealMouse);
            }
            if (ways.Count == 0) yield break;
            // What stands in for the buttons that need Steam: a room on this PC.
            if (Screens.Open is UI.MenuPage && Walker.Mine == null && _random.Next(12) == 0 && (_start == "room" || _start == "join"))
            {
                Note("session", _start);
                if (_start == "room") GetComponent<Session>().Host(false, Session.PlayingSeats); else GetComponent<Session>().Join(false, "127.0.0.1");
                yield return Frames(20);
                yield break;
            }
            yield return ways[_random.Next(ways.Count)]();
        }

        private T Pick<T>(T[] from) => from[_random.Next(from.Length)];

        private void Note(string what, string more)
        {
            _last = $"{what} {more} on {PageName}";
            _did[what] = _did.TryGetValue(what, out var count) ? count + 1 : 1;
            if (!_quiet) Debug.Log($"[monkey] {_step} {_last}");
        }

        private void SendKeys() => InputSystem.QueueStateEvent(_keys, new KeyboardState(_held.ToArray()));

        private IEnumerator Tap(Key key)
        {
            Note("key", key.ToString());
            _held.Add(key);
            SendKeys();
            yield return Frames(1 + _random.Next(3));
            _held.Remove(key);
            SendKeys();
            yield return Frames(1 + _random.Next(2));
        }

        // Stays down while other things happen, and comes up some steps later.
        private IEnumerator HoldKey()
        {
            if (_held.Count > 0 && _random.Next(2) == 0)
            {
                var up = _held.ElementAt(_random.Next(_held.Count));
                Note("up", up.ToString());
                _held.Remove(up);
            }
            else
            {
                var down = Pick(_random.Next(4) == 0 ? OtherKeys : GameKeys);
                Note("down", down.ToString());
                _held.Add(down);
            }
            SendKeys();
            yield return Frames(2);
        }

        // Letters come from Windows and not from the Input System: see StageCheck.
        private IEnumerator Type()
        {
            var chosen = Screens.Stage?.Chosen;
            if (chosen == null || chosen.panel == null) yield break;
            const string letters = "0123456789abcdefghjkmnpqrstvwxyzOIL -é€\b\n";
            var count = 1 + _random.Next(9);
            Note("type", count.ToString());
            for (var i = 0; i < count && chosen.panel != null; i++)
            {
                var letter = letters[_random.Next(letters.Length)];
                using (var typing = KeyDownEvent.GetPooled(letter == '\b' ? '\0' : letter, letter == '\b' ? KeyCode.Backspace : KeyCode.None, EventModifiers.None))
                {
                    typing.target = chosen;
                    chosen.SendEvent(typing);
                }
                yield return Frames(1);
            }
        }

        private IEnumerator Press(GamepadButton button)
        {
            Note("pad", button.ToString());
            _padNow = _padNow.WithButton(button, true);
            InputSystem.QueueStateEvent(_pad, _padNow);
            yield return Frames(1 + _random.Next(3));
            _padNow = _padNow.WithButton(button, false);
            InputSystem.QueueStateEvent(_pad, _padNow);
            yield return Frames(1 + _random.Next(2));
        }

        private IEnumerator Stick()
        {
            var way = new Vector2((float)_random.NextDouble() * 2f - 1f, (float)_random.NextDouble() * 2f - 1f);
            var left = _random.Next(2) == 0;
            Note("stick", $"{(left ? "left" : "right")} {way.x:F1} {way.y:F1}");
            if (left) _padNow.leftStick = way; else _padNow.rightStick = way;
            InputSystem.QueueStateEvent(_pad, _padNow);
            yield return Frames(2 + _random.Next(25));
            if (_random.Next(5) != 0) (_padNow.leftStick, _padNow.rightStick) = (Vector2.zero, Vector2.zero);
            InputSystem.QueueStateEvent(_pad, _padNow);
            yield return Frames(1);
        }

        private static List<VisualElement> Choices(VisualElement page) =>
            page == null ? new List<VisualElement>() : page.Query<VisualElement>().Where(e => e.focusable && e.enabledInHierarchy && Shows(e)).ToList();

        private static bool Shows(VisualElement e)
        {
            for (; e != null; e = e.parent) if (e.resolvedStyle.display == DisplayStyle.None) return false;
            return true;
        }

        // The pointer of the panel itself, as a click of the mouse arrives there: it presses whatever is under it.
        private void Pointer(EventType type, Vector2 at, int button = 0, Vector2 wheel = default)
        {
            var panel = Screens.Open?.panel;
            if (panel == null) return;
            _pointer = at;
            var from = new Event { type = type, mousePosition = at, button = button, clickCount = 1, delta = wheel };
            if (type == EventType.MouseDown) { using var e = PointerDownEvent.GetPooled(from); panel.visualTree.SendEvent(e); }
            else if (type == EventType.MouseUp) { using var e = PointerUpEvent.GetPooled(from); panel.visualTree.SendEvent(e); }
            else if (type == EventType.ScrollWheel) { using var e = WheelEvent.GetPooled(from); panel.visualTree.SendEvent(e); }
            else { using var e = PointerMoveEvent.GetPooled(from); panel.visualTree.SendEvent(e); }
        }

        private IEnumerator Click(Vector2 at, string what)
        {
            var (page, chosen, button) = (Screens.Open, Screens.Stage?.Chosen, _random.Next(12) == 0 ? 1 : 0);
            Note("click", $"{what} at {at.x:F0} {at.y:F0}{(button == 1 ? " right" : "")}");
            _clicks++;
            Pointer(EventType.MouseMove, at);
            yield return Frames(1);
            Pointer(EventType.MouseDown, at, button);
            yield return Frames(_random.Next(3));
            // A drag, sometimes: the levers of the options follow it.
            if (_random.Next(5) == 0)
            {
                at += new Vector2(_random.Next(-200, 200), _random.Next(-30, 30));
                Pointer(EventType.MouseMove, at);
                yield return Frames(1);
            }
            Pointer(EventType.MouseUp, at, button);
            yield return Frames(1);
            if (Screens.Open != page || Screens.Stage?.Chosen != chosen) _clicksThatChose++;
        }

        private IEnumerator ClickSomething()
        {
            var all = Choices(Screens.Open);
            if (all.Count == 0)
            {
                yield return ClickAnywhere();
                yield break;
            }
            var one = all[_random.Next(all.Count)];
            // Straight to the button, as Enter does: for when the pointer of a window that nobody sees does not reach it.
            if (_clickWay == "direct" || (_clickWay == "both" && _random.Next(3) == 0))
            {
                Note("press", one.Q<Words>()?.text ?? one.GetType().Name);
                using (var press = NavigationSubmitEvent.GetPooled())
                {
                    press.target = one;
                    one.SendEvent(press);
                }
                yield return Frames(1);
                yield break;
            }
            var box = one.worldBound;
            var at = new Vector2(Mathf.Lerp(box.xMin, box.xMax, 0.1f + 0.8f * (float)_random.NextDouble()), Mathf.Lerp(box.yMin, box.yMax, 0.2f + 0.6f * (float)_random.NextDouble()));
            yield return Click(at, one.Q<Words>()?.text ?? one.GetType().Name);
        }

        private IEnumerator ClickAnywhere()
        {
            var root = Screens.Open?.panel?.visualTree;
            var size = root == null ? new Vector2(1920f, 1080f) : new Vector2(Mathf.Max(100f, root.worldBound.width), Mathf.Max(100f, root.worldBound.height));
            var at = new Vector2((float)_random.NextDouble() * size.x, (float)_random.NextDouble() * size.y);
            if (_random.Next(6) == 0)
            {
                Note("wheel", $"{at.x:F0} {at.y:F0}");
                Pointer(EventType.ScrollWheel, at, 0, new Vector2(0f, _random.Next(-6, 7)));
                yield return Frames(1);
            }
            else yield return Click(at, "anywhere");
        }

        // The mouse of the Input System: it turns the head in a match.
        private IEnumerator Look()
        {
            var by = new Vector2(_random.Next(-400, 400), _random.Next(-200, 200));
            Note("look", $"{by.x:F0} {by.y:F0}");
            InputSystem.QueueStateEvent(_mouse, new MouseState { delta = by, position = _pointer });
            yield return Frames(2);
            InputSystem.QueueStateEvent(_mouse, new MouseState { position = _pointer });
            yield return Frames(1);
        }

        // And its buttons, wherever Unity takes them in a window that nobody sees.
        private IEnumerator RealMouse()
        {
            var at = new Vector2((float)_random.NextDouble() * Screen.width, (float)_random.NextDouble() * Screen.height);
            var button = _random.Next(6) == 0 ? MouseButton.Right : MouseButton.Left;
            Note("mouse", $"{button} at {at.x:F0} {at.y:F0}");
            InputSystem.QueueStateEvent(_mouse, new MouseState { position = at });
            yield return Frames(1);
            InputSystem.QueueStateEvent(_mouse, new MouseState { position = at }.WithButton(button));
            yield return Frames(1 + _random.Next(3));
            InputSystem.QueueStateEvent(_mouse, new MouseState { position = at, scroll = _random.Next(4) == 0 ? new Vector2(0f, _random.Next(-240, 241)) : Vector2.zero });
            yield return Frames(1);
        }

        private void Release()
        {
            _held.Clear();
            _padNow = new GamepadState();
            if (_keys.added) SendKeys();
            if (_pad.added) InputSystem.QueueStateEvent(_pad, _padNow);
            if (_mouse.added) InputSystem.QueueStateEvent(_mouse, new MouseState { position = _pointer });
        }

        // ---------------------------------------------------------------- the way back, with keys alone

        private Key MenuKey()
        {
            var path = DefaultKeys.KeyOf(Client.Act.Menu, Settings.Now.Keys);
            return InputControlPath.TryFindControl(_keys, path) is KeyControl key ? key.keyCode : Key.Escape;
        }

        private IEnumerator Plain(Key key)
        {
            InputSystem.QueueStateEvent(_keys, new KeyboardState(key));
            yield return Frames(3);
            InputSystem.QueueStateEvent(_keys, new KeyboardState());
            yield return Frames(4);
        }

        private string Chosen => Screens.Stage?.Chosen?.Q<Words>()?.text;

        // The arrows, until the wanted button is the chosen one.
        private IEnumerator GoTo(string[] wanted, Action<int> used, Action<bool> found)
        {
            var keys = new[] { Key.DownArrow, Key.DownArrow, Key.DownArrow, Key.RightArrow, Key.DownArrow, Key.DownArrow, Key.RightArrow, Key.UpArrow, Key.LeftArrow, Key.UpArrow, Key.UpArrow, Key.UpArrow };
            for (var i = 0; i < keys.Length && !wanted.Contains(Chosen); i++)
            {
                yield return Plain(keys[i]);
                used(1);
            }
            found(wanted.Contains(Chosen));
        }

        /// <summary>From wherever the monkey is to the first menu, as a person would who only has a keyboard: Esc, the arrows and Enter.</summary>
        private IEnumerator Escape()
        {
            Release();
            yield return Frames(6);
            var (keys, began, from) = (0, Time.realtimeSinceStartup, PageName);
            var path = new List<string>();
            string[] leave = { Say.Of("menu.quit"), Say.Of("pausa.leave"), Say.Of("sala.leave"), Say.Of("fim.back_menu"), Say.Of("fim.back"), Say.Of("menu.go_on"), Say.Of("geral.understood") };
            while (!(Screens.Open is UI.MenuPage && Walker.Mine == null) && keys <= MostKeys && Time.realtimeSinceStartup - began < 45f && _bad.Count == 0)
            {
                var page = Screens.Open;
                path.Add(PageName);
                if (page == null)
                {
                    yield return Frames(15);
                    continue;
                }
                if (page is UI.PausePage || page is UI.ConfirmPage || page is UI.EndPage || page is UI.FirstTimePage || page is UI.ErrorPage || page is UI.JoinedPage)
                {
                    var found = false;
                    var wanted = page is UI.PausePage ? new[] { leave[0] } : page is UI.ConfirmPage ? new[] { leave[1], leave[2] } : page is UI.EndPage ? new[] { leave[2], leave[3], leave[4] }
                        : page is UI.FirstTimePage ? new[] { leave[5] } : new[] { leave[6] };
                    yield return GoTo(wanted, k => keys += k, f => found = f);
                    if (!found)
                    {
                        Fail("way", $"the arrows never reach \"{wanted[0]}\" on {PageName}, only \"{Chosen}\"");
                        break;
                    }
                    yield return Plain(Key.Enter);
                }
                else if (page is UI.JourneyPage || page is UI.TrialPage || page is UI.ReplayPage) yield return Plain(MenuKey());
                else yield return Plain(Key.Escape);
                keys++;
                yield return Frames(8);
            }
            var took = Time.realtimeSinceStartup - began;
            if (!(Screens.Open is UI.MenuPage && Walker.Mine == null)) Fail("way", $"no way to the first menu from {from} in {keys} keys and {took:F0} s: {string.Join(">", path)}>{PageName}");
            _escapes++;
            _mostKeys = Mathf.Max(_mostKeys, keys);
            if (!_quiet) Debug.Log($"[monkey] {_step} back to the menu from {from} in {keys} keys, {took:F1} s");
        }

        /// <summary>At the first menu, out of every match: nothing of the match is left.</summary>
        private IEnumerator Outside()
        {
            if (!(Screens.Open is UI.MenuPage) || Walker.Mine != null) yield break;
            yield return new WaitForSecondsRealtime(0.5f);
            if (!(Screens.Open is UI.MenuPage) || Walker.Mine != null) yield break;
            var left = new List<string>();
            if (Time.timeScale != 1f) left.Add($"time runs at {Time.timeScale}");
            if (Walker.HasMouse || Cursor.lockState != CursorLockMode.None || !Cursor.visible) left.Add($"the mouse is {Cursor.lockState}, visible {Cursor.visible}");
            if (Controls.Taken) left.Add("the keys are still taken");
            if (Walker.Watching != null) left.Add("the still camera is still on");
            if (Walker.Frozen) left.Add("people are still held");
            if (View.Phase != Phase.None) left.Add($"the view says {View.Phase}");
            if (Walker.All.Count != 0) left.Add($"{Walker.All.Count} people are left");
            if (Screens.Host.IsHosting) left.Add("the table is still there");
            if (RoomLink.Now.People.Any(q => q.IsHere)) left.Add("the room still has people");
            foreach (Client.Act act in Enum.GetValues(typeof(Client.Act))) if (Controls.Held(act)) left.Add($"{act} is still held");
            if (Controls.Move != Vector2.zero) left.Add("the walking keys are still held");
            if (left.Count > 0) Fail("left", "back at the menu, " + string.Join(", ", left));
        }

        /// <summary>In a journey: the mouse turns the head, and the walking keys walk. Otherwise the player is stuck.</summary>
        private IEnumerator Probe()
        {
            bool Can() => Walker.Mine != null && View.Phase == Phase.Journey && Walker.HasMouse && !Walker.Frozen && Screens.Open is UI.JourneyPage && Time.timeScale > 0f;
            if (!Can()) yield break;
            Release();
            yield return Frames(4);
            if (!Can()) yield break;
            var me = Walker.Mine.transform;
            var (yaw, taken) = (me.eulerAngles.y, Controls.Taken);
            InputSystem.QueueStateEvent(_mouse, new MouseState { delta = new Vector2(300f, 0f), position = _pointer });
            yield return Frames(2);
            InputSystem.QueueStateEvent(_mouse, new MouseState { position = _pointer });
            yield return Frames(2);
            if (!Can()) yield break;
            if (!taken && !Controls.Taken && Mathf.Abs(Mathf.DeltaAngle(yaw, me.eulerAngles.y)) < 0.5f) Fail("stuck", $"the mouse does not turn the head, in room {Walker.Mine.Room}");
            var (from, most) = (me.position, 0f);
            foreach (var act in new[] { Client.Act.Forward, Client.Act.Back, Client.Act.Left, Client.Act.Right })
            {
                var key = InputControlPath.TryFindControl(_keys, DefaultKeys.KeyOf(act, Settings.Now.Keys)) is KeyControl control ? control.keyCode : Key.W;
                InputSystem.QueueStateEvent(_keys, new KeyboardState(key));
                yield return new WaitForSecondsRealtime(0.3f);
                InputSystem.QueueStateEvent(_keys, new KeyboardState());
                yield return Frames(2);
                if (!Can()) yield break;
                most = Mathf.Max(most, Vector3.Distance(from, me.position));
                if (most > 0.2f) break;
            }
            _probes++;
            if (most <= 0.2f) Fail("stuck", $"the walking keys move nobody: {most:F2} m at {from.x:F2} {from.z:F2}, room {Walker.Mine.Room}, seat {Walker.Mine.Seat}");
        }

        // ---------------------------------------------------------------- what must be true in every frame

        private static bool IsMenu(VisualElement page) => page != null && !(page is UI.JourneyPage) && !(page is UI.TrialPage) && !(page is UI.ReplayPage);

        private void LateUpdate()
        {
            if (!_watching || Screens == null) return;
            AudioListener.volume = 0f;
            if (_errors.Count > 0)
            {
                var errors = _errors.ToList();
                _errors.Clear();
                foreach (var error in errors) Fail("error", error);
            }
            var (now, page) = (Time.realtimeSinceStartup, Screens.Open);
            _pages[PageName] = _pages.TryGetValue(PageName, out var count) ? count + 1 : 1;

            // A screen.
            if (page != null && page.panel != null) _nothingSince = -1f;
            else if (_nothingSince < 0f) _nothingSince = now;
            else if (now - _nothingSince > NothingSeconds) Fail("screen", $"no screen for {NothingSeconds} s, with phase {View.Phase} and {(Walker.Mine == null ? "nobody" : "seat " + Walker.Mine.Seat)}");

            // Something chosen, when it is a menu.
            var needs = IsMenu(page) && Choices(page).Count > 0 && !(page is UI.OptionsPage options && options.IsWaiting);
            if (!needs || page.panel?.focusController?.focusedElement != null) _noFocusSince = -1f;
            else if (_noFocusSince < 0f) _noFocusSince = now;
            else if (now - _noFocusSince > NoFocusSeconds) Fail("focus", $"nothing is chosen on {PageName} for {NoFocusSeconds} s");

            // The game only stands still in the pause of somebody who is alone.
            if (Time.timeScale != 0f || Screens.IsStopped) _stoppedSince = -1f;
            else if (_stoppedSince < 0f) _stoppedSince = now;
            else if (now - _stoppedSince > StoppedSeconds) Fail("stopped", $"the game stands still on {PageName}, phase {View.Phase}");

            // A menu has a mouse that is seen and free.
            var hidden = (IsMenu(page) || (page is UI.TrialPage && (View.Stage == Match.Stage.Voting || View.Stage == Match.Stage.Guessing))) && (Cursor.lockState != CursorLockMode.None || !Cursor.visible);
            if (!hidden) _hiddenSince = -1f;
            else if (_hiddenSince < 0f) _hiddenSince = now;
            else if (now - _hiddenSince > HiddenSeconds) Fail("mouse", $"the mouse is {Cursor.lockState}, visible {Cursor.visible}, on {PageName}, phase {View.Phase} {View.Stage}, has mouse {Walker.HasMouse}");

            // Out of a match, at the menus, for longer than a moment: the match is gone.
            if (Walker.Mine != null || page == null) _menuSince = -1f;
            else if (_menuSince < 0f) _menuSince = now;
            else if (now - _menuSince > MenuSeconds && (Time.timeScale != 1f || Walker.HasMouse || View.Phase != Phase.None)) Fail("left", $"out of the match on {PageName}: time {Time.timeScale}, has mouse {Walker.HasMouse}, phase {View.Phase}");

            // A match that is on goes on.
            var progress = Walker.Mine == null || Time.timeScale == 0f ? "" : $"{View.Deal} {View.Phase} {View.Stage} {View.Trial} {View.Station}";
            if (progress != _progress || progress == "" || View.Phase == Phase.None || View.Phase == Phase.Final || View.Phase == Phase.Free) (_progress, _progressAt) = (progress, now);
            else if (now - _progressAt > _stall) Fail("stall", $"the match stands at {progress} for {_stall:F0} s");
            if (Walker.Mine != null && View.Phase != Phase.None)
            {
                _moments.Add(View.Phase == Phase.Braked ? View.Stage.ToString() : View.IsDark ? "Tunnel" : View.Phase.ToString());
                if (View.Deal != _lastDeal && View.Station == 1 && View.Phase == Phase.Boarding) _matches++;
                _lastDeal = View.Deal;
            }
            // Two people never have the same seat, nor the same colour.
            var seats = Walker.All.Where(w => w.Seat >= 0).Select(w => w.Seat).ToList();
            if (seats.Count != seats.Distinct().Count()) Fail("seats", $"two people in one seat: {string.Join(" ", seats)}");
            if (RoomLink.Now.People.Select(q => q.Colour).Distinct().Count() != RoomChoices.Seats) Fail("seats", "two seats with one colour");
        }

        private bool MayQuit()
        {
            if (_done || _bad.Count > 0) return true;
            _quits++;
            return false;
        }

        private void OnLog(string message, string stack, LogType type)
        {
            if (type == LogType.Exception) _bad.Add($"{type}: {message} {(stack ?? "").Split('\n').FirstOrDefault()}");
            else if (type == LogType.Error || type == LogType.Assert) _errors.Add($"{type}: {message}");
            else if (type == LogType.Warning) _warnings.Add(message.Length > 90 ? message.Substring(0, 90) : message);
        }

        private void Fail(string kind, string problem)
        {
            if (_soft.Contains(kind))
            {
                if (_warnings.Add($"soft {kind}: {problem}")) Debug.Log($"[monkey] soft {kind}: {problem}");
                return;
            }
            if (_problems.Contains(problem)) return;
            _problems.Add(problem);
            Debug.Log($"[monkey] FAILS at step {_step} ({kind}): {problem}. Last: {_last}");
        }

        private static IEnumerator Frames(int count)
        {
            for (var i = 0; i < count; i++) yield return null;
        }

        private static bool Has(string argument) => Array.IndexOf(Environment.GetCommandLineArgs(), argument) >= 0;

        private static string Value(string argument)
        {
            var all = Environment.GetCommandLineArgs();
            var at = Array.IndexOf(all, argument);
            return at >= 0 && at + 1 < all.Length && !all[at + 1].StartsWith("-") ? all[at + 1] : null;
        }
    }
}
