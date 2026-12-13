using System.Reflection;
using System.Text;
using AwakenFit.Api.Infrastructure;
using AwakenFit.Api.Middleware;
using AwakenFit.Application;
using AwakenFit.Application.Common;
using AwakenFit.Application.Sessions;
using AwakenFit.Infrastructure;
using AwakenFit.Infrastructure.Auth;
using AwakenFit.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.StaticFiles;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi.Models;
using Serilog;

var builder = WebApplication.CreateBuilder(args);

// ---------- Logging (O4): structured Serilog, configured in appsettings "Serilog" ----------
builder.Host.UseSerilog((ctx, services, lc) => lc
    .ReadFrom.Configuration(ctx.Configuration)
    .ReadFrom.Services(services)
    .Enrich.FromLogContext()
    .Enrich.WithProperty("App", "AwakenFit.Api"));

// ---------- Core services ----------
builder.Services.AddApplication();
builder.Services.AddInfrastructure(builder.Configuration);
builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<ICurrentUser, HttpCurrentUser>();
builder.Services.AddControllers()
    .AddJsonOptions(o => o.JsonSerializerOptions.Converters.Add(new System.Text.Json.Serialization.JsonStringEnumConverter()));
builder.Services.AddHealthChecks().AddDbContextCheck<AppDbContext>("database");
// Stage 14 — performance: compressed JSON and static files (Brotli, then gzip), also over HTTPS behind the proxy.
builder.Services.AddResponseCompression(o =>
{
    o.EnableForHttps = true;
    o.Providers.Add<Microsoft.AspNetCore.ResponseCompression.BrotliCompressionProvider>();
    o.Providers.Add<Microsoft.AspNetCore.ResponseCompression.GzipCompressionProvider>();
    o.MimeTypes = Microsoft.AspNetCore.ResponseCompression.ResponseCompressionDefaults.MimeTypes.Concat(["image/svg+xml", "application/manifest+json"]);
});
builder.Services.Configure<Microsoft.AspNetCore.ResponseCompression.BrotliCompressionProviderOptions>(o =>
    o.Level = System.IO.Compression.CompressionLevel.Fastest);
builder.Services.Configure<Microsoft.AspNetCore.ResponseCompression.GzipCompressionProviderOptions>(o =>
    o.Level = System.IO.Compression.CompressionLevel.Fastest);
// R1 — the demo account (built on first use, reset with --reset-demo or the admin panel).
builder.Services.AddSingleton<AwakenFit.Api.Demo.DemoService>();
builder.Services.AddAwakenRateLimits(builder.Configuration);

// ---------- Realtime (spec §1): SignalR for chat, notifications and presence ----------
builder.Services.AddSignalR()
    .AddJsonProtocol(o => o.PayloadSerializerOptions.Converters.Add(new System.Text.Json.Serialization.JsonStringEnumConverter()));
builder.Services.AddSingleton<Microsoft.AspNetCore.SignalR.IUserIdProvider, AwakenFit.Api.Hubs.SubUserIdProvider>();
builder.Services.AddSingleton<AwakenFit.Application.Social.IRealtime, AwakenFit.Api.Hubs.SignalRRealtime>();
builder.Services.AddHostedService<AwakenFit.Api.Hubs.NotificationWorker>();

// ---------- Authentication: JWT bearer (spec §2) ----------
var jwt = builder.Configuration.GetSection(JwtOptions.Section).Get<JwtOptions>() ?? new JwtOptions();
if (Encoding.UTF8.GetByteCount(jwt.SigningKey) < 32)
    throw new InvalidOperationException("Jwt:SigningKey must be at least 32 bytes. Set it via the Jwt__SigningKey environment variable.");

builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(o =>
    {
        o.MapInboundClaims = false;
        o.TokenValidationParameters = new TokenValidationParameters
        {
            ValidIssuer = jwt.Issuer,
            ValidAudience = jwt.Audience,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwt.SigningKey)),
            ValidateIssuer = true,
            ValidateAudience = true,
            ValidateLifetime = true,
            ValidateIssuerSigningKey = true,
            ClockSkew = TimeSpan.FromSeconds(30),
            NameClaimType = "unique_name",
            RoleClaimType = System.Security.Claims.ClaimTypes.Role,
        };
        o.Events = new JwtBearerEvents
        {
            // A signed-out device (O2) must lose access quickly, not only when its access token expires.
            OnTokenValidated = async ctx =>
            {
                var sid = ctx.Principal?.FindFirst(AwakenClaims.SessionId)?.Value;
                var sessions = ctx.HttpContext.RequestServices.GetRequiredService<ISessionService>();
                if (!Guid.TryParse(sid, out var sessionId) || !await sessions.IsActiveAsync(sessionId))
                    ctx.Fail("Session revoked");
            },
            // SignalR (later stages) sends the token in the query string.
            OnMessageReceived = ctx =>
            {
                var token = ctx.Request.Query["access_token"];
                if (!string.IsNullOrEmpty(token) && ctx.HttpContext.Request.Path.StartsWithSegments("/hubs"))
                    ctx.Token = token;
                return Task.CompletedTask;
            },
        };
    });
builder.Services.AddAuthorization();

// ---------- CORS: only needed when the frontend is served from another origin (Vite dev, Capacitor) ----------
var allowedOrigins = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? Array.Empty<string>();
builder.Services.AddCors(o => o.AddDefaultPolicy(p => p
    .WithOrigins(allowedOrigins)
    .AllowAnyHeader()
    .AllowAnyMethod()
    .AllowCredentials()));

