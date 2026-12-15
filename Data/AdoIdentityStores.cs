using _bk12.Services;
using Microsoft.AspNetCore.Identity;
using Microsoft.Data.SqlClient;
using System.Data;
using System.Security.Claims;

namespace _bk12.Data;

public sealed class AdoIdentityUserStore : IUserStore<ApplicationUser>, IUserPasswordStore<ApplicationUser>,
    IUserEmailStore<ApplicationUser>, IUserRoleStore<ApplicationUser>, IUserLoginStore<ApplicationUser>,
    IUserClaimStore<ApplicationUser>, IUserLockoutStore<ApplicationUser>, IUserTwoFactorStore<ApplicationUser>,
    IUserSecurityStampStore<ApplicationUser>, IUserPhoneNumberStore<ApplicationUser>, IUserAuthenticatorKeyStore<ApplicationUser>,
    IUserTwoFactorRecoveryCodeStore<ApplicationUser>, IUserAuthenticationTokenStore<ApplicationUser>
{
    private readonly Connection _db;
    public AdoIdentityUserStore(Connection db) => _db = db;

    public async Task<IdentityResult> CreateAsync(ApplicationUser user, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        await _db.ExecuteDB("IDENTITY_USER_CREATE", UserParams(user));
        return IdentityResult.Success;
    }
    public async Task<IdentityResult> UpdateAsync(ApplicationUser user, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        user.ConcurrencyStamp = Guid.NewGuid().ToString();
        await _db.ExecuteDB("IDENTITY_USER_UPDATE", UserParams(user));
        return IdentityResult.Success;
    }
    public async Task<IdentityResult> DeleteAsync(ApplicationUser user, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        await _db.ExecuteDB("IDENTITY_USER_DELETE", _db.CreateParams(("@Id", user.Id)));
        return IdentityResult.Success;
    }
    public Task<string> GetUserIdAsync(ApplicationUser user, CancellationToken ct) => Task.FromResult(user.Id.ToString());
    public Task<string?> GetUserNameAsync(ApplicationUser user, CancellationToken ct) => Task.FromResult(user.UserName);
    public Task SetUserNameAsync(ApplicationUser user, string? name, CancellationToken ct) { user.UserName = name; return Task.CompletedTask; }
    public Task<string?> GetNormalizedUserNameAsync(ApplicationUser user, CancellationToken ct) => Task.FromResult(user.NormalizedUserName);
    public Task SetNormalizedUserNameAsync(ApplicationUser user, string? name, CancellationToken ct) { user.NormalizedUserName = name; return Task.CompletedTask; }
    public Task SetPasswordHashAsync(ApplicationUser user, string? hash, CancellationToken ct) { user.PasswordHash = hash; return Task.CompletedTask; }
    public Task<string?> GetPasswordHashAsync(ApplicationUser user, CancellationToken ct) => Task.FromResult(user.PasswordHash);
    public Task<bool> HasPasswordAsync(ApplicationUser user, CancellationToken ct) => Task.FromResult(!string.IsNullOrEmpty(user.PasswordHash));
    public Task SetEmailAsync(ApplicationUser user, string? email, CancellationToken ct) { user.Email = email; return Task.CompletedTask; }
    public Task<string?> GetEmailAsync(ApplicationUser user, CancellationToken ct) => Task.FromResult(user.Email);
    public Task<bool> GetEmailConfirmedAsync(ApplicationUser user, CancellationToken ct) => Task.FromResult(user.EmailConfirmed);
    public Task SetEmailConfirmedAsync(ApplicationUser user, bool value, CancellationToken ct) { user.EmailConfirmed = value; return Task.CompletedTask; }
    public Task<string?> GetNormalizedEmailAsync(ApplicationUser user, CancellationToken ct) => Task.FromResult(user.NormalizedEmail);
    public Task SetNormalizedEmailAsync(ApplicationUser user, string? value, CancellationToken ct) { user.NormalizedEmail = value; return Task.CompletedTask; }
    public Task<string?> GetSecurityStampAsync(ApplicationUser user, CancellationToken ct) => Task.FromResult(user.SecurityStamp);
    public Task SetSecurityStampAsync(ApplicationUser user, string stamp, CancellationToken ct) { user.SecurityStamp = stamp; return Task.CompletedTask; }
    public Task<bool> GetLockoutEnabledAsync(ApplicationUser user, CancellationToken ct) => Task.FromResult(user.LockoutEnabled);
    public Task SetLockoutEnabledAsync(ApplicationUser user, bool value, CancellationToken ct) { user.LockoutEnabled = value; return Task.CompletedTask; }
    public Task<DateTimeOffset?> GetLockoutEndDateAsync(ApplicationUser user, CancellationToken ct) => Task.FromResult(user.LockoutEnd);
    public Task SetLockoutEndDateAsync(ApplicationUser user, DateTimeOffset? value, CancellationToken ct) { user.LockoutEnd = value; return Task.CompletedTask; }
    public Task<int> GetAccessFailedCountAsync(ApplicationUser user, CancellationToken ct) => Task.FromResult(user.AccessFailedCount);
    public Task<int> IncrementAccessFailedCountAsync(ApplicationUser user, CancellationToken ct) { user.AccessFailedCount++; return Task.FromResult(user.AccessFailedCount); }
    public Task ResetAccessFailedCountAsync(ApplicationUser user, CancellationToken ct) { user.AccessFailedCount = 0; return Task.CompletedTask; }
    public Task<bool> GetTwoFactorEnabledAsync(ApplicationUser user, CancellationToken ct) => Task.FromResult(user.TwoFactorEnabled);
    public Task SetTwoFactorEnabledAsync(ApplicationUser user, bool value, CancellationToken ct) { user.TwoFactorEnabled = value; return Task.CompletedTask; }
    public Task<string?> GetPhoneNumberAsync(ApplicationUser user, CancellationToken ct) => Task.FromResult(user.PhoneNumber);
    public Task SetPhoneNumberAsync(ApplicationUser user, string? value, CancellationToken ct) { user.PhoneNumber = value; return Task.CompletedTask; }
    public Task<bool> GetPhoneNumberConfirmedAsync(ApplicationUser user, CancellationToken ct) => Task.FromResult(user.PhoneNumberConfirmed);
    public Task SetPhoneNumberConfirmedAsync(ApplicationUser user, bool value, CancellationToken ct) { user.PhoneNumberConfirmed = value; return Task.CompletedTask; }

    public Task<ApplicationUser?> FindByIdAsync(string userId, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        return Guid.TryParse(userId, out var id) ? FindUser("IDENTITY_USER_GET_BY_ID", ("@Id", id)) : Task.FromResult<ApplicationUser?>(null);
    }
    public Task<ApplicationUser?> FindByNameAsync(string normalizedUserName, CancellationToken ct)
    { ct.ThrowIfCancellationRequested(); return FindUser("IDENTITY_USER_GET_BY_NORMALIZED_USERNAME", ("@NormalizedUserName", normalizedUserName)); }
    public Task<ApplicationUser?> FindByEmailAsync(string normalizedEmail, CancellationToken ct)
    { ct.ThrowIfCancellationRequested(); return FindUser("IDENTITY_USER_GET_BY_NORMALIZED_EMAIL", ("@NormalizedEmail", normalizedEmail)); }

    public async Task AddToRoleAsync(ApplicationUser user, string normalizedRoleName, CancellationToken ct)
    { ct.ThrowIfCancellationRequested(); await _db.ExecuteDB("IDENTITY_USER_ADD_ROLE", _db.CreateParams(("@UserId", user.Id), ("@NormalizedRoleName", normalizedRoleName))); }
    public async Task RemoveFromRoleAsync(ApplicationUser user, string normalizedRoleName, CancellationToken ct)
    { ct.ThrowIfCancellationRequested(); await _db.ExecuteDB("IDENTITY_USER_REMOVE_ROLE", _db.CreateParams(("@UserId", user.Id), ("@NormalizedRoleName", normalizedRoleName))); }
    public async Task<IList<string>> GetRolesAsync(ApplicationUser user, CancellationToken ct)
    { ct.ThrowIfCancellationRequested(); var t = await Query("IDENTITY_USER_GET_ROLES", ("@UserId", user.Id)); return t.Rows.Cast<DataRow>().Select(r => r["Name"].ToString()!).ToList(); }
    public async Task<bool> IsInRoleAsync(ApplicationUser user, string normalizedRoleName, CancellationToken ct)
    { ct.ThrowIfCancellationRequested(); var t = await Query("IDENTITY_USER_IS_IN_ROLE", ("@UserId", user.Id), ("@NormalizedRoleName", normalizedRoleName)); return t.Rows.Count > 0 && Convert.ToBoolean(t.Rows[0]["IsInRole"]); }
    public async Task<IList<ApplicationUser>> GetUsersInRoleAsync(string normalizedRoleName, CancellationToken ct)
    { ct.ThrowIfCancellationRequested(); var t = await Query("IDENTITY_USERS_GET_BY_ROLE", ("@NormalizedRoleName", normalizedRoleName)); return t.Rows.Cast<DataRow>().Select(MapUser).ToList(); }

    public async Task AddLoginAsync(ApplicationUser user, UserLoginInfo login, CancellationToken ct)
    { ct.ThrowIfCancellationRequested(); await _db.ExecuteDB("IDENTITY_USER_LOGIN_ADD", _db.CreateParams(("@UserId", user.Id), ("@LoginProvider", login.LoginProvider), ("@ProviderKey", login.ProviderKey), ("@ProviderDisplayName", login.ProviderDisplayName))); }
    public async Task RemoveLoginAsync(ApplicationUser user, string loginProvider, string providerKey, CancellationToken ct)
    { ct.ThrowIfCancellationRequested(); await _db.ExecuteDB("IDENTITY_USER_LOGIN_REMOVE", _db.CreateParams(("@UserId", user.Id), ("@LoginProvider", loginProvider), ("@ProviderKey", providerKey))); }
    public async Task<IList<UserLoginInfo>> GetLoginsAsync(ApplicationUser user, CancellationToken ct)
    { ct.ThrowIfCancellationRequested(); var t = await Query("IDENTITY_USER_LOGINS_GET", ("@UserId", user.Id)); return t.Rows.Cast<DataRow>().Select(r => new UserLoginInfo(r["LoginProvider"].ToString()!, r["ProviderKey"].ToString()!, r["ProviderDisplayName"] as string)).ToList(); }
    public Task<ApplicationUser?> FindByLoginAsync(string loginProvider, string providerKey, CancellationToken ct)
    { ct.ThrowIfCancellationRequested(); return FindUser("IDENTITY_USER_GET_BY_LOGIN", ("@LoginProvider", loginProvider), ("@ProviderKey", providerKey)); }

    public async Task<IList<Claim>> GetClaimsAsync(ApplicationUser user, CancellationToken ct)
    { ct.ThrowIfCancellationRequested(); var t = await Query("IDENTITY_USER_CLAIMS_GET", ("@UserId", user.Id)); return t.Rows.Cast<DataRow>().Select(r => new Claim(r["ClaimType"].ToString() ?? "", r["ClaimValue"].ToString() ?? "")).ToList(); }
    public async Task AddClaimsAsync(ApplicationUser user, IEnumerable<Claim> claims, CancellationToken ct)
    { foreach (var c in claims) { ct.ThrowIfCancellationRequested(); await _db.ExecuteDB("IDENTITY_USER_CLAIM_ADD", _db.CreateParams(("@UserId", user.Id), ("@ClaimType", c.Type), ("@ClaimValue", c.Value))); } }
    public async Task ReplaceClaimAsync(ApplicationUser user, Claim claim, Claim newClaim, CancellationToken ct)
    { ct.ThrowIfCancellationRequested(); await _db.ExecuteDB("IDENTITY_USER_CLAIM_REPLACE", _db.CreateParams(("@UserId", user.Id), ("@OldClaimType", claim.Type), ("@OldClaimValue", claim.Value), ("@NewClaimType", newClaim.Type), ("@NewClaimValue", newClaim.Value))); }
    public async Task RemoveClaimsAsync(ApplicationUser user, IEnumerable<Claim> claims, CancellationToken ct)
    { foreach (var c in claims) { ct.ThrowIfCancellationRequested(); await _db.ExecuteDB("IDENTITY_USER_CLAIM_REMOVE", _db.CreateParams(("@UserId", user.Id), ("@ClaimType", c.Type), ("@ClaimValue", c.Value))); } }
    public async Task<IList<ApplicationUser>> GetUsersForClaimAsync(Claim claim, CancellationToken ct)
    { ct.ThrowIfCancellationRequested(); var t = await Query("IDENTITY_USERS_GET_BY_CLAIM", ("@ClaimType", claim.Type), ("@ClaimValue", claim.Value)); return t.Rows.Cast<DataRow>().Select(MapUser).ToList(); }

    public Task SetAuthenticatorKeyAsync(ApplicationUser user, string key, CancellationToken ct) => SetTokenAsync(user, "[AspNetUserStore]", "AuthenticatorKey", key, ct);
    public Task<string?> GetAuthenticatorKeyAsync(ApplicationUser user, CancellationToken ct) => GetTokenAsync(user, "[AspNetUserStore]", "AuthenticatorKey", ct);
    public async Task ReplaceCodesAsync(ApplicationUser user, IEnumerable<string> recoveryCodes, CancellationToken ct)
    { ct.ThrowIfCancellationRequested(); await _db.ExecuteDB("IDENTITY_RECOVERY_CODES_REPLACE", _db.CreateParams(("@UserId", user.Id), ("@RecoveryCodes", string.Join("\n", recoveryCodes)))); }
    public async Task<bool> RedeemCodeAsync(ApplicationUser user, string code, CancellationToken ct)
    { ct.ThrowIfCancellationRequested(); var t = await Query("IDENTITY_RECOVERY_CODE_REDEEM", ("@UserId", user.Id), ("@Code", code)); return t.Rows.Count > 0 && Convert.ToBoolean(t.Rows[0]["Redeemed"]); }
    public async Task<int> CountCodesAsync(ApplicationUser user, CancellationToken ct)
    { ct.ThrowIfCancellationRequested(); var t = await Query("IDENTITY_RECOVERY_CODES_COUNT", ("@UserId", user.Id)); return t.Rows.Count == 0 ? 0 : Convert.ToInt32(t.Rows[0]["CodeCount"]); }

    public async Task SetTokenAsync(ApplicationUser user, string loginProvider, string name, string? value, CancellationToken ct)
    { ct.ThrowIfCancellationRequested(); await _db.ExecuteDB("IDENTITY_USER_TOKEN_SET", _db.CreateParams(("@UserId", user.Id), ("@LoginProvider", loginProvider), ("@Name", name), ("@Value", value))); }
    public async Task RemoveTokenAsync(ApplicationUser user, string loginProvider, string name, CancellationToken ct)
    { ct.ThrowIfCancellationRequested(); await _db.ExecuteDB("IDENTITY_USER_TOKEN_REMOVE", _db.CreateParams(("@UserId", user.Id), ("@LoginProvider", loginProvider), ("@Name", name))); }
    public async Task<string?> GetTokenAsync(ApplicationUser user, string loginProvider, string name, CancellationToken ct)
    { ct.ThrowIfCancellationRequested(); var t = await Query("IDENTITY_USER_TOKEN_GET", ("@UserId", user.Id), ("@LoginProvider", loginProvider), ("@Name", name)); return t.Rows.Count == 0 || t.Rows[0]["Value"] == DBNull.Value ? null : t.Rows[0]["Value"].ToString(); }

    public void Dispose() { }

    private SqlParameter[] UserParams(ApplicationUser u) => _db.CreateParams(
        ("@Id", u.Id), ("@UserName", u.UserName), ("@NormalizedUserName", u.NormalizedUserName), ("@Email", u.Email),
        ("@NormalizedEmail", u.NormalizedEmail), ("@EmailConfirmed", u.EmailConfirmed), ("@PasswordHash", u.PasswordHash),
        ("@SecurityStamp", u.SecurityStamp), ("@ConcurrencyStamp", u.ConcurrencyStamp), ("@PhoneNumber", u.PhoneNumber),
        ("@PhoneNumberConfirmed", u.PhoneNumberConfirmed), ("@TwoFactorEnabled", u.TwoFactorEnabled), ("@LockoutEnd", u.LockoutEnd),
        ("@LockoutEnabled", u.LockoutEnabled), ("@AccessFailedCount", u.AccessFailedCount), ("@ProfilePictureUrl", u.ProfilePictureUrl));

    private async Task<DataTable> Query(string proc, params (string Name, object? Value)[] args) =>
        (DataTable)await _db.ExecuteDB(proc, _db.CreateParams(args), returnTable: true);
    private async Task<ApplicationUser?> FindUser(string proc, params (string Name, object? Value)[] args)
    { var t = await Query(proc, args); return t.Rows.Count == 0 ? null : MapUser(t.Rows[0]); }
    private static ApplicationUser MapUser(DataRow r) => new()
    {
        Id = Guid.Parse(r["Id"].ToString()!), UserName = S(r, "UserName"), NormalizedUserName = S(r, "NormalizedUserName"),
        Email = S(r, "Email"), NormalizedEmail = S(r, "NormalizedEmail"), EmailConfirmed = B(r, "EmailConfirmed"),
        PasswordHash = S(r, "PasswordHash"), SecurityStamp = S(r, "SecurityStamp"), ConcurrencyStamp = S(r, "ConcurrencyStamp"),
        PhoneNumber = S(r, "PhoneNumber"), PhoneNumberConfirmed = B(r, "PhoneNumberConfirmed"), TwoFactorEnabled = B(r, "TwoFactorEnabled"),
        LockoutEnd = r.Table.Columns.Contains("LockoutEnd") && r["LockoutEnd"] != DBNull.Value
            ? r["LockoutEnd"] is DateTimeOffset lockoutEnd ? lockoutEnd : new DateTimeOffset(Convert.ToDateTime(r["LockoutEnd"]))
            : null,
        LockoutEnabled = B(r, "LockoutEnabled"), AccessFailedCount = r.Table.Columns.Contains("AccessFailedCount") ? Convert.ToInt32(r["AccessFailedCount"]) : 0,
        ProfilePictureUrl = S(r, "ProfilePictureUrl")
    };
    private static string? S(DataRow r, string c) => !r.Table.Columns.Contains(c) || r[c] == DBNull.Value ? null : r[c].ToString();
    private static bool B(DataRow r, string c) => r.Table.Columns.Contains(c) && r[c] != DBNull.Value && Convert.ToBoolean(r[c]);
}

