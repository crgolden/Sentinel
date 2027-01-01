namespace Sentinel.Tests.Unit.Components;

using System.Text.Json;
using Bunit;
using Microsoft.JSInterop;
using Moq;
using Sentinel.Components.Pages;
using Sentinel.Components.Shared;
using Sentinel.Sessions;
using Sentinel.Tests.Unit.TestSupport;

[Trait("Category", "Unit")]
public sealed class SessionMarksTests : IDisposable
{
    private readonly ComponentHarness _harness = new();
    private readonly CommitMessage _commit = SessionFixtures.Commit();

    [Fact]
    public void Commit_MarkedByTheOperator_IsSentAsTheMessageShown()
    {
        // Arrange
        var session = Known(SessionFixtures.Detail() with { CommitMessages = [_commit] });
        _harness.Sessions.Setup(store => store.MarkCommittedAsync(_harness.OperatorId, session.Summary.Id, _commit.Id, _commit.Message, It.IsAny<CancellationToken>())).ReturnsAsync(true);
        var cut = Render(session);

        // Act
        cut.Find($"#{DisplayMapper.ElementId(ElementIds.CommitMark, _commit.Id)}").Click();

        // Assert
        Assert.Equal(DisplayMapper.CommitMarkedMessage, cut.Find("#session-message").TextContent);
    }

    [Fact]
    public void Commit_ChangedSinceItWasShown_SaysNothingWasSent()
    {
        // Arrange
        var session = Known(SessionFixtures.Detail() with { CommitMessages = [_commit] });
        _harness.Sessions.Setup(store => store.MarkCommittedAsync(_harness.OperatorId, session.Summary.Id, _commit.Id, _commit.Message, It.IsAny<CancellationToken>())).ReturnsAsync(false);
        var cut = Render(session);

        // Act
        cut.Find($"#{DisplayMapper.ElementId(ElementIds.CommitMark, _commit.Id)}").Click();

        // Assert
        Assert.Equal(DisplayMapper.CommitChangedMessage, cut.Find("#session-message").TextContent);
    }

    [Fact]
    public void Commit_Committed_IsFoldedAwayWithNothingToMark()
    {
        // Arrange
        var session = Known(SessionFixtures.Detail() with { CommitMessages = [_commit with { LandedAt = Generated.NewUtcTimestamp() }] });

        // Act
        var cut = Render(session);

        // Assert
        Assert.NotNull(cut.Find("#commits-empty"));
        Assert.Contains(_commit.Message, cut.Find("#commits-committed").TextContent, StringComparison.Ordinal);
        Assert.Empty(cut.FindAll($"#{DisplayMapper.ElementId(ElementIds.CommitMark, _commit.Id)}"));
        Assert.Empty(cut.FindAll($"#{DisplayMapper.ElementId(ElementIds.CommitMarkUndo, _commit.Id)}"));
    }

    [Fact]
    public void Commit_MarkTakenBack_IsSentAsTheMessageShown()
    {
        // Arrange
        var session = Known(SessionFixtures.Detail() with { CommitMessages = [_commit with { MarkedAt = Generated.NewUtcTimestamp() }] });
        _harness.Sessions.Setup(store => store.TakeBackMarkAsync(session.Summary.Id, _commit.Id, _commit.Message, It.IsAny<CancellationToken>())).ReturnsAsync(true);
        var cut = Render(session);

        // Act
        cut.Find($"#{DisplayMapper.ElementId(ElementIds.CommitMarkUndo, _commit.Id)}").Click();

        // Assert
        Assert.Equal(DisplayMapper.CommitMarkTakenBackMessage, cut.Find("#session-message").TextContent);
    }

