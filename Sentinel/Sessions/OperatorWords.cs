namespace Sentinel.Sessions;

using JetBrains.Annotations;

[UsedImplicitly(ImplicitUseTargetFlags.WithMembers)]
public sealed record OperatorWords(OperatorWordsKind Kind, string SessionId, string Id, string Text, DateTimeOffset At, AnsweredQuestion? About);
