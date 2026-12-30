namespace Sentinel.Machine;

using System.Text.Json;
using JetBrains.Annotations;

[UsedImplicitly(ImplicitUseTargetFlags.WithMembers)]
public sealed record StoredSession(JsonElement Record, IReadOnlyList<OperatorRow> Answered, IReadOnlyList<OperatorRow> Asked);
