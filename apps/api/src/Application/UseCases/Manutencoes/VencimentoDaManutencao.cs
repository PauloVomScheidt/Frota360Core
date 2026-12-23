using Frota360.Domain.Entities;

namespace Frota360.Application.UseCases.Manutencoes
{
    public static class VencimentoDaManutencao
    {
        /// <summary>
        /// RN24: o intervalo cadastrado no tipo diz o que o agendamento precisa informar. Espelhada em
        /// <c>vencimentoExigido</c> (<c>apps/web/src/lib/vencimento.ts</c>).
        /// </summary>
        public static void Exigir(TipoManutencao? tipo, int? quilometragemPrevista, DateTime? dataPrevista)
        {
            if (quilometragemPrevista is null && dataPrevista is null)
                throw new InvalidOperationException("Informe a quilometragem prevista, o prazo ou os dois.");

            if (tipo?.IntervaloKm is not null && quilometragemPrevista is null)
                throw new InvalidOperationException($"O tipo \"{tipo.Nome}\" vence por quilometragem: informe a quilometragem prevista.");

            if (tipo?.IntervaloMeses is not null && dataPrevista is null)
                throw new InvalidOperationException($"O tipo \"{tipo.Nome}\" vence por tempo: informe o prazo.");
        }

        public static string MensagemDeDuplicada(TipoManutencao? tipo, int? quilometragemPrevista)
            => $"Já existe manutenção pendente de \"{tipo?.Nome}\" para este veículo"
               + (quilometragemPrevista is int km ? $" em {km} km." : ". Edite a que já está agendada.");

        public static string Descrever(Manutencao manutencao)
            => manutencao.QuilometragemPrevista is int km ? $"aos {km} km" : $"até {manutencao.DataPrevista:dd/MM/yyyy}";
    }
}
