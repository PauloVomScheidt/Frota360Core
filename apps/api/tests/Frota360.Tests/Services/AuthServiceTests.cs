using Frota360.Application.Common;
using Frota360.Application.DTOs.Usuario.Request;
using Frota360.Application.Interfaces;
using Frota360.Application.Services;
using Frota360.Domain.Common;
using Frota360.Domain.Entities;
using Frota360.Domain.Interfaces.Repositories;
using Frota360.Domain.Interfaces.Services;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using System.Security.Cryptography;
using System.Text;

namespace Frota360.Tests.Services
{
    public class AuthServiceTests
    {
        private readonly IUsuarioRepository _repository = Substitute.For<IUsuarioRepository>();
        private readonly IEmpresaRepository _empresaRepository = Substitute.For<IEmpresaRepository>();
        private readonly ITokenService _tokenService = Substitute.For<ITokenService>();
        private readonly IEmailService _emailService = Substitute.For<IEmailService>();
        private readonly IAuditoriaService _auditoria = Substitute.For<IAuditoriaService>();

        private AuthService CriarServico() =>
            new(_repository, _empresaRepository, _tokenService, _emailService, _auditoria,
                new FrontendSettings("http://localhost:5173"), NullLogger<AuthService>.Instance);

        private static Usuario UsuarioComSenha(string senha, bool ativo = true) => new()
        {
            Id = 5,
            Nome = "Ana",
            Email = "ana@email.com",
            Ativo = ativo,
            SenhaHash = BCrypt.Net.BCrypt.HashPassword(senha),
            RefreshTokenHash = "hash-antigo"
        };

        private static AlterarSenhaRequest TrocaDeSenha(string atual) => new()
        {
            SenhaAtual = atual,
            NovaSenha = "NovaSenha456",
            ConfirmacaoSenha = "NovaSenha456"
        };

        [Fact]
        public async Task AlterarSenha_ComSenhaAtualCorreta_DeveGravarNovoHashRotacionarSessaoEAuditar()
        {
            var usuario = UsuarioComSenha("SenhaForte123");
            _repository.GetByIdAsync(5).Returns(usuario);
            _tokenService.GerarToken(usuario).Returns("token-novo");
            _tokenService.GerarRefreshToken().Returns("refresh-novo");

            var resposta = await CriarServico().AlterarSenhaAsync(5, TrocaDeSenha("SenhaForte123"));

            Assert.Equal("refresh-novo", resposta!.RefreshToken);
            Assert.True(BCrypt.Net.BCrypt.Verify("NovaSenha456", usuario.SenhaHash));
            Assert.Equal(HashDe("refresh-novo"), usuario.RefreshTokenHash);
            await _auditoria.Received(1).RegistrarAsync(EntidadesAuditadas.Usuario, AcoesAuditoria.Atualizou, 5,
                "Alterou a própria senha", Arg.Any<IEnumerable<AlteracaoCampo>?>());
        }

        [Fact]
        public async Task AlterarSenha_ComSenhaAtualErrada_DeveLancarSemGravar()
        {
            var usuario = UsuarioComSenha("SenhaForte123");
            var hashOriginal = usuario.SenhaHash;
            _repository.GetByIdAsync(5).Returns(usuario);

            var erro = await Assert.ThrowsAsync<InvalidOperationException>(
                () => CriarServico().AlterarSenhaAsync(5, TrocaDeSenha("Errada999")));

            Assert.Equal("A senha atual está incorreta.", erro.Message);
            Assert.Equal(hashOriginal, usuario.SenhaHash);
            await _repository.DidNotReceiveWithAnyArgs().UpdateAsync(default!);
            await _auditoria.DidNotReceiveWithAnyArgs().RegistrarAsync(default!, default!, default, default!);
        }

        [Fact]
        public async Task AlterarSenha_UsuarioInexistenteOuDesativado_DeveRetornarNull()
        {
            _repository.GetByIdAsync(5).Returns(UsuarioComSenha("SenhaForte123", ativo: false));

            Assert.Null(await CriarServico().AlterarSenhaAsync(5, TrocaDeSenha("SenhaForte123")));
            Assert.Null(await CriarServico().AlterarSenhaAsync(9, TrocaDeSenha("SenhaForte123")));
            await _repository.DidNotReceiveWithAnyArgs().UpdateAsync(default!);
        }

        private static string HashDe(string refreshToken) =>
            Convert.ToBase64String(SHA256.HashData(Encoding.UTF8.GetBytes(refreshToken)));

