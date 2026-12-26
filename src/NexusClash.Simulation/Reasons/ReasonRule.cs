using System;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;

namespace NexusClash.Simulation.Reasons;

/// <summary>What a step of a chain leaves open. A new system may ask a question of its own.</summary>
internal enum QuestionKind
{
    /// <summary>Why does building <see cref="Question.At"/> stand still?</summary>
    StandsStill,

    /// <summary>Why does <see cref="Question.At"/> not have the Good?</summary>
    Lacks,

    /// <summary>Why does nobody carry the Good from <see cref="Question.From"/> to <see cref="Question.At"/>? At none when it stands in no circle.</summary>
    NotCarried,

    /// <summary>Why does nobody go to work at <see cref="Question.At"/>?</summary>
    NobodyComes,

    /// <summary>Why does no food come to the HQ <see cref="Question.At"/>, such as the Good?</summary>
    Unfed,

    /// <summary>Why does no power come to <see cref="Question.At"/>?</summary>
    Unpowered,
}

/// <summary>A question about a building; two equal ones in a chain mean that it goes round in a circle.</summary>
internal readonly record struct Question(QuestionKind Kind, EntityId At, DefinitionId? Good = null, EntityId From = default);

/// <summary>What a rule found: a step, and the question behind it. Without a next question the chain ends here, with the Orders that would help.</summary>
internal readonly record struct Answer(ReasonStep Step, Question? Next = null, StandstillWeight Weight = StandstillWeight.Stuck)
{
    /// <summary>True when it needs the player at once, whatever is behind it.</summary>
    public bool IsUrgent { get; init; }

    /// <summary>At most two are kept; one that is null would not help.</summary>
    public MatchOrder?[] Helps { get; init; } = [];
}

/// <summary>
/// One reason: the question it answers, and how it is found out. <see cref="Find"/> only reads the match and returns null when it isn't the
/// reason. Rules are tried in the order of <see cref="ReasonRules.All"/>, and the first answer counts.
/// </summary>
internal sealed record ReasonRule(QuestionKind Question, Func<ReasonSearch, Question, Answer?> Find)
{
    /// <summary>A rule for questions about a Good, which it is handed.</summary>
    public static ReasonRule OfGood(QuestionKind question, Func<ReasonSearch, Question, DefinitionId, Answer?> find) =>
        new(question, (search, asked) => asked.Good is DefinitionId good ? find(search, asked, good) : null);
}
