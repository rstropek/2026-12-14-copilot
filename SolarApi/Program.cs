using System.Text.Json.Serialization;

using Scalar.AspNetCore;

using SolarApi;

using SolarLogic.Panels;

WebApplicationBuilder builder = WebApplication.CreateBuilder(args);

builder.Services.AddOpenApi();
builder.Services.AddProblemDetails();
builder.Services.AddValidation();
builder.Services.ConfigureHttpJsonOptions(static options =>
{
    options.SerializerOptions.Converters.Add(new JsonStringEnumConverter());
    // The web defaults also accept numbers as strings; the generated client would get "number | string".
    options.SerializerOptions.NumberHandling = JsonNumberHandling.Strict;
});

// DataFolder is relative to the content root (the SolarApi folder). Tests point it to a temporary folder.
builder.Services.AddSingleton<IPanelCatalog>(static services =>
{
    string dataFolder = services.GetRequiredService<IConfiguration>()["DataFolder"]
        ?? throw new InvalidOperationException("The setting DataFolder is missing.");
    string contentRoot = services.GetRequiredService<IHostEnvironment>().ContentRootPath;
    return new PanelCatalog(Path.Combine(Path.GetFullPath(dataFolder, contentRoot), "panels"));
});

WebApplication app = builder.Build();

// Unreadable requests are client errors (400) in every environment, not 500.
app.UseExceptionHandler(new ExceptionHandlerOptions
{
    StatusCodeSelector = static exception => exception is BadHttpRequestException badRequest
        ? badRequest.StatusCode
        : StatusCodes.Status500InternalServerError,
});
app.UseStatusCodePages();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
    app.MapScalarApiReference();
}

RouteGroupBuilder api = app.MapGroup("/api");
api.MapPanelTypeEndpoints();

await app.RunAsync();
