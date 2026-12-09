namespace AgendaBarbearia.Web.Features.Acesso;

public sealed record AntiforgeryResponse(string RequestToken);

public sealed record LoginRequest(string? Email, string? Password);

public sealed record SessionResponse(Guid Id, string DisplayName, IReadOnlyList<string> Roles);
