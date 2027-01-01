namespace Sentinel.Machine;

using System.Diagnostics.CodeAnalysis;

public sealed record OperatorFile(IReadOnlyList<OperatorRow> Answered, IReadOnlyList<OperatorRow> Asked)
{
    [AllowNull]
    public IReadOnlyList<CommittedRow> Committed { get => field; init => field = value ?? []; } = [];

    [AllowNull]
    public IReadOnlyList<MarkedRow> Marked { get => field; init => field = value ?? []; } = [];

    [AllowNull]
    public IReadOnlyList<HandoffRow> Handoffs { get => field; init => field = value ?? []; } = [];

    [AllowNull]
    public IReadOnlyList<OperatorRow> Decided { get => field; init => field = value ?? []; } = [];

    internal static OperatorFile NothingYet { get; } = new([], []);

    internal OperatorFile With(IEnumerable<OperatorRow> answered, IEnumerable<OperatorRow> asked) =>
        this with { Answered = Merged(Answered, answered), Asked = Merged(Asked, asked) };

    internal OperatorFile With(IEnumerable<CommittedRow> committed) =>
        this with { Committed = [.. committed.Concat(Committed).DistinctBy(row => row.Id, StringComparer.Ordinal)] };

    internal OperatorFile With(IEnumerable<MarkedRow> marked) =>
        this with { Marked = [.. marked.Concat(Marked).DistinctBy(row => row.Id, StringComparer.Ordinal)] };

    internal OperatorFile With(IEnumerable<HandoffRow> handoffs) =>
        this with { Handoffs = [.. handoffs.Concat(Handoffs).DistinctBy(row => (row.SessionId, row.Id))] };

    internal OperatorFile WithDecided(IEnumerable<OperatorRow> decided) =>
        this with { Decided = Merged(Decided, decided) };

    private static IReadOnlyList<OperatorRow> Merged(IEnumerable<OperatorRow> held, IEnumerable<OperatorRow> arrived) =>
        [.. arrived.Concat(held).DistinctBy(row => row.Id, StringComparer.Ordinal)];
}
