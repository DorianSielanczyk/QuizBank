using Microsoft.EntityFrameworkCore;
using QuizBank.Api.Data;
using QuizBank.Api.Services;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers();

builder.Services.AddDbContext<QuizDbContext>(options =>
    options.UseNpgsql(builder.Configuration.GetConnectionString("QuizDb")));

builder.Services.Configure<GroqOptions>(builder.Configuration.GetSection("Groq"));
builder.Services.AddHttpClient<IDistractorGenerator, GroqDistractorGenerator>((sp, client) =>
{
    var groq = builder.Configuration.GetSection("Groq").Get<GroqOptions>() ?? new GroqOptions();
    var apiKey = string.IsNullOrWhiteSpace(groq.ApiKey)
        ? Environment.GetEnvironmentVariable("GROQ_API_KEY")
        : groq.ApiKey;
    client.BaseAddress = new Uri(groq.BaseUrl);
    client.Timeout = TimeSpan.FromSeconds(60);
    if (!string.IsNullOrWhiteSpace(apiKey))
    {
        client.DefaultRequestHeaders.Authorization = new("Bearer", apiKey);
    }
});

builder.Services.AddSingleton<DistractorGenerationQueue>();
builder.Services.AddHostedService<DistractorGenerationWorker>();

const string FrontendCors = "frontend";
builder.Services.AddCors(options => options.AddPolicy(FrontendCors, policy => policy
    .WithOrigins("http://localhost:5173")
    .AllowAnyHeader()
    .AllowAnyMethod()));

var app = builder.Build();

using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<QuizDbContext>();
    db.Database.Migrate();
}

app.UseCors(FrontendCors);
app.MapControllers();

app.Run();
