# NexusClash

A science-fantasy RTS and colony-logistics game. Very different Factions build, trade and fight on hostile worlds, against Bots or over LAN.

Built with Godot 4.7.2 .NET and C#. The [design vision](docs/vision.md) says where the game is going, the [spec](docs/spec.md) how it works now, and the [glossary](GLOSSARY.md) what the words mean.

**The game is in development.** Current work is on the branch `integration/all`; `main` is far behind it.

## Play it from source

You need:

- [Godot 4.7.2, the .NET build](https://godotengine.org/download/archive/4.7.2-stable/)
- The .NET SDK named in [global.json](global.json) (10.0)
- Git with [Git LFS](https://git-lfs.com)

```sh
git clone --branch integration/all https://github.com/ozokuz/NexusClash.git
cd NexusClash
dotnet build src/NexusClash.Game
godot --headless --path src/NexusClash.Game --import
godot --path src/NexusClash.Game
```

`godot` stands for wherever your Godot 4.7.2 .NET executable is. The first import takes a while and may print errors about fonts that aren't imported yet; they are gone once it has finished.

The large files in Git LFS are concept art and Blender sources. The game runs without them: set `GIT_LFS_SKIP_SMUDGE=1` before cloning to leave them out.

## Contribute

Read [CONTRIBUTING.md](CONTRIBUTING.md) first. In short: ask before you start, branch from `integration/all`, and settle the terms with the owner before your first pull request.

## Rights

All rights reserved. The source is public to read and to contribute to, but this is not an open-source project. See [LICENSE.md](LICENSE.md).
