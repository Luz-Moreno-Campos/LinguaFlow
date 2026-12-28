using Linguaflow.DAL;
using LinguaFlowUI.Data;
using Microsoft.AspNetCore.Identity;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;

namespace LinguaFlow.Tests
{
    public class DatabaseInitializerTests
    {
        private sealed class FakeEnvironment : IHostEnvironment
        {
            public string EnvironmentName { get; set; } = Environments.Production;

            public string ApplicationName { get; set; } = "LinguaFlowUI";

            public string ContentRootPath { get; set; } = AppContext.BaseDirectory;

            public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
        }

        private static ServiceProvider BuildServices(
            SqliteConnection connection,
            string environment,
            Dictionary<string, string?>? settings = null)
        {
            var configuration = new ConfigurationBuilder()
                .AddInMemoryCollection(settings ?? new Dictionary<string, string?>())
                .Build();

            var services = new ServiceCollection();
            services.AddLogging();
            services.AddSingleton<IConfiguration>(configuration);
            services.AddSingleton<IHostEnvironment>(new FakeEnvironment { EnvironmentName = environment });
            services.AddDbContext<LinguaFlowContext>(options => options.UseSqlite(connection));
            services.AddIdentityCore<IdentityUser>()
                .AddRoles<IdentityRole>()
                .AddEntityFrameworkStores<LinguaFlowContext>();
            services.AddScoped<DatabaseInitializer>();

            return services.BuildServiceProvider();
        }

        private static async Task InitializeAsync(ServiceProvider provider)
        {
            using var scope = provider.CreateScope();
            await scope.ServiceProvider.GetRequiredService<DatabaseInitializer>().InitializeAsync();
        }

        private static SqliteConnection OpenConnection()
        {
            var connection = new SqliteConnection("Data Source=:memory:");
            connection.Open();
            return connection;
        }

        [Fact]
        public async Task Development_CreatesRolesCatalogDemoAccountsAndSampleTutors()
        {
            using var connection = OpenConnection();
            using var provider = BuildServices(connection, Environments.Development);

            await InitializeAsync(provider);

            using var scope = provider.CreateScope();
            var context = scope.ServiceProvider.GetRequiredService<LinguaFlowContext>();
            var users = scope.ServiceProvider.GetRequiredService<UserManager<IdentityUser>>();

            Assert.Equal(
                new[] { "Admin", "Student", "Tutor" },
                await context.Roles.Select(r => r.Name!).OrderBy(n => n).ToListAsync());
            Assert.Equal(
                new[] { "English", "Spanish", "French", "German", "Italian" },
                await context.Languages.OrderBy(l => l.Id).Select(l => l.Name).ToListAsync());
            Assert.Equal(4, await context.Courses.CountAsync());
            Assert.Equal(15, await context.Tutors.CountAsync());

            var admin = await users.FindByEmailAsync("admin@linguaflow.com");
            Assert.NotNull(admin);
            Assert.True(await users.IsInRoleAsync(admin!, "Admin"));
            Assert.True(await users.CheckPasswordAsync(admin!, "AdminPassword123!"));

            var student = await users.FindByEmailAsync("student@linguaflow.com");
            Assert.True(await users.IsInRoleAsync(student!, "Student"));
            Assert.True(await context.Students.AnyAsync(s => s.Email == "student@linguaflow.com"));
        }

        [Fact]
        public async Task Production_CreatesNoAccountsWithPasswordsFromTheCode()
        {
            using var connection = OpenConnection();
            using var provider = BuildServices(connection, Environments.Production);

            await InitializeAsync(provider);

            using var scope = provider.CreateScope();
            var context = scope.ServiceProvider.GetRequiredService<LinguaFlowContext>();

            Assert.Empty(await context.Users.ToListAsync());
            Assert.Empty(await context.Tutors.ToListAsync());
            Assert.Empty(await context.Students.ToListAsync());
            Assert.Equal(3, await context.Roles.CountAsync());
            Assert.Equal(5, await context.Languages.CountAsync());
            Assert.Equal(4, await context.Courses.CountAsync());
        }

        [Fact]
        public async Task EveryCourse_HasAProperDescription()
        {
            using var connection = OpenConnection();
            using var provider = BuildServices(connection, Environments.Production);

            await InitializeAsync(provider);

            using var scope = provider.CreateScope();
            var courses = await scope.ServiceProvider.GetRequiredService<LinguaFlowContext>().Courses.ToListAsync();
            Assert.Equal(4, courses.Count);
            Assert.All(courses, c => Assert.True(c.Description!.Length > 150, c.Title));
        }

