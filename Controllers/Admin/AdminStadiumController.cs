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
    public class AdminStadiumController : AdminBaseController
    {
        public AdminStadiumController(Connection db, UserManager<ApplicationUser> userManager)
            : base(db, userManager) { }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> UpdateStadiumRequestStatus([FromBody] RequestStatusJsonDto dto)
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
                "GET_STADIUM_REQUEST_BY_ID",
                _db.CreateParams(("@Request_ID", dto.Id)),
                returnTable: true);

            if (requestTable == null || requestTable.Rows.Count == 0)
            {
                return NotFound(new { success = false, message = "Stadium request not found." });
            }

            var row = requestTable.Rows[0];
            var request = new StadiumRequest
            {
                Id = Convert.ToInt32(row["Request_ID"]),
                UserId = row["User_ID"] != DBNull.Value && Guid.TryParse(row["User_ID"].ToString(), out var parsedUid)
                    ? parsedUid
                    : null,
                Request_Type = row["Request_Type"] as string,
                Stadium_ID = row["Stadium_ID"] != DBNull.Value ? Convert.ToInt32(row["Stadium_ID"]) : null,
                Stadium_Name = row["Stadium_Name"] as string,
                Description = row["Description"] as string,
                Stadium_IMG = row["Stadium_IMG"] as string,
                Map_Url = row["Map_Url"] as string,
                Stadium_Location = requestTable.Columns.Contains("Stadium_Location") ? row["Stadium_Location"] as string : null,
                Capacity = row["Capacity"] != DBNull.Value ? Convert.ToInt32(row["Capacity"]) : null,
                ZoneA = row["ZoneA"] != DBNull.Value ? Convert.ToInt32(row["ZoneA"]) : null,
                ZoneB = row["ZoneB"] != DBNull.Value ? Convert.ToInt32(row["ZoneB"]) : null,
                Status = row["Status"] as string
            };

            if (!string.Equals(request.Status?.Trim(), "Pending", StringComparison.OrdinalIgnoreCase))
            {
                return BadRequest(new { success = false, message = $"This request has already been {request.Status?.ToLowerInvariant() ?? "processed"}." });
            }

            string newStatus;
            string? finalRejectedReason;

            if (string.Equals(normalizedAction, "Approve", StringComparison.OrdinalIgnoreCase))
            {
                newStatus = "Approved";
                finalRejectedReason = null;

                string? approvalError = await ApplyStadiumApproval(request, adminUserId);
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

            DateTime reviewTimestamp = DateTime.Now;
            SqlParameter[] statusParams = _db.CreateParams(
                ("@Request_ID", request.Id),
                ("@Status", newStatus),
                ("@Rejected_Reason", (object?)finalRejectedReason ?? DBNull.Value),
                ("@Updated_Date", reviewTimestamp),
                ("@Updated_UID", adminUserId)
            );

            await _db.ExecuteDB("UPDATE_STADIUM_REQUEST_STATUS", statusParams);

            return Json(new
            {
                success = true,
                id = request.Id,
                status = newStatus,
                message = $"Stadium request has been {newStatus.ToLowerInvariant()} successfully."
            });
        }

        private async Task<string?> ApplyStadiumApproval(StadiumRequest request, Guid adminUserId)
        {
            DateTime reviewTimestamp = DateTime.Now;
            string? requestType = request.Request_Type?.Trim();

            if (string.Equals(requestType, "NewStadium", StringComparison.OrdinalIgnoreCase))
            {
                SqlParameter[] insertParams = _db.CreateParams(
                    ("@User_ID", (object?)request.UserId ?? DBNull.Value),
                    ("@Stadium_Name", (object?)request.Stadium_Name ?? DBNull.Value),
                    ("@Stadium_IMG", (object?)request.Stadium_IMG ?? DBNull.Value),
                    ("@Map_Url", (object?)request.Map_Url ?? DBNull.Value),
                    ("@Description", (object?)request.Description ?? DBNull.Value),
                    ("@Inactive", false),
                    ("@Created_Date", reviewTimestamp),
                    ("@Updated_Date", reviewTimestamp),
                    ("@Updated_UID", adminUserId),
                    ("@Capacity", request.Capacity ?? 0),
                    ("@ZoneA", request.ZoneA ?? 0),
                    ("@ZoneB", request.ZoneB ?? 0)
                );

                await _db.ExecuteDB("ADD_STADIUM", insertParams);
                return null;
            }

            if (string.Equals(requestType, "EditStadium", StringComparison.OrdinalIgnoreCase))
            {
                if (!request.Stadium_ID.HasValue || request.Stadium_ID.Value <= 0)
                {
                    return "Cannot update stadium: Stadium ID is missing or invalid for this request.";
                }

                SqlParameter[] editParams = _db.CreateParams(
                    ("@Stadium_ID", request.Stadium_ID.Value),
                    ("@Stadium_Name", (object?)request.Stadium_Name ?? DBNull.Value),
                    ("@Stadium_IMG", (object?)request.Stadium_IMG ?? DBNull.Value),
                    ("@Map_Url", (object?)request.Map_Url ?? DBNull.Value),
                    ("@Description", (object?)request.Description ?? DBNull.Value),
                    ("@Updated_UID", adminUserId),
                    ("@Updated_Date", reviewTimestamp),
                    ("@Capacity", request.Capacity ?? 0),
                    ("@ZoneA", request.ZoneA ?? 0),
                    ("@ZoneB", request.ZoneB ?? 0),
                    ("@Stadium_Location", (object?)request.Stadium_Location ?? DBNull.Value)
                );

                await _db.ExecuteDB("ADMIN_EDIT_STADIUM", editParams);
                return null;
            }

            return "Invalid request type for approval.";
        }
    }
}