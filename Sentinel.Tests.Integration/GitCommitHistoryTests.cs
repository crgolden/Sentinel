namespace Sentinel.Tests.Integration;

using Microsoft.Extensions.Options;
using Sentinel.Machine;
using Sentinel.Tests.Integration.TestSupport;

[Trait("Category", "Integration")]
public sealed class GitCommitHistoryTests : IDisposable
{
    private readonly GitCheckout _checkout = new();
    private readonly GitCommitHistory _history = new(Options.Create(new GitOptions(GitCheckout.Git)));
    private readonly string _message = $"{Generated.NewMessageText()}{GitConstants.BlankLine}{Generated.NewMessageText()}";

    [Fact]
    public async Task OnOrigin_PushedCommit_IsFoundWhateverItsLineEndings()
    {
        await _checkout.CreateAsync();
        await _checkout.CommitAsync(_message);
        await _checkout.PushAsync();

        var found = await FindAsync(_message.ReplaceLineEndings(GitConstants.WindowsNewline));

        Assert.True(found);
    }

    [Fact]
    public async Task OnOrigin_CommitNotPushed_IsNotFound()
    {
        await _checkout.CreateAsync();
        await _checkout.CommitAsync(Generated.NewMessageText());
        await _checkout.PushAsync();
        await _checkout.CommitAsync(_message);

        var found = await FindAsync(_message);

        Assert.False(found);
    }

    [Fact]
    public async Task OnOrigin_CheckoutGone_IsNotFound()
    {
        var found = await _history.OnOriginAsync(Path.Combine(_checkout.Location, Generated.NewLettersOnlyToken()), _message, DateTimeOffset.UnixEpoch, TestContext.Current.CancellationToken);

        Assert.False(found);
    }

    [Fact]
    public async Task OnOrigin_FolderThatIsNoRepository_Throws()
    {
        var find = () => FindAsync(_message);

        await Assert.ThrowsAsync<InvalidOperationException>(find);
    }

    public void Dispose() => _checkout.Dispose();

    private Task<bool> FindAsync(string message) =>
        _history.OnOriginAsync(_checkout.Location, message, DateTimeOffset.UnixEpoch, TestContext.Current.CancellationToken);
}
