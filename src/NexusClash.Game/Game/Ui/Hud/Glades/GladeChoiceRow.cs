using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using NexusClash.Cards.Effects;
using NexusClash.Glades;
using NexusClash.Match;
using NexusClash.Player;
using NexusClash.Research;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Glades;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Offers;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Views;
using NexusClash.Ui.Kit;

namespace NexusClash.Ui.Hud.Glades;

/// <summary>One Choice on a <see cref="GladeCard"/>, authored in glade_choice_row.tscn: what it takes and gives, how full the bars of the Camps are that work for it, and the buttons to choose it and to share it with another Camp.</summary>
public sealed partial class GladeChoiceRow : VBoxContainer
{
    [Export] private Label _name = null!;
    [Export] private Label _takes = null!;
    [Export] private Label _gives = null!;
    [Export] private Label _note = null!;
    [Export] private VBoxContainer _bars = null!;
    [Export] private UiButton _choose = null!;
    [Export] private UiButton _share = null!;
    [Export] private UiButton _byWay = null!;
    [Export] private PackedScene _barScene = null!;

    private readonly List<GladeBar> _shownBars = [];
    private MatchController _match = null!;
    private GladeView _glade = null!;
    private DefinitionId _choice;
    private SideId? _partner;
    private bool _isByForce;
    private Action<EntityId, DefinitionId>? _sendFighters;

    public string ChoiceName => _name.Text;
    public string TakesText => _takes.Text;
    public string GivesText => _gives.Text;
    public string NoteText => _note.Visible ? _note.Text : string.Empty;
    public UiButton ChooseButton => _choose;
    public UiButton ShareButton => _share;

    /// <summary>Chooses it in the way the crews of the Side have learned.</summary>
    public UiButton WayButton => _byWay;
    public IEnumerable<GladeBar> Bars => _shownBars.Where(bar => bar.Visible);

    /// <summary>Shows <paramref name="choice"/> of <paramref name="glade"/> for the player's Side; without buttons for a Spectator, and with what it gives only on the buttons where there is no room.</summary>
    public void Show(GladeView glade, GladeChoiceView choice, GladeChoiceDefinition definition, MatchController match, bool hasRoom, Action<EntityId, DefinitionId>? sendFighters = null)
    {
        ArgumentNullException.ThrowIfNull(glade);
        ArgumentNullException.ThrowIfNull(definition);
        ArgumentNullException.ThrowIfNull(match);
        (_match, _glade, _choice) = (match, glade, choice.Id);
        (_isByForce, _sendFighters) = (definition.Fighters > 0, sendFighters);
        SideId? side = match.ControlledSeat;
        GladeCampView[] camps = [.. glade.Camps];
        GladeCampView? own = camps.Where(camp => camp.Side == side).Select(camp => (GladeCampView?)camp).FirstOrDefault();
        SurveyPartyView? turn = glade.Call?.Parties.Where(party => party.Side == side && party.TurnSeconds != null).Select(party => (SurveyPartyView?)party).FirstOrDefault();
        UiKit.SetText(_name, definition.Faction.Length > 0 ? $"{definition.DisplayName} (only {match.Config.GetFactionDisplayName(new DefinitionId(definition.Faction))})" : definition.DisplayName);
        UiKit.SetText(_takes, GladeText.Takes(definition, choice.Price, choice.Seconds, match.Config.GladesPlayed?.Camp != null, match.Config));
        UiKit.SetText(_gives, Gives(choice, definition));
        UiKit.SetActive(_gives, hasRoom);
        UiKit.AddTooltip(_choose, new TooltipContent { Title = definition.DisplayName, Body = Gives(choice, definition) });

        GladeAnswer[] answers = [.. glade.Content!.Answers.Where(each => each.Choice == choice.Id)];
        bool isLeft = answers.Length < definition.Times && choice.Blocked == OrderRejection.None && !glade.Content.IsOver;
        string chosen = answers.Length == 0 ? choice.Blocked == OrderRejection.None ? GladeText.Paid(choice, side) : GladeText.Blocked(choice.Blocked, definition)
            : $"Chosen by {string.Join(", ", answers.Select(given => given.Side).Distinct().Select(given => given == side ? "you" : SideNames.Of(given)))}{(definition.Times > 1 ? $" ({answers.Length} of {definition.Times})" : string.Empty)}";
        string note = isLeft ? string.Empty : chosen;
        if (note.Length == 0 && turn is SurveyPartyView at && !CanPay(at, choice, definition.LeastShare))
        {
            note = "Your cart can't pay that";
        }

        bool isFree = note.Length == 0 && !glade.Content.IsOver;
        note = isFree ? chosen : note;
        UiKit.SetActive(_note, note.Length > 0);
        UiKit.SetText(_note, note);
        UiKit.SetActive(_choose, isFree && side != null && !definition.BeatsCreatures && (_isByForce ? sendFighters != null : (own is GladeCampView camp && (camp.Choice != choice.Id || camp.IsByWay)) || turn != null));
        ShowWay(match.LastView?.Glades?.Way, definition, choice, isFree && own is GladeCampView mine && (mine.Choice != choice.Id || !mine.IsByWay));
        _choose.Text = _isByForce ? "Send" : "Choose";
        _partner = isFree && definition.CanShare && own is { Partner: null } ? camps.Where(camp => camp.Side != side && camp.Partner == null).Select(camp => (SideId?)camp.Side).FirstOrDefault() : null;
        UiKit.SetActive(_share, _partner != null);
        if (_partner is SideId with)
        {
            UiKit.AddTooltip(_share, new TooltipContent { Title = $"Share with {SideNames.Of(with)}", Body = "Offers them half of it for half its price. If they agree, both crews fill one bar." });
        }

        ShowBars([.. camps.Where(camp => camp.Choice == choice.Id && !IsShownByPartner(camp, side))], [.. glade.Forces.Where(force => force.Choice == choice.Id)], side);
    }

