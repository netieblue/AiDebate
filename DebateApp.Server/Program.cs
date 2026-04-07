using DebateApp.Server.Hubs;
using DebateApp.Server.Services;
using DebateApp.Server.Services.Interfaces;
using DebateApp.Server.Session;
using DebateApp.Server.Settings;

var builder = WebApplication.CreateBuilder(args);

// Settings
builder.Services.Configure<AppSettings>(builder.Configuration.GetSection("AppSettings"));

// AI Services
builder.Services.AddSingleton<IChatGptService, ChatGptService>();
builder.Services.AddSingleton<IGeminiService,  GeminiService>();
builder.Services.AddHttpClient<IClaudeService, ClaudeService>();
builder.Services.AddTransient<IDebateService,  DebateService>();

// Session store for cancellation management
builder.Services.AddSingleton<DebateSessionStore>();

// SignalR
builder.Services.AddSignalR();

// CORS — SignalR requires AllowCredentials, so we can't use AllowAnyOrigin.
// Allow all localhost ports in development; tighten for production.
builder.Services.AddCors(options =>
{
    options.AddPolicy("WasmPolicy", policy =>
    {
        policy
            .SetIsOriginAllowed(origin =>
            {
                var uri = new Uri(origin);
                return uri.Host == "localhost" || uri.Host == "127.0.0.1";
            })
            .AllowAnyHeader()
            .AllowAnyMethod()
            .AllowCredentials();
    });
});

var app = builder.Build();

// 1. Static files (must be before routing so the pipeline short-circuits for static assets)
app.UseBlazorFrameworkFiles();
app.UseStaticFiles();

// 2. Routing — must come before UseCors so endpoint metadata is available
app.UseRouting();

// 3. CORS — after UseRouting so it can read endpoint CORS metadata
app.UseCors("WasmPolicy");

// 4. Endpoints
app.MapHub<DebateHub>("/hubs/debate");

app.MapGet("/api/health", () => Results.Ok(new { status = "ready" }));

// Fallback to Blazor WASM for client-side routing (must be last)
app.MapFallbackToFile("index.html");

app.Run();
