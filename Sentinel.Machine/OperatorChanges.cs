namespace Sentinel.Machine;

using System.Diagnostics.CodeAnalysis;
using JetBrains.Annotations;

[UsedImplicitly(ImplicitUseTargetFlags.WithMembers)]
public sealed record OperatorChanges(long Revision, IReadOnlyList<OperatorRow> Answered, IReadOnlyList<OperatorRow> Asked)
{
    [AllowNull]
    public IReadOnlyList<CommittedRow> Committed { get => field; init => field = value ?? []; } = [];

    [AllowNull]
    public IReadOnlyList<MarkedRow> Marked { get => field; init => field = value ?? []; } = [];

    [AllowNull]
    public IReadOnlyList<HandoffRow> Handoffs { get => field; init => field = value ?? []; } = [];

    [AllowNull]
    public IReadOnlyList<OperatorRow> Decided { get => field; init => field = value ?? []; } = [];
}
