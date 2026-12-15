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
    public class AdminRoleController : AdminBaseController
    {
        private const string AssignRoleView = "~/Views/Admin/AssignRole.cshtml";

        public AdminRoleController(Connection db, UserManager<ApplicationUser> userManager)
            : base(db, userManager) { }

        [HttpGet]
        public async Task<IActionResult> AssignRole()
        {
            var model = new AssignRoleViewModel();

            var dt = (DataTable)await _db.ExecuteDB("GET_ALL_USERS", Array.Empty<SqlParameter>(), returnTable: true);

            var users = new Dictionary<Guid, AssignRoleUserItem>();
            if (dt != null)
            {
                foreach (DataRow row in dt.Rows)
                {
                    if (!Guid.TryParse(row["Id"]?.ToString(), out Guid id))
                        continue;

                    if (!users.TryGetValue(id, out var item))
                    {
                        item = new AssignRoleUserItem
                        {
                            UserId = id,
                            Username = row["UserName"]?.ToString() ?? "Unknown"
                        };
                        users[id] = item;
                    }

                    string? role = row["RoleName"]?.ToString();
                    if (!string.IsNullOrWhiteSpace(role))
                        item.Roles.Add(role.Trim());
                }
            }

            model.Users = users.Values
                .OrderBy(u => u.Username)
                .ToList();

            model.AssignableRoles = model.Users
                .SelectMany(u => u.Roles)
                .Where(r => !string.Equals(r, "User", StringComparison.OrdinalIgnoreCase))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .OrderBy(r => r)
                .ToList();

            ViewBag.CurrentAdminId = ResolveCurrentAdminGuid();

            return View(AssignRoleView, model);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> AssignRole([FromBody] AssignRoleJsonDto dto)
        {
            if (!TryValidateAjaxJson(out var errorResult))
            {
                return errorResult!;
            }

            string cleanRole = dto.RoleName.Trim();
            Guid adminId = ResolveCurrentAdminGuid();

            if (!dto.Assign
                && string.Equals(cleanRole, "Admin", StringComparison.OrdinalIgnoreCase)
                && dto.UserId == adminId)
            {
                return BadRequest(new { success = false, message = "You cannot remove your own Admin role." });
            }

            SqlParameter[] parameters = _db.CreateParams(
                ("@User_Id", dto.UserId),
                ("@Role_Name", cleanRole),
                ("@Assign", dto.Assign),
                ("@Current_Admin_Id", adminId)
            );

            var resultDt = (DataTable)await _db.ExecuteDB("ASSIGN_ROLE", parameters, returnTable: true);

            bool success = false;
            string message = "Something went wrong while updating the role.";

            if (resultDt != null && resultDt.Rows.Count > 0)
            {
                DataRow r = resultDt.Rows[0];
                success = Convert.ToInt32(r["Success"]) == 1;
                message = r["Message"]?.ToString() ?? message;
            }

            return Json(new
            {
                success,
                message,
                userId = dto.UserId,
                roleName = cleanRole,
                assign = dto.Assign,
                verb = dto.Assign ? "assigned" : "removed"
            });
        }
    }
}