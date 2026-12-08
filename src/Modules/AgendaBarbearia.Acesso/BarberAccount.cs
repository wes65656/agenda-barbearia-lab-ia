using Microsoft.AspNetCore.Identity;

namespace AgendaBarbearia.Acesso;

public sealed class BarberAccount : IdentityUser<Guid>
{
    public string DisplayName { get; set; } = string.Empty;

    public bool IsBookable { get; set; } = true;
}
