namespace PlayOn.Services.Constants
{
    /// <summary>
    /// Names of the form members that service validation errors are attached to.
    /// </summary>
    public static class FormMembers
    {
        /// <summary>
        /// The players collection of the attendance and rating forms.
        /// </summary>
        public const string Players = "Players";

        /// <summary>
        /// Format with the index of the skill entry.
        /// </summary>
        public const string SkillLevelFormat = "Skills[{0}].SkillLevel";

        /// <summary>
        /// Format with the index of the rating entry.
        /// </summary>
        public const string RatingScoreFormat = "Players[{0}].Score";

        /// <summary>
        /// Format with the index of the rating entry.
        /// </summary>
        public const string RatingCommentFormat = "Players[{0}].Comment";
    }
}
