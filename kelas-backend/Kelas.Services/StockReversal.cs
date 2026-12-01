using Kelas.Domain.Exceptions;
using Kelas.Domain.Models.Responses;
using MongoDB.Bson;

namespace Kelas.Services;

internal static class StockReversal
{
    internal static void ValidateId(string id)
    {
        if (!ObjectId.TryParse(id, out _))
            throw new BusinessException("El identificador no es válido.");
    }

    internal static RevertEligibilityResponse Check(decimal available, decimal required)
    {
        return available >= required
            ? new(true, null)
            : new(false, $"Stock insuficiente para anular. Disponible: {available}. Cantidad a retirar: {required}.");
    }
}
