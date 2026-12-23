using System.Text.RegularExpressions;
using System.Threading.RateLimiting;
using GestaoRestaurante.Core.Api;
using GestaoRestaurante.Core.Seguranca;

var builder = WebApplication.CreateBuilder(args);

builder.AddServiceDefaults();

builder.Services.AddReverseProxy()
    .LoadFromConfig(builder.Configuration.GetSection("ReverseProxy"));

const string FrontendCorsPolicy = "FrontendCorsPolicy";
var allowedOrigin = builder.Configuration["Cors:AllowedOrigin"]!;
builder.Services.AddCors(options =>
{
    options.AddPolicy(FrontendCorsPolicy, policy =>
        policy.WithOrigins(allowedOrigin)
            .AllowAnyHeader()
            .AllowAnyMethod()
            .WithExposedHeaders(CorrelationIdExtensions.NomeCabecalho)
            .AllowCredentials());
});

var geralPorMinuto = builder.Configuration.GetValue("LimiteRequisicoes:GeralPorMinuto", 300);
var autenticacaoPorMinuto = builder.Configuration.GetValue("LimiteRequisicoes:AutenticacaoPorMinuto", 20);
var assistentePorMinuto = builder.Configuration.GetValue("LimiteRequisicoes:AssistentePorMinuto", 10);
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.AddPolicy("geral", context => LimitePorIp(context, geralPorMinuto));
    options.AddPolicy("autenticacao", context => LimitePorIp(context, autenticacaoPorMinuto));
    options.AddPolicy("assistente", context => LimitePorUsuario(context, assistentePorMinuto));
});

builder.Services.AddAutenticacaoJwt(builder.Configuration);

var app = builder.Build();

app.MapDefaultEndpoints();

app.Use(async (context, next) =>
{
    if (Regex.IsMatch(
            context.Request.Path.Value ?? string.Empty,
            "/api/[^/]+/interno(/|$)",
            RegexOptions.IgnoreCase))
    {
        context.Response.StatusCode = StatusCodes.Status404NotFound;
        return;
    }

    await next(context);
});

app.Use(async (context, next) =>
{
    if (string.IsNullOrWhiteSpace(context.Request.Headers[CorrelationIdExtensions.NomeCabecalho]))
        context.Request.Headers[CorrelationIdExtensions.NomeCabecalho] = Guid.NewGuid().ToString();

    await next(context);
});
app.UseCorrelationId();

app.UseCors(FrontendCorsPolicy);

app.Use(async (context, next) =>
{
    var origem = context.Request.Headers.Origin;
    var ehPostDeAuth = HttpMethods.IsPost(context.Request.Method)
        && Regex.IsMatch(
            context.Request.Path.Value ?? string.Empty,
            "^/identidade/api/[^/]+/auth(/|$)",
            RegexOptions.IgnoreCase);

    if (ehPostDeAuth
        && origem.Count > 0
        && !string.Equals(origem.ToString(), allowedOrigin, StringComparison.OrdinalIgnoreCase))
    {
        context.Response.StatusCode = StatusCodes.Status403Forbidden;
        return;
    }

    await next(context);
});

app.UseAuthentication();
app.UseRateLimiter();
app.UseAuthorization();

app.MapGet("/", () => "API Gateway no ar!");

app.MapReverseProxy();

app.Run();

static RateLimitPartition<string> LimitePorIp(HttpContext context, int permitidasPorMinuto) =>
    RateLimitPartition.GetFixedWindowLimiter(
        context.Connection.RemoteIpAddress?.ToString() ?? "desconhecido",
        _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = permitidasPorMinuto,
            Window = TimeSpan.FromMinutes(1),
            QueueLimit = 0
        });

static RateLimitPartition<string> LimitePorUsuario(HttpContext context, int permitidasPorMinuto) =>
    RateLimitPartition.GetFixedWindowLimiter(
        context.User.FindFirst("sub")?.Value
            ?? context.User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value
            ?? context.Connection.RemoteIpAddress?.ToString()
            ?? "desconhecido",
        _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = permitidasPorMinuto,
            Window = TimeSpan.FromMinutes(1),
            QueueLimit = 0
        });