        [Fact]
        public async Task Login_ComCredenciaisValidas_DeveRetornarToken()
        {
            var usuario = new Usuario
            {
                Id = 1,
                Nome = "Ana",
                Email = "ana@email.com",
                SenhaHash = BCrypt.Net.BCrypt.HashPassword("SenhaForte123")
            };
            _repository.GetByEmailAsync("ana@email.com").Returns(usuario);
            _tokenService.GerarToken(usuario).Returns("token-jwt");
            _tokenService.GerarRefreshToken().Returns("refresh-token");

            var service = CriarServico();

            var resposta = await service.LoginAsync(
                new LoginRequest { Email = "ana@email.com", Senha = "SenhaForte123" });

            Assert.NotNull(resposta);
            Assert.Equal("token-jwt", resposta!.Token);
            Assert.Equal("refresh-token", resposta.RefreshToken);
            // Apenas o hash do refresh token deve ser persistido
            await _repository.Received(1).UpdateAsync(Arg.Is<Usuario>(u =>
                u.RefreshTokenHash == HashDe("refresh-token") &&
                u.RefreshTokenExpiraEm > DateTime.Now));
        }

        [Fact]
        public async Task Login_DeveDevolverONomeDaEmpresaDoUsuario()
        {
            var usuario = new Usuario
            {
                Id = 1,
                EmpresaId = 7,
                Nome = "Ana",
                Email = "ana@email.com",
                SenhaHash = BCrypt.Net.BCrypt.HashPassword("SenhaForte123")
            };
            _repository.GetByEmailAsync("ana@email.com").Returns(usuario);
            _empresaRepository.GetByIdAsync(7).Returns(new Empresa { Id = 7, Nome = "Transportadora Sul" });

            var resposta = await CriarServico().LoginAsync(
                new LoginRequest { Email = "ana@email.com", Senha = "SenhaForte123" });

            Assert.Equal("Transportadora Sul", resposta!.NomeEmpresa);
        }

        [Fact]
        public async Task Refresh_DeveDevolverONomeDaEmpresaDoUsuario()
        {
            var usuario = new Usuario
            {
                Id = 1,
                EmpresaId = 7,
                Ativo = true,
                RefreshTokenHash = HashDe("refresh-atual"),
                RefreshTokenExpiraEm = DateTime.Now.AddDays(1)
            };
            _repository.GetByRefreshTokenHashAsync(HashDe("refresh-atual")).Returns(usuario);
            _empresaRepository.GetByIdAsync(7).Returns(new Empresa { Id = 7, Nome = "Transportadora Sul" });

            var resposta = await CriarServico().RefreshAsync(new RefreshTokenRequest { RefreshToken = "refresh-atual" });

            Assert.Equal("Transportadora Sul", resposta!.NomeEmpresa);
        }

        [Fact]
        public async Task Login_UsuarioInexistente_DeveRetornarNull()
        {
            _repository.GetByEmailAsync(Arg.Any<string>()).Returns((Usuario?)null);

            var service = CriarServico();

            var resposta = await service.LoginAsync(
                new LoginRequest { Email = "naoexiste@email.com", Senha = "qualquer" });

            Assert.Null(resposta);
            _tokenService.DidNotReceive().GerarToken(Arg.Any<Usuario>());
        }

        [Fact]
        public async Task Login_SenhaIncorreta_DeveRetornarNull()
        {
            var usuario = new Usuario
            {
                Email = "ana@email.com",
                SenhaHash = BCrypt.Net.BCrypt.HashPassword("SenhaCorreta")
            };
            _repository.GetByEmailAsync("ana@email.com").Returns(usuario);

            var service = CriarServico();

            var resposta = await service.LoginAsync(
                new LoginRequest { Email = "ana@email.com", Senha = "SenhaErrada" });

            Assert.Null(resposta);
            _tokenService.DidNotReceive().GerarToken(Arg.Any<Usuario>());
        }

        [Fact]
        public async Task Login_UsuarioDesativado_DeveRetornarNull()
        {
            var usuario = new Usuario
            {
                Id = 1,
                Email = "ana@email.com",
                SenhaHash = BCrypt.Net.BCrypt.HashPassword("SenhaForte123"),
                Ativo = false
            };
            _repository.GetByEmailAsync("ana@email.com").Returns(usuario);

            var service = CriarServico();

            var resposta = await service.LoginAsync(
                new LoginRequest { Email = "ana@email.com", Senha = "SenhaForte123" });

            Assert.Null(resposta);
            _tokenService.DidNotReceive().GerarToken(Arg.Any<Usuario>());
        }

