using _bk12.Data;
using _bk12.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace _bk12.Areas.Identity.Pages.Account
{
    [AllowAnonymous]
    public class LinkAccountPromptModel : PageModel
    {
        private readonly OtpHelperService _otpHelperService;
        private readonly ILogger<LinkAccountPromptModel> _logger;

        public LinkAccountPromptModel(
            OtpHelperService otpHelperService,
            ILogger<LinkAccountPromptModel> logger)
        {
            _otpHelperService = otpHelperService;
            _logger = logger;
        }

        [BindProperty(SupportsGet = true)]
        public string? Email { get; set; }

        [BindProperty(SupportsGet = true)]
        public string? UserIdStr { get; set; }

        [BindProperty(SupportsGet = true)]
        public string? ReturnUrl { get; set; }

        [BindProperty(SupportsGet = true)]
        public string? LoginProvider { get; set; }

        [BindProperty(SupportsGet = true)]
        public string? ProviderKey { get; set; }

        public IActionResult OnGet()
        {
            if (string.IsNullOrEmpty(Email) || string.IsNullOrEmpty(UserIdStr))
            {
                _logger.LogWarning("Parameters missing on GET for LinkAccountPrompt.");
                return RedirectToPage("./Login");
            }

            return Page();
        }

        public async Task<IActionResult> OnPostLinkAsync()
        {
            _logger.LogInformation("OnPostLinkAsync called. Email: '{Email}', UserIdStr: '{UserIdStr}'", Email, UserIdStr);

            if (string.IsNullOrEmpty(Email) || string.IsNullOrEmpty(UserIdStr) || !Guid.TryParse(UserIdStr, out Guid userId))
            {
                _logger.LogWarning("Validation failed during POST. Email or UserId is invalid.");
                return RedirectToPage("./Login");
            }

            await _otpHelperService.GenerateAndSendOtpAsync(userId, Email, "LinkGoogle");

            TempData["GoogleLoginProvider"] = LoginProvider;
            TempData["GoogleProviderKey"] = ProviderKey;
            TempData["GoogleEmail"] = Email;
            TempData["GoogleReturnUrl"] = ReturnUrl ?? "~/";
            TempData["ExistingUserId"] = UserIdStr;

            return RedirectToAction(
                "VerifyOtp",
                "Account",
                new
                {
                    userId = userId,
                    purpose = "LinkGoogle",
                    returnUrl = ReturnUrl ?? "~/"
                });
        }
    }
}
