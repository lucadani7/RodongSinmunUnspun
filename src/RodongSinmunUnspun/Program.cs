using Microsoft.Extensions.ML;
using RodongSinmunUnspun.Contracts;
using RodongSinmunUnspun.Services;

namespace RodongSinmunUnspun;

public static class Program
{
    public static void Main(string[] args)
    {
        var builder = WebApplication.CreateBuilder(args);

        ConfigureServices(builder.Services);

        var app = builder.Build();

        ConfigurePipeline(app);

        app.Run();
    }

    private static void ConfigureServices(IServiceCollection services)
    {
        services.AddControllers();

        // The Rodong Sinmun site is slow and often down: give it as long as NK Lens does.
        services.AddHttpClient<ArticleFetcher>(client => client.Timeout = TimeSpan.FromMinutes(5));
        services.AddSingleton(UnspunOptions.FromEnvironment());
        services.AddSingleton<FeedStore>();

        var modelPath = Path.Combine(AppContext.BaseDirectory, "Models", "unspin-model.zip");
        if (!File.Exists(modelPath))
        {
            services.AddSingleton<IUnspinEngine, BaselineUnspinEngine>();
        }
        else
        {
            services.AddPredictionEnginePool<SentenceInput, SentencePrediction>()
                .FromFile(filePath: modelPath, watchForChanges: true);
            services.AddSingleton<IUnspinEngine, MlNetUnspinEngine>();
        }
    }

    private static void ConfigurePipeline(WebApplication app)
    {
        app.UseMiddleware<ApiTokenMiddleware>();
        app.MapControllers();
    }
}
