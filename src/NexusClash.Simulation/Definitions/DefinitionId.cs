using System;
using System.Text.RegularExpressions;

namespace NexusClash.Simulation.Definitions;

/// <summary>
/// The stable id of a definition record, such as <c>worker</c> or <c>metal_factory</c>: lowercase
/// snake_case. Orders and entities name definitions by this id, never by a type enum.
/// </summary>
public readonly partial record struct DefinitionId
{
    public DefinitionId(string value)
    {
        if (value is null || !IdPattern().IsMatch(value))
        {
            throw new ArgumentException($"Definition id \"{value}\" is not lowercase snake_case.", nameof(value));
        }

        Value = value;
    }

    public string Value { get; }

    public override string ToString() => Value;

    [GeneratedRegex("^[a-z][a-z0-9]*(_[a-z0-9]+)*$")]
    private static partial Regex IdPattern();
}
