using PlayOn.Common.ApplicationConstants;
using System.ComponentModel.DataAnnotations;

namespace PlayOn.Web.ViewModels.Admin
{
    /// <summary>
    /// Input model binding the search and paging parameters of the administrator sports list.
    /// </summary>
    public class AdminSportSearchInputModel
    {
        /// <summary>
        /// Optional search term used to filter the sports.
        /// </summary>
        [StringLength(MatchRules.SearchTermMaxLength)]
        [Display(Name = "Search")]
        public string? Search { get; set; }

    }
}