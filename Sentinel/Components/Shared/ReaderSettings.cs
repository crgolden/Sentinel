namespace Sentinel.Components.Shared;

using JetBrains.Annotations;

[UsedImplicitly(ImplicitUseTargetFlags.WithMembers)]
public sealed record ReaderSettings(string Locale, string TimeZone);
