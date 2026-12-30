namespace Sentinel.Machine;

public sealed record OperatorFile(IReadOnlyList<OperatorRow> Answered, IReadOnlyList<OperatorRow> Asked)
{
    internal static OperatorFile NothingYet { get; } = new([], []);

    internal OperatorFile With(IEnumerable<OperatorRow> answered, IEnumerable<OperatorRow> asked) =>
        new(Merged(Answered, answered), Merged(Asked, asked));

    private static IReadOnlyList<OperatorRow> Merged(IEnumerable<OperatorRow> held, IEnumerable<OperatorRow> arrived) =>
        [.. arrived.Concat(held).DistinctBy(row => row.Id, StringComparer.Ordinal)];
}
