using System;
using System.Collections.Generic;
using System.Linq;
using NexusClash.Data;
using NexusClash.Glades;
using NexusClash.Glades.Parts;
using NexusClash.MapEvents.Effects;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Glades;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Peoples;
using NexusClash.Simulation.Views;
using NexusClash.Systems.Orders;
using NexusClash.Ui.Hud.Weather;
using NexusClash.Ui.Hud.Shocks;

namespace NexusClash.Ui.Hud.Glades;

/// <summary>The words about Glades that the card, the Map and the news share. What the viewer doesn't know it isn't told here either.</summary>
public static class GladeText
{
    /// <summary>The name of what is inside, or of the Cover for who doesn't know.</summary>
    public static string Title(GladeView glade, MatchConfig config)
    {
        ArgumentNullException.ThrowIfNull(glade);
        ArgumentNullException.ThrowIfNull(config);
        return glade.Content is { } content ? config.FindGlade(content.Id)?.DisplayName ?? content.Id.Value : $"Glade behind {OrderRejectionText.WithArticle(config.FindGladeCover(glade.Cover)?.DisplayName ?? glade.Cover.Value)}";
    }

    /// <summary>What stands above it on the Map: its name once that is known, and its call; empty for a Glade nobody has been to.</summary>
    public static string Label(GladeView glade, MatchConfig config)
    {
        ArgumentNullException.ThrowIfNull(glade);
        string clock = CallClock(glade);
        return clock.Length > 0 ? $"{Title(glade, config)}\n{clock}" : glade.Content is { IsOver: false } ? Title(glade, config) : string.Empty;
    }

    /// <summary>"north-east": which way it is from one place to another.</summary>
    public static string WayTo(System.Numerics.Vector3 from, System.Numerics.Vector3 to) => WeatherText.Compass(Godot.Mathf.Atan2(to.X - from.X, to.Z - from.Z));

    /// <summary>What the white stones at its edge say.</summary>
    public static string Stones(GladeDanger? danger, int leastOpenSeconds = 0) => (danger switch
    {
        GladeDanger.Quiet => "One white stone: quiet. Nothing in there looks for a fight",
        GladeDanger.Perilous => "Two white stones: perilous. Something begins once it is open",
        GladeDanger.Forbidden => "Three white stones: forbidden. Bring an army, or stay away",
        _ => "Go to its edge to see the white stones, which tell how dangerous it is",
    }) + (leastOpenSeconds > 0 ? $". No way in takes less than {leastOpenSeconds} seconds" : string.Empty);

    /// <summary>The same for a Glade with a stone that fell over: what a careless eye counts, and why it should look again.</summary>
    public const string OneStoneDown = "One white stone stands here, and one lies in the grass. Count again";

    /// <summary>What one hears and sees at its edge, and what else is odd about it.</summary>
    public static string Signs(GladeView glade, MatchConfig config)
    {
        ArgumentNullException.ThrowIfNull(glade);
        ArgumentNullException.ThrowIfNull(config);
        return string.Join('\n', new[] { glade.Sign, glade.Hint }.Select(sign => sign is DefinitionId id ? config.FindGladeSign(id) : null).Where(sign => sign != null).Select(sign => $"{sign!.DisplayName}: {sign.Meaning}"));
    }

    /// <summary>What is different about it, a line for each part: its Twist, what else lives there, what lies on its ground and what comes with every Choice. Empty for a Glade that is whole.</summary>
    public static string Changes(GladeView glade, MatchView view, GladesDefinition rules)
    {
        ArgumentNullException.ThrowIfNull(glade);
        ArgumentNullException.ThrowIfNull(view);
        ArgumentNullException.ThrowIfNull(rules);
        if (glade.Content is not GladeContentView content || rules.Parts is not GladePartsDefinition parts)
        {
            return string.Empty;
        }

        List<string> lines = [];
        if (parts.FindTwist(content.Parts.Twist) is GladeTwistDefinition twist)
        {
            string begun = content.Parts.Begun is DefinitionId half ? rules.FindChoice(content, half)?.DisplayName ?? half.Value : string.Empty;
            string where = view.Glades!.Find(content.Twin) is GladeView twin ? $" It lies {WayTo(glade.Position, twin.Position)}." : string.Empty;
            string closes = content.CloseSeconds is float left ? $" {ShockText.Clock(left)} left." : string.Empty;
            string text = parts.FindTenant(content.Parts.Tenant) is GladeTenantDefinition tenant
                ? $"{tenant.DisplayName}. {(content.Answers.Any(answer => tenant.GoesWithAnyAnswer || tenant.Choices.Any(choice => choice.Id == answer.Choice.Value)) ? "Dealt with" : tenant.Describe())}" : twist.Describe();
            lines.Add($"{twist.DisplayName}: {text.Replace("{Choice}", begun, StringComparison.Ordinal)}{where}{closes}{NeighbourOf(glade, view, twist)}");
        }

        lines.AddRange(new GladePartDefinition?[] { Array.Find(parts.Grounds, ground => ground.Id == content.Parts.Ground?.Value), Array.Find(parts.Prizes, prize => prize.Id == content.Parts.Prize?.Value) }
            .Where(part => part != null).Select(part => $"{part!.DisplayName}: {part.Describe()}"));
        return string.Join('\n', lines);
    }

