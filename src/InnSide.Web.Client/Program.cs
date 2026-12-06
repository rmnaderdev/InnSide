using InnSide.UI;
using Microsoft.AspNetCore.Components.WebAssembly.Hosting;

var builder = WebAssemblyHostBuilder.CreateDefault(args);

// The API is served from the same origin as the app, so the browser sends the sign-in cookie.
builder.Services.AddInnSideUI(new Uri(builder.HostEnvironment.BaseAddress));

await builder.Build().RunAsync();
