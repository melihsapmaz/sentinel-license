using Sentinel.Domain.Common;
using Sentinel.Domain.Enums;

namespace Sentinel.Domain.Entities;

public sealed class User : BaseEntity, ITenantScoped
{
    private User()
    {
    }

    private User(
        Guid tenantId,
        string email,
        string passwordHash,
        UserRole role,
        DateTimeOffset createdAtUtc)
        : base(Guid.CreateVersion7(), createdAtUtc)
    {
        TenantId = tenantId;
        Email = email;
        PasswordHash = passwordHash;
        Role = role;
        Status = UserStatus.Active;
        SessionVersion = 1;
    }

    public Guid TenantId { get; private set; }

    public string Email { get; private set; } = string.Empty;

    public string PasswordHash { get; private set; } = string.Empty;

    public UserRole Role { get; private set; }

    public UserStatus Status { get; private set; }

    public string? RefreshTokenHash { get; private set; }

    public DateTimeOffset? RefreshTokenExpiresAtUtc { get; private set; }

    public string? PreviousRefreshTokenHash { get; private set; }

    public DateTimeOffset? RefreshTokenRotatedAtUtc { get; private set; }

    public int SessionVersion { get; private set; }

    public static Result<User> Create(
        Guid tenantId,
        string email,
        string passwordHash,
        UserRole role,
        DateTimeOffset nowUtc)
    {
        if (tenantId == Guid.Empty)
        {
            return Result.Failure<User>(
                Error.Validation("user.tenant_required", "User must belong to a valid tenant."));
        }

        if (string.IsNullOrWhiteSpace(email))
        {
            return Result.Failure<User>(
                Error.Validation("user.email_required", "Email address is required."));
        }

        if (string.IsNullOrWhiteSpace(passwordHash))
        {
            return Result.Failure<User>(
                Error.Validation("user.password_hash_required", "Password hash is required."));
        }

        User user = new(
            tenantId: tenantId,
            email: email.Trim().ToLowerInvariant(),
            passwordHash: passwordHash,
            role: role,
            createdAtUtc: nowUtc);

        return Result.Success(user);
    }

    public void IssueRefreshToken(string refreshTokenHash, DateTimeOffset expiresAtUtc)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(refreshTokenHash);

        RefreshTokenHash = refreshTokenHash;
        RefreshTokenExpiresAtUtc = expiresAtUtc;
        PreviousRefreshTokenHash = null;
        RefreshTokenRotatedAtUtc = null;
    }

    public Result RotateRefreshToken(
        string presentedTokenHash,
        string nextTokenHash,
        DateTimeOffset nextExpiresAtUtc,
        DateTimeOffset nowUtc)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(presentedTokenHash);
        ArgumentException.ThrowIfNullOrWhiteSpace(nextTokenHash);

        if (PreviousRefreshTokenHash is not null &&
            string.Equals(PreviousRefreshTokenHash, presentedTokenHash, StringComparison.Ordinal))
        {
            RevokeAllSessions();
            return Result.Failure(Error.Unauthorized(
                "auth.refresh_token_reused",
                "Replay of a rotated refresh token was detected; active session family revoked."));
        }

        if (RefreshTokenHash is null ||
            !string.Equals(RefreshTokenHash, presentedTokenHash, StringComparison.Ordinal))
        {
            return Result.Failure(Error.Unauthorized(
                "auth.invalid_refresh_token",
                "Refresh token is invalid."));
        }

        if (RefreshTokenExpiresAtUtc is null || RefreshTokenExpiresAtUtc <= nowUtc)
        {
            return Result.Failure(Error.Unauthorized(
                "auth.refresh_token_expired",
                "Refresh token has expired."));
        }

        PreviousRefreshTokenHash = RefreshTokenHash;
        RefreshTokenHash = nextTokenHash;
        RefreshTokenExpiresAtUtc = nextExpiresAtUtc;
        RefreshTokenRotatedAtUtc = nowUtc;

        return Result.Success();
    }

    public void RevokeAllSessions()
    {
        RefreshTokenHash = null;
        RefreshTokenExpiresAtUtc = null;
        PreviousRefreshTokenHash = null;
        RefreshTokenRotatedAtUtc = null;
        SessionVersion++;
    }
}
