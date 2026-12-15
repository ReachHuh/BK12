using System.ComponentModel.DataAnnotations;

namespace _bk12.DTOs
{
    public sealed class RequestStatusJsonDto
    {
        [Range(1, int.MaxValue, ErrorMessage = "Invalid request ID.")]
        public int Id { get; set; }

        [Required(ErrorMessage = "Action type is required.")]
        public string ActionType { get; set; } = string.Empty;

        [StringLength(500, ErrorMessage = "Rejection reason cannot exceed 500 characters.")]
        public string? RejectedReason { get; set; }

        public Guid? OwnerUserId { get; set; }
    }

    public sealed class IdJsonDto
    {
        [Range(1, int.MaxValue, ErrorMessage = "Invalid ID.")]
        public int Id { get; set; }
    }

    public sealed class AssignRoleJsonDto
    {
        [Required(ErrorMessage = "User ID is required.")]
        public Guid UserId { get; set; }

        [Required(ErrorMessage = "Role name is required.")]
        [StringLength(100, ErrorMessage = "Role name is too long.")]
        public string RoleName { get; set; } = string.Empty;

        public bool Assign { get; set; }
    }
}
