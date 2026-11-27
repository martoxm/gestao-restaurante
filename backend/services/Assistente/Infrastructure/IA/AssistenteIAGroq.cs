using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;
using GestaoRestaurante.Assistente.Application.Abstractions.Services;
using Microsoft.Extensions.Logging;

namespace GestaoRestaurante.Assistente.Infrastructure.IA;

public class AssistenteIAGroq : IAssistenteIA
{
    public const string MensagemIndisponivel =
        "O assistente está indisponível agora (limite de uso atingido ou serviço fora do ar). Tente de novo em alguns minutos.";

    public const int MaximoRodadas = 4;

    private readonly HttpClient _httpClient;
    private readonly GroqSettings _settings;
    private readonly ILogger<AssistenteIAGroq> _logger;

    public AssistenteIAGroq(HttpClient httpClient, GroqSettings settings, ILogger<AssistenteIAGroq> logger)
    {
        _httpClient = httpClient;
        _settings = settings;
        _logger = logger;
    }

    public async Task<string> ResponderAsync(string instrucoes, string pergunta, IReadOnlyList<FerramentaAssistente> ferramentas, CancellationToken cancellationToken)
    {
        var mensagens = new JsonArray
        {
            new JsonObject { ["role"] = "system", ["content"] = instrucoes },
            new JsonObject { ["role"] = "user", ["content"] = pergunta }
        };

        var definicoes = new JsonArray(ferramentas.Select(f => (JsonNode)new JsonObject
        {
            ["type"] = "function",
            ["function"] = new JsonObject
            {
                ["name"] = f.Nome,
                ["description"] = f.Descricao,
                ["parameters"] = JsonNode.Parse(f.ParametrosJsonSchema)
            }
        }).ToArray());

        try
        {
            for (var rodada = 1; rodada <= MaximoRodadas; rodada++)
            {
                var ultima = rodada == MaximoRodadas;
                var mensagem = await ChamarGroqAsync(mensagens, ultima ? null : definicoes, cancellationToken);
                if (mensagem is null)
                    return MensagemIndisponivel;

                var pedidos = mensagem["tool_calls"] as JsonArray;
                if (pedidos is null || pedidos.Count == 0)
                {
                    var texto = mensagem["content"]?.GetValue<string>();
                    return string.IsNullOrWhiteSpace(texto) ? MensagemIndisponivel : texto.Trim();
                }

                mensagens.Add(new JsonObject
                {
                    ["role"] = "assistant",
                    ["content"] = mensagem["content"]?.DeepClone(),
                    ["tool_calls"] = pedidos.DeepClone()
                });

                foreach (var pedido in pedidos)
                {
                    var resultado = await ExecutarFerramentaAsync(pedido!, ferramentas, cancellationToken);
                    mensagens.Add(new JsonObject
                    {
                        ["role"] = "tool",
                        ["tool_call_id"] = pedido!["id"]?.GetValue<string>(),
                        ["content"] = resultado
                    });
                }
            }

            return MensagemIndisponivel;
        }
        catch (HttpRequestException ex)
        {
            _logger.LogWarning(ex, "Não deu pra falar com o Groq.");
            return MensagemIndisponivel;
        }
        catch (TaskCanceledException ex) when (!cancellationToken.IsCancellationRequested)
        {
            _logger.LogWarning(ex, "O Groq demorou demais pra responder.");
            return MensagemIndisponivel;
        }
    }

    private async Task<JsonNode?> ChamarGroqAsync(JsonArray mensagens, JsonArray? ferramentas, CancellationToken cancellationToken)
    {
        var pedido = new JsonObject
        {
            ["model"] = _settings.Modelo,
            ["messages"] = mensagens.DeepClone(),
            ["max_completion_tokens"] = 1000,
            ["temperature"] = 0.2
        };

        if (ferramentas is not null)
        {
            pedido["tools"] = ferramentas.DeepClone();
            pedido["tool_choice"] = "auto";
        }

        using var resposta = await _httpClient.PostAsJsonAsync("chat/completions", pedido, cancellationToken);

        if (!resposta.IsSuccessStatusCode)
        {
            _logger.LogWarning("Groq respondeu {Status} ao assistente: {Detalhe}",
                (int)resposta.StatusCode, await resposta.Content.ReadAsStringAsync(cancellationToken));
            return null;
        }

        var corpo = await resposta.Content.ReadFromJsonAsync<JsonNode>(cancellationToken);
        return corpo?["choices"]?[0]?["message"];
    }

    private async Task<string> ExecutarFerramentaAsync(JsonNode pedido, IReadOnlyList<FerramentaAssistente> ferramentas, CancellationToken cancellationToken)
    {
        var nome = pedido["function"]?["name"]?.GetValue<string>();
        var ferramenta = ferramentas.FirstOrDefault(f => f.Nome == nome);
        if (ferramenta is null)
            return """{"erro":"Ferramenta desconhecida."}""";

        try
        {
            var textoArgumentos = pedido["function"]?["arguments"]?.GetValue<string>();
            using var argumentos = JsonDocument.Parse(string.IsNullOrWhiteSpace(textoArgumentos) ? "{}" : textoArgumentos);

            _logger.LogInformation("Assistente usou a ferramenta {Ferramenta} com {Argumentos}.", nome, textoArgumentos);
            return await ferramenta.Executar(argumentos.RootElement.Clone(), cancellationToken);
        }
        catch (Exception ex) when (ex is HttpRequestException or JsonException)
        {
            _logger.LogWarning(ex, "A ferramenta {Ferramenta} falhou.", nome);
            return """{"erro":"Não foi possível consultar essa informação agora."}""";
        }
    }
}
