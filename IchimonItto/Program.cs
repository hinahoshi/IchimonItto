using IchimonItto.Services;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.AspNetCore.Components.WebAssembly.Hosting;

namespace IchimonItto;

public static class Program
{
    public static async Task Main(string[] args)
    {
        var builder = WebAssemblyHostBuilder.CreateDefault(args);
        builder.RootComponents.Add<App>("#app");
        builder.RootComponents.Add<HeadOutlet>("head::after");

        builder.Services.AddScoped<BrowserService>();
        builder.Services.AddScoped<DeckLibrary>();
        builder.Services.AddScoped<StudyProgress>();
        builder.Services.AddScoped<StudySession>();

        await builder.Build().RunAsync();
    }
}
