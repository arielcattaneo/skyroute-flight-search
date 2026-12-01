using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using SkyRoute.Api.Contracts;
using SkyRoute.Api.Controllers;

namespace SkyRoute.Tests.Api;

public sealed class StatusEndpointTests(WebApplicationFactory<Program> factory)
    : IClassFixture<WebApplicationFactory<Program>>
{
    [Fact]
    public async Task Get_status_returns_the_service_name_and_the_current_server_time()
    {
        using var client = factory.CreateClient();
        var before = DateTimeOffset.UtcNow;

        using var response = await client.GetAsync("/api/status");
        var status = await response.Content.ReadFromJsonAsync<StatusResponse>();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.NotNull(status);
        Assert.Equal(StatusController.ServiceName, status.Service);
        Assert.InRange(status.ServerTime, before, DateTimeOffset.UtcNow);
    }
}
