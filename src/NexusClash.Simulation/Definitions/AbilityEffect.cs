using System;
using System.Collections.Generic;

namespace NexusClash.Simulation.Definitions;

/// <summary>
/// What an ability does, with its numbers: the match picks the behaviour by the record's type, so a
/// Hero's kit is data. Radii are in metres from the Hero (or the point cast at) to a Unit's or a
/// building's edge. "Friendly" is the Hero's Team for what only helps; an effect that changes what
/// Units do takes only its own Side's.
/// </summary>
public abstract record AbilityEffect
{
    /// <summary>What it does when it is cast <paramref name="share"/> stronger (<see cref="Rhythm"/>), 0.2 for 20%; itself for one that nothing strengthens.</summary>
    internal virtual AbilityEffect StrongerBy(float share) => this;

    /// <summary>Refuses numbers with which it would do nothing, never end or do the opposite, in the name of its <paramref name="owner"/>. An effect checks its own here.</summary>
    internal virtual void RequireSane(string owner)
    {
    }

    protected static void Require(bool isSane, string owner, string otherwise)
    {
        if (!isSane)
        {
            throw new ArgumentException($"{owner} {otherwise}.");
        }
    }
}

/// <summary>Passive: friendly <paramref name="Units"/> nearby deal more damage the lower their HP, up to <paramref name="MaxBonus"/> of their damage as it nears 0.</summary>
public sealed record WoundedDamageAura(float Radius, float MaxBonus, ValueList<DefinitionId> Units) : AbilityEffect;

/// <summary>
/// Cast: the Side's <paramref name="Units"/> within the radius move and fire faster for
/// <paramref name="Seconds"/>, then do both at <paramref name="TiredFactor"/> of their own rate for as long again.
/// </summary>
public sealed record OverclockBurst(float Radius, float Seconds, float MoveFactor, float FireFactor, float TiredFactor, ValueList<DefinitionId> Units) : AbilityEffect;

/// <summary>Cast at a point: <paramref name="Building"/> stands there at once, for at most <paramref name="Seconds"/>.</summary>
public sealed record DeployBuilding(DefinitionId Building, float Seconds) : AbilityEffect;

/// <summary>Passive: friendly buildings nearby work <paramref name="Factor"/> times as fast; only <paramref name="Buildings"/>, or all when it is empty.</summary>
public sealed record WorkSpeedAura(float Radius, float Factor, ValueList<DefinitionId> Buildings) : AbilityEffect;

/// <summary>Cast on a building: it works <paramref name="Factor"/> times as fast for <paramref name="Seconds"/>, then rests for <paramref name="RestSeconds"/>.</summary>
public sealed record WorkBurst(float Factor, float Seconds, float RestSeconds) : AbilityEffect;

/// <summary>Passive: the Hero gets <paramref name="Hp"/> back whenever one of the friendly <paramref name="Units"/> nearby is destroyed.</summary>
public sealed record SalvageAura(float Radius, int Hp, ValueList<DefinitionId> Units) : AbilityEffect;

/// <summary>
/// Active: the Hero stands as a wall <paramref name="Width"/> by <paramref name="Depth"/> metres across
/// the way it faces. The wall blocks every Unit's way and takes the enemy shots that cross it; the Hero can't move or attack.
/// </summary>
public sealed record StandAsWall(float Width, float Depth) : AbilityEffect;

/// <summary>Cast: enemy Units nearby are dragged towards the Hero at <paramref name="Speed"/> metres per second for <paramref name="Seconds"/>.</summary>
public sealed record MagnetPull(float Radius, float Seconds, float Speed) : AbilityEffect;

/// <summary>
/// Passive: while Idle within <paramref name="PickupRange"/> of a Deposit the Hero takes one of its Good
/// every <paramref name="SecondsPerGood"/>, up to <paramref name="Capacity"/>, and puts them into its
/// Side's Goods on coming within <paramref name="DropRange"/> of its HQ or a Station for that Good.
/// With <paramref name="IsFair"/> it leaves alone what a <see cref="FetchFromDeposit"/> that is fair does.
/// </summary>
public sealed record PassiveHauling(float PickupRange, float DropRange, float SecondsPerGood, int Capacity, bool IsFair = false) : AbilityEffect;

/// <summary>Cast on a building: for <paramref name="Seconds"/> it loses no HP to attacks and does no work.</summary>
public sealed record BraceBuilding(float Seconds) : AbilityEffect;

/// <summary>Passive: other friendly Units deal <paramref name="DamageBonus"/> more of their damage to what the Hero struck within the last <paramref name="Seconds"/>.</summary>
public sealed record FocusDamage(float DamageBonus, float Seconds) : AbilityEffect;

