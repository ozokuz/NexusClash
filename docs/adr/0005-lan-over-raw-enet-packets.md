# LAN over raw ENet packets, with the Guest's view filtered by fog of war

> **Robot** in this ADR means any **Unit**. Since #73, **Robot** names only the **Clankers**' Units, and names in code that cover every Unit follow (`RobotState` is `UnitState`).

LAN matches send hand-serialized named messages as raw byte packets over Godot's `ENetMultiplayerPeer`. Godot's high-level RPCs and `MultiplayerSynchronizer` are not used. The Host sends the Guest current state for enemy Robots and buildings only while they are in the Guest's current sight, and keeps each Stockpile private to its side, so hidden state never reaches the Guest's machine. Discovered Deposits stay known after they leave sight. LAN play assumes a trusted Host, because the Host runs the whole simulation (ADR 0001).

## Considered Options

- **Unity Netcode for GameObjects with Unity Transport** (the Unity version). We used it only as a pipe for named messages, never for object replication, so the port keeps the message protocol and drops the library.
- **Godot high-level multiplayer (RPCs, `MultiplayerSynchronizer`)**. Rejected because replicating nodes automatically would make it harder to guarantee that the Guest only receives state filtered by fog of war, and because the existing serializers carry over almost unchanged.
