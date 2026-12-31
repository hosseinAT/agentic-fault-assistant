using System.Security.Cryptography;
using System.Text;

namespace AgenticFaultAssistant.Api.Endpoints;

/// <summary>Checks the X-Api-Key header. Program.cs refuses to start without a key outside Development.</summary>
public sealed class ApiKeyFilter(IConfiguration configuration) : IEndpointFilter
{
    public const string Setting = "Security:ApiKey";

    public async ValueTask<object?> InvokeAsync(EndpointFilterInvocationContext context, EndpointFilterDelegate next)
    {
        var expected = configuration[Setting];
        if (string.IsNullOrEmpty(expected)) return await next(context);
        var actual = context.HttpContext.Request.Headers["X-Api-Key"].ToString();
        return CryptographicOperations.FixedTimeEquals(Hash(actual), Hash(expected))
            ? await next(context)
            : Results.Problem(statusCode: StatusCodes.Status401Unauthorized, title: "Missing or invalid API key.");
    }

    private static byte[] Hash(string value) => SHA256.HashData(Encoding.UTF8.GetBytes(value));
}
