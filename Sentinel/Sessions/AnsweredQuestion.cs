namespace Sentinel.Sessions;

using JetBrains.Annotations;

[UsedImplicitly(ImplicitUseTargetFlags.WithMembers)]
public sealed record AnsweredQuestion(string Question, string Context, string Recommendation, IReadOnlyList<string> Options);
