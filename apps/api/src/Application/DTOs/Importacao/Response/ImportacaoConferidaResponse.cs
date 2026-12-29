namespace Frota360.Application.DTOs.Importacao.Response
{
    public class ImportacaoConferidaResponse
    {
        public bool PodeImportar { get; set; }
        public List<AbaConferidaResponse> Abas { get; set; } = [];
    }

    public class AbaConferidaResponse
    {
        public string Nome { get; set; } = string.Empty;
        public int Novas { get; set; }
        public int Ignoradas { get; set; }
        public int ComErro { get; set; }
        public List<LinhaConferidaResponse> Linhas { get; set; } = [];
    }

    public class LinhaConferidaResponse
    {
        /// <summary>A linha como o Excel a mostra.</summary>
        public int Numero { get; set; }
        public string Identificacao { get; set; } = string.Empty;

        /// <summary><c>Nova</c>, <c>Ignorada</c> ou <c>Erro</c>.</summary>
        public string Situacao { get; set; } = string.Empty;
        public List<string> Mensagens { get; set; } = [];
    }
}
