using Frota360.Application.UseCases.Rotas;

namespace Frota360.Tests.UseCases.Rotas
{
    public class RegrasDeRotaTests
    {
        private static readonly DateTime Inicio = new(2026, 12, 10, 8, 0, 0);

        [Fact]
        public void ExigirFimDepoisDoInicio_ComFimAnterior_DeveRecusar()
        {
            Assert.Throws<InvalidOperationException>(() => RegrasDeRota.ExigirFimDepoisDoInicio(Inicio, Inicio.AddMinutes(-1)));
            Assert.Throws<InvalidOperationException>(() => RegrasDeRota.ExigirFimDepoisDoInicio(Inicio, Inicio.Date.AddDays(-1)));
        }

        [Fact]
        public void ExigirFimDepoisDoInicio_ComFimSemHoraNoMesmoDia_DeveAceitar()
        {
            RegrasDeRota.ExigirFimDepoisDoInicio(Inicio, Inicio.Date);
            RegrasDeRota.ExigirFimDepoisDoInicio(Inicio, Inicio);
        }
    }
}
