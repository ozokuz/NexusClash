using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using NexusClash.App;
using NexusClash.Data;
using NexusClash.Entities.Buildings;
using NexusClash.Entities.Units;
using NexusClash.Heroes;
using NexusClash.Heroes.Effects;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Views;
using NexusClash.Ui.Kit;

namespace NexusClash.Ui.Hud.SelectionPanel;

/// <summary>
/// Heroes in the selection panel: the five abilities of a selected Hero with their cooldowns, and for a
/// Hero building how its Hero is, the button that revives it now with what that costs, and the one that lets it out.
/// </summary>
public sealed partial class SelectionPanelView
{
    [Export] private Container _abilityRow = null!;
    [Export] private PackedScene _abilityButtonScene = null!;
    [Export] private VBoxContainer _heroHomeRoot = null!;
    [Export] private Label _heroHomeText = null!;
    [Export] private UiBarRow _heroHomeHp = null!;
    [Export] private UiButton _reviveButton = null!;
    [Export] private UiCostRow _reviveCost = null!;
    [Export] private UiButton _exitButton = null!;

    private readonly List<AbilityButton> _abilityButtons = [];
    private DefinitionId? _shownHero;

    /// <summary>Raised when the player clicks an ability of their Hero.</summary>
    public event Action<AbilitySlot>? AbilityUsed;

    /// <summary>Raised when the player pays to bring their Hero back at the selected building.</summary>
    public event Action<Building>? HeroReviveRequested;

    /// <summary>The ability the player is aiming or makes a choice for, whose button is lit.</summary>
    public AbilitySlot? AimedAbility { get; set; }

    /// <summary>The selected Hero's abilities, in slot order; none without one.</summary>
    public IReadOnlyList<AbilityButton> AbilityButtons => _abilityRow.Visible ? _abilityButtons : [];

    /// <summary>What the selected Hero building says of its Hero; empty for anything else.</summary>
    public string HeroHomeText => _heroHomeRoot.Visible ? _heroHomeText.Text : string.Empty;
    public UiBarRow HeroHomeHpBar => _heroHomeHp;
    public UiButton ReviveButton => _reviveButton;
    public UiCostRow ReviveCostRow => _reviveCost;
    public UiButton ExitHeroButton => _exitButton;

    /// <summary>Shows the abilities of the Hero among <paramref name="views"/>; only its Team knows its cooldowns, so an enemy's shows none.</summary>
    private void RefreshAbilities(IReadOnlyList<UnitView>? views)
    {
        UnitView? hero = views?.FirstOrDefault(unit => unit.Detail?.Hero != null);
        UnitDefinition? definition = hero == null ? null : (_match?.Config?.Units ?? UnitCatalog.Default).Find(hero.Detail!.Hero!.Hero);
        UiKit.SetActive(_abilityRow, definition != null);
        RefreshChoice();
        if (hero?.Detail?.Hero is not { } state || definition == null)
        {
            return;
        }

        if (_shownHero != state.Hero)
        {
            _shownHero = state.Hero;
            MakeAbilityButtons(definition);
        }

        bool isMine = _side != null && hero.Side == _match?.ControlledSide;
        foreach (AbilityButton button in _abilityButtons)
        {
            // What sends on a flock that is out can be used while it cools down.
            float cooldown = definition.AbilityIn(button.Slot) is { } sent && CanSendOn(hero, sent) ? 0f : state.CooldownOf(button.Slot);
            bool isOn = (hero.Conditions & (UnitConditionFlags.Wall | UnitConditionFlags.Drumming)) != 0 && definition.AbilityIn(button.Slot) is { Kind: AbilityKind.Active };
            int missing = definition.AbilityIn(button.Slot)?.Effect is LeaveBodyDefinition ? state.GoodsToRebuild : 0;
            if (definition.AbilityIn(button.Slot)?.Effect is GrowingHitsDefinition)
            {
                button.ShowHitBonus(state.HitBonus);
            }
            else
            {
                button.ShowBonus(isMine && !isOn ? state.BonusOf(button.Slot) : 0f, cooldown);
            }

            button.ShowState(cooldown, missing, isOn || (isMine && AimedAbility == button.Slot), isMine);
        }
    }

    private void MakeAbilityButtons(UnitDefinition hero)
    {
        foreach (AbilityButton old in _abilityButtons)
        {
            _abilityRow.RemoveChild(old.Button);
            old.Button.QueueFree();
        }

        _abilityButtons.Clear();
        foreach (AbilitySlot slot in Enum.GetValues<AbilitySlot>())
        {
            if ((_match?.Config is MatchConfig config ? config.AbilityOf(hero, slot) : hero.AbilityIn(slot)) is not AbilityDefinition ability)
            {
                continue;
            }

            UiButton root = _abilityButtonScene.Instantiate<UiButton>();
            root.Name = $"Ability_{ability.Id}";
            _abilityRow.AddChild(root);
            AbilityButton button = root.GetNode<AbilityButton>("%AbilityLogic");
            button.Bind(ability, slot);
            button.Used += OnAbilityUsed;
            _abilityButtons.Add(button);
        }
    }