    /// <summary>" It is The Dry Ferry, north of here. ...": which people watches, and what it makes of that; empty for a Twist that nobody watches and in a match without peoples.</summary>
    private static string NeighbourOf(GladeView glade, MatchView view, GladeTwistDefinition twist)
    {
        if (twist.ForGentle.OfType<ImpressNeighboursDefinition>().FirstOrDefault() is not { } gentle || twist.ForRude.OfType<ImpressNeighboursDefinition>().FirstOrDefault() is not { } rude || view.Events is not { } events)
        {
            return string.Empty;
        }

        System.Numerics.Vector3[] homes = [.. view.Peoples.Select(people => events.Grounds[people.Ground].Position)];
        return Neighbours.NearestTo(glade.Position, homes) is >= 0 and int nearest
            ? $" It is {MatchConfig.GetPeopleDisplayName(view.Peoples[nearest].People)}, {WayTo(glade.Position, homes[nearest])} of here: a gentle answer raises their liking by {gentle.Liking}, a rude one lowers it by {-rude.Liking}. A grudge stays a grudge."
            : string.Empty;
    }

    /// <summary>What a Camp does that only its own people understand.</summary>
    public static string Puzzle(GladeCampView camp) => $"{SideNames.Of(camp.Side)}'s Camp works at something your people can't make out: {camp.FilledPerMille / 10} %.";

    /// <summary>What <paramref name="choice"/> brings as well while somebody watches; empty when nobody does or nobody minds.</summary>
    public static string WatchedBy(GladeChoiceDefinition choice, GladeTwistDefinition? twist)
    {
        ArgumentNullException.ThrowIfNull(choice);
        string text = (twist, choice.Manner) switch
        {
            (null, _) => string.Empty,
            (_, GladeManner.Gentle) => twist.GentleText,
            (_, GladeManner.Rude) => twist.RudeText,
            _ => string.Empty,
        };
        return text.Length > 0 ? $" {DataText.Fill(text, twist!)}" : string.Empty;
    }

    /// <summary>When it is called, or how long its clock still runs; empty without either.</summary>
    public static string Clock(GladeView glade)
    {
        ArgumentNullException.ThrowIfNull(glade);
        return CallClock(glade) is { Length: > 0 } call ? call
            : glade.ShutSeconds > 0f ? $"nobody gets through for {ShockText.Clock(glade.ShutSeconds)}"
            : glade.Content?.SecondsLeft is float left ? $"{ShockText.Clock(left)} left"
            : glade.Content is { IsOver: true } ? "over"
            : glade.Content is { IsAsleep: true } ? "asleep" : string.Empty;
    }

    private static string CallClock(GladeView glade) => glade.Call switch
    {
        { SecondsToCall: > 0f } soon => $"called in {ShockText.Clock(soon.SecondsToCall)}",
        { SecondsLeft: > 0f } now when glade.Content is not { IsOver: true } => $"arrive within {ShockText.Clock(now.SecondsLeft)}",
        _ => string.Empty,
    };

    /// <summary>"5 Bread, 2 people for 20 s".</summary>
    public static string Takes(GladeChoiceDefinition choice, ValueList<GoodAmount> price, int seconds, bool hasCrew, MatchConfig config)
    {
        ArgumentNullException.ThrowIfNull(choice);
        ArgumentNullException.ThrowIfNull(config);
        List<string> parts = price.Count > 0 ? [$"{config.Goods.Format([.. price])}{(choice.LeastShare > 0 ? $", or {choice.LeastShare} and more of it" : string.Empty)}"] : [];
        if (choice.BeatsCreatures)
        {
            return "a fight";
        }

        if (choice.Fighters > 0)
        {
            parts.Add($"{choice.Fighters} {(choice.Fighters == 1 ? "fighter" : "fighters")} for {seconds} s");
        }
        else if (hasCrew)
        {
            parts.Add($"{choice.Crew} {(choice.Crew == 1 ? "person" : "people")} {(choice.HoldsToClock ? "until the clock runs out" : $"for {seconds} s")}");
        }

        return parts.Count > 0 ? string.Join(", ", parts) : "free";
    }

