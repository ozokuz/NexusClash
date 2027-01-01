using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Reflection;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;

namespace NexusClash.Simulation.Tests.Shared;

/// <summary>
/// The JSON form of definition records, as in Shared/ShippedData. It goes by the records themselves, so a new
/// record, value or ability effect needs nothing here. A value a record has without being given one is left out.
/// </summary>
internal static class ShippedJson
{
    private const int LineLength = 140;

    private static readonly JsonSerializerOptions _options = new()
    {
        Converters = { new IdConverter(), new AmountsConverter(), new ValueListConverter(), new VectorConverter<Vector2>(2), new VectorConverter<Vector3>(3), new JsonStringEnumConverter() },
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        NumberHandling = JsonNumberHandling.AllowNamedFloatingPointLiterals,
        TypeInfoResolver = new DefaultJsonTypeInfoResolver { Modifiers = { LeaveOutWhatIsWorkedOut, LeaveOutDefaults, NameEffects } },
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
    };

    public static T Read<T>(string json) => JsonSerializer.Deserialize<T>(json, _options)!;

    /// <summary><paramref name="value"/> as text, with whatever fits a line on one.</summary>
    public static string Write<T>(T value) => Layout(JsonSerializer.SerializeToNode(value, _options), string.Empty, 0) + "\n";

    private static string Layout(JsonNode? node, string indent, int used)
    {
        string line = OnOneLine(node);
        if (indent.Length + used + line.Length <= LineLength || node is not (JsonObject or JsonArray))
        {
            return line;
        }

        string deeper = indent + "  ";
        return node is JsonObject named
            ? $"{{\n{string.Join(",\n", named.Select(each => $"{deeper}\"{each.Key}\": {Layout(each.Value, deeper, each.Key.Length + 5)}"))}\n{indent}}}"
            : $"[\n{string.Join(",\n", node.AsArray().Select(item => deeper + Layout(item, deeper, 1)))}\n{indent}]";
    }

    private static string OnOneLine(JsonNode? node) => node switch
    {
        null => "null",
        JsonObject { Count: 0 } => "{}",
        JsonObject named => $"{{ {string.Join(", ", named.Select(each => $"\"{each.Key}\": {OnOneLine(each.Value)}"))} }}",
        JsonArray list => $"[{string.Join(", ", list.Select(OnOneLine))}]",
        _ => node.ToJsonString(),
    };

    private static void LeaveOutWhatIsWorkedOut(JsonTypeInfo type)
    {
        for (int i = type.Properties.Count - 1; i >= 0; i--)
        {
            if (type.Properties[i].AttributeProvider is PropertyInfo { CanWrite: false })
            {
                type.Properties.RemoveAt(i);
            }
        }
    }

    private static void LeaveOutDefaults(JsonTypeInfo type)
    {
        if (type.Kind != JsonTypeInfoKind.Object || type.Type.IsValueType || type.Type.GetConstructor(Type.EmptyTypes) is not { } constructor)
        {
            return;
        }

        object fresh = constructor.Invoke(null);
        foreach (JsonPropertyInfo property in type.Properties.Where(property => !property.IsRequired))
        {
            object? unset = property.Get!(fresh);
            property.ShouldSerialize = (_, value) => !Equals(value, unset);
        }
    }

    /// <summary>The effect of an ability or a card says which one it is.</summary>
    private static void NameEffects(JsonTypeInfo type)
    {
        if (type.Type != typeof(AbilityEffect) && type.Type != typeof(CardEffect) && type.Type != typeof(Events.ContestRules) && type.Type != typeof(Events.EventEffect) && type.Type != typeof(NexusClash.Simulation.Glades.GladeOpening) && type.Type != typeof(NexusClash.Simulation.Glades.Relics.RelicPower) && type.Type != typeof(AnimalHabit)
            && type.Type != typeof(NexusClash.Simulation.Glades.Ruins.RuinRecord)
            && type.Type != typeof(NexusClash.Simulation.Peoples.PeopleWish) && type.Type != typeof(NexusClash.Simulation.Peoples.PeopleGift) && type.Type != typeof(StoryRules))
        {
            return;
        }

        type.PolymorphismOptions = new JsonPolymorphismOptions();
        foreach (Type effect in type.Type.Assembly.GetTypes().Where(each => each.IsSubclassOf(type.Type) && !each.IsAbstract).OrderBy(each => each.Name, StringComparer.Ordinal))
        {
            type.PolymorphismOptions.DerivedTypes.Add(new JsonDerivedType(effect, effect.Name));
        }
    }

    private sealed class IdConverter : JsonConverter<DefinitionId>
    {
        public override DefinitionId Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) => new(reader.GetString()!);

        public override void Write(Utf8JsonWriter writer, DefinitionId value, JsonSerializerOptions options) => writer.WriteStringValue(value.Value);
    }

    /// <summary>Amounts of Goods by Good, in the order they are listed.</summary>
    private sealed class AmountsConverter : JsonConverter<GoodAmounts>
    {
        public override GoodAmounts Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) =>
            [.. JsonNode.Parse(ref reader)!.AsObject().Select(each => new GoodAmount(new DefinitionId(each.Key), each.Value!.GetValue<int>()))];

        public override void Write(Utf8JsonWriter writer, GoodAmounts value, JsonSerializerOptions options)
        {
            writer.WriteStartObject();
            foreach (GoodAmount amount in value)
            {
                writer.WriteNumber(amount.Good.Value, amount.Amount);
            }

            writer.WriteEndObject();
        }
    }

    private sealed class ValueListConverter : JsonConverterFactory
    {
        public override bool CanConvert(Type typeToConvert) => typeToConvert.IsGenericType && typeToConvert.GetGenericTypeDefinition() == typeof(ValueList<>);

        public override JsonConverter CreateConverter(Type typeToConvert, JsonSerializerOptions options) =>
            (JsonConverter)Activator.CreateInstance(typeof(Of<>).MakeGenericType(typeToConvert.GetGenericArguments()))!;

        private sealed class Of<T> : JsonConverter<ValueList<T>>
        {
            public override ValueList<T> Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) =>
                ValueList.Create<T>(JsonSerializer.Deserialize<T[]>(ref reader, options));

            public override void Write(Utf8JsonWriter writer, ValueList<T> value, JsonSerializerOptions options) =>
                JsonSerializer.Serialize(writer, (IEnumerable<T>)value, options);
        }
    }

    /// <summary>A vector as the list of its components.</summary>
    private sealed class VectorConverter<T>(int components) : JsonConverter<T>
        where T : struct
    {
        public override T Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) =>
            (T)Activator.CreateInstance(typeof(T), [.. JsonSerializer.Deserialize<float[]>(ref reader, options)!.Cast<object>()])!;

        public override void Write(Utf8JsonWriter writer, T value, JsonSerializerOptions options)
        {
            Vector4 all = value is Vector2 flat ? new Vector4(flat, 0f, 0f) : new Vector4((Vector3)(object)value, 0f);
            JsonSerializer.Serialize(writer, Enumerable.Range(0, components).Select(i => all[i]), options);
        }
    }
}
