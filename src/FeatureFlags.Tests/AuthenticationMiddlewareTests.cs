using System.Security.Claims;
using FeatureFlags.Middleware;
using FeatureFlags.Utilities;
using FluentAssertions;
using Microsoft.AspNetCore.Http;
using Moq;
using Xunit;

namespace FeatureFlags.Tests;

public class AuthenticationMiddlewareTests
{
    private readonly Mock<RequestDelegate> _nextMock;
    private readonly AuthenticationOptions _options;
    private readonly AuthenticationMiddleware _middleware;

    public AuthenticationMiddlewareTests()
    {
        _nextMock = new Mock<RequestDelegate>();
        _options = new AuthenticationOptions
        {
            ValidApiKeys = new List<string> { "valid-key-1", "valid-key-2" }
        };
        _middleware = new AuthenticationMiddleware(_nextMock.Object, _options);
    }

    [Fact]
    public async Task InvokeAsync_PublicEndpoint_CallsNextDelegate()
    {
        var context = new DefaultHttpContext();
        context.Request.Path = "/swagger";

        await _middleware.InvokeAsync(context);

        _nextMock.Verify(next => next(context), Times.Once);
        context.Response.StatusCode.Should().NotBe(401);
    }

    [Fact]
    public async Task InvokeAsync_NoKeyProvided_ReturnsUnauthorized()
    {
        var context = new DefaultHttpContext();
        context.Request.Path = "/api/flag";

        await _middleware.InvokeAsync(context);

        context.Response.StatusCode.Should().Be(401);
        _nextMock.Verify(next => next(context), Times.Never);
    }

    [Fact]
    public async Task InvokeAsync_InvalidKey_ReturnsUnauthorized()
    {
        var context = new DefaultHttpContext();
        context.Request.Path = "/api/flag";
        context.Request.Headers["X-API-Key"] = "invalid-key";

        await _middleware.InvokeAsync(context);

        context.Response.StatusCode.Should().Be(401);
        _nextMock.Verify(next => next(context), Times.Never);
    }

    [Fact]
    public async Task InvokeAsync_ValidKeyHeader_SetsUserAndCallsNext()
    {
        var context = new DefaultHttpContext();
        context.Request.Path = "/api/flag";
        context.Request.Headers["X-API-Key"] = "valid-key-1";

        await _middleware.InvokeAsync(context);

        context.Response.StatusCode.Should().NotBe(401);
        _nextMock.Verify(next => next(context), Times.Once);
        context.User.Identity.Should().NotBeNull();
        context.User.FindFirst(ClaimTypes.NameIdentifier)?.Value.Should().Be(HashingUtilities.ComputeSha256("valid-key-1")[..12]);
    }

    [Fact]
    public async Task InvokeAsync_ValidKeyQuery_SetsUserAndCallsNext()
    {
        var options = new AuthenticationOptions
        {
            ValidApiKeys = new List<string> { "valid-key-1", "valid-key-2" },
            AllowQueryStringApiKey = true
        };
        var middleware = new AuthenticationMiddleware(_nextMock.Object, options);
        var context = new DefaultHttpContext();
        context.Request.Path = "/api/flag";
        context.Request.QueryString = new QueryString("?api_key=valid-key-2");

        await middleware.InvokeAsync(context);

        context.Response.StatusCode.Should().NotBe(401);
        _nextMock.Verify(next => next(context), Times.Once);
        context.User.Identity.Should().NotBeNull();
        context.User.FindFirst(ClaimTypes.NameIdentifier)?.Value.Should().Be(HashingUtilities.ComputeSha256("valid-key-2")[..12]);
    }

    [Fact]
    public async Task InvokeAsync_NoValidApiKeysConfigured_RequireApiKeyFalse_AllowsAll()
    {
        var options = new AuthenticationOptions { ValidApiKeys = new List<string>(), RequireApiKey = false };
        var middleware = new AuthenticationMiddleware(_nextMock.Object, options);
        var context = new DefaultHttpContext();
        context.Request.Path = "/api/flag";
        context.Request.Headers["X-API-Key"] = "any-key";

        await middleware.InvokeAsync(context);

        context.Response.StatusCode.Should().NotBe(401);
        _nextMock.Verify(next => next(context), Times.Once);
    }

    [Fact]
    public async Task InvokeAsync_EmptyKeyListRequireApiKeyTrue_ReturnsUnauthorized()
    {
        var options = new AuthenticationOptions { ValidApiKeys = new List<string>(), RequireApiKey = true };
        var middleware = new AuthenticationMiddleware(_nextMock.Object, options);
        var context = new DefaultHttpContext();
        context.Request.Path = "/api/flag";
        context.Request.Headers["X-API-Key"] = "any-key";

        await middleware.InvokeAsync(context);

        context.Response.StatusCode.Should().Be(401);
        _nextMock.Verify(next => next(context), Times.Never);
    }

    [Fact]
    public async Task InvokeAsync_EmptyKeyListRequireApiKeyFalse_PassesThroughUnauthenticated()
    {
        var options = new AuthenticationOptions { ValidApiKeys = new List<string>(), RequireApiKey = false };
        var middleware = new AuthenticationMiddleware(_nextMock.Object, options);
        var context = new DefaultHttpContext();
        context.Request.Path = "/api/flag";

        await middleware.InvokeAsync(context);

        _nextMock.Verify(next => next(context), Times.Once);
        context.User.Identity?.IsAuthenticated.Should().BeFalse();
    }

    [Fact]
    public async Task InvokeAsync_QueryKeyWithDefaultOptions_ReturnsUnauthorized()
    {
        var context = new DefaultHttpContext();
        context.Request.Path = "/api/flag";
        context.Request.QueryString = new QueryString("?api_key=valid-key-1");

        await _middleware.InvokeAsync(context);

        context.Response.StatusCode.Should().Be(401);
        _nextMock.Verify(next => next(context), Times.Never);
    }

    [Fact]
    public async Task InvokeAsync_ValidKeyHeader_ClaimsDoNotContainRawKey()
    {
        var context = new DefaultHttpContext();
        context.Request.Path = "/api/flag";
        context.Request.Headers["X-API-Key"] = "valid-key-1";

        await _middleware.InvokeAsync(context);

        var claims = context.User.Claims.ToList();
        claims.Should().NotBeEmpty();
        claims.Should().NotContain(c => c.Value.Contains("valid-key-1"));
        claims.Should().NotContain(c => c.Type == "ApiKey");
    }
}
