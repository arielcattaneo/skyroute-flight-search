using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using SkyRoute.Tests.TestDoubles;

namespace SkyRoute.Tests.Api;

/// <summary>The API in memory, with a clock fixed at <see cref="Now"/>.</summary>
public sealed class SkyRouteApiFactory : WebApplicationFactory<Program>
{
    /// <summary>
    /// 01:00 UTC on 2 December 2026: still 22:00 on 1 December in Buenos Aires,
    /// already 02:00 on 2 December in Madrid.
    /// </summary>
    public static readonly DateTimeOffset Now = new(2026, 12, 2, 1, 0, 0, TimeSpan.Zero);

    protected override void ConfigureWebHost(IWebHostBuilder builder) =>
        builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<TimeProvider>();
            services.AddSingleton<TimeProvider>(new FixedTimeProvider(Now));
        });
}
