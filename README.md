# Gnome Garden

A small 3D garden with two gnomes, Gnorbert and his cousin Alwin. They walk around by themselves, and you can talk with them: they listen, answer out loud and do
what you ask. Everything runs on your own PC. It is an example of a game that uses [Sarunio](https://github.com/mahhnameisjeff/Sarunio), made with Godot 4.8 .NET.

## Getting started

You need Windows, Godot 4.8 .NET and the .NET 10 SDK.

1. Install [Sarunio](https://github.com/mahhnameisjeff/Sarunio/releases/latest), version 0.8.0 or later, or unpack its zip.
2. Put the source code of Sarunio and this game side by side, in the folders `Sarunio` and `GnomeGarden`. A small part of that code, `src/Sarunio.Bridge`, is built into
   the game. Nothing else in it has to be built. In `sarunio.cfg`, write where `Sarunio.Host.exe` is: next to `Sarunio.exe`.
3. Start Sarunio and follow its setup. Import `gnorbert.zip` and `alwin.zip` from the folder `character` of this game (Characters > Import), and close Sarunio again.
4. Start Godot, choose "Import" and pick `project.godot` of this game. F5 plays.

## Playing

- Hold Space: talk with him. Enter: write to him instead. Esc: interrupt him.
- Tab, or a click on the other gnome: go over to him. The camera, the keys and the clicks are for one of them at a time, and the hint says for whom.
- Click: send the gnome there. Click on a thing, for example the well, and he goes to look at it.
- Right mouse button or arrow keys: look around. Wheel: closer or farther.

`Garden.tscn` is the whole garden, and `things/` has each thing in it. Every color is a file in `look/colors/`. A thing that he should visit needs a
`Place` (a marker for where he stands, with a title and what he looks at).

## Who lives there

Everybody is one `people/Inhabitant.tscn` in `Garden.tscn`. For one more, add another one where he should begin, and fill in its `Id` (the name of the folder in
`data/characters` of Sarunio), its `Title` (his name) and, if he should look different, its `Figure`: `figures/README.md` says how to use your own 3D character. The first one in the scene is the one the player begins with.

They leave each other room: at the same place they stand side by side, and who meets somebody on the way steps aside (`gnome/Wander.cs`).

## Asking him for things

He does what he is asked for, even if he grumbles about it: go to one of the seven places, "come here", "follow me", "wait here", "jump", "leave me alone".
"Here" is where the ring of light is, under the mouse. When he arrives where he was sent by words, he says something about it.

`gnome/Deeds.cs` has the list of what he can do and the words for what he sees. A new `Place` is on the list by itself; its `ToFind` says what is really there,
so he does not make it up. A click sends him too, but he does not talk about that. He also knows where the others are.

When the player goes over to somebody else, the one before finishes his errand or waits where he was told to, but he follows nobody any more.

## Talking

Sarunio does the listening, thinking and speaking. The game starts it by itself, without a window, and it ends with the game. The app must be closed
meanwhile. `sarunio.cfg` says where Sarunio is and how long the gnomes talk. `character/` has the gnomes for Sarunio (Characters > Import), and `talk/` is
everything about the conversation. `gnome/Mood.cs` decides which words for a mood get which face.

Going over to somebody else begins a new conversation in the same Sarunio, so the models stay loaded (`Talk.TurnTo`). The voice comes from where he is in the
picture, and gets quieter with the distance (`talk/Ears.cs`).

To change Sarunio too, build it yourself as its README says, and run `dotnet build -c Release` in its folder after every change. `sarunio.cfg` points to that build
unless you change it.

## Making a game of your own

- Reference `src/Sarunio.Bridge` of Sarunio, as `GnomeGarden.csproj` does. It has no other packages. `Messages.cs` in it explains every message.
- `talk/SarunioLink.cs` starts Sarunio and passes the messages on. It knows nothing of gnomes, so it is a good beginning.
- `gnome/Deeds.cs` shows how a game says what somebody can do and what he sees.
- `check/FakeSarunio.cs` is a stand-in, to try a game without loading any models.

## Licence

The game is under the [MIT licence](LICENSE): use it, change it and build your own game from it, also one that you sell. The model of the gnome is by Trekkerac and
free for any use, see `gnome/CREDITS.md`. Sarunio is not part of this repository and has [a licence of its own](https://github.com/mahhnameisjeff/Sarunio#licence), which does not allow selling it.

## Checking

`check/Check.tscn` tries the garden out by itself, see `check/Check.cs`. Most parts need no model, for example `deeds`, `others` or `figures`. The part `real` talks through the
real Sarunio and loads its models; `--say="Follow me!|Wait here."` is what is said to him.
