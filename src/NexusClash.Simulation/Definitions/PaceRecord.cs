namespace NexusClash.Simulation.Definitions;

/// <summary>
/// How a Match mode slows its fights down: what the shipped numbers of every Unit, weapon and ability are multiplied by. It is worked into the
/// definitions the match plays with (<see cref="MatchDefinitions.PlayedIn"/>), so whoever reads those reads what counts. What buildings
/// stand and Carts take stays as it is, and so does armour.
/// </summary>
public sealed record PaceRecord
{
    /// <summary>How fast Units go.</summary>
    public float Speed { get; init; } = 1f;

    /// <summary>How many HP Units have.</summary>
    public float Hp { get; init; } = 1f;

    /// <summary>What weapons, abilities and explosions of Cranked buildings do.</summary>
    public float Damage { get; init; } = 1f;

    /// <summary>How many HP Units get back.</summary>
    public float Healing { get; init; } = 1f;

    public int HpOf(int hp) => Scaled(hp, Hp);

    public int DamageOf(int damage) => Scaled(damage, Damage);

    public int HealingOf(int hp) => Scaled(hp, Healing);

    /// <summary>To the nearest whole number, and never down to nothing.</summary>
    private static int Scaled(int amount, float factor) => amount <= 0 ? amount : SimMath.Max(1, (int)SimMath.Floor((amount * (double)factor) + 0.5));

    /// <summary><paramref name="hero"/> with abilities that hurt and heal as much as they do at this pace.</summary>
    internal HeroRecord? Of(HeroRecord? hero)
    {
        if (hero == null)
        {
            return null;
        }

        AbilityRecord[] abilities = [.. hero.Abilities];
        for (int i = 0; i < abilities.Length; i++)
        {
            abilities[i] = abilities[i] with { Effect = Of(abilities[i].Effect) };
        }

        return new HeroRecord([.. abilities]);
    }

    /// <summary>Every kind of effect that names damage or HP has a line here; a test finds one that is missing.</summary>
    private AbilityEffect Of(AbilityEffect effect) => effect switch
    {
        SalvageAura aura => aura with { Hp = HealingOf(aura.Hp) },
        PiercingLine line => line with { Damage = DamageOf(line.Damage), DamagePerGood = line.DamagePerGood * Damage },
        DamageStorm storm => storm with { Damage = DamageOf(storm.Damage) },
        RocketVolley volley => volley with { Damage = DamageOf(volley.Damage) },
        LeaveBody body => body with { Damage = DamageOf(body.Damage) },
        RiggedBuildings rigged => rigged with { Damage = DamageOf(rigged.Damage) },
        StickyBomb bomb => bomb with { Damage = DamageOf(bomb.Damage), NearDamage = DamageOf(bomb.NearDamage) },
        RollingBarrel barrel => barrel with { Damage = DamageOf(barrel.Damage) },
        SwarmUnit swarm => swarm with { DamagePerSecond = DamageOf(swarm.DamagePerSecond) },
        HoardHealth health => health with { HpPerLevel = HpOf(health.HpPerLevel) },
        BurningLine fire => fire with { Damage = DamageOf(fire.Damage), PulseDamage = DamageOf(fire.PulseDamage) },
        FlyToPoint flight => flight with { Damage = DamageOf(flight.Damage) },
        FlyAtUnit flight => flight with { Damage = DamageOf(flight.Damage), DamagePerMetre = flight.DamagePerMetre * Damage },
        GrowingHits hits => hits with { BonusPerHit = DamageOf(hits.BonusPerHit), MaxBonus = DamageOf(hits.MaxBonus) },
        LayTrap trap => trap with { Damage = DamageOf(trap.Damage) },
        BladeFan fan => fan with { Damage = DamageOf(fan.Damage) },
        SwingToEdge swing => swing with { Damage = DamageOf(swing.Damage) },
        BladeFlurry flurry => flurry with { Damage = DamageOf(flurry.Damage), WeakestDamage = DamageOf(flurry.WeakestDamage) },
        _ => effect,
    };
}
