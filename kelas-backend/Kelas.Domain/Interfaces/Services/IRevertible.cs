using Kelas.Domain.Models.Responses;

namespace Kelas.Domain.Interfaces.Services;

public interface IRevertible
{
    Task<RevertEligibilityResponse> CanRevertAsync(string id);
    Task RevertAsync(string id);
}
