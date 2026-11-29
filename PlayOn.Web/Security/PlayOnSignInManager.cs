using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;
using PlayOn.Data.Models;

namespace PlayOn.Web.Security;

/// <summary>
/// Sign-in manager that refuses deactivated accounts, both when they sign in and when the cookie of
/// a user who is already signed in is validated.
/// </summary>
public class PlayOnSignInManager : SignInManager<ApplicationUser>
{
    /// <summary>Initializes a new instance of the <see cref="PlayOnSignInManager"/> class.</summary>
    public PlayOnSignInManager(
        UserManager<ApplicationUser> userManager,
        IHttpContextAccessor contextAccessor,
        IUserClaimsPrincipalFactory<ApplicationUser> claimsFactory,
        IOptions<IdentityOptions> optionsAccessor,
        ILogger<SignInManager<ApplicationUser>> logger,
        IAuthenticationSchemeProvider schemes,
        IUserConfirmation<ApplicationUser> confirmation)
        : base(userManager, contextAccessor, claimsFactory, optionsAccessor, logger, schemes, confirmation)
    {
    }

    /// <summary>
    /// Returns <c>false</c> for a deactivated account, so every sign-in method reports it as
    /// "not allowed".
    /// </summary>
    public override async Task<bool> CanSignInAsync(ApplicationUser user)
    {
        return user.IsActive && await base.CanSignInAsync(user);
    }

    /// <summary>
    /// Rejects the cookie of a deactivated user. This runs on the validation interval set in
    /// <c>Program.cs</c>, so a deactivated user is signed out shortly after the change.
    /// </summary>
    public override async Task<bool> ValidateSecurityStampAsync(ApplicationUser? user, string? securityStamp)
    {
        return user is { IsActive: true } && await base.ValidateSecurityStampAsync(user, securityStamp);
    }
}
