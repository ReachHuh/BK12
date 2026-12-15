using _bk12.Data;
using _bk12.DTOs;
using _bk12.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using System.Data;
using System.Security.Claims;
using ApplicationUser = _bk12.Data.ApplicationUser;

namespace _bk12.Controllers
{
    [Authorize(Roles = "Admin")]
    [Route("Admin/[action]")]
    public abstract class AdminBaseController : Controller
    {
        protected readonly Connection _db;
        protected readonly UserManager<ApplicationUser> _userManager;

        protected AdminBaseController(Connection db, UserManager<ApplicationUser> userManager)
        {
            _db = db;
            _userManager = userManager;
        }

        protected bool IsAjaxRequest =>
            string.Equals(Request.Headers["X-Requested-With"], "XMLHttpRequest", StringComparison.OrdinalIgnoreCase);

        protected bool TryValidateAjaxJson(out IActionResult? errorResult)
        {
            if (!IsAjaxRequest)
            {
                errorResult = BadRequest(new { success = false, message = "Invalid AJAX request." });
                return false;
            }

            if (!ModelState.IsValid)
            {
                string firstError = ModelState.Values
                    .SelectMany(v => v.Errors)
                    .Select(e => e.ErrorMessage)
                    .FirstOrDefault(m => !string.IsNullOrWhiteSpace(m)) ?? "Invalid request payload.";

                errorResult = BadRequest(new { success = false, message = firstError });
                return false;
            }

            errorResult = null;
            return true;
        }

        protected Guid ResolveCurrentAdminGuid()
        {
            Guid claimGuid = GetCurrentAdminGuid();
            if (claimGuid != Guid.Empty)
                return claimGuid;

            string? identityId = _userManager.GetUserId(User);
            return Guid.TryParse(identityId, out Guid parsedId) ? parsedId : Guid.Empty;
        }

        protected static object? GetCol(DataRow row, params string[] names)
        {
            foreach (var name in names)
            {
                if (row.Table.Columns.Contains(name) && row[name] != DBNull.Value)
                    return row[name];
            }
            return null;
        }

        protected Guid GetCurrentAdminGuid()
        {
            string? rawId = User.FindFirstValue(ClaimTypes.NameIdentifier)
                ?? User.FindFirstValue("UserId")
                ?? User.FindFirstValue("User_ID")
                ?? User.FindFirstValue("sub");

            return Guid.TryParse(rawId, out Guid guid) ? guid : Guid.Empty;
        }

        protected static string ResolveImagePath(DataRow row, DataTable table, string columnName, string defaultPath)
        {
            if (!table.Columns.Contains(columnName) || row[columnName] == DBNull.Value)
                return defaultPath;

            string path = row[columnName].ToString()?.Trim() ?? string.Empty;
            if (string.IsNullOrEmpty(path) || path.Equals("null", StringComparison.OrdinalIgnoreCase))
                return defaultPath;

            if (path.StartsWith("/", StringComparison.Ordinal))
                return path;

            if (Uri.TryCreate(path, UriKind.Absolute, out Uri? uri)
                && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps))
                return path;

            return "/" + path.TrimStart('/');
        }

        protected static int ResolveClubId(DataRow row, DataTable? clubsDt, params string[] idCols)
        {
            var rawId = GetCol(row, idCols);
            if (rawId != null && int.TryParse(rawId.ToString(), out int parsedId) && parsedId > 0)
                return parsedId;

            var rawName = GetCol(row, "Home_Club_Name", "Away_Club_Name", "Home_Club", "Away_Club")?.ToString();
            if (!string.IsNullOrWhiteSpace(rawName) && clubsDt != null)
            {
                foreach (DataRow c in clubsDt.Rows)
                {
                    string? cName = GetCol(c, "Club_Name")?.ToString();
                    if (string.Equals(cName?.Trim(), rawName.Trim(), StringComparison.OrdinalIgnoreCase))
                    {
                        return Convert.ToInt32(GetCol(c, "Club_ID") ?? 0);
                    }
                }
            }
            return 0;
        }

        protected static int ResolveStadiumId(DataRow row, DataTable? stadiumsDt)
        {
            var rawId = GetCol(row, "Stadium_ID", "StadiumId");
            if (rawId != null && int.TryParse(rawId.ToString(), out int parsedId) && parsedId > 0)
                return parsedId;

            var rawName = GetCol(row, "Stadium_Name", "Stadium")?.ToString();
            if (!string.IsNullOrWhiteSpace(rawName) && stadiumsDt != null)
            {
                foreach (DataRow s in stadiumsDt.Rows)
                {
                    string? sName = GetCol(s, "Stadium_Name")?.ToString();
                    if (string.Equals(sName?.Trim(), rawName.Trim(), StringComparison.OrdinalIgnoreCase))
                    {
                        return Convert.ToInt32(GetCol(s, "Stadium_ID") ?? 0);
                    }
                }
            }
            return 0;
        }

        protected static MatchRequest MapMatchRequest(DataRow row, DataTable table)
        {
            static int SafeInt(object? val, int fallback) =>
                val != null && int.TryParse(val.ToString(), out int n) ? n : fallback;

            static DateTime SafeDate(object? val, DateTime fallback) =>
                val != null && DateTime.TryParse(val.ToString(), out DateTime dt) ? dt : fallback;

            static string SafeString(object? val, string fallback) =>
                val != null && !string.IsNullOrWhiteSpace(val.ToString()) ? val.ToString()! : fallback;

            int homeClubId = SafeInt(GetCol(row, "Home_Club", "Home_Club_ID"), 0);
            int awayClubId = SafeInt(GetCol(row, "Away_Club", "Away_Club_ID"), 0);
            int stadiumId = SafeInt(GetCol(row, "Stadium_ID", "StadiumId"), 0);

            object? rawMatchId = GetCol(row, "Match_ID", "MatchId");
            int? matchId = rawMatchId != null && int.TryParse(rawMatchId.ToString(), out int parsedMatchId)
                ? parsedMatchId
                : null;

            return new MatchRequest
            {
                Request_ID = SafeInt(GetCol(row, "Request_ID", "RequestId"), 0),
                Match_ID = matchId,
                Request_Type = SafeString(GetCol(row, "Request_Type"), "NewMatch"),

                Home_Club = homeClubId,
                Home_Club_Name = SafeString(GetCol(row, "Home_Club_Name"), $"Club #{homeClubId}"),
                Home_Logo = ResolveImagePath(row, table, "Home_Logo", "/images/default-club.png"),

                Away_Club = awayClubId,
                Away_Club_Name = SafeString(GetCol(row, "Away_Club_Name"), $"Club #{awayClubId}"),
                Away_Logo = ResolveImagePath(row, table, "Away_Logo", "/images/default-club.png"),

                Stadium_ID = stadiumId,
                Stadium_Name = SafeString(GetCol(row, "Stadium_Name"), $"Stadium #{stadiumId}"),
                Stadium_IMG = ResolveImagePath(row, table, "Stadium_IMG", "/images/default-stadium.png"),
                Stadium_Location = SafeString(GetCol(row, "Stadium_Location"), "Phnom Penh, Cambodia"),

                User_ID = SafeString(GetCol(row, "User_ID"), "System"),
                Schedule = SafeDate(GetCol(row, "Schedule"), DateTime.MinValue),
                Status = SafeString(GetCol(row, "Status"), "Pending"),
                Requested_Date = SafeDate(GetCol(row, "Requested_Date"), DateTime.MinValue),
                Add_Note = SafeString(GetCol(row, "Add_Note"), "No additional note provided.")
            };
        }
    }
}