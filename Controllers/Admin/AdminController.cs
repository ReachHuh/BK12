using _bk12.Data;
using _bk12.Models;
using _bk12.Services;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using System.Data;
using ApplicationUser = _bk12.Data.ApplicationUser;

namespace _bk12.Controllers
{
    public class AdminController : AdminBaseController
    {
        private const string ApprovedView = "~/Views/Admin/Approved.cshtml";
        private const string ApprovalsView = "~/Views/Admin/Approvals.cshtml";

        public AdminController(Connection db, UserManager<ApplicationUser> userManager)
            : base(db, userManager) { }

        [HttpGet]
        public async Task<IActionResult> Approved(string tab = "clubs")
        {
            ViewBag.CurrentTab = NormalizeTab(tab);

            var clubTable = (DataTable)await _db.ExecuteDB("SHOW_ALL_CLUB_ADMIN", returnTable: true);
            var clubList = new List<Club>();
            foreach (DataRow row in clubTable.Rows)
            {
                clubList.Add(Global.MapClubFromRow(row));
            }
            ViewBag.Clubs = clubList;

            var stadiumTable = (DataTable)await _db.ExecuteDB("GET_ALL_STADIUMS", returnTable: true);
            ViewBag.StadiumsTable = stadiumTable;

            var matchTable = (DataTable)await _db.ExecuteDB("SHOW_ALL_MATCH_ADMIN", returnTable: true);
            ViewBag.MatchTable = matchTable;

            return View(ApprovedView);
        }

        [HttpGet]
        public async Task<IActionResult> Approvals(string tab = "clubs")
        {
            tab = NormalizeTab(tab);
            ViewBag.CurrentTab = tab;

            var clubTable = (DataTable)await _db.ExecuteDB("GET_PENDING_CLUB_REQUESTS", null, returnTable: true);
            var pendingClubs = new List<ClubRequest>();
            foreach (DataRow row in clubTable.Rows)
            {
                pendingClubs.Add(new ClubRequest
                {
                    Id = Convert.ToInt32(row["Club_Request_ID"]),
                    UserName = row["UserName"] as string,
                    Request_Type = row["Request_Type"] as string,
                    ClubId = row["Club_ID"] != DBNull.Value ? (int?)Convert.ToInt32(row["Club_ID"]) : null,
                    ClubName = row["Club_Name"] as string,
                    Description = row["Description"] as string,
                    Status = row["Status"] as string,
                    SubmittedDate = Convert.ToDateTime(row["Submitted_Date"]),
                    Logo_Url = row["Logo_Url"] as string
                });
            }
            ViewBag.ClubRequests = pendingClubs;

            ViewBag.StadiumRequests = (DataTable)await _db.ExecuteDB("GET_PENDING_STADIUM_REQUEST", null, returnTable: true);

            var matchTable = (DataTable)await _db.ExecuteDB("GET_ALL_MATCH_REQUESTS_ADMIN", null, returnTable: true);
            var matchRequests = new List<MatchRequest>();
            foreach (DataRow row in matchTable.Rows)
            {
                matchRequests.Add(MapMatchRequest(row, matchTable));
            }
            ViewBag.MatchRequests = matchRequests;

            return View(ApprovalsView);
        }

