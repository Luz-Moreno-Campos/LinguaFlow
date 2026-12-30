using Linguaflow.DAL;
using LinguaFlow.BLL;
using LinguaFlowUI.Data;
using LinguaFlowUI.Email;
using LinguaFlowUI.Payments;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.UI.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace LinguaFlowUI
{
    public class Program
    {
        public static async Task Main(string[] args)
        {
            var builder = WebApplication.CreateBuilder(args);

            // Add services to the container.
            builder.Services.AddControllersWithViews(options =>
            {
                // Every POST, PUT and DELETE action requires an antiforgery token (protection against CSRF).
                options.Filters.Add(new AutoValidateAntiforgeryTokenAttribute());
            });
            builder.Services.AddRazorPages();

            builder.Services.AddDbContext<LinguaFlowContext>(options =>
                options.UseSqlServer(builder.Configuration.GetConnectionString("DefaultConnection")));

            builder.Services.AddDefaultIdentity<IdentityUser>(options =>
            {
                options.SignIn.RequireConfirmedAccount = true;
                options.User.RequireUniqueEmail = true;
            })
            .AddRoles<IdentityRole>()
            .AddEntityFrameworkStores<LinguaFlowContext>();

            // Emails: in development they are saved as files (see FileEmailDelivery). A real
            // delivery can replace this registration without changing any other code.
            builder.Services.AddSingleton<IEmailDelivery>(provider => new FileEmailDelivery(
                Path.Combine(
                    builder.Environment.ContentRootPath,
                    builder.Configuration["Email:Folder"] ?? "App_Data/emails"),
                provider.GetRequiredService<ILogger<FileEmailDelivery>>()));
            builder.Services.AddTransient<IEmailSender, IdentityEmailSender>();

            builder.Services.AddScoped<TutorRepository>();
            builder.Services.AddScoped<TutorService>();
            builder.Services.AddScoped<TutorAvailabilityRepository>();
            builder.Services.AddScoped<TutorScheduleService>();

            builder.Services.AddScoped<CourseRepository>();
            builder.Services.AddScoped<CourseService>();

            builder.Services.AddScoped<LanguageRepository>();
            builder.Services.AddScoped<LanguageService>();

            builder.Services.AddScoped<StudentRepository>();
            builder.Services.AddScoped<StudentService>();

            builder.Services.AddScoped<EnrollmentRepository>();
            builder.Services.AddSingleton(TimeProvider.System);
            builder.Services.AddScoped<LessonBookingService>();
            builder.Services.AddScoped<EnrollmentService>();

            builder.Services.AddScoped<TutorFeeRepository>();
            builder.Services.AddScoped<TutorFeeService>();

            builder.Services.AddScoped<PaymentRepository>();
            builder.Services.AddScoped<PaymentService>();
            builder.Services.AddScoped<InvoiceService>();
            builder.Services.AddScoped<InvoiceExclusionRepository>();
            builder.Services.AddScoped<InvoiceExclusionService>();
            builder.Services.AddScoped<InvoiceAutomationRepository>();
            builder.Services.AddScoped<AutomaticInvoiceService>();
            builder.Services.AddHostedService<AutomaticInvoiceWorker>();

            builder.Services.AddSingleton(
                builder.Configuration.GetSection("Payments").Get<PaymentInstructions>() ?? new PaymentInstructions());
            builder.Services.AddSingleton(
                builder.Configuration.GetSection("Stripe").Get<StripeSettings>() ?? new StripeSettings());
            builder.Services.AddSingleton<IPaymentGateway, StripePaymentGateway>();
            builder.Services.AddScoped<NotificationService>();

            builder.Services.AddScoped<AdminService>();

            builder.Services.AddScoped<DatabaseInitializer>();

            var app = builder.Build();

            // Create or migrate the database and add the roles, catalog and accounts.
            using (var scope = app.Services.CreateScope())
            {
                await scope.ServiceProvider
                    .GetRequiredService<DatabaseInitializer>()
                    .InitializeAsync();
            }

            // Configure the HTTP request pipeline.
            if (!app.Environment.IsDevelopment())
            {
                app.UseExceptionHandler("/Home/Error");
                // The default HSTS value is 30 days. You may want to change this for production scenarios, see https://aka.ms/aspnetcore-hsts.
                app.UseHsts();
            }

            app.UseHttpsRedirection();
            app.UseStaticFiles();

            app.UseRouting();

            app.UseAuthentication();
            app.UseAuthorization();

            app.MapControllerRoute(
                name: "default",
                pattern: "{controller=Home}/{action=Index}/{id?}");

            app.MapRazorPages();

            await app.RunAsync();
        }
    }
}
