using System.Net;
using System.Net.Http.Headers;
using System.Text;
using Ekip.Domain.Errors.Auth;
using Xunit;

namespace Ekip.IntegrationTests.Infrastructure;

[Collection("IntegrationTests")]
public sealed class GrpcWebAndCorsTests(IntegrationTestWebAppFactory factory)
    : IntegrationTestBase(factory)
{
    [Fact]
    public async Task CorsPreflight_AllowedOrigin_Should_ExposeGrpcWebAndEkipErrorHeaders()
    {
        using var client = Factory.CreateDefaultClient();
        using var request = new HttpRequestMessage(HttpMethod.Options, "/ekip.user.v1.UserGrpc/Login");
        request.Headers.Add("Origin", "http://localhost:8081");
        request.Headers.Add("Access-Control-Request-Method", "POST");
        request.Headers.Add("Access-Control-Request-Headers", "content-type,x-grpc-web,authorization");

        using var response = await client.SendAsync(request);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Equal("http://localhost:8081", response.Headers.GetValues("Access-Control-Allow-Origin").Single());

        var allowHeaders = string.Join(",", response.Headers.GetValues("Access-Control-Allow-Headers"));
        Assert.Contains("x-grpc-web", allowHeaders, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("authorization", allowHeaders, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task CorsPreflight_DisallowedOrigin_Should_NotReturnAllowOriginHeader()
    {
        using var client = Factory.CreateDefaultClient();
        using var request = new HttpRequestMessage(HttpMethod.Options, "/ekip.user.v1.UserGrpc/Login");
        request.Headers.Add("Origin", "https://evil.example.com");
        request.Headers.Add("Access-Control-Request-Method", "POST");

        using var response = await client.SendAsync(request);

        Assert.False(response.Headers.Contains("Access-Control-Allow-Origin"));
    }

    [Fact]
    public async Task GrpcWeb_Http1Request_Should_ReturnGrpcWebResponseWithExposedEkipErrorTrailer()
    {
        using var client = Factory.CreateDefaultClient();

        // Valid empty protobuf message framed as gRPC-Web (1-byte flags = 0, 4-byte length = 0)
        var emptyGrpcWebFrame = new byte[5];

        using var request = new HttpRequestMessage(HttpMethod.Post, "/ekip.user.v1.UserGrpc/Login")
        {
            Version = HttpVersion.Version11,
            Content = new ByteArrayContent(emptyGrpcWebFrame)
        };
        request.Content.Headers.ContentType = MediaTypeHeaderValue.Parse("application/grpc-web+proto");
        request.Headers.Add("Origin", "http://localhost:8081");
        request.Headers.Add("X-Grpc-Web", "1");

        using var response = await client.SendAsync(request);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("application/grpc-web", response.Content.Headers.ContentType?.MediaType);
        Assert.Equal("http://localhost:8081", response.Headers.GetValues("Access-Control-Allow-Origin").Single());

        var exposedHeaders = string.Join(",", response.Headers.GetValues("Access-Control-Expose-Headers"));
        Assert.Contains("grpc-status", exposedHeaders, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("x-error-code", exposedHeaders, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("x-error-metadata", exposedHeaders, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("x-errors-json", exposedHeaders, StringComparison.OrdinalIgnoreCase);

        // gRPC-Web encodes trailers inside the HTTP/1.1 response body (or headers)
        var bodyBytes = await response.Content.ReadAsByteArrayAsync();
        var bodyAscii = Encoding.UTF8.GetString(bodyBytes);
        var hasErrorInHeaders = response.Headers.TryGetValues("x-error-code", out _)
            || response.Headers.TryGetValues("x-errors-json", out _);
        var hasErrorInBody = bodyAscii.Contains("x-error-code", StringComparison.OrdinalIgnoreCase)
            || bodyAscii.Contains(AuthErrors.InvalidIdentifierType.Code, StringComparison.OrdinalIgnoreCase);

        Assert.True(hasErrorInHeaders || hasErrorInBody, "Expected Ekip error trailers in gRPC-Web response.");
    }
}