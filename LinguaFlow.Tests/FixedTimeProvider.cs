namespace LinguaFlow.Tests
{
    /// <summary>A clock that shows the time the test chose, so dates and amounts do not depend on the day the tests run.</summary>
    public sealed class FixedTimeProvider : TimeProvider
    {
        private DateTimeOffset _now;

        public FixedTimeProvider(DateTimeOffset now) => _now = now;

        public void Set(DateTimeOffset now) => _now = now;

        public override DateTimeOffset GetUtcNow() => _now;

        /// <summary>Tuesday December 22, 2026 at noon in Winnipeg: classes start Monday December 28 and December has no later Monday.</summary>
        public static FixedTimeProvider Default() => new(new DateTimeOffset(2026, 12, 22, 18, 0, 0, TimeSpan.Zero));
    }
}
