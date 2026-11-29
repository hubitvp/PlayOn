using Microsoft.AspNetCore.Mvc.Rendering;
using PlayOn.Common.Helpers;
using PlayOn.Services.Data.Home.RequestData;
using PlayOn.Services.Data.Home.ResponseModels;
using PlayOn.Web.DataBuilders.Formatting;
using PlayOn.Web.Extensions;
using PlayOn.Web.ViewModels.Home;
using System.Collections.Immutable;
using System.Globalization;

namespace PlayOn.Web.DataBuilders
{
    /// <summary>Maps between the home page view models and the home service models.</summary>
    public class HomeDataBuilder : DataBuilder
    {
        private readonly IDisplayFormatter displayFormatter;

        /// <summary>
        /// Initializes a new instance of the <see cref="HomeDataBuilder"/> class.
        /// </summary>
        public HomeDataBuilder(
            IDisplayFormatter displayFormatter)
        {
            this.displayFormatter = displayFormatter;
        }

        /// <summary>
        /// Maps a sport option to a dropdown item, selecting it when it is the currently chosen
        /// sport.
        /// </summary>
        public SelectListItem
            HomeSportOptionsToSelectListItem(
                HomeSportOptionsResponseModel source,
                Guid? selectedSportId)
        {
            var result = new SelectListItem
            {
                Text = source.Name,
                Value = source.Id.ToString(),
                Selected = source.Id == selectedSportId
            };

            return result;
        }


        /// <summary>
        /// Maps the home search form to a service request. An unparsable start date is treated as
        /// no date.
        /// </summary>
        public HomeSearchRequestData
            HomeSearchToRequestData(
                HomeViewModel source)
        {
            var target = new HomeSearchRequestData
            {
                SportId = source.SportId,
                City = source.City,
                From = DateOnly.TryParse(
                    source.From,
                    CultureInfo.InvariantCulture,
                    DateTimeStyles.None,
                    out var from)
                    ? from
                    : null,
            };

            return target;
        }


        /// <summary>
        /// Maps a match of the home page to its card view model, with formatted start time and
        /// price.
        /// </summary>
        public HomeMatchCardViewModel
            HomeMatchCardToViewModel(
                HomeMatchCardResponseModel source)
        {
            var result = new HomeMatchCardViewModel
            {
                Id = source.Id,
                Slug = Slug.Create(source.Title),
                Title = source.Title,
                SportName = source.SportName,
                SportIcon = source.SportIcon.ToCssClass(),
                VenueName = source.VenueName,
                City = source.City,
                StartsAt = displayFormatter.ShortDateTime(source.Date.ToDateTime(source.StartsAt)),
                DurationMinutes = source.DurationMinutes,
                Joined = source.Joined,
                MaxPlayers = source.MaxPlayers,
                Waitlisted = source.Waitlisted,
                MinSkill = source.MinSkill,
                PricePerPlayer = displayFormatter.Price(source.PricePerPlayer),
                Status = source.Status
            };

            return result;
        }






        /// <summary>
        /// Fills the home view model with the sport options and the page of match cards from the
        /// service response.
        /// </summary>
        public HomeViewModel
            HomeToViewModel(
                HomeViewModel model,
                HomeResponseModel source)
        {
            var targetPage = PageResultToViewModel(source.Page, HomeMatchCardToViewModel);

            model.SportOptions = source.SportOptions
                    .Select(x => HomeSportOptionsToSelectListItem(x, model.SportId))
                    .ToImmutableList();
            model.Page = targetPage;

            return model;
        }
    }
}