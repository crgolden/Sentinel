namespace Sentinel.Machine;

using System.Diagnostics.CodeAnalysis;
using System.Text.Json;
using JetBrains.Annotations;

[UsedImplicitly(ImplicitUseTargetFlags.WithMembers)]
public sealed record StoredSession(JsonElement Record, IReadOnlyList<OperatorRow> Answered, IReadOnlyList<OperatorRow> Asked)
{
    [AllowNull]
    public IReadOnlyList<HandoffRow> Handoffs { get => field; init => field = value ?? []; } = [];
}
