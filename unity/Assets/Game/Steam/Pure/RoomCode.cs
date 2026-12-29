#nullable enable
using System;

namespace NotMyBag.Steam
{
    /// <summary>
    /// Turns a Steam lobby id into 8 characters that people can read aloud, and back. The code is the id itself,
    /// so nobody has to search for lobbies. Free of UnityEngine and Steamworks.
    /// </summary>
    public static class RoomCode
    {
        // Crockford's alphabet: no I, L, O or U, which are easy to confuse.
        private const string Alphabet = "0123456789ABCDEFGHJKMNPQRSTVWXYZ";
        private const int Length = 8;

        // A lobby id is universe 1, type 8 (chat), one of two lobby flags, and a 32 bit number that changes.
        private const ulong Prefix = (1UL << 56) | (8UL << 52);
        private const ulong LobbyFlag = 1UL << (32 + 18);
        private const ulong MatchmakingLobbyFlag = 1UL << (32 + 17);

        /// <returns>For example "K7M4-2QXP", or null when the id is not one that a code can hold.</returns>
        public static string? FromLobby(ulong lobbyId)
        {
            var number = (uint)lobbyId;
            var rest = lobbyId - number;
            ulong kind;
            if (rest == (Prefix | LobbyFlag)) kind = 0;
            else if (rest == (Prefix | LobbyFlag | MatchmakingLobbyFlag)) kind = 1;
            else return null;
            // See TryReadLobby.
            if (number == 0) return null;

            var value = kind << 32 | number;
            value = value << 7 | Check(value);
            var text = new char[Length + 1];
            for (var i = Length; i >= 0; i--)
            {
                if (i == Length / 2)
                {
                    text[i] = '-';
                    continue;
                }
                text[i] = Alphabet[(int)(value & 31)];
                value >>= 5;
            }
            return new string(text);
        }

        /// <summary>Accepts lower case, spaces, a missing dash, and the letters that people confuse with digits.</summary>
        public static bool TryReadLobby(string typed, out ulong lobbyId)
        {
            lobbyId = 0;
            ulong value = 0;
            var count = 0;
            foreach (var c in typed.ToUpperInvariant())
            {
                if (c == '-' || char.IsWhiteSpace(c)) continue;
                var digit = Alphabet.IndexOf(c == 'O' ? '0' : c == 'I' || c == 'L' ? '1' : c);
                if (digit < 0 || ++count > Length) return false;
                value = value << 5 | (uint)digit;
            }
            if (count != Length) return false;
            var check = value & 127;
            value >>= 7;
            // No lobby has the number 0, and eight zeros would pass the check.
            if (Check(value) != check || (uint)value == 0) return false;
            lobbyId = Prefix | LobbyFlag | (value >> 32 == 1 ? MatchmakingLobbyFlag : 0) | (uint)value;
            return true;
        }

        // The remainder by a prime above 32 catches every single wrong character and every swap of two neighbours.
        private static ulong Check(ulong value) => value % 127;
    }
}
