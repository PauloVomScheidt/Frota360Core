using Frota360.Domain.Enums;

namespace Frota360.Application.UseCases.Documentos
{
    public static class DescricaoDoDocumento
    {
        public static string? Exigir(TipoDocumento tipo, string? descricao)
        {
            var informada = string.IsNullOrWhiteSpace(descricao) ? null : descricao.Trim();

            if (tipo == TipoDocumento.Outro && informada is null)
                throw new InvalidOperationException("Informe qual é o documento.");

            if (tipo == TipoDocumento.Cnh && informada is not null)
                throw new InvalidOperationException("Da CNH, o sistema guarda só a validade.");

            return informada;
        }
    }
}
