using Microsoft.EntityFrameworkCore;

using NewsSnap.Infrastructure.Persistence;
using NewsSnap.PipelineWorker;
using NewsSnap.PipelineWorker.Data;
using NewsSnap.PipelineWorker.Services;

var builder = Host.CreateApplicationBuilder(args);

builder.Services.AddHttpClient<RssFeedService>();

var connectionString =
    builder.Configuration.GetConnectionString("Pipeline")
    ?? throw new InvalidOperationException(
        "Pipeline connection string is missing.");

builder.Services.AddDbContext<NewsSnapDbContext>(
    options => options.UseSqlServer(connectionString));

// Keep this only if something else in PipelineWorker still injects PipelineDbContext:
builder.Services.AddDbContext<PipelineDbContext>(
    options => options.UseSqlServer(connectionString));

builder.Services.AddHostedService<Worker>();

var host = builder.Build();

host.Run();
