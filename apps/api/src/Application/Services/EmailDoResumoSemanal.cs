using System.Net;
using Frota360.Application.DTOs.Manutencao.Response;
using Frota360.Application.UseCases.Manutencoes;
using Frota360.Domain.Common;
using Frota360.Domain.Entities;

namespace Frota360.Application.Services
{
    /// <summary>Nem custo nem nome de motorista entram aqui: o conteúdo passa pelo Resend, fora do Brasil.</summary>
    public static class EmailDoResumoSemanal
    {
        public static string Assunto(ResumoManutencoesResponse resumo) => $"Frota360: {Contagem(resumo)}";

        public static CorpoDeEmail Corpo(Usuario usuario, Empresa empresa, ResumoManutencoesResponse resumo, string urlDoFront)
        {
            var baseUrl = urlDoFront.TrimEnd('/');
            var (fila, perfil) = ($"{baseUrl}/manutencoes", $"{baseUrl}/perfil");
            var restantes = resumo.Atrasadas + resumo.Vencendo - resumo.Urgentes.Count();
            var abertura = $"{empresa.Nome} começa a semana com {Contagem(resumo)}.";
            var maisUrgentes = restantes > 0 ? $"E mais {restantes} na fila de manutenções." : null;
            const string Rodape = "Este resumo é enviado às segundas-feiras. Para deixar de receber, desmarque a opção em Meu perfil";

            var linhasHtml = string.Concat(resumo.Urgentes.Select(m => $"""
                <tr>
                  <td style="padding:8px 16px 8px 0;border-bottom:1px solid #e5e5e5"><strong>{Html(m.VeiculoPlaca)}</strong><br>{Html(m.VeiculoNome)}</td>
                  <td style="padding:8px 16px 8px 0;border-bottom:1px solid #e5e5e5">{Html(m.TipoManutencaoNome)}</td>
                  <td style="padding:8px 0;border-bottom:1px solid #e5e5e5;color:{(m.Atrasada ? "#b42318" : "#8a5a00")}">{Html(m.DescreverPrazo())}</td>
                </tr>
                """));

            return new CorpoDeEmail(
                Html: $"""
                    <div style="font-family:Arial,sans-serif;font-size:15px;line-height:1.5;color:#1a1a1a;max-width:600px">
                    <p>Olá, {Html(usuario.Nome)}.</p>
                    <p>{Html(abertura)}</p>
                    <table style="border-collapse:collapse;width:100%;font-size:14px">{linhasHtml}</table>
                    {(maisUrgentes is null ? "" : $"<p>{maisUrgentes}</p>")}
                    <p><a href="{Html(fila)}">Ver a fila de manutenções</a></p>
                    <p style="font-size:13px;color:#666666">{Rodape}: <a href="{Html(perfil)}">{Html(perfil)}</a></p>
                    </div>
                    """,
                Texto: string.Join(Environment.NewLine, new[]
                {
                    $"Olá, {usuario.Nome}.", "", abertura, "",
                    string.Join(Environment.NewLine, resumo.Urgentes.Select(m =>
                        $"- {m.VeiculoPlaca} ({m.VeiculoNome}): {m.TipoManutencaoNome}, {m.DescreverPrazo()}")),
                    maisUrgentes, "", "Ver a fila de manutenções:", fila, "", $"{Rodape}: {perfil}"
                }.Where(linha => linha is not null)));
        }

        private static string Contagem(ResumoManutencoesResponse resumo)
        {
            var atrasadas = resumo.Atrasadas switch
            {
                0 => null,
                1 => "1 manutenção atrasada",
                var n => $"{n} manutenções atrasadas"
            };

            if (resumo.Vencendo == 0)
                return atrasadas ?? string.Empty;
            if (atrasadas is not null)
                return $"{atrasadas} e {resumo.Vencendo} vencendo";
            return resumo.Vencendo == 1 ? "1 manutenção vencendo" : $"{resumo.Vencendo} manutenções vencendo";
        }

        private static string Html(string texto) => WebUtility.HtmlEncode(texto);
    }
}
