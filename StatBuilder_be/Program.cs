
using Google.GenAI;
using Microsoft.Extensions.AI;
using StatBuilder_be.Middleware;
using StatBuilder_be.Report.Models;
using StatBuilder_be.Report.Services;
using StatBuilder_be.Report.Mapping;
using StatBuilder_be.ToolCalling;
using StatBuilder_be.ToolCalling.Services;
using StatBuilder_be.ToolCalling.Tools;
using System.ClientModel;
using System.Text.Json.Serialization;

var builder = WebApplication.CreateBuilder(args);

// Origini ammesse: da configurazione (appsettings in locale, variabili d'ambiente su Render)
var allowedOrigins = builder.Configuration
    .GetSection("Cors:AllowedOrigins")
    .Get<string[]>() ?? [];

builder.Services.AddCors(options =>
{
    options.AddPolicy("StatBuilderFrontend", policy =>
    {
        policy
            .WithOrigins(allowedOrigins)
            .AllowAnyHeader()
            .AllowAnyMethod();
    });
});

// ============================================================
// CONFIGURAZIONE LLM
// ============================================================

// Gemini - provider principale
var geminiApiKey = builder.Configuration["Llm:Primary:ApiKey"]
    ?? throw new InvalidOperationException("Gemini ApiKey non configurata.");

var geminiModel = builder.Configuration["Llm:Primary:Model"]
    ?? throw new InvalidOperationException("Gemini Model non configurato.");

builder.Services.AddKeyedSingleton<IChatClient>("Gemini", (sp, key) =>
    new Client(apiKey: geminiApiKey).AsIChatClient(geminiModel)
);

builder.Services.AddSingleton<IChatClient>(sp =>
{
    var primary = new ChatClientBuilder(sp.GetRequiredKeyedService<IChatClient>("Gemini"))
        .UseFunctionInvocation()
        .Build(sp);

    var groq = sp.GetRequiredKeyedService<IChatClient>("Groq");
    var fallback = new ChatClientBuilder(groq)
        .UseFunctionInvocation()
        .Build(sp);

    return new FallbackChatClient(primary, fallback, sp.GetRequiredService<ILogger<FallbackChatClient>>());
});

// Groq - provider fallback
var groqApiKey = builder.Configuration["Llm:Fallback:ApiKey"]
    ?? throw new InvalidOperationException("Groq ApiKey non configurata.");

var groqModel = builder.Configuration["Llm:Fallback:Model"]
    ?? throw new InvalidOperationException("Groq Model non configurato.");

var groqEndpoint = builder.Configuration["Llm:Fallback:Endpoint"]
    ?? throw new InvalidOperationException("Groq Endpoint non configurato.");

var groqOptions = new OpenAI.OpenAIClientOptions
{
    Endpoint = new Uri(groqEndpoint)
};

builder.Services.AddKeyedSingleton<IChatClient>("Groq", (sp, key) =>
    new OpenAI.Chat.ChatClient(
        groqModel,
        new ApiKeyCredential(groqApiKey),
        groqOptions
    ).AsIChatClient()
);


// ============================================================
// MIDDLEWARE
// ============================================================

builder.Services.AddTransient<ErrorHandlerMiddleware>();

// ============================================================
// SCHEMA E MAPPE
// ============================================================

builder.Services.AddSingleton(SchemaMap.Load(
    Path.Combine(AppContext.BaseDirectory, "northwind_map.json"),
    Path.Combine(AppContext.BaseDirectory, "northwind_lookups.json")));

builder.Services.AddSingleton(SchemaGraph.Load(
    Path.Combine(AppContext.BaseDirectory, "northwind_graph.json")));

builder.Services.AddSingleton(DescriptionsFile.Load(
    Path.Combine(AppContext.BaseDirectory, "descriptions.json")));

// ============================================================
// PIPELINE E LOOKUP
// ============================================================

builder.Services.AddSingleton<LookupService>();
builder.Services.AddSingleton<RequestTranslator>();
builder.Services.AddSingleton<ResultTranslator>();
builder.Services.AddScoped<PipelineReportingService>();
builder.Services.AddSingleton<DataOverviewService>();
builder.Services.AddSingleton<FieldDescriptionService>();


// ============================================================
// LLM SERVICES
// ============================================================

builder.Services.AddHttpClient();
builder.Services.AddScoped<AskService>();

// Un handler per tool: l'ordine è quello con cui i tool vengono passati al modello.
builder.Services.AddScoped<IToolHandler, BuildReportHandler>();
builder.Services.AddScoped<IToolHandler, DataOverviewHandler>();
builder.Services.AddScoped<IToolHandler, ExplainReportHandler>();
builder.Services.AddScoped<IToolHandler, OutOfScopeHandler>();
builder.Services.AddScoped<IToolHandler, FieldDescriptionHandler>();

// ============================================================
// CONTROLLERS
// ============================================================

//builder.Services.AddControllers();

builder.Services.AddControllers()
    .AddJsonOptions(o =>
        o.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter()));
builder.Services.AddOpenApi();


// ============================================================
// APPLICATION
// ============================================================

var app = builder.Build();

app.UseMiddleware<ErrorHandlerMiddleware>();
app.UseCors("StatBuilderFrontend");

// Carica in cache i valori dei lookup "cached"
await app.Services
    .GetRequiredService<LookupService>()
    .WarmUpAsync();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.UseHttpsRedirection();
app.UseAuthorization();
app.MapControllers();

app.Run();
