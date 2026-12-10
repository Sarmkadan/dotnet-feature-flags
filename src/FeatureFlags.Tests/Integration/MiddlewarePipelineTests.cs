#nullable enable
// =============================================================================
// Author: Vladyslav Zaiets | https://sarmkadan.com
// CTO & Software Architect
// =============================================================================

using System.Net;
using FeatureFlags.Middleware;
using FluentAssertions;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Xunit;

namespace FeatureFlags.Tests.Integration;

/// <summary>
/// Runs each middleware through <c>UseMiddleware&lt;T&gt;</c> in a real pipeline so that constructor and
/// <c>InvokeAsync</c> parameters are resolved the way ASP.NET Core resolves them at runtime.
/// </summary>
public sealed class MiddlewarePipelineTests
{
    [Fact]
    public async Task ErrorHandlingMiddleware_RunsInPipeline_MapsExceptionToResponse()
    {
        using var host = await BuildHostAsync(
            services => services.AddLogging(),
            app => app.UseMiddleware<ErrorHandlingMiddleware>()
                .Run(_ => throw new ArgumentException("bad input")));

        using var response = await host.GetTestClient().GetAsync("/flags");

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task RequestLoggingMiddleware_RunsInPipeline_ForwardsToNext()
    {
        using var host = await BuildHostAsync(
            services => services.AddLogging(),
            app => app.UseMiddleware<RequestLoggingMiddleware>()
                .Run(ctx => ctx.Response.WriteAsync("ok")));

        using var response = await host.GetTestClient().GetAsync("/flags");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        (await response.Content.ReadAsStringAsync()).Should().Be("ok");
    }

    [Fact]
    public async Task RateLimitingMiddleware_RunsInPipeline_ForwardsToNext()
    {
        using var host = await BuildHostAsync(
            services => services.AddSingleton(new RateLimitOptions { MaxRequests = 5, WindowSeconds = 60 }),
            app => app.UseMiddleware<RateLimitingMiddleware>()
                .Run(ctx => ctx.Response.WriteAsync("ok")));

        using var response = await host.GetTestClient().GetAsync("/flags");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        (await response.Content.ReadAsStringAsync()).Should().Be("ok");
    }

    [Fact]
    public async Task AuthenticationMiddleware_RunsInPipeline_AcceptsValidKeyAndForwardsToNext()
    {
        using var host = await BuildHostAsync(
            services => services.AddSingleton(new AuthenticationOptions { ValidApiKeys = new List<string> { "test-key" } }),
            app => app.UseMiddleware<AuthenticationMiddleware>()
                .Run(ctx => ctx.Response.WriteAsync("ok")));

        using var request = new HttpRequestMessage(HttpMethod.Get, "/flags");
        request.Headers.Add("X-API-Key", "test-key");
        using var response = await host.GetTestClient().SendAsync(request);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        (await response.Content.ReadAsStringAsync()).Should().Be("ok");
    }

    private static async Task<IHost> BuildHostAsync(Action<IServiceCollection> configureServices, Action<IApplicationBuilder> configure)
    {
        return await new HostBuilder()
            .ConfigureWebHost(web => web
                .UseTestServer()
                .ConfigureServices(configureServices)
                .Configure(configure))
            .StartAsync();
    }
}