/// <summary>Cast: the Side's <paramref name="Units"/> nearby block every shot for <paramref name="Seconds"/>, moving at <paramref name="MoveFactor"/> of their speed.</summary>
public sealed record BlockShots(float Radius, float Seconds, float MoveFactor, ValueList<DefinitionId> Units) : AbilityEffect;

/// <summary>Cast: the Side's <paramref name="From"/> nearby are <paramref name="To"/> for <paramref name="Seconds"/>, then go back to what they were and did.</summary>
public sealed record TemporaryJob(float Radius, float Seconds, DefinitionId From, DefinitionId To) : AbilityEffect;

/// <summary>Passive: Retraining goes <paramref name="Factor"/> times as fast in all the Side's buildings, not its allies'.</summary>
public sealed record RetrainSpeed(float Factor) : AbilityEffect;

/// <summary>Cast on a building: the Side's Units nearby that can build drop their work to build it, or to repair it by <paramref name="RepairHpPerSecond"/> each.</summary>
public sealed record CallBuilders(float Radius, float RepairHpPerSecond) : AbilityEffect;

/// <summary>Passive: friendly <paramref name="Units"/> nearby fire without using their Magazine with <paramref name="Chance"/>.</summary>
public sealed record FreeShotAura(float Radius, float Chance, ValueList<DefinitionId> Units) : AbilityEffect;

/// <summary>
/// Cast towards a point: a line <paramref name="Width"/> metres wide hits every enemy on it. It takes up to
/// <paramref name="MaxGoods"/> of <paramref name="Good"/>, whatever the Side has, and each adds to its base damage and length.
/// </summary>
public sealed record PiercingLine(float Width, int Damage, float Length, DefinitionId Good, int MaxGoods, float DamagePerGood, float LengthPerGood) : AbilityEffect;

/// <summary>Cast at a point: every <paramref name="PulseSeconds"/> for <paramref name="Seconds"/>, enemies within the radius take <paramref name="Damage"/>.</summary>
public sealed record DamageStorm(float Radius, float Seconds, float PulseSeconds, int Damage) : AbilityEffect
{
    internal override void RequireSane(string owner) => Require(PulseSeconds > 0f && AttackFactor is > 0f and <= 1f, owner, "never strikes, or speeds up the enemies it should slow");

    /// <summary>How fast enemy Units and Turrets within the radius attack, as a share of their own rate.</summary>
    public float AttackFactor { get; init; } = 1f;

    /// <summary>How far the Hero's Team sees from its middle, in metres; 0 for not at all.</summary>
    public float SightRange { get; init; }

    /// <summary>With more than 0, casting it again while it lasts sends it to the new point at so many metres per second, whatever the cooldown, which goes on as it was. Its time goes on too.</summary>
    public float MoveSpeed { get; init; }
}

/// <summary>Cast at an explored point: a portal at the Hero and one there are linked for <paramref name="Seconds"/>. A Unit of any Side that is sent into one comes out at the other.</summary>
/// <param name="ExitRings">How far from the other mouth it may come out, in metres, nearest first.</param>
/// <param name="ExitSteps">How many places round each ring it may come out at.</param>
public sealed record PortalPair(float Radius, float Seconds, ValueList<float> ExitRings, int ExitSteps) : AbilityEffect;

/// <summary>
/// Cast on or around the Hero, or at a point: <paramref name="Conditions"/> on every Unit it works on, which it also
/// pushes <paramref name="PushMetres"/> straight away from the middle when that is more than 0. Cast on a Unit, it
/// works on that one alone, whatever <paramref name="Affected"/> and <paramref name="Radius"/> say, and pushes it away from the Hero.
/// </summary>
/// <param name="Units">The kinds of Unit it works on; all of them when empty.</param>
/// <param name="PushSpeed">How fast a pushed Unit goes, in metres per second.</param>
public sealed record AffectUnits(
    AffectedUnits Affected, float Radius, ValueList<DefinitionId> Units, ValueList<UnitCondition> Conditions, float PushMetres = 0f, float PushSpeed = 0f) : AbilityEffect
{
    internal override void RequireSane(string owner)
    {
        Require(PushMetres >= 0f && (!(PushMetres > 0f) || PushSpeed > 0f), owner, "pushes without a distance or a speed");
        UnitCondition.RequireSane(Conditions, owner);
    }

    internal override AbilityEffect StrongerBy(float share)
    {
        List<UnitCondition> conditions = [];
        foreach (UnitCondition condition in Conditions)
        {
            conditions.Add(condition.StrongerBy(share));
        }

        return this with { Conditions = [.. conditions], PushMetres = PushMetres * (1f + share) };
    }
}

