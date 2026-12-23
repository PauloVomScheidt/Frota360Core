using System.Net;
using Frota360.Application.DTOs.Documento.Response;
using Frota360.Application.DTOs.Manutencao.Response;
using Frota360.Application.UseCases.Documentos;
using Frota360.Application.UseCases.Manutencoes;
using Frota360.Domain.Common;
using Frota360.Domain.Entities;
using Frota360.Domain.Enums;

namespace Frota360.Application.Services
{
    /// <summary>
    /// Nem custo nem nome de motorista entram aqui: o conteúdo passa pelo Resend, fora do Brasil. Por isso
    /// os documentos vão só em contagem por tipo — a CNH e a descrição livre identificariam a pessoa.
    /// </summary>
    public static class EmailDoResumoSemanal
    {
        public static string Assunto(ResumoManutencoesResponse resumo, ResumoDocumentosResponse documentos)
            => $"Frota360: {Contagem(resumo, documentos)}";

        public static CorpoDeEmail Corpo(Usuario usuario, Empresa empresa, ResumoManutencoesResponse resumo,
            IReadOnlyCollection<Documento> documentos, string urlDoFront)
        {
            var baseUrl = urlDoFront.TrimEnd('/');
            var (fila, telaDeDocumentos, perfil) = ($"{baseUrl}/manutencoes", $"{baseUrl}/documentos", $"{baseUrl}/perfil");
            var temManutencao = resumo.Atrasadas + resumo.Vencendo > 0;
            var porTipo = ContagemPorTipo(documentos);
            var restantes = resumo.Atrasadas + resumo.Vencendo - resumo.Urgentes.Count();
            var abertura = $"{empresa.Nome} começa a semana com {Contagem(resumo, documentos.Resumir())}.";
            var maisUrgentes = restantes > 0 ? $"E mais {restantes} na fila de manutenções." : null;
            const string Rodape = "Este resumo é enviado às segundas-feiras. Para deixar de receber, desmarque a opção em Meu perfil";

            var linhasHtml = string.Concat(resumo.Urgentes.Select(m => $"""
                <tr>
                  <td style="padding:8px 16px 8px 0;border-bottom:1px solid #e5e5e5"><strong>{Html(m.VeiculoPlaca)}</strong><br>{Html(m.VeiculoNome)}</td>
                  <td style="padding:8px 16px 8px 0;border-bottom:1px solid #e5e5e5">{Html(m.TipoManutencaoNome)}</td>
                  <td style="padding:8px 0;border-bottom:1px solid #e5e5e5;color:{(m.Atrasada ? "#b42318" : "#8a5a00")}">{Html(m.DescreverPrazo())}</td>
                </tr>
                """));

            string?[] texto =
            [
                $"Olá, {usuario.Nome}.", "", abertura, "",
                .. resumo.Urgentes.Select(m =>
                    $"- {m.VeiculoPlaca} ({m.VeiculoNome}): {m.TipoManutencaoNome}, {m.DescreverPrazo()}"),
                maisUrgentes,
                .. temManutencao ? ["", "Ver a fila de manutenções:", fila, ""] : Array.Empty<string>(),
                .. porTipo.Count > 0
                    ? ["Documentos:", .. porTipo.Select(linha => $"- {linha}"), "", "Ver os documentos:", telaDeDocumentos, ""]
                    : Array.Empty<string>(),
                $"{Rodape}: {perfil}"
            ];

            return new CorpoDeEmail(
                Html: $"""
                    <div style="font-family:Arial,sans-serif;font-size:15px;line-height:1.5;color:#1a1a1a;max-width:600px">
                    <p>Olá, {Html(usuario.Nome)}.</p>
                    <p>{Html(abertura)}</p>
                    {(temManutencao ? $"<table style=\"border-collapse:collapse;width:100%;font-size:14px\">{linhasHtml}</table>" : "")}
                    {(maisUrgentes is null ? "" : $"<p>{maisUrgentes}</p>")}
                    {(temManutencao ? $"<p><a href=\"{Html(fila)}\">Ver a fila de manutenções</a></p>" : "")}
                    {(porTipo.Count == 0 ? "" : $"<p>Documentos:<br>{string.Join("<br>", porTipo)}</p><p><a href=\"{Html(telaDeDocumentos)}\">Ver os documentos</a></p>")}
                    <p style="font-size:13px;color:#666666">{Rodape}: <a href="{Html(perfil)}">{Html(perfil)}</a></p>
                    </div>
                    """,
                Texto: string.Join(Environment.NewLine, texto.Where(linha => linha is not null)));
        }

        private static string Contagem(ResumoManutencoesResponse resumo, ResumoDocumentosResponse documentos)
        {
            var partes = new[]
            {
                Contagem(resumo),
                Contagem(documentos.Vencidos, documentos.Vencendo, "documento vencido", "documentos vencidos", "documento vencendo", "documentos vencendo")
            };
            return string.Join(", além de ", partes.Where(p => p.Length > 0));
        }

        private static List<string> ContagemPorTipo(IReadOnlyCollection<Documento> documentos)
            => documentos
                .GroupBy(d => d.Tipo)
                .OrderBy(g => g.Key)
                .Select(g => (Tipo: g.Key, Resumo: g.ToList().Resumir()))
                .Where(g => g.Resumo.Vencidos + g.Resumo.Vencendo > 0)
                .Select(g => $"{NomeDoTipo(g.Tipo)}: {Contagem(g.Resumo.Vencidos, g.Resumo.Vencendo, "vencido", "vencidos", "vencendo", "vencendo")}")
                .ToList();

        private static string NomeDoTipo(TipoDocumento tipo) => tipo switch
        {
            TipoDocumento.Cnh => "CNH",
            TipoDocumento.Outro => "Outros",
            _ => tipo.ToString()
        };

        private static string Contagem(ResumoManutencoesResponse resumo)
            => Contagem(resumo.Atrasadas, resumo.Vencendo, "manutenção atrasada", "manutenções atrasadas", "manutenção vencendo", "manutenções vencendo");

        private static string Contagem(int vencidos, int vencendo, string vencido, string plural, string aVencer, string pluralAVencer)
        {
            if (vencidos == 0 && vencendo == 0)
                return string.Empty;
            if (vencidos == 0)
                return vencendo == 1 ? $"1 {aVencer}" : $"{vencendo} {pluralAVencer}";

            var contagem = vencidos == 1 ? $"1 {vencido}" : $"{vencidos} {plural}";
            return vencendo == 0 ? contagem : $"{contagem} e {vencendo} vencendo";
        }

        private static string Html(string texto) => WebUtility.HtmlEncode(texto);
    }
}