// ---------- Swagger / OpenAPI (R2) ----------
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(c =>
{
    c.SwaggerDoc("v1", new OpenApiInfo
    {
        Title = "AwakenFit API",
        Version = "v1",
        Description = "Gamified workout tracker API. Endpoints with a lock need a Bearer access token from /api/auth/login.",
    });
    var bearer = new OpenApiSecurityScheme
    {
        Name = "Authorization",
        Type = SecuritySchemeType.Http,
        Scheme = "bearer",
        BearerFormat = "JWT",
        In = ParameterLocation.Header,
        Description = "Paste the accessToken returned by /api/auth/login.",
        Reference = new OpenApiReference { Type = ReferenceType.SecurityScheme, Id = "Bearer" },
    };
    c.AddSecurityDefinition("Bearer", bearer);
    c.OperationFilter<AuthorizeOperationFilter>();
    var xml = Path.Combine(AppContext.BaseDirectory, $"{Assembly.GetExecutingAssembly().GetName().Name}.xml");
    if (File.Exists(xml)) c.IncludeXmlComments(xml);
});

builder.Services.Configure<ForwardedHeadersOptions>(o =>
{
    o.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
    o.KnownNetworks.Clear();
    o.KnownProxies.Clear();
});

var app = builder.Build();

if (!app.Configuration.GetValue("Database:SkipInitialization", false))
{
    await DbInitializer.InitializeAsync(app.Services);
    await app.Services.GetRequiredService<AwakenFit.Infrastructure.Social.WebPushSender>().InitializeAsync(app.Services);
}

// R1 — "dotnet AwakenFit.Api.dll --reset-demo" rebuilds the demo account and exits (docker: docker compose run --rm api --reset-demo).
if (args.Contains("--reset-demo"))
{
    await app.Services.GetRequiredService<AwakenFit.Api.Demo.DemoService>().ResetAsync();
    Console.WriteLine("Demo account reset.");
    return;
}

// ---------- Pipeline ----------
app.UseForwardedHeaders();
app.UseResponseCompression();
// Token responses are never compressed (BREACH-style attacks need compression plus a secret in the body).
app.Use((ctx, next) =>
{
    if (ctx.Request.Path.StartsWithSegments("/api/auth") && ctx.Features.Get<Microsoft.AspNetCore.Http.Features.IHttpsCompressionFeature>() is { } f)
        f.Mode = Microsoft.AspNetCore.Http.Features.HttpsCompressionMode.DoNotCompress;
    return next(ctx);
});
app.UseSerilogRequestLogging(o =>
    // Path only, never the query string (it can carry tokens).
    o.MessageTemplate = "HTTP {RequestMethod} {RequestPath} responded {StatusCode} in {Elapsed:0.0} ms");
app.UseMiddleware<SecurityHeadersMiddleware>();
app.UseMiddleware<ExceptionHandlingMiddleware>();

if (app.Configuration.GetValue("Swagger:Enabled", true))
{
    app.UseSwagger();
    app.UseSwaggerUI(c =>
    {
        c.SwaggerEndpoint("/swagger/v1/swagger.json", "AwakenFit API v1");
        c.DocumentTitle = "AwakenFit API";
    });
}

// The built frontend (frontend/dist) is copied to wwwroot in production so web and APK share one origin.
app.UseDefaultFiles();
// 3D model files (the realistic character) are not in the default MIME table.
var mimeTypes = new FileExtensionContentTypeProvider();
mimeTypes.Mappings[".gltf"] = "model/gltf+json";
mimeTypes.Mappings[".glb"] = "model/gltf-binary";
mimeTypes.Mappings[".webp"] = "image/webp";
app.UseStaticFiles(new StaticFileOptions
{
    ContentTypeProvider = mimeTypes,
    OnPrepareResponse = ctx =>
    {
        var name = ctx.File.Name;
        // The update flow (spec §3) depends on these never being served stale.
        if (name is "index.html" or "sw.js" or "manifest.webmanifest" or "registerSW.js" || name.StartsWith("workbox-"))
            ctx.Context.Response.Headers.CacheControl = "no-cache, no-store, must-revalidate";
        else if (ctx.Context.Request.Path.StartsWithSegments("/assets"))
            ctx.Context.Response.Headers.CacheControl = "public, max-age=31536000, immutable";
        else if (ctx.Context.Request.Path.StartsWithSegments("/models"))
            ctx.Context.Response.Headers.CacheControl = "public, max-age=86400";
    },
});

app.UseCors();
app.UseAuthentication();
app.UseRateLimiter();
app.UseMiddleware<MaintenanceMiddleware>();
app.UseMiddleware<PasswordChangeMiddleware>();
app.UseMiddleware<ViewAsMiddleware>();
app.UseAuthorization();

app.MapControllers();
app.MapHub<AwakenFit.Api.Hubs.AppHub>("/hubs/app");
app.MapHealthChecks("/health");
app.MapFallbackToFile("index.html", new StaticFileOptions
{
    OnPrepareResponse = ctx => ctx.Context.Response.Headers.CacheControl = "no-cache, no-store, must-revalidate",
});

app.Run();

/// <summary>Entry point; partial so integration tests can use WebApplicationFactory&lt;Program&gt;.</summary>
public partial class Program;
