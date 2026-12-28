namespace LinguaFlow.Models
{
    /// <summary>A stretch of a tutor's schedule that nobody has booked yet, in minutes after midnight.</summary>
    public record FreeInterval(DayOfWeek Day, int StartMinute, int EndMinute);
}
