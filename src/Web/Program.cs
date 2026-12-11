using Microsoft.AspNetCore.Components.Web;
using Microsoft.AspNetCore.Components.WebAssembly.Hosting;
using Praetoria.Web;
using Praetoria.Web.Services;

var builder = WebAssemblyHostBuilder.CreateDefault(args);
builder.RootComponents.Add<App>("#app");
builder.RootComponents.Add<HeadOutlet>("head::after");

builder.Services.AddScoped(sp => new HttpClient { BaseAddress = new Uri(builder.HostEnvironment.BaseAddress) });
builder.Services.AddSingleton<GameClient>();
builder.Services.AddSingleton<Sound>();   // the sound and the music (js/sound.js; docs/WEB_CLIENT.md, "Sound and music")

await builder.Build().RunAsync();
