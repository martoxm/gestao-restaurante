using System.Net;
using System.Net.Http.Json;
using GestaoRestaurante.Assistente.Application.Abstractions.Services;
using GestaoRestaurante.Core.Api;
using Microsoft.AspNetCore.Http;

namespace GestaoRestaurante.Assistente.Infrastructure.Integracoes;

public abstract class ClienteComTokenDoUsuario
{
    private readonly IHttpContextAccessor _httpContextAccessor;

    protected ClienteComTokenDoUsuario(HttpClient httpClient, IHttpContextAccessor httpContextAccessor)
    {
        HttpClient = httpClient;
        _httpContextAccessor = httpContextAccessor;
    }

    protected HttpClient HttpClient { get; }

    protected HttpRequestMessage CriarGet(string caminho)
    {
        var requisicao = new HttpRequestMessage(HttpMethod.Get, caminho);
        var contexto = _httpContextAccessor.HttpContext;

        var autorizacao = contexto?.Request.Headers.Authorization.ToString();
        if (!string.IsNullOrEmpty(autorizacao))
            requisicao.Headers.TryAddWithoutValidation("Authorization", autorizacao);

        requisicao.Headers.Add(CorrelationIdExtensions.NomeCabecalho, contexto?.TraceIdentifier ?? Guid.NewGuid().ToString());

        return requisicao;
    }
}

public class EstoqueClient(HttpClient httpClient, IHttpContextAccessor httpContextAccessor)
    : ClienteComTokenDoUsuario(httpClient, httpContextAccessor), IEstoqueClient
{
    public async Task<IReadOnlyList<ProdutoResumo>> ListarProdutosAsync(string? nome, CancellationToken cancellationToken)
    {
        var caminho = "api/v1/produtos?pagina=1&tamanhoPagina=100&ordenarPor=Nome";
        if (!string.IsNullOrWhiteSpace(nome))
            caminho += "&nome=" + Uri.EscapeDataString(nome.Trim());

        using var requisicao = CriarGet(caminho);
        using var resposta = await HttpClient.SendAsync(requisicao, cancellationToken);
        resposta.EnsureSuccessStatusCode();

        var pagina = await resposta.Content.ReadFromJsonAsync<Pagina<ProdutoJson>>(cancellationToken);
        return pagina?.Itens.Select(p => new ProdutoResumo(p.Nome, p.NomeCategoria, p.Preco, p.QuantidadeEmEstoque)).ToList() ?? [];
    }

    private record ProdutoJson(string Nome, string NomeCategoria, decimal Preco, int QuantidadeEmEstoque);
}

public class VendasClient(HttpClient httpClient, IHttpContextAccessor httpContextAccessor)
    : ClienteComTokenDoUsuario(httpClient, httpContextAccessor), IVendasClient
{
    public async Task<IReadOnlyList<VendaResumo>> ListarVendasRecentesAsync(CancellationToken cancellationToken)
    {
        using var requisicao = CriarGet("api/v1/vendas?pagina=1&tamanhoPagina=100&direcaoOrdenacao=Desc");
        using var resposta = await HttpClient.SendAsync(requisicao, cancellationToken);
        resposta.EnsureSuccessStatusCode();

        var pagina = await resposta.Content.ReadFromJsonAsync<Pagina<VendaJson>>(cancellationToken);
        return pagina?.Itens.Select(v => new VendaResumo(v.Id, v.Numero, v.Status, v.CriadoEm, v.Total, v.MotivoCancelamento)).ToList() ?? [];
    }

    public async Task<VendaDetalhada?> ObterVendaAsync(Guid id, CancellationToken cancellationToken)
    {
        using var requisicao = CriarGet($"api/v1/vendas/{id}");
        using var resposta = await HttpClient.SendAsync(requisicao, cancellationToken);

        if (resposta.StatusCode == HttpStatusCode.NotFound)
            return null;

        resposta.EnsureSuccessStatusCode();

        var v = await resposta.Content.ReadFromJsonAsync<VendaDetalhesJson>(cancellationToken);
        return v is null ? null : new VendaDetalhada(v.Numero, v.Status, v.CriadoEm, v.Total, v.MotivoCancelamento, v.DetalheCancelamento,
            v.Itens.Select(i => new ItemVendaResumo(i.NomeProduto, i.Quantidade, i.PrecoUnitario, i.Subtotal)).ToList());
    }

    private record VendaJson(Guid Id, int Numero, string Status, DateTime CriadoEm, decimal Total, string? MotivoCancelamento);

    private record ItemJson(string NomeProduto, int Quantidade, decimal PrecoUnitario, decimal Subtotal);

    private record VendaDetalhesJson(int Numero, string Status, DateTime CriadoEm, decimal Total,
        string? MotivoCancelamento, string? DetalheCancelamento, IReadOnlyList<ItemJson> Itens);
}

internal record Pagina<T>(IReadOnlyList<T> Itens);
