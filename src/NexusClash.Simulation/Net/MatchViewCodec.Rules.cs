using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Views;

namespace NexusClash.Simulation.Net;

/// <summary>The wire form of a Side's Rule state.</summary>
public static partial class MatchViewCodec
{
    private static void WriteRuleStates(PacketWriter writer, ValueList<RuleStateView> states)
    {
        writer.WriteCount(states.Count);
        foreach (RuleStateView state in states)
        {
            writer.Write(state.Rule);
            writer.Write(state.Status);
            WriteOptionalDefinition(writer, state.Subject);
            writer.WriteCount(state.Measures.Count);
            foreach (RuleMeasure measure in state.Measures)
            {
                writer.Write(measure.Kind);
                writer.Write(measure.Amount);
                writer.Write(measure.Goal);
            }

            writer.Write(state.SecondsLeft.HasValue);
            writer.Write(state.SecondsLeft ?? 0f);
            writer.WriteCount(state.Choices.Count);
            foreach (DefinitionId choice in state.Choices)
            {
                writer.Write(choice);
            }

            writer.Write(state.CanChoose);
            writer.Write(state.IsPrivate);
            writer.Write(state.ShownAt);
        }
    }

    private static ValueList<RuleStateView> ReadRuleStates(PacketReader reader)
    {
        var states = new RuleStateView[reader.ReadCount()];
        for (int i = 0; i < states.Length; i++)
        {
            DefinitionId rule = reader.ReadDefinitionId();
            DefinitionId status = reader.ReadDefinitionId();
            DefinitionId? subject = ReadOptionalDefinition(reader);
            var measures = new RuleMeasure[reader.ReadCount()];
            for (int j = 0; j < measures.Length; j++)
            {
                measures[j] = new RuleMeasure(reader.ReadDefinitionId(), reader.ReadInt32(), reader.ReadInt32());
            }

            bool hasTime = reader.ReadBool();
            float seconds = reader.ReadSingle();
            var choices = new DefinitionId[reader.ReadCount()];
            for (int j = 0; j < choices.Length; j++)
            {
                choices[j] = reader.ReadDefinitionId();
            }

            states[i] = new RuleStateView(rule, status, subject)
            {
                Measures = [.. measures],
                SecondsLeft = hasTime ? seconds : null,
                Choices = [.. choices],
                CanChoose = reader.ReadBool(),
                IsPrivate = reader.ReadBool(),
                ShownAt = reader.ReadEntityId(),
            };
        }

        return [.. states];
    }
}
