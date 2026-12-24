using System;
using System.Collections.Generic;
using Godot;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Data;

/// <summary>Indexes the definitions of an authored catalogue by id, refusing one with a missing, malformed or repeated id.</summary>
internal static class CatalogIds
{
    /// <summary>The definitions in authored order and by id; empty slots are skipped.</summary>
    /// <exception cref="InvalidOperationException">A definition has no usable id, or two share one.</exception>
    public static (List<T> All, Dictionary<DefinitionId, T> ById) Index<T>(
        IReadOnlyList<T?> authored, Func<T, string> idOf, Func<T, string> nameOf, string kind, string path)
        where T : Resource
    {
        string catalog = string.IsNullOrEmpty(path) ? $"The {kind} catalogue" : path;
        List<T> all = new(authored.Count);
        Dictionary<DefinitionId, T> byId = new(authored.Count);
        for (int i = 0; i < authored.Count; i++)
        {
            if (authored[i] is not T definition)
            {
                continue;
            }

            string id = idOf(definition);
            string entry = $"{catalog}: {kind} {i + 1} (\"{nameOf(definition)}\")";
            if (string.IsNullOrEmpty(id))
            {
                throw new InvalidOperationException($"{entry} has no id.");
            }

            DefinitionId parsed;
            try
            {
                parsed = new DefinitionId(id);
            }
            catch (ArgumentException e)
            {
                throw new InvalidOperationException($"{entry}: {e.Message}", e);
            }

            if (!byId.TryAdd(parsed, definition))
            {
                throw new InvalidOperationException($"{entry} repeats the id \"{id}\" of \"{nameOf(byId[parsed])}\".");
            }

            all.Add(definition);
        }

        return (all, byId);
    }
}
