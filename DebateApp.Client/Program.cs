using DebateApp.Client;
using DebateApp.Client.Services;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.AspNetCore.Components.WebAssembly.Hosting;

var builder = WebAssemblyHostBuilder.CreateDefault(args);
builder.RootComponents.Add<App>("#app");
builder.RootComponents.Add<HeadOutlet>("head::after");

// DebateStateService: Scoped (per-tab state)
builder.Services.AddScoped<DebateStateService>();

// DebateHubService: Singleton (one SignalR connection per app lifetime)
builder.Services.AddSingleton<DebateHubService>();

await builder.Build().RunAsync();
