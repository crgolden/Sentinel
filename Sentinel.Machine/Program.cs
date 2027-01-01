using System.Security.Cryptography;
using System.Text;
using Duende.AccessTokenManagement;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using Sentinel.Machine;

const string defaultsFile = "machine.json";
const string settingsFile = "settings.json";
const string secretFile = "client-secret";
const string setSecretCommand = "set-secret";
const string tokenPath = "/connect/token";

if (!OperatingSystem.IsWindows())
{
    throw new PlatformNotSupportedException("The client secret is protected by Windows for the account that stored it.");
}

var secretPath = Path.Combine(AppContext.BaseDirectory, secretFile);
if (args is [setSecretCommand])
{
    var entered = await Console.In.ReadLineAsync();
    if (string.IsNullOrWhiteSpace(entered))
    {
        throw new InvalidOperationException("Pass the client secret on standard input.");
    }

    await File.WriteAllBytesAsync(secretPath, ProtectedData.Protect(Encoding.UTF8.GetBytes(entered.Trim()), null, DataProtectionScope.CurrentUser));
    return;
}

var builder = Host.CreateApplicationBuilder(new HostApplicationBuilderSettings { Args = args, ContentRootPath = AppContext.BaseDirectory });
builder.Configuration.AddJsonFile(defaultsFile, false, false).AddJsonFile(settingsFile, false, false);
var machineOptions = Section<MachineOptions>(builder.Configuration);
var runResultOptions = Section<RunResultOptions>(builder.Configuration);
var sessionStateOptions = Section<SessionStateOptions>(builder.Configuration);
var investigationOptions = Section<InvestigationOptions>(builder.Configuration);
var clientSecret = Encoding.UTF8.GetString(ProtectedData.Unprotect(await File.ReadAllBytesAsync(secretPath), null, DataProtectionScope.CurrentUser));
builder.Services
    .AddSingleton(TimeProvider.System)
    .AddSingleton(Options.Create(Section<SyncOptions>(builder.Configuration)))
    .AddSingleton(Options.Create(Section<GitOptions>(builder.Configuration)))
    .AddSingleton(Options.Create(Section<RunQueueOptions>(builder.Configuration)))
    .AddSingleton<ISessionFiles, SessionFiles>()
    .AddSingleton<ISessionApi, SessionApi>()
    .AddSingleton<IRunQueueFiles, RunQueueFiles>()
    .AddSingleton<IRunQueueApi, RunQueueApi>()
    .AddSingleton<RunQueueCarrier>()
    .AddSingleton(Options.Create(Section<SessionCommandOptions>(builder.Configuration)))
    .AddSingleton<ICommandApi, CommandApi>()
    .AddSingleton<ICommandProgram, CommandProgram>()
    .AddSingleton<CommandCarrier>()
    .AddHostedService(serviceProvider => serviceProvider.GetRequiredService<CommandCarrier>())
    .AddSingleton(serviceProvider => Reporter(serviceProvider, runResultOptions, OutputApi.RunResults))
    .AddSingleton(serviceProvider => Reporter(serviceProvider, sessionStateOptions, OutputApi.SessionStates))
    .AddSingleton(serviceProvider => Reporter(serviceProvider, investigationOptions, OutputApi.Investigations))
    .AddHostedService<OutputService>()
    .AddSingleton<ICommitHistory, GitCommitHistory>()
    .AddSingleton<SessionSync>()
    .AddSingleton<StatusReporter>()
    .AddSingleton<ActivityListener>()
    .AddHostedService(serviceProvider => serviceProvider.GetRequiredService<ActivityListener>())
    .AddSingleton<RecordWatcher>()
    .AddHostedService(serviceProvider => serviceProvider.GetRequiredService<RecordWatcher>())
    .AddSingleton<IEnumerable<IProblemSource>>(serviceProvider => [.. serviceProvider.GetServices<OutputReporter>(), serviceProvider.GetRequiredService<RecordWatcher>()])
    .AddHostedService<SessionSyncService>()
    .AddHostedService<RunQueuePipe>()
    .AddClientCredentialsTokenManagement()
    .AddClient(SessionApi.ClientName, client =>
    {
        client.TokenEndpoint = new Uri(machineOptions.OidcAuthority, tokenPath);
        client.ClientId = ClientId.Parse(machineOptions.ClientId);
        client.ClientSecret = ClientSecret.Parse(clientSecret);
        client.Scope = Scope.Parse(machineOptions.Scope);
    }).Services
    .AddHttpClient(SessionApi.ClientName, client => client.BaseAddress = machineOptions.SentinelAddress)
    .AddClientCredentialsTokenHandler(ClientCredentialsClientName.Parse(SessionApi.ClientName));

await builder.Build().RunAsync();

static OutputReporter Reporter(IServiceProvider serviceProvider, OutputOptions options, Uri route) => new(
    new OutputCommand(options),
    new OutputApi(serviceProvider.GetRequiredService<IHttpClientFactory>(), route),
    serviceProvider.GetRequiredService<TimeProvider>(),
    options);

static T Section<T>(IConfiguration configuration)
    where T : class =>
    configuration.GetRequiredSection(typeof(T).Name).Get<T>() ?? throw new InvalidOperationException($"Invalid '{typeof(T).Name}' configuration.");
