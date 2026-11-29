using System.Security.Cryptography;
using System.Text;

namespace RodongSinmunUnspun.Services;

/// <summary>Rejects /api requests without the shared token, when one is configured.</summary>
public sealed class ApiTokenMiddleware(RequestDelegate next, UnspunOptions options)
{
    public async Task InvokeAsync(HttpContext context)
    {
        if (options.ApiToken is not null && context.Request.Path.StartsWithSegments("/api"))
        {
            var sent = context.Request.Headers[UnspunOptions.TokenHeader].ToString();

            if (!CryptographicOperations.FixedTimeEquals(
                    Encoding.UTF8.GetBytes(sent),
                    Encoding.UTF8.GetBytes(options.ApiToken)))
            {
                context.Response.StatusCode = StatusCodes.Status401Unauthorized;
                await context.Response.WriteAsJsonAsync(new { error = "Missing or wrong API token." });
                return;
            }
        }

        await next(context);
    }
}
