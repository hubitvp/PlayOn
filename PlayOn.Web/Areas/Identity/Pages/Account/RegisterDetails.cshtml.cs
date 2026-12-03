using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using PlayOn.Common.Extensions;
using PlayOn.Data.Models;
using System.ComponentModel.DataAnnotations;
using static PlayOn.Common.EntityConstants.ApplicationUserConstants;

namespace PlayOn.Web.Areas.Identity.Pages.Account;

/// <summary>Step 2 of registration: collects the rest of the profile and only then saves the user.</summary>
public class RegisterDetailsModel : PageModel
{
    /// <summary>
    /// The <c>TempData</c> key under which the first registration step passes the encrypted
    /// credentials.
    /// </summary>
    public const string TokenKey = "PendingRegistrationToken";

    private readonly SignInManager<ApplicationUser> _signInManager;
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly IDataProtectionProvider _dataProtectionProvider;
    private readonly ILogger<RegisterDetailsModel> _logger;
    private readonly TimeProvider _timeProvider;

    /// <summary>
    /// Initializes a new instance of the <see cref="RegisterDetailsModel"/> class.
    /// </summary>
    public RegisterDetailsModel(
        SignInManager<ApplicationUser> signInManager,
        UserManager<ApplicationUser> userManager,
        IDataProtectionProvider dataProtectionProvider,
        ILogger<RegisterDetailsModel> logger,
        TimeProvider timeProvider)
    {
        _signInManager = signInManager;
        _userManager = userManager;
        _dataProtectionProvider = dataProtectionProvider;
        _logger = logger;
        _timeProvider = timeProvider;
    }

    /// <summary>The profile form of the second registration step.</summary>
    [BindProperty]
    public InputModel Input { get; set; } = default!;

    /// <summary>The local URL to return to after a successful registration.</summary>
    public string? ReturnUrl { get; set; }

    /// <summary>The e-mail address entered in the first step. Shown read-only.</summary>
    public string Email { get; set; } = string.Empty;

    /// <summary>The fields of the profile form.</summary>
    public class InputModel
    {
        /// <summary>The full name of the user. Also used as the initial display name.</summary>
        [Required]
        [StringLength(FullNameMaxLength)]
        [Display(Name = "Full Name")]
        public string FullName { get; set; } = default!;

        /// <summary>The phone number of the user.</summary>
        [Required]
        [Phone]
        [StringLength(PhoneNumberMaxLength)]
        [Display(Name = "Phone Number")]
        public string PhoneNumber { get; set; } = default!;

        /// <summary>The optional address of the user.</summary>
        [StringLength(AddressMaxLength)]
        [Display(Name = "Address")]
        public string? Address { get; set; }


        /// <summary>The city of the user.</summary>
        [Required]
        [StringLength(CityMaxLength)]
        [Display(Name = "City")]
        public string City { get; set; } = default!;

        /// <summary>Encrypted credentials from step 1.</summary>
        public string? Token { get; set; }
    }

    /// <summary>
    /// Shows the profile form. Redirects to the first step when the registration token is missing,
    /// tampered with or expired.
    /// </summary>
    public IActionResult OnGet(string? returnUrl = null)
    {
        // Peek keeps the token available if the page is refreshed.
        var token = TempData.Peek(TokenKey) as string;
        var pending = RegistrationTokenProtector.Unprotect(_dataProtectionProvider, token);
        if (pending == null)
        {
            TempData["Warning"] = "Your sign-up session expired. Please enter your email and password again.";
            return RedirectToPage("Register", new { returnUrl });
        }

        ReturnUrl = returnUrl;
        Email = pending.Email;
        Input = new InputModel { Token = token };
        return Page();
    }

    /// <summary>
    /// Creates the account from the first-step credentials and the submitted profile, signs the
    /// user in and redirects to the return URL. Redirects to the first step when the token is no
    /// longer valid.
    /// </summary>
    public async Task<IActionResult> OnPostAsync(string? returnUrl = null)
    {
        returnUrl ??= Url.Content("~/");
        ReturnUrl = returnUrl;

        var pending = RegistrationTokenProtector.Unprotect(_dataProtectionProvider, Input?.Token);
        if (pending == null)
        {
            // Session expired or token was tampered with - start over.
            TempData["Warning"] = "Your sign-up session expired. Please enter your email and password again.";
            return RedirectToPage("Register", new { returnUrl });
        }

        Email = pending.Email;

        if (!ModelState.IsValid)
        {
            return Page();
        }

        var user = new ApplicationUser
        {
            UserName = pending.Email,
            Email = pending.Email,
            FullName = Input!.FullName.Trim(),
            DisplayName = Input!.FullName.Trim(),
            PhoneNumber = Input.PhoneNumber.Trim(),
            Address = string.IsNullOrWhiteSpace(Input.Address) ? null : Input.Address.Trim(),
            City = Input.City.Trim(),
            JoinDate = DateOnly.FromDateTime(_timeProvider.GetLocalDateTime()),
            EmailConfirmed = true,
            PhoneNumberConfirmed = true,
            LockoutEnabled = false,
            IsActive = true
        };

        // The user row is written to the database here, with all data present.
        var result = await _userManager.CreateAsync(user, pending.Password);

        if (result.Succeeded)
        {
            _logger.LogInformation("User created a new account with password.");
            TempData.Remove(TokenKey);

            await _signInManager.SignInAsync(user, isPersistent: false);
            return LocalRedirect(returnUrl);
        }

        foreach (var error in result.Errors)
        {
            ModelState.AddModelError(string.Empty, error.Description);
        }

        return Page();
    }
}
