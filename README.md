# LinguaFlow 🌍📚

**LinguaFlow** is a full-stack language course platform built with .NET 8. 
It connects students with specialized language tutors from a veriery of languages across different study programs (Business, Travel, Academic, Specific Purposes, and more).

The application is engineered using an **N-Tier Architecture** to maintain clean separation of concerns, scalability, and maintainability.

---

## 🏗️ Architecture & Project Structure (N-Tier)

The solution is divided into four main projects:

* **`Linguaflow.DAL` (Data Access Layer):** 
  * Implements Entity Framework Core with a **Code-First** approach and custom configurations via **Fluent API**.
  * Manages database contexts (`DbContext`), migrations, repositories, and direct database persistence with SQL Server.
* **`LinguaFlow.BLL` (Business Logic Layer):** 
  * Contains core domain logic, service layers, authorization workflows, business validation rules, and enrollment operations.
* **`LinguaFlow.Models`:** 
  * Contains domain entities, ViewModels, DTOs, and Data Annotations for validation across layers.
* **`LinguaFlow` (Presentation Layer, ASP.NET Core MVC):** 
  * ASP.NET Core MVC web project handling HTTP requests, UI controllers, Razor views, Razor layouts, and client-side scripts.

---

## 📸 Key Features & Workflow (UI Flow)

### 👤 Anonymous Users
* **Landing Page & Explore Tutors:** Browse available tutors by language, language courses, and each tutor's weekly schedule.
* **Authentication Prompt:** Viewing tutors and courses is open to all visitors, but enrolling requires logging in or registering.
* **Registration:** Anyone can register with their name, email and password. New accounts get the `Student` role and a student profile (or are linked to the profile an admin already created with the same email). If an admin already created a tutor with that email, the account gets the `Tutor` role instead. The confirmation link is sent by email.

### 🎓 Student Role
* **Courses:** each course has a description, a minimum of 1 hour a week, lessons of 1, 1.5 or 2 hours, and a price per hour (the sample prices are invented). Students are charged by the hour, once per calendar month, for the lessons scheduled in that month. A note tells students they can take as many hours a week as they like, depending on their goals.
* **Course Enrollment:** Select a desired language, choose a course,  view available tutors along with their profiles and weekly schedules, then pick the weekly lessons from the tutor's free times (a start time on the hour or half hour, and a length of 1, 1.5 or 2 hours) and request the enrollment. Times another student already booked are not offered, and a cancelled enrollment frees its times.
* **Enrollment Workflow:**
  1. The student requests an enrollment. They receive an email with the date of the first class, the weekly lessons, every class they are paying for, the hours at the hourly price, GST (5%), retail sales tax (7%), the total, the bank details for an e-transfer or bank transfer, and a reference code (for example `LF-00012`). The confirmation email repeats the first class date and the lessons.
  2. The student pays and replies to that email with the receipt. If card payments are set up (see below), they can instead click **Pay by card** in `My Courses`.
  3. The admin records the payment, which confirms the enrollment. The student and the tutor are emailed, and the student is told they will receive an email with the link to connect to their lesson.
  4. Students cannot confirm an enrollment themselves. They can cancel it while it is still pending.
