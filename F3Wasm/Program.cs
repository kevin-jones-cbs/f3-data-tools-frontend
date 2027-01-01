using Microsoft.AspNetCore.Components.Web;
using Microsoft.AspNetCore.Components.WebAssembly.Hosting;
using F3Wasm;
using Blazorise;
using Blazorise.Bootstrap;
using Blazorise.Icons.FontAwesome;
using Blazorise.Charts;

var builder = WebAssemblyHostBuilder.CreateDefault(args);
builder.RootComponents.Add<App>("#app");
builder.RootComponents.Add<HeadOutlet>("head::after");

builder.Services
    .AddBlazorise(options =>
    {
        options.Immediate = true;
    })
    .AddBootstrapProviders()
    .AddFontAwesomeIcons();

var lambdaUrl = builder.Configuration["LambdaUrl"] ?? "https://s6oww3m3a5svbuxq5pf35pjigu0xxaqk.lambda-url.us-west-1.on.aws/";
builder.Services.AddScoped(sp => new HttpClient { BaseAddress = new Uri(lambdaUrl) });
var chatUrl = builder.Configuration["ChatApiUrl"] ?? "http://localhost:5055/";
builder.Services.AddScoped(sp => new F3Wasm.Helpers.AnalyticsChatClient(
    new HttpClient { BaseAddress = new Uri(chatUrl), Timeout = TimeSpan.FromSeconds(135) }));

var facesUrl = builder.Configuration["FacesUrl"] ?? "http://localhost:5070/";
builder.Services.AddScoped(sp => new F3Wasm.Helpers.FacesClient(
    new HttpClient { BaseAddress = new Uri(facesUrl), Timeout = TimeSpan.FromSeconds(60) }));

await builder.Build().RunAsync();
