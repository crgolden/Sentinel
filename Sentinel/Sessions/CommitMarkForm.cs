namespace Sentinel.Sessions;

using JetBrains.Annotations;

[UsedImplicitly(ImplicitUseTargetFlags.WithMembers)]
internal sealed record CommitMarkForm(string CommitMessageId, string Shown);