    /// <summary>"Paid so far: you 10, Orange 5 of 20"; empty while nobody put anything down.</summary>
    public static string Paid(GladeChoiceView choice, SideId? reader) => choice.Payments.Count == 0 ? string.Empty
        : $"Paid so far: {string.Join(", ", choice.Payments.Select(payment => $"{(payment.Side == reader ? "you" : SideNames.Of(payment.Side))} {payment.Paid.Amount}"))} of {choice.Price.Sum(price => price.Amount)}";

    /// <summary>What a crew takes for <paramref name="choice"/> in the way it has learned, and what that is worth.</summary>
    public static string ByWay(GladeChoiceDefinition choice, ValueList<GoodAmount> price, int seconds, GladeWayView way, MatchConfig config)
    {
        ArgumentNullException.ThrowIfNull(choice);
        ArgumentNullException.ThrowIfNull(way);
        ArgumentNullException.ThrowIfNull(config);
        string takes = Takes(choice, way.IsFree ? [] : price, seconds, hasCrew: true, config);
        takes = choice.HoldsToClock ? takes : takes.Replace($"for {seconds} s", $"for {Math.Max(1, seconds * way.TimePercent / 100)} s", StringComparison.Ordinal);
        return $"{takes}, for {(way.RewardPercent < 100 ? $"{way.RewardPercent} % of" : string.Empty)} this: {choice.Describe()}".Replace(", for  this", ", for this", StringComparison.Ordinal);
    }

    /// <summary>What another Side offers with its half of a Choice.</summary>
    public static string Shared(DefinitionId choice, GladeView glade, MatchConfig config)
    {
        ArgumentNullException.ThrowIfNull(glade);
        ArgumentNullException.ThrowIfNull(config);
        string name = glade.Content is { } content ? config.GladesPlayed?.FindChoice(content, choice)?.DisplayName ?? choice.Value : choice.Value;
        return $"half of \"{name}\" at {Title(glade, config)} for half its price: both crews fill one bar";
    }

    /// <summary>Why nobody of the viewer's Side can choose it; empty when somebody can.</summary>
    public static string Blocked(OrderRejection why) => why switch
    {
        OrderRejection.None => string.Empty,
        OrderRejection.ChoiceGone => "Not possible any more",
        OrderRejection.NobodyToSue => "Nobody has done you any harm lately",
        OrderRejection.StormIsOn => "Not before the Storm is over",
        OrderRejection.NoDangerRuns => "You know of no other Glade whose clock runs",
        OrderRejection.NoPatentLeft => "No Patent is left",
        OrderRejection.TheyWontTalk or OrderRejection.KeepsEnough or OrderRejection.CannotBreakIn => OrderRejectionText.Format(MatchOrderKind.ChooseInGlade, why),
        OrderRejection.NeedsSecondLane => "Needs a second lane into the Glade",
        _ => "Not possible",
    };

    /// <summary>"Your Camp: 40 %, 2 inside. Needs 3 Bread more".</summary>
    /// <param name="way">The technology whose way its crew works in; null for the plain one.</param>
    public static string Of(GladeCampView camp, SideId? reader, MatchConfig config, string? way = null)
    {
        ArgumentNullException.ThrowIfNull(config);
        string whose = camp.Side == reader ? way == null ? "Your Camp" : $"Your Camp, {way}" : $"{SideNames.Of(camp.Side)}'s Camp";
        string partner = camp.Partner is SideId with ? $" with {(with == reader ? "you" : SideNames.Of(with))}" : string.Empty;
        string needs = camp.Side == reader && camp.Needs.Any(need => need.Amount > 0) ? $". Has to lie there: {config.Goods.Format([.. camp.Needs.Where(need => need.Amount > 0)])}" : string.Empty;
        return $"{whose}{partner}: {camp.FilledPerMille / 10} %, {camp.Crew} at work{needs}";
    }

