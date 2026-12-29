using System;
using System.Collections;
using NotMyBag.Client;
using NotMyBag.Net;
using NotMyBag.Steam;
using NotMyBag.Text;
using NotMyBag.UI;
using UnityEngine;
using UnityEngine.Scripting;

namespace NotMyBag.Bootstrap
{
    /// <summary>Task 7 of docs/PLANO.md, as far as one Steam account goes: create, read the code, host, leave, and refuse bad codes.</summary>
    [Check("checkRoom", "Steam room")]
    [Preserve]
    public sealed class RoomCheck : MonoBehaviour, ICheck
    {
        private const int Times = 10;

        public string Problem { get; private set; }
        public string Report { get; private set; } = "";

        public IEnumerator Run(string argument)
        {
            var rooms = GetComponent<Rooms>();
            var session = GetComponent<Session>();
            if (!rooms.Open())
            {
                Problem = rooms.Message;
                yield break;
            }
            // Alone first, without closing the game in between.
            yield return Alone(session, "before Steam");
            if (Problem != null) yield break;
            var room = rooms.Room;
            var slowest = 0f;
            var code = "";
            for (var i = 1; i <= Times; i++)
            {
                var start = Time.realtimeSinceStartup;
                room.Create();
                yield return Until(() => session.PlayersSeen == 1, $"room {i} did not start: {rooms.Message}");
                if (Problem != null) yield break;
                slowest = Mathf.Max(slowest, Time.realtimeSinceStartup - start);
                if (room.Code == code) Problem = $"room {i} has the same code as the one before";
                code = room.Code;
                if (code.Length != 9 || !RoomCode.TryReadLobby(code, out _)) Problem = $"room {i} has the wrong code: {code}";
                if (!room.IsHost || room.People().Count != 1) Problem = $"room {i} has {room.People().Count} people";
                rooms.Leave();
                yield return Until(() => session.PlayersSeen == 0 && !room.IsIn, $"room {i} did not close");
                if (Problem != null) yield break;
                yield return null;
            }

            // Everyone left the last room, so its code must lead nowhere.
            yield return Refused(rooms, code, Say.Of("sala.gone"));
            yield return Refused(rooms, "ABCD-EFGH", Say.Of("sala.wrong_code"));
            if (Problem != null) yield break;

            // A failed invitation while in another room must not leave the old match running.
            room.Create();
            yield return Until(() => session.PlayersSeen == 1, "the last room did not start");
            room.JoinByCode(code);
            yield return Until(() => !room.IsBusy, "no answer about the old room");
            if (Problem == null && (room.IsIn || session.PlayersSeen != 0)) Problem = "the old match kept running after a failed invitation";
            if (Problem != null) yield break;
            rooms.Leave();
            yield return Alone(session, "after Steam");
            Report = $"{Times} rooms of {Times}, slowest {slowest:F1} s, bad codes refused, alone before and after";
        }

        private IEnumerator Alone(Session session, string when)
        {
            yield return null;
            session.HostAlone();
            yield return Until(() => session.PlayersSeen == 1 && Client.Walker.Mine != null, $"the train did not open {when}");
            session.Leave();
            yield return Until(() => Client.Walker.Mine == null, $"the train did not close {when}");
        }

        private IEnumerator Refused(Rooms rooms, string code, string expected)
        {
            if (Problem != null) yield break;
            rooms.Leave();
            rooms.Room.JoinByCode(code);
            yield return Until(() => !rooms.Room.IsBusy, $"no answer about {code}");
            if (rooms.Room.IsIn || !rooms.Message.Contains(expected)) Problem = $"{code} was not refused: {rooms.Message}";
        }

        private IEnumerator Until(Func<bool> done, string problem)
        {
            var end = Time.realtimeSinceStartup + 15f;
            while (!done() && Time.realtimeSinceStartup < end) yield return null;
            if (!done()) Problem = problem;
        }
    }
}
