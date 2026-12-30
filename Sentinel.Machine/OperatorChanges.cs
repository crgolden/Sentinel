namespace Sentinel.Machine;

using JetBrains.Annotations;

[UsedImplicitly(ImplicitUseTargetFlags.WithMembers)]
public sealed record OperatorChanges(long Revision, IReadOnlyList<OperatorRow> Answered, IReadOnlyList<OperatorRow> Asked);
