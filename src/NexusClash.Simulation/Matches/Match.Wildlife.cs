using System.Collections.Generic;
using System.Numerics;
using NexusClash.Simulation.Combat;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Movement;
using NexusClash.Simulation.Units;
using NexusClash.Simulation.Wildlife;

namespace NexusClash.Simulation.Matches;

/// <summary>
/// The animals of an Environment that has some (<see cref="EnvironmentRecord.Wildlife"/>). Each group has one <see cref="AnimalHabit"/>, looks round
/// twice a second, one group after the other, and gives its animals their <see cref="NeutralGoal"/>s; they carry those out as every neutral Unit
/// does. A world without animals holds and walks none of this. What the habits do is in the files named after them.
/// </summary>
public sealed partial class Match
{
    private const int TicksPerThought = TickRate.TicksPerSecond / 2;

    /// <summary>How long animals wait before they look again for what they found nowhere.</summary>
    private const int SearchSeconds = 10;

    /// <summary>How far apart the animals of a group stand.</summary>
    private const float AnimalSpacing = 1.2f;

    private readonly List<AnimalGroup> _animalGroups = [];

    /// <summary>Every group of animals that still has some, in the order they came.</summary>
    public IReadOnlyList<AnimalGroup> AnimalGroups => _animalGroups;

    /// <summary>What kind of animal <paramref name="unit"/> is; null for everything else.</summary>
    internal WildlifeRecord? AnimalOf(UnitState unit) =>
        unit.Side == SideId.Neutral && Environment.Wildlife.Count > 0 ? Environment.FindAnimal(unit.Definition) : null;

    /// <summary>Settles a group of <paramref name="unit"/>, which the Environment has as animals, at <paramref name="home"/>: how a test or a screenshot stages it.</summary>
    public AnimalGroup StageWildlife(DefinitionId unit, Vector3 home)
    {
        for (int kind = 0; kind < Environment.Wildlife.Count; kind++)
        {
            if (Environment.Wildlife[kind].Unit == unit)
            {
                return SettleAnimals(kind, home);
            }
        }

        throw new System.ArgumentException($"No animal of this Environment is a \"{unit}\".", nameof(unit));
    }

    private AnimalGroup SettleAnimals(int kind, Vector3 home)
    {
        AnimalGroup group = new(kind, home with { Y = GroundHeightAt(home) }) { Round = -1 };
        _animalGroups.Add(group);
        if (Environment.Wildlife[kind].Habit is DefendsFood food)
        {
            LiveAtFood(group, food, home, 0f);
        }

        AddAnimals(group, Environment.Wildlife[kind].Count);
        return group;
    }

    /// <summary>So many more of them, beside the others.</summary>
    private void AddAnimals(AnimalGroup group, int count)
    {
        for (int i = 0; i < count; i++)
        {
            Vector3 place = PlaceInGroup(group, group.Home, group.Animals.Count);
            EntityId id = SpawnNeutral(Environment.Wildlife[group.Kind].Unit, place, NeutralGoal.Stand(place));
            group.Animals.Add(id);
            SendHome(group, group.Animals.Count - 1);
        }
    }

    private void TickWildlife()
    {
        for (int i = 0; i < _animalGroups.Count; i++)
        {
            if ((_tick + i) % TicksPerThought != 0)
            {
                continue;
            }

            AnimalGroup group = _animalGroups[i];
            Shear(group);
            if (HideFromStorm(group))
            {
                continue;
            }

            switch (Environment.Wildlife[group.Kind].Habit)
            {
                case WalksRound walk:
                    WalkRound(group, walk);
                    break;
                case TakesGoods takes:
                    TakeGoods(group, takes);
                    break;
                case WaitsForLone waits:
                    WaitForLone(group, waits);
                    break;
                case DefendsFood food:
                    DefendFood(group, food);
                    break;
            }
        }
    }

    /// <summary>Has the whole group live where its <see cref="AnimalGroup.Home"/> is now.</summary>
    private void SendHome(AnimalGroup group)
    {
        for (int i = 0; i < group.Animals.Count; i++)
        {
            SendHome(group, i);
        }
    }

