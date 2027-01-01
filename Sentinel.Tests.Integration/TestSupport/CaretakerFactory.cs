namespace Sentinel.Tests.Integration.TestSupport;

using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Net.Http.Headers;
using Sentinel.Listeners.Caretaker;

public sealed class CaretakerFactory(SentinelWebApplicationFactory sentinel) : WebApplicationFactory<EventWorker>
{
    internal string Source { get; } = Generated.NewLettersOnlyToken();

    internal string SourceKey { get; } = Generated.NewSecretValue();

    internal Uri PublicAddress { get; } = new UriBuilder(Uri.UriSchemeHttps, Generated.NewHostname()).Uri;

    internal ScriptedRuns Runs { get; } = new();

    internal string Upstream { get; } = Generated.NewLettersOnlyToken();

    internal string UpstreamPath { get; } = $"/{Generated.NewLettersOnlyToken()}";

    internal Uri UpstreamAddress { get; } = new UriBuilder(Uri.UriSchemeHttps, Generated.NewHostname()).Uri;

    internal TokenEndpointHandler UpstreamHandler { get; } = new(Generated.NewSecretValue());

    internal int UpstreamPort => Services.GetRequiredService<IConfiguration>().GetValue<Uri>(SettingKeys.UpstreamEndpoint)?.Port
        ?? throw new InvalidOperationException("The upstream endpoint is not configured.");

    protected override IHost CreateHost(IHostBuilder builder)
    {
        builder.ConfigureHostConfiguration(configuration => configuration.AddInMemoryCollection(new Dictionary<string, string?>(StringComparer.Ordinal)
        {
            [SettingKeys.OidcAuthority] = new UriBuilder(Uri.UriSchemeHttps, Generated.NewHostname()).Uri.AbsoluteUri,
            [SettingKeys.PublicAddress] = PublicAddress.AbsoluteUri,
            [SettingKeys.SentinelDatabaseConnection] = sentinel.Services.GetRequiredService<IConfiguration>()[Sentinel.SettingKeys.SentinelDatabaseConnection],
            [ConfigurationPath.Combine(SettingKeys.EventSources, Source)] = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(SourceKey))),
            [UpstreamKey(nameof(Listeners.Caretaker.Upstream.Address))] = UpstreamAddress.AbsoluteUri,
            [UpstreamKey(nameof(Listeners.Caretaker.Upstream.Header))] = HeaderNames.Authorization,
            [UpstreamKey(nameof(Listeners.Caretaker.Upstream.Credential))] = Generated.NewSecretValue(),
            [UpstreamKey(nameof(Listeners.Caretaker.Upstream.Allow), IntegrationConstants.FirstRule, nameof(UpstreamRule.Method))] = HttpMethods.Get,
            [UpstreamKey(nameof(Listeners.Caretaker.Upstream.Allow), IntegrationConstants.FirstRule, nameof(UpstreamRule.Path))] = UpstreamPath,
            [ConfigurationPath.Combine(nameof(CaretakerOptions), nameof(CaretakerOptions.Poll))] = IntegrationConstants.CaretakerPoll,
            [ConfigurationPath.Combine(nameof(CaretakerOptions), nameof(CaretakerOptions.RetryDelay))] = IntegrationConstants.CaretakerPoll,
        }));
        return base.CreateHost(builder);
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder) => builder.ConfigureServices(services =>
    {
        services.Configure<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme, sentinel.MachineTokens.Trust);
        services.RemoveAll<IAgentRuns>();
        services.AddSingleton<IAgentRuns>(Runs);
        services.AddHttpClient(CredentialProxy.ClientName).ConfigurePrimaryHttpMessageHandler(() => UpstreamHandler);
    });

    private string UpstreamKey(params string[] names) =>
        ConfigurationPath.Combine(names.Prepend(Upstream).Prepend(SettingKeys.Upstreams));
}
