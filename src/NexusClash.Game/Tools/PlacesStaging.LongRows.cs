namespace NexusClash.Tools;

/// <summary>The rows of scenes of the Forbidden Glades, the Ruins and Relics, and the Map events of Long matches.</summary>
internal static partial class PlacesStaging
{
    private static Place[] Forbidden =>
    [
        new(Glades + "OldShoulder/giant_asleep.tscn", -8f, -4.5f, 180f, "Chains"),
        new(Glades + "OldShoulder/giant.tscn", -9.5f, 4.5f, 200f),
        new(Glades + "ChainedStar/chained_star.tscn", 1.5f, -4f, 180f),
        new(Glades + "KnockingDoor/knocking_door.tscn", 8.5f, -5f, 180f),
        new(Glades + "KnockingDoor/warden.tscn", 7.2f, -8f, 160f),
        new(Glades + "KnockingDoor/husk.tscn", 8.5f, -7.6f, 180f),
        new(Glades + "KnockingDoor/prisoner.tscn", 9.6f, -7.6f, 200f),
        new(Glades + "LaterClock/later_clock.tscn", 9f, .5f, 180f),
        new(Glades + "LaterClock/old_worker.tscn", 8.2f, -.8f, 180f),
        new(Glades + "GreenHeart/green_heart.tscn", 4f, 3f, 180f),
        new(Glades + "EmptyCourt/empty_court.tscn", -.5f, 4f, 180f),
        new(Glades + "Ruins/nail.tscn", -5f, 5f),
        new(Glades + "Ruins/mould.tscn", 8.5f, 5f, 180f),
        new(Glades + "Ruins/deep_cellar.tscn", 12f, 3.4f, 180f),
        new(Glades + "Ruins/road_lamp.tscn", -4f, -.6f, 180f),
        new(Glades + "Relics/honest_bell.tscn", -1.5f, .6f, 180f),
        new(Glades + "Relics/honest_bell.tscn", -2.6f, .6f, 180f, "Cloth"),
        new(Glades + "Relics/empty_coat.tscn", -.4f, .6f, 180f),
        new(Glades + "Relics/slow_hour.tscn", .6f, .6f),
        new(Glades + "Relics/pocket_star.tscn", 1.5f, .6f),
        new(Glades + "ChainedStar/star_cold.tscn", 2.4f, .6f),
    ];

    private static Place[] Long =>
    [
        new(Events + "Keep/keep.tscn", -10f, -4f, 180f, "Flag"),
        new(Events + "People/bandit.tscn", -10f, -7.6f, 180f),
        new(Events + "Paymaster/pay_wagon.tscn", -5f, -4.5f, 200f),
        new(Events + "Paymaster/pay_chest.tscn", -3.2f, -5f, 180f),
        new(Events + "People/pay_guard.tscn", -3.4f, -6f, 180f),
        new(Events + "QuestionMachine/question_machine.tscn", 0f, -6f, 180f, "Jam"),
        new(Events + "TruceFair/fair_stall.tscn", 3.6f, -6.6f, 180f),
        new(Events + "TruceFair/trader_stall.tscn", 6.2f, -6.6f, 180f),
        new(Events + "TruceFair/white_stones.tscn", 3.6f, -8.4f),
        new(Events + "TwoKeys/vault.tscn", 10f, -5f, 180f),
        new(Events + "TwoKeys/key_post.tscn", 7.6f, -4f, 180f),
        new(Events + "Dam/dam.tscn", 3f, -1f, 180f, "Scaffold2", "Crack2"),
        new(Events + "Dam/dam.tscn", 11f, 1f, 180f, "Broken", "Model,Lake,Crack1,Crack2"),
        new(Events + "ChampionsRing/champions_ring.tscn", -5f, 3.5f, 180f),
        new(Events + "Refugees/refugee_camp.tscn", 4f, 5.5f, 180f),
        new(Events + "People/refugee_a.tscn", 4.8f, 4.4f, 180f),
        new(Events + "People/refugee_b.tscn", 3.2f, 4.4f, 180f),
    ];

    private static Place[] Walkers =>
    [
        new(Events + "Colossus/colossus_stalled.tscn", -8f, -3f, 180f),
        new(Events + "Colossus/colossus.tscn", -9f, 5f, 200f),
        new(Events + "Colossus/colossus_wreck.tscn", -2.5f, -4f, 180f),
        new(Events + "RoadEater/road_eater.tscn", 3.5f, -4f, 180f),
        new(Events + "RoadEater/road_crack.tscn", 5.9f, -4f),
        new(Events + "RoadEater/war_drum.tscn", 1f, -6.5f, 180f),
        new(Events + "WalkingOak/walking_oak.tscn", 8.5f, -3f, 180f),
        new(Events + "WalkingOak/oak_felled.tscn", 9f, 3f, 180f),
        new(Events + "BoarYear/boar.tscn", -3f, 1f, 160f),
        new(Events + "BoarYear/boar.tscn", -2f, 1.6f, 170f),
        new(Events + "BoarYear/boar.tscn", -3.4f, 2.4f, 190f),
        new(Events + "BoarYear/boar.tscn", -2.3f, 3f, 180f),
        new(Events + "BoarYear/eaten_field.tscn", -3f, -.2f),
        new(Events + "SingingSeam/singing_seam.tscn", 2f, 2f, 180f, "Crack1,Crack2"),
        new(Events + "SingingSeam/singing_seam.tscn", 2f, 6f, 180f, "Dust", "Crystal1,Crystal2,Crystal3,Crystal4,Crystal5,Crystal6,Crystal7,Crystal8"),
    ];
}
