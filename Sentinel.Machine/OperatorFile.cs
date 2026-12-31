namespace Sentinel.Machine;

using System.Diagnostics.CodeAnalysis;

public sealed record OperatorFile(IReadOnlyList<OperatorRow> Answered, IReadOnlyList<OperatorRow> Asked)
{
    [AllowNull]
    public IReadOnlyList<CommittedRow> Committed { get => field; init => field = value ?? []; } = [];

    internal static OperatorFile NothingYet { get; } = new([], []);

    internal OperatorFile With(IEnumerable<OperatorRow> answered, IEnumerable<OperatorRow> asked) =>
        this with { Answered = Merged(Answered, answered), Asked = Merged(Asked, asked) };

    internal OperatorFile With(IEnumerable<CommittedRow> committed) =>
        this with { Committed = [.. committed.Concat(Committed).DistinctBy(row => row.Id, StringComparer.Ordinal)] };

    private static IReadOnlyList<OperatorRow> Merged(IEnumerable<OperatorRow> held, IEnumerable<OperatorRow> arrived) =>
        [.. arrived.Concat(held).DistinctBy(row => row.Id, StringComparer.Ordinal)];
}
