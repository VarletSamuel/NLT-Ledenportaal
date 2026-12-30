using Ledenportaal.App;
using Ledenportaal.App.Services;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.AspNetCore.Components.WebAssembly.Hosting;

var builder = WebAssemblyHostBuilder.CreateDefault(args);
builder.RootComponents.Add<App>("#app");
builder.RootComponents.Add<HeadOutlet>("head::after");

// The API is on the same address, under /api.
builder.Services.AddScoped(_ => new HttpClient { BaseAddress = new Uri(builder.HostEnvironment.BaseAddress) });
builder.Services.AddScoped<ApiClient>();
builder.Services.AddScoped<SignInState>();
builder.Services.AddScoped<AuthenticationStateProvider>(services => services.GetRequiredService<SignInState>());
builder.Services.AddScoped<Lists>();
builder.Services.AddScoped<Toasts>();
builder.Services.AddScoped<Browser>();
builder.Services.AddAuthorizationCore();

await builder.Build().RunAsync();
