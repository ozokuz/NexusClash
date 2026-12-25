using NexusClash.Entities.Buildings;
using NexusClash.Player;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Ui.Hud;

/// <summary>Heroes in the HUD: passes the selection panel's abilities, choices and revives on to the bound player input, and lights the ability being aimed.</summary>
public sealed partial class ArenaHudController
{
    private HumanPlayerInput? _heroInput;

    private void BindHero()
    {
        UnbindHero();
        if (_boundInput == null)
        {
            return;
        }

        _heroInput = _boundInput;
        _heroInput.AimedAbilityChanged += ShowAimedAbility;
        _selectionView.AbilityUsed += UseAbility;
        _selectionView.ChoiceMade += MakeChoice;
        _selectionView.HeroReviveRequested += ReviveHero;
        ShowAimedAbility();
    }

    private void UnbindHero()
    {
        if (_heroInput != null)
        {
            _heroInput.AimedAbilityChanged -= ShowAimedAbility;
            _selectionView.AbilityUsed -= UseAbility;
            _selectionView.ChoiceMade -= MakeChoice;
            _selectionView.HeroReviveRequested -= ReviveHero;
            _heroInput = null;
        }
    }

    private void UseAbility(AbilitySlot slot) => _heroInput?.UseAbility(slot);

    private void MakeChoice(int number) => _heroInput?.Choose(number);

    private void ReviveHero(Building building) => _heroInput?.ReviveHeroForLocalPlayer(building);

    private void ShowAimedAbility()
    {
        _selectionView.AimedAbility = _heroInput?.AimedAbility ?? _heroInput?.ChoosingAbility;
        _selectionView.OfferedChoice = _heroInput?.OfferedChoice;
        _selectionView.OfferedChoiceNames = _heroInput?.OfferedChoiceNames ?? [];
        RefreshSelectionPanel();
    }
}
