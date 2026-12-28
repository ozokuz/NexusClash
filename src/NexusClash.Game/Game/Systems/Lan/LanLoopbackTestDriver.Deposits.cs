using System.Linq;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Views;

namespace NexusClash.Systems.Lan;

/// <summary>
/// Beside the "movement" scenario Deposits all over the Map are used up, most of them out of the Guest's sight, and both write down in every tick
/// what the Guest's Team knows of each: the Host from its own view, the Guest from the changes it was sent.
/// </summary>
public sealed partial class LanLoopbackTestDriver
{
    private const int FellEveryTicks = 10;

    private MatchController? _countedDeposits;

    private void WriteDownDeposits()
    {
        if (_scenario != "movement" || MatchController.FindFor(this) is not { IsInitialized: true } match)
        {
            return;
        }

        if (_role == "guest")
        {
            if (match.LastView is { } view)
            {
                _accounts[view.Tick] = DepositAccountOf(view);
            }
        }
        else if (_countedDeposits != match)
        {
            _countedDeposits = match;
            match.TickCompleted += FellAndWriteDown;
        }
    }

    private void FellAndWriteDown(MatchController running)
    {
        Simulation.Matches.Match match = running.Simulation!;
        if (match.Tick % FellEveryTicks == 0 && match.Deposits.Where(deposit => !deposit.IsDepleted).ElementAtOrDefault((int)(match.Tick / FellEveryTicks * 7 % match.Deposits.Count)) is DepositState felled)
        {
            match.ExtractFromDeposit(felled.Id, match.Tick % (2 * FellEveryTicks) == 0 ? felled.RemainingYield : 1);
        }

        _accounts[match.Tick] = DepositAccountOf(Observer.Observe(match, Viewer.Of(SideId.Orange)));
    }

    private static string DepositAccountOf(MatchView view) =>
        string.Join(' ', view.Deposits.Select(deposit => $"{deposit.Id.Value}:{deposit.Yield}{(deposit.IsVisible ? "!" : string.Empty)}"));
}
