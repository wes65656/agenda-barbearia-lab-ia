using AgendaBarbearia.Acesso;
using AgendaBarbearia.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace AgendaBarbearia.Web.Features.Acesso;

public static class ProvisionBarberCommand
{
    public static async Task<int?> TryRunAsync(IServiceProvider services, string[] args)
    {
        var accountRole = args.Length == 1
            ? args[0].ToLowerInvariant() switch
            {
                "provision-barber" => AccessRoles.Barber,
                "provision-shop-admin" => AccessRoles.ShopAdmin,
                _ => null
            }
            : null;

        return accountRole is null ? null : await RunAsync(services, accountRole);
    }

    public static async Task<int> RunAsync(IServiceProvider services, string role = AccessRoles.Barber)
    {
        var accountType = role == AccessRoles.ShopAdmin ? "administrador" : "barbeiro";
        Console.Write($"Nome de exibição do {accountType}: ");
        var displayName = Console.ReadLine()?.Trim();
        if (string.IsNullOrWhiteSpace(displayName))
        {
            Console.Error.WriteLine("O nome de exibição é obrigatório.");
            return 1;
        }

        if (displayName.Length > 120)
        {
            Console.Error.WriteLine("O nome de exibição deve ter no máximo 120 caracteres.");
            return 1;
        }

        Console.Write("E-mail de acesso: ");
        var email = Console.ReadLine()?.Trim();
        if (string.IsNullOrWhiteSpace(email))
        {
            Console.Error.WriteLine("O e-mail é obrigatório.");
            return 1;
        }

        if (Console.IsInputRedirected)
        {
            Console.Error.WriteLine("Execute este comando em um terminal interativo para informar a senha com segurança.");
            return 1;
        }

        Console.Write("Senha (mínimo 12 caracteres, com maiúscula, minúscula, número e símbolo): ");
        var password = ReadSecret();
        Console.Write("Confirme a senha: ");
        var confirmation = ReadSecret();
        if (!string.Equals(password, confirmation, StringComparison.Ordinal))
        {
            Console.Error.WriteLine("As senhas não coincidem.");
            return 1;
        }

        await using var scope = services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        await using var transaction = await dbContext.Database.BeginTransactionAsync();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<BarberAccount>>();
        var roleManager = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole<Guid>>>();

        if (!await roleManager.RoleExistsAsync(role))
        {
            var roleResult = await roleManager.CreateAsync(new IdentityRole<Guid>(role));
            if (!roleResult.Succeeded)
            {
                WriteErrors(roleResult.Errors);
                return 1;
            }
        }

        var account = new BarberAccount
        {
            Id = Guid.NewGuid(),
            UserName = email,
            Email = email,
            DisplayName = displayName,
            IsBookable = true
        };
        var createResult = await userManager.CreateAsync(account, password);
        if (!createResult.Succeeded)
        {
            WriteErrors(createResult.Errors);
            return 1;
        }

        var assignmentResult = await userManager.AddToRoleAsync(account, role);
        if (!assignmentResult.Succeeded)
        {
            WriteErrors(assignmentResult.Errors);
            return 1;
        }

        await transaction.CommitAsync();
        Console.WriteLine($"Conta criada na função {role}.");
        return 0;
    }

    private static string ReadSecret()
    {
        var secret = new System.Text.StringBuilder();
        while (true)
        {
            var key = Console.ReadKey(intercept: true);
            if (key.Key == ConsoleKey.Enter)
            {
                Console.WriteLine();
                return secret.ToString();
            }

            if (key.Key == ConsoleKey.Backspace)
            {
                if (secret.Length > 0)
                {
                    secret.Length--;
                }

                continue;
            }

            if (!char.IsControl(key.KeyChar))
            {
                secret.Append(key.KeyChar);
            }
        }
    }

    private static void WriteErrors(IEnumerable<IdentityError> errors)
    {
        foreach (var error in errors)
        {
            Console.Error.WriteLine(error.Description);
        }
    }
}
