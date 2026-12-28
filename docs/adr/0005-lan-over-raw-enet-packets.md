# LAN over raw ENet packets, with the Guest's view filtered by fog of war

> **Robot** in this ADR means any **Unit**. Since #73, **Robot** names only the **Clankers**' Units, and names in code that cover every Unit follow (`RobotState` is `UnitState`).

LAN matches send hand-serialized named messages as raw byte packets over Godot's `ENetMultiplayerPeer`. Godot's high-level RPCs and `MultiplayerSynchronizer` are not used. The Host sends the Guest current state for enemy Robots and buildings only while they are in the Guest's current sight, and keeps each Stockpile private to its side, so hidden state never reaches the Guest's machine. Discovered Deposits stay known after they leave sight. LAN play assumes a trusted Host, because the Host runs the whole simulation (ADR 0001).

## Considered Options

- **Unity Netcode for GameObjects with Unity Transport** (the Unity version). We used it only as a pipe for named messages, never for object replication, so the port keeps the message protocol and drops the library.
- **Godot high-level multiplayer (RPCs, `MultiplayerSynchronizer`)**. Rejected because replicating nodes automatically would make it harder to guarantee that the Guest only receives state filtered by fog of war, and because the existing serializers carry over almost unchanged.

## Note (Deposits as changes, #267)

A Team may know some 2,000 Deposits, which took 2 MiB a second when every snapshot held all of them. A snapshot now holds only what is different from the Deposits in the snapshot that Guest was sent before. The Host works that out from the two views of the Guest's own Team (`SnapshotOutbox`), never from what happened in the match. So a tree felled out of sight changes no byte, and it doesn't matter why two views differ: a restored match or a lifted fog needs no code of its own.

The changes travel inside the snapshot, on the one reliable and ordered channel that carries every message. They can't come before or after the view of their tick. Each snapshot names the one it builds on. A Guest that missed one or couldn't read it refuses what follows (`SnapshotInbox`) and asks for a whole one, so it never shows a mixture. A Guest without an earlier snapshot is sent a whole one too.

The packet format has no version of its own. As before, `SimulationVersion` and the Game version in the handshake keep different builds apart, so a change of the format alone after a release needs a new one of them.
