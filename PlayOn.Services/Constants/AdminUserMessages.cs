namespace PlayOn.Services.Constants
{
    /// <summary>
    /// Messages used by the administrator user service.
    /// </summary>
    public static class AdminUserMessages
    {
        /// <summary>
        /// An administrator tried to deactivate themselves.
        /// </summary>
        public const string CannotDeactivateSelf = "You cannot deactivate your own account.";

        /// <summary>
        /// An administrator tried to demote themselves.
        /// </summary>
        public const string CannotRemoveOwnAdminRights = "You cannot remove your own administrator rights.";
    }
}
