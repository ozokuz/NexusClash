using System.Linq;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Peoples;
using NexusClash.Simulation.Research;
using NexusClash.Simulation.Statecraft;

namespace NexusClash.Simulation.Matches;

/// <summary>
/// The Assembly (<see cref="CallAssembly"/>). Every Side that isn't Defeated has one vote, whether it knows the technology or not, and may change it until the vote closes: when all have voted,
/// or time is up. A law needs more yes than no; whoever says nothing doesn't count. It holds for all until the next Storm breaks, or another takes its place. Nothing keeps a Side from breaking
/// it, but everybody hears of it, and it counts like a broken deal with each of them. A neutral people votes with the Side
/// whose flag it flies.
/// </summary>
public sealed partial class Match
{
    private AssemblyState? _assemblyState;

    /// <summary>Null in a mode where nobody can call one.</summary>
    internal AssemblyState? Assembly => _assemblyState ??= EffectOfMode<CallAssembly>() == null ? null : new AssemblyState(_sides.Count);

    /// <summary>The law that is in force; null for none.</summary>
    internal LawRecord? LawNow => _assemblyState?.Law is Motion law ? RecordOf(law) : null;

    internal LawRecord RecordOf(Motion motion) => EffectOfMode<CallAssembly>()!.Laws.First(law => law.Id == motion.Law);

    /// <summary>Kept until the facts change, as every view asks. No state: it follows from the facts.</summary>
    private (int Facts, ValueList<DefinitionId> Laws)? _lawsOfUse;

    /// <summary>The laws that would change something in this match.</summary>
    internal ValueList<DefinitionId> LawsOfUse
    {
        get
        {
            int key = FactsNow;
            if (_lawsOfUse is not { } known || known.Facts != key)
            {
                MatchFacts facts = FactsFor([.. _sides.Select(FactionOf)]);
                _lawsOfUse = known = (key, [.. EffectOfMode<CallAssembly>()!.Laws.Where(law => law.Effects.All(effect => effect.IsOfUse(facts))).Select(law => law.Id)]);
            }

            return known.Laws;
        }
    }

    /// <summary>True for a Side that a law <paramref name="by"/> another can be against.</summary>
    private bool CanName(SideId by, SideId named) => Contains(_sides, named) && !IsOutOfPlay(named) && !AreAllies(by, named);

    /// <summary>True when <paramref name="side"/> has called a vote in this Weather cycle.</summary>
    internal bool HasCalledAssembly(SideId side) => Assembly?.CalledIn(side) == CycleNow(EffectOfMode<CallAssembly>()!.CycleSeconds);

    private OrderRejection SubmitCallAssembly(SideId issuer, MatchOrder order)
    {
        OrderRejection rejection = ValidateOwnBuilding(issuer, order.Target, out BuildingState? table);
        if (rejection != OrderRejection.None)
        {
            return rejection;
        }

        if (LearnedEffect<CallAssembly>(issuer) is not CallAssembly rule || Assembly is not AssemblyState assembly)
        {
            return OrderRejection.NeedsTechnology;
        }

        if (Definitions.GetBuilding(table!.Definition).KnowHow?.HoldsAssembly != true || rule.Laws.FirstOrDefault(law => law.Id == order.Definition) is not LawRecord law || !LawsOfUse.Contains(law.Id)
            || law.NamesSide != order.Named.HasValue || (order.Named is SideId named && !CanName(issuer, named)))
        {
            return OrderRejection.InvalidOrder;
        }

        if (!table.IsOperational)
        {
            return OrderRejection.NotOperational;
        }

        if (assembly.Open != null || IsStormOn)
        {
            return OrderRejection.NoVoteNow;
        }

        if (HasCalledAssembly(issuer))
        {
            return OrderRejection.AlreadyThisCycle;
        }

        Motion motion = new() { Law = law.Id, By = issuer, Named = order.Named, EndsAt = _tick + TicksOf(rule.VoteSeconds) };
        assembly.Begin(motion, CycleNow(rule.CycleSeconds));
        NoteMotion(motion, StatecraftNewsKind.VoteCalled);
        return OrderRejection.None;
    }

    private OrderRejection SubmitVote(SideId issuer, bool isYes)
    {
        if (Assembly is not { Open: not null } assembly)
        {
            return OrderRejection.NoVoteNow;
        }

        assembly.Vote(issuer, isYes);
        return OrderRejection.None;
    }

