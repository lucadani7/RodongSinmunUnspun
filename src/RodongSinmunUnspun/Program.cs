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
        services.AddHttpClient<ArticleFetcher>();
        services.AddSingleton<FeedStore>();
        services.AddScoped<EditorialDraftSyncService>();
        services.AddHostedService<DraftSyncBackgroundWorker>();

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
        app.MapControllers();
    }
}