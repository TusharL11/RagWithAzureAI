using Azure.AI.OpenAI;
using RagWithAzure.Api;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddOpenApi();

var openAiClient = new AzureOpenAIClient(
    new Uri(builder.Configuration["AzureOpenAI:Endpoint"] ?? throw new ArgumentNullException("AzureOpenAI:Endpoint")),
    new Azure.AzureKeyCredential(builder.Configuration["AzureOpenAI:Key"] ?? throw new ArgumentNullException("AzureOpenAI:Key")));
builder.Services.AddSingleton(openAiClient);

builder.Services.AddScoped<RagService>();

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.UseHttpsRedirection();

app.MapGet("/ask", async (string question, RagService ragService) =>
{
    var response = await ragService.AskAsync(question);

    return Results.Ok(response);
});

app.Run();
