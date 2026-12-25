# Adding an Environment

An **Environment** is data ([ADR 0022](adr/0022-an-environment-is-data.md)). A new one needs Resources, but no new code.

1. Create a folder for it in `src/NexusClash.Game/Game/World/Environments/`, or put its files beside `forest_world.tres`. Copy `forest_world.tres` and `forest_world_look.tres` as a start.
2. Fill in the `EnvironmentDefinition`:
   - **Id** is saved in presets and Replays, so never change it later.
   - **DisplayName** and **Description** are what Match setup shows. The Description is one sentence.
   - **RawResources** lists what its Maps have Clusters of. Match setup shows one control for each, in this order. Changing the order changes the Map that a Map seed gives.
   - **MaxElevationLevels** limits the Elevation levels Match setup offers. 0 allows only Flat Maps.
3. Fill in each `RawResourceDefinition`:
   - **Good** is the id of a Good in the Good catalogue that has a Deposit scene and a Yield. A new Good goes into the catalogue first.
   - **DepositsPerClusterMin**, **DepositsPerClusterMax** and **ClusterRadius** size its Clusters. A Cluster has to fit its Deposits inside the radius.
   - **FormsStarterClusters** guarantees some of them near every HQ. Give it to what a Side needs for its first buildings.
   - **PrefersHighGround** lets the Map settings send its Clusters to High ground.
   - **DefaultClusters** is the number used when a Map preset doesn't say, which is the case for every Good the Forest World lacks. **MaxClusters** is the most that Match setup offers.
   - **DepositScene** replaces the Good's own Deposit scene, for example with petrified trees that give Wood. Leave it empty to keep the Good's own. The root needs the `Deposit` script, and the scene has to fit the Deposit footprint.
4. Fill in the `EnvironmentLook`:
   - **Atmosphere** is a Godot `Environment`: sky, ambient light, fog, tonemapping, SSAO and glow. Its fog is only for looks and has nothing to do with Fog of war. The graphics quality sets the strength of SSAO and glow.
   - **SunColor**, **SunEnergy** and **SunRotationDegrees** set the sun.
   - **Ground** covers the ground and the Cliffs. The mesh has no texture coordinates, so a texture needs triplanar mapping.
   - **Obstacles** is the material of the boxes. **ObstacleScenes** can replace a box by a scene for each Obstacle size in `match_rules.tres`.
5. Add the definition to `src/NexusClash.Game/Game/Data/environment_catalog.tres`. The first one there is played when a match names none, so keep the Forest World first.
6. Run `uv run tools/update_shipped_definitions.py` and commit the JSON it writes.
7. Start a match in it from Match setup, and re-roll the Map seed with each built-in Map preset and Format. If Maps often fail, lower the Cluster radius or the number of Clusters.

Match setup lists every Environment in the catalogue, and the Bots gather whatever its Maps hold. Every Faction still has to be able to play there: check that its first buildings can be paid for from the Starting resources and the Starter Clusters.

A rule that differs between Environments and has no field yet, such as slower gathering, becomes a field on `EnvironmentDefinition` or `RawResourceDefinition` and on their records in the simulation. Simulation and Bot code read it through `Match.Environment` and never compare an Environment's id.