* **Billing:** students are charged by the hour, one calendar month at a time. Weeks start on Monday and classes always start the week after the enrollment, so the student has time to pay. The first payment covers the classes from the first one to the end of that month (when the first class is in the next month, that month is charged). For example, a student who enrolls on Wednesday, March 4 and takes Mondays for 1 hour pays for the Mondays of March 9, 16, 23 and 30: 4 hours at the hourly price, plus taxes. The tutor fee is 60% of the amount before tax. The dates use Winnipeg time. For each later month the admin picks the month on the Payments page and clicks **Review invoices**: a list shows every confirmed enrollment with its classes and amount, ticked by default. The admin unticks the students who should not be invoiced (a reason is required; it appears in the confirmation message and is kept, so the Payments page lists it later, and the next review of that month starts with that student unticked), and clicks **Create and email the invoices**, so every ticked student gets one invoice, emailed with its own payment reference. For a student who pays ahead, the admin chooses a first and last month in that student's row (up to a year ahead): one invoice covers all those months. A period that the first payment or an earlier invoice already covers, even in part, is not charged again, so that student is left out of the monthly invoices for those months, and cancelled enrollments get no more invoices. The admin can also switch on **Automatic invoices** on the Payments page (off at first) and choose a day from 1 to 28 (20 by default): from that day of each month, the application creates and emails the invoices of the next month by itself, with the same rules as the review list, and leaves out the students the admin saved a reason for. It checks once an hour, creates each month once, and shows the result of the last run on the page. A student who enrolls after that day is not included, so the admin uses the review list for them.
* **Student Panel (`My Courses`):** Monitor course statuses and the first class date and weekly lessons, see whether the payment was received, pay by card (when set up) and cancel pending enrollments.
* **Profile Management (`My Profile`):** Update personal details and manage account credentials / password changes.

### 🛡️ Admin Role
* **Dashboard & Metrics:** Total students, tutors and enrollments, payments received and pending, and tutor fees pending.
* **Payments page:** Lists every student payment and tutor fee. The admin records a payment as received (choosing E-transfer or Debit/credit card), which confirms the enrollment, and marks tutor fees as paid.
* **Tutor Management:** Full CRUD functionality, detailed profile views, and filtering options by name and language. The admin sets each tutor's weekly schedule.
* **Student Management:** Full CRUD functionality, filtering options  and detailed views for registered students.
* **Enrollment Oversight:** Comprehensive listing of all system enrollments with multi-criteria filtering (by Student, Tutor, Course, and Status). The admin can also set a status by hand; this needs a written reason, and every manual change is logged (who, when, from and to, and the reason) and shown on the enrollment's details page.