        [Fact]
        public async Task OldShortDescriptions_AreReplaced_ButACustomDescriptionIsKept()
        {
            using var connection = OpenConnection();
            using var provider = BuildServices(connection, Environments.Production);
            await InitializeAsync(provider);
            using (var scope = provider.CreateScope())
            {
                var context = scope.ServiceProvider.GetRequiredService<LinguaFlowContext>();
                context.Courses.Single(c => c.Title == "Business").Description =
                    "Professional vocabulary and communication for meetings, emails and presentations.";
                context.Courses.Single(c => c.Title == "Travel").Description = "Written by the admin";
                await context.SaveChangesAsync();
            }

            await InitializeAsync(provider);

            using var check = provider.CreateScope();
            var courses = await check.ServiceProvider.GetRequiredService<LinguaFlowContext>().Courses.ToListAsync();
            Assert.True(courses.Single(c => c.Title == "Business").Description!.Length > 150);
            Assert.Equal("Written by the admin", courses.Single(c => c.Title == "Travel").Description);
        }

        [Fact]
        public async Task EveryCourse_HasAnHourlyRate()
        {
            using var connection = OpenConnection();
            using var provider = BuildServices(connection, Environments.Production);

            await InitializeAsync(provider);

            using var scope = provider.CreateScope();
            var courses = await scope.ServiceProvider.GetRequiredService<LinguaFlowContext>().Courses.ToListAsync();
            Assert.Equal(45m, courses.Single(c => c.Title == "Business").HourlyRate);
            Assert.Equal(40m, courses.Single(c => c.Title == "Academic").HourlyRate);
            Assert.Equal(35m, courses.Single(c => c.Title == "Travel").HourlyRate);
            Assert.Equal(50m, courses.Single(c => c.Title == "Specific Purposes").HourlyRate);
        }

        [Fact]
        public async Task OldMonthlySamplePrices_AreReplaced_ButARateTheAdminSetIsKept()
        {
            using var connection = OpenConnection();
            using var provider = BuildServices(connection, Environments.Production);
            await InitializeAsync(provider);
            using (var scope = provider.CreateScope())
            {
                var context = scope.ServiceProvider.GetRequiredService<LinguaFlowContext>();
                context.Courses.Single(c => c.Title == "Business").HourlyRate = 250m;
                context.Courses.Single(c => c.Title == "Travel").HourlyRate = 38.50m;
                await context.SaveChangesAsync();
            }

            await InitializeAsync(provider);

            using var check = provider.CreateScope();
            var courses = await check.ServiceProvider.GetRequiredService<LinguaFlowContext>().Courses.ToListAsync();
            Assert.Equal(45m, courses.Single(c => c.Title == "Business").HourlyRate);
            Assert.Equal(38.50m, courses.Single(c => c.Title == "Travel").HourlyRate);
        }

        [Fact]
        public async Task Production_CreatesOnlyTheAdminThatIsConfigured()
        {
            using var connection = OpenConnection();
            using var provider = BuildServices(connection, Environments.Production, new Dictionary<string, string?>
            {
                ["Seed:AdminEmail"] = "owner@school.example",
                ["Seed:AdminPassword"] = "Chosen-Secret-42!"
            });

            await InitializeAsync(provider);

            using var scope = provider.CreateScope();
            var users = scope.ServiceProvider.GetRequiredService<UserManager<IdentityUser>>();

            var owner = await users.FindByEmailAsync("owner@school.example");
            Assert.NotNull(owner);
            Assert.True(await users.IsInRoleAsync(owner!, "Admin"));
            Assert.Null(await users.FindByEmailAsync("admin@linguaflow.com"));
            Assert.Single(users.Users);
        }

        [Fact]
        public async Task Production_AdminWithAWeakPassword_FailsLoudly()
        {
            using var connection = OpenConnection();
            using var provider = BuildServices(connection, Environments.Production, new Dictionary<string, string?>
            {
                ["Seed:AdminEmail"] = "owner@school.example",
                ["Seed:AdminPassword"] = "123"
            });

            await Assert.ThrowsAsync<InvalidOperationException>(() => InitializeAsync(provider));
        }

        [Fact]
        public async Task RunningTwice_DoesNotDuplicateAnything()
        {
            using var connection = OpenConnection();
            using var provider = BuildServices(connection, Environments.Development);

            await InitializeAsync(provider);
            await InitializeAsync(provider);

            using var scope = provider.CreateScope();
            var context = scope.ServiceProvider.GetRequiredService<LinguaFlowContext>();

            Assert.Equal(3, await context.Users.CountAsync());
            Assert.Equal(3, await context.Roles.CountAsync());
            Assert.Equal(5, await context.Languages.CountAsync());
            Assert.Equal(4, await context.Courses.CountAsync());
            Assert.Equal(15, await context.Tutors.CountAsync());
            Assert.Equal(1, await context.Students.CountAsync());
        }

        [Fact]
        public async Task Development_GivesEveryLanguageThreeSampleTutors_WithUniqueEmails()
        {
            using var connection = OpenConnection();
            using var provider = BuildServices(connection, Environments.Development);

            await InitializeAsync(provider);

            using var scope = provider.CreateScope();
            var context = scope.ServiceProvider.GetRequiredService<LinguaFlowContext>();
            var perLanguage = await context.Tutors.GroupBy(t => t.LanguageId).Select(g => g.Count()).ToListAsync();
            Assert.Equal(5, perLanguage.Count);
            Assert.All(perLanguage, count => Assert.Equal(3, count));
            var emails = await context.Tutors.Select(t => t.Email).ToListAsync();
            Assert.Equal(emails.Count, emails.Distinct().Count());
        }

