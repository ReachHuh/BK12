using _bk12.Data;
using _bk12.DTOs;
using _bk12.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using System.Data;
using ApplicationUser = _bk12.Data.ApplicationUser;

namespace _bk12.Controllers
{
    public class AdminMatchController : AdminBaseController
    {
        private const string MatchEditView = "~/Views/Admin/MatchEdit.cshtml";

        public AdminMatchController(Connection db, UserManager<ApplicationUser> userManager)
            : base(db, userManager) { }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> GetMatchJson([FromBody] IdJsonDto dto)
        {
            if (!TryValidateAjaxJson(out var errorResult))
            {
                return errorResult!;
            }

            var dt = (DataTable)await _db.ExecuteDB(
                "GET_MATCH_BY_ID",
                _db.CreateParams(("@Match_ID", dto.Id)),
                returnTable: true);

            if (dt == null || dt.Rows.Count == 0)
            {
                return NotFound(new { success = false, message = "Match not found." });
            }

            var row = dt.Rows[0];
            DateTime schedule = row["Schedule"] != DBNull.Value ? Convert.ToDateTime(row["Schedule"]) : DateTime.Now;

            return Json(new
            {
                success = true,
                requestedBy = row["Requested_By_Username"]?.ToString() ?? "Unknown User",
                approvedBy = row["Approved_By_Username"]?.ToString() ?? "System Admin",
                dateStr = schedule.ToString("dd-MMM-yyyy"),
                timeStr = schedule.ToString("h:mm tt"),
                status = row["Status"]?.ToString() ?? "Upcoming",
                homeClubName = row["Home_Club_Name"]?.ToString() ?? "Home Club",
                homeClubLogo = row["Home_Club_Logo"]?.ToString() ?? "/images/default-club.png",
                awayClubName = row["Away_Club_Name"]?.ToString() ?? "Away Club",
                awayClubLogo = row["Away_Club_Logo"]?.ToString() ?? "/images/default-club.png",
                stadiumName = row["Stadium_Name"]?.ToString() ?? "Stadium",
                stadiumImg = row["Stadium_IMG"]?.ToString() ?? "/images/default-stadium.png",
                stadiumLocation = row["Stadium_Location"]?.ToString() ?? "Location unavailable",
                note = row["Add_Note"]?.ToString()
            });
        }

