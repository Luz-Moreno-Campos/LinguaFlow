using System.ComponentModel.DataAnnotations;

namespace LinguaFlow.Models.ViewModels
{
    /// <summary>One row of "My Students": an enrollment of the logged-in tutor.</summary>
    public class TutorStudentViewModel
    {
        public int EnrollmentId { get; set; }
        public string StudentName { get; set; } = string.Empty;
        public string StudentEmail { get; set; } = string.Empty;
        public string CourseTitle { get; set; } = string.Empty;
        public DateTime EnrollmentDate { get; set; }
        public string Status { get; set; } = string.Empty;
    }

    /// <summary>One row of "My Fees": what the logged-in tutor earns for an enrollment.</summary>
    public class TutorFeeViewModel
    {
        public string StudentName { get; set; } = string.Empty;
        public string CourseTitle { get; set; } = string.Empty;
        public decimal FeeAmount { get; set; }
        public string Status { get; set; } = string.Empty;
        public DateTime CreatedAt { get; set; }
        public DateTime? PaidAt { get; set; }
    }

    public class TutorFeesPageViewModel
    {
        public List<TutorFeeViewModel> Fees { get; set; } = new();
        public decimal PendingTotal { get; set; }
        public decimal PaidTotal { get; set; }
    }

    public class TutorProfileViewModel
    {
        public int Id { get; set; }
        public string FirstName { get; set; } = string.Empty;
        public string LastName { get; set; } = string.Empty;
        public string Email { get; set; } = string.Empty;
        public string LanguageName { get; set; } = string.Empty;
        public string? Bio { get; set; }
        public string Availability { get; set; } = string.Empty;
    }

    public class TutorEditProfileViewModel
    {
        public int Id { get; set; }
        public string FirstName { get; set; } = string.Empty;
        public string LastName { get; set; } = string.Empty;
        public string Email { get; set; } = string.Empty;

        [StringLength(500, ErrorMessage = "The bio can have at most 500 characters.")]
        public string? Bio { get; set; }

        [Required(ErrorMessage = "Availability is required.")]
        [StringLength(200, ErrorMessage = "Availability can have at most 200 characters.")]
        public string Availability { get; set; } = string.Empty;

        [DataType(DataType.Password)]
        public string? CurrentPassword { get; set; }

        [DataType(DataType.Password)]
        [StringLength(100, ErrorMessage = "The password must be at least {2} characters long.", MinimumLength = 6)]
        public string? NewPassword { get; set; }

        [DataType(DataType.Password)]
        [Compare("NewPassword", ErrorMessage = "The new password and confirmation do not match.")]
        public string? ConfirmPassword { get; set; }
    }
}
