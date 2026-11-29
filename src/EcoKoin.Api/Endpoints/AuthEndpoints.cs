using EcoKoin.Api.Security;
using EcoKoin.Contracts;
using EcoKoin.Models;
using EcoKoin.Services;

namespace EcoKoin.Api.Endpoints;

internal static class AuthEndpoints
{
    public static void MapAuth(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/auth").RequireRateLimiting("auth");

        group.MapPost("/register", async (RegisterRequest request, IAppRepository repo, CancellationToken ct) =>
        {
            string? error = InputRules.ValidateEmail(request.Email)
                            ?? InputRules.ValidatePassword(request.Password)
                            ?? InputRules.ValidateDisplayName(request.DisplayName);
            if (error is not null)
                return Results.BadRequest(new ApiError(error));

            string email = InputRules.NormalizeEmail(request.Email);
            string? displayName = string.IsNullOrWhiteSpace(request.DisplayName) ? null : request.DisplayName.Trim();
            var user = User.Register(email, request.Password, displayName: displayName);
            try
            {
                await repo.SaveUserAsync(user, ct);
            }
            catch (DuplicateUsernameException)
            {
                return Results.Conflict(new ApiError("Email sudah terdaftar."));
            }

            return Results.StatusCode(StatusCodes.Status201Created);
        });

        group.MapPost("/login", async (LoginRequest request, IAppRepository repo, TokenService tokens,
            LoginThrottle throttle, CancellationToken ct) =>
        {
            if (string.IsNullOrWhiteSpace(request.Email) || string.IsNullOrEmpty(request.Password) ||
                request.Email.Length > InputRules.MaxEmailLength || request.Password.Length > InputRules.MaxPasswordLength)
                return Results.BadRequest(new ApiError("Email atau kata sandi tidak valid."));

            string email = InputRules.NormalizeEmail(request.Email);
            if (throttle.IsLocked(email))
                return Results.Json(new ApiError("Terlalu banyak percobaan. Coba lagi beberapa menit lagi."),
                    statusCode: StatusCodes.Status429TooManyRequests);

            var user = await repo.GetUserByUsernameAsync(email, ct);
            bool ok;
            if (user is null)
            {
                // Do the same amount of hashing work so response time does not reveal whether the email exists.
                _ = User.Register("timing@invalid", request.Password);
                ok = false;
            }
            else
            {
                ok = user.Login(email, request.Password);
            }

            if (!ok)
            {
                throttle.RecordFailure(email);
                return Results.Json(new ApiError("Email atau kata sandi salah."), statusCode: StatusCodes.Status401Unauthorized);
            }

            throttle.RecordSuccess(email);
            var (token, expires) = tokens.Create(user!.UserId, user.Username);
            return Results.Ok(new AuthResponse(token, expires,
                new UserInfo(user.UserId, user.Username, user.DisplayName, user.TotalEcoKoin)));
        });
    }
}