    /// <summary>Once a second: closes the vote, and ends the law when the Storm is here.</summary>
    private void TickAssembly()
    {
        if (_assemblyState is not { } assembly)
        {
            return;
        }

        if (assembly.Law is Motion law && (IsStormOn || (_weather == null && _tick >= law.EndsAt) || (law.Named is SideId shunned && IsOutOfPlay(shunned))))
        {
            assembly.Pass(null);
            LayLawOnAll();
            SendAllBackForLaw();
            NoteMotion(law, StatecraftNewsKind.LawEnded);
        }

        if (assembly.Open is not Motion open)
        {
            return;
        }

        int votes = 0;
        int balance = 0;
        int voters = 0;
        foreach (SideId side in _sides)
        {
            if (!IsOutOfPlay(side))
            {
                voters++;
                votes += assembly.VoteOf(side) == null ? 0 : 1;
                balance += assembly.VoteOf(side) switch { true => 1, false => -1, _ => 0 };
            }
        }

        foreach (PeopleState people in _peoples)
        {
            balance += people.Flag is SideId friend ? assembly.VoteOf(friend) switch { true => 1, false => -1, _ => 0 } : 0;
        }

        bool isOff = IsStormOn || (open.Named is SideId named && IsOutOfPlay(named));
        if (!isOff && votes < voters && _tick < open.EndsAt)
        {
            return;
        }

        assembly.Close();
        if (isOff || balance <= 0)
        {
            NoteMotion(open, StatecraftNewsKind.LawRefused);
            return;
        }

        Motion passed = new() { Law = open.Law, By = open.By, Named = open.Named, EndsAt = _tick + TicksOf(EffectOfMode<CallAssembly>()!.CycleSeconds) };
        assembly.Pass(passed);
        LayLawOnAll();
        SendAllBackForLaw();
        SendEnvoysHomeForLaw();
        NoteMotion(passed, StatecraftNewsKind.LawPassed);
    }

    /// <summary>Has every Side do what the law in force says, or none of it any more. A Keyframe is restored with it too, so nobody gets anything to do here.</summary>
    private void LayLawOnAll()
    {
        CardEffect[] effects = [.. LawNow?.Effects ?? []];
        foreach (SideId side in _sides)
        {
            ResearchOf(side)?.LayOn(effects);
        }
    }

    /// <summary>Another law may let those go on who stand idle at an empty Deposit.</summary>
    private void SendAllBackForLaw()
    {
        foreach (SideId side in _sides)
        {
            SendIdleWorkersBack(side);
        }
    }

    /// <summary><paramref name="by"/> did harm to a Cart or a place by the road of <paramref name="of"/>.</summary>
    private void NoteHarmOnRoad(SideId? by, SideId of)
    {
        if (_assemblyState?.Law != null && by is SideId side && side != SideId.Neutral && of != SideId.Neutral && !AreAllies(side, of) && LearnedEffect<KeepRoadsSafe>(side) != null)
        {
            BreakLaw(side);
        }
    }

    /// <summary>The two agreed on a deal.</summary>
    private void NoteAgreed(SideId one, SideId other)
    {
        if (_assemblyState?.Law?.Named is SideId named && (one == named || other == named) && LearnedEffect<ShunSide>(named) != null)
        {
            BreakLaw(one == named ? other : one);
        }
    }

    private void BreakLaw(SideId side)
    {
        AssemblyState assembly = _assemblyState!;
        if (!assembly.Breach(side, _tick, TicksOf(EffectOfMode<CallAssembly>()!.BreachSeconds)))
        {
            return;
        }

        foreach (SideId other in _sides)
        {
            if (_offers != null && other != side)
            {
                _offers.Of(other, side).Broken++;
            }
        }

        NoteStatecraft(side, HqPlaceOf(side), StatecraftNewsKind.LawBroken, assembly.Law!.Named, assembly.Law.Law);
    }

    private void NoteMotion(Motion motion, StatecraftNewsKind what) => NoteStatecraft(motion.By, HqPlaceOf(motion.By), what, motion.Named, motion.Law);

    private void WalkAssembly(IStateWalker walker)
    {
        Assembly?.Walk(walker);
        if (walker.IsReading)
        {
            LayLawOnAll();
        }
    }
}