        [Fact]
        public async Task Development_TopsUpAnOlderDatabaseToThreeTutorsPerLanguage_CountingTheAdminsOwn()
        {
            using var connection = OpenConnection();
            using var provider = BuildServices(connection, Environments.Development);
            await InitializeAsync(provider);
            using (var scope = provider.CreateScope())
            {
                // An older database: only the French tutors, and the admin added their own Spanish tutor.
                var context = scope.ServiceProvider.GetRequiredService<LinguaFlowContext>();
                var spanish = await context.Languages.SingleAsync(l => l.Name == "Spanish");
                context.Tutors.RemoveRange(context.Tutors.Where(t => t.Language.Name != "French"));
                await context.SaveChangesAsync();
                context.Tutors.Add(new LinguaFlow.Models.Tutor
                {
                    FirstName = "Sofia", LastName = "Admin", Email = "sofia@school.example",
                    Bio = "Added by the admin", LanguageId = spanish.Id
                });
                await context.SaveChangesAsync();
            }

            await InitializeAsync(provider);

            using var check = provider.CreateScope();
            var db = check.ServiceProvider.GetRequiredService<LinguaFlowContext>();
            var counts = await db.Tutors.GroupBy(t => t.Language.Name).ToDictionaryAsync(g => g.Key, g => g.Count());
            Assert.Equal(3, counts["French"]);    // the two demo tutors and one sample
            Assert.Equal(3, counts["Spanish"]);   // the admin's own tutor counts towards the three
            Assert.Equal(3, counts["English"]);
            Assert.Equal(3, counts["German"]);
            Assert.Equal(3, counts["Italian"]);
            Assert.Contains(await db.Tutors.Select(t => t.Email).ToListAsync(), e => e == "sofia@school.example");
        }

        [Fact]
        public async Task Development_GivesEverySampleTutorAWeeklySchedule()
        {
            using var connection = OpenConnection();
            using var provider = BuildServices(connection, Environments.Development);

            await InitializeAsync(provider);

            using var scope = provider.CreateScope();
            var context = scope.ServiceProvider.GetRequiredService<LinguaFlowContext>();
            var tutors = await context.Tutors.Include(t => t.AvailabilitySlots).ToListAsync();
            Assert.Equal(15, tutors.Count);
            Assert.All(tutors, t => Assert.NotEmpty(t.AvailabilitySlots));
            // Claire teaches Monday to Saturday, 10 am to 3 pm.
            var claire = tutors.Single(t => t.Email == "tutor@linguaflow.com");
            Assert.Equal(6, claire.AvailabilitySlots.Count);
            Assert.All(claire.AvailabilitySlots, b => { Assert.Equal(600, b.StartMinute); Assert.Equal(900, b.EndMinute); });
        }

        [Fact]
        public async Task Development_GivesSchedulesToSampleTutorsWhoHaveNone_ButNotToTutorsTheAdminCreated()
        {
            using var connection = OpenConnection();
            using var provider = BuildServices(connection, Environments.Development);
            await InitializeAsync(provider);
            using (var scope = provider.CreateScope())
            {
                // An older database: the schedules do not exist yet, and the admin added their own tutor.
                var context = scope.ServiceProvider.GetRequiredService<LinguaFlowContext>();
                var spanish = await context.Languages.SingleAsync(l => l.Name == "Spanish");
                context.TutorAvailabilities.RemoveRange(context.TutorAvailabilities);
                context.Tutors.Add(new LinguaFlow.Models.Tutor
                {
                    FirstName = "Sofia", LastName = "Admin", Email = "sofia@school.example", LanguageId = spanish.Id
                });
                await context.SaveChangesAsync();
            }

            await InitializeAsync(provider);

            using var check = provider.CreateScope();
            var db = check.ServiceProvider.GetRequiredService<LinguaFlowContext>();
            var tutors = await db.Tutors.Include(t => t.AvailabilitySlots).ToListAsync();
            Assert.All(tutors.Where(t => t.Email != "sofia@school.example"), t => Assert.NotEmpty(t.AvailabilitySlots));
            Assert.Empty(tutors.Single(t => t.Email == "sofia@school.example").AvailabilitySlots);
        }

        [Fact]
        public async Task ExistingCatalog_IsNotOverwritten()
        {
            using var connection = OpenConnection();
            using var provider = BuildServices(connection, Environments.Production);

            using (var scope = provider.CreateScope())
            {
                var context = scope.ServiceProvider.GetRequiredService<LinguaFlowContext>();
                await context.Database.EnsureCreatedAsync();
                context.Languages.Add(new LinguaFlow.Models.Language { Name = "Klingon" });
                await context.SaveChangesAsync();
            }

            await InitializeAsync(provider);

            using var check = provider.CreateScope();
            var names = await check.ServiceProvider.GetRequiredService<LinguaFlowContext>()
                .Languages.Select(l => l.Name).ToListAsync();
            Assert.Equal(new[] { "Klingon" }, names);
        }
    }
}
