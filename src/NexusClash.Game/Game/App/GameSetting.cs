using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace NexusClash.App;

/// <summary>One thing the player can set, with its default and its key in settings.cfg. <see cref="GameSettings"/> keeps them all, and applies and saves each change.</summary>
public abstract class GameSetting(string key)
{
    /// <summary>Raised after each change but not when the file is read.</summary>
    public event Action? Changed;

    public string Key { get; } = key;

    public abstract bool IsDefault { get; }

    /// <summary>Back to the default.</summary>
    public abstract void Reset();

    internal abstract void ReadFrom(ConfigFile file, string section);

    internal abstract void WriteTo(ConfigFile file, string section);

    protected void NoteChange() => Changed?.Invoke();
}

/// <summary>A <see cref="GameSetting"/> with a value of type <typeparamref name="T"/>.</summary>
public abstract class GameSetting<[MustBeVariant] T>(string key, T standard) : GameSetting(key) where T : notnull
{
    private T _value = standard;

    public T Default { get; } = standard;

    /// <summary>What it is set to. A value it can't have becomes the nearest it can, or the default.</summary>
    public T Value
    {
        get => _value;
        set
        {
            T fitted = Fit(value);
            if (!EqualityComparer<T>.Default.Equals(fitted, _value))
            {
                _value = fitted;
                NoteChange();
            }
        }
    }

    public override bool IsDefault => EqualityComparer<T>.Default.Equals(_value, Default);

    public override void Reset() => Value = Default;

    /// <summary>Sets the value without telling anybody, for what an older file says in another way.</summary>
    internal void Take(T value) => _value = Fit(value);

    internal override void ReadFrom(ConfigFile file, string section)
    {
        var own = Variant.From(Default);
        Variant saved = file.GetValue(section, Key, own);
        bool isReadable = saved.VariantType == own.VariantType || (own.VariantType == Variant.Type.Float && saved.VariantType == Variant.Type.Int);
        _value = isReadable ? Fit(saved.As<T>()) : Default;
    }

    internal override void WriteTo(ConfigFile file, string section) => file.SetValue(section, Key, Variant.From(_value));

    protected abstract T Fit(T value);
}

/// <summary>A number between two others.</summary>
public sealed class NumberSetting(string key, float standard, float min, float max) : GameSetting<float>(key, standard)
{
    public float Min { get; } = min;
    public float Max { get; } = max;

    /// <summary>The value in whole percent, as the player sees it.</summary>
    public int Percent => Mathf.RoundToInt(Value * 100f);

    protected override float Fit(float value) => Mathf.Clamp(value, Min, Max);
}

/// <summary>Something on or off.</summary>
public sealed class SwitchSetting(string key, bool standard) : GameSetting<bool>(key, standard)
{
    protected override bool Fit(bool value) => value;
}

/// <summary>One of a few values.</summary>
public sealed class ChoiceSetting<[MustBeVariant] T>(string key, T standard, IReadOnlyList<T> choices) : GameSetting<T>(key, standard) where T : notnull
{
    public IReadOnlyList<T> Choices { get; } = choices;

    protected override T Fit(T value) => Choices.Contains(value) ? value : Default;
}
