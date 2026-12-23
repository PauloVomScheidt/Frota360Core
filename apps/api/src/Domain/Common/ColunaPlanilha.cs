using Frota360.Domain.Enums;

namespace Frota360.Domain.Common
{
    /// <param name="Largura">Em caracteres, a unidade de largura do Excel.</param>
    public sealed record ColunaPlanilha<T>(
        string Titulo,
        FormatoDeCelula Formato,
        Func<T, object?> Valor,
        int Largura = 16);
}
