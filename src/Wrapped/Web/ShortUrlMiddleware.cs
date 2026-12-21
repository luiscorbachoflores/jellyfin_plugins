using System;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Http;

namespace Jellyfin.Plugin.Wrapped.Web;

/// <summary>servidor/wrapped lleva a la pantalla dentro de jellyfin-web, que es quien pide la sesión.</summary>
public class ShortUrlMiddleware
{
    private readonly RequestDelegate _next;

    public ShortUrlMiddleware(RequestDelegate next) => _next = next;

    public Task InvokeAsync(HttpContext context)
    {
        var path = (context.Request.Path.Value ?? string.Empty).TrimEnd('/');
        if (HttpMethods.IsGet(context.Request.Method) && path.Equals("/wrapped", StringComparison.OrdinalIgnoreCase))
        {
            context.Response.Headers.CacheControl = "no-store";
            context.Response.Redirect(context.Request.PathBase + "/web/#/wrapped");
            return Task.CompletedTask;
        }

        return _next(context);
    }
}
