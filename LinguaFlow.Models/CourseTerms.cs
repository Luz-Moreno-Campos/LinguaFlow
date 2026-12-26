namespace LinguaFlow.Models
{
    /// <summary>What every course includes. A course is charged per hour of class.</summary>
    public static class CourseTerms
    {
        public const string MinimumPerWeek = "1 hour a week";

        public const string LessonLengths = "Each lesson lasts 1, 1.5 or 2 hours";

        public const string BillingRule =
            "Charged by the hour, once per calendar month, for the lessons scheduled in that month.";

        public const string ExtraHoursNote =
            "You can take as many hours a week as you like, depending on your goals.";
    }
}