        [Fact]
        public async Task Refresh_UsuarioDesativado_DeveRetornarNull()
        {
            var usuario = new Usuario
            {
                Id = 1,
                RefreshTokenHash = HashDe("refresh-token"),
                RefreshTokenExpiraEm = DateTime.Now.AddDays(1),
                Ativo = false
            };
            _repository.GetByRefreshTokenHashAsync(HashDe("refresh-token")).Returns(usuario);

            var service = CriarServico();

            var resposta = await service.RefreshAsync(
                new RefreshTokenRequest { RefreshToken = "refresh-token" });

            Assert.Null(resposta);
            _tokenService.DidNotReceive().GerarToken(Arg.Any<Usuario>());
        }

        [Fact]
        public async Task Refresh_ComTokenValido_DeveRotacionarERetornarNovoPar()
        {
            var usuario = new Usuario
            {
                Id = 1,
                Nome = "Ana",
                Email = "ana@email.com",
                RefreshTokenHash = HashDe("refresh-antigo"),
                RefreshTokenExpiraEm = DateTime.Now.AddDays(1)
            };
            _repository.GetByRefreshTokenHashAsync(HashDe("refresh-antigo")).Returns(usuario);
            _tokenService.GerarToken(usuario).Returns("token-novo");
            _tokenService.GerarRefreshToken().Returns("refresh-novo");

            var service = CriarServico();

            var resposta = await service.RefreshAsync(
                new RefreshTokenRequest { RefreshToken = "refresh-antigo" });

            Assert.NotNull(resposta);
            Assert.Equal("token-novo", resposta!.Token);
            Assert.Equal("refresh-novo", resposta.RefreshToken);
            // Rotação: o hash antigo deve ser substituído pelo novo
            await _repository.Received(1).UpdateAsync(Arg.Is<Usuario>(u =>
                u.RefreshTokenHash == HashDe("refresh-novo")));
        }

        [Fact]
        public async Task Refresh_ComTokenDesconhecido_DeveRetornarNull()
        {
            _repository.GetByRefreshTokenHashAsync(Arg.Any<string>()).Returns((Usuario?)null);

            var service = CriarServico();

            var resposta = await service.RefreshAsync(
                new RefreshTokenRequest { RefreshToken = "nao-existe" });

            Assert.Null(resposta);
            _tokenService.DidNotReceive().GerarToken(Arg.Any<Usuario>());
        }

        [Fact]
        public async Task Refresh_ComTokenExpirado_DeveRetornarNull()
        {
            var usuario = new Usuario
            {
                Id = 1,
                RefreshTokenHash = HashDe("refresh-expirado"),
                RefreshTokenExpiraEm = DateTime.Now.AddMinutes(-1)
            };
            _repository.GetByRefreshTokenHashAsync(HashDe("refresh-expirado")).Returns(usuario);

            var service = CriarServico();

            var resposta = await service.RefreshAsync(
                new RefreshTokenRequest { RefreshToken = "refresh-expirado" });

            Assert.Null(resposta);
            _tokenService.DidNotReceive().GerarToken(Arg.Any<Usuario>());
            await _repository.DidNotReceive().UpdateAsync(Arg.Any<Usuario>());
        }

        [Fact]
        public async Task EsqueciSenha_UsuarioExistente_DevePersistirHashEEnviarEmailComLink()
        {
            var usuario = new Usuario { Id = 1, Email = "ana@email.com", Ativo = true };
            _repository.GetByEmailAsync("ana@email.com").Returns(usuario);
            _tokenService.GerarRefreshToken().Returns("token-reset");

            var service = CriarServico();

            await service.EsqueciSenhaAsync(new EsqueciSenhaRequest { Email = "ana@email.com" });

            await _repository.Received(1).UpdateAsync(Arg.Is<Usuario>(u =>
                u.ResetSenhaTokenHash == HashDe("token-reset") &&
                u.ResetSenhaExpiraEm > DateTime.Now));
            await _emailService.Received(1).EnviarAsync("ana@email.com",
                Arg.Any<string>(), Arg.Is<CorpoDeEmail>(c => c.Html.Contains("token-reset") && c.Texto.Contains("token-reset")));
        }

        [Fact]
        public async Task EsqueciSenha_FalhaNoEnvio_NaoDeveLancar()
        {
            _repository.GetByEmailAsync("ana@email.com").Returns(new Usuario { Id = 1, Email = "ana@email.com", Ativo = true });
            _tokenService.GerarRefreshToken().Returns("token-reset");
            _emailService.EnviarAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CorpoDeEmail>())
                .Returns(Task.FromException(new InvalidOperationException("Não foi possível enviar o e-mail.")));