    [Fact]
    public void Commit_NotReady_SaysWhy()
    {
        // Arrange
        var reason = Generated.NewMessageText();
        var detail = JsonSerializer.SerializeToElement(new Dictionary<string, string>(StringComparer.Ordinal) { [CommitFacts.NotReadyReasonName] = reason });
        var session = Known(SessionFixtures.Detail() with { CommitMessages = [_commit with { Ready = false, Detail = detail }] });

        // Act
        var cut = Render(session);

        // Assert
        Assert.Contains(reason, cut.Find($"#{DisplayMapper.ElementId(ElementIds.CommitReadiness, _commit.Id)}").TextContent, StringComparison.Ordinal);
    }

    [Fact]
    public void Commit_Copied_PutsTheMessageOnTheClipboard()
    {
        // Arrange
        var session = Known(SessionFixtures.Detail() with { CommitMessages = [_commit] });
        _harness.Context.JSInterop.SetupVoid(BrowserFunctions.CopyText, _commit.Message).SetVoidResult();
        var cut = Render(session);

        // Act
        cut.Find($"#{DisplayMapper.ElementId(ElementIds.CommitCopy, _commit.Id)}").Click();

        // Assert
        Assert.Equal(DisplayMapper.CopiedMessage, cut.Find($"#{DisplayMapper.ElementId(ElementIds.CommitCopied, _commit.Id)}").TextContent);
    }

    [Fact]
    public void Commit_CopyRefusedByTheBrowser_SaysSo()
    {
        // Arrange
        var session = Known(SessionFixtures.Detail() with { CommitMessages = [_commit] });
        _harness.Context.JSInterop.SetupVoid(BrowserFunctions.CopyText, _commit.Message).SetException(new JSException(Generated.NewMessageText()));
        var cut = Render(session);

        // Act
        cut.Find($"#{DisplayMapper.ElementId(ElementIds.CommitCopy, _commit.Id)}").Click();

        // Assert
        Assert.Equal(DisplayMapper.CopyFailedMessage, cut.Find($"#{DisplayMapper.ElementId(ElementIds.CommitCopied, _commit.Id)}").TextContent);
    }

    [Fact]
    public void Reply_MarkedRead_IsSaved()
    {
        // Arrange
        var ask = SessionFixtures.Ask() with { Reply = Generated.NewMessageText(), RepliedAt = Generated.NewUtcTimestamp() };
        var session = Known(SessionFixtures.Detail() with { Asks = [ask] });
        _harness.Sessions.Setup(store => store.MarkReadAsync(session.Summary.Id, ask.Id, It.IsAny<CancellationToken>())).Returns(Task.CompletedTask);
        var cut = Render(session);

        // Act
        cut.Find($"#{DisplayMapper.ElementId(ElementIds.SessionAskRead, ask.Id)}").Click();

        // Assert
        _harness.Sessions.Verify(store => store.MarkReadAsync(session.Summary.Id, ask.Id, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public void Reply_AlreadyRead_IsFoldedAwayWithNothingToMark()
    {
        // Arrange
        var ask = SessionFixtures.Ask() with { Reply = Generated.NewMessageText(), RepliedAt = Generated.NewUtcTimestamp(), ReadAt = Generated.NewUtcTimestamp() };
        var session = Known(SessionFixtures.Detail() with { Asks = [ask] });

        // Act
        var cut = Render(session);

        // Assert
        Assert.Contains(ask.Reply, cut.Find("#asks-read").TextContent, StringComparison.Ordinal);
        Assert.Empty(cut.FindAll($"#{DisplayMapper.ElementId(ElementIds.SessionAskRead, ask.Id)}"));
    }

    public void Dispose() => _harness.Dispose();

    private SessionDetail Known(SessionDetail session)
    {
        _harness.Sessions.Setup(store => store.FindAsync(session.Summary.Id, It.IsAny<CancellationToken>())).ReturnsAsync(session);
        return session;
    }

    private IRenderedComponent<SessionPage> Render(SessionDetail session) =>
        _harness.Context.Render<SessionPage>(parameters => parameters.Add(page => page.SessionId, session.Summary.Id));
}