    /// <summary>What it gives, with the technology that would be now.</summary>
    private string Gives(GladeChoiceView choice, GladeChoiceDefinition definition) =>
        definition.Describe() + (choice.Lesson is DefinitionId lesson ? $" That would be {_match.Config.TechnologyNameOf(lesson)} now." : string.Empty)
            + GladeText.WatchedBy(definition, _match.Config.GladesPlayed?.Parts?.FindTwist(_glade.Content?.Parts.Twist));

    private void ShowWay(GladeWayView? way, GladeChoiceDefinition definition, GladeChoiceView choice, bool canChoose)
    {
        TechnologyDefinition? technology = way == null ? null : _match.Config.TechnologyOf(way.Technology);
        bool isShown = canChoose && technology != null && definition is { Fighters: 0, BeatsCreatures: false };
        UiKit.SetActive(_byWay, isShown);
        if (isShown)
        {
            bool isPossible = choice.BlockedByWay == OrderRejection.None;
            _byWay.Disabled = !isPossible;
            _byWay.Text = technology!.Effects.OfType<AddGladeWayDefinition>().FirstOrDefault()?.ButtonText ?? technology.DisplayName;
            UiKit.AddTooltip(_byWay, new TooltipContent
            {
                Title = technology.DisplayName,
                Body = isPossible ? $"{GladeText.ByWay(definition, choice.Price, choice.Seconds, way!, _match.Config)}\n\n{technology.Describe()}" : GladeText.Blocked(choice.BlockedByWay, definition),
            });
        }
    }

    /// <summary>Two Camps that share a Choice fill one bar: the player's own shows it, or that of the first Side.</summary>
    private static bool IsShownByPartner(GladeCampView camp, SideId? side) => camp.Partner is SideId partner && camp.Side != side && (partner == side || partner < camp.Side);

    private static bool CanPay(SurveyPartyView party, GladeChoiceView choice, int leastShare)
    {
        int missing = choice.Price.Sum(price => price.Amount) - choice.Payments.Sum(payment => payment.Paid.Amount);
        return choice.Price.All(price => price.Good == party.Good) && party.Load >= (leastShare > 0 ? Math.Min(leastShare, missing) : missing);
    }

    private void ShowBars(GladeCampView[] camps, GladeForceView[] forces, SideId? side)
    {
        int count = camps.Length + forces.Length;
        for (int i = 0; i < Math.Max(count, _shownBars.Count); i++)
        {
            if (i == _shownBars.Count)
            {
                GladeBar bar = _barScene.Instantiate<GladeBar>();
                _bars.AddChild(bar);
                _shownBars.Add(bar);
            }

            UiKit.SetActive(_shownBars[i], i < count);
            if (i < camps.Length)
            {
                _shownBars[i].Show(camps[i], side, _match.Config, camps[i].IsByWay && _match.LastView?.Glades?.Way is GladeWayView way ? _match.Config.TechnologyOf(way.Technology)?.DisplayName : null);
            }
            else if (i < count)
            {
                _shownBars[i].Show(forces[i - camps.Length], side);
            }
        }
    }

    /// <summary>Connected in glade_choice_row.tscn: the Camp works for it from now on, or the Survey party takes it.</summary>
    public void OnChoosePressed() => Choose(byWay: false);

    /// <summary>Connected in glade_choice_row.tscn: the same in the way the crew has learned.</summary>
    public void OnWayPressed() => Choose(byWay: true);

    private void Choose(bool byWay)
    {
        if (_isByForce && !byWay)
        {
            _sendFighters?.Invoke(_glade.Id, _choice);
        }
        else if (_match.ControlledSeat is SideId side)
        {
            EntityId at = _glade.Camps.Where(camp => camp.Side == side).Select(camp => camp.Building).FirstOrDefault(_glade.Id);
            HudOrders.Give(this, _match, MatchOrder.ChooseInGlade(side, at, _choice, byWay));
        }
    }

    /// <summary>Connected in glade_choice_row.tscn: the other Side gets a card with the offer.</summary>
    public void OnSharePressed()
    {
        if (_match.ControlledSeat is SideId side && _partner is SideId with)
        {
            HudOrders.Give(this, _match, MatchOrder.MakeOffer(side, new OfferTerms(with, [OfferItem.Share(_choice, _glade.Id)], [])));
        }
    }
}
