using Frota360.Application.DTOs.Manutencao.Response;
using Frota360.Application.Services;
using Frota360.Application.UseCases.Manutencoes;
using Frota360.Domain.Entities;

namespace Frota360.Tests.Services
{
    public class EmailDoResumoSemanalTests
    {
        private static ManutencaoResponse Urgente(int? km = 300, int? dias = null, bool atrasada = false) => new()
        {
            VeiculoPlaca = "ABC1D23",
            VeiculoNome = "Strada",
            TipoManutencaoNome = "Troca de óleo",
            Status = "Pendente",
            KmRestantes = km,
            DiasRestantes = dias,
            DataPrevista = new DateTime(2026, 12, 20),
            Atrasada = atrasada
        };

        [Theory]
        [InlineData(1, 0, "Frota360: 1 manutenção atrasada")]
        [InlineData(2, 4, "Frota360: 2 manutenções atrasadas e 4 vencendo")]
        [InlineData(0, 1, "Frota360: 1 manutenção vencendo")]
        [InlineData(0, 3, "Frota360: 3 manutenções vencendo")]
        public void Assunto_DeveDizerAsContagens(int atrasadas, int vencendo, string esperado)
            => Assert.Equal(esperado, EmailDoResumoSemanal.Assunto(new() { Atrasadas = atrasadas, Vencendo = vencendo }));

        [Theory]
        [InlineData(-1320, null, true, "1.320 km em atraso")]
        [InlineData(0, null, true, "chegou ao km previsto")]
        [InlineData(300, -3, true, "prazo venceu em 20/12/2026")]
        [InlineData(null, -3, true, "prazo venceu em 20/12/2026")]
        [InlineData(300, null, false, "faltam 300 km")]
        [InlineData(100, 12, false, "faltam 100 km")]
        [InlineData(8000, 12, false, "vence em 12 dias")]
        [InlineData(null, 1, false, "vence amanhã")]
        public void DescreverPrazo_DeveFalarOMesmoQueATela(int? km, int? dias, bool atrasada, string esperado)
            => Assert.Equal(esperado, Urgente(km, dias, atrasada).DescreverPrazo());

        [Fact]
        public void Corpo_DeveListarAsUrgentesEApontarParaOPainel()
        {
            var resumo = new ResumoManutencoesResponse { Atrasadas = 1, Vencendo = 11, Urgentes = [Urgente(-50, null, true)] };

            var corpo = EmailDoResumoSemanal.Corpo(new Usuario { Nome = "Ana" }, new Empresa { Nome = "Sul" }, resumo, "https://app.teste/");

            Assert.All([corpo.Html, corpo.Texto], versao =>
            {
                Assert.Contains("ABC1D23", versao);
                Assert.Contains("50 km em atraso", versao);
                Assert.Contains("E mais 11 na fila", versao);
                Assert.Contains("https://app.teste/manutencoes", versao);
                Assert.Contains("https://app.teste/perfil", versao);
            });
        }

        [Fact]
        public void Corpo_DeveEscaparOQueOUsuarioDigitou()
        {
            var item = Urgente();
            item.VeiculoNome = item.TipoManutencaoNome = "<img src=x>";

            var corpo = EmailDoResumoSemanal.Corpo(new Usuario { Nome = "<b>Ana" }, new Empresa { Nome = "<a href=x>" },
                new() { Vencendo = 1, Urgentes = [item] }, "https://app.teste");

            Assert.DoesNotContain("<img", corpo.Html);
            Assert.DoesNotContain("<b>", corpo.Html);
            Assert.DoesNotContain("<a href=x>", corpo.Html);
        }
    }
}
