using System.Net;
using System.Net.Http.Json;
using SkyRoute.Api.Contracts;
using SkyRoute.Api.Controllers;

namespace SkyRoute.Tests.Api;

public sealed class StatusEndpointTests(SkyRouteApiFactory factory) : IClassFixture<SkyRouteApiFactory>
{
    [Fact]
    public async Task Get_status_returns_the_service_name_and_the_current_server_time()
    {
        using var client = factory.CreateClient();

        using var response = await client.GetAsync("/api/status");
        var status = await response.Content.ReadFromJsonAsync<StatusResponse>();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.NotNull(status);
        Assert.Equal(StatusController.ServiceName, status.Service);
        Assert.Equal(SkyRouteApiFactory.Now, status.ServerTime);
    }
}
