#nullable enable
using System.Collections.Generic;

namespace NotMyBag.Client
{
    /// <summary>Everything a player does with a key or a button. The names go into the settings file: do not rename.</summary>
    public enum Act : byte
    {
        Forward, Back, Left, Right, Run, Crouch, Use, First, Second, Third, Put, Cover, Give, Whistle, Knock, Point, ShowHands, Shrug, Wheel, Talk, Ticket, Menu,
        // Only on a controller, where the cross chooses among what a bag holds.
        Before, Next
    }

    /// <summary>What each does at first: docs/DESENHO.md, section 5. Keyboard paths name a place on the keyboard, whatever is printed there.</summary>
    public static class DefaultKeys
    {
        public static IReadOnlyDictionary<Act, (string Keys, string Pad)> All { get; } = new Dictionary<Act, (string, string)>
        {
            [Act.Forward] = ("<Keyboard>/w", ""), [Act.Back] = ("<Keyboard>/s", ""), [Act.Left] = ("<Keyboard>/a", ""), [Act.Right] = ("<Keyboard>/d", ""),
            [Act.Run] = ("<Keyboard>/leftShift", "<Gamepad>/leftStickPress"), [Act.Crouch] = ("<Keyboard>/leftCtrl", "<Gamepad>/buttonEast"),
            [Act.Use] = ("<Keyboard>/e", "<Gamepad>/buttonSouth"),
            [Act.First] = ("<Keyboard>/1", ""), [Act.Second] = ("<Keyboard>/2", ""), [Act.Third] = ("<Keyboard>/3", ""), [Act.Put] = ("<Keyboard>/q", "<Gamepad>/buttonWest"),
            [Act.Cover] = ("<Keyboard>/t", "<Gamepad>/buttonNorth"), [Act.Give] = ("<Keyboard>/f", "<Gamepad>/rightShoulder"),
            [Act.Whistle] = ("<Keyboard>/r", "<Gamepad>/dpad/up"), [Act.Knock] = ("<Keyboard>/g", "<Gamepad>/dpad/down"),
            [Act.Point] = ("<Keyboard>/z", "<Gamepad>/rightTrigger"), [Act.ShowHands] = ("<Keyboard>/x", "<Gamepad>/dpad/left"), [Act.Shrug] = ("<Keyboard>/h", "<Gamepad>/dpad/right"),
            [Act.Wheel] = ("<Keyboard>/c", "<Gamepad>/leftShoulder"), [Act.Talk] = ("<Keyboard>/v", "<Gamepad>/leftTrigger"),
            [Act.Ticket] = ("<Keyboard>/b", "<Gamepad>/select"), [Act.Menu] = ("<Keyboard>/escape", "<Gamepad>/start"),
            [Act.Before] = ("", "<Gamepad>/dpad/left"), [Act.Next] = ("", "<Gamepad>/dpad/right")
        };

        /// <summary>The key of an action, after what the player changed.</summary>
        public static string KeyOf(Act act, IReadOnlyDictionary<string, string> changed) => changed.TryGetValue(act.ToString(), out var path) && path.StartsWith("<Keyboard>/") ? path : All[act].Keys;

        /// <summary>Gives a key to an action. Whoever had it takes the old one, so that no key ever does two things.</summary>
        public static void Give(Act act, string path, Dictionary<string, string> changed)
        {
            var old = KeyOf(act, changed);
            if (old == path || All[act].Keys == "") return;
            foreach (var other in All.Keys) if (other != act && KeyOf(other, changed) == path) Set(other, old);
            Set(act, path);

            void Set(Act which, string to)
            {
                if (All[which].Keys == to) changed.Remove(which.ToString()); else changed[which.ToString()] = to;
            }
        }
    }

    /// <summary>For keys that can be held or pressed once, as the player chose.</summary>
    public struct Latch
    {
        private bool _on, _was;

        public bool Step(bool held, bool toggles)
        {
            if (!toggles) _on = held;
            else if (held && !_was) _on = !_on;
            _was = held;
            return _on;
        }

        public void Release() => _on = false;
    }
}
