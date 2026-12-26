namespace LinguaFlow.Models
{
    /// <summary>What every course includes. A course is charged per hour of class.</summary>
    public static class CourseTerms
    {
        public const string RegularClasses = "1 hour a week";

        public const string ExtraHoursNote =
            "You can take as many hours a week as you like, depending on your goals.";

        public const string BillingNote =
            "You are charged each calendar month for the classes scheduled in that month: the number of classes times the hours per class times the hourly price.";
    }
}
