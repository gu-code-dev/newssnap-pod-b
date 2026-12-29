using Microsoft.EntityFrameworkCore;

using NewsSnap.Application.Retention;
using NewsSnap.Infrastructure.Persistence;
using NewsSnap.Infrastructure.Retention;
using NewsSnap.PipelineWorker;
using NewsSnap.PipelineWorker.Services;

var builder = Host.CreateApplicationBuilder(args);

builder.Services.AddHttpClient<RssFeedService>();

var connectionString =
    builder.Configuration.GetConnectionString("Default")
    ?? throw new InvalidOperationException(
        "Database connection string 'Default' is not configured.");

builder.Services.AddDbContext<NewsSnapDbContext>(options =>
    options.UseSqlServer(connectionString));

builder.Services.AddScoped<
    IArticleRetentionService,
    ArticleRetentionService>();

builder.Services.AddHostedService<Worker>();
builder.Services.AddHostedService<RssIngestWorker>();

var host = builder.Build();

host.Run();
