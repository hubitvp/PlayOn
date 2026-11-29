namespace PlayOn.Web.DataBuilders.Formatting
{

    /// <summary>Formats dates, times and prices into the strings shown in the UI.</summary>
    public interface IDisplayFormatter
    {
        /// <summary>
        /// Formats a date and time, for example <c>Wednesday, 11 November 2026, 18:30</c>.
        /// </summary>
        string DateTime(DateTime value);

        /// <summary>Formats a date and time without the year, for example <c>Wednesday, 11 November 18:30</c>.</summary>
        string ShortDateTime(DateTime value);

        /// <summary>Formats a date, for example <c>Wednesday, 11 November 2026</c>.</summary>
        string Date(DateOnly value);

        /// <summary>Formats a date in short form, for example <c>Wed 11 Nov 2026</c>.</summary>
        string ShortDate(DateOnly value);

        /// <summary>Formats a time of day, for example <c>18:30</c>.</summary>
        string Time(TimeOnly value);

        /// <summary>Formats the time of day of a date and time, for example <c>18:30</c>.</summary>
        string Time(DateTime value);

        /// <summary>Formats a price with two decimals, for example <c>7.50</c>.</summary>
        string Price(decimal value);
    }
}
