using System;
using System.Globalization;
using System.Text.RegularExpressions;
using Godot;
using NexusClash.Simulation.Events;

namespace NexusClash.Data;

/// <summary>
/// Fills the numbers into an authored text from the Resource it describes, so the text follows the data. "{Aura.Radius}" is the
/// <c>Radius</c> of its <c>Aura</c>, a step into a list is an index from 0, as in "{Conditions.0.Seconds}", one into a Dictionary
/// is its key, and one into cells is X or Y. "{MoveFactor:%}" is how far a factor or share is from 1, so both 1.3 and 0.7 give "30%"; "{MaxBonus:share}" gives 0.4 as "40%",
/// and "{TaxPerMille:permille}" 400 as the same. "{PerMille:change}" is how far that is from 1000, and "{MealSeconds:minutes}" gives 300 as "5".
/// "{Contest.Price:prize}" is what a prize comes to in a match whose Host made prizes small or large.
/// </summary>
public static partial class DataText
{
    /// <summary>The <paramref name="text"/> with its numbers; a name that <paramref name="source"/> doesn't have stays as written.</summary>
    /// <param name="text">The authored text.</param>
    /// <param name="source">The Resource it describes.</param>
    /// <param name="asPlayed">What a number, by the Resource that has it and its name there, comes to in the match on screen; null for the numbers as authored. Shares and factors stay as they are.</param>
    /// <param name="prizePerMille">What prizes are worth in the match on screen, in thousandths of the authored ones.</param>
    public static string Fill(string text, GodotObject source, Func<GodotObject, string, double, double>? asPlayed = null, int prizePerMille = 1000) => Placeholder().Replace(text, match =>
    {
        Variant value = source;
        GodotObject owner = source;
        string[] steps = match.Groups["path"].Value.Split('.');
        foreach (string step in steps)
        {
            owner = value.VariantType == Variant.Type.Object && value.AsGodotObject() is { } inside ? inside : owner;
            value = Step(value, step);
        }

        if (value.VariantType is not (Variant.Type.Int or Variant.Type.Float))
        {
            return match.Value;
        }

        double number = value.AsDouble();
        return match.Groups["format"].Value switch
        {
            "%" => Percent(Mathf.Abs(number - 1.0)),
            "share" => Percent(number),
            "permille" => Percent(number / 1000.0),
            "change" => Percent(Mathf.Abs((number / 1000.0) - 1.0)),
            "prize" => Prize.Of((int)number, prizePerMille).ToString(CultureInfo.InvariantCulture),
            "minutes" => (number / 60.0).ToString("0.#", CultureInfo.InvariantCulture),
            _ => (asPlayed?.Invoke(owner, steps[^1], number) ?? number).ToString("0.##", CultureInfo.InvariantCulture),
        };
    });

    /// <summary>The <paramref name="text"/> with the numbers of <paramref name="source"/> only where it is named first, as in "{Colony.Weather.CalmSeconds}" for a <paramref name="name"/> of "Colony": for a text about several Resources.</summary>
    public static string FillNamed(string text, string name, GodotObject source) => !text.Contains($"{{{name}.") ? text
        : Placeholder().Replace(text, match => match.Value.StartsWith($"{{{name}.") ? Fill($"{{{match.Value[(name.Length + 2)..]}", source) : match.Value);

    private static Variant Step(Variant from, string step) => from.VariantType switch
    {
        Variant.Type.Object when from.AsGodotObject() is { } source => source.Get(step),
        Variant.Type.Array when int.TryParse(step, CultureInfo.InvariantCulture, out int index) && index < from.AsGodotArray().Count => from.AsGodotArray()[index],
        Variant.Type.PackedInt32Array when int.TryParse(step, CultureInfo.InvariantCulture, out int index) && index < from.AsInt32Array().Length => from.AsInt32Array()[index],
        Variant.Type.Dictionary when from.AsGodotDictionary().TryGetValue(step, out Variant value) => value,
        Variant.Type.Vector2I when step is "X" or "Y" => step == "X" ? from.AsVector2I().X : from.AsVector2I().Y,
        _ => default,
    };

    private static string Percent(double share) => $"{Mathf.RoundToInt(share * 100.0)}%";

    [GeneratedRegex(@"\{(?<path>\w+(\.\w+)*)(:(?<format>%|share|permille|change|minutes|prize))?\}")]
    private static partial Regex Placeholder();
}
