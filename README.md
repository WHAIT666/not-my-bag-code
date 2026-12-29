# Not My Bag: the code

![The trial: four puppets, an inspector and a hen](docs/img/trial.jpg)

A first-person social deduction game on a night train, made in Unity 6. Everybody boards with one forbidden thing. Hide it in somebody else's suitcase, act normal, and vote on whose it was when the inspector finds it.

[Play it](https://outage-studios.itch.io/not-my-bag) · [About the game](https://outagestudios.com/not-my-bag/)

It is a finished prototype, published by Outage Studios, which is one person. That person chose the concept, set the scope, reviewed the builds and decided when to stop. AI agents (Claude) wrote the code, the scripts that make the models, and the text, under that direction.

## What is here, and what is not

| Folder | What it holds |
|---|---|
| `src/Rules` | The rules of the game in plain C#, with no Unity in them |
| `src/Rules.Tests` | The tests: rules, whole matches, bad connections, and what each player is allowed to be told |
| `content` | Numbers, furniture, sounds list, and the text in three languages |
| `unity/Assets/Game` | The game's own code: host, client, voice, menus, camera |
| `art` | The Blender scripts that make the train, the puppets and the objects |
| `docs/pesquisa` | Reference rounds and matches. Separate programs, each written from the rulebook, agreed on them |
| `THIRD-PARTY-NOTICES.txt` | The licences of the libraries that the finished game uses. The libraries are not here |

The sounds, voices, music, fonts, models and third-party libraries are not here, so **the Unity project does not open from this repository**. The rules and their tests do build and run. Some folder names, and the comments in some scripts, are in Portuguese.

## Start reading here

- **One player's PC knows the answer, and nobody else is told.** `unity/Assets/Game/Host/Pure` decides what each seat is sent.
- **The proof is twin matches.** Two matches that differ in one secret must send the other players exactly the same bytes until the verdict. See `src/Rules.Tests/SecretsTests.cs`.
- **A changed copy of the game attacks the table.** See `src/Rules.Tests/HostileTests.cs`.

## Run the tests

With the .NET 10 SDK:

```
dotnet test
```

The whole set takes several minutes, because it plays thousands of matches.

## What is not proven

A full group of people has never played it. Online rooms were created on Steam, but nobody has joined one from a second home. The public version is for one player.

No licence is given. You are welcome to read it.