    private void OnAbilityUsed(AbilitySlot slot)
    {
        NexusClashAudio.PlayCue(this, AudioCue.UiClick);
        AbilityUsed?.Invoke(slot);
        RefreshNow();
    }

    /// <summary>Shows how the Hero of <paramref name="building"/> is; nothing for another building, an unfinished one, or one whose viewer may not know.</summary>
    private void RefreshHeroHome(BuildingView? building)
    {
        BuildingDetail? detail = building?.Detail;
        HeroHomeView? home = detail?.HeroHome;
        UiKit.SetActive(_heroHomeRoot, home != null);
        if (building == null || detail == null || home == null)
        {
            return;
        }

        bool isMine = _side != null && building.Side == _match?.ControlledSide;
        string hero = NameOf(HeroOf(building));
        InsideUnitView? inside = detail.Interior?.Units.FirstOrDefault();
        string text = inside != null ? (inside.Definition == HeroOf(building) ? $"{hero} is healing inside" : $"{hero} is inside to rebuild what was left behind")
            : AwaySecondsOf(building.Side) is > 0f and float away ? $"{hero} is back in {Mathf.CeilToInt(away)} s"
            : home.IsHeroAlive ? $"{hero} is out on the Map"
            : $"{hero} comes back in {Mathf.CeilToInt(home.RespawnSeconds)} s";
        UiKit.SetText(_heroHomeText, detail.Interior is { IsClosed: true } ? $"{text}\n{ClosedText()}" : text);
        UiKit.SetActive(_heroHomeHp, inside != null);
        if (inside != null)
        {
            _heroHomeHp.Set(inside.MaxHp > 0 ? inside.Hp / (float)inside.MaxHp : 0f, $"{inside.Hp}/{inside.MaxHp}", UiStyles.BarFillGreen);
        }

        UiKit.SetActive(_exitButton, isMine && inside != null);
        GoodAmounts? reviveCost = isMine && !home.IsHeroAlive ? home.ReviveCost : null;
        UiKit.SetActive(_reviveButton, reviveCost != null);
        if (reviveCost is { } cost)
        {
            GoodAmounts? available = StockpileAmounts();
            _reviveCost.SetCost(cost, available, _match?.Config?.Goods);
            _reviveButton.Interactable = available is not { } goods || goods.Covers(cost);
            if (_match?.DescribePurchase(cost) is { Length: > 0 } effect)
            {
                UiKit.SetText(_heroHomeText, $"{_heroHomeText.Text}\n{effect}");
            }
        }
    }

    private DefinitionId HeroOf(BuildingView building) => _match?.Definitions?.GetBuilding(building.Definition).HeroHome?.Hero ?? default;

    /// <summary>"On foot  •  Needs 18 more Scrap"; empty for a Unit that has its body.</summary>
    private string OnFootText(UnitView unit)
    {
        if (unit.Detail?.Hero is not { GoodsToRebuild: > 0 } hero)
        {
            return string.Empty;
        }

        LeaveBodyDefinition? leave = (_match?.Config?.Units ?? UnitCatalog.Default).Find(hero.Hero)?.Abilities.Select(ability => ability.Effect).OfType<LeaveBodyDefinition>().FirstOrDefault();
        string good = (_match?.Config?.Goods ?? MatchGoods.Shipped).GetDisplayName(new DefinitionId(leave?.Good ?? string.Empty));
        return $"On foot  •  Needs {hero.GoodsToRebuild} more {good}";
    }

    /// <summary>"Smells Ore at Orange, Wood at Lime"; empty for a Unit that smells nothing.</summary>
    private string ScentText(UnitView unit)
    {
        MatchGoods goods = _match?.Config?.Goods ?? MatchGoods.Shipped;
        string scents = string.Join(", ", (unit.Detail?.Hero?.Scents ?? []).Select(scent => $"{goods.GetDisplayName(scent.Good)} at {SideNames.Of(scent.Side)}"));
        return scents.Length > 0 ? $"Smells {scents}" : string.Empty;
    }

    /// <summary>Seconds until the Hero of <paramref name="side"/> is back from a Deposit; 0 when it isn't away or that Side's Hero is not for the viewer to know.</summary>
    private float AwaySecondsOf(SideId side) => _match?.LastView?.SideOf(side)?.Hero?.AwaySeconds ?? 0f;

    /// <summary>Connected to the Revive Now button in selection_panel.tscn.</summary>
    public void OnReviveClicked()
    {
        if (_selection?.SelectedBuilding is Building building)
        {
            NexusClashAudio.PlayCue(this, AudioCue.UiClick);
            HeroReviveRequested?.Invoke(building);
        }
    }

    /// <summary>Connected to the Exit button in selection_panel.tscn.</summary>
    public void OnExitHeroClicked() => RequestRelease([]);

    /// <summary>Puts <paramref name="line"/> under what the details already say.</summary>
    private void AddDetailsLine(string line)
    {
        if (line.Length > 0)
        {
            UiKit.SetText(_detailsText, _detailsText.Visible && _detailsText.Text.Length > 0 ? $"{_detailsText.Text}\n{line}" : line);
            UiKit.SetActive(_detailsText, true);
        }
    }
}
