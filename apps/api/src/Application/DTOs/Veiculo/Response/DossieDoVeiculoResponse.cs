namespace Frota360.Application.DTOs.Veiculo.Response
{
    /// <summary>RN39: o histórico do veículo para revenda ou prestação de contas. Nenhuma versão traz nome de motorista.</summary>
    public class DossieDoVeiculoResponse
    {
        public string Nome { get; set; } = string.Empty;
        public string Marca { get; set; } = string.Empty;
        public string Placa { get; set; } = string.Empty;
        public int? Ano { get; set; }
        public string? Categoria { get; set; }
        public int Quilometragem { get; set; }

        /// <summary>Período coberto pelos registros. Nulo quando não há nenhum.</summary>
        public DateTime? PrimeiroRegistro { get; set; }
        public DateTime? UltimoRegistro { get; set; }

        public IReadOnlyList<OdometroDoMesResponse> Odometro { get; set; } = [];
        public IReadOnlyList<ManutencaoDoDossieResponse> Manutencoes { get; set; } = [];
        public IReadOnlyList<AtrasadaDoDossieResponse> Atrasadas { get; set; } = [];
        public IReadOnlyList<DocumentoDoDossieResponse> Documentos { get; set; } = [];
    }

    public sealed record OdometroDoMesResponse(int Ano, int Mes, int Quilometragem);

    public class ManutencaoDoDossieResponse
    {
        public string Tipo { get; set; } = string.Empty;
        public DateTime? Data { get; set; }
        public int? Quilometragem { get; set; }

        /// <summary>Só na versão interna, como a observação: texto livre pode citar pessoas.</summary>
        public decimal? Custo { get; set; }
        public string? Observacao { get; set; }
    }

    public sealed record AtrasadaDoDossieResponse(string Tipo, int? QuilometragemPrevista, DateTime? DataPrevista, string Prazo);

    public sealed record DocumentoDoDossieResponse(string Tipo, string? Descricao, DateTime DataVencimento, bool Vencido);
}