        private static string NormalizeTab(string? tab)
        {
            return tab?.ToLower() switch
            {
                "stadiums" => "stadiums",
                "matches" => "matches",
                _ => "clubs"
            };
        }
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> GetAllRequestsJson(string? tab = null)
        {
            if (!IsAjaxRequest)
            {
                return BadRequest(new { success = false, message = "Invalid request." });
            }

            string requestedTab = NormalizeTab(tab);
            var clubTable = requestedTab == "clubs"
                ? (DataTable)await _db.ExecuteDB("GET_ALL_CLUB_REQUESTS", returnTable: true)
                : null;
            var stadiumTable = requestedTab == "stadiums"
                ? (DataTable)await _db.ExecuteDB("GET_ALL_STADIUM_REQUESTS", returnTable: true)
                : null;
            var matchTable = requestedTab == "matches"
                ? (DataTable)await _db.ExecuteDB("GET_ALL_MATCH_REQUESTS_ADMIN", returnTable: true)
                : null;

            var referencedUserIds = new HashSet<Guid>();
            AddReferencedUserIds(clubTable, referencedUserIds, "User_ID", "Reviewed_By");
            AddReferencedUserIds(stadiumTable, referencedUserIds, "User_ID", "Updated_UID");
            AddReferencedUserIds(matchTable, referencedUserIds, "User_ID", "Updated_UID");
            var usersTable = (DataTable)await _db.ExecuteDB("IDENTITY_USERS_GET_ALL", returnTable: true);
            var userDict = usersTable.Rows.Cast<DataRow>()
                .Where(row => Guid.TryParse(row["Id"]?.ToString(), out var id) && referencedUserIds.Contains(id))
                .ToDictionary(row => row["Id"].ToString()!, row => row["UserName"] as string ?? "Unknown", StringComparer.OrdinalIgnoreCase);

            var clubs = new List<object>();
            if (clubTable != null)
            {
                foreach (DataRow row in clubTable.Rows)
                {
                    var userIdStr = row["User_ID"] != DBNull.Value ? row["User_ID"].ToString()!.Trim() : string.Empty;
                    string username = !string.IsNullOrEmpty(userIdStr) && userDict.TryGetValue(userIdStr, out var foundClubUser)
                        ? foundClubUser
                        : (row.Table.Columns.Contains("UserName") && row["UserName"] != DBNull.Value ? row["UserName"].ToString()! : "Unknown");

                    int reqId = Convert.ToInt32(row["Club_Request_ID"]);
                    DateTime submitted = Convert.ToDateTime(row["Submitted_Date"]);
                    DateTime? reviewed = row.Table.Columns.Contains("Updated_Date") && row["Updated_Date"] != DBNull.Value
                        ? Convert.ToDateTime(row["Updated_Date"])
                        : null;

                    clubs.Add(new
                    {
                        id = reqId,
                        code = $"R-{reqId:D3}",
                        username,
                        name = row["Club_Name"] as string ?? string.Empty,
                        requestType = row.Table.Columns.Contains("Request_Type") ? row["Request_Type"] as string ?? "" : "",
                        description = row["Description"] as string ?? string.Empty,
                        logo = row["Logo_Url"] as string ?? string.Empty,
                        submittedDate = submitted.ToLocalTime().ToString("MMM d, yyyy - h:mm tt"),
                        reviewedDate = reviewed.HasValue ? reviewed.Value.ToLocalTime().ToString("MMM d, yyyy - h:mm tt") : "-",
                        reviewedBy = row.Table.Columns.Contains("Reviewed_By") && !string.IsNullOrWhiteSpace(row["Reviewed_By"] as string)
                            ? row["Reviewed_By"] as string
                            : "-",
                        status = row["Status"] as string ?? "Pending",
                        rejectedReason = row.Table.Columns.Contains("Rejected_Reason") ? row["Rejected_Reason"] as string ?? string.Empty : string.Empty
                    });
                }
            }

            var stadiums = new List<object>();
            if (stadiumTable != null)
            {
                foreach (DataRow row in stadiumTable.Rows)
                {
                    var userIdStr = row["User_ID"] != DBNull.Value ? row["User_ID"].ToString()!.Trim() : string.Empty;
                    string username = !string.IsNullOrEmpty(userIdStr) && userDict.TryGetValue(userIdStr, out var foundStadiumUser)
                        ? foundStadiumUser
                        : (!string.IsNullOrEmpty(userIdStr) ? userIdStr : "Unknown");

                    int reqId = Convert.ToInt32(row["Request_ID"]);
                    DateTime submitted = Convert.ToDateTime(row["Request_Date"]);
                    DateTime? reviewed = row.Table.Columns.Contains("Updated_Date") && row["Updated_Date"] != DBNull.Value
                        ? Convert.ToDateTime(row["Updated_Date"])
                        : null;
                    string? updatedUidStr = row.Table.Columns.Contains("Updated_UID") && row["Updated_UID"] != DBNull.Value
                        ? row["Updated_UID"].ToString()!.Trim()
                        : null;
                    string reviewedBy = !string.IsNullOrEmpty(updatedUidStr) && userDict.TryGetValue(updatedUidStr, out var foundReviewer)
                        ? foundReviewer
                        : (!string.IsNullOrWhiteSpace(updatedUidStr) ? updatedUidStr : "-");

                    int capacity = row.Table.Columns.Contains("Capacity") && row["Capacity"] != DBNull.Value ? Convert.ToInt32(row["Capacity"]) : 0;
                    int zoneA = row.Table.Columns.Contains("ZoneA") && row["ZoneA"] != DBNull.Value ? Convert.ToInt32(row["ZoneA"]) : 0;
                    int zoneB = row.Table.Columns.Contains("ZoneB") && row["ZoneB"] != DBNull.Value ? Convert.ToInt32(row["ZoneB"]) : 0;

                    stadiums.Add(new
                    {
                        id = reqId,
                        code = $"SR-{reqId:D3}",
                        username,
                        name = row["Stadium_Name"] as string ?? string.Empty,
                        requestType = row.Table.Columns.Contains("Request_Type") ? row["Request_Type"] as string ?? "" : "",
                        capacityText = $"{capacity:N0} (A: {zoneA}, B: {zoneB})",
                        description = row.Table.Columns.Contains("Description") ? row["Description"] as string ?? string.Empty : string.Empty,
                        logo = row.Table.Columns.Contains("Stadium_IMG") ? row["Stadium_IMG"] as string ?? string.Empty : string.Empty,
                        submittedDate = submitted.ToLocalTime().ToString("MMM d, yyyy - h:mm tt"),
                        reviewedDate = reviewed.HasValue ? reviewed.Value.ToLocalTime().ToString("MMM d, yyyy - h:mm tt") : "-",
                        reviewedBy,
                        status = row["Status"] as string ?? "Pending",
                        rejectedReason = row.Table.Columns.Contains("Rejected_Reason") ? row["Rejected_Reason"] as string ?? string.Empty : string.Empty
                    });
                }
            }

            var matches = new List<object>();
            if (matchTable != null)
            {
                foreach (DataRow row in matchTable.Rows)
                {
                    var mr = MapMatchRequest(row, matchTable);
                    var reqDate = row.Table.Columns.Contains("Requested_Date") && row["Requested_Date"] != DBNull.Value
                        ? Convert.ToDateTime(row["Requested_Date"]).ToLocalTime().ToString("MMM d, yyyy - h:mm tt")
                        : "-";
                    var revDate = row.Table.Columns.Contains("Updated_Date") && row["Updated_Date"] != DBNull.Value
                        ? Convert.ToDateTime(row["Updated_Date"]).ToLocalTime().ToString("MMM d, yyyy - h:mm tt")
                        : "-";
                    string? updatedUidStr = row.Table.Columns.Contains("Updated_UID") && row["Updated_UID"] != DBNull.Value
                        ? row["Updated_UID"].ToString()!.Trim()
                        : null;
                    string reviewedBy = !string.IsNullOrEmpty(updatedUidStr) && userDict.TryGetValue(updatedUidStr, out var foundMatchReviewer)
                        ? foundMatchReviewer
                        : (!string.IsNullOrWhiteSpace(updatedUidStr) ? updatedUidStr : "-");
                    string rejectedReason = row.Table.Columns.Contains("Rejected_Reason") && row["Rejected_Reason"] != DBNull.Value
                        ? row["Rejected_Reason"].ToString()!
                        : string.Empty;

                    matches.Add(new
                    {
                        id = mr.Request_ID,
                        code = $"MR-{mr.Request_ID:D3}",
                        username = mr.User_ID,
                        homeClub = mr.Home_Club_Name,
                        homeLogo = mr.Home_Logo,
                        awayClub = mr.Away_Club_Name,
                        awayLogo = mr.Away_Logo,
                        stadiumName = mr.Stadium_Name,
                        stadiumLocation = mr.Stadium_Location,
                        stadiumImg = mr.Stadium_IMG,
                        schedule = mr.Schedule.ToLocalTime().ToString("MMM d, yyyy - h:mm tt"),
                        requestedDate = reqDate,
                        reviewedDate = revDate,
                        reviewedBy,
                        status = mr.Status,
                        note = mr.Add_Note,
                        rejectedReason
                    });
                }
            }

            return Json(new { success = true, tab = requestedTab, clubs, stadiums, matches });
        }

        private static void AddReferencedUserIds(DataTable? table, ISet<Guid> userIds, params string[] columns)
        {
            if (table == null)
            {
                return;
            }

            foreach (DataRow row in table.Rows)
            {
                foreach (string column in columns)
                {
                    if (table.Columns.Contains(column) && row[column] != DBNull.Value &&
                        Guid.TryParse(row[column].ToString(), out Guid userId))
                    {
                        userIds.Add(userId);
                    }
                }
            }
        }
    }
}
