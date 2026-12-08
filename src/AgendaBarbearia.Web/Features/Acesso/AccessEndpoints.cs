using AgendaBarbearia.Acesso;
using AgendaBarbearia.Web.Endpoints;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Identity;

namespace AgendaBarbearia.Web.Features.Acesso;

public static class AccessEndpoints
{
    public static RouteGroupBuilder MapAccessEndpoints(this RouteGroupBuilder api)
    {
        var auth = api.MapGroup("/auth");
        auth.MapGet("/antiforgery", (HttpContext context, IAntiforgery antiforgery) =>
        {
            var tokens = antiforgery.GetAndStoreTokens(context);
            return TypedResults.Ok(new AntiforgeryResponse(tokens.RequestToken!));
        });
        auth.MapPost("/login", LoginAsync);
        auth.MapGet("/me", GetSessionAsync).RequireAuthorization();
        auth.MapPost("/logout", LogoutAsync).RequireAuthorization();
        return api;
    }

    private static async Task<IResult> LoginAsync(
        LoginRequest request,
        SignInManager<BarberAccount> signInManager,
        UserManager<BarberAccount> userManager)
    {
        if (string.IsNullOrWhiteSpace(request.Email) || string.IsNullOrEmpty(request.Password))
        {
            return InvalidCredentials();
        }

        var account = await userManager.FindByEmailAsync(request.Email.Trim());
        if (account is null)
        {
            return InvalidCredentials();
        }

        var result = await signInManager.CheckPasswordSignInAsync(account, request.Password, lockoutOnFailure: true);
        if (!result.Succeeded)
        {
            return InvalidCredentials();
        }

        await signInManager.SignInAsync(account, isPersistent: false);
        var roles = await userManager.GetRolesAsync(account);
        return TypedResults.Ok(ToSession(account, roles));
    }

    private static async Task<Results<Ok<SessionResponse>, UnauthorizedHttpResult>> GetSessionAsync(
        HttpContext context,
        UserManager<BarberAccount> userManager)
    {
        var account = await userManager.GetUserAsync(context.User);
        if (account is null)
        {
            return TypedResults.Unauthorized();
        }

        var roles = await userManager.GetRolesAsync(account);
        return TypedResults.Ok(ToSession(account, roles));
    }

    private static async Task<NoContent> LogoutAsync(SignInManager<BarberAccount> signInManager)
    {
        await signInManager.SignOutAsync();
        return TypedResults.NoContent();
    }

    private static IResult InvalidCredentials() =>
        TypedResults.Json(new ApiErrorResponse("invalid_credentials"), statusCode: StatusCodes.Status401Unauthorized);

    private static SessionResponse ToSession(BarberAccount account, IEnumerable<string> roles) =>
        new(account.Id, account.DisplayName, roles.Order(StringComparer.Ordinal).ToArray());

    public sealed record AntiforgeryResponse(string RequestToken);

    public sealed record LoginRequest(string? Email, string? Password);

    public sealed record SessionResponse(Guid Id, string DisplayName, IReadOnlyList<string> Roles);
}
