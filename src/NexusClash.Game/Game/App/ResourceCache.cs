using System;
using System.Collections.Generic;
using Godot;

namespace NexusClash.App;

/// <summary>
/// Retains strong C# references to loaded Godot Resources (scenes, shaders, themes)
/// so the managed wrapper is never finalized while Godot's native resource cache still
/// holds the same native pointer (preventing Godot 4.7.2 GCHandle finalizer races).
/// </summary>
public static class ResourceCache
{
    private static readonly Dictionary<string, Resource> _cache = new(StringComparer.Ordinal);

    /// <summary>Loads and caches a Resource of type <typeparamref name="T"/> at <paramref name="path"/>.</summary>
    public static T Load<T>(string path) where T : Resource
    {
        if (_cache.TryGetValue(path, out Resource? existing) && existing is T typed && GodotObject.IsInstanceValid(typed))
        {
            return typed;
        }

        T loaded = ResourceLoader.Load<T>(path)
            ?? throw new InvalidOperationException($"Failed to load {typeof(T).Name} at {path}.");
        _cache[path] = loaded;
        return loaded;
    }

    /// <summary>Attempts to load and cache a Resource of type <typeparamref name="T"/> at <paramref name="path"/>.</summary>
    public static T? LoadOrNull<T>(string path) where T : Resource
    {
        if (_cache.TryGetValue(path, out Resource? existing) && existing is T typed && GodotObject.IsInstanceValid(typed))
        {
            return typed;
        }

        T? loaded = ResourceLoader.Load<T>(path);
        if (loaded != null)
        {
            _cache[path] = loaded;
        }

        return loaded;
    }
}
