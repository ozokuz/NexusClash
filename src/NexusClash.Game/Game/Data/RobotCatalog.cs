using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using Godot;
using NexusClash.Entities.Robots;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Data;

/// <summary>
/// The Robots a match uses, found by definition id and listed in their authored order: what the
/// production panel, the Idle finder, the views and the HUD read a Robot's name, icon, scene and cost from.
/// </summary>
public sealed class RobotCatalog
{
    public const string DefaultRobotCatalogPath = "res://Game/Data/robot_catalog.tres";

    private static RobotCatalog? _default;
    private static RobotCatalogResource? _defaultResource;

    private readonly Dictionary<DefinitionId, RobotDefinition> _byId;

    private RobotCatalog(IReadOnlyList<RobotDefinition> robots, Dictionary<DefinitionId, RobotDefinition> byId)
    {
        All = robots;
        _byId = byId;
    }

    /// <summary>The catalogue authored in robot_catalog.tres.</summary>
    public static RobotCatalog Default
    {
        get
        {
            if (_default == null)
            {
                _defaultResource = ResourceLoader.Load<RobotCatalogResource>(DefaultRobotCatalogPath)
                    ?? throw new InvalidOperationException($"Failed to load RobotCatalogResource at {DefaultRobotCatalogPath}.");
                _default = Build(_defaultResource, fallback: null);
            }

            return _default;
        }
    }

    /// <summary>Every Robot, in production panel and hotkey order.</summary>
    public IReadOnlyList<RobotDefinition> All { get; }

    /// <summary>The Robot each Side starts with: the first that gathers.</summary>
    public RobotDefinition Worker
    {
        get
        {
            foreach (RobotDefinition robot in All)
            {
                if (robot.CanGather)
                {
                    return robot;
                }
            }

            throw new InvalidOperationException("The Robot catalogue has no Robot that gathers.");
        }
    }

    /// <summary>
    /// The catalogue of <paramref name="authored"/>, followed by the default Robots it does not
    /// author; the default catalogue when null.
    /// </summary>
    public static RobotCatalog For(RobotCatalogResource? authored)
    {
        RobotCatalog standard = Default;
        return authored == null || ReferenceEquals(authored, _defaultResource) ? standard : Build(authored, standard);
    }

    public static void Reload()
    {
        _default = null;
        _defaultResource = null;
    }

    public RobotDefinition? Find(DefinitionId id) => _byId.GetValueOrDefault(id);

    public bool TryFind(DefinitionId id, [NotNullWhen(true)] out RobotDefinition? robot) => _byId.TryGetValue(id, out robot);

    /// <summary>The Robot's name for the player, or its id when the catalogue has no such Robot.</summary>
    public string GetDisplayName(DefinitionId id) => Find(id)?.DisplayName ?? id.Value;

    private static RobotCatalog Build(RobotCatalogResource authored, RobotCatalog? fallback)
    {
        (List<RobotDefinition> all, Dictionary<DefinitionId, RobotDefinition> byId) =
            CatalogIds.Index(authored.Robots, r => r.Id, r => r.DisplayName, "Robot", authored.ResourcePath);
        foreach (RobotDefinition robot in fallback?.All ?? [])
        {
            if (byId.TryAdd(robot.DefinitionId, robot))
            {
                all.Add(robot);
            }
        }

        return new RobotCatalog(all, byId);
    }
}
