using PlayOn.Common.ApplicationConstants;
using System.ComponentModel.DataAnnotations;

namespace PlayOn.Services.Data.AdminSports.RequestData
{
    /// <summary>
    /// Request data for searching and paging through sports in the administration area.
    /// </summary>
    public class AdminSportQueryRequestData
    {
        /// <summary>
        /// Optional search term used to filter the sports.
        /// </summary>
        [StringLength(MatchRules.SearchTermMaxLength)]
        public string? Search { get; set; }
    }
}
