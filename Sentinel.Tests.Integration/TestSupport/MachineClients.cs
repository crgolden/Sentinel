namespace Sentinel.Tests.Integration.TestSupport;

internal sealed class MachineClients(SentinelWebApplicationFactory factory, string machineId) : IHttpClientFactory
{
    public HttpClient CreateClient(string name)
    {
        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = factory.MachineTokens.Bearer(machineId, AuthorizationPolicies.SessionsScope);
        return client;
    }
}
