using LinguaFlow.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Linguaflow.DAL
{
    public class LinguaFlowContext : IdentityDbContext<IdentityUser>
    {
        public LinguaFlowContext(DbContextOptions<LinguaFlowContext> options)
            : base(options)
        {
        }

        // DbSets
        public DbSet<Tutor> Tutors { get; set; }
        public DbSet<Student> Students { get; set; }
        public DbSet<Course> Courses { get; set; }
        public DbSet<Language> Languages { get; set; }
        public DbSet<Enrollment> Enrollments { get; set; }
        public DbSet<TutorFee> TutorFees { get; set; }
        public DbSet<Payment> Payments { get; set; }
        public DbSet<EnrollmentStatusChange> EnrollmentStatusChanges { get; set; }
        public DbSet<TutorAvailability> TutorAvailabilities { get; set; }
        public DbSet<EnrollmentLesson> EnrollmentLessons { get; set; }
        public DbSet<InvoiceExclusion> InvoiceExclusions { get; set; }
        public DbSet<InvoiceAutomationSettings> InvoiceAutomationSettings { get; set; }
        public DbSet<AutomaticInvoiceRun> AutomaticInvoiceRuns { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);

            // PRIMARY KEYS
            modelBuilder.Entity<Language>().HasKey(l => l.Id);
            modelBuilder.Entity<Tutor>().HasKey(t => t.Id);
            modelBuilder.Entity<Course>().HasKey(c => c.Id);
            modelBuilder.Entity<Student>().HasKey(s => s.Id);
            modelBuilder.Entity<Enrollment>().HasKey(e => e.Id);
            modelBuilder.Entity<TutorFee>().HasKey(tf => tf.Id);
            modelBuilder.Entity<Payment>().HasKey(p => p.Id);


            // PROPERTIES AND CONSTRAINTS

            // Language
            modelBuilder.Entity<Language>()
                .Property(l => l.Name)
                .IsRequired()
                .HasMaxLength(50);


            // Tutor
            modelBuilder.Entity<Tutor>()
                .Property(t => t.FirstName)
                .IsRequired()
                .HasMaxLength(50);

            modelBuilder.Entity<Tutor>()
                .Property(t => t.LastName)
                .IsRequired()
                .HasMaxLength(50);

            modelBuilder.Entity<Tutor>()
                .Property(t => t.Email)
                .HasMaxLength(100);

            // The email links a tutor profile to the login account, so it must be unique when it is set.
            modelBuilder.Entity<Tutor>()
                .HasIndex(t => t.Email)
                .IsUnique()
                .HasFilter("[Email] IS NOT NULL");

            modelBuilder.Entity<Tutor>()
                .Property(t => t.Bio)
                .HasMaxLength(500);

            // Tutor weekly schedule: blocks of time in minutes after midnight, deleted together with their tutor.
            modelBuilder.Entity<TutorAvailability>(entity =>
            {
                entity.HasOne(a => a.Tutor)
                    .WithMany(t => t.AvailabilitySlots)
                    .HasForeignKey(a => a.TutorId)
                    .OnDelete(DeleteBehavior.Cascade);

                entity.HasIndex(a => new { a.TutorId, a.Day, a.StartMinute });

                entity.ToTable(table => table.HasCheckConstraint(
                    "CK_TutorAvailabilities_Minutes",
                    "[StartMinute] >= 0 AND [EndMinute] <= 1440 AND [StartMinute] < [EndMinute]"));
            });

            // The weekly lessons of an enrollment: deleted together with it, always 1, 1.5 or 2 hours inside one day.
            modelBuilder.Entity<EnrollmentLesson>(entity =>
            {
                entity.HasOne(l => l.Enrollment)
                    .WithMany(e => e.Lessons)
                    .HasForeignKey(l => l.EnrollmentId)
                    .OnDelete(DeleteBehavior.Cascade);

                entity.Ignore(l => l.EndMinute);

                entity.ToTable(table => table.HasCheckConstraint(
                    "CK_EnrollmentLessons_Time",
                    "[DurationMinutes] IN (60, 90, 120) AND [StartMinute] >= 0 AND [StartMinute] + [DurationMinutes] <= 1440"));
            });


            // Course
            modelBuilder.Entity<Course>()
                .Property(c => c.Title)
                .IsRequired()
                .HasMaxLength(100);

            modelBuilder.Entity<Course>()
                .Property(c => c.Description)
                .HasMaxLength(500);

            modelBuilder.Entity<Course>()
                .Property(c => c.HourlyRate)
                .HasPrecision(10, 2)
                .IsRequired();


            // Student
            modelBuilder.Entity<Student>()
                .Property(s => s.FirstName)
                .IsRequired()
                .HasMaxLength(50);

            modelBuilder.Entity<Student>()
                .Property(s => s.LastName)
                .IsRequired()
                .HasMaxLength(50);

            modelBuilder.Entity<Student>()
                .Property(s => s.Email)
                .IsRequired()
                .HasMaxLength(100);

            // The email links a student profile to the login account, so it must be unique.
            modelBuilder.Entity<Student>()
                .HasIndex(s => s.Email)
                .IsUnique();


            // Enrollment

            // A student cannot have two active enrollments with the same course and tutor.
            // Cancelled enrollments are kept as history, so the student can enroll again later.
            modelBuilder.Entity<Enrollment>()
               .HasIndex(e => new { e.StudentId, e.CourseId, e.TutorId })
               .IsUnique()
               .HasFilter("[Status] <> 'Cancelled'");

            modelBuilder.Entity<Enrollment>()

                .Property(e => e.EnrollmentDate)
                .IsRequired();
       

            modelBuilder.Entity<Enrollment>()
                .Property(e => e.Status)
                .IsRequired()
                .HasMaxLength(20); 


            // Tutor Fee
            modelBuilder.Entity<TutorFee>()
                .Property(tf => tf.FeeAmount)
                .HasPrecision(10, 2)
                .IsRequired();

            modelBuilder.Entity<TutorFee>()
                .Property(tf => tf.Status)
                .IsRequired()
                .HasMaxLength(20);

            modelBuilder.Entity<TutorFee>()
                .Property(tf => tf.CreatedAt)
                .IsRequired();

            modelBuilder.Entity<TutorFee>()
                .Property(tf => tf.PaidAt);
              

            // Status changes made by hand by the admin
            modelBuilder.Entity<EnrollmentStatusChange>().HasKey(c => c.Id);
            modelBuilder.Entity<EnrollmentStatusChange>().Property(c => c.FromStatus).IsRequired().HasMaxLength(50);
            modelBuilder.Entity<EnrollmentStatusChange>().Property(c => c.ToStatus).IsRequired().HasMaxLength(50);
            modelBuilder.Entity<EnrollmentStatusChange>().Property(c => c.Reason).IsRequired().HasMaxLength(500);
            modelBuilder.Entity<EnrollmentStatusChange>().Property(c => c.ChangedBy).IsRequired().HasMaxLength(256);
            modelBuilder.Entity<EnrollmentStatusChange>()
                .HasOne(c => c.Enrollment)
                .WithMany(e => e.StatusChanges)
                .HasForeignKey(c => c.EnrollmentId)
                .OnDelete(DeleteBehavior.Cascade);

            // Payment
            modelBuilder.Entity<Payment>()
                .Property(p => p.Amount)
                .HasPrecision(10, 2)
                .IsRequired();

            modelBuilder.Entity<Payment>().Property(p => p.Hours).HasPrecision(6, 2);
            modelBuilder.Entity<Payment>().Property(p => p.HourlyRate).HasPrecision(10, 2);
            modelBuilder.Entity<Payment>().Property(p => p.Subtotal).HasPrecision(10, 2);
            modelBuilder.Entity<Payment>().Property(p => p.GstAmount).HasPrecision(10, 2);
            modelBuilder.Entity<Payment>().Property(p => p.RstAmount).HasPrecision(10, 2);

            modelBuilder.Entity<Payment>()
                .Property(p => p.Status)
                .IsRequired()
                .HasMaxLength(50);

            modelBuilder.Entity<Payment>()
                .Property(p => p.Method)
                .IsRequired()
                .HasMaxLength(100);

            modelBuilder.Entity<Payment>()
                .Property(p => p.CreatedAt)
                .IsRequired();

            modelBuilder.Entity<Payment>()
                .Property(p => p.PaidAt);
               

           //RELATIONSHIPS

            // LANGUAGE (1:N) TUTORS
            modelBuilder.Entity<Tutor>()
                .HasOne(t => t.Language)
                .WithMany(l => l.Tutors)
                .HasForeignKey(t => t.LanguageId)
                .OnDelete(DeleteBehavior.Restrict);

            // TUTOR - COURSE (N:N)
            modelBuilder.Entity<Course>()
                .HasMany(c => c.Tutors)
                .WithMany(t => t.Courses);

            // STUDENT - ENROLLMENT (1:N)
            modelBuilder.Entity<Enrollment>()
                .HasOne(e => e.Student)
                .WithMany(s => s.Enrollments)
                .HasForeignKey(e => e.StudentId)
                .OnDelete(DeleteBehavior.Restrict);

            // TUTOR - ENROLLMENT (1:N)
            modelBuilder.Entity<Enrollment>()
                .HasOne(e => e.Tutor)
                .WithMany(t => t.Enrollments)
                .HasForeignKey(e => e.TutorId)
                .OnDelete(DeleteBehavior.Restrict);
            // COURSE - ENROLLMENT (1:N)
            modelBuilder.Entity<Enrollment>()
                .HasOne(e => e.Course)
                .WithMany(c => c.Enrollments)
                .HasForeignKey(e => e.CourseId)
                .OnDelete(DeleteBehavior.Restrict);

            // TUTOR - TUTOR FEE (1:N)
            modelBuilder.Entity<TutorFee>()
                .HasOne(tf => tf.Tutor)
                .WithMany(t => t.TutorFees)
                .HasForeignKey(tf => tf.TutorId)
                .OnDelete(DeleteBehavior.Restrict);

            // ENROLLMENT - TUTOR FEE (1:N: one fee for each payment)
            modelBuilder.Entity<TutorFee>()
                 .HasOne(tf => tf.Enrollment)
                 .WithMany(e => e.TutorFees)
                 .HasForeignKey(tf => tf.EnrollmentId)
                 .OnDelete(DeleteBehavior.Restrict);

            // PAYMENT - TUTOR FEE (1:1)
            modelBuilder.Entity<TutorFee>()
                 .HasOne(tf => tf.Payment)
                 .WithOne(p => p.TutorFee)
                 .HasForeignKey<TutorFee>(tf => tf.PaymentId)
                 .OnDelete(DeleteBehavior.Restrict);

            // ENROLLMENT - PAYMENT (1:N: the first payment, then one invoice for each later month)
            modelBuilder.Entity<Payment>()
                .HasOne(p => p.Enrollment)
                .WithMany(e => e.Payments)
                .HasForeignKey(p => p.EnrollmentId)
                .OnDelete(DeleteBehavior.Restrict);

            // A calendar month is charged once: two payments of an enrollment cannot end on the same day.
            modelBuilder.Entity<Payment>()
                .HasIndex(p => new { p.EnrollmentId, p.PeriodEnd })
                .IsUnique()
                .HasFilter("[PeriodEnd] IS NOT NULL");

            // The months an enrollment is not invoiced, with the reason: one choice for each enrollment and month.
            modelBuilder.Entity<InvoiceExclusion>(entity =>
            {
                entity.HasOne(x => x.Enrollment)
                    .WithMany()
                    .HasForeignKey(x => x.EnrollmentId)
                    .OnDelete(DeleteBehavior.Cascade);

                entity.Property(x => x.Reason).HasMaxLength(200).IsRequired();
                entity.HasIndex(x => new { x.EnrollmentId, x.Month }).IsUnique();
            });

            // A month is invoiced automatically once: it has at most one run.
            modelBuilder.Entity<AutomaticInvoiceRun>()
                .HasIndex(r => r.Month)
                .IsUnique();

        }
    }
}