    /// <summary>"Your fighters: 40 %, 6 there".</summary>
    public static string Of(GladeForceView force, SideId? reader) =>
        $"{(force.Side == reader ? "Your" : $"{SideNames.Of(force.Side)}'s")} fighters: {force.FilledPerMille / 10} %, {force.Fighters} there";

    /// <summary>"Warm egg: hatches in 1:20", or where it is.</summary>
    public static string Of(GladeBurdenView burden, string name, SideId? reader)
    {
        string whose = burden.Side == reader ? "yours" : SideNames.Of(burden.Side);
        return burden.IsBeingStolen && burden.Side == reader ? $"{name}: somebody is taking it out of your building"
            : burden.IsWrapped ? $"{name} ({whose}): wrapped up, and keeps quiet"
            : burden.IsForSale ? $"{name} ({whose}): for sale"
            : burden.IsAtWork ? $"{name} ({whose}): works"
            : burden.HatchSeconds is float left ? $"{name} ({whose}): hatches in {ShockText.Clock(left)}"
            : !burden.At.IsNone ? $"{name} ({whose}): at a building"
            : !burden.Carrier.IsNone ? $"{name} ({whose}): is being carried"
            : burden.IsFetched ? $"{name}: somebody of yours is on the way to it" : $"{name}: lies there";
    }

    /// <summary>"Orange: 20 Bread, on its way".</summary>
    public static string Of(SurveyPartyView party, int place, SideId? reader, MatchConfig config)
    {
        ArgumentNullException.ThrowIfNull(config);
        string state = party.TurnSeconds is float turn ? $"chooses, {ShockText.Clock(turn)} left" : party.HasArrived ? $"waits as number {place}" : "on its way";
        return $"{(party.Side == reader ? "You" : SideNames.Of(party.Side))}: {party.Load} {config.Goods.GetDisplayName(party.Good)}, {state}";
    }

    /// <summary>"Over Orange's bridge: 50 % faster, for 30 Credits".</summary>
    public static string Of(SurveyWayView way, SideId? reader)
    {
        ArgumentNullException.ThrowIfNull(way);
        return $"Over {(way.Side == reader ? "your" : $"{SideNames.Of(way.Side)}'s")} bridge: {(way.PerMille - 1000) / 10} % faster{(way.Toll > 0 ? $", for {way.Toll} Credits" : string.Empty)}";
    }

    /// <summary>True when the player knows by <paramref name="opened"/> that it was a Forbidden one. Where crews answer, only those are heard by all; where parties do, every one is, and its stones have told.</summary>
    public static bool IsForbidden(GladeOpened opened, GladeView? glade, MatchConfig config)
    {
        ArgumentNullException.ThrowIfNull(opened);
        ArgumentNullException.ThrowIfNull(config);
        return glade?.Danger == GladeDanger.Forbidden || (opened.IsLoud && config.GladesPlayed?.Survey == null);
    }

    /// <summary>What happened at a Glade, for the notice; empty when it needs no words.</summary>
    public static string News(TickEvent news, GladeView? glade, SideId? reader, MatchConfig config)
    {
        ArgumentNullException.ThrowIfNull(config);
        string who = news.Side == reader ? "You" : SideNames.Of(news.Side);
        return news switch
        {
            GladeCalled when glade != null => $"{Title(glade, config)} is called next. Load a cart",
            GladeOpened { Side: SideId.Neutral } when glade != null => $"{Title(glade, config)} is open",
            GladeOpened { IsLoud: true } when glade is { Content: null } => $"{who} opened a Forbidden Glade",
            GladeOpened when glade != null => $"{who} opened {(glade.Content == null ? "a Glade" : Title(glade, config))}",
            GladeAnswered answered => $"{who} chose \"{(glade?.Content is { } content ? config.GladesPlayed?.FindChoice(content, answered.Choice)?.DisplayName : null) ?? answered.Choice.Value}\"{(glade == null ? string.Empty : $": {Title(glade, config)}")}",
            GladeGoodsBrought brought => $"{brought.Amount} {config.Goods.GetDisplayName(brought.Good)} came to your HQ from a Glade",
            GladeAsked asked when glade != null => $"{Title(glade, config)}: {(asked.IsPaid ? "you gave" : "you had no")} {asked.Amount} {config.Goods.GetDisplayName(asked.Good)}",
            RelicRang rang when rang.Owner == reader => $"{BurdenName(rang.Relic, config)}: a rival is near",
            RelicRang rang => $"A bell rings: fighters of {SideNames.Of(rang.Owner)} leave their base",
            RelicStolen stolen => $"{SideNames.Of(stolen.By)} took the {BurdenName(stolen.Relic, config)} out of your building",
            ForbiddenNews told => Told(told, who, reader, config),
            GladeBlasted { Side: SideId.Neutral } => "Something burst in a Glade",
            GladeBlasted => $"{who} blew a way into a Glade",
            _ => string.Empty,
        };
    }