public sealed class AdoIdentityRoleStore : IRoleStore<IdentityRole<Guid>>
{
    private readonly Connection _db;
    public AdoIdentityRoleStore(Connection db) => _db = db;
    public async Task<IdentityResult> CreateAsync(IdentityRole<Guid> role, CancellationToken ct)
    { ct.ThrowIfCancellationRequested(); if (role.Id == Guid.Empty) role.Id = Guid.NewGuid(); role.ConcurrencyStamp ??= Guid.NewGuid().ToString(); await _db.ExecuteDB("IDENTITY_ROLE_CREATE", P(role)); return IdentityResult.Success; }
    public async Task<IdentityResult> UpdateAsync(IdentityRole<Guid> role, CancellationToken ct)
    { ct.ThrowIfCancellationRequested(); role.ConcurrencyStamp = Guid.NewGuid().ToString(); await _db.ExecuteDB("IDENTITY_ROLE_UPDATE", P(role)); return IdentityResult.Success; }
    public async Task<IdentityResult> DeleteAsync(IdentityRole<Guid> role, CancellationToken ct)
    { ct.ThrowIfCancellationRequested(); await _db.ExecuteDB("IDENTITY_ROLE_DELETE", _db.CreateParams(("@Id", role.Id))); return IdentityResult.Success; }
    public Task<string> GetRoleIdAsync(IdentityRole<Guid> role, CancellationToken ct) => Task.FromResult(role.Id.ToString());
    public Task<string?> GetRoleNameAsync(IdentityRole<Guid> role, CancellationToken ct) => Task.FromResult(role.Name);
    public Task SetRoleNameAsync(IdentityRole<Guid> role, string? value, CancellationToken ct) { role.Name = value; return Task.CompletedTask; }
    public Task<string?> GetNormalizedRoleNameAsync(IdentityRole<Guid> role, CancellationToken ct) => Task.FromResult(role.NormalizedName);
    public Task SetNormalizedRoleNameAsync(IdentityRole<Guid> role, string? value, CancellationToken ct) { role.NormalizedName = value; return Task.CompletedTask; }
    public Task<IdentityRole<Guid>?> FindByIdAsync(string id, CancellationToken ct) { ct.ThrowIfCancellationRequested(); return Guid.TryParse(id, out var guid) ? Find("IDENTITY_ROLE_GET_BY_ID", ("@Id", guid)) : Task.FromResult<IdentityRole<Guid>?>(null); }
    public Task<IdentityRole<Guid>?> FindByNameAsync(string normalizedName, CancellationToken ct) { ct.ThrowIfCancellationRequested(); return Find("IDENTITY_ROLE_GET_BY_NORMALIZED_NAME", ("@NormalizedName", normalizedName)); }
    public void Dispose() { }
    private SqlParameter[] P(IdentityRole<Guid> r) => _db.CreateParams(("@Id", r.Id), ("@Name", r.Name), ("@NormalizedName", r.NormalizedName), ("@ConcurrencyStamp", r.ConcurrencyStamp));
    private async Task<IdentityRole<Guid>?> Find(string proc, params (string Name, object? Value)[] args)
    {
        var t = (DataTable)await _db.ExecuteDB(proc, _db.CreateParams(args), returnTable: true);
        if (t.Rows.Count == 0) return null;
        var r = t.Rows[0];
        return new IdentityRole<Guid> { Id = Guid.Parse(r["Id"].ToString()!), Name = r["Name"] as string, NormalizedName = r["NormalizedName"] as string, ConcurrencyStamp = r["ConcurrencyStamp"] as string };
    }
}
