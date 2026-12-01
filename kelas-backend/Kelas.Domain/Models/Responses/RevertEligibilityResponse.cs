namespace Kelas.Domain.Models.Responses;

public record RevertEligibilityResponse(bool CanRevert, string? Reason);
