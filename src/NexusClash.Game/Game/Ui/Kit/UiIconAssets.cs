using System.Collections.Generic;
using Godot;
using NexusClash.Data;
using NexusClash.Systems.Goods;

namespace NexusClash.Ui.Kit;

/// <summary>
/// The drawn UI icons. Good and robot icons carry their own colours (show them
/// untinted); Pause, Play and Arrow are white shapes to tint with Modulate.
/// Ported 1:1 from Unity's UiIcons.
/// </summary>
public enum UiIcon
{
    Wood = 0,
    Ore = 1,
    Crystal = 2,
    Metal = 3,
    Ammo = 4,
    Robot = 5,
    Pause = 6,
    Play = 7,
    Arrow = 8,
    Worker = 9,
    CombatRobot = 10
}

/// <summary>Cached lookup for UI, Good, and Robot icon textures.</summary>
public static class UiIcons
{
    public const string IconFolder = "res://Game/Ui/Kit/Icons";

    private static readonly Dictionary<UiIcon, Texture2D> _cache = new();

    public static string ResourcePathFor(UiIcon icon) => $"{IconFolder}/{icon.ToString().ToSnakeCase()}.png";

    public static Texture2D? Get(UiIcon icon)
    {
        if (_cache.TryGetValue(icon, out Texture2D? cached))
        {
            return cached;
        }

        string path = ResourcePathFor(icon);
        Texture2D? tex = LoadTexture(path);
        if (tex != null)
        {
            _cache[icon] = tex;
        }

        return tex;
    }

    public static Texture2D? LoadTexture(string resPath)
    {
        if (string.IsNullOrEmpty(resPath))
        {
            return null;
        }

        if (ResourceLoader.Exists(resPath))
        {
            Texture2D? loaded = ResourceLoader.Load<Texture2D>(resPath);
            if (loaded != null)
            {
                return loaded;
            }
        }

        string abs = ProjectSettings.GlobalizePath(resPath);
        if (System.IO.File.Exists(abs))
        {
            Image img = new();
            if (img.Load(abs) == Error.Ok)
            {
                return ImageTexture.CreateFromImage(img);
            }
        }

        return null;
    }

    public static Texture2D? Good(GoodType good) => GoodCatalog.GetIcon(good) ?? Get(ToIcon(good));

    public static UiIcon ToIcon(RobotType type) =>
        type == RobotType.CombatRobot ? UiIcon.CombatRobot : UiIcon.Worker;

    public static Texture2D? Robot(RobotType type) => BuildingCatalog.GetRobotIcon(type) ?? Get(ToIcon(type));

    public static UiIcon ToIcon(GoodType good) => (UiIcon)(int)good;

    public static void ClearCache() => _cache.Clear();
}
