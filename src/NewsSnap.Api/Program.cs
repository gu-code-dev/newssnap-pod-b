using Microsoft.EntityFrameworkCore;

using NewsSnap.Application.Comments;
using NewsSnap.Application.Interactions;
using NewsSnap.Infrastructure.Comments;
using NewsSnap.Infrastructure.Interactions;
using NewsSnap.Infrastructure.Persistence;

var builder = WebApplication.CreateBuilder(args);

var connectionString =
    builder.Configuration.GetConnectionString("Default")
    ?? throw new InvalidOperationException(
        "Database connection string 'Default' is not configured.");

builder.Services.AddDbContext<NewsSnapDbContext>(options =>
    options.UseSqlServer(connectionString));

builder.Services.AddControllers();
builder.Services.AddOpenApi();
builder.Services.AddHealthChecks();

// Issue #10: one error shape (ProblemDetails), a clock, and the interaction and comment services.
builder.Services.AddProblemDetails();
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddScoped<IInteractionService, InteractionService>();
builder.Services.AddScoped<ICommentService, CommentService>();

var app = builder.Build();

app.UseExceptionHandler();
app.UseStatusCodePages();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
    app.UseSwaggerUI(options =>
        options.SwaggerEndpoint("/openapi/v1.json", "v1"));
}

app.MapHealthChecks("/health/live");
app.MapHealthChecks("/health/ready");
app.MapControllers();

app.Run();

// Exposed so integration tests can use WebApplicationFactory<Program>.
public partial class Program;