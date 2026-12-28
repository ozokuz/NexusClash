using System.Linq;
using NexusClash.Glades;
using NexusClash.Match;
using NexusClash.Player;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Views;
using NexusClash.Ui.Hud.Glades;
using NexusClash.Ui.Hud.Panels;
using NexusClash.Ui.Hud.Shocks;

namespace NexusClash.Ui.Hud.Hints;

/// <summary>The hints about Glades: the first white stones, the first call for Survey parties, the first way in, the first Forbidden one that is open and the first Relic. Each says how such a thing works, and nothing of what the player hasn't seen of this one.</summary>
public sealed partial class FirstMatchHints
{
    public const string WhiteStones = "white_stones";
    public const string GladeCall = "glade_call";
    public const string GladeOpen = "glade_open";
    public const string ForbiddenOpen = "forbidden_open";
    public const string Relic = "relic";

    private void FollowGlades(MatchView view)
    {
        if (view.Glades is not GladesView glades || _match!.ControlledSeat is not SideId player || _match.Config.GladesPlayed is not GladesDefinition rules)
        {
            return;
        }

        foreach (GladeView glade in glades.All)
        {
            if (glade.Call is GladeCallView call && rules.Survey is GladeSurveyDefinition survey && IsNew(GladeCall))
            {
                Explain(GladeCall, "The first Glade that is called",
                    $"{(call.SecondsToCall > 0f ? $"In {ShockText.Clock(call.SecondsToCall)} everybody" : "Everybody")} may send one party there. Open its card with {KeyText.Of(GameActions.ToggleGlades)} or a click on its notice: pick a Good and how much of it, and press Send. The first {survey.MostAnswers} to arrive each choose one thing, in that order, and pay for it from the cart. The sign tells what they may want.", HudPanelTable.Glades);
            }

            if (glade is { Danger: GladeDanger danger, Content: null } && IsNew(WhiteStones))
            {
                Explain(WhiteStones, "The first white stones",
                    $"Old stones at the edge of a Glade say how dangerous it is, and here {((int)danger == 1 ? "stands one" : $"stand {(int)danger}")}. One: nothing in there looks for a fight. Two: something begins once it is open. Three: it changes the whole Map.{(rules.ListenSeconds > 0 ? $" Click it for its card. A Worker who listens at the edge for {rules.ListenSeconds} seconds hears more. You can also leave it shut." : string.Empty)}");
            }

            if (rules.Camp is GladeCampDefinition camp && glade is { IsOpen: true, Content.IsOver: false } && IsNew(GladeOpen))
            {
                Explain(GladeOpen, "The first Glade you can walk into",
                    $"Click it for its card, which shows what you can choose there. Build a {_match.Config.Buildings.GetDisplayName(new DefinitionId(camp.Building))} inside with a few Workers, tell it which Choice it works for, and have the Goods brought. The first bar that is full wins, and rivals may be faster.{(glade.Content.SecondsLeft is float left ? $" A clock runs: in {ShockText.Clock(left)} something happens unless somebody has answered, and the card says what." : string.Empty)}");
            }
        }

        if (glades.Burdens.Any(burden => burden.Side == player && _match.Config.FindBurden(burden.Kind)?.Relic != null))
        {
            Explain(Relic, "Your first Relic",
                $"It works for you once somebody has carried it into one of your buildings, and only from there. The Glades panel {KeyText.Of(GameActions.ToggleGlades)} says what it does. Everybody may come and take it out again, so think about which building you put it in, and who guards that.", HudPanelTable.Glades);
        }
    }

    private void HearGlade(TickEvent news)
    {
        if (news is GladeOpened opened && _match!.ControlledSeat is SideId player && _match.LastView?.Glades?.Find(opened.Glade) is GladeView glade && GladeText.IsForbidden(opened, glade, _match.Config))
        {
            Explain(ForbiddenOpen, "The first Forbidden Glade is open",
                $"{(opened.Side == player ? "You" : SideNames.Of(opened.Side))} opened it, and the whole Map heard. Something changes for everybody now, and a clock runs. It doesn't matter who opened it: you may go in and answer as well, but bring fighters. {(glade.Content == null ? "Look inside to read what it does and what can be done." : $"{GladeText.Title(glade, _match.Config)} {KeyText.Of(GameActions.ToggleGlades)} says what it does and what can be done.")}",
                glade.Content == null ? null : HudPanelTable.Glades);
        }
    }
}
