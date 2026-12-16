// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System;
using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using System.Text;
using System.Text.Encodings.Web;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Options;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.UI.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.Logging;
using _bk12.Data;
using _bk12.Services;
using System.Net.Http.Headers;

namespace _bk12.Areas.Identity.Pages.Account;

[AllowAnonymous]
public class ExternalLoginModel : PageModel
{
    private readonly SignInManager<_bk12.Data.ApplicationUser> _signInManager;
    private readonly UserManager<_bk12.Data.ApplicationUser> _userManager;
    private readonly IUserStore<_bk12.Data.ApplicationUser> _userStore;
    private readonly IUserEmailStore<_bk12.Data.ApplicationUser> _emailStore;
    private readonly IEmailSender _emailSender;
    private readonly ILogger<ExternalLoginModel> _logger;
    private readonly OtpHelperService _otpHelperService;

    public ExternalLoginModel(
    SignInManager<_bk12.Data.ApplicationUser> signInManager,
    UserManager<_bk12.Data.ApplicationUser> userManager,
    IUserStore<_bk12.Data.ApplicationUser> userStore,
    ILogger<ExternalLoginModel> logger,
    IEmailSender emailSender,
    OtpHelperService otpHelperService)
    {
        _signInManager = signInManager;
        _userManager = userManager;
        _userStore = userStore;
        _emailStore = GetEmailStore();
        _logger = logger;
        _emailSender = emailSender;
        _otpHelperService = otpHelperService;
    }

    [BindProperty]
    public InputModel Input { get; set; } = default!;

    public string? ProviderDisplayName { get; set; }

    public string? ReturnUrl { get; set; }


    [TempData]
    public string? ErrorMessage { get; set; }

    public class InputModel
    {

        [Required]
        [EmailAddress]
        public string Email { get; set; } = default!;
    }
        
    public IActionResult OnGet() => RedirectToPage("./Login");

    public IActionResult OnPost(string provider, string? returnUrl = null)
    {
        // Request a redirect to the external login provider.
        var redirectUrl = Url.Page("./ExternalLogin", pageHandler: "Callback", values: new { returnUrl });
        var properties = _signInManager.ConfigureExternalAuthenticationProperties(provider, redirectUrl);
        return new ChallengeResult(provider, properties);
    }

    public async Task<IActionResult> OnGetCallbackAsync(string? returnUrl = null, string? remoteError = null)
    {
        returnUrl = returnUrl ?? Url.Content("~/");
        if (remoteError != null)
        {
            ErrorMessage = $"Error from external provider: {remoteError}";
            return RedirectToPage("./Login", new { ReturnUrl = returnUrl });
        }

        var info = await _signInManager.GetExternalLoginInfoAsync();
        if (info == null)
        {
            ErrorMessage = "Error loading external login information.";
            return RedirectToPage("./Login", new { ReturnUrl = returnUrl });
        }
        var email = info.Principal.FindFirstValue(ClaimTypes.Email);
        if (string.IsNullOrEmpty(email))
        {
            return RedirectToPage("./Login", new { ReturnUrl = returnUrl });
        }

        var existingUser = await _userManager.FindByEmailAsync(email);
        if (existingUser != null)
        {
            var logins = await _userManager.GetLoginsAsync(existingUser);
            bool isGoogleLinked = logins.Any(l => l.LoginProvider == info.LoginProvider);

            if (isGoogleLinked)
            {
                return RedirectToPage("./ConfirmLoginPrompt", new
                {
                    email = email,
                    loginProvider = info.LoginProvider,
                    providerKey = info.ProviderKey,
                    returnUrl = returnUrl
                });
            }
            else
            {
                _logger.LogInformation("Google is NOT linked yet. Redirecting to LinkAccountPrompt.");
                return RedirectToPage("./LinkAccountPrompt", new
                {
                    email = email,
                    userIdStr = existingUser.Id.ToString(),
                    loginProvider = info.LoginProvider,
                    providerKey = info.ProviderKey,
                    returnUrl = returnUrl
                });
            }
        }
        ReturnUrl = returnUrl;
        ProviderDisplayName = info.ProviderDisplayName;
        Input = new InputModel { Email = email };

        return Page();
    }

    public async Task<IActionResult> OnPostConfirmationAsync(string? returnUrl = null)
    {
        returnUrl = returnUrl ?? Url.Content("~/");
        // Get the information about the user from the external login provider
        var info = await _signInManager.GetExternalLoginInfoAsync();
        if (info == null)
        {
            ErrorMessage = "Error loading external login information during confirmation.";
            return RedirectToPage("./Login", new { ReturnUrl = returnUrl });
        }

        if (ModelState.IsValid)
        {
            var user = CreateUser();
            if (user.Id == Guid.Empty)
            {
                user.Id = Guid.NewGuid();
            }

            await _userStore.SetUserNameAsync(user, Input.Email, CancellationToken.None);
            await _emailStore.SetEmailAsync(user, Input.Email, CancellationToken.None);
            var pictureUrl = info.Principal.FindFirstValue("urn:google:picture")
                         ?? info.Principal.FindFirstValue("picture");
            if (!string.IsNullOrEmpty(pictureUrl))
            {
                user.ProfilePictureUrl = pictureUrl;
            }
            var result = await _userManager.CreateAsync(user);
            if (result.Succeeded)
            {
                await _userManager.AddToRoleAsync(user, "User");
                result = await _userManager.AddLoginAsync(user, info);
                if (result.Succeeded)
                {
                    _logger.LogInformation(
                        "User created an account using {Name} provider.",
                        info.LoginProvider);

                    // STEP 1: Generate and send OTP
                    await _otpHelperService.GenerateAndSendOtpAsync(
                        user.Id,
                        Input.Email,
                        "Register"
                    );

                    // STEP 2: Redirect to OTP verification page
                    return RedirectToAction(
                        "VerifyOtp",
                        "Account",
                        new
                        {
                            userId = user.Id,
                            purpose = "Register"
                        });
                }
            }
            foreach (var error in result.Errors)
            {
                ModelState.AddModelError(string.Empty, error.Description);
            }
        }

        ProviderDisplayName = info.ProviderDisplayName;
        ReturnUrl = returnUrl;
        return Page();
    }

    private _bk12.Data.ApplicationUser CreateUser()
    {
        try
        {
            return Activator.CreateInstance<_bk12.Data.ApplicationUser>();
        }
        catch
        {
            throw new InvalidOperationException($"Can't create an instance of '{nameof(_bk12.Data.ApplicationUser)}'. " +
                $"Ensure that '{nameof(_bk12.Data.ApplicationUser)}' is not an abstract class and has a parameterless constructor, or alternatively " +
                $"override the external login page in /Areas/Identity/Pages/Account/ExternalLogin.cshtml");
        }
    }

    private IUserEmailStore<_bk12.Data.ApplicationUser> GetEmailStore()
    {
        if (!_userManager.SupportsUserEmail)
        {
            throw new NotSupportedException("The default UI requires a user store with email support.");
        }
        return (IUserEmailStore<_bk12.Data.ApplicationUser>)_userStore;
    }
}