            await CriarServico().EsqueciSenhaAsync(new EsqueciSenhaRequest { Email = "ana@email.com" });

            await _emailService.Received(1).EnviarAsync("ana@email.com", Arg.Any<string>(), Arg.Any<CorpoDeEmail>());
        }

        [Fact]
        public async Task EsqueciSenha_EmailInexistente_NaoDeveEnviarNemLancar()
        {
            _repository.GetByEmailAsync(Arg.Any<string>()).Returns((Usuario?)null);

            var service = CriarServico();

            await service.EsqueciSenhaAsync(new EsqueciSenhaRequest { Email = "naoexiste@email.com" });

            await _emailService.DidNotReceive().EnviarAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CorpoDeEmail>());
            await _repository.DidNotReceive().UpdateAsync(Arg.Any<Usuario>());
        }

        [Fact]
        public async Task EsqueciSenha_UsuarioDesativado_NaoDeveEnviar()
        {
            var usuario = new Usuario { Id = 1, Email = "ana@email.com", Ativo = false };
            _repository.GetByEmailAsync("ana@email.com").Returns(usuario);

            var service = CriarServico();

            await service.EsqueciSenhaAsync(new EsqueciSenhaRequest { Email = "ana@email.com" });

            await _emailService.DidNotReceive().EnviarAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CorpoDeEmail>());
        }

        [Fact]
        public async Task RedefinirSenha_TokenValido_DeveTrocarSenhaLimparResetERevogarSessao()
        {
            var usuario = new Usuario
            {
                Id = 1,
                SenhaHash = BCrypt.Net.BCrypt.HashPassword("SenhaAntiga1"),
                ResetSenhaTokenHash = HashDe("token-reset"),
                ResetSenhaExpiraEm = DateTime.Now.AddMinutes(10),
                RefreshTokenHash = "sessao-ativa",
                RefreshTokenExpiraEm = DateTime.Now.AddDays(1)
            };
            _repository.GetByResetSenhaTokenHashAsync(HashDe("token-reset")).Returns(usuario);

            var service = CriarServico();

            var resultado = await service.RedefinirSenhaAsync(
                new RedefinirSenhaRequest { Token = "token-reset", NovaSenha = "SenhaNova1" });

            Assert.True(resultado);
            await _repository.Received(1).UpdateAsync(Arg.Is<Usuario>(u =>
                BCrypt.Net.BCrypt.Verify("SenhaNova1", u.SenhaHash) &&
                u.ResetSenhaTokenHash == null &&
                u.ResetSenhaExpiraEm == null &&
                u.RefreshTokenHash == null &&
                u.RefreshTokenExpiraEm == null));
        }

        [Fact]
        public async Task RedefinirSenha_TokenExpirado_DeveRetornarFalse()
        {
            var usuario = new Usuario
            {
                Id = 1,
                ResetSenhaTokenHash = HashDe("token-expirado"),
                ResetSenhaExpiraEm = DateTime.Now.AddMinutes(-1)
            };
            _repository.GetByResetSenhaTokenHashAsync(HashDe("token-expirado")).Returns(usuario);

            var service = CriarServico();

            var resultado = await service.RedefinirSenhaAsync(
                new RedefinirSenhaRequest { Token = "token-expirado", NovaSenha = "SenhaNova1" });

            Assert.False(resultado);
            await _repository.DidNotReceive().UpdateAsync(Arg.Any<Usuario>());
        }

        [Fact]
        public async Task RedefinirSenha_TokenDesconhecido_DeveRetornarFalse()
        {
            _repository.GetByResetSenhaTokenHashAsync(Arg.Any<string>()).Returns((Usuario?)null);

            var service = CriarServico();

            var resultado = await service.RedefinirSenhaAsync(
                new RedefinirSenhaRequest { Token = "nao-existe", NovaSenha = "SenhaNova1" });

            Assert.False(resultado);
        }

        [Fact]
        public async Task Logout_DeveRevogarRefreshToken()
        {
            var usuario = new Usuario
            {
                Id = 1,
                RefreshTokenHash = HashDe("refresh-token"),
                RefreshTokenExpiraEm = DateTime.Now.AddDays(1)
            };
            _repository.GetByIdAsync(1).Returns(usuario);

            var service = CriarServico();

            await service.LogoutAsync(1);

            await _repository.Received(1).UpdateAsync(Arg.Is<Usuario>(u =>
                u.RefreshTokenHash == null && u.RefreshTokenExpiraEm == null));
        }
    }
}