    private void SendHome(AnimalGroup group, int index)
    {
        UnitState animal = GetUnit(group.Animals[index]);
        Vector3 place = PlaceInGroup(group, group.Refuge ?? (group.IsAtRest ? group.Home : group.Route[group.Step]), index);
        float reach = Environment.Wildlife[group.Kind].Habit switch
        {
            DefendsFood food => food.Reach,
            WalksRound walk => walk.Reach,
            WaitsForLone waits => waits.Reach,
            _ => 0f,
        };
        animal.Neutral!.Follow(NeutralGoal.Retaliate(reach, place), animal.Position);
    }

    /// <summary>Where the <paramref name="index"/>th of a group stands round <paramref name="center"/>: on free ground beside what stands there.</summary>
    private Vector3 PlaceInGroup(AnimalGroup group, Vector3 center, int index)
    {
        float clear = group.Refuge == null && _deposits.TryGet(group.Food, out DepositState? food) ? SimMath.Max(food.Footprint.X, food.Footprint.Y) * 0.5f : 0f;
        int around = SimMath.Max(1, (int)(2 * SimMath.Pi * (clear + AnimalSpacing) / AnimalSpacing));
        float radius = clear + (AnimalSpacing * (1 + (index / around)));
        Vector3 spot = center + (Direction(index % around * 2 * SimMath.Pi / around) * radius);
        Vector3 place = TrySampleNavMesh(spot, Definitions.Rules.OpeningWorkerSampleDistance, out Vector3 sampled) ? sampled : spot;
        return place with { Y = GroundHeightAt(place) };
    }

    /// <summary>An animal is dead: it leaves what it was made of, and its group is one fewer.</summary>
    private void LoseAnimal(UnitState unit)
    {
        if (AnimalOf(unit) is not WildlifeRecord kind || _animalGroups.Find(group => group.Animals.Contains(unit.Id)) is not AnimalGroup home)
        {
            return;
        }

        home.Animals.Remove(unit.Id);
        home.Shorn.Remove(unit.Id);
        if (kind.Habit is WalksRound walk)
        {
            Shun(home, walk, unit.Position);
            SendHome(home);
        }

        foreach (GoodAmount left in kind.Leaves)
        {
            DropPile(left.Good, unit.Position, left.Amount, kind.LeavesSeconds);
        }

        if (home.Animals.Count == 0)
        {
            _animalGroups.Remove(home);
        }
    }

    /// <summary>An animal that made way stands there from now on, until its group goes elsewhere: it would only come back otherwise.</summary>
    private void StayAside(UnitState unit, Vector3 place)
    {
        if (AnimalOf(unit) != null)
        {
            unit.Neutral!.Post = place;
        }
    }

    /// <summary>After a Storm the groups that are large enough have young.</summary>
    private void BreedAnimals()
    {
        foreach (AnimalGroup group in _animalGroups)
        {
            WildlifeRecord kind = Environment.Wildlife[group.Kind];
            if (kind.BreedsFrom > 0 && group.Animals.Count >= kind.BreedsFrom)
            {
                AddAnimals(group, SimMath.Min(kind.Young, kind.Most - group.Animals.Count));
            }
        }
    }

    /// <summary>Sets every animal of the group that fights nobody on <paramref name="foe"/>.</summary>
    private void SetOn(AnimalGroup group, EntityId foe)
    {
        foreach (EntityId id in group.Animals)
        {
            UnitState animal = GetUnit(id);
            if (animal.Weapon is WeaponState { Target.IsLive: false })
            {
                animal.Neutral!.Attacker = foe;
            }
        }
    }

    /// <summary>Whom one of the group fights already; none when it is at peace.</summary>
    private EntityId FoeOf(AnimalGroup group)
    {
        foreach (EntityId id in group.Animals)
        {
            UnitState animal = GetUnit(id);
            if (animal.Weapon is WeaponState { Target.IsLive: true } weapon)
            {
                return weapon.Target.Id;
            }

            if (!animal.Neutral!.Attacker.IsNone)
            {
                return animal.Neutral.Attacker;
            }
        }

        return EntityId.None;
    }

    private void WalkWildlife(IStateWalker walker)
    {
        if (Environment.Wildlife.Count > 0)
        {
            WalkList(walker, _animalGroups, group =>
            {
                AnimalGroup walked = group ?? new AnimalGroup();
                walked.Walk(walker);
                return walked;
            });
        }
    }
}