/// <summary>
/// Cast at a point: the Hero leaps there over any Unit, and lands on the nearest free ground. It can't act on the way.
/// One whose way leads over what it can't cross is refused.
/// </summary>
/// <param name="Speed">Metres per second.</param>
/// <param name="OverBuildings">Whether it also crosses buildings and Deposits.</param>
/// <param name="OverCliffs">Whether it also crosses Cliffs.</param>
public sealed record LeapToPoint(float Speed, bool OverBuildings, bool OverCliffs) : AbilityEffect
{
    internal override void RequireSane(string owner) => Require(Speed > 0f, owner, "leaps without a speed");
}

/// <summary>
/// Passive: the Hero takes every Pile of <paramref name="Good"/> within the radius. Each Good first goes into the body it lost
/// (<see cref="LeaveBody"/>), then becomes <paramref name="ArmourPerGood"/> armour up to <paramref name="MaxArmour"/>, and with full armour goes to its Side's Goods.
/// </summary>
public sealed record PileArmour(DefinitionId Good, float Radius, int ArmourPerGood, int MaxArmour) : AbilityEffect
{
    internal override void RequireSane(string owner) => Require(ArmourPerGood >= 1, owner, "gets no armour for its Goods");
}

/// <summary>
/// Cast at an explored point: <paramref name="Rockets"/>, and one more for every <paramref name="ArmourPerRocket"/> armour the Hero has, land within
/// <paramref name="SpreadRadius"/> of it. Each does <paramref name="Damage"/> to every enemy within <paramref name="BlastRadius"/> of where it lands.
/// </summary>
public sealed record RocketVolley(int Rockets, int ArmourPerRocket, float SpreadRadius, float BlastRadius, int Damage) : AbilityEffect
{
    internal override void RequireSane(string owner) => Require(ArmourPerRocket >= 1, owner, "gets rockets for no armour");
}

/// <summary>
/// Cast at a point: the Hero's body blows up, for <paramref name="Damage"/> to enemies within <paramref name="BlastRadius"/>, and its armour with it, while the
/// Hero makes <paramref name="Leap"/> there as an <paramref name="OnFoot"/>. It has its body back, with the HP that had, once it has <paramref name="RebuildGoods"/> of
/// <paramref name="Good"/>: from Piles (<see cref="PileArmour"/>) or, inside its Hero building, from its Side's Goods. The cooldown starts then.
/// </summary>
/// <param name="OnFoot">The Unit it is meanwhile, itself no Hero: the Hero's abilities stay with it.</param>
public sealed record LeaveBody(DefinitionId OnFoot, int Damage, float BlastRadius, LeapToPoint Leap, DefinitionId Good, int RebuildGoods) : AbilityEffect
{
    internal override void RequireSane(string owner)
    {
        Require(RebuildGoods >= 1, owner, "gets its body back for no Goods");
        Leap.RequireSane(owner);
    }
}

/// <summary>Passive: Piles of <paramref name="Good"/> within the radius roll straight towards the Hero at <paramref name="Speed"/> metres per second, up to a Cliff or a building.</summary>
public sealed record PileMagnet(DefinitionId Good, float Radius, float Speed) : AbilityEffect;

/// <summary>Cast: the Side's buildings nearby that can be Cranked work as if they were for <paramref name="Seconds"/>, without wearing down.</summary>
public sealed record KickCranks(float Radius, float Seconds) : AbilityEffect;

/// <summary>
/// Passive: a building of the Hero's own Side that is destroyed within the radius does <paramref name="Damage"/> to enemies within
/// <paramref name="BlastRadius"/> of its edge, and the explosion of a Cranked one there hurts enemies alone. One its owner takes down does neither.
/// </summary>
public sealed record RiggedBuildings(float Radius, float BlastRadius, int Damage) : AbilityEffect;

/// <summary>
/// Cast on an enemy Unit: a bomb sticks to it and after <paramref name="Seconds"/> does <paramref name="Damage"/> to it, wherever it is then,
/// and <paramref name="NearDamage"/> to other enemies within <paramref name="BlastRadius"/>. When the Unit dies first, it goes off where that fell.
/// </summary>
public sealed record StickyBomb(float Seconds, int Damage, float BlastRadius, int NearDamage) : AbilityEffect
{
    internal override void RequireSane(string owner) => Require(Seconds > 0f, owner, "would never go off");
}

/// <summary>
/// Cast in a direction: a barrel rolls up to <paramref name="Length"/> metres at <paramref name="Speed"/> metres per second. The first enemy, building,
/// Deposit, Obstacle or Cliff in its way sets it off, for <paramref name="Damage"/> to enemies within <paramref name="BlastRadius"/>. One that meets nothing is lost.
/// </summary>
/// <param name="Radius">How wide the barrel is from its middle, in metres: what comes this near is in its way.</param>
public sealed record RollingBarrel(float Length, float Speed, float Radius, float BlastRadius, int Damage) : AbilityEffect
{
    internal override void RequireSane(string owner) => Require(Length > 0f && Speed > 0f && Radius > 0f, owner, "rolls nowhere, or has no width");
}

