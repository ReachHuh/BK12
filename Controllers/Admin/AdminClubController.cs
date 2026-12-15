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
    public class AdminClubController : AdminBaseController
    {
        private const string RequestsView = "~/Views/Admin/Requests.cshtml";

        public AdminClubController(Connection db, UserManager<ApplicationUser> userManager)
            : base(db, userManager) { }

        [HttpGet]
        public async Task<IActionResult> Requests()
        {
            var allRequests = await LoadAllClubRequestsAsync();
            return View(RequestsView, allRequests);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> GetClubRequestsJson()
        {
            if (!IsAjaxRequest)
            {
                return BadRequest(new { success = false, message = "Invalid AJAX request." });
            }

            var allRequests = await LoadAllClubRequestsAsync();

            var items = allRequests.Select(r => new
            {
                club_ID = r.Club_ID,
                requestCode = $"R-{r.Club_ID:D3}",
                username = r.Username ?? "Unknown",
                clubName = r.ClubName ?? string.Empty,
                description = r.Description ?? string.Empty,
                logo_Url = r.Logo_Url ?? string.Empty,
                submittedDate = r.SubmittedDate.ToLocalTime().ToString("MMM d, yyyy - h:mm tt"),
                reviewedDate = r.ReviewedDate.HasValue
                    ? r.ReviewedDate.Value.ToLocalTime().ToString("MMM d, yyyy - h:mm tt")
                    : "-",
                reviewedBy = string.IsNullOrWhiteSpace(r.ReviewedBy) ? "-" : r.ReviewedBy,
                status = string.IsNullOrWhiteSpace(r.Status) ? "Pending" : r.Status,
                rejectedReason = r.RejectedReason ?? string.Empty
            });

            return Json(new { success = true, items });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> UpdateRequestStatus([FromBody] RequestStatusJsonDto dto)
        {
            if (!TryValidateAjaxJson(out var errorResult))
            {
                return errorResult!;
            }

            string normalizedAction = dto.ActionType.Trim();
            string? trimmedReason = string.IsNullOrWhiteSpace(dto.RejectedReason) ? null : dto.RejectedReason.Trim();

            if (string.Equals(normalizedAction, "Reject", StringComparison.OrdinalIgnoreCase) && trimmedReason == null)
            {
                return BadRequest(new { success = false, message = "Please provide a rejection reason." });
            }

            var requestTable = (DataTable)await _db.ExecuteDB(
                "GET_CLUB_REQUEST_BY_ID",
                _db.CreateParams(("@Club_Request_ID", dto.Id)),
                returnTable: true);

            if (requestTable == null || requestTable.Rows.Count == 0)
            {
                return NotFound(new { success = false, message = "Club request not found." });
            }

            var row = requestTable.Rows[0];
            var request = new ClubRequest
            {
                Id = Convert.ToInt32(row["Club_Request_ID"]),
                UserId = row["User_ID"] != DBNull.Value && Guid.TryParse(row["User_ID"].ToString(), out var parsedUid)
                    ? parsedUid
                    : null,
                Request_Type = row["Request_Type"] as string,
                ClubId = row["Club_ID"] != DBNull.Value ? Convert.ToInt32(row["Club_ID"]) : null,
                ClubName = row["Club_Name"] as string,
                Description = row["Description"] as string,
                Logo_Url = row["Logo_Url"] as string,
                Status = row["Status"] as string
            };

            if (!string.Equals(request.Status?.Trim(), "Pending", StringComparison.OrdinalIgnoreCase))
            {
                return BadRequest(new { success = false, message = $"This request has already been {request.Status?.ToLowerInvariant() ?? "processed"}." });
            }

            DateTime reviewTimestamp = DateTime.Now;
            string adminUsername = User.Identity?.Name ?? "Admin";
            string newStatus;
            string? finalRejectedReason;

            if (string.Equals(normalizedAction, "Approve", StringComparison.OrdinalIgnoreCase))
            {
                newStatus = "Approved";
                finalRejectedReason = null;

                string? approvalError = await ApplyClubApproval(request, reviewTimestamp, dto.OwnerUserId);
                if (approvalError != null)
                {
                    return BadRequest(new { success = false, message = approvalError });
                }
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

            SqlParameter[] statusParams = _db.CreateParams(
                ("@Club_Request_ID", request.Id),
                ("@Status", newStatus),
                ("@Reviewed_by", adminUsername),
                ("@Rejected_Reason", (object?)finalRejectedReason ?? DBNull.Value),
                ("@Updated_Date", reviewTimestamp)
            );

            await _db.ExecuteDB("UPDATE_CLUB_REQUEST_STATUS", statusParams);

            return Json(new
            {
                success = true,
                id = request.Id,
                status = newStatus,
                message = $"Club request has been {newStatus.ToLowerInvariant()}."
            });
        }

        [HttpGet]
        public async Task<IActionResult> GetEligibleClubOwners()
        {
            var eligibleOwners = await LoadEligibleClubOwnersAsync();
            return Json(new
            {
                success = true,
                items = eligibleOwners.Select(user => new
                {
                    id = user.Id,
                    displayName = string.IsNullOrWhiteSpace(user.UserName) ? user.Email : user.UserName,
                    email = user.Email
                })
            });
        }

        private async Task<List<ApplicationUser>> LoadEligibleClubOwnersAsync()
        {
            var clubOwners = await _userManager.GetUsersInRoleAsync("ClubOwner");
            var clubsTable = (DataTable)await _db.ExecuteDB("SHOW_ALL_CLUB_ADMIN", returnTable: true);
            var assignedOwnerIds = clubsTable.Rows.Cast<DataRow>()
                .Where(row => row.Table.Columns.Contains("User_ID") && row["User_ID"] != DBNull.Value)
                .Select(row => Guid.TryParse(row["User_ID"].ToString(), out var ownerId) ? ownerId : Guid.Empty)
                .Where(ownerId => ownerId != Guid.Empty)
                .ToHashSet();

            return clubOwners.Where(owner => !assignedOwnerIds.Contains(owner.Id)).ToList();
        }

        private async Task<List<ClubRequestViewModel>> LoadAllClubRequestsAsync()
        {
            var allRequests = new List<ClubRequestViewModel>();
            var table = (DataTable)await _db.ExecuteDB("GET_ALL_CLUB_REQUESTS", returnTable: true);

            if (table == null || table.Rows.Count == 0)
            {
                return allRequests;
            }

            var usersTable = (DataTable)await _db.ExecuteDB("IDENTITY_USERS_GET_ALL", returnTable: true);
            var userDict = usersTable.Rows.Cast<DataRow>()
                .ToDictionary(r => r["Id"].ToString()!, r => r["UserName"] as string ?? "Unknown", StringComparer.OrdinalIgnoreCase);

            foreach (DataRow row in table.Rows)
            {
                string userIdStr = row["User_ID"] != DBNull.Value ? row["User_ID"].ToString()!.Trim() : string.Empty;
                string username = !string.IsNullOrEmpty(userIdStr) && userDict.TryGetValue(userIdStr, out var foundName)
                    ? foundName
                    : "Unknown";

                string reviewedBy = row["Reviewed_By"] as string ?? string.Empty;

                allRequests.Add(new ClubRequestViewModel
                {
                    Club_ID = Convert.ToInt32(row["Club_Request_ID"]),
                    Username = username,
                    ClubName = row["Club_Name"] as string,
                    Description = row["Description"] as string,
                    Logo_Url = row["Logo_Url"] as string,
                    SubmittedDate = Convert.ToDateTime(row["Submitted_Date"]),
                    ReviewedDate = row["Updated_Date"] != DBNull.Value ? Convert.ToDateTime(row["Updated_Date"]) : null,
                    ReviewedBy = string.IsNullOrWhiteSpace(reviewedBy) ? "-" : reviewedBy,
                    Status = row["Status"] as string ?? "Pending",
                    RejectedReason = row["Rejected_Reason"] as string
                });
            }

            return allRequests;
        }

        private async Task<string?> ApplyClubApproval(ClubRequest request, DateTime reviewTimestamp, Guid? selectedOwnerId)
        {
            switch (request.Request_Type?.Trim())
            {
                case "NewClub":
                    {
                        if (!selectedOwnerId.HasValue || selectedOwnerId.Value == Guid.Empty)
                        {
                            return "Choose a ClubOwner who does not already have a club.";
                        }

                        var eligibleOwners = await LoadEligibleClubOwnersAsync();
                        var selectedOwner = eligibleOwners.FirstOrDefault(owner => owner.Id == selectedOwnerId.Value);
                        if (selectedOwner == null)
                        {
                            return "That ClubOwner already has a club or is no longer eligible. Refresh the page and choose another owner.";
                        }

                        Guid adminId = ResolveCurrentAdminGuid();
                        if (adminId == Guid.Empty)
                        {
                            return "Could not identify the admin approving this request.";
                        }

                        SqlParameter[] insertParams = _db.CreateParams(
                            ("@User_ID", selectedOwner.Id),
                            ("@Club_Name", (object?)request.ClubName ?? DBNull.Value),
                            ("@Logo_URL", (object?)request.Logo_Url ?? DBNull.Value),
                            ("@Description", (object?)request.Description ?? DBNull.Value),
                            ("@Created_Date", reviewTimestamp),
                            ("@Updated_UID", adminId),
                            ("@Updated_Date", reviewTimestamp)
                        );

                        try
                        {
                            await _db.ExecuteDB("INSERT_CLUB", insertParams);
                        }
                        catch (Exception ex) when (ex.ToString().Contains("IX_Clubs_User_ID", StringComparison.OrdinalIgnoreCase))
                        {
                            return "That ClubOwner already has a club. Refresh the page and choose another owner.";
                        }
                        return null;
                    }

                case "ClaimClub":
                    {
                        Guid assignedUserId = request.UserId ?? Guid.Empty;
                        if (assignedUserId == Guid.Empty)
                        {
                            return "The requesting ClubOwner could not be identified.";
                        }

                        if (!request.ClubId.HasValue || request.ClubId.Value <= 0)
                        {
                            return "Target club ID is missing for this claim request.";
                        }

                        SqlParameter[] updateParams = _db.CreateParams(
                            ("@Club_ID", request.ClubId.Value),
                            ("@User_ID", assignedUserId),
                            ("@Updated_UID", assignedUserId),
                            ("@Updated_Date", reviewTimestamp)
                        );

                        await _db.ExecuteDB("UPDATE_OWNER", updateParams);
                        return null;
                    }

                case "EditClub":
                    {
                        Guid assignedUserId = request.UserId ?? Guid.Empty;
                        if (assignedUserId == Guid.Empty)
                        {
                            return "The requesting ClubOwner could not be identified.";
                        }

                        if (!request.ClubId.HasValue || request.ClubId.Value <= 0)
                        {
                            return "Target club ID is missing for this edit request.";
                        }

                        SqlParameter[] editParams = _db.CreateParams(
                            ("@Club_ID", request.ClubId.Value),
                            ("@User_ID", assignedUserId),
                            ("@Club_Name", (object?)request.ClubName ?? DBNull.Value),
                            ("@Logo_URL", (object?)request.Logo_Url ?? DBNull.Value),
                            ("@Description", (object?)request.Description ?? DBNull.Value),
                            ("@Updated_UID", assignedUserId),
                            ("@Updated_Date", reviewTimestamp)
                        );

                        await _db.ExecuteDB("ADMIN_EDIT_CLUB_INFORMATION", editParams);
                        return null;
                    }

                default:
                    return "Invalid request type for approval.";
            }
        }
    }
}
