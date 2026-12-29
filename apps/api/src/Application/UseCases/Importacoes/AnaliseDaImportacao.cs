using Frota360.Application.DTOs.Importacao.Response;
using Frota360.Domain.Entities;

namespace Frota360.Application.UseCases.Importacoes
{
    public enum SituacaoDaLinha
    {
        Nova,
        Ignorada,
        Erro
    }

    public sealed record LinhaAnalisada(int Numero, string Identificacao, SituacaoDaLinha Situacao, IReadOnlyList<string> Mensagens);

    /// <param name="Veiculo">O da planilha, ainda sem Id, ou o que já está cadastrado.</param>
    public sealed record ManutencaoDaImportacao(Manutencao Manutencao, Veiculo Veiculo, TipoManutencao Tipo);

    public sealed record MotoristaDaImportacao(int Linha, string Nome, string Email);

    public sealed class AnaliseDaImportacao
    {
        public Dictionary<string, List<LinhaAnalisada>> Abas { get; } = [];
        public List<Veiculo> Veiculos { get; } = [];
        public List<ManutencaoDaImportacao> Manutencoes { get; } = [];
        public List<MotoristaDaImportacao> Motoristas { get; } = [];

        public int ComErro => Abas.Values.Sum(linhas => linhas.Count(l => l.Situacao == SituacaoDaLinha.Erro));
        public bool TemNovidade => Veiculos.Count + Manutencoes.Count + Motoristas.Count > 0;

        public ImportacaoConferidaResponse ToResponse() => new()
        {
            PodeImportar = ComErro == 0 && TemNovidade,
            Abas = [.. Abas.Select(aba => new AbaConferidaResponse
            {
                Nome = aba.Key,
                Novas = aba.Value.Count(l => l.Situacao == SituacaoDaLinha.Nova),
                Ignoradas = aba.Value.Count(l => l.Situacao == SituacaoDaLinha.Ignorada),
                ComErro = aba.Value.Count(l => l.Situacao == SituacaoDaLinha.Erro),
                Linhas = [.. aba.Value.Select(l => new LinhaConferidaResponse
                {
                    Numero = l.Numero,
                    Identificacao = l.Identificacao,
                    Situacao = l.Situacao.ToString(),
                    Mensagens = [.. l.Mensagens]
                })]
            })]
        };
    }
}
