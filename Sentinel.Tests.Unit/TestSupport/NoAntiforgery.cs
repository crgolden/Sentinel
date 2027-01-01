namespace Sentinel.Tests.Unit.TestSupport;

using Microsoft.AspNetCore.Components.Forms;

internal sealed class NoAntiforgery : AntiforgeryStateProvider
{
    public override AntiforgeryRequestToken? GetAntiforgeryToken() => null;
}
