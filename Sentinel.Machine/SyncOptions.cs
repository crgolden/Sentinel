namespace Sentinel.Machine;

using JetBrains.Annotations;

[UsedImplicitly(ImplicitUseTargetFlags.WithMembers)]
public sealed record SyncOptions(string RecordsFolder, int IntervalSeconds, int SilenceSeconds, int CheckInSeconds);
