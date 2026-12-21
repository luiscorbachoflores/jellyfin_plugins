using System;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;

namespace Jellyfin.Plugin.Wrapped.Web;

public class WrappedStartupFilter : IStartupFilter
{
    public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) => app =>
    {
        app.UseMiddleware<ShortUrlMiddleware>();
        app.UseMiddleware<IndexHtmlInjectionMiddleware>();
        next(app);
    };
}
