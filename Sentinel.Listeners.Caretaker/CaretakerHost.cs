namespace Sentinel.Listeners.Caretaker;

using System.Net.Mime;
using A2A;
using A2A.AspNetCore;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.Extensions.Configuration.Json;
using Microsoft.Extensions.Options;
using Npgsql;
using OpenTelemetry.Metrics;
using OpenTelemetry.Resources;
using OpenTelemetry.Trace;
using Shared.Extensions;

public static class CaretakerHost
{
    internal const string HealthRoute = "/health";

    internal const string A2ARoute = "/a2a";

    private const string DefaultsFile = "caretaker.json";

    private const string SettingsFile = "settings.json";

    private const string ProtocolVersion = "1.0";

    public static async Task Main(string[] args)
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { Args = args, ContentRootPath = AppContext.BaseDirectory });
        builder.Configuration.Sources.Insert(0, JsonFile(DefaultsFile, false));
        builder.Configuration.Sources.Insert(1, JsonFile(SettingsFile, true));
        var oidcAuthority = builder.Configuration.GetRequired<Uri>(SettingKeys.OidcAuthority);
        var publicAddress = builder.Configuration.GetRequired<Uri>(SettingKeys.PublicAddress);
        var databaseConnection = builder.Configuration.GetRequired<string>(SettingKeys.SentinelDatabaseConnection);
        var caretakerOptions = Section<CaretakerOptions>(builder.Configuration);
        var card = Card(Section<CardOptions>(builder.Configuration), new Uri(publicAddress, A2ARoute));
        IReadOnlyList<Schedule> schedules = builder.Configuration.GetSection(SettingKeys.Schedules).Get<List<Schedule>>() ?? [];
        var keyHashes = builder.Configuration.GetSection(SettingKeys.EventSources).Get<Dictionary<string, string>>() ?? [];
        var upstreams = new Upstreams(
            builder.Configuration.GetRequired<Uri>(SettingKeys.UpstreamEndpoint),
            builder.Configuration.GetSection(SettingKeys.Upstreams).Get<Dictionary<string, Upstream>>() ?? []);
        builder.WebHost.ConfigureKestrel(options => options.Limits.MaxRequestBodySize = caretakerOptions.MaxRequestBytes);
        if (builder.Environment.IsProduction())
        {
            var alloyEndpoint = builder.Configuration.GetRequired<Uri>(SettingKeys.AlloyEndpoint);
            builder.Services
                .AddOpenTelemetry()
                .ConfigureResource(resourceBuilder => resourceBuilder.AddService(CaretakerTelemetry.SourceName))
                .WithMetrics(meterProviderBuilder => meterProviderBuilder
                    .AddMeter(CaretakerTelemetry.SourceName)
                    .AddOtlpExporter(options => options.Endpoint = alloyEndpoint))
                .WithTracing(tracerProviderBuilder => tracerProviderBuilder
                    .AddSource(CaretakerTelemetry.SourceName)
                    .AddAspNetCoreInstrumentation()
                    .AddOtlpExporter(options => options.Endpoint = alloyEndpoint));
        }

        builder.Services
            .AddWindowsService()
            .AddSingleton(TimeProvider.System)
            .AddSingleton(Options.Create(caretakerOptions))
            .AddSingleton(Options.Create(Section<TextOptions>(builder.Configuration)))
            .AddSingleton(Options.Create(Section<RunOptions>(builder.Configuration)))
            .AddSingleton(schedules)
            .AddSingleton(new EventSources(keyHashes))
            .AddSingleton(_ => NpgsqlDataSource.Create(databaseConnection))
            .AddSingleton<IEventStore, PostgresEventStore>()
            .AddSingleton<IAgentRuns, ProgramRuns>()
            .AddSingleton<RunningEvents>()
            .AddSingleton<WorkerPulse>()
            .AddSingleton<CaretakerTelemetry>()
            .AddSingleton(upstreams)
            .AddSingleton<CredentialProxy>()
            .AddHostedService<EventWorker>()
            .AddHostedService<CompanionService>()
            .ConfigureHttpJsonOptions(options => CaretakerJson.Configure(options.SerializerOptions))
            .AddHealthChecks()
            .AddCheck<WorkerHealthCheck>(WorkerHealthCheck.Name);
        builder.Services
            .AddHttpClient(CredentialProxy.ClientName)
            .RemoveAllLoggers()
            .ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler { AllowAutoRedirect = false, UseCookies = false });
        builder.Services
            .AddA2AAgent<OperatorMessages>(card, options =>
            {
                options.SupportsStreaming = true;
                options.SupportedInputModes = [MediaTypeNames.Text.Plain];
            });
        builder.Services
            .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
            .AddJwtBearer(options =>
            {
                options.Authority = oidcAuthority.ToString();
                options.TokenValidationParameters.ValidateAudience = false;
                options.MapInboundClaims = false;
            })
            .AddScheme<AuthenticationSchemeOptions, SourceKeyHandler>(SourceKeyHandler.SchemeName, _ => { });
        builder.Services
            .AddAuthorizationBuilder()
            .AddPolicy(CaretakerPolicies.Listeners, policy => policy
                .AddAuthenticationSchemes(JwtBearerDefaults.AuthenticationScheme)
                .RequireClaim(CaretakerPolicies.ScopeClaimType, CaretakerPolicies.ListenersScope))
            .AddPolicy(CaretakerPolicies.Sources, policy => policy
                .AddAuthenticationSchemes(SourceKeyHandler.SchemeName)
                .RequireAuthenticatedUser());

        var app = builder.Build();
        app.MapWhen(upstreams.Serves, branch => branch.Run(app.Services.GetRequiredService<CredentialProxy>().HandleAsync));
        app.UseAuthentication();
        app.UseAuthorization();
        app.MapHealthChecks(HealthRoute).AllowAnonymous();
        app.MapWellKnownAgentCard(card).AllowAnonymous();
        app.MapA2A(A2ARoute).RequireAuthorization(CaretakerPolicies.Listeners);
        app.MapHttpA2A(app.Services.GetRequiredService<IA2ARequestHandler>(), A2ARoute).RequireAuthorization(CaretakerPolicies.Listeners);
        app.MapEventEndpoints();
        app.MapFeedEndpoints();
        await app.RunAsync();
    }

    private static JsonConfigurationSource JsonFile(string name, bool optional)
    {
        var source = new JsonConfigurationSource { Path = Path.Combine(AppContext.BaseDirectory, name), Optional = optional };
        source.ResolveFileProvider();
        return source;
    }

    private static AgentCard Card(CardOptions options, Uri address) => new()
    {
        Name = options.Name,
        Description = options.Description,
        Version = options.Version,
        Capabilities = new AgentCapabilities { Streaming = true, Extensions = [new AgentExtension { Uri = FeedEndpoints.ExtensionUri }] },
        DefaultInputModes = [MediaTypeNames.Text.Plain],
        DefaultOutputModes = [MediaTypeNames.Text.Plain],
        Skills = [new AgentSkill { Id = options.SkillId, Name = options.Name, Description = options.SkillDescription, Tags = [options.SkillId] }],
        SupportedInterfaces =
        [
            new AgentInterface { Url = address.AbsoluteUri, ProtocolBinding = ProtocolBindingNames.HttpJson, ProtocolVersion = ProtocolVersion },
            new AgentInterface { Url = address.AbsoluteUri, ProtocolBinding = ProtocolBindingNames.JsonRpc, ProtocolVersion = ProtocolVersion },
        ],
    };

    private static T Section<T>(IConfiguration configuration)
        where T : class =>
        configuration.GetRequiredSection(typeof(T).Name).Get<T>() ?? throw new InvalidOperationException($"Invalid '{typeof(T).Name}' configuration.");
}
