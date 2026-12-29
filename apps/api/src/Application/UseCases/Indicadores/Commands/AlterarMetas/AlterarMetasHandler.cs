using Frota360.Application.Abstractions.Messaging;
using Frota360.Application.Common;
using Frota360.Application.Interfaces;
using Frota360.Domain.Common;
using Frota360.Domain.Entities;
using Frota360.Domain.Interfaces.Repositories;

namespace Frota360.Application.UseCases.Indicadores.Commands.AlterarMetas
{
    public sealed class AlterarMetasHandler(IEmpresaRepository repository,
                                            ICurrentUserService currentUser,
                                            IAuditoriaService auditoria)
        : ICommandHandler<AlterarMetasCommand, bool>
    {
        public async Task<bool> HandleAsync(AlterarMetasCommand command, CancellationToken cancellationToken = default)
        {
            var empresa = await repository.GetByIdAsync(currentUser.EmpresaId)
                ?? throw new InvalidOperationException("Empresa não encontrada.");
            var atuais = empresa.Metas;
            var request = command.Data;

            var alteracoes = new AlteracoesBuilder()
                .Comparar("Manutenção no prazo (%)", atuais.ManutencaoNoPrazo, request.ManutencaoNoPrazo)
                .Comparar("Km sem rota (%)", atuais.KmSemRota, request.KmSemRota)
                .Comparar("Preço do combustível (%)", atuais.PrecoDoCombustivel, request.PrecoDoCombustivel)
                .Comparar("Uso da frota (%)", atuais.UsoDaFrota, request.UsoDaFrota)
                .Comparar("Custo por km (%)", atuais.CustoPorKm, request.CustoPorKm)
                .Construir();

            if (alteracoes is null)
                return true;

            await repository.AlterarMetasAsync(empresa.Id, new MetasDosIndicadores
            {
                ManutencaoNoPrazo = request.ManutencaoNoPrazo,
                KmSemRota = request.KmSemRota,
                PrecoDoCombustivel = request.PrecoDoCombustivel,
                UsoDaFrota = request.UsoDaFrota,
                CustoPorKm = request.CustoPorKm
            });

            await auditoria.RegistrarAsync(EntidadesAuditadas.Empresa, AcoesAuditoria.Atualizou, empresa.Id,
                "Alterou as metas dos indicadores", alteracoes);

            return true;
        }
    }
}
