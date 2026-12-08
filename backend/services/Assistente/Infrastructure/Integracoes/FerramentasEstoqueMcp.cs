using System.Text.Json;
using GestaoRestaurante.Assistente.Application.Abstractions.Services;
using GestaoRestaurante.Core.Api;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;

namespace GestaoRestaurante.Assistente.Infrastructure.Integracoes;

public sealed class FerramentasEstoqueMcp(
    HttpClient httpClient,
    IHttpContextAccessor httpContextAccessor,
    ILoggerFactory loggerFactory,
    ILogger<FerramentasEstoqueMcp> logger) : IFerramentasExternas, IAsyncDisposable
{
    private McpClient? _cliente;

    public async Task<IReadOnlyList<FerramentaAssistente>> ListarAsync(CancellationToken cancellationToken)
    {
        try
        {
            _cliente ??= await ConectarAsync(cancellationToken);
            var tools = await _cliente.ListToolsAsync(cancellationToken: cancellationToken);

            return tools
                .Select(t => new FerramentaAssistente(
                    t.Name,
                    t.Description,
                    t.JsonSchema.GetRawText(),
                    (args, ct) => ChamarAsync(t.Name, args, ct),
                    RequerConfirmacao: !EhSomenteLeitura(t)))
                .ToList();
        }
        catch (Exception ex) when (ex is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
        {
            logger.LogWarning(ex, "Servidor MCP do Estoque indisponível; o assistente segue sem as ferramentas de estoque.");
            return [];
        }
    }

    public async Task<ResultadoAcaoExterna> ExecutarAcaoAsync(string ferramenta, JsonElement argumentos, CancellationToken cancellationToken)
    {
        try
        {
            _cliente ??= await ConectarAsync(cancellationToken);

            var tools = await _cliente.ListToolsAsync(cancellationToken: cancellationToken);
            var tool = tools.FirstOrDefault(t => t.Name == ferramenta);
            if (tool is null || EhSomenteLeitura(tool))
                return new ResultadoAcaoExterna(false, "Essa ação não pode ser feita pelo assistente.");

            var (texto, erro) = await ChamarCruAsync(ferramenta, argumentos, cancellationToken);
            return new ResultadoAcaoExterna(!erro, texto);
        }
        catch (Exception ex) when (ex is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
        {
            logger.LogWarning(ex, "Falhou a ação {Ferramenta} pelo servidor MCP do Estoque.", ferramenta);
            return new ResultadoAcaoExterna(false, "Não foi possível falar com o estoque agora. Nada foi registrado; tente de novo em alguns minutos.");
        }
    }

    private static bool EhSomenteLeitura(McpClientTool tool) => tool.ProtocolTool.Annotations?.ReadOnlyHint == true;

    private async Task<McpClient> ConectarAsync(CancellationToken cancellationToken)
    {
        var contexto = httpContextAccessor.HttpContext;
        var cabecalhos = new Dictionary<string, string>
        {
            [CorrelationIdExtensions.NomeCabecalho] = contexto?.TraceIdentifier ?? Guid.NewGuid().ToString()
        };

        var autorizacao = contexto?.Request.Headers.Authorization.ToString();
        if (!string.IsNullOrEmpty(autorizacao))
            cabecalhos["Authorization"] = autorizacao;

        var transporte = new HttpClientTransport(new HttpClientTransportOptions
        {
            Endpoint = new Uri(httpClient.BaseAddress!, "mcp"),
            TransportMode = HttpTransportMode.StreamableHttp,
            AdditionalHeaders = cabecalhos,
            Name = "estoque"
        }, httpClient, loggerFactory, ownsHttpClient: false);

        return await McpClient.CreateAsync(transporte, loggerFactory: loggerFactory, cancellationToken: cancellationToken);
    }

    private async Task<string> ChamarAsync(string nome, JsonElement args, CancellationToken cancellationToken)
    {
        var (texto, erro) = await ChamarCruAsync(nome, args, cancellationToken);

        return erro ? JsonSerializer.Serialize(new { erro = texto }) : texto;
    }

    private async Task<(string Texto, bool Erro)> ChamarCruAsync(string nome, JsonElement args, CancellationToken cancellationToken)
    {
        var argumentos = args.ValueKind == JsonValueKind.Object
            ? args.EnumerateObject().ToDictionary(p => p.Name, p => (object?)p.Value.Clone())
            : new Dictionary<string, object?>();

        var resultado = await _cliente!.CallToolAsync(nome, argumentos, cancellationToken: cancellationToken);
        var texto = string.Join("\n", resultado.Content.OfType<TextContentBlock>().Select(c => c.Text));

        return (texto, resultado.IsError == true);
    }

    public async ValueTask DisposeAsync()
    {
        if (_cliente is not null)
            await _cliente.DisposeAsync();
    }
}
