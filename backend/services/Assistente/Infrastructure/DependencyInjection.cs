using System.Net.Http.Headers;
using GestaoRestaurante.Assistente.Application.Abstractions.Services;
using GestaoRestaurante.Assistente.Infrastructure.IA;
using GestaoRestaurante.Assistente.Infrastructure.Integracoes;
using GestaoRestaurante.Core.Tempo;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace GestaoRestaurante.Assistente.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddHttpContextAccessor();
        services.AddRelogio();

        services.AddHttpClient<IFerramentasExternas, FerramentasEstoqueMcp>(client =>
        {
            client.BaseAddress = UrlObrigatoria(configuration, "ApiEstoqueMcp:Url");
            client.Timeout = TimeSpan.FromSeconds(10);
        });
        services.AddHttpClient<IVendasClient, VendasClient>(client =>
            client.BaseAddress = UrlObrigatoria(configuration, "ApiVendas:Url"));

        var assistente = configuration.GetSection(AssistenteSettings.Secao).Get<AssistenteSettings>() ?? new AssistenteSettings();

        if (string.Equals(assistente.Provedor, "Groq", StringComparison.OrdinalIgnoreCase))
        {
            var groq = configuration.GetSection(GroqSettings.Secao).Get<GroqSettings>() ?? new GroqSettings();

            if (string.IsNullOrWhiteSpace(groq.ChaveApi))
                throw new InvalidOperationException("Assistente:Provedor é Groq, mas Groq:ChaveApi está vazio (coloque no user-secrets ou nas App Settings).");

            groq.ChaveApi = groq.ChaveApi.Trim();

            services.AddSingleton(groq);

            services.AddHttpClient<IAssistenteIA, AssistenteIAGroq>(client =>
            {
                client.BaseAddress = new Uri(groq.Url.TrimEnd('/') + "/");
                client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", groq.ChaveApi);
                client.Timeout = TimeSpan.FromSeconds(30);
            });
        }
        else
        {
            services.AddSingleton<IAssistenteIA, AssistenteIAFalso>();
        }

        return services;
    }

    private static Uri UrlObrigatoria(IConfiguration configuration, string chave)
    {
        var url = configuration[chave] ?? throw new InvalidOperationException($"A configuração '{chave}' não foi informada.");
        return new Uri(url.TrimEnd('/') + "/");
    }
}
