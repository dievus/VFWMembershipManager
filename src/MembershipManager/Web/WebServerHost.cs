using MembershipManager.Services;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Logging;

namespace MembershipManager.Web;

public sealed class WebServerHost
{
    private readonly AppServices _services;
    private readonly object _gate = new();
    private WebApplication? _app;

    public WebServerHost(AppServices services)
    {
        _services = services;
    }

    public bool IsRunning { get; private set; }
    public string StatusText { get; private set; } = "The web server is off.";
    public IReadOnlyList<string> AccessUrls { get; private set; } = Array.Empty<string>();
    public string? LastError { get; private set; }

    public void ApplySoon()
    {
        _ = Task.Run(Apply);
    }

    public void Apply()
    {
        RunOffUiThread(ApplyCore);
    }

    public void Stop()
    {
        RunOffUiThread(StopLocked);
    }

    private void ApplyCore()
    {
        lock (_gate)
        {
            StopCore();
            var settings = _services.Settings.GetNetwork();
            if (!settings.ShouldListen)
            {
                StatusText = "The web server is off.";
                AccessUrls = Array.Empty<string>();
                LastError = null;
                return;
            }

            try
            {
                StartCore(settings);
                IsRunning = true;
                LastError = null;
                AccessUrls = settings.AccessUrls();
                StatusText = settings.LocalNetwork
                    ? "The web server is listening on this computer and the local network."
                    : "The web server is listening on this computer only.";
            }
            catch (Exception ex)
            {
                StopCore();
                LastError = ex.Message;
                StatusText = "The web server could not start. " + ex.Message;
                AccessUrls = Array.Empty<string>();
            }
        }
    }

    private void StopLocked()
    {
        lock (_gate)
        {
            StopCore();
            StatusText = "The web server is off.";
            AccessUrls = Array.Empty<string>();
        }
    }

    private void StartCore(NetworkSettings settings)
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions
        {
            ApplicationName = typeof(WebServerHost).Assembly.GetName().Name,
            ContentRootPath = AppContext.BaseDirectory,
            WebRootPath = AppContext.BaseDirectory
        });
        builder.Logging.ClearProviders();
        var certificate = LocalHttpsCertificate.GetOrCreate(settings);
        builder.WebHost.ConfigureKestrel(options =>
        {
            if (settings.LocalNetwork)
            {
                options.ListenAnyIP(settings.Port, listen => listen.UseHttps(certificate));
            }
            else
            {
                options.ListenLocalhost(settings.Port, listen => listen.UseHttps(certificate));
            }
        });
        builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
            .AddCookie(options =>
            {
                options.Cookie.Name = "vfw.officer";
                options.Cookie.HttpOnly = true;
                options.Cookie.SameSite = SameSiteMode.Lax;
                options.Cookie.SecurePolicy = CookieSecurePolicy.Always;
                options.SlidingExpiration = true;
                options.ExpireTimeSpan = TimeSpan.FromHours(12);
                options.Events.OnRedirectToLogin = context =>
                {
                    context.Response.StatusCode = StatusCodes.Status401Unauthorized;
                    return Task.CompletedTask;
                };
                options.Events.OnRedirectToAccessDenied = context =>
                {
                    context.Response.StatusCode = StatusCodes.Status403Forbidden;
                    return Task.CompletedTask;
                };
                options.Events.OnValidatePrincipal = context =>
                {
                    var idValue = context.Principal?.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
                    if (!int.TryParse(idValue, out var id) || _services.Auth.GetById(id) is null)
                    {
                        context.RejectPrincipal();
                    }

                    return Task.CompletedTask;
                };
            });
        builder.Services.AddAuthorization();
        builder.Services.ConfigureHttpJsonOptions(options =>
        {
            options.SerializerOptions.PropertyNamingPolicy = System.Text.Json.JsonNamingPolicy.CamelCase;
            options.SerializerOptions.Converters.Add(new System.Text.Json.Serialization.JsonStringEnumConverter());
        });

        var app = builder.Build();
        var files = new EmbeddedFileProvider(typeof(WebServerHost).Assembly, "MembershipManager.wwwroot");
        app.Use(async (context, next) =>
        {
            var current = _services.Settings.GetNetwork();
            var path = context.Request.Path;
            if (path.StartsWithSegments("/api"))
            {
                if (!current.ApiEnabled && !current.WebUiEnabled)
                {
                    context.Response.StatusCode = StatusCodes.Status404NotFound;
                    return;
                }
            }
            else if (!current.WebUiEnabled)
            {
                context.Response.StatusCode = StatusCodes.Status404NotFound;
                await context.Response.WriteAsync("The web UI is turned off.");
                return;
            }

            await next();
        });
        app.UseAuthentication();
        app.UseAuthorization();
        app.UseDefaultFiles(new DefaultFilesOptions { FileProvider = files });
        app.UseStaticFiles(new StaticFileOptions
        {
            FileProvider = files,
            OnPrepareResponse = context => context.Context.Response.Headers.CacheControl = "no-store"
        });
        WebApi.Map(app, _services);
        app.MapFallbackToFile("index.html", new StaticFileOptions
        {
            FileProvider = files,
            OnPrepareResponse = context => context.Context.Response.Headers.CacheControl = "no-store"
        });
        Wait(app.StartAsync());
        _app = app;
    }

    private void StopCore()
    {
        var app = _app;
        _app = null;
        IsRunning = false;
        if (app is null)
        {
            return;
        }

        try
        {
            using var stop = new CancellationTokenSource(TimeSpan.FromSeconds(3));
            Wait(app.StopAsync(stop.Token));
        }
        catch
        {
        }

        try
        {
            Wait(app.DisposeAsync().AsTask());
        }
        catch
        {
        }
    }

    private static void Wait(Task task)
    {
        if (!task.Wait(TimeSpan.FromSeconds(5)))
        {
            throw new TimeoutException("The web server did not finish starting or stopping.");
        }
    }

    private static void RunOffUiThread(Action action)
    {
        if (SynchronizationContext.Current is null)
        {
            action();
            return;
        }

        Task.Run(action).GetAwaiter().GetResult();
    }
}