    /// <summary>What everybody hears of a Forbidden Glade.</summary>
    private static string Told(ForbiddenNews told, string who, SideId? reader, MatchConfig config)
    {
        string other = told.Other == reader ? "you" : SideNames.Of(told.Other);
        return told.Kind switch
        {
            ForbiddenNewsKind.CasePaid => $"The court: {who} paid {told.Amount} {(config.GladesPlayed?.Survey == null ? "Goods" : "Credits")} back to {other}",
            ForbiddenNewsKind.Confessed when told.Amount == 0 => $"{who} confessed, and has nothing to confess",
            ForbiddenNewsKind.Confessed => $"{who} confessed: {(told.Thing is DefinitionId good ? $"{told.Amount} {config.Goods.GetDisplayName(good)}" : "a Scheme")}, taken from {other}. The court forgave it",
            ForbiddenNewsKind.TruceCalled => $"{who} forbade all attacks for {told.Amount} seconds",
            ForbiddenNewsKind.CrewRetired => $"{told.Amount} of {(told.Side == reader ? "your" : $"{SideNames.Of(told.Side)}'s")} Workers grew old in a Glade and went home for good",
            ForbiddenNewsKind.DangerEnded => told.Thing is DefinitionId inside ? $"{who} ended a danger: {config.FindGlade(inside)?.DisplayName}" : $"{who} ended the danger in a Glade",
            ForbiddenNewsKind.TimeStopped => $"{who} stopped time in one place for {told.Amount} seconds. {(told.Side == reader ? "Your" : "Its")} HQ stands still as well",
            ForbiddenNewsKind.CoversThinned => told.Amount > 0 ? $"{who} put the forest to sleep: the Cover of every Glade is thin now" : $"{who} salted the ground: no Cover stands round the Glades near there",
            ForbiddenNewsKind.StarLoose => $"A star is loose and drifts to {(told.Side == reader ? "your" : $"{SideNames.Of(told.Side)}'s")} {config.Buildings.Find(told.Thing ?? default)?.DisplayName}. It burns what is below",
            ForbiddenNewsKind.RelicsTold => $"{who} know{(told.Side == reader ? string.Empty : "s")} from now on where every Relic is",
            ForbiddenNewsKind.GiantAwake => $"{who} woke the giant. In {told.Amount} seconds it walks straight ahead, through everything on the line on the Map",
            ForbiddenNewsKind.StormsCameBack => $"The Nail of {SideNames.Of(told.Side)} is out: every Storm it kept away came down there at once",
            ForbiddenNewsKind.GladeWoke => "A Glade woke up: somebody was too loud in there",
            ForbiddenNewsKind.CoverClosed => "The Cover of a Glade closed again behind everybody",
            ForbiddenNewsKind.GuardianHungry => $"{UnitName(told, config)} has nothing to live on at its post",
            ForbiddenNewsKind.GuardianTurned => $"{UnitName(told, config)} went without for too long and turned on you",
            ForbiddenNewsKind.CoatMoved => $"The Empty Coat works in {(told.Side == reader ? "your" : $"{SideNames.Of(told.Side)}'s")} {config.Buildings.Find(told.Thing ?? default)?.DisplayName} now",
            ForbiddenNewsKind.StormEnded => $"{who} used up a star, and the Storm is over",
            ForbiddenNewsKind.StarPassed => $"{who} had to buy the star from {other} for {told.Amount} Credits",
            ForbiddenNewsKind.StarPaid => $"The last chain broke: {who} had the star and paid {told.Amount} Credits for the damage",
            ForbiddenNewsKind.PriceFrozen => $"{who} froze the price of {config.Goods.GetDisplayName(told.Thing ?? default)} for {told.Amount} seconds",
            _ => string.Empty,
        };
    }

    private static string UnitName(ForbiddenNews told, MatchConfig config) => config.Units.Find(told.Thing ?? default)?.DisplayName ?? "Your guardian";

    private static string BurdenName(DefinitionId kind, MatchConfig config) => config.FindBurden(kind)?.DisplayName ?? kind.Value;
}
