namespace Frota360.Application.DTOs.Importacao.Response
{
    public class ImportacaoConcluidaResponse
    {
        public int Veiculos { get; set; }
        public int Manutencoes { get; set; }
        public int ConvitesEnviados { get; set; }
        public List<ConviteNaoEnviadoResponse> ConvitesNaoEnviados { get; set; } = [];
    }

    public class ConviteNaoEnviadoResponse
    {
        public int Linha { get; set; }
        public string Email { get; set; } = string.Empty;
        public string Motivo { get; set; } = string.Empty;
    }
}
