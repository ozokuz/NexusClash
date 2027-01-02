# Adding an Environment

An **Environment** is data ([ADR 0022](adr/0022-an-environment-is-data.md)). A new one needs Resources, but no new code.

1. Create a folder for it in `src/NexusClash.Game/Game/World/Environments/`, or put its files beside `forest_world.tres`. Copy `forest_world.tres` and `forest_world_look.tres` as a start.
2. Fill in the `EnvironmentDefinition`:
   - **Id** is saved in presets and Replays, so never change it later.
   - **DisplayName** and **Description** are what Match setup shows. The Description is one sentence.
   - **Rule**, **GoodFor** and **HardFor** stand on the card below it, with the **Picture**: what is different there in one sentence, and who or what it suits. A Mode can have its own. Without a Picture there is a placeholder.
   - **GuidePage** is its page in the Field Guide. Numbers go in as paths from the Environment, such as `{Modes.2.TimedGround.WarnSeconds}`.
   - **RawResources** lists what its Maps have Clusters of. Match setup shows one control for each, in this order. Changing the order changes the Map that a Map seed gives.
   - **MaxElevationLevels** limits the Elevation levels Match setup offers. 0 allows only Flat Maps.
3. Fill in each `RawResourceDefinition`:
   - **Good** is the id of a Good in the Good catalogue that has a Deposit scene and a Yield. A new Good goes into the catalogue first.
   - **DepositsPerClusterMin**, **DepositsPerClusterMax** and **ClusterRadius** size its Clusters. A Cluster has to fit its Deposits inside the radius.
   - **FormsStarterClusters** guarantees some of them near every HQ. Give it to what a Side needs for its first buildings.
   - **PrefersHighGround** lets the Map settings send its Clusters to High ground.
   - **DefaultClusters** is the number used when a Map preset doesn't say, which is the case for every Good the Forest World lacks. **MaxClusters** is the most that Match setup offers.
   - **GatherSpeed** is how fast Workers gather it here: 0.5 takes twice as long. 0 means that nobody gathers it, neither Workers nor Heroes, and its Deposits are only places to build on.
   - **IsLifeless** keeps a living Good's Deposits from growing back here, as with petrified trees.
   - **SiteCells** keeps every Deposit where a building of that many cells a side fits over it. Give it to a Deposit that a recipe wants to stand on.
   - **Yield** is how much a Deposit holds here. 0 keeps the Good's own. The Deposit yield Match setting scales either.
   - **DepositScene** replaces the Good's own Deposit scene, for example with petrified trees that give Wood. Leave it empty to keep the Good's own. Base the scene on `Entities/Deposits/deposit.tscn` and call its model `Model`, with a unique name. It has to fit the Deposit footprint. No Deposit is a node of it: `DepositBatches` takes the model out once and draws all that look alike in batches, so a model needs plain colours and can't move.
