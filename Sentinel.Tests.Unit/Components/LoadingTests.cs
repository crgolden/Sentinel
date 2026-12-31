namespace Sentinel.Tests.Unit.Components;

using Bunit;
using Moq;
using Sentinel.Approvals;
using Sentinel.Components.Pages;
using Sentinel.Components.Shared;
using Sentinel.Conversations;
using Sentinel.Feeds;
using Sentinel.Listeners;
using Sentinel.Sessions;
using Sentinel.Tests.Unit.TestSupport;

[Trait("Category", "Unit")]
public sealed class LoadingTests : IDisposable
{
    private readonly ComponentHarness _harness = new();

    [Fact]
    public void AuditLogPage_StillLoading_DoesNotSayItIsEmpty()
    {
        // Arrange
        _harness.Audit.Setup(audit => audit.ReadLatestAsync(It.IsAny<int>())).Returns(Unfinished<IReadOnlyList<AuditEntry>>());

        // Act
        var cut = _harness.Context.Render<AuditLogPage>();

        // Assert
        Assert.Empty(cut.FindAll("#audit-log-empty"));
    }

    [Fact]
    public void ApprovalsPage_StillLoading_DoesNotSayItIsEmpty()
    {
        // Arrange
        _harness.Approvals.Setup(approvals => approvals.GetPendingAsync(_harness.OperatorId)).Returns(Unfinished<IReadOnlyList<PendingApproval>>());

        // Act
        var cut = _harness.Context.Render<ApprovalsPage>();

        // Assert
        Assert.Empty(cut.FindAll("#approvals-empty"));
    }

    [Fact]
    public void Dashboard_StillLoading_ShowsNoApprovalCount()
    {
        // Arrange
        _harness.Listeners();
        _harness.Approvals.Setup(approvals => approvals.GetPendingAsync(_harness.OperatorId)).Returns(Unfinished<IReadOnlyList<PendingApproval>>());

        // Act
        var cut = _harness.Context.Render<Dashboard>();

        // Assert
        Assert.Empty(cut.FindAll("#dashboard-approval-count"));
    }

    [Fact]
    public void SessionsPage_StillLoading_DoesNotSayItIsEmpty()
    {
        // Arrange
        _harness.Sessions.Setup(store => store.ListAsync(It.IsAny<CancellationToken>())).Returns(Unfinished<IReadOnlyList<SessionSummary>>());

        // Act
        var cut = _harness.Context.Render<SessionsPage>();

        // Assert
        Assert.Empty(cut.FindAll("#sessions-empty"));
    }

    [Fact]
    public void SessionPage_StillLoading_SaysSoInsteadOfUnknown()
    {
        // Arrange
        var sessionId = Generated.NewLettersOnlyToken();
        _harness.Sessions.Setup(store => store.FindAsync(sessionId, It.IsAny<CancellationToken>())).Returns(Unfinished<SessionDetail?>());

        // Act
        var cut = _harness.Context.Render<SessionPage>(parameters => parameters.Add(page => page.SessionId, sessionId));

        // Assert
        Assert.NotNull(cut.Find("#session-loading"));
        Assert.Empty(cut.FindAll("#session-missing"));
    }

    [Fact]
    public void BoardPage_StillLoading_DoesNotSayItIsMissing()
    {
        // Arrange
        var caretaker = ListenerFixtures.Online(ListenerFixtures.Definition(ListenerKind.Caretaker));
        _harness.Listeners(caretaker);
        _harness.Feeds.Setup(feeds => feeds.GetBoardAsync(caretaker.Id)).Returns(Unfinished<BoardSnapshot?>());

        // Act
        var cut = _harness.Context.Render<BoardPage>();

        // Assert
        Assert.Empty(cut.FindAll("#board-none"));
    }

    [Fact]
    public void AuditsPage_StillLoading_DoesNotSayItIsEmpty()
    {
        // Arrange
        var caretaker = ListenerFixtures.Online(ListenerFixtures.Definition(ListenerKind.Caretaker));
        _harness.Listeners(caretaker);
        _harness.Feeds.Setup(feeds => feeds.GetBoardAsync(caretaker.Id)).Returns(Unfinished<BoardSnapshot?>());

        // Act
        var cut = _harness.Context.Render<AuditsPage>();

        // Assert
        Assert.Empty(cut.FindAll("#audits-none"));
        Assert.Empty(cut.FindAll("#audit-reports"));
    }

    [Fact]
    public void ArtifactsPage_StillLoading_DoesNotSayItIsEmpty()
    {
        // Arrange
        var listener = ListenerFixtures.Online(ListenerFixtures.Definition());
        _harness.Listeners(listener);
        _harness.Feeds.Setup(feeds => feeds.GetArtifactsAsync(listener.Id)).Returns(Unfinished<ArtifactFeed?>());

        // Act
        var cut = _harness.Context.Render<ArtifactsPage>();

        // Assert
        Assert.Empty(cut.FindAll("#artifacts-none"));
    }

    [Fact]
    public void ListenerPage_FeedsStillLoading_ShowsTheChatWithoutSayingTheFeedsAreMissing()
    {
        // Arrange
        var listener = ListenerFixtures.Online(ListenerFixtures.Definition());
        _harness.Listeners(listener);
        _harness.EmptyConversation(new ConversationKey(_harness.OperatorId, listener.Id));
        _harness.Feeds.Setup(feeds => feeds.GetStatusAsync(listener.Id)).Returns(Unfinished<ListenerStatusFeed?>());

        // Act
        var cut = _harness.Context.Render<ListenerPage>(parameters => parameters.Add(page => page.ListenerId, listener.Id));

        // Assert
        Assert.NotNull(cut.Find("#chat-panel"));
        Assert.Empty(cut.FindAll("#listener-status-none"));
        Assert.Empty(cut.FindAll("#listener-artifacts"));
    }

    [Fact]
    public void ChatPanel_StillLoading_DoesNotSayItIsEmpty()
    {
        // Arrange
        var conversation = new ConversationKey(Generated.NewUserId(), Generated.NewLettersOnlyToken());
        _harness.Reader.Setup(reader => reader.GetTranscriptAsync(conversation)).Returns(Unfinished<IReadOnlyList<TranscriptEntry>>());

        // Act
        var cut = _harness.Context.Render<ChatPanel>(parameters => parameters
            .Add(panel => panel.Conversation, conversation)
            .Add(panel => panel.Title, Generated.NewDisplayName()));

        // Assert
        Assert.Empty(cut.FindAll("#chat-empty"));
    }

    public void Dispose() => _harness.Dispose();

    private static Task<T> Unfinished<T>() => new TaskCompletionSource<T>().Task;
}
