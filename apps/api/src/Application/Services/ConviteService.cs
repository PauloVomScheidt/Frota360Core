using Frota360.Application.Common;
using Frota360.Application.DTOs.Convite.Request;
using Frota360.Application.DTOs.Convite.Response;
using Frota360.Application.DTOs.Usuario.Response;
using Frota360.Application.Interfaces;
using Frota360.Domain.Common;
using Frota360.Domain.Entities;
using Frota360.Domain.Interfaces.Repositories;
using Frota360.Domain.Interfaces.Services;
using Microsoft.Extensions.Logging;

namespace Frota360.Application.Services
{
    public class ConviteService(IConviteRepository conviteRepository,
                                IUsuarioRepository usuarioRepository,
                                IEmpresaRepository empresaRepository,
                                ITokenService tokenService,
                                IEmailService emailService,
                                ICurrentUserService currentUser,
                                IAuditoriaService auditoria,
                                FrontendSettings frontendSettings,
                                ILogger<ConviteService> logger) : IConviteService
    {
        private static readonly TimeSpan ValidadeConvite = TimeSpan.FromDays(7);
        private static readonly TimeSpan RefreshTokenValidade = TimeSpan.FromDays(7);

        public Task<ConviteCriadoResponse> CriarAsync(CriarConviteRequest request)
            => CriarParaEmpresaAsync(currentUser.EmpresaId, currentUser.UsuarioId, request.Email, request.Role);

        public async Task<ConviteCriadoResponse> CriarParaEmpresaAsync(int empresaId, int? criadoPorUsuarioId, string email, string role, string? nome = null)
        {
            // Único ponto em que um e-mail entra no sistema: o convite. O Usuario nasce em
            // AceitarAsync copiando convite.Email, então normalizar aqui cobre os dois.
            email = EmailNormalizado.De(email);

            if (await usuarioRepository.ExisteEmailAsync(email))
                throw new InvalidOperationException("Já existe um usuário com este e-mail.");

            // Reenvio: convites pendentes anteriores para o mesmo e-mail são invalidados
            foreach (var pendente in await conviteRepository.GetPendentesByEmailAsync(email, empresaId))
                await conviteRepository.DeleteAsync(pendente);

            var token = tokenService.GerarRefreshToken();

            var convite = await conviteRepository.AddAsync(new Convite
            {
                EmpresaId = empresaId,
                Email = email,
                Nome = nome,
                Role = role,
                TokenHash = TokenHelper.Hash(token),
                ExpiraEm = DateTime.Now.Add(ValidadeConvite),
                CriadoPorUsuarioId = criadoPorUsuarioId,
                DataInclusao = DateTime.Now
            });

            var link = MontarLink(token);

            try
            {
                await emailService.EnviarAsync(email, "Convite para o Frota360", CorpoDoConvite(role, link));
            }
            catch
            {
                // Sem o e-mail ninguém recebe o link: o convite ficaria "Pendente" para uma pessoa que nunca foi avisada.
                await conviteRepository.DeleteAsync(convite);
                throw;
            }

            LogConviteCriadoParaComoNaEmpresa(logger, email, role, empresaId);

            // O backoffice também passa por aqui, sem sessão (criadoPorUsuarioId nulo): ali
            // não há ator para registrar, e o provisionamento fica só no Serilog.
            if (criadoPorUsuarioId is not null)
                await auditoria.RegistrarAsync(EntidadesAuditadas.Convite, AcoesAuditoria.Criou, convite.Id,
                    $"Convidou {email} como {role}");

            return new ConviteCriadoResponse
            {
                Id = convite.Id,
                Email = convite.Email,
                Nome = convite.Nome,
                Role = convite.Role,
                ExpiraEm = convite.ExpiraEm,
                DataInclusao = convite.DataInclusao,
                LinkConvite = link
            };
        }


        public async Task<ConviteConsultadoResponse?> ConsultarAsync(ConsultarConviteRequest request)
        {
            var convite = await BuscarConviteValidoAsync(request.Token);

            if (convite is null)
            {
                LogConsultaDeConviteInvalidoUtilizadoOuExpirado(logger);
                return null;
            }

            return new ConviteConsultadoResponse
            {
                NomeEmpresa = (await empresaRepository.GetByIdAsync(convite.EmpresaId))?.Nome ?? string.Empty,
                Email = convite.Email,
                Nome = convite.Nome,
                Role = convite.Role,
                ExpiraEm = convite.ExpiraEm
            };
        }

        public async Task<AuthResponse?> AceitarAsync(AceitarConviteRequest request)
        {
            var convite = await BuscarConviteValidoAsync(request.Token);

            if (convite is null)
            {
                LogTentativaDeAceiteDeConviteInvalidoUtilizado(logger);
                return null;
            }

            if (await usuarioRepository.ExisteEmailAsync(convite.Email))
                throw new InvalidOperationException("Já existe um usuário com este e-mail.");

            var refreshToken = tokenService.GerarRefreshToken();

            var usuario = await usuarioRepository.AddAsync(new Usuario
            {
                EmpresaId = convite.EmpresaId,
                Nome = request.Nome,
                Email = convite.Email,
                SenhaHash = BCrypt.Net.BCrypt.HashPassword(request.Senha),
                Role = convite.Role,
                // Dados pessoais são opcionais: quem não informou fica com nulo.
                CPF = string.IsNullOrWhiteSpace(request.CPF) ? null : request.CPF,
                DataNascimento = request.DataNascimento,
                Ativo = true,
                RefreshTokenHash = TokenHelper.Hash(refreshToken),
                RefreshTokenExpiraEm = DateTime.Now.Add(RefreshTokenValidade),
                DataInclusao = DateTime.Now
            });

            convite.UtilizadoEm = DateTime.Now;
            await conviteRepository.UpdateAsync(convite);

            LogConviteAceito(logger, usuario.Id, usuario.EmpresaId, usuario.Role);

            // Único evento da trilha em que o ator é também o objeto — e o único sem sessão:
            // o aceite é anônimo, e o usuário que age acabou de nascer nesta operação.
            await auditoria.RegistrarComoAsync(usuario.EmpresaId, usuario,
                EntidadesAuditadas.Convite, AcoesAuditoria.Aceitou, convite.Id,
                $"Aceitou o convite e criou a conta {usuario.Email} como {usuario.Role}");

            return new AuthResponse
            {
                Token = tokenService.GerarToken(usuario),
                RefreshToken = refreshToken,
                Nome = usuario.Nome,
                Email = usuario.Email,
                Role = usuario.Role,
                NomeEmpresa = (await empresaRepository.GetByIdAsync(usuario.EmpresaId))?.Nome ?? string.Empty
            };
        }

        private async Task<Convite?> BuscarConviteValidoAsync(string token)
        {
            var convite = await conviteRepository.GetByTokenHashAsync(TokenHelper.Hash(token));
            return convite is null || convite.UtilizadoEm is not null || convite.ExpiraEm < DateTime.Now ? null : convite;
        }

        public async Task<IEnumerable<ConviteResponse>> ListarAsync()
        {
            var convites = await conviteRepository.GetAllAsync(currentUser.EmpresaId);

            return convites.Select(c => new ConviteResponse
            {
                Id = c.Id,
                Email = c.Email,
                Nome = c.Nome,
                Role = c.Role,
                ExpiraEm = c.ExpiraEm,
                UtilizadoEm = c.UtilizadoEm,
                DataInclusao = c.DataInclusao
            });
        }

        public async Task<bool> CancelarAsync(int id)
        {
            var convite = await conviteRepository.GetByIdAsync(id, currentUser.EmpresaId);

            if (convite is null)
                return false;

            if (convite.UtilizadoEm is not null)
                throw new InvalidOperationException("Convite já utilizado não pode ser cancelado.");

            await conviteRepository.DeleteAsync(convite);

            LogConviteCancelado(logger, id);

            await auditoria.RegistrarAsync(EntidadesAuditadas.Convite, AcoesAuditoria.Cancelou, id,
                $"Cancelou o convite de {convite.Email} ({convite.Role})");

            return true;
        }

        private string MontarLink(string token)
            => $"{frontendSettings.BaseUrl.TrimEnd('/')}/convite?token={Uri.EscapeDataString(token)}";

        private static CorpoDeEmail CorpoDoConvite(string role, string link) => CorpoDeEmail.ComLink(
            chamada: $"Você foi convidado(a) para acessar o Frota360 com o perfil {role}.",
            acao: "Criar sua conta (link válido por 7 dias)",
            link: link,
            aviso: "Se você não esperava este convite, ignore este e-mail.");

        private static readonly Action<ILogger, string, string, int, Exception?> _logConviteCriadoParaComoNaEmpresa =
            LoggerMessage.Define<string, string, int>(LogLevel.Information, default, "Convite criado para {Email} como {Role} na empresa {EmpresaId}");
        private static void LogConviteCriadoParaComoNaEmpresa(ILogger logger, string email, string role, int empresaId) => _logConviteCriadoParaComoNaEmpresa(logger, email, role, empresaId, null);

        private static readonly Action<ILogger, Exception?> _logConsultaDeConviteInvalidoUtilizadoOuExpirado =
            LoggerMessage.Define(LogLevel.Warning, default, "Consulta de convite inválido, utilizado ou expirado");
        private static void LogConsultaDeConviteInvalidoUtilizadoOuExpirado(ILogger logger) => _logConsultaDeConviteInvalidoUtilizadoOuExpirado(logger, null);

        private static readonly Action<ILogger, Exception?> _logTentativaDeAceiteDeConviteInvalidoUtilizado =
            LoggerMessage.Define(LogLevel.Warning, default, "Tentativa de aceite de convite inválido, utilizado ou expirado");
        private static void LogTentativaDeAceiteDeConviteInvalidoUtilizado(ILogger logger) => _logTentativaDeAceiteDeConviteInvalidoUtilizado(logger, null);

        private static readonly Action<ILogger, int, int, string, Exception?> _logConviteAceito =
            LoggerMessage.Define<int, int, string>(LogLevel.Information, default, "Convite aceito. Usuário {Id} criado na empresa {EmpresaId} como {Role}");
        private static void LogConviteAceito(ILogger logger, int id, int empresaId, string role) => _logConviteAceito(logger, id, empresaId, role, null);

        private static readonly Action<ILogger, int, Exception?> _logConviteCancelado =
            LoggerMessage.Define<int>(LogLevel.Information, default, "Convite {Id} cancelado");
        private static void LogConviteCancelado(ILogger logger, int id) => _logConviteCancelado(logger, id, null);
    }
}
