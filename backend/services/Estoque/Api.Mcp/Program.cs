using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using GestaoRestaurante.Api.Mcp.Services;
using GestaoRestaurante.Application;
using GestaoRestaurante.Core.Application.Abstractions;
using GestaoRestaurante.Core.Seguranca;
using GestaoRestaurante.Infrastructure;
using ModelContextProtocol;

var usarHttp = args.Contains("--http");

var jsonMcp = new JsonSerializerOptions(McpJsonUtilities.DefaultOptions)
{
    Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
};
jsonMcp.Converters.Add(new JsonStringEnumConverter());

if (usarHttp)
    await RodarHttpAsync(args, jsonMcp);
else
    await RodarStdioAsync(args, jsonMcp);

static async Task RodarStdioAsync(string[] args, JsonSerializerOptions jsonMcp)
{
    var builder = Host.CreateApplicationBuilder(args);

    builder.Logging.ClearProviders();
    builder.Logging.AddConsole(options => options.LogToStandardErrorThreshold = LogLevel.Trace);

    builder.Configuration.AddUserSecrets<Program>(optional: true);

    builder.Services.AddApplication();
    builder.Services.AddInfrastructure(builder.Configuration);

    builder.Services.AddScoped<McpUsuarioAtualService>();
    builder.Services.AddScoped<IUsuarioAtualService>(provider => provider.GetRequiredService<McpUsuarioAtualService>());
    builder.Services.AddScoped<IDefinidorRestauranteAtual>(provider => provider.GetRequiredService<McpUsuarioAtualService>());

    builder.Services
        .AddMcpServer()
        .WithStdioServerTransport()
        .WithToolsFromAssembly(serializerOptions: jsonMcp);

    await builder.Build().RunAsync();
}

static async Task RodarHttpAsync(string[] args, JsonSerializerOptions jsonMcp)
{
    var builder = WebApplication.CreateBuilder(args);
    builder.Configuration.AddUserSecrets<Program>(optional: true);

    builder.Services.AddApplication();

    builder.Services.AddInfrastructure(builder.Configuration);

    builder.Services.AddAutenticacaoJwt(builder.Configuration);

    builder.Services
        .AddMcpServer()
        .WithHttpTransport(options => options.Stateless = true)
        .WithToolsFromAssembly(serializerOptions: jsonMcp);

    var app = builder.Build();

    app.UseAuthentication();
    app.UseAuthorization();

    app.MapMcp("/mcp").RequireAuthorization();

    await app.RunAsync();
}
