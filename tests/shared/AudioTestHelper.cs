using Godot;
using static GdUnit4.Assertions;

namespace NexusClash.Tests.Shared;

/// <summary>Assertions for imported cue sounds, including cues that pick randomly between several takes.</summary>
internal static class AudioTestHelper
{
    /// <summary>Asserts the stream has audio; for an AudioStreamRandomizer, asserts every take has audio.</summary>
    public static void AssertPlayable(AudioStream? stream)
    {
        AssertThat(stream).IsNotNull();
        if (stream is AudioStreamRandomizer randomizer)
        {
            AssertThat(randomizer.StreamsCount).IsGreater(0);
            for (int i = 0; i < randomizer.StreamsCount; i++)
            {
                AudioStream? take = randomizer.GetStream(i);
                AssertThat(take).IsNotNull();
                AssertThat(take!.GetLength()).IsGreater(0.0);
            }

            return;
        }

        AssertThat(stream!.GetLength()).IsGreater(0.0);
    }
}
