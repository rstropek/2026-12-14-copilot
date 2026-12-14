using System.Text.Json.Serialization;

using Scalar.AspNetCore;

using SolarApi;

using SolarLogic.Calculation;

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

builder.Services.AddSingleton<ICalculator, Calculator>();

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
api.MapCalculatorEndpoints();

await app.RunAsync();
