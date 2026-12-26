namespace NexusClash.Tools;

/// <summary>The rows of scenes of the neutral peoples and of the chains of events.</summary>
internal static partial class PlacesStaging
{
    private const string Peoples = "res://Game/World/Peoples/";

    private static Place[] Settlements =>
    [
        new(Peoples + "LongWicks/wick_hut.tscn", -10f, -5f, 180f),
        new(Peoples + "LongWicks/long_wick.tscn", -8f, -5.6f, 180f),
        new(Peoples + "LongWicks/wick_lamp.tscn", -7.2f, -4.6f, 180f),
        new(Peoples + "MothAbbey/moth_abbey.tscn", -3.5f, -5.5f, 180f),
        new(Peoples + "MothAbbey/moth_monk.tscn", -3.4f, -8.2f, 180f),
        new(Peoples + "DryFerry/dry_ferry.tscn", 4f, -5f, 180f),
        new(Peoples + "DryFerry/ferry_lighter.tscn", 7.6f, -6.5f, 150f, "Load"),
        new(Peoples + "DryFerry/ferryman.tscn", 1.2f, -7.8f, 180f),
        new(Peoples + "DryFerry/river_bed.tscn", 3f, -8.6f, 180f),
        new(Peoples + "SlowCourt/slow_court.tscn", 11f, -3f, 180f),
        new(Peoples + "RetiredRegiment/retired_regiment.tscn", -6f, 3.5f, 180f),
        new(Peoples + "RetiredRegiment/veteran.tscn", -5.6f, 0.6f, 180f),
        new(Peoples + "UnpackedCircus/circus_stage.tscn", 2.5f, 3.5f, 180f),
        new(Peoples + "UnpackedCircus/ringmaster.tscn", 3.4f, 1f, 180f),
        new(Peoples + "UnpackedCircus/acrobat.tscn", 2.2f, 1f, 180f),
        new(Peoples + "UnpackedCircus/circus_wagon.tscn", 6.6f, 3f, 150f),
        new(Peoples + "Flags/flag_long_wicks.tscn", 9.4f, 0.8f, 180f),
        new(Peoples + "Flags/flag_moth_abbey.tscn", 10.9f, 0.8f, 180f),
        new(Peoples + "Flags/flag_dry_ferry.tscn", 12.4f, 0.8f, 180f),
        new(Peoples + "Flags/flag_slow_court.tscn", 9.4f, 3.4000000000000004f, 180f),
        new(Peoples + "Flags/flag_retired_regiment.tscn", 10.9f, 3.4000000000000004f, 180f),
        new(Peoples + "Flags/flag_unpacked_circus.tscn", 12.4f, 3.4000000000000004f, 180f),
    ];

    private static Place[] Chains =>
    [
        new(Events + "TheEgg/egg_crater.tscn", -8f, -4f, 180f),
        new(Events + "TheEgg/egg_crater.tscn", -8f, 2.2f, 180f, "Shell,Scales", "Egg"),
        new(Events + "TheEgg/egg.tscn", -2.5f, -3f, 180f, "Ropes"),
        new(Events + "TheEgg/egg_child.tscn", -4f, 1.4f, 170f),
        new(Events + "TheEgg/egg_mother.tscn", -3f, 7f, 250f),
        new(Events + "TheHeir/heir.tscn", 1.4f, -5f, 180f),
        new(Events + "TheHeir/heir_hen.tscn", 2.1f, -5.6f, 160f),
        new(Events + "TheHeir/heir_suitcase.tscn", 0.6f, -5.2f, 150f),
        new(Events + "TheHeir/old_nurse.tscn", 3f, -5f, 180f),
        new(Events + "TheHeir/envoy.tscn", 4f, -5f, 180f),
        new(Events + "TheHeir/title_shop.tscn", 2.4f, -2.2f, 180f),
        new(Events + "TheHeir/paper_crown.tscn", 0.8f, -2.6f, 180f),
        new(Events + "TheCompany/company_table.tscn", 7f, -6f, 180f),
        new(Events + "TheCompany/company_agent.tscn", 7f, -5.1f, 180f),
        new(Events + "TheCompany/company_shop.tscn", 10f, -4.6f, 180f),
        new(Events + "TheCompany/company_workshop.tscn", 6.6f, -1f, 180f),
        new(Events + "TheCompany/company_plot.tscn", 6.5f, -1f, 180f),
    ];
}
