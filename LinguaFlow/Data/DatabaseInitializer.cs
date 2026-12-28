using Linguaflow.DAL;
using LinguaFlow.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace LinguaFlowUI.Data
{
    /// <summary>
    /// Prepares the database at startup: creates or migrates it, then adds the roles, the language
    /// and course catalog, and the accounts needed to use the application.
    /// </summary>
    public class DatabaseInitializer
    {
        public const string AdminRole = "Admin";
        public const string TutorRole = "Tutor";
        public const string StudentRole = "Student";

        private static readonly string[] Roles = { AdminRole, TutorRole, StudentRole };

        private readonly LinguaFlowContext _context;
        private readonly RoleManager<IdentityRole> _roleManager;
        private readonly UserManager<IdentityUser> _userManager;
        private readonly IHostEnvironment _environment;
        private readonly IConfiguration _configuration;

        public DatabaseInitializer(
            LinguaFlowContext context,
            RoleManager<IdentityRole> roleManager,
            UserManager<IdentityUser> userManager,
            IHostEnvironment environment,
            IConfiguration configuration)
        {
            _context = context;
            _roleManager = roleManager;
            _userManager = userManager;
            _environment = environment;
            _configuration = configuration;
        }

        public async Task InitializeAsync()
        {
            await CreateDatabaseAsync();
            await SeedRolesAsync();
            SeedCatalog();

            if (_environment.IsDevelopment())
            {
                await SeedDemoDataAsync();
            }
            else
            {
                await SeedConfiguredAdminAsync();
            }
        }

        private async Task CreateDatabaseAsync()
        {
            if (_context.Database.IsSqlServer())
            {
                // Creates the database if it does not exist and applies pending migrations.
                await _context.Database.MigrateAsync();
            }
            else
            {
                // Other providers (such as SQLite in the tests) do not use the SQL Server migrations.
                await _context.Database.EnsureCreatedAsync();
            }
        }

        private async Task SeedRolesAsync()
        {
            foreach (var role in Roles)
            {
                if (!await _roleManager.RoleExistsAsync(role))
                {
                    ThrowIfFailed(await _roleManager.CreateAsync(new IdentityRole(role)), $"role {role}");
                }
            }
        }

        /// <summary>The languages and courses students choose from. Added only when the tables are empty.</summary>
        private void SeedCatalog()
        {
            if (!_context.Languages.Any())
            {
                _context.Languages.AddRange(
                    new Language { Name = "English" },
                    new Language { Name = "Spanish" },
                    new Language { Name = "French" },
                    new Language { Name = "German" },
                    new Language { Name = "Italian" });
            }

            if (!_context.Courses.Any())
            {
                _context.Courses.AddRange(
                    new Course { Title = "Business", Description = BusinessDescription, HourlyRate = 45m },
                    new Course { Title = "Academic", Description = AcademicDescription, HourlyRate = 40m },
                    new Course { Title = "Travel", Description = TravelDescription, HourlyRate = 35m },
                    new Course { Title = "Specific Purposes", Description = SpecificPurposesDescription, HourlyRate = 50m });
            }
            else
            {
                // Databases created before the longer descriptions still have the first, short text: replace only that exact text.
                ReplaceShortDescription("Business", "Professional vocabulary and communication for meetings, emails and presentations.", BusinessDescription);
                ReplaceShortDescription("Academic", "Reading, writing and speaking skills for study and exam preparation.", AcademicDescription);
                ReplaceShortDescription("Travel", "Practical conversation for getting around and talking with people abroad.", TravelDescription);
                ReplaceShortDescription("Specific Purposes", "A course built around your own field, such as health, law or technology.", SpecificPurposesDescription);

                // Databases created before hourly billing hold the old monthly sample prices: replace only those exact values.
                ReplaceSampleRate("Business", 250m, 45m);
                ReplaceSampleRate("Academic", 220m, 40m);
                ReplaceSampleRate("Travel", 180m, 35m);
                ReplaceSampleRate("Specific Purposes", 260m, 50m);
            }

            _context.SaveChanges();
        }

        private const string BusinessDescription =
            "One-on-one lessons focused on the language you use at work: meetings, emails, phone calls, presentations and negotiations. " +
            "Your tutor adapts the topics to your job and your level, from everyday office conversation to formal writing.";

        private const string AcademicDescription =
            "Lessons that build the skills needed for study: reading academic texts, writing essays and reports, following lectures, " +
            "taking part in discussions and giving presentations. If you are preparing for a language exam, ask your tutor to practise its format.";

        private const string TravelDescription =
            "Practical conversation for trips and life abroad: transport, hotels, restaurants, shopping, asking for directions and meeting people. " +
            "You practise real situations so you feel ready to use the language when you travel.";

        private const string SpecificPurposesDescription =
            "A course built around your own field, such as health, law, technology or hospitality. " +
            "You and your tutor choose the vocabulary and situations you need for your work or studies and practise them in realistic conversations.";

        private void ReplaceSampleRate(string title, decimal oldRate, decimal newRate)
        {
            var course = _context.Courses.FirstOrDefault(c => c.Title == title && c.HourlyRate == oldRate);

            if (course != null)
            {
                course.HourlyRate = newRate;
            }
        }

        private void ReplaceShortDescription(string title, string oldText, string newText)
        {
            var course = _context.Courses.FirstOrDefault(c => c.Title == title && c.Description == oldText);

            if (course != null)
            {
                course.Description = newText;
            }
        }

        /// <summary>Demo accounts and sample tutors, only for local development.</summary>
        private async Task SeedDemoDataAsync()
        {
            await EnsureUserAsync("admin@linguaflow.com", "AdminPassword123!", AdminRole);
            await EnsureUserAsync("tutor@linguaflow.com", "TutorPassword123!", TutorRole);
            await EnsureUserAsync("student@linguaflow.com", "StudentPassword123!", StudentRole);

            if (!_context.Students.Any(s => s.Email == "student@linguaflow.com"))
            {
                _context.Students.Add(new Student
                {
                    FirstName = "Demo",
                    LastName = "Student",
                    Email = "student@linguaflow.com"
                });
            }

            if (!_context.Tutors.Any())
            {
                var french = _context.Languages.Single(l => l.Name == "French");

                _context.Tutors.AddRange(
                    new Tutor
                    {
                        FirstName = "Claire",
                        LastName = "Dubois",
                        Email = "tutor@linguaflow.com",
                        Bio = "Native French tutor from Lyon, focused on pronunciation and everyday conversation.",
                        LanguageId = french.Id
                    },
                    new Tutor
                    {
                        FirstName = "Julien",
                        LastName = "Moreau",
                        Email = "julien.moreau@linguaflow.com",
                        Bio = "Native French tutor from Paris with a background in literature and phonetics.",
                        LanguageId = french.Id
                    });
            }

            SeedSampleTutors();

            // Databases created before tutors had an email: link the demo tutor account to its profile.
            var demoTutor = _context.Tutors.FirstOrDefault(t =>
                t.Email == null && t.FirstName == "Claire" && t.LastName == "Dubois");
            if (demoTutor != null)
            {
                demoTutor.Email = "tutor@linguaflow.com";
            }

            _context.SaveChanges();

            SeedSampleSchedules();
            _context.SaveChanges();
        }

        private static DayOfWeek[] Days(DayOfWeek first, DayOfWeek last)
        {
            var days = new List<DayOfWeek>();
            for (var order = WeeklySchedule.DayOrder(first); order <= WeeklySchedule.DayOrder(last); order++)
            {
                days.Add(WeeklySchedule.DaysMondayFirst[order]);
            }

            return days.ToArray();
        }

        /// <summary>The invented weekly schedules of the demo and sample tutors (same days and hours each day).</summary>
        private static readonly Dictionary<string, (DayOfWeek[] Days, int FromHour, int ToHour)> SampleSchedules = new()
        {
            ["tutor@linguaflow.com"] = (Days(DayOfWeek.Monday, DayOfWeek.Saturday), 10, 15),
            ["julien.moreau@linguaflow.com"] = (new[] { DayOfWeek.Monday, DayOfWeek.Tuesday }, 13, 19),
            ["camille.laurent@linguaflow.com"] = (Days(DayOfWeek.Tuesday, DayOfWeek.Saturday), 9, 15),
            ["emma.carter@linguaflow.com"] = (Days(DayOfWeek.Monday, DayOfWeek.Friday), 9, 14),
            ["daniel.brooks@linguaflow.com"] = (Days(DayOfWeek.Tuesday, DayOfWeek.Saturday), 14, 20),
            ["grace.whitaker@linguaflow.com"] = (Days(DayOfWeek.Wednesday, DayOfWeek.Sunday), 10, 16),
            ["lucia.fernandez@linguaflow.com"] = (Days(DayOfWeek.Monday, DayOfWeek.Thursday), 10, 16),
            ["mateo.ramirez@linguaflow.com"] = (Days(DayOfWeek.Wednesday, DayOfWeek.Sunday), 13, 19),
            ["carmen.ortega@linguaflow.com"] = (Days(DayOfWeek.Monday, DayOfWeek.Friday), 15, 21),
            ["anna.keller@linguaflow.com"] = (Days(DayOfWeek.Monday, DayOfWeek.Friday), 8, 13),
            ["lukas.weber@linguaflow.com"] = (new[] { DayOfWeek.Monday, DayOfWeek.Wednesday, DayOfWeek.Friday }, 14, 20),
            ["sophie.neumann@linguaflow.com"] = (Days(DayOfWeek.Tuesday, DayOfWeek.Saturday), 10, 16),
            ["giulia.romano@linguaflow.com"] = (Days(DayOfWeek.Tuesday, DayOfWeek.Saturday), 9, 15),
            ["marco.bellini@linguaflow.com"] = (Days(DayOfWeek.Monday, DayOfWeek.Thursday), 15, 21),
            ["chiara.conti@linguaflow.com"] = (new[] { DayOfWeek.Monday, DayOfWeek.Wednesday, DayOfWeek.Friday }, 10, 16)
        };

        /// <summary>
        /// Gives the demo and sample tutors a weekly schedule when they have none. A tutor the admin created is never
        /// touched: it starts with an empty schedule that the admin or the tutor fills in.
        /// </summary>
        private void SeedSampleSchedules()
        {
            var emails = SampleSchedules.Keys.ToList();
            var tutors = _context.Tutors
                .Include(t => t.AvailabilitySlots)
                .Where(t => t.Email != null && emails.Contains(t.Email))
                .ToList();

            foreach (var tutor in tutors.Where(t => t.AvailabilitySlots.Count == 0))
            {
                var (days, fromHour, toHour) = SampleSchedules[tutor.Email!];

                foreach (var day in days)
                {
                    tutor.AvailabilitySlots.Add(new TutorAvailability
                    {
                        Day = day,
                        StartMinute = fromHour * 60,
                        EndMinute = toHour * 60
                    });
                }
            }
        }

        /// <summary>
        /// Invented sample tutors so every language has three tutors in development (a full row of cards).
        /// A language gets samples only until it has three tutors, so tutors the admin added count towards the three.
        /// French starts with the two demo tutors created above.
        /// </summary>
        private void SeedSampleTutors()
        {
            var samples = new (string Language, string First, string Last, string Email, string Bio)[]
            {
                ("English", "Emma", "Carter", "emma.carter@linguaflow.com",
                    "English tutor from Toronto who enjoys helping students build confidence in everyday conversation and workplace English."),
                ("English", "Daniel", "Brooks", "daniel.brooks@linguaflow.com",
                    "English tutor from Manchester with a background in academic writing and exam preparation."),
                ("English", "Grace", "Whitaker", "grace.whitaker@linguaflow.com",
                    "English tutor from Vancouver who focuses on pronunciation and fluent everyday conversation."),
                ("French", "Camille", "Laurent", "camille.laurent@linguaflow.com",
                    "French tutor from Montreal who teaches conversation and Canadian French for work and daily life."),
                ("Spanish", "Lucia", "Fernandez", "lucia.fernandez@linguaflow.com",
                    "Spanish tutor from Madrid, focused on conversation, grammar and pronunciation."),
                ("Spanish", "Mateo", "Ramirez", "mateo.ramirez@linguaflow.com",
                    "Spanish tutor from Mexico City who teaches travel and business Spanish."),
                ("Spanish", "Carmen", "Ortega", "carmen.ortega@linguaflow.com",
                    "Spanish tutor from Buenos Aires who focuses on pronunciation and Latin American Spanish."),
                ("German", "Anna", "Keller", "anna.keller@linguaflow.com",
                    "German tutor from Berlin, with experience in beginner courses and everyday German."),
                ("German", "Lukas", "Weber", "lukas.weber@linguaflow.com",
                    "German tutor from Vienna who focuses on German for work and study."),
                ("German", "Sophie", "Neumann", "sophie.neumann@linguaflow.com",
                    "German tutor from Hamburg who teaches conversation and exam preparation."),
                ("Italian", "Giulia", "Romano", "giulia.romano@linguaflow.com",
                    "Italian tutor from Rome who teaches conversation, culture and travel Italian."),
                ("Italian", "Marco", "Bellini", "marco.bellini@linguaflow.com",
                    "Italian tutor from Milan with a background in business communication."),
                ("Italian", "Chiara", "Conti", "chiara.conti@linguaflow.com",
                    "Italian tutor from Florence who teaches art, culture and everyday Italian.")
            };

            const int TutorsPerLanguage = 3;

            foreach (var languageGroup in samples.GroupBy(s => s.Language))
            {
                var language = _context.Languages.FirstOrDefault(l => l.Name == languageGroup.Key);

                if (language == null)
                {
                    continue;
                }

                var count = _context.Tutors.Count(t => t.LanguageId == language.Id);

                foreach (var sample in languageGroup)
                {
                    if (count >= TutorsPerLanguage)
                    {
                        break;
                    }

                    if (_context.Tutors.Any(t => t.Email == sample.Email))
                    {
                        continue;
                    }

                    _context.Tutors.Add(new Tutor
                    {
                        FirstName = sample.First,
                        LastName = sample.Last,
                        Email = sample.Email,
                        Bio = sample.Bio,
                        LanguageId = language.Id
                    });
                    count++;
                }
            }
        }

        /// <summary>
        /// Outside development no account is created with a password that is written in the code.
        /// An admin is created only when Seed:AdminEmail and Seed:AdminPassword are configured
        /// (for example as environment variables Seed__AdminEmail and Seed__AdminPassword).
        /// </summary>
        private async Task SeedConfiguredAdminAsync()
        {
            var email = _configuration["Seed:AdminEmail"];
            var password = _configuration["Seed:AdminPassword"];

            if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(password))
            {
                return;
            }

            await EnsureUserAsync(email, password, AdminRole);
        }

        private async Task EnsureUserAsync(string email, string password, string role)
        {
            if (await _userManager.FindByEmailAsync(email) != null)
            {
                return;
            }

            var user = new IdentityUser
            {
                UserName = email,
                Email = email,
                EmailConfirmed = true
            };

            ThrowIfFailed(await _userManager.CreateAsync(user, password), $"user {email}");
            ThrowIfFailed(await _userManager.AddToRoleAsync(user, role), $"role of user {email}");
        }

        private static void ThrowIfFailed(IdentityResult result, string what)
        {
            if (!result.Succeeded)
            {
                var errors = string.Join(", ", result.Errors.Select(e => e.Description));
                throw new InvalidOperationException($"Could not create {what}: {errors}");
            }
        }
    }
}
