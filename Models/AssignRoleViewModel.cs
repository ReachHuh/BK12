namespace _bk12.Models
{
    /// <summary>Page model for the admin AssignRole view.</summary>
    public class AssignRoleViewModel
    {
        public List<AssignRoleUserItem> Users { get; set; } = new();
        public List<string> AssignableRoles { get; set; } = new(); // Staff, ClubOwner, Admin
    }

    public class AssignRoleUserItem
    {
        public Guid UserId { get; set; }
        public string Username { get; set; } = string.Empty;
        public List<string> Roles { get; set; } = new();
        public bool HasRole(string role) => Roles.Contains(role, StringComparer.OrdinalIgnoreCase);
    }
}