        [HttpGet]
        public async Task<IActionResult> MatchEdit(int id)
        {
            if (id <= 0)
                return RedirectToApprovedMatches();

            var clubsDt = (DataTable)await _db.ExecuteDB("GET_APPROVED_CLUBS", Array.Empty<SqlParameter>(), returnTable: true);
            var stadiumsDt = (DataTable)await _db.ExecuteDB("GET_APPROVED_STADIUMS", Array.Empty<SqlParameter>(), returnTable: true);

            SqlParameter[] matchParams = _db.CreateParams(("@Match_ID", id));
            var matchDt = (DataTable)await _db.ExecuteDB("GET_MATCH_BY_ID", matchParams, returnTable: true);

            if (matchDt == null || matchDt.Rows.Count == 0)
            {
                TempData["Error"] = $"Match #{id} was not found.";
                return RedirectToApprovedMatches();
            }

            DataRow row = matchDt.Rows[0];

            int homeClubId = ResolveClubId(row, clubsDt, "Home_Club_ID", "HomeClubId", "Home_Club");
            int awayClubId = ResolveClubId(row, clubsDt, "Away_Club_ID", "AwayClubId", "Away_Club");
            int stadiumId = ResolveStadiumId(row, stadiumsDt);

            DateTime schedule = DateTime.Now.AddDays(1);
            var schedVal = GetCol(row, "Schedule", "Match_Date", "MatchDate", "Date");
            if (schedVal != null && DateTime.TryParse(schedVal.ToString(), out DateTime parsedSched))
                schedule = parsedSched;

            bool inactive = false;
            var inactiveVal = GetCol(row, "Inactive", "IsInactive");
            if (inactiveVal != null)
                inactive = inactiveVal is bool b ? b : Convert.ToInt32(inactiveVal) != 0;

            string note = GetCol(row, "Add_Note", "Note", "Notes")?.ToString() ?? string.Empty;
            string userIdStr = GetCol(row, "User_ID", "UserId", "Requested_By_UID")?.ToString() ?? Guid.Empty.ToString();

            ViewBag.ClubsTable = clubsDt;
            ViewBag.StadiumsTable = stadiumsDt;
            ViewBag.Match_ID = Convert.ToInt32(GetCol(row, "Match_ID", "MatchId") ?? id);
            ViewBag.Home_Club = homeClubId;
            ViewBag.Away_Club = awayClubId;
            ViewBag.Stadium_ID = stadiumId;
            ViewBag.User_ID = userIdStr;
            ViewBag.Schedule = schedule;
            ViewBag.Inactive = inactive;
            ViewBag.Add_Note = note;
            ViewBag.StatusText = GetCol(row, "Status")?.ToString() ?? (inactive ? "Inactive" : "Active");

            return View(MatchEditView);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> MatchEdit(int Match_ID, int Home_Club, int Away_Club, int Stadium_ID, Guid User_ID, DateTime Schedule, string? Add_Note)
        {
            if (!IsValidMatchSelection(Match_ID, Home_Club, Away_Club, Stadium_ID, out string? selectionError))
            {
                if (AjaxFormResponse.IsAjax(Request)) return AjaxFormResponse.Failure(this, selectionError!);
                return BackToMatchEdit(Match_ID, selectionError!);
            }

            if (DateTime.Now >= Schedule)
            {
                if (AjaxFormResponse.IsAjax(Request)) return AjaxFormResponse.Failure(this, "Match schedule must be in the future.");
                return BackToMatchEdit(Match_ID, "Match schedule must be in the future.");
            }

            Guid updatedUid = ResolveCurrentAdminGuid();
            if (updatedUid == Guid.Empty)
            {
                if (AjaxFormResponse.IsAjax(Request)) return AjaxFormResponse.Failure(this, "Admin user ID (GUID) was not found in claims.");
                return BackToMatchEdit(Match_ID, "Admin user ID (GUID) was not found in claims.");
            }

            Guid ownerId = await ResolveMatchOwnerId(Match_ID);
            if (ownerId == Guid.Empty)
            {
                ownerId = User_ID != Guid.Empty ? User_ID : updatedUid;
            }

            var (success, resultCode) = await ExecuteEditMatch(Match_ID, Home_Club, Away_Club, Stadium_ID, ownerId, Schedule, updatedUid, Add_Note);

            if (!success)
            {
                var message = MapEditMatchError(resultCode, "Unable to update match.");
                if (AjaxFormResponse.IsAjax(Request)) return AjaxFormResponse.Failure(this, message);
                return BackToMatchEdit(Match_ID, message);
            }

            TempData["Success"] = "Match updated successfully.";
            if (AjaxFormResponse.IsAjax(Request)) return AjaxFormResponse.Success(this, TempData["Success"]!.ToString()!, Url.Action("Approved", "Admin", new { tab = "matches" }));
            return RedirectToApprovedMatches();
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> UpdateMatch(int Match_ID, int Home_Club, int Away_Club, int Stadium_ID, DateTime Schedule, string? Add_Note, Guid? User_ID = null)
        {
            if (!IsValidMatchSelection(Match_ID, Home_Club, Away_Club, Stadium_ID, out string? selectionError))
                return RedirectToApprovedMatches(error: selectionError);

            Guid updatedUid = ResolveCurrentAdminGuid();
            if (updatedUid == Guid.Empty)
            {
                return RedirectToApprovedMatches(error: "Unable to identify the current admin user.");
            }

            Guid targetUserId = await ResolveMatchOwnerId(Match_ID);
            if (targetUserId == Guid.Empty)
            {
                targetUserId = User_ID ?? updatedUid;
            }

            var (success, resultCode) = await ExecuteEditMatch(Match_ID, Home_Club, Away_Club, Stadium_ID, targetUserId, Schedule, updatedUid, Add_Note);

            if (!success)
            {
                return RedirectToApprovedMatches(error: MapEditMatchError(resultCode, "Unable to update match."));
            }

            TempData["Success"] = "Match updated successfully.";
            return RedirectToApprovedMatches();
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ToggleMatchStatus(int id, string? returnTo)
        {
            if (id <= 0)
            {
                if (AjaxFormResponse.IsAjax(Request)) return AjaxFormResponse.Failure(this, "Invalid match ID.");
                TempData["Error"] = "Invalid match ID.";
                return RedirectToApprovedMatches();
            }

            Guid updatedUid = ResolveCurrentAdminGuid();
            if (updatedUid == Guid.Empty)
            {
                if (AjaxFormResponse.IsAjax(Request)) return AjaxFormResponse.Failure(this, "Admin user ID (GUID) was not found in claims.");
                TempData["Error"] = "Admin user ID (GUID) was not found in claims.";
                return RedirectToMatchDestination(id, returnTo);
            }

            SqlParameter[] parameters = _db.CreateParams(
                ("@Match_ID", id),
                ("@Updated_UID", updatedUid)
            );

            await _db.ExecuteDB("TOGGLE_MATCH_STATUS", parameters, returnTable: false);

            TempData["Success"] = $"Match #{id} status updated successfully.";
            if (AjaxFormResponse.IsAjax(Request))
                return AjaxFormResponse.Success(this, TempData["Success"]!.ToString()!, reload: true);
            return RedirectToMatchDestination(id, returnTo);
        }

        private IActionResult RedirectToMatchDestination(int matchId, string? returnTo)
        {
            return string.Equals(returnTo, "edit", StringComparison.OrdinalIgnoreCase)
                ? RedirectToAction(nameof(MatchEdit), new { id = matchId })
                : RedirectToApprovedMatches();
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> UpdateMatchRequestStatus([FromBody] RequestStatusJsonDto dto)
        {
            if (!TryValidateAjaxJson(out var errorResult))
            {
                return errorResult!;
            }

            Guid adminUserId = ResolveCurrentAdminGuid();
            if (adminUserId == Guid.Empty)
            {
                return BadRequest(new { success = false, message = "Unable to identify the current admin user." });
            }

            string normalizedAction = dto.ActionType.Trim();
            string? trimmedReason = string.IsNullOrWhiteSpace(dto.RejectedReason) ? null : dto.RejectedReason.Trim();

            if (string.Equals(normalizedAction, "Reject", StringComparison.OrdinalIgnoreCase) && trimmedReason == null)
            {
                return BadRequest(new { success = false, message = "Please provide a rejection reason." });
            }

            var requestTable = (DataTable)await _db.ExecuteDB(
                "GET_MATCH_REQUEST_BY_ID",
                _db.CreateParams(("@Request_ID", dto.Id)),
                returnTable: true);

            if (requestTable == null || requestTable.Rows.Count == 0)
            {
                return NotFound(new { success = false, message = "Match request not found." });
            }

            var matchRequest = MapMatchRequest(requestTable.Rows[0], requestTable);

            if (!string.Equals(matchRequest.Status?.Trim(), "Pending", StringComparison.OrdinalIgnoreCase))
            {
                return BadRequest(new { success = false, message = $"This request has already been {matchRequest.Status?.ToLowerInvariant() ?? "processed"}." });
            }

            string newStatus;
            string? finalRejectedReason;
            DateTime reviewTimestamp = DateTime.Now;

            if (string.Equals(normalizedAction, "Approve", StringComparison.OrdinalIgnoreCase))
            {
                newStatus = "Approved";
                finalRejectedReason = null;
                await ApplyMatchApproval(matchRequest, adminUserId, reviewTimestamp);
            }
            else if (string.Equals(normalizedAction, "Reject", StringComparison.OrdinalIgnoreCase))
            {
                newStatus = "Rejected";
                finalRejectedReason = trimmedReason;
            }
            else
            {
                return BadRequest(new { success = false, message = "Invalid action type." });
            }

            await UpdateMatchRequestStatusInDb(matchRequest, newStatus, finalRejectedReason, adminUserId, reviewTimestamp);

            return Json(new
            {
                success = true,
                id = matchRequest.Request_ID,
                status = newStatus,
                message = $"Match request has been {newStatus.ToLowerInvariant()} successfully."
            });
        }

        private async Task ApplyMatchApproval(MatchRequest matchRequest, Guid adminUserId, DateTime reviewTimestamp)
        {
            if (string.Equals(matchRequest.Request_Type?.Trim(), "NewMatch", StringComparison.OrdinalIgnoreCase))
            {
                SqlParameter[] insertParams = _db.CreateParams(
                    ("@Home_Club", matchRequest.Home_Club),
                    ("@Away_Club", matchRequest.Away_Club),
                    ("@Stadium_ID", matchRequest.Stadium_ID),
                    ("@User_ID", matchRequest.User_ID),
                    ("@Schedule", matchRequest.Schedule),
                    ("@Updated_Date", reviewTimestamp),
                    ("@Updated_UID", adminUserId),
                    ("@Add_Note", (object?)matchRequest.Add_Note ?? DBNull.Value)
                );

                await _db.ExecuteDB("ADD_MATCH", insertParams);
            }
        }

        private async Task UpdateMatchRequestStatusInDb(MatchRequest matchRequest, string newStatus, string? finalRejectedReason, Guid adminUserId, DateTime reviewTimestamp)
        {
            bool isEditRequest = string.Equals(matchRequest.Request_Type?.Trim(), "EditMatchRequest", StringComparison.OrdinalIgnoreCase);

            var statusParams = new List<(string Name, object? Value)>
            {
                ("@Request_ID", matchRequest.Request_ID),
                ("@Match_ID", matchRequest.Match_ID ?? matchRequest.Request_ID),
                ("@Status", newStatus),
                ("@Rejected_Reason", (object?)finalRejectedReason ?? DBNull.Value),
                ("@Updated_Date", reviewTimestamp),
                ("@Updated_UID", adminUserId),
                ("@Add_Note", (object?)matchRequest.Add_Note ?? DBNull.Value)
            };

            if (isEditRequest)
            {
                statusParams.Add(("@Home_Club", matchRequest.Home_Club));
                statusParams.Add(("@Away_Club", matchRequest.Away_Club));
                statusParams.Add(("@Stadium_ID", matchRequest.Stadium_ID));
                statusParams.Add(("@User_ID", matchRequest.User_ID));
                statusParams.Add(("@Schedule", matchRequest.Schedule));
            }

            await _db.ExecuteDB("UPDATE_MATCH_REQUEST_STATUS", _db.CreateParams(statusParams.ToArray()));
        }

        private async Task<(bool Success, string ResultCode)> ExecuteEditMatch(
            int matchId, int homeClub, int awayClub, int stadiumId, Guid userId,
            DateTime schedule, Guid updatedUid, string? addNote)
        {
            SqlParameter[] parameters = _db.CreateParams(
                ("@Match_ID", matchId),
                ("@Home_Club", homeClub),
                ("@Away_Club", awayClub),
                ("@Stadium_ID", stadiumId),
                ("@User_ID", userId),
                ("@Schedule", schedule),
                ("@Updated_Date", DateTime.Now),
                ("@Updated_UID", updatedUid),
                ("@Add_Note", (object?)addNote ?? DBNull.Value)
            );

            var resultDt = (DataTable)await _db.ExecuteDB("EDIT_MATCH", parameters, returnTable: true);

            if (resultDt == null || resultDt.Rows.Count == 0)
                return (false, string.Empty);

            DataRow r = resultDt.Rows[0];
            var sVal = GetCol(r, "Success");
            bool success = sVal != null && Convert.ToInt32(sVal) == 1;
            string resultCode = GetCol(r, "Result")?.ToString() ?? string.Empty;

            return (success, resultCode);
        }

        private async Task<Guid> ResolveMatchOwnerId(int matchId)
        {
            SqlParameter[] lookupParams = _db.CreateParams(("@Match_ID", matchId));
            var matchDt = (DataTable)await _db.ExecuteDB("GET_MATCH_BY_ID", lookupParams, returnTable: true);
            if (matchDt != null && matchDt.Rows.Count > 0 && matchDt.Rows[0]["User_ID"] != DBNull.Value)
            {
                return Guid.TryParse(matchDt.Rows[0]["User_ID"].ToString(), out Guid ownerGuid) ? ownerGuid : Guid.Empty;
            }
            return Guid.Empty;
        }

        private static bool IsValidMatchSelection(int matchId, int homeClub, int awayClub, int stadiumId, out string? error)
        {
            if (matchId <= 0 || homeClub <= 0 || awayClub <= 0 || stadiumId <= 0)
            {
                error = "Please select valid Home Club, Away Club, and Stadium.";
                return false;
            }

            if (homeClub == awayClub)
            {
                error = "Home club and away club cannot be the same.";
                return false;
            }

            error = null;
            return true;
        }

        private static string MapEditMatchError(string resultCode, string fallback)
        {
            return resultCode switch
            {
                "INVALID_SCHEDULE" => "Cannot edit a match scheduled in the past.",
                "STADIUM_UNAVAILABLE" => "Stadium has a conflicting match or request within 4 hours.",
                "MATCH_NOT_UPDATED" => "Match row was not updated.",
                _ => fallback
            };
        }

        private IActionResult BackToMatchEdit(int matchId, string error)
        {
            TempData["Error"] = error;
            return RedirectToAction(nameof(MatchEdit), new { id = matchId });
        }

        private IActionResult RedirectToApprovedMatches(string? error = null)
        {
            if (error != null)
            {
                TempData["Error"] = error;
            }
            return RedirectToAction("Approved", "Admin", new { tab = "matches" });
        }
    }
}
