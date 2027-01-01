namespace Sentinel.Tests.Unit.TestSupport;

using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.AspNetCore.Components.Server.ProtectedBrowserStorage;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using Moq;
using Sentinel.Approvals;
using Sentinel.Components.Shared;
using Sentinel.Conversations;
using Sentinel.Dispatch;
using Sentinel.Feeds;
using Sentinel.Investigations;
using Sentinel.Listeners;
using Sentinel.RunQueues;
using Sentinel.RunResults;
using Sentinel.Sessions;

internal sealed class ComponentHarness : IDisposable
{
    internal ComponentHarness()
    {
        Context = new BunitContext();
        Context.Services.AddSingleton(ListenerDirectory.Object);
        Context.Services.AddSingleton(Feeds.Object);
        Context.Services.AddSingleton(Approvals.Object);
        Context.Services.AddSingleton(Reader.Object);
        Context.Services.AddSingleton(Queue.Object);
        Context.Services.AddSingleton(Audit.Object);
        Context.Services.AddSingleton(Sessions.Object);
        Context.Services.AddSingleton(Changes);
        Context.Services.AddSingleton<TimeProvider>(Time);
        Context.Services.AddSingleton(Board.Object);
        Context.Services.AddSingleton(RunQueues.Object);
        Context.Services.AddSingleton(RunResults.Object);
        Context.Services.AddSingleton(Investigations.Object);
        Context.Services.AddSingleton<IConversationEvents>(Hub);
        Context.Services.AddSingleton<IDataProtectionProvider, EphemeralDataProtectionProvider>();
        Context.Services.AddScoped<ProtectedLocalStorage>();
        Context.Services.AddScoped<UnsentText>();
        Context.Services.AddSingleton(Carried);
        Context.Services.AddSingleton<AntiforgeryStateProvider, NoAntiforgery>();
        BrowserHolds(null);
        TabHolds(null);
        Context.JSInterop.SetupVoid(BrowserFunctions.ForgetTyped, _ => true).SetVoidResult();
        BrowserReads(ReaderClocks.Settings(ReaderClocks.Clock()));
        Context.JSInterop.SetupVoid(BrowserStorageConstants.SetItem, _ => true).SetVoidResult();
        Context.JSInterop.SetupVoid(BrowserStorageConstants.RemoveItem, _ => true).SetVoidResult();
        Sessions.Setup(store => store.MachinesAsync(It.IsAny<CancellationToken>())).ReturnsAsync([]);
        Sessions.Setup(store => store.CommandsAsync(It.IsAny<CancellationToken>())).ReturnsAsync([]);
        var authorization = Context.AddAuthorization();
        authorization.SetAuthorized(Generated.NewDisplayName());
        authorization.SetClaims(
            new Claim(JwtRegisteredClaimNames.Sub, OperatorId.ToString()),
            new Claim(AuthorizationPolicies.RoleClaimType, AuthorizationPolicies.OperatorRole));
        Context.Renderer.SetRendererInfo(new RendererInfo(Generated.NewLettersOnlyToken(), true));
    }

    internal BunitContext Context { get; }

    internal Guid OperatorId { get; } = Generated.NewUserId();

    internal Mock<IListenerDirectory> ListenerDirectory { get; } = new(MockBehavior.Strict);

    internal Mock<IFeedReader> Feeds { get; } = new(MockBehavior.Strict);

    internal Mock<IApprovalService> Approvals { get; } = new(MockBehavior.Strict);

    internal Mock<IConversationReader> Reader { get; } = new(MockBehavior.Strict);

    internal Mock<IDispatchQueue> Queue { get; } = new(MockBehavior.Strict);

    internal Mock<IAuditReader> Audit { get; } = new(MockBehavior.Strict);

    internal Mock<IOperatorSessionStore> Sessions { get; } = new(MockBehavior.Strict);

    internal Mock<IBoardReader> Board { get; } = new(MockBehavior.Strict);

    internal Mock<IOperatorRunQueueStore> RunQueues { get; } = new(MockBehavior.Strict);

    internal Mock<IOperatorRunResultStore> RunResults { get; } = new(MockBehavior.Strict);

    internal Mock<IOperatorInvestigationStore> Investigations { get; } = new(MockBehavior.Strict);

    internal ConversationEventHub Hub { get; } = new();

    internal StoreChanges Changes { get; } = new();

    internal CarriedSessions Carried { get; } = new(new MemoryCache(new MemoryCacheOptions()));

    internal FakeTimeProvider Time { get; } = new(Generated.NewUtcTimestamp());

    public void Dispose() => Context.Dispose();

    internal void BrowserHolds(string? stored) =>
        Context.JSInterop.Setup<string?>(BrowserStorageConstants.GetItem, _ => true).SetResult(stored);

    internal void TabHolds(string? typed) =>
        Context.JSInterop.Setup<string?>(BrowserFunctions.FindTyped, _ => true).SetResult(typed);

    internal void BrowserReads(ReaderSettings settings) =>
        Context.JSInterop.SetupModule(BrowserFunctions.DateTimeFormat, []).Setup<ReaderSettings>(BrowserFunctions.ResolvedOptions).SetResult(settings);

    internal void BrowserRefusesItsClock(Exception refusal) =>
        Context.JSInterop.SetupModule(BrowserFunctions.DateTimeFormat, []).Setup<ReaderSettings>(BrowserFunctions.ResolvedOptions).SetException(refusal);

    internal string? LastStored() =>
        Context.JSInterop.Invocations[BrowserStorageConstants.SetItem][^1].Arguments[1]?.ToString();

    internal void EmptyConversation(ConversationKey conversation)
    {
        Reader.Setup(reader => reader.GetTranscriptAsync(conversation)).ReturnsAsync([]);
        Reader.Setup(reader => reader.GetRunAsync(conversation)).ReturnsAsync((RunRecord?)null);
    }

    internal void NoFeeds(string listenerId)
    {
        Feeds.Setup(feeds => feeds.GetStatusAsync(listenerId)).ReturnsAsync((ListenerStatusFeed?)null);
        Feeds.Setup(feeds => feeds.GetArtifactsAsync(listenerId)).ReturnsAsync((ArtifactFeed?)null);
    }

    internal void Listeners(params ListenerSnapshot[] snapshots)
    {
        ListenerDirectory.SetupAdd(directory => directory.Changed += It.IsAny<Action>());
        ListenerDirectory.SetupRemove(directory => directory.Changed -= It.IsAny<Action>());
        ListenerDirectory.Setup(directory => directory.Listeners).Returns(snapshots);
        foreach (var snapshot in snapshots)
        {
            ListenerDirectory.Setup(directory => directory.Find(snapshot.Id)).Returns(snapshot);
        }
    }
}
