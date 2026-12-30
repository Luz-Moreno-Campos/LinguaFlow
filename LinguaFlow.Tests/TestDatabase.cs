using Linguaflow.DAL;
using LinguaFlow.BLL;
using LinguaFlow.Models;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace LinguaFlow.Tests
{
    /// <summary>
    /// A real database (SQLite in memory) created from the EF model, so unique indexes and
    /// foreign keys behave like they do in SQL Server. The real repositories and services run on top of it.
    /// </summary>
    public sealed class TestDatabase : IDisposable
    {
        private readonly SqliteConnection _connection;

        public LinguaFlowContext Context { get; }

        public EnrollmentService Enrollments { get; }

        public StudentService Students { get; }

        public TutorService Tutors { get; }

        public TutorScheduleService Schedules { get; }

        public LessonBookingService Booking { get; }

        /// <summary>The clock the services use: Tuesday December 22, 2026 unless a test changes it.</summary>
        public FixedTimeProvider Clock { get; }

        public AdminService Admin { get; }

        public PaymentService Payments { get; }

        public TutorFeeService TutorFees { get; }

        public InvoiceService Invoices { get; }

        public InvoiceExclusionService Exclusions { get; }

        public Language French { get; }

        public Language Spanish { get; }

        public Course Business { get; }

        public Course Travel { get; }

        public Tutor Claire { get; }

        public Tutor Julien { get; }

        public Student Ana { get; }

        public Student Ben { get; }

        public TestDatabase()
        {
            _connection = new SqliteConnection("Data Source=:memory:");
            _connection.Open();

            var options = new DbContextOptionsBuilder<LinguaFlowContext>()
                .UseSqlite(_connection)
                .Options;

            Context = new SqliteTestContext(options);
            Context.Database.EnsureCreated();

            var tutorRepository = new TutorRepository(Context);
            var courseRepository = new CourseRepository(Context);
            var studentRepository = new StudentRepository(Context);
            var enrollmentRepository = new EnrollmentRepository(Context);

            var availabilityRepository = new TutorAvailabilityRepository(Context);
            Booking = new LessonBookingService(availabilityRepository, enrollmentRepository);
            Clock = FixedTimeProvider.Default();
            Enrollments = new EnrollmentService(enrollmentRepository, courseRepository, tutorRepository, Booking, Clock);
            Students = new StudentService(studentRepository);
            Tutors = new TutorService(tutorRepository);
            Schedules = new TutorScheduleService(availabilityRepository, tutorRepository);
            var paymentRepository = new PaymentRepository(Context);
            Payments = new PaymentService(paymentRepository);
            Invoices = new InvoiceService(enrollmentRepository, paymentRepository, Clock);
            Exclusions = new InvoiceExclusionService(new InvoiceExclusionRepository(Context), Clock);
            TutorFees = new TutorFeeService(new TutorFeeRepository(Context));
            Admin = new AdminService(
                Payments,
                TutorFees,
                tutorRepository,
                studentRepository,
                enrollmentRepository);

            French = new Language { Name = "French" };
            Spanish = new Language { Name = "Spanish" };
            Business = new Course { Title = "Business", HourlyRate = 200m };
            Travel = new Course { Title = "Travel", HourlyRate = 100.55m };
            Ana = new Student { FirstName = "Ana", LastName = "Lopez", Email = "ana@email.com" };
            Ben = new Student { FirstName = "Ben", LastName = "Stone", Email = "ben@email.com" };
            Claire = new Tutor
            {
                FirstName = "Claire",
                LastName = "Dubois",
                Language = French
            };
            Julien = new Tutor
            {
                FirstName = "Julien",
                LastName = "Moreau",
                Language = French
            };

            Context.AddRange(French, Spanish, Business, Travel, Ana, Ben, Claire, Julien);
            Context.SaveChanges();
            Context.ChangeTracker.Clear();

            // Both tutors teach Monday to Friday, 9 am to 5 pm, so every test has free hours to book.
            foreach (var tutor in new[] { Claire, Julien })
            {
                Schedules.Replace(tutor.Id, new[]
                {
                    DayOfWeek.Monday, DayOfWeek.Tuesday, DayOfWeek.Wednesday, DayOfWeek.Thursday, DayOfWeek.Friday
                }.Select(day => new BlockInput(day, 540, 1020)));
            }

            Context.ChangeTracker.Clear();
        }

        /// <summary>One 1-hour lesson at the first free time of the tutor, so tests can enroll many students with one tutor.</summary>
        public List<LessonInput> Lessons(int tutorId)
        {
            var first = Booking.GetFreeIntervals(tutorId).First();
            return new List<LessonInput> { new(first.Day, first.StartMinute, 60) };
        }

        public void Dispose()
        {
            Context.Dispose();
            _connection.Dispose();
        }
    }

    /// <summary>
    /// SQLite cannot sum or order decimal columns, so the tests store decimals as doubles.
    /// The application itself (SQL Server) keeps its decimal(10,2) columns.
    /// </summary>
    internal sealed class SqliteTestContext : LinguaFlowContext
    {
        public SqliteTestContext(DbContextOptions<LinguaFlowContext> options)
            : base(options)
        {
        }

        protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
        {
            base.ConfigureConventions(configurationBuilder);

            configurationBuilder.Properties<decimal>().HaveConversion<double>();
        }
    }
}
