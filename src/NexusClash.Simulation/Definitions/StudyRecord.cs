namespace NexusClash.Simulation.Definitions;

/// <summary>What a building does that its crew studies in: it turns their time into Knowledge, for one technology at a time.</summary>
/// <param name="KnowledgePerMinute">How much, at full speed.</param>
public sealed record StudyRecord(float KnowledgePerMinute);

/// <summary>Samples: what an expedition finds at a strange place, and what those who study learn from it at home.</summary>
/// <param name="Good">What they are as Goods.</param>
/// <param name="Knowledge">What one is worth. It is used up for that.</param>
/// <param name="Room">How many a building keeps beside those who study.</param>
public sealed record SampleRecord(DefinitionId Good, int Knowledge, int Room);
