using Frota360.Application.Abstractions.Messaging;
using Frota360.Application.DTOs.Exportacao;
using Frota360.Application.Interfaces;
using Frota360.Domain.Common;
using Frota360.Domain.Entities;
using Frota360.Domain.Enums;
using Frota360.Domain.Interfaces.Repositories;
using Frota360.Domain.Interfaces.Services;

namespace Frota360.Application.UseCases.Importacoes.Queries.GetModeloDeImportacao
{
    public sealed class GetModeloDeImportacaoHandler(IGeradorDePlanilha gerador,
                                                     ITipoManutencaoRepository tipoRepository,
                                                     ICategoriaVeiculoRepository categoriaRepository,
                                                     ICurrentUserService currentUser)
        : IQueryHandler<GetModeloDeImportacaoQuery, ArquivoExportado>
    {
        public async Task<ArquivoExportado> HandleAsync(GetModeloDeImportacaoQuery query, CancellationToken cancellationToken = default)
        {
            var tipos = await tipoRepository.GetAllAsync(currentUser.EmpresaId, apenasAtivos: true);
            var categorias = await categoriaRepository.GetAllAsync(currentUser.EmpresaId, apenasAtivos: true);

            var paraPreencher = LayoutDaPlanilha.Abas.Select(aba => new AbaDePlanilha(aba.Key,
                [.. aba.Value.Select((c, i) => new ColunaPlanilha<object?[]>(c.Titulo, c.Formato, linha => linha[i], c.Largura))], [], Verde));

            var instrucoes = LayoutDaPlanilha.Abas.SelectMany(aba => aba.Value.Select(c =>
                new object?[] { aba.Key, c.Titulo, c.DependeDoTipo ? "Depende do tipo" : c.Obrigatoria ? "Sim" : "Não", c.Instrucao }));

            var consulta = tipos.Select(t => new object?[] { t.Nome, t.IntervaloKm, t.IntervaloMeses, OQuePreencher(t) });

            return new ArquivoExportado("modelo-de-importacao.xlsx", gerador.Gerar(
            [
                new AbaDePlanilha(LayoutDaPlanilha.LeiaAntes,
                    [Texto("Aba", 0, 24), Texto("Coluna", 1, 28), Texto("Obrigatória?", 2, 18), Texto("Como preencher", 3, 95)],
                    [.. Orientacoes, .. instrucoes], Cinza),
                .. paraPreencher,
                new AbaDePlanilha(LayoutDaPlanilha.ConsultaDeTipos,
                    [Texto("Tipo de manutenção (copie o nome)", 0, 36), Inteiro("Vence a cada (km)", 1), Inteiro("Vence a cada (meses)", 2), Texto("O que preencher em \"Manutenções a fazer\"", 3, 46)],
                    [.. consulta], Cinza),
                new AbaDePlanilha(LayoutDaPlanilha.ConsultaDeCategorias,
                    [Texto("Categoria de veículo (copie o nome)", 0, 40)],
                    [.. categorias.Select(c => new object?[] { c.Nome })], Cinza)
            ]));
        }

        private const string Verde = "FF2E7D32";
        private const string Cinza = "FF9E9E9E";

        private static readonly object?[][] Orientacoes =
        [
            [LayoutDaPlanilha.LeiaAntes, "(aba inteira)", "Não preencha", "Esta aba só explica as outras. O sistema não a importa"],
            [LayoutDaPlanilha.ConsultaDeTipos, "(aba inteira)", "Não preencha", "Lista os tipos de manutenção da sua empresa, para copiar o nome. O sistema não a importa"],
            [LayoutDaPlanilha.ConsultaDeCategorias, "(aba inteira)", "Não preencha", "Lista as categorias de veículo da sua empresa, para copiar o nome. O sistema não a importa"],
            ["Abas com guia verde", "(todas)", "Só as que precisar", "São as que você preenche, uma linha por registro, a partir da linha 2. Deixe vazias as que não usar"]
        ];

        private static string OQuePreencher(TipoManutencao tipo) => (tipo.IntervaloKm, tipo.IntervaloMeses) switch
        {
            (not null, not null) => $"{LayoutDaPlanilha.QuilometragemPrevista} e {LayoutDaPlanilha.Prazo}",
            (not null, null) => LayoutDaPlanilha.QuilometragemPrevista,
            (null, not null) => LayoutDaPlanilha.Prazo,
            _ => $"{LayoutDaPlanilha.QuilometragemPrevista}, {LayoutDaPlanilha.Prazo} ou os dois"
        };

        private static ColunaPlanilha<object?[]> Texto(string titulo, int posicao, int largura)
            => new(titulo, FormatoDeCelula.Texto, linha => linha[posicao], largura);

        private static ColunaPlanilha<object?[]> Inteiro(string titulo, int posicao)
            => new(titulo, FormatoDeCelula.Inteiro, linha => linha[posicao], 22);
    }
}
