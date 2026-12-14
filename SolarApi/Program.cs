using System.Text.Json.Serialization;

using Scalar.AspNetCore;

using SolarApi;

using SolarLogic.Houses;
using SolarLogic.Panels;
using SolarLogic.Projects;
using SolarLogic.Storage;

WebApplicationBuilder builder = WebApplication.CreateBuilder(args);

builder.Services.AddOpenApi();
builder.Services.AddProblemDetails();
builder.Services.AddValidation();
builder.Services.ConfigureHttpJsonOptions(static options =>
{
    options.SerializerOptions.Converters.Add(new JsonStringEnumConverter(allowIntegerValues: false));
    // The web defaults also accept numbers as strings; the generated client would get "number | string".
    options.SerializerOptions.NumberHandling = JsonNumberHandling.Strict;
});

// DataFolder is relative to the content root (the SolarApi folder). Tests point it to a temporary folder.
builder.Services.AddSingleton(static services =>
{
    string dataFolder = services.GetRequiredService<IConfiguration>()["DataFolder"]
        ?? throw new InvalidOperationException("The setting DataFolder is missing.");
    string contentRoot = services.GetRequiredService<IHostEnvironment>().ContentRootPath;
    return new DataFolder(Path.GetFullPath(dataFolder, contentRoot));
});
builder.Services.AddSingleton<IHouseCatalog, HouseCatalog>();
builder.Services.AddSingleton<IPanelCatalog, PanelCatalog>();
builder.Services.AddSingleton<IProjectCatalog, ProjectCatalog>();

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
api.MapHouseEndpoints();
api.MapPanelTypeEndpoints();
api.MapProjectEndpoints();

await app.RunAsync();
