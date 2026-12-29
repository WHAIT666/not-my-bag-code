using NotMyBag.Steam;

namespace NotMyBag.Rules.Tests;

public class RoomCodeTests
{
    private const ulong Lobby = 0x0184000000000000;
    private const ulong MatchmakingLobby = 0x0186000000000000;
    private const string Alphabet = "0123456789ABCDEFGHJKMNPQRSTVWXYZ";

    private static IEnumerable<ulong> Ids()
    {
        var random = new Random(1);
        yield return Lobby | 1;
        yield return Lobby | uint.MaxValue;
        yield return MatchmakingLobby | uint.MaxValue;
        for (var i = 0; i < 3000; i++) yield return (i % 2 == 0 ? Lobby : MatchmakingLobby) | (uint)random.NextInt64(1L << 32);
    }

    [Fact]
    public void Every_lobby_comes_back_from_its_code()
    {
        foreach (var id in Ids())
        {
            var code = RoomCode.FromLobby(id);
            Assert.NotNull(code);
            Assert.Matches("^[0-9A-Z]{4}-[0-9A-Z]{4}$", code);
            Assert.True(RoomCode.TryReadLobby(code, out var back));
            Assert.Equal(id, back);
        }
    }

    [Fact]
    public void Reads_what_people_type()
    {
        var id = Lobby | 0x10203;
        var code = RoomCode.FromLobby(id)!;
        foreach (var typed in new[] { code.ToLowerInvariant(), code.Replace("-", ""), $" {code} ", code.Replace('0', 'O').Replace('1', 'l') })
        {
            Assert.True(RoomCode.TryReadLobby(typed, out var back), typed);
            Assert.Equal(id, back);
        }
    }

    [Fact]
    public void Notices_one_wrong_character_and_two_swapped_ones()
    {
        foreach (var id in Ids().Take(300))
        {
            var code = RoomCode.FromLobby(id)!.Replace("-", "").ToCharArray();
            for (var i = 0; i < code.Length; i++)
            {
                foreach (var other in Alphabet.Where(c => c != code[i]))
                {
                    var wrong = (char[])code.Clone();
                    wrong[i] = other;
                    Assert.False(RoomCode.TryReadLobby(new string(wrong), out _), $"{new string(code)} and {new string(wrong)}");
                }
                if (i == 0 || code[i] == code[i - 1]) continue;
                var swapped = (char[])code.Clone();
                (swapped[i], swapped[i - 1]) = (swapped[i - 1], swapped[i]);
                Assert.False(RoomCode.TryReadLobby(new string(swapped), out _), $"{new string(code)} and {new string(swapped)}");
            }
        }
    }

    [Theory]
    [InlineData("")]
    [InlineData("ABC")]
    [InlineData("ABCD-EFGH-JKMN")]
    [InlineData("****-****")]
    public void Refuses_what_is_not_a_code(string typed) => Assert.False(RoomCode.TryReadLobby(typed, out _));

    [Fact]
    public void Refuses_ids_that_are_not_lobbies() => Assert.Null(RoomCode.FromLobby(76561197960265729));
}
