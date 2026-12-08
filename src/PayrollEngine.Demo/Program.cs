using Microsoft.AspNetCore.Components.Web;
using Microsoft.AspNetCore.Components.WebAssembly.Hosting;
using PayrollEngine.Application;
using PayrollEngine.Demo;
using PayrollEngine.Domain;

var builder = WebAssemblyHostBuilder.CreateDefault(args);
builder.RootComponents.Add<App>("#app");
builder.RootComponents.Add<HeadOutlet>("head::after");

// The demo has no server: the same C# engine the API uses is compiled to WebAssembly
// and runs in the browser tab, on the sample data in PayrollEngine.Application.
builder.Services.AddSingleton(new PayrollCalculator(PayrollRules.Illustrative));
builder.Services.AddSingleton<PayrollRunService>();

await builder.Build().RunAsync();
