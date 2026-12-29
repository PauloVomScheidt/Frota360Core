using Frota360.Application.DTOs.Indicador.Request;

namespace Frota360.Application.UseCases.Indicadores
{
    public sealed record MesDoIndicador(DateTime Inicio)
    {
        public DateTime Fim => Inicio.AddMonths(1);
        public MesDoIndicador Anterior => new(Inicio.AddMonths(-1));

        public bool Contem(DateTime? data) => data >= Inicio && data < Fim;

        public static MesDoIndicador De(ConsultarIndicadorRequest request, DateTime hoje)
            => new(new DateTime(request.Ano ?? hoje.Year, request.Mes ?? hoje.Month, 1));
    }

    public static class Porcentagem
    {
        /// <summary>Uma casa. Sem total não há o que medir: nulo, nunca zero.</summary>
        public static decimal? Calcular(decimal parte, decimal total)
            => total <= 0 ? null : Math.Round(100m * parte / total, 1, MidpointRounding.AwayFromZero);
    }
}