/// <summary>Passive: a building of the Hero's own Side that is destroyed within the radius leaves <paramref name="Factor"/> times as much <paramref name="Good"/>.</summary>
public sealed record RicherWrecks(DefinitionId Good, float Radius, float Factor) : AbilityEffect;

/// <summary>
/// Cast on an enemy Construction site: while the Hero stands beside it, the site loses <paramref name="ShareLostPerSecond"/> of its full HP and of its
/// construction each second, and the Hero's Side gets <paramref name="RefundShare"/> of that share of what it cost as <paramref name="Good"/>.
/// It ends when the Hero moves, attacks or is stunned.
/// </summary>
public sealed record StripSite(DefinitionId Good, float ShareLostPerSecond, float RefundShare) : AbilityEffect
{
    internal override void RequireSane(string owner) => Require(ShareLostPerSecond > 0f, owner, "would never end");
}

/// <summary>Passive: the Hero's Side gets <paramref name="Good"/> for every enemy Unit the Hero defeats itself, by what that was.</summary>
public sealed record DefeatReward(DefinitionId Good, int ForCombatUnit, int ForOtherUnit, int ForHero) : AbilityEffect;

/// <summary>
/// Cast on an enemy Unit: for <paramref name="Seconds"/> it and the Hero can only attack each other, while others may still hit
/// either. An attack under way on someone else turns to the opponent. It ends when either dies or goes inside a building.
/// </summary>
public sealed record ChallengeUnit(float Seconds) : AbilityEffect
{
    internal override void RequireSane(string owner) => Require(Seconds > 0f, owner, "lasts for no time");
}

/// <summary>Passive: while the Hero lives, a broken Oath weakens its Side for only <paramref name="TimeFactor"/> of the time.</summary>
public sealed record ShorterOathPenalty(float TimeFactor) : AbilityEffect
{
    internal override void RequireSane(string owner) => Require(TimeFactor is > 0f and <= 1f, owner, "makes a penalty longer, or none");
}

/// <summary>
/// Cast with a choice: the Oath its Side has sworn is changed for one of the others it was offered with, chosen by number in the order
/// they were offered. That starts anew with its full time, and the old one is neither kept nor broken. Once per Oath.
/// </summary>
public sealed record ChangeOath : AbilityEffect;

/// <summary>
/// Passive: a cast of another ability than the Hero's last one, within <paramref name="WindowSeconds"/> of that, is <paramref name="StepBonus"/>
/// stronger than that one was, up to <paramref name="MaxBonus"/> (see <see cref="AbilityEffect.StrongerBy"/>). The same one again, or a
/// longer wait, starts anew. Turning an Active ability on is a cast; turning it off isn't.
/// </summary>
public sealed record Rhythm(float WindowSeconds, float StepBonus, float MaxBonus) : AbilityEffect
{
    internal override void RequireSane(string owner) => Require(WindowSeconds > 0f && StepBonus > 0f && MaxBonus >= StepBonus, owner, "makes no cast stronger");
}

/// <summary>
/// Active: friendly <paramref name="Units"/> nearby attack <paramref name="AttackFactor"/> times as fast while the Hero drums. It can't attack
/// meanwhile, but goes where it likes. It ends when the Hero goes inside a building, and is not heard while the Hero is stunned.
/// </summary>
public sealed record DrumBeat(float Radius, float AttackFactor, ValueList<DefinitionId> Units) : AbilityEffect
{
    internal override void RequireSane(string owner) => Require(AttackFactor >= 1f, owner, "slows down those it should help");

    internal override AbilityEffect StrongerBy(float share) => this with { AttackFactor = UnitCondition.StrongerFactor(AttackFactor, share) };
}

/// <summary>Passive: friendly Workers nearby gather and build <paramref name="Factor"/> times as fast. It doesn't speed up walking, unloading or repairs.</summary>
public sealed record WorkerSpeedAura(float Radius, float Factor) : AbilityEffect
{
    internal override void RequireSane(string owner) => Require(Factor >= 1f, owner, "slows down those it should help");
}

/// <summary>
/// Cast: the Side's Combat units, wherever they are, drop their Orders and walk to where the Hero stands, <paramref name="MoveFactor"/> times as
/// fast for <paramref name="Seconds"/>. The place is marked for as long.
/// </summary>
public sealed record CallCombatUnits(float Seconds, float MoveFactor) : AbilityEffect
{
    internal override void RequireSane(string owner) => Require(Seconds > 0f && MoveFactor >= 1f, owner, "slows down those it should help, or helps for no time");

    internal override AbilityEffect StrongerBy(float share) => this with { MoveFactor = UnitCondition.StrongerFactor(MoveFactor, share) };
}