### 🧑‍🏫 Tutor Role
* **Registration:** An admin creates the tutor with an email. When that person registers with the same email, the account is linked to the tutor profile. The email cannot be changed once set.
* **Tutor Panel:** `My Students` (enrollments and the student's email), `My Fees` (pending and paid totals) and `My Profile` (edit bio, weekly schedule and password; the name and email are managed by the admin). A tutor only sees their own data.

---

## 🛠️ Tech Stack & Dependencies

* **Framework:** .NET 8
* **Architecture:** N-Tier (DAL, BLL, Models, MVC)
* **Database & ORM:** SQL Server, Entity Framework Core 8 (Code-First using Fluent API)
* **Identity & Security:** ASP.NET Core Identity (Role-based Authorization: `Admin`, `Tutor`, `Student`)
* **Email:** an `IEmailDelivery` interface. In development each email is saved as an HTML file in `LinguaFlow/App_Data/emails` instead of being sent, so no account is needed. There is no real email provider yet.
* **Card payments:** Stripe Checkout in **test mode** (the `Stripe.net` package). The card is typed on Stripe's own page, so card numbers never reach this application.
* **Frontend & UI:** Razor Views, HTML5, CSS3, Bootstrap 5 restyled with a custom design system in `wwwroot/css/site.css` (colours, headings, buttons, cards, tables and status badges). The Inter and Fraunces fonts are included in the project (SIL Open Font License), so pages never load fonts from another server
* **Client-Side Validation:** 
  * **jQuery & jQuery Validation:** Handles client-side form validation rules.
  * **jQuery Unobtrusive Validation:** Parses C# Data Annotations directly from Razor views to show instant error messages in the browser without reloading the page

### Key NuGet Packages
* `Microsoft.AspNetCore.Identity.EntityFrameworkCore`
* `Microsoft.AspNetCore.Identity.UI`
* `Microsoft.EntityFrameworkCore.SqlServer`
* `Microsoft.EntityFrameworkCore.Tools`
* `Microsoft.EntityFrameworkCore.Design`

---

## 🗄️ Domain Architecture (EF Core Code-First)

The domain model consists of **7 core entities** managed via EF Core Code-First with custom Fluent API mappings:

* **`Student` & `Tutor`:** Profiles linked to Identity security principals. Tutors teach a specific `Language` and provide 1-on-1 instruction. A student or tutor profile is linked to a login by email.
* **`Language`:** Defines the language taught by a tutor.
* **`Course`:** Catalog of specialized study programs (e.g., Business, Academic, Travel, Specific Purposes). Courses are taught 1-on-1; students can take multiple courses with the same or different tutors, but cannot have two active enrollments with the same course-tutor combination. A cancelled enrollment is kept as history and the student can enroll again.
* **`Enrollment`:** Central join entity connecting `Student`, `Tutor`, and `Course`. Tracks registration state (`PendingConfirmation`, `Confirmed`, `Active`, `Cancelled`).
* **`Payment`:** The first one is generated upon enrollment, then one more for each monthly invoice. Stores the period it covers, the hours and hourly price, GST, retail sales tax, the total, the status, the method and the date paid. The period of a payment is one month or, when a student pays ahead, several months in a row. A period that overlaps an earlier payment of the same enrollment is not charged again.
* **`TutorFee`:** Generated with each payment: 60% of that payment's amount before tax.

Supporting entities complete the model: `EnrollmentLesson` (one weekly lesson of an enrollment: a weekday, a start time and a length of 60, 90 or 120 minutes), `EnrollmentStatusChange` (the log of manual status changes) `InvoiceExclusion` (a choice of the admin: this enrollment is not invoiced for this month, with the reason; one for each enrollment and month), and `TutorAvailability` (one block of a tutor's weekly schedule: a weekday, a start and an end time, in Winnipeg time, in 30-minute steps; each block is at least 1 hour long and blocks of the same day cannot overlap).

*(Note: Admin is implemented strictly as a role with dedicated Controllers, Services, and Views, rather than a standalone domain entity).*

---

## ▶️ Running the Project

**Requirements:** the .NET 8 SDK and SQL Server (SQL Server Express or LocalDB is fine).

1. Clone the repository.
2. Set the `DefaultConnection` connection string in `LinguaFlow/appsettings.json` (or in user secrets or an environment variable) to point to your SQL Server.
3. Run the web project:

```bash
dotnet run --project LinguaFlow
```

On startup the application applies the EF Core migrations (this creates the database if it does not exist) and adds:

* the three roles (`Admin`, `Tutor`, `Student`),
* the languages (English, Spanish, French, German, Italian) and four sample courses, only if those tables are empty.

### Demo accounts (Development only)

When `ASPNETCORE_ENVIRONMENT` is `Development` (the default with `dotnet run` from Visual Studio or `launchSettings.json`) the app also creates demo accounts and sample tutors (three for each language; the names and bios are invented):

| Role | Email | Password |
|---|---|---|
| Admin | `admin@linguaflow.com` | `AdminPassword123!` |
| Tutor | `tutor@linguaflow.com` | `TutorPassword123!` |
| Student | `student@linguaflow.com` | `StudentPassword123!` |

In any other environment **no account is created from the code**. To create the first admin, set `Seed__AdminEmail` and `Seed__AdminPassword` (environment variables or configuration) before the first start.

New accounts must confirm their email. In Development the email is not sent: open the newest file in `LinguaFlow/App_Data/emails` and click the link inside. The same folder holds the payment and enrollment emails.

### Payment settings

* **Bank details in the payment email** come from the `Payments` section of `appsettings.json`. The values in the repository are **fake demo values** (`payments@linguaflow.example`, account `0000000`); replace them to use real ones.
* **Tax rates** (5% GST and 7% retail sales tax) are the Manitoba rates, set in `PriceBreakdown`. They are demo settings: this project does not decide whether tutoring is taxable.
* **Card payments** stay hidden until the Stripe test keys are set. Set `Stripe:SecretKey` and `Stripe:WebhookSecret` with user secrets or environment variables, never in a committed file. For local testing, forward Stripe's notifications to the app, for example with `stripe listen --forward-to https://localhost:<port>/stripe/webhook`, and pay with one of Stripe's test cards.
* **Receipts for e-transfers:** the student replies to the payment email. The application does not read replies; the admin reads them in the payments mailbox and then records the payment in the Payments page.

---

## 🧪 Tests

```bash
dotnet test
```

The tests run the real repositories, services and the whole web application against an in-memory SQLite database, so unique indexes and foreign keys are enforced. They cover:

* **Enrollment rules:** creating the pending payment and tutor fee, duplicate and unknown course/tutor, enrolling again after cancelling, students cancelling only their own enrollments, valid statuses only.
* **Payments:** the tax breakdown and rounding, marking payments and tutor fees as paid, the admin confirming the enrollment, the dashboard totals, and students being unable to use the admin payment pages.
* **Status overrides:** the reason is required and each change is logged.
* **Billing:** the first class date (the Monday after the enrollment, in Winnipeg time), the first month charged by the hour for months with four or five of a weekday, lessons of different lengths and days added up, a first class in the next month charging that month, rounding to cents, the start date and lessons shown first in the payment and confirmation emails, and the pages that show them.
* **Lessons:** the lengths and start times allowed, lessons that must fit inside the tutor's schedule, times already booked (also by an enrollment still waiting for payment) being refused, a cancelled enrollment freeing its times, every problem reported at once with nothing created, and the lesson page.
* **Weekly schedules:** the rules (30-minute steps, at least 1 hour, no overlaps, touching blocks joined), a wrong block leaving the old schedule untouched, the admin and tutor forms, and the schedule shown on the tutor pages.
* **Emails:** the confirmation email and link, the payment and confirmation emails, and the development file delivery.
* **Card payments:** the Stripe signature check (using signatures built the way Stripe builds them), wrong amount or currency refused, a repeated notification doing nothing. The tests never call Stripe.
* **Tutor accounts:** linking by email, the tutor panel, and a tutor never seeing another tutor's data.
* **Student and tutor services:** unique emails, deleting records that have enrollments, filtering by name and language.
* **Startup data:** roles, catalog and demo accounts in Development, and no accounts from the code in Production.
* **The running application:** registration (role and student profile), login, admin pages closed to students, antiforgery protection on forms, the full enroll → pay → confirm flow, and the admin pages.

---

## 📋 Roadmap / Upcoming Features

- [x] **Tutor accounts:** registration, login and a tutor panel.
- [x] **Payments:** the admin records received payments and paid tutor fees.
- [x] **Email:** account confirmation, payment details and enrollment confirmation (saved as files in development).
- [x] **Card payments:** Stripe Checkout in test mode.
- [ ] **Real email delivery:** a provider behind `IEmailDelivery`, and a mailbox for receipt replies.
- [x] **Monthly invoices:** the admin reviews the list, unticks the students to leave out (with a reason) or sets a longer period for a student paying ahead, and the ticked students are emailed their invoice.
- [x] **Automatic monthly invoices:** a switch and a day on the Payments page; the next month is invoiced and emailed by itself, except the students the admin left out with a reason.
- [x] **UI redesign:** a warm cream, teal and terracotta design system, with the Italy flag fixed. The screenshots below still show the earlier design.

---

## Screenshots

![Application ScreenShot](Screenshots/Home.png)
![Application ScreenShot](Screenshots/chooseCourse.png)
![Application ScreenShot](Screenshots/successfulEnrollment.png)
![Application ScreenShot](Screenshots/myCourses.png)
![Application ScreenShot](Screenshots/ADMIN.png)
![Application ScreenShot](Screenshots/enrollments.png)
![Application ScreenShot](Screenshots/tutorsDashboard.png)
![Application ScreenShot](Screenshots/studentsDashboard.png)
