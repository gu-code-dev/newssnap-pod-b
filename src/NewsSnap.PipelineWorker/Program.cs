
using Microsoft.EntityFrameworkCore;

using NewsSnap.Application.Retention;
using NewsSnap.Infrastructure.Persistence;
using NewsSnap.Infrastructure.Retention;
using NewsSnap.PipelineWorker;

var builder = Host.CreateApplicationBuilder(args);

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

var host = builder.Build();
host.Run();