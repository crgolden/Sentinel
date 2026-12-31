namespace Sentinel.Tests.Integration.TestSupport;

using System.Globalization;
using System.Security.Cryptography;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Http;
using Npgsql;
using Sentinel.Conversations;
using Sentinel.Dispatch;
using Sentinel.Listeners;
using Sentinel.Migrations;
using StackExchange.Redis;

public sealed class SentinelWebApplicationFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    internal static readonly string TestScheme = Generated.NewLettersOnlyToken();

    private readonly HostRoutingHandler _routing = new();
    private readonly string _accessToken;
    private readonly Uri _authority = new UriBuilder(Uri.UriSchemeHttps, Generated.NewHostname()).Uri;
    private FakeListenerHost? _toolListener;
    private FakeListenerHost? _caretakerListener;
    private FakeListenerHost? _misconfiguredListener;
    private bool _hostCreated;

    public SentinelWebApplicationFactory()
    {
        _accessToken = TokenEndpoint.AccessToken;
    }

    public ScriptedChatClient ChatClient { get; } = new();

    public FakeListenerHost ToolListener => _toolListener ?? throw new InvalidOperationException("The fixture is not initialized.");

    public FakeListenerHost CaretakerListener => _caretakerListener ?? throw new InvalidOperationException("The fixture is not initialized.");

    public FakeListenerHost MisconfiguredListener => _misconfiguredListener ?? throw new InvalidOperationException("The fixture is not initialized.");

    public Uri OfflineListenerAddress { get; } = new UriBuilder(Uri.UriSchemeHttps, Generated.NewHostname()).Uri;

    public string ToolListenerId { get; } = Generated.NewLettersOnlyToken();

    public string CaretakerListenerId { get; } = Generated.NewLettersOnlyToken();

    public string MisconfiguredListenerId { get; } = Generated.NewLettersOnlyToken();

    public string OfflineListenerId { get; } = Generated.NewLettersOnlyToken();

    public string FirstMachine { get; } = Generated.NewLettersOnlyToken();

    public string SecondMachine { get; } = Generated.NewLettersOnlyToken();

    public MachineTokens MachineTokens { get; } = new();

    public RSA SigningKey { get; } = RSA.Create(IntegrationConstants.SigningKeyBits);

    public FeedPayloads Feeds { get; } = FeedFixtures.Create();

    public TokenEndpointHandler TokenEndpoint { get; } = new(AccessTokenFor());

    public async ValueTask InitializeAsync()
    {
        var toolAddress = new UriBuilder(Uri.UriSchemeHttps, Generated.NewHostname()).Uri;
        var caretakerAddress = new UriBuilder(Uri.UriSchemeHttps, Generated.NewHostname()).Uri;
        var misconfiguredAddress = new UriBuilder(Uri.UriSchemeHttps, Generated.NewHostname()).Uri;
        var foreignInterfaceAddress = new UriBuilder(Uri.UriSchemeHttps, Generated.NewHostname()).Uri;
        _toolListener = await FakeListenerHost.StartAsync(ToolListenerId, toolAddress, _accessToken, toolAddress, Feeds);
        _caretakerListener = await FakeListenerHost.StartAsync(CaretakerListenerId, caretakerAddress, _accessToken, caretakerAddress, Feeds);
        _misconfiguredListener = await FakeListenerHost.StartAsync(MisconfiguredListenerId, misconfiguredAddress, _accessToken, foreignInterfaceAddress, Feeds);
        _routing.Route(toolAddress, ToolListener.HttpHandler);
        _routing.Route(caretakerAddress, CaretakerListener.HttpHandler);
        _routing.Route(misconfiguredAddress, MisconfiguredListener.HttpHandler);
        _routing.Route(_authority, TokenEndpoint);
        await DeleteSentinelKeysAsync();
        await MigrationRunner.ApplyAsync(Services.GetRequiredService<NpgsqlDataSource>(), TestContext.Current.CancellationToken);
    }

    public override async ValueTask DisposeAsync()
    {
        if (_hostCreated)
        {
            await DeleteSentinelKeysAsync();
        }

        await base.DisposeAsync();
        await (_toolListener?.DisposeAsync() ?? ValueTask.CompletedTask);
        await (_caretakerListener?.DisposeAsync() ?? ValueTask.CompletedTask);
        await (_misconfiguredListener?.DisposeAsync() ?? ValueTask.CompletedTask);
        _routing.Dispose();
        MachineTokens.Dispose();
        SigningKey.Dispose();
    }

    public ConversationWaiter Wait(ConversationKey conversation) =>
        new(Services.GetRequiredService<IConversationEvents>(), conversation);

    public T Hosted<T>()
        where T : IHostedService =>
        Services.GetServices<IHostedService>().OfType<T>().Single();

    protected override IHost CreateHost(IHostBuilder builder)
    {
        builder.ConfigureHostConfiguration(configuration => configuration.AddInMemoryCollection(Settings()));
        var host = base.CreateHost(builder);
        _hostCreated = true;
        return host;
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.ConfigureServices((context, services) =>
        {
            var database = context.Configuration[SettingKeys.RedisDatabase];
            if (!int.TryParse(database, NumberStyles.None, CultureInfo.InvariantCulture, out var index) || index != IntegrationConstants.TestDatabase)
            {
                throw new InvalidOperationException(
                    $"The integration tier writes to the Redis database it is given, so it refuses '{database}': it must be the test database {IntegrationConstants.TestDatabase}.");
            }

            var databaseName = new NpgsqlConnectionStringBuilder(context.Configuration[SettingKeys.SentinelDatabaseConnection]).Database;
            if (databaseName?.EndsWith(IntegrationConstants.TestDatabaseSuffix, StringComparison.Ordinal) != true)
            {
                throw new InvalidOperationException(
                    $"The integration tier writes to the PostgreSQL database it is given, so it refuses '{databaseName}': its name must end in '{IntegrationConstants.TestDatabaseSuffix}'.");
            }

            services.Configure<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme, MachineTokens.Trust);
            services.RemoveAll<IChatClient>();
            services.AddSingleton<IChatClient>(ChatClient);
            foreach (var name in new[] { ListenerHttpClientNames.Cards, ListenerHttpClientNames.Feeds, ListenerHttpClientNames.A2A, ListenerHttpClientNames.TokenClient })
            {
                services.Configure<HttpClientFactoryOptions>(name, options => options.HttpMessageHandlerBuilderActions.Add(handlerBuilder => handlerBuilder.PrimaryHandler = _routing));
            }

            services.AddAuthentication(TestScheme)
                .AddScheme<AuthenticationSchemeOptions, IntegrationAuthHandler>(TestScheme, _ => { });
            services.PostConfigure<AuthenticationOptions>(options =>
            {
                options.DefaultScheme = TestScheme;
                options.DefaultChallengeScheme = TestScheme;
                options.DefaultSignOutScheme = TestScheme;
            });
        });
    }

    private static string AccessTokenFor() => Generated.NewAccessToken();

    private static void AddListener(Dictionary<string, string?> settings, int index, string id, Uri baseAddress, ListenerKind kind)
    {
        var prefix = $"{SettingKeys.Listeners}:{index.ToString(CultureInfo.InvariantCulture)}:";
        settings[$"{prefix}{nameof(ListenerDefinition.Id)}"] = id;
        settings[$"{prefix}{nameof(ListenerDefinition.DisplayName)}"] = Generated.NewDisplayName();
        settings[$"{prefix}{nameof(ListenerDefinition.BaseAddress)}"] = baseAddress.AbsoluteUri;
        settings[$"{prefix}{nameof(ListenerDefinition.Kind)}"] = kind.ToString();
        settings[$"{prefix}{nameof(ListenerDefinition.Pinned)}"] = bool.FalseString;
    }

    private Dictionary<string, string?> Settings()
    {
        Dictionary<string, string?> settings = new(StringComparer.Ordinal)
        {
            [SettingKeys.OidcAuthority] = _authority.AbsoluteUri,
            [SettingKeys.SentinelClientSecret] = Generated.NewSecretValue(),
            [SettingKeys.AnthropicApiKey] = Generated.NewSecretValue(),
            [SettingKeys.OperatorSigningKey] = Convert.ToBase64String(SigningKey.ExportPkcs8PrivateKey()),
        };
        (string Id, Uri BaseAddress, ListenerKind Kind)[] listeners =
        [
            (ToolListenerId, ToolListener.BaseAddress, ListenerKind.Tool),
            (CaretakerListenerId, CaretakerListener.BaseAddress, ListenerKind.Caretaker),
            (MisconfiguredListenerId, MisconfiguredListener.BaseAddress, ListenerKind.Tool),
            (OfflineListenerId, OfflineListenerAddress, ListenerKind.Tool),
        ];
        foreach (var (index, machine) in new[] { FirstMachine, SecondMachine }.Index())
        {
            settings[ConfigurationPath.Combine(SettingKeys.MachineClients, index.ToString(CultureInfo.InvariantCulture))] = machine;
        }

        foreach (var (index, listener) in listeners.Index())
        {
            AddListener(settings, index, listener.Id, listener.BaseAddress, listener.Kind);
        }

        return settings;
    }

    private async Task DeleteSentinelKeysAsync()
    {
        var database = Services.GetRequiredService<IDatabase>();
        if (database.Database != IntegrationConstants.TestDatabase)
        {
            return;
        }

        await database.PingAsync();
        foreach (var server in database.Multiplexer.GetServers())
        {
            await foreach (var key in server.KeysAsync(database.Database, $"{RedisKeys.Prefix}*"))
            {
                await database.KeyDeleteAsync(key);
            }
        }
    }
}
