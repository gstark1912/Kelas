using System.Net.Http.Headers;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;

namespace Kelas.Api.Middleware;

[AttributeUsage(AttributeTargets.Method)]
public sealed class IntegrationReadAttribute : Attribute;

public sealed class KelasIntegrationMiddleware(RequestDelegate next, ILogger<KelasIntegrationMiddleware> logger)
{
    private const string Scheme = "KelasIntegration";

    public async Task InvokeAsync(HttpContext context, IConfiguration configuration)
    {
        var header = context.Request.Headers.Authorization.ToString();
        if (!AuthenticationHeaderValue.TryParse(header, out var authorization)
            || !string.Equals(authorization.Scheme, Scheme, StringComparison.OrdinalIgnoreCase))
        {
            await next(context);
            return;
        }

        var expected = configuration["McpIntegration:Token"];
        var supplied = authorization.Parameter;
        if (string.IsNullOrWhiteSpace(expected) || expected.Length < 32
            || string.IsNullOrWhiteSpace(supplied) || !CryptographicOperations.FixedTimeEquals(
                SHA256.HashData(Encoding.UTF8.GetBytes(expected)),
                SHA256.HashData(Encoding.UTF8.GetBytes(supplied))))
        {
            context.Response.StatusCode = StatusCodes.Status401Unauthorized;
            return;
        }

        var endpoint = context.GetEndpoint();
        var correlationId = Guid.TryParseExact(context.Request.Headers["X-Kelas-Correlation-Id"].ToString(), "D", out var id)
            ? id.ToString("D")
            : context.TraceIdentifier;
        context.Response.Headers.CacheControl = "no-store";
        context.Response.OnCompleted(() =>
        {
            logger.LogInformation("Integration {Integration} {Method} {Operation} returned {Status}, trace {TraceId}",
                "kelas-mcp", context.Request.Method, endpoint?.DisplayName,
                context.Response.StatusCode, correlationId);
            return Task.CompletedTask;
        });
        if (!HttpMethods.IsGet(context.Request.Method)
            || endpoint?.Metadata.GetMetadata<IntegrationReadAttribute>() is null)
        {
            context.Response.StatusCode = StatusCodes.Status403Forbidden;
            return;
        }

        context.User = new ClaimsPrincipal(new ClaimsIdentity(
            [new Claim(ClaimTypes.NameIdentifier, "kelas-mcp")], Scheme));
        await next(context);
    }
}
