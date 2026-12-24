using NexusClash.Player;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Ui.Hud;

/// <summary>Ties the selection panel's Retrain buttons to the job picked in the bound player input.</summary>
public sealed partial class ArenaHudController
{
    private HumanPlayerInput? _retrainInput;

    private void BindRetrainJobs()
    {
        UnbindRetrainJobs();
        if (_selectionView == null || _boundInput == null)
        {
            return;
        }

        _retrainInput = _boundInput;
        _retrainInput.RetrainJobChanged += ShowRetrainJob;
        _selectionView.RetrainJobPicked += PickRetrainJob;
        ShowRetrainJob();
    }

    private void UnbindRetrainJobs()
    {
        if (_retrainInput != null)
        {
            _retrainInput.RetrainJobChanged -= ShowRetrainJob;
            _selectionView.RetrainJobPicked -= PickRetrainJob;
            _retrainInput = null;
        }
    }

    private void PickRetrainJob(DefinitionId job) => _boundInput?.ToggleRetrainJob(job);

    private void ShowRetrainJob()
    {
        _selectionView.PickedRetrainJob = _retrainInput?.PickedRetrainJob;
        RefreshSelectionPanel();
    }
}