4. Fill in the `EnvironmentLook`:
   - **Atmosphere** is a Godot `Environment`: sky, ambient light, fog, tonemapping, SSAO and glow. Its fog is only for looks and has nothing to do with Fog of war. The graphics quality sets the strength of SSAO and glow.
   - **SunColor**, **SunEnergy** and **SunRotationDegrees** set the sun.
   - **Ground** is what the ground, the Cliffs, the land beyond the Map and all that grows on them are drawn with. Use a `ShaderMaterial` with `World/Land/land.gdshader`; its **haze** is the colour the land fades to far from the Map, so give it the background colour of the Atmosphere. Without a Land it can be any material. The mesh has no texture coordinates, so a texture needs triplanar mapping.
   - **Land** is a `LandLook`, described [below](#the-land). Without one the Map is a bare plane that ends at its edge.
   - **Obstacles** is the material of the boxes. **ObstacleScenes** can replace a box by a scene for each Obstacle size in `match_rules.tres`. With a Land the ground goes on under every Obstacle; without one it has a hole there, so the scene needs a piece of ground as well. The Mineral Planet's are made by `docs/ideas/concept-art/generator/roster_mineral.py`, the Forest World's by `roster_land.py`, and both are listed in `tools/model_table.py`.
   - **BuildingPreviews** is for buildings that look different here: the building's id and the picture for its card on the build bar. `Tools/render_build_previews.gd` draws them.
   - **RoofSnow** is a material laid over every building but the Stations (`World/Environments/LongFrost/roof_snow.tres`). The colour of the Side, lamps and Goods stay bare. A cold building carries more of it, and one that is frozen shut gets **FrozenFoot** round it, a Station too.
   - **GladeCovers** and **GladeGates** replace the rings round Glades and their gates, by the id of the Cover; **EventGround** replaces the paved circle of Map events. Each has to fill the same cells as what it replaces.
5. Add the definition to `src/NexusClash.Game/Game/Data/environment_catalog.tres`. The first one there is played when a match names none, so keep the Forest World first.
6. Run `uv run tools/update_shipped_definitions.py` and commit the JSON it writes.
7. Start a match in it from Match setup, and re-roll the Map seed with each built-in Map preset and Format. If Maps often fail, lower the Cluster radius or the number of Clusters.

Match setup lists every Environment in the catalogue, and the Bots gather whatever its Maps hold. They put more Workers on a Raw resource with a low **GatherSpeed**, and let their opening have it before Housing. `EnvironmentBotMatchTests` plays every Faction against itself in each Environment (a Soak test), or run `uv run tools/balance.py <faction> --against self --environment <id>`. Every Faction still has to be able to play there: check that its first buildings can be paid for from the Starting resources and the Starter Clusters.


## The land

A `LandLook` is how the land of an Environment looks. The game places all of it from the Map seed (`World/Land/LandPlan.cs`, `LandGroups.cs`), with random numbers of its own, so every player and every Replay sees the same land. None of it is in the simulation: nobody walks into it, gathers it or hides behind it.

1. Set the ground. It is drawn in flat facets, half a metre wide on the Map, and always lies exactly where Units walk. **Relief**, **Roughness** and the craters only change how the light falls on it.
   - **Ground**, **Worn** and **Cliffs** are colours from dark to light: open ground, bare earth (round an HQ, in patches and on Ramps), and Cliffs.
   - **PatchSize** is how wide patches of one colour are. Their colours run into each other. **Scatter** mixes neighbouring ones, and **FacetContrast** makes facets of one colour differ. Keep both, and **Roughness**, low: the ground should lie quietly under all that moves on it.
   - Where one ground ends and another begins, such as at the edge of bare earth, whole facets fade from one to the other in a few tones (`LandPalette.ToneOf`), with no stray ones. No setting changes that.
   - **WornReach** is how far from an HQ the earth is worn, **SpentReach** how far round a used-up Deposit it is bare (0 for not at all), **BareShare** how much of the open ground is bare, and **CratersPerThousand** and **CraterRadius** set the craters.
2. Set the land beyond the Map. The ground of the Map, and what lies on it, runs on there and loses its colour within 11 m (`World/Border/BeyondMap.cs`), which needs no setting but `beyond_tint` in the **Ground** material: what the grey out there is tinted with. **BorderLine** is the colour of the line on the exact edge, which shows only while the player places something, and is clear near that. **Rise**, **RiseReach**, **RidgeHeight** and **RidgeSize** shape it. It never rises steeper than the camera looks down, or higher than Fog of war covers. **Beyond** gives the land out there colours of its own where those of **Ground** don't suit it; the two mix unevenly at the edge. Keep **Width** at 92 or more: the camera sees that far. **HazeFrom** and **HazeTo** say where the land fades.
3. [Make the models](#models-of-the-land). Then make a scene with one child for each and set it as **Pieces**, as `ForestWorld/forest_pieces.tscn`. The game draws each kind in batches and puts the colours of its materials into the mesh, so use plain colours. What has an emission glows, most at its tip.
4. List what lies on the Map in **Decoration** and what stands beyond it in **Scenery**, each a `LandPieceDefinition`:
   - **Piece** is the name of the child. Changing it, or **PerHundred**, moves what is placed; adding a kind moves no other.
   - **PerHundred** is how many there are on 100 square metres where it grows best, **Scale** its least and greatest size, and **Tint** multiplies its colours.
   - **Reach** is how far from its middle it reaches. That much stays free of Deposits, Obstacles, buildings and roads.
   - **Clump** and **ClumpSize** gather it in patches, and **Sheltered** keeps it near Deposits, Obstacles, Cliffs and the edge.
   - **OnWornEarth** lets it lie round an HQ as well. Only give it to what is low.
   - **Beyond** is how far from the edge scenery stands. All of it fades as the ground out there does, so that nobody takes a tree for one that can be felled. Nothing stands where rock of a `MassLook` runs on; set the same `beyond_tint` in the material of that.
   - **LitAsGround** is for grass, whose blades would flicker. **CastsShadow** costs the most, so leave it off for what is small.
   - **Glow** makes what glows in it glow more or less. **LightColor**, **LightEnergy** and **LightReach** let scenery near the Map light the rocks round it, with one light for all that stand within that reach. The first light of a world costs about 0.8 ms a frame on an Intel laptop, however few there are, so only High graphics quality has them. The crystals have to look right without.
5. List what lies together in **Groups**, each a `LandGroupDefinition`, such as a thicket or a field of scree. What is in **Decoration** lies all over the Map, so keep that sparse and put most of what there is into groups.
   - **PerThousand** is how many there are on 1000 square metres, **Radius** how far they reach and **Stretch** how much longer than wide they are at most. The rim is always uneven, and its ground fades out there.
   - **AroundGoods** puts one round each Cluster of those Goods, as undergrowth round trees. **Radius** is then how far it goes on past the Deposits.
   - **Apart** is how much open ground is left between a group and those listed before it, so list first what matters most. If the Map is full, the later ones are left out.
   - **Ground** gives the ground under it colours of its own, which is what shows most from high up.
   - **Pieces** are `LandPieceDefinition`s as above, but **PerHundred** counts on the ground of the group, and **Within** says where they lie in it, from 0 in the middle to 1 at the rim. Set **Clump** to 0 unless they should lie in patches there too.

A slanting Cliff is drawn as a line, not as the stair of its cells, and its foot stands out a little (`World/Land/CliffLine.cs`). It strays less than half a metre from where the simulation has it.

Keep Decoration low and unlike any Deposit or Obstacle, so that nobody takes it for something that blocks or can be gathered. Where a Deposit glows, as Crystal does, keep what glows on the Map far smaller, and what glows beyond it of another shape. It makes way for the places of Map events and of Traders, for a dry river, and for what the player knows to be built, laid or planted later, and comes back when that is gone.

What is drawn flat on the ground and has to be seen, such as the lee or the cells of a building in hand, has a `World/Land/GroundMark.cs` among its children and tells it which ground it covers. Decoration there lies flat for as long as the mark is visible. A new mark that fills an area needs one too; a thin line or ring is clear enough without.

The bare earth of **SpentReach** follows what the player saw last (`World/Land/SpentEarth.cs`), so it gives nothing away in Fog of war, and it goes when the Deposit comes back.

### Models of the land

They come from Blender, by a script, so that a world can be made again:

1. Add each model to `docs/ideas/concept-art/generator/roster_land.py` and the colours it needs to `land_parts.py`, and run `rosters.py` there, whose first lines say how. That writes `land.blend`. Model it as large as it is in the game. Use few faces, as thousands are drawn: 40 to 180 for a plant or stones, up to 600 for rocks. Flat facets and plain colours are the look.
2. List it in `tools/model_table.py`, with where its `.glb` goes, such as `World/Environments/ForestWorld/fern`.
3. Run `uv run tools/export_models.py land`. It needs Blender and the Git LFS files, and checks the sizes.

**Trees.** The grown trees in `Entities/Deposits/Models/wood_*.glb` are as large as they stand in the game, so draw them at scale 1. `life_size` in `roster_land.py` sets how large that is:

| Model | High | Crown wide | Triangles | Materials |
|---|---|---|---|---|
| `wood_fir` | 6.0 m | 3.8 m | 164 | 4 |
| `wood_fir_slim` | 6.6 m | 3.1 m | 196 | 4 |
| `wood_oak` | 6.5 m | 3.7 m | 260 | 6 |
| `wood_oak_low` | 5.8 m | 3.8 m | 260 | 6 |
| `wood_oak_amber` | 6.0 m | 3.6 m | 260 | 8 |

Each Deposit is 0.88 to 1.14 times that. With trunks about 3 m apart the crowns touch. Each is one mesh, and `LandPieces` joins its materials into one, so that a batch of a kind is one draw call. `wood_deposit.tscn` undoes the scale that a Deposit gets for its footprint, so a Deposit scene made for another footprint needs another scale there. The steps of a growing tree in `Entities/Deposits/Growth/` are drawn about 1.5 times their size in the file: a half-grown one is 3 m high, half of a grown tree.

### Look at it

Add the world to `Tools/WorldLookStaging.cs`, then run `uv run tools/capture_parity.py --size=1920x1080 --shots=hud_world_forest_world_near,hud_world_forest_world_far`. The shots end in `near`, `far`, `edge`, `play`, `spent` (half of the Deposits used up), `cliffs`, `high` (trees on high ground in explored Fog of war) or `crystal` (a Crystal Deposit by the edge), for either world, and those of whole Maps in `map`: `map` alone for the Standard Map preset, `open_field_map`, `highlands_map` and `maze_map` for the others, and `economy_map` and `long_map` for the modes with an economy, the last on the largest Map. `--quality=low` or `high` shows another graphics quality, and `--measure=120` also prints what a frame costs.

Start with `near`, `far` and `edge`, beside the diorama of the world. Then look at `play` for whether Units, health bars and the edge of the Map are easy to see, at `cliffs`, at `map` for bare or crowded spots, and at `far` once more at Low.

### What the graphics quality does

The game does this for every world by itself (`LandDecoration.Level`):

| | Low | Medium | High |
|---|---|---|---|
| **Decoration**, **Groups**, and **Scenery** without **CastsShadow** | 35 % | 75 % | all |
| **Scenery** with **CastsShadow** | all | all | all |
| It casts shadows as far beyond the edge as | 10 m | 10 m | 22 m |
| Lights of scenery | no | no | yes |
| Glow | no | yes | stronger |
| Shade in corners (SSAO) | no | coarse | fine |
| Shadows of the sun, unless the player chose others | one step, to 96 m | four steps, to 160 m | four steps, to 220 m, softer |

So give **CastsShadow** to all that closes the land off, such as trees and large rocks, and leave it off what may get thinner. A group has to look right with a third of its pieces, which its **Ground** helps with. In a frame of the Forest World most of what the land costs is triangles, so save there first: in models that are drawn often, and in **PerHundred**.

## What fills the land

**Fills** lists what covers a large part of the Maps and closes the way until somebody removes it, such as a forest or a field of rocks. Each piece of a fill is a Deposit with a footprint and rules of its own ([ADR 0049](adr/0049-a-fill-is-made-of-deposits.md)). An Environment without **Fills** is open country, and its Maps are what they always were. The Forest World has one in every Match mode, its trees (`ForestWorld/trees.tres`), and so has the Mineral Planet, its rock: `MineralPlanet/ore_rocks.tres` in Short Combat and `stone_rocks.tres` in the longer modes.

A test of something else that needs open ground takes the worlds without any fill from `OpenCountry`. The numbers below are where we start, and playing will change them.

1. Add a `FillDefinition` to **Fills**:

   | Field | Meaning | Trees | Rocks |
   |---|---|---|---|
   | **Id** | What code, tools and LAN snapshots know it by. No file holds it, see below | trees | rocks |
   | **DisplayName** | What Match setup calls it | Woods | Rock fields |
   | **PieceName** | What one piece is called, for "4 trees" | tree | rock |
   | **Models** | What its pieces look like, each a `FillModelDefinition`: the **Model**, how large it is drawn as a share of its file (**Scale**), and what it looks like while it grows up again (**Growth**, such as `fir_growth.tscn`). Each piece takes one by the Map seed and its id, and is 0.88 to 1.14 times that size. Without any it looks like a Deposit of its Good, as large as its footprint. A Good without a **DepositScene**, such as Scrap, needs one here, also in a mass | oaks and firs at 1 | none: **MassLook** |
   | **IsMass**, **MassLook** | True when the pieces join into one mass without gaps ([how](#one-mass-of-rock)), and what that looks like | no | yes, `rock_mass.tres` |
   | **Layout** | How the generator lays it, a `FillLayoutDefinition` in place of the usual one | | `rock_layout.tres` |
   | **FootprintCells** | The width and depth of a piece, in cells of the Build grid | 3 | 3 |
   | **Good** | What a piece gives. One that gives nothing names a Good too | Wood | Ore or Stone |
   | **Light**, **Medium**, **Dense** | Each a `FillAmountDefinition`: **SharePercent** of the Map, and the **Amount** in a piece, which the Deposit yield setting scales | 50 % with 40, 57 % with 30, 66 % with 30 | 30, 37 and 43 %; with 5, 4 and 3 Ore, or 1 Stone |
   | **UsualDensity** | How dense it is while the Host chooses nothing else | Medium | Dense |
   | **SecondsToRemove** | How long one Worker takes for a whole piece, however much is in it | 24 | 45 |
   | **IsGathered** | True when Stations send Workers to it | yes | no |
   | **StationReach** | How far from their Station Workers go to it, in metres. 0 is as far as to any other Deposit (12). A piece holds little, so a Station needs more of them in reach | 18 | |
   | **ReplacesClusters** | True when it takes the place of the Clusters of its **Good**. The generator lays none, and Match setup hides their setting | yes | no |
   | **Returns** | `Never`, `GrowsBack` in a Match mode whose Deposits grow, or `AfterStorm` there ([how](#how-a-fill-comes-back)) | GrowsBack | Never |
   | **Among** | For a fill that stands in groups among the pieces of another ([below](#groups-among-a-fill)) | | |
   | **Covers** | The cover each piece gives | lee, 4 m | |
   | **Height** | How high it reaches for Lightning. 0 draws none and doesn't burn | 5 | 0 |
   | **BlocksSight**, **SightDepth** | Whether nobody sees through a closed part, and how many metres a Unit sees into it | yes, 4 | yes, 4 |

   **The order of the list matters for saved matches.** A Keyframe, and so a Replay, holds the place of a piece's fill in **Fills** of the played mode, not its **Id**. Put a new fill at the end. Taking one out or changing the order makes saved matches read their pieces as another fill, so it needs a new `SimulationVersion`. Map presets and Match settings hold only how dense the fill is.

2. An **Amount** of 0 is fine. Such a piece stands in the way like any other until something removes it, and then its place is open.
3. For another fill in one Match mode, set **Fills** of its `EnvironmentModeDefinition`. As with **RawResources** that list replaces the usual one, so repeat what both have. A mode with a set of its own and no **Fills** is open country. That is how rocks can give Ore in one mode and Stone in the others. Where only the shares differ, repeat the fill and set **FillShares**, a `FillSharesDefinition` with the three shares and the **UsualDensity** of that mode. The trees cover 49, 55 or 60 % in Short Economy and 45, 50 or 55 % in Long Combined, and are dense there unless the Host says otherwise.

**Height** is in the fill because Lightning and fire need to know how high a piece stands, and a Good has only one height for all its Deposits. Rocks that give Ore and trees that give Wood would otherwise be struck, or spared, by the numbers of the Clusters.

**Fire** works differently in a world with a fill (`Match.Fires.cs`). A tree that Lightning hits burns for **FireSeconds** of the Hazard (12). Halfway through, the fire may go over to each grown tree within **FireReach**, with a chance of **FirePercent**, and on from there, up to **FireMost** trees from one strike (12). Then each either burns down, with the chance that **StrikeDepositHarm** and the strength of the Storm give, or stands as it was. One that burns down leaves its place open like one that was felled, and its Wood is lost. Fire harms no Units, buildings or roads, and Workers go on at a tree that burns. A Team learns of a fire only where it sees it. `World/Storm/TreeFires.cs` draws the flames.

The marks of the lee leave out the ground under the trees and the gaps between them (`KnownCover.IsMarked`), and have no line there. What shows is the open ground beside a wood. `res://Tools/wood_storm_pictures.tscn` takes pictures of the marks, a fire and the gap it leaves.

**Bots** go only by the pieces their Side knows (`Bot/BotFillGround.cs`), and look at them again every 6 s. They put a Station where many pieces are in reach (`Bot/StationSites.cs`), clear a site only when no open one is free, after a scout has walked round the Deposit to see what the pieces hide, and cut a way only to an enemy, a building of their own or a Good they can't reach otherwise (`Bot/WayCutter.cs`). Their numbers are the ones from **FillStationGoods** to **DepositWayMaxSeconds** in the Bot tuning of `match_rules.tres`.

A rule about a piece asks its fill, never its Good: use `DepositState.Fill`, or `DepositView.Fill` for what a player knows. A rule that looks for a Deposit as a *place*, to build on, to stand beside or for a Map event, asks `PlaceGood`, which a piece of a fill doesn't have. Use the **Footprint** of the Deposit at hand, never one size for all.

Workers of a Station take a fill back ring by ring around the Station, whichever pieces can be reached, and leave no tunnel (`Match.DepositChoice.cs`). When one is used up before a Worker's load is full, it goes on at the next. A used-up piece is no strange place and counts for no deed. While a player places a Station, the hint says how much of its Good is in reach, as far as the Team knows (`StationSupply`).

Workers clear pieces on an Order or for a site or road that stands on them (`Match.Clearing.cs`, `Match.SiteClearing.cs`). With **CarriesClearedGoods** of the Match mode they bring home each load before they go on (`Match.ClearedLoads.cs`), and it is Short Combat's; otherwise each keeps its first. What nobody has a hand free for lies there for **ClearedGoodsSeconds** of the mode, 0 for not at all. An Order goes by what the Side knows, never by what stands there, as its answer would tell. What a player is shown comes from `ClearingPreview`, which reads only their view.

Where nobody of a Side can walk to a site or to one of the pieces in its way, from an HQ or from where a Unit that can build stands, its Workers cut a way there (`Buildings/SiteWays.cs`, for the match, its preview and that of a LAN Guest). It is the cheapest by the pieces and buildings the Team knows, with clearing counted at **ClearingMetersPerSecond** of the match rules: as many metres of walking as a second of clearing is worth. It starts at whichever finished HQ of the Side makes it cheapest, and at its Units that can build when it has no HQ or no way leads from one. Other buildings are no start. When the player has Units selected that can build and none of them can get to that start, the preview shows the way from where they stand, and the Order to place the building names them so that the site gets the same one. Pieces on the way to another site of the Team cost nothing more, so sites share one. A way never leads through the Cover of a Glade, a closed Ramp, a building of another Side or a site that waits for its own ground. A site without any is refused, and so is a stake nobody can walk to. `MapGeneration/KnownGround.cs` holds the search, which Bots use too, and works the ground out again only when something the Team knows of changes.

The site keeps its way (`BuildingState.Way`), and `BuildingView.Way` shows it to its Team alone. Its Workers look at it every 2 s and whenever they are stuck (`Match.SiteWays.cs`). It stays as it is unless it is closed or another is open. What nobody has seen counts as open ground: where a way goes on beyond that, they walk to the last place seen to find out. When no way is left they stop, and `SiteWayLost` tells the player.

An Order names one piece, an area or a stroke of the brush (`Orders/ClearStroke.cs`): the size of the brush and at most 128 corners, never the pieces. `Player/BrushPath.cs` makes the corners of the way the brush went. A view lists the Clear Orders of its Team (`MatchView.ClearOrders`), queued ones too, and says only where. `Buildings/GroundToClear.cs` adds the ground of its Construction sites, stakes and planned roads, and `ClearingOverlay` marks the pieces of its own view there.

The Minimap shows a fill as areas in the colour of its Good, or in the **MapColour** of its **MassLook**. Deposits of a Good with **IsAreaOnMinimap** (Wood and Stone) show so too where three or more stand close; all others are dots.

`uv run tools/measure_fill_drawing.py` measures a dense fill, `res://Tools/fill_pictures.tscn` saves pictures of it, and `res://Tools/rock_pictures.tscn` more of the rock.

### One mass of rock

With **IsMass** a fill has no gaps and no thin parts (`FillPlot.Mass.cs`): each cell it covers lies under a piece, so it is closed right up to its edge, however narrow it is. Pieces lie side by side, and along the edge partly on each other; a cell opens once all that lie over it are gone. The share is what is solid. A mass goes right up to the edge of the Map, closes slits narrower than three cells that nothing needs, and has at least eight pieces.

`World/Masses/MassView.cs` draws it in place of `DepositBatches`, as columns close together. There is one column for each cell (`MassColumns`), so it looks closed exactly where it is. How high each is follows from the Map as it was generated and never changes. A piece that is broken takes away its own columns and shows the sides of those beside them in **Fresh**. So only the squares of 16 cells that these lie in are built again, one or two for a piece, and a frame spends about 3 ms on that at most. It goes by what the viewer knows, like every Deposit: rock that was broken out of sight stands until its place is seen. A mark, such as that of a Clear Order, is a skin over the columns of its piece.

Clicks and what hides a Unit from the camera follow the columns too. The large crystals on top are only drawn, and go when a piece under them does. Keep the colours of a **MassLook** apart from the Obstacles and Cliffs of its world, and what stands on it apart from the Deposits: the crystals are far larger than a Crystal Deposit and never stand on the ground.

With **IsDrift** the mass is drawn as drifts instead of columns (`DriftField`, `MassMesh.Drift.cs`): soft crests and a bank whose edge swings in and out by half a metre at most, so the cells it covers still read as blocked. It has no ore. **Blocks** are scenes that stand along the edge, such as ice, and go with the piece they stand on. Beyond the edge of the Map drifts run on as columns do.

With **IsHeap** it is drawn as heaps of scrap (`HeapField`, `MassMesh.Heap.cs`): long and steep slopes in turn, a ragged foot that runs out over the ground, and plates on them in the colours of **Plates**, or of **Rust** on rusty stretches. Where somebody dug, plates of bare metal (**Fresh**) show. **Hulls** are large scenes that stick out further in, at least twice **HullReach** apart, and go as soon as a piece under them does. Hulls and **Blocks** become part of the mesh of their square, so they cost no draws; of their materials only the colour counts.

### What it hides

Where **BlocksSight** is on, the fog follows each line of sight (`Fog/FillSight.cs`). It ends once **SightDepth** metres of it have gone through pieces. Gaps don't count, so a thin wood hides less and a felled way opens the view at once.

- Whoever stands on higher ground than a piece looks over it, and so does a manned Watchtower over a wood on its own level.
- Whoever is in the air (`UnitState.IsAloft`: Take Wing, Eject!, Grapple) sees over all of it, and is seen over it. So are balloons.
- Two Units on level ground that see equally far see each other or neither does. The lines of both count (`FogOfWar.IsBehindFill`), so one can show at the edge of the dark. The fog as it is drawn goes by the lines of the Team alone.
- Whoever fires from where woods or rock hide it shows to the Side it fires at for **HighGroundRevealSeconds**, as on a Cliff, buildings too. It doesn't matter what let it see its target. Strikes and abilities show nobody.
- A Team knows every piece that hides something from it. That is how a Guest works out the same fog from its own view as the Host.
- An attacker whose target gets away behind trees goes on to where it was last seen, fighting whom it meets. Without a fill that blocks sight it stops, as before.

A piece that grows up again hides from the moment it stands there.

### How a fill comes back

In a Match mode with a **DepositGrowth** (Short Economy and Long Combined), a removed piece of a fill that **Returns** leaves a *stump*. After **ReturnSeconds** the piece is back, but never on a path in use (`Match.Regrowth.cs`):

- A stump's time starts again whenever anybody on foot is on it or within **PathMargin** (1 m) of it: friend or enemy, neutral creatures too, walking or standing. Whoever is in the air doesn't count, nor do Carts, whose roads keep the ground free anyway.
- For the last **ShootSeconds** (60) a shoot shows beside the stump.
- Roads and planned roads, stakes, buildings, sites and Piles keep their place free for good: no shoot comes up there, and one that is up goes. Once the place is free again, the shoot comes up at once and the piece after **ShootSeconds**.
- If the piece would shut any Unit or building in, the whole time starts again. This is looked at before the shoot and before the piece. One tick searches at most once and brings back at most one piece.
- It comes back with **ReturnShare** of its yield, and where the mode has a **GrownShare** it is young until it has grown up. A young piece closes the way and hides what is behind it, but gives no lee, doesn't burn, and Workers leave it alone unless told otherwise.

A fill that returns `AfterStorm`, such as the snowdrifts of the Long Frost, only comes back with a Storm: its time runs while one is on, and goes on once the shoot is up. In a mode without Storms its places stay open. The card of its stump says that it waits for a Storm.

All this goes for fills alone. Other living Deposits, planted trees among them, come back as [below](#deposits-that-grow-back).

A stump's own time is secret, as it would tell of enemies who passed in the Fog of war. What the card of a stump says comes from `StumpForecast`, which works from the player's views alone: from when they saw the piece gone, or somebody pass. So it says "within", and the piece may be back sooner, but not later unless somebody passes unseen. The shoot is a `DepositYouth`, so Teams see and remember it like the rest of a Deposit.

`World/Growth/TreeStumps.cs` draws all stumps and shoots, and `res://Tools/stump_pictures.tscn` saves pictures of them.

### How the generator lays it

First comes the Map as it would be without a fill, then the fill on top. `FillPlacement` keeps open what has to stay open, covers the rest to the share that was asked for, plants the pieces and closes the gaps between them. Then it opens each way to a Glade, a people or the ground of a Map event that the pieces have made too long for one Side beside the others (**UnfairPerMille** of the place), and covers the rest again:

- Open are a clearing round each HQ, the ground at each Cluster, Glade, Ramp and place kept for a Map event, two winding ways between each pair of neighbouring HQs, small meadows and one large one, and a path to whatever else would be shut in.
- Most of the cover is closed: nobody gets through until somebody removes pieces. The rest is thin, with gaps to walk through. So is every strip narrower than five cells, which would be too narrow to close.
- No way leads over a place kept for a people or a Map event, as something may come to stand there.
- Pieces are planted in no order. Laid side by side they looked like an orchard.
- HQs get about as much ground to build on, as short a way to the first piece and as many pieces in reach. Where one has more, its edge of the wood is cut back. If that isn't enough the next draw is tried, and then the next Map.
- If the share doesn't fit, the Map takes what fits. `GeneratedFill.CoveredPerMille` says how much that is; Match setup says nothing about it. The shares are about as much as fits on a Standard Map of their mode, and smaller Maps with as many Clusters get less.

Give a new layout **MindsLedges**: then one free cell between a cliff and a piece counts as shut where these ways are compared, as it is on the navmesh. The Forest World and the Mineral Planet leave it off, as their Maps would move.

**LongestStraightSide** of a layout gives a fill that is one mass an uneven outline: wherever a side runs along one line for longer than so many metres, a bay of up to **BayDepth** metres is bitten into it, or the mass bulges where the ground before it needs not stay open (`FillPlot.Outline.cs`). With 8 and 5 a side looks natural near by and from high up. Shorter sides make a comb of small teeth, which from high up is as straight as before. Over a sample of Maps about 5 % less is covered, and up to a third less where a Map has little room. At 0, as in every world so far, nothing moves.

The sizes are in **FillLayout** of the Map generation rules (`match_rules.tres`), for every fill that has no **Layout** of its own. **FeatureSize** says how wide woods and open ground are where the fill is light or medium, **DenseFeatureSize** where it is dense: with less cover they alternate more finely, or large open ground would stay. The density (**Light**, **Medium**, **Dense**) belongs to the Map settings and is saved with a Map preset, or left out for the usual one of each mode. `FillPlacementTests` checks a sample of Maps on the navmesh.

### Groups among a fill

A fill with **Among** covers nothing by itself. Its pieces take the places of some pieces of the fill that covers the Map, as the snowy pines do among the drifts, so they close the way where that would have. The `FillGroupDefinition` says which **Fill** that is, how many of its pieces change (**PerMille**), and how many stand together (**Least** to **Most**). **NearHq** is the size of the one group that begins within **HqReach** of each HQ, the same at every one; no other lies that near. Leave the **SharePercent** of its amounts at 0 and put it in **Fills** after the other.

### Frozen water

**Water** of an Environment is a `FrozenWaterDefinition`: ponds that lie where clumps of its fill would be. Nobody builds on them, and who crosses one without a road walks at **SpeedPercent**. Each pond thus opens a way and makes none longer. Keep **SpeedPercent** at 64 or more: then the straight line over a round pond is never slower than the way around, so paths don't have to avoid ponds. **PerMille**, **Least**, **Most** and **NearHq** are as for a group. None opens ground that one only gets to over a place kept free, as everybody would then walk over that place. A world that needs frozen water for a rule of its own, such as ice that breaks, asks `MapTerrain.IsWaterAt`.

**Look** is the material of the ponds, drawn as one uneven patch each (`GroundPatch`, `World/Land/ground_patch.gdshader`). **MapColour** shows them on the Minimap and in the Map preview of Match setup.

Groups and then ponds are laid after everything else, each from a random stream of its own, so adding one to a world moves nothing else on its Maps.

## Deposits for a Match mode

**RawResources** is what every Match mode gets, unless the mode has a set of its own. To give it one:

1. Add an `EnvironmentModeDefinition` to the Environment's **Modes**. **Mode** is the id of a Match mode in `Game/Match/Modes/`.
2. List *all* **RawResources** of that mode, as above. The list replaces the usual one, so repeat what both have, with new sub-resources when the numbers differ. Never change the usual list for this: its order and numbers decide the Maps of Short Combat.
3. Set **DefaultClusters** for each. The built-in Map presets only know the usual counts, so in a mode with its own set each Raw resource gets this number instead. Use at least 4, because a Map for four Sides needs a Cluster near each. Raw resources that form Starter Clusters need 8. Not everything has to: what forms none is laid in sets of one for each Side, each as far from its HQ as the others, and only what is left over goes to the middle. The Restless Dunes have three starters among seven Raw resources.
4. Set **ClusterSpacing** if the Clusters don't fit. It is the least distance between two Clusters, in metres, and 0 keeps the generator's own. The two worlds use 9 for about nine Raw resources.
5. Write a **Description** if the usual one is wrong for that mode. Leave it empty to keep the usual one.
6. Check that the mode's **Buildings** (in its own file) have a Station for every new Raw resource and a factory for what is made of it. Every Faction may place these. A recipe stays only when its inputs can all be had from what the Maps hold and what Factions start with and make. Factories left without a recipe and Stations without a Deposit aren't offered, and the Stockpile doesn't show Goods that only they name, so one list serves every Environment. When several recipes stay, a new factory starts with the first whose Raw resources have Deposits there with full **GatherSpeed**, or else the first.
7. Give the mode a **Weather** when it has no Weather cycle of its own and the world's Storm should come there too. It is a `WeatherDefinition`; **Storms** is after how many of them the Weather is over, and 0 is never. The Restless Dunes have one Dust in Short Combat this way. People need no places inside, so leave **HqPlaces** at 0.
8. Regenerate the shipped numbers. Then run `ProductionWebTests`, which names each recipe whose inputs can't be made in a world and mode, and `ShippedEnvironmentTests`, which generates Maps with every built-in Map preset and Format.

If a Map is too small for its Clusters, Match setup says which ones found no room in place of the preview. Modes that aren't offered can be started from the debug menu.

## Recipes for a Deposit

A `FactoryRecipeDefinition` with **OnDeposit** runs only in a building that stands on a Deposit of that Good and covers all of it. Buildings with such a recipe may be placed there, and no others. The recipe is only in matches whose Map has the Deposit, so the other Environments show no sign of it. A new factory on the Deposit starts with it.

Bots place such a building on the nearest Deposit within `DepositSiteMaxDistance` of their HQ, and in their opening they send a Worker to find one for up to `DepositScoutSeconds` (both in `match_rules.tres`). Without one they build it anywhere, or pass over it when every recipe it has needs a Deposit.

The Gas Vents of the Mineral Planet work this way. In Short Combat they are only places to build on. In Short Economy and Long Combined a Gas Station gathers from them as well. In a mode with an economy it can only do so while no building stands on the vent.

## Deposits that grow back

A Good's **DepositKind** says what becomes of its Deposits: finite, renewable or steady. It counts only in a Match mode with a **DepositGrowth**, which sets the pace. In the others every Deposit is finite.

In a mode whose DepositGrowth has a **GrownShare**, a Good with **GrowsUp** comes back young. Until a Deposit has that share of its Yield it gives no cover, Lightning passes it over and Workers leave it alone unless told otherwise. A building with a **PlantedGood** is a planting: once finished it makes way for such a young Deposit, and it is only offered where the Map has that Good.

## Animals and places worth moving for

Both belong to an `EnvironmentModeDefinition`, so a world has them only in the Match modes that name them. Today that is Long Combined. A match lays them itself once its Map is there ([ADR 0050](adr/0050-a-match-lays-its-animals-and-special-places.md)): they move nothing on a Map, and the same Map seed gives the same ones.

### Animals

1. Make the Unit in `World/Wildlife/<world>/`, a `UnitDefinition` with its scene and icon, and list it in `Data/unit_catalog.tres`. `deer` has no weapon, `stone_grazer` has one. Its description is what the Field Guide says about its habit.
2. Add a `WildlifeDefinition` to **Wildlife** of the mode, as `forest_world.tres` does:

   | Field | Meaning |
   |---|---|
   | **Unit** | The id of the Unit. No two kinds of a world share one |
   | **Habit** | One of the four below, with its numbers |
   | **Groups**, **Count** | How many groups, and how many are in each. Those that defend food have so many groups for each Side, the others on the whole Map |
   | **Leaves**, **LeavesSeconds** | What one leaves where it is killed, and for how long |
   | **BreedsFrom**, **Young**, **Most** | With how many left a group has young after a Storm, how many, and the most it grows to. 0 is never |
   | **SignSeconds**, **SignWithin** | How long before the Omen the group leaves open ground, and how far it looks for a safe place. 0 when it knows nothing |
   | **ClearOfHq** | The least way from where it lives to an HQ, in metres |

3. Pick the habit. `WildlifeRecord.cs` has each rule in full.

   | Habit | What it does | Numbers |
   |---|---|---|
   | `DefendsFoodDefinition` | Lives at one Deposit of **Foods** or at a Pile of it, eats down to **LeavesShare**, and attacks who works within **Radius**, as far as **Reach**. Food put down within **Smells** leads it away | **EatSeconds** for one |
   | `WalksRoundDefinition` | Walks the same round of **Stops** once in each Weather cycle. With a weapon it knocks down buildings of at most **MostHpInWay** and walks round tougher ones, without one it walks round all. It never comes within **ShunRadius** of where one was killed | **Reach** |
   | `TakesGoodsDefinition` | Takes Goods that lie outside within **Radius**, where no fighter is within **GuardRadius**, to a nest of at most **MostInNest** | **NestSeconds** |
   | `WaitsForLoneDefinition` | Never moves in the Calm. Attacks who passes within **Radius** and has nobody of their Team within **TogetherRadius**, as far as **Reach**. In a Storm it may move to another place, within **MovesWithin** | **KeptOffBy**, a kind of cover such as light |

An animal with a **Coat** (**CoatGives**) can be shorn: any Worker of a Side near it does so by itself, and the Goods lie there as a Pile. The coat is back with the next Weather cycle. A dead animal gives what it **Leaves** and no coat.

An animal stops nobody for good. It makes way for Units and building sites, and herds go round what they can't knock down. The food nearest to each HQ is never defended.

### Places worth moving for

1. Make a `FillDefinition` for its pieces, as in [What fills the land](#what-fills-the-land), and add it to **Fills** after the one that covers the Map. Leave **SharePercent** at 0: then it stands only at such places. Two fields are for these:
   - **Rough**: what a piece gives to those who **Clear** it instead of gathering from it, in thousandths of what it still held, and how long that takes. Its own Good is lost.
   - **IsFixed**: nobody can clear it or build on it, as with a spring. Give it **Covers** to warm or shade what is around it.
2. Create `World/Places/<id>.tres`, a `SpecialPlaceDefinition`, and add it to **Places** of the mode. **Pieces** stand together, and a Map has **PerTwoSides** of it for each two Sides, at least **ClearOfHq** from every HQ. **Guard** is a neutral Unit that may wake when somebody begins to gather there. **Find** is what lies there when all of it was gathered and nothing was broken up.
   With **ClearsWithin** it makes its own open ground: no fill is there from the start or comes back within that many metres, as around a hot spring in the snow. It keeps that far from every Glade and from the grounds of Map events, and where there is no fair room for all of them a Map has fewer. That may open ways, so the match then chooses the landings of its Traders anew.
3. The Minimap marks it for every Side that has seen it, and the Field Guide gives it an entry. Both need only its **DisplayName**, **Description** and **Icon**.

### Check them

Regenerate the shipped numbers, then run the tests of `NexusClash.Simulation.Tests.Wildlife`. `WildlifeMapTests` and `PlaceMapTests` lay them on many Maps of each world and Format, and check that they are there, are shared out fairly and close no way. A place that finds too little open ground is left out, so a large **ClearOfHq** or many **Pieces** show as missing places on small Maps.

## Cover by area

**Covers** of an Environment lists the kinds of cover it has, such as the lee of the Forest World ([ADR 0030](adr/0030-cover-is-worked-out-from-its-sources.md)). What gives some is data too: a `CoverDefinition` such as `lee_of_a_tree.tres` in **Covers** of a Good or a building, with its **Share** of the 100 percent a place needs, its **Reach** and its **Spread** to both sides. A Hazard names the kind that keeps it off in **CoveredBy**. A new kind needs code only where a rule asks for it.

## Worlds without air

**Air** of an Environment, or of one of its **Modes**, is an `AirDefinition`: which kind of cover people breathe in, how long a tank lasts and fills, what is kept in hand for the way back, what running out costs, and the building each Side starts with. The buildings that give air have a `CoverDefinition` of that kind, and one with an **AirSupply** needs a Good for it. Only Factions with a need of kind Air carry a tank. Without **Air** a match has no tanks, no such building and nothing about them on the screen.

A **Storm** with a **Round** has Hazards that take turns: each lists its **Turns**, and the Storm is then called after it. **SurgeEverySeconds** makes a Hazard burn out networks and gives players the main switch, **SightPercent** shortens all sight and **WatchPercent** that of a Watchtower without a lit lamp. **BuildingScenes** of its look replace the scenes of buildings that would look wrong there.

## Worlds of cold

**Warmth** of a **Mode** is a `WarmthDefinition` ([ADR 0051](adr/0051-warmth-spreads-from-fires-through-work.md)): which kind of cover is warm, how slow a building in the cold is, how long it takes to freeze shut and to thaw, how close buildings have to stand to touch, and the building with a fire that each Side starts with. Only Factions with a need of kind Warmth freeze. Without **Warmth** a match has no fires and nothing about them on the screen.

**Ground** of it is the material of warm ground. `WarmGroundView` draws it with `GroundPatch` from what the viewer knows, so it shrinks round a low fire once the Storm is there. A fire that burns low glows darker and doesn't smoke.

- **A fire** is a building with a `HearthDefinition`: one **Good** each so many seconds, for as long as it has some. Its `CoverDefinition` of the warm kind has **NeedsWork**, so it is warm only while it burns. An HQ and a hot spring give the same kind of cover without fuel.
- **Work warms what it touches**, from building to building, but only from a source on. A Station that gathers what the fires burn never freezes, so a Side without fuel always has a way out. A world therefore needs Deposits of its fuel.
- **HearthPercent** of a Hazard is how far fires still reach in that Storm, unless they burn double. Each fire has a switch for that.
- A `GaleDefinition` of a Hazard is a wind: it slows who walks against it, hurries who walks with it, shortens the range of weapons and blows loose Goods away. It can come with any other Hazard. **SparesCarts** is for a Hazard that harms only people, so that Carts go on in it.
- **Grounds** names buildings that stand only on a kind of cover, such as a Farm on the soft ground around a hot spring.
- **OpeningShelves** sets how full the Shelves of the Exchange are at the start, in percent of the usual. So a price begins low or high and moves to its usual place with the trade.

A test that takes the **Modes** out of such a world has to take out its **Storm** as well, as its Hazards name kinds of cover that only the modes have.

## Deposits that come

**ComingDeposits** of a **Mode** is a `ComingDepositsDefinition` ([ADR 0052](adr/0052-deposits-that-come-are-announced-places.md)): Deposits that come down at announced places while the match runs. Each is a piece of one of the mode's **Fills**, which needs no **Share** and never covers the Map. The Breaker Fields use all of it.

- **Kinds**: each `ComingKindDefinition` names its **Fill**. **Find** is what lies there once somebody took it apart to the last. **ForEachSide** is how many every Storm brings each Side whatever else comes, and **Weight** is how often it is drawn for the rest. Two kinds may share a Fill and differ in what is inside: nobody can tell them apart before.
- **When**: **PerStorm** with each Storm, between **FirstPercent** and **LastPercent** of its time. **AtSeconds** at fixed times in a mode without Storms, told **NoticeSeconds** before. And whenever a shock has a `BringDepositsDefinition`, which sells each to the highest bidder before it comes, **SoldSeconds** apart.
- **Where**: between **NearHq** and **FarFromHq** metres of way from the HQ it is meant for, and never within **ClearOfHq** of any.
- **On buildings**: in one Storm every player loses one building of about the same worth, or nobody does ([ADR 0054](adr/0054-everybody-loses-a-building-or-nobody-does.md)). This needs no field. Who builds in a ring they know of is warned and does so at their own risk.
- **UnitHarm**, **BuildingHarm** and **StepOffSeconds** are what it does to whatever is under it. With no harm it comes only where there is room.

The Fill of a kind can have a **Mark**, a flat sign of 1 by 1 m that lies in the ring, as large as that; without one a pale shape of the piece does. `coming_deposit_ring.tscn` has the ring and the piece on its way down, `crash_landing.tscn` the impact.

The Fill of a kind needs a **Rough** yield: that is what tearing gives. **SecondsToRemove** is how long one Worker needs to take it apart. A Good that only comes this way needs no Station. In Short Combat the HQ takes it.

Three more fields help a world where the usual chain is broken:

- **CostSwaps** of a **Mode** puts one Good for another in every cost, the roads of a Faction included, as Metal for Ore.
- **Recipes** of a **Mode** may have ids of their own, for what only this world can make.
- **Prices** of a **Mode** gives a Good a price on the Exchange that has none elsewhere, such as Water.

Run `BreakerFieldsTests` after any change: it checks on Maps of every Format that each Side gets the same, as far away. `OverManySeeds` in the Soak category does so for twenty seeds.

## A ceiling that comes down

**Ceiling** of a `ComingDepositsDefinition` is a `CeilingDefinition` ([ADR 0055](adr/0055-a-ceiling-is-cover-that-can-run-out.md)): a Storm then brings its Deposits down where nothing holds the ceiling, and only there. The Hollow Below is such a world.

- **Kind** is the kind of cover that holds it. Rock gives it with a `CoverDefinition` on its **Fill**, and so does a building that is made for it, such as the Prop. Every other finished building holds it for **BuildingReach** metres around, and an HQ for **HqReach**.
- **CellsPerFall** and **MostFalls** say how many places come down: one for so many cells of loose ceiling. They are spread at random over it and shown from the Omen on. A place that somebody props up before it falls is called off.
- **Ground** is the material that marks loose ceiling on the ground, all through the match.
- With **BuildingHarm** 0 such a fall never touches a building, as a finished one holds its own ceiling.

**IsForCover** of a building says that its cover is its only use. A world without that kind of cover doesn't offer it.

**WorkOnlyOnGround** of a **Mode** names those of its **Grounds** whose buildings also stop when their ground is lost. A Farm in the light of a Work Lamp stops when the lamp has no power.

A Hazard with **FromPercent** begins that far into its Storm, so that one can follow another. **LivingWalkPercent** is how fast people who breathe still walk in it.

## A Fill that moves

**MovingFill** of a **Mode** is a `MovingFillDefinition` ([ADR 0057](adr/0057-dunes-bury-and-free-what-lies-under-them.md)): pieces of one of its **Fills** that take a step with the wind in every Storm, and bury what they come to lie on. The dunes of the Restless Dunes do so.

- **ForEachSide** is how many pieces there are for every Side, and **Step** how far one moves, in metres. Where it will go is a Ring from the Omen on.
- **FirstPercent** and **LastPercent** say when in the Storm they move. **StepOffSeconds** is how long before that Units leave the Ring.
- **ClearOfHq** and **FarFromHq** keep them between two distances from the HQs, and a Good in **Spares** is never buried, such as Water.
- A buried building does no work and loses nothing. Clearing the piece away frees it, so the Fill needs **SecondsToRemove**.

## Ground that opens and closes

**TimedGround** of a **Mode** is a `TimedGroundDefinition` ([ADR 0053](adr/0053-timed-ground-is-closed-not-rebuilt.md)): ground that a public clock closes and opens again. The tide of the Drowned Moor is one. Nothing in code says what covers it, so lava or ice can be another.

- **Land** says where: the generator gives each cell a mark by its Elevation level (**LevelMarks**), so a Map of this world has hills and low ground whatever the player chose for Elevation. Every HQ stands on a hill of **HqHillRadius**, and a dry way of **WayWidth** joins them all over a hill of **MiddleHillRadius**, which has to hold the places that are for everybody: a Map whose middle hill is too small has no event ground or neutral people. Those stand where the clock never closes the ground. Glades may lie on ground that closes, and are opened while it is open. Each Good gets one Cluster for every Side, and then as many more as fit.
- **TurnSeconds** and **TurnClosed** are the clock: for how long which marks are closed, as a mask (1 for the first mark, 2 for the second, 4 for the third), over and over. A mode whose turns close nothing has timed ground that only a Storm or a shock touches.
- **WarnSeconds**, **HarmPercent** and **SpareSeconds**: when everybody is told, how much of their HP those lose who are out there when it closes, and how early Workers leave. It never kills.
- The stilts: what they cost, how long they close the building and which marks they withstand. Without any, nobody can build them.
- **OpenLook** and **ClosedLook** are drawn flat on the ground, and the words for the clock (**ClockName**, **OpenText** and the others) appear on the HUD.

A Hazard with **FloodClosed** closes those marks while its Storm is on and for **FloodLingerSeconds** after it, and only those in **FloodOmenClosed** during its Omen, whatever the clock says. Two Hazards with different **Turns** close different ground by turns, and the HUD says which is next.

Ground that **Burns** ([ADR 0058](adr/0058-lava-takes-what-stands-in-its-channel.md)) forgives nothing, such as the channels of the Cinder Reach: what stands there when it closes is lost and who stands there dies. When it opens, its Deposits hold **RenewPercent** of their usual Yield. Within **HeatReach** of it nothing needs fuel. With **GateSeconds** each channel has a gate that sends the next Storm elsewhere for **GateCost**; **GateScene** stands there, and its child `Shut` shows while it is shut. **MarkNames** are what the HUD calls each channel.

**Land** with a **ChannelWidth** has channels instead of hills and low ground: one through the middle with mark 1, and for each Side one **ChannelFromHq** metres from its HQ, with marks from 2 on in Seat order (**OnlyMiddleChannel** leaves those out). Low in **Ground** then means in a channel, and Starter Clusters always lie on dry ground.

A Deposit of a Mode picks its ground with **Ground**, and an animal that stays when its ground closes has **LivesOnTimedGround**.

### Islands

With **OuterRadius** above 0 the **Land** is islands with nothing between them ([ADR 0056](adr/0056-islands-are-ground-that-closes-for-good.md)). **HqHillRadius** and **MiddleHillRadius** are then the islands that never fall, **WayWidth** the width of the bridges between them, and **MostOuter** the number of small ones, at most six. **LevelMarks** stays empty. Bridges have mark 7, so a Hazard with **FloodClosed** 64 closes them. A Deposit with **Ground** Low lies on the small islands, and every other one on those that never fall.

**SteadyRadius** gives a mode with Glades steady islands for them: one beside that of each HQ and one beside the middle, where there is room. It has to be about 0.7 times the **Cells** of a Glade with its **ClearCells** on both sides, and half a metre more. 0 makes none.

**KeelGood** names the Good whose Deposits hold a small island up, and **LeansBelowPercent** says with how much of it left nobody builds there any more. Leave **KeelGood** empty in a mode where no island falls. Such a Deposit must not grow back. Everything that isn't in the keel belongs on firm ground, as a small island takes it along.

Run `TimedLandMapTests` after any change to the land or its Deposits: it checks on Maps of every Format that all HQs stay dry and joined, and that every Side has the same within reach at each state of the ground. Then try more seeds than it does; a Map that fits no preset is an error.

## Shared patience

**Patience** of a **Mode** is a `PatienceDefinition` ([ADR 0059](adr/0059-one-patience-for-all-sides.md)): one number from 0 to 100 for all Sides. **Takes** says what a hundred of each Good out of the land costs, **CareAmounts** and **CarePoints** what a Side can give and what that gains, and **PlantPoints** what planting gains. The numbers are for two Sides; with more of them each counts for less. At each of **Marks** everybody is told. A Storm lasts up to **LongerPercent** longer, by how much patience is missing. At 0 a Storm breaks after **ShakeSeconds**, or in a mode without Storms buildings close for **ClosedSeconds**, and the number starts again at **AfterShake**.

A shock with **MostForWhoTookMost** on its `CloseClaimsDefinition` closes one more building of whoever took the most since the last time. A Hazard with **EdgeReach** breaks buildings so near the edge of the Map, by **EdgeHarmPerMinute** of their HP; HQs stand.

## Shocks

An Environment's **Shocks** hit the Market of a Match mode with shocks, one at a time. A new one is a Resource and needs no code as long as its effects exist.

1. Create `src/NexusClash.Game/Game/Cards/Shocks/<id>.tres`, a `ShockDefinition`. Copy `wet_week.tres` or `flare.tres` as a start.
   - **Id** is saved in Replays. **Description** is the one sentence of the forecast. It must fit both strengths, as nobody knows yet which it is.
   - **Icon** is an SVG in `Game/Cards/Icons/`, drawn by `docs/ideas/modes/art/short-economy/icons.py`.
   - **Mild** and **Hard** are lists of cards (`ShockCardDefinition`). Each card is played on the whole world (**Target** World), or once on each of its **Goods** (**Target** Good). `SlowSourcesDefinition` slows or stops what brings in Goods, `MovePriceDefinition` moves a price, and `CloseClaimsDefinition` closes so many buildings on Claims of every Side for its time. The **StatusText** of the first card that has one is what the Info card of a slowed building says. **NoticeSeconds** delays a card after the shock has begun, and **Seconds** must end it with the shock.
   - **Look** is a `ShockLook`: the light, and a scene that falls or flies around the camera, such as `World/Environments/Weather/rain.tscn`.
2. Add it to **Shocks** of the Environment. With several, each time one is drawn. An Environment without any has none.
3. Name only Goods that the Map holds or that are made from those, and slow only Goods that every Side can get about equally well. Those are what `RawResources` with **FormsStarterClusters** or a fair number of Clusters give. `ShockTests` checks for every shipped Environment that it has a shock and that each Faction can make the Goods it names there.
4. Run `uv run tools/update_shipped_definitions.py` and commit the JSON it writes. Look at the result with `uv run tools/capture_parity.py --shots=hud_forecast,hud_wet_week,hud_flare`.

When shocks come, how long they stay, how likely a hard one is and what reading and Cover cost belong to the Match mode: **Shocks** in `short_economy.tres`. A shock that would still be on shortly before the Closing Bell is left out.

## New rules

A rule that differs between Environments and has no field yet becomes a field on `EnvironmentDefinition`, `RawResourceDefinition` or `FillDefinition` and on their records in the simulation. Simulation and Bot code read it through `Match.Environment` and never compare an Environment's id.

## World modifiers

**Modifiers** of the Environment catalogue are `WorldModifierDefinition`s: only the words, as the rules are in `WorldModifiers` ([ADR 0060](adr/0060-world-modifiers-are-put-in-before-the-match.md)). A new world needs nothing for them: its Storm can be borrowed if it has one. Put the ids of the Factions that its **HardFor** names into **HardForFactions** of the Environment: a random world that is hard for nobody leaves it out.

## Covers and events of one world

A **Cover** of Glades with **Environments** grows only there. With **ClosesInStorm** the Storm shuts its lanes, except those opened in a way with **HoldsOpen**. A `BlastLaneDefinition` with **IsSilent** opens a whole lane after a while without a bang. Give each Cover one way to open it that costs nothing.

A Map event with **Environments** comes only there. `CutSeamDefinition` makes anything that one cuts too long, by data alone.
