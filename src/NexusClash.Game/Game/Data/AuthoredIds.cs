using System;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Data;

/// <summary>Converts the definition ids Resources author as text.</summary>
public static class AuthoredIds
{
    public static ValueList<DefinitionId> ToIds(string[] authored) => [.. Array.ConvertAll(authored, id => new DefinitionId(id))];
}
