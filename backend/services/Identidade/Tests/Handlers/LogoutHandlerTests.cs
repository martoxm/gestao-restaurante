using Microsoft.EntityFrameworkCore;
using GestaoRestaurante.Core.Application.Exceptions;
using GestaoRestaurante.Identidade.Application.UseCases.Auth;
using GestaoRestaurante.Identidade.Tests.Common;

namespace GestaoRestaurante.Identidade.Tests.Handlers;

public class LogoutHandlerTests
{
    private readonly TestDbContext _context = TestDbContextFactory.Create();
    private readonly FakeIdentityService _identityService = new();
    private readonly FakeGeradorRefreshToken _gerador = new();
    private readonly FakeRelogio _relogio = new();
    private readonly EmissorSessao _emissor;
    private readonly LogoutHandler _handler;
    private readonly RenovarTokenHandler _renovar;

    public LogoutHandlerTests()
    {
        var repository = new FakeRefreshTokenRepository(_context);
        _emissor = new EmissorSessao(new FakeRestauranteRepository(_context), _identityService, new FakeJwtTokenGenerator(), _gerador, repository, _relogio);
        _handler = new LogoutHandler(repository, _gerador, _context);
        _renovar = new RenovarTokenHandler(repository, _gerador, _identityService, _emissor, _context, _relogio);
    }

    private async Task<string> LogarAsync()
    {
        var usuarioId = await _identityService.CriarUsuarioAsync("Ana", "ana@teste.com", "senha123", Guid.NewGuid(), "Funcionario", true, CancellationToken.None);
        var resposta = await _emissor.EmitirAsync(_identityService.Usuarios[usuarioId], CancellationToken.None);
        await _context.SaveChangesAsync();
        _context.ChangeTracker.Clear();
        return resposta.RefreshToken;
    }

    [Fact]
    public async Task Handle_ComTokenValido_DeveApagarOTokenEImpedirRenovar()
    {
        var refreshToken = await LogarAsync();

        await _handler.Handle(new LogoutCommand(refreshToken), CancellationToken.None);
        _context.ChangeTracker.Clear();

        Assert.False(await _context.RefreshTokens.AnyAsync());
        await Assert.ThrowsAsync<SessaoInvalidaException>(
            () => _renovar.Handle(new RenovarTokenCommand(refreshToken), CancellationToken.None));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("inventado")]
    public async Task Handle_SemTokenOuComTokenDesconhecido_NaoDeveFalhar(string? refreshToken)
    {
        await LogarAsync();

        await _handler.Handle(new LogoutCommand(refreshToken), CancellationToken.None);

        Assert.Equal(1, await _context.RefreshTokens.CountAsync());
    }
}
