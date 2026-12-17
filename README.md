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
* **Landing Page & Explore Tutors:** Browse available tutors by language, language courses, and availability schedules.
* **Authentication Prompt:** Viewing tutors and courses is open to all visitors, but enrolling requires logging in or registering.
* **Registration:** Anyone can register with their name, email and password. New accounts get the `Student` role and a student profile (or are linked to the profile an admin already created with the same email).

### 🎓 Student Role
* **Course Enrollment:** Select a desired language, choose a course,  view available tutors along with their profiles and availability, and request enrollment with a single click.
* **Enrollment Workflow:** Upon requesting enrollment, students receive instructions outlining payment details and notification that the tutor will reach out via email to schedule an introductory meeting. Following the meeting, the student completes payment and confirms the enrollment within their panel to begin classes.
* **Student Panel (`My Courses`):** Monitor course statuses and manage enrollment actions (Confirm or Cancel pending enrollments).
* **Profile Management (`My Profile`):** Update personal details and manage account credentials / password changes.

### 🛡️ Admin Role
* **Dashboard & Metrics:** Key performance indicators including total students, total tutors, total enrollments, pending fees, and pending payments. *(Note: Payment received tracking is currently scheduled for upcoming release).*
* **Tutor Management:** Full CRUD functionality, detailed profile views, and filtering options by name and language.
* **Student Management:** Full CRUD functionality, filtering options  and detailed views for registered students.
* **Enrollment Oversight:** Comprehensive listing of all system enrollments with multi-criteria filtering (by Student, Tutor, Course, and Status).

---

## 🛠️ Tech Stack & Dependencies

* **Framework:** .NET 8
* **Architecture:** N-Tier (DAL, BLL, Models, MVC)
* **Database & ORM:** SQL Server, Entity Framework Core 8 (Code-First using Fluent API)
* **Identity & Security:** ASP.NET Core Identity (Role-based Authorization: `Admin`, `Tutor`, `Student`)
* **Frontend & UI:** Razor Views, HTML5, CSS3, Bootstrap 5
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

* **`Student` & `Tutor`:** Profiles linked to Identity security principals. Tutors teach a specific `Language` and provide 1-on-1 instruction. *(Note: Full Identity account features for Tutors are scheduled for a future release).*
* **`Language`:** Defines the language taught by a tutor.
* **`Course`:** Catalog of specialized study programs (e.g., Business, Academic, Travel, Specific Purposes). Courses are taught 1-on-1; students can take multiple courses with the same or different tutors, but cannot have two active enrollments with the same course-tutor combination. A cancelled enrollment is kept as history and the student can enroll again.
* **`Enrollment`:** Central join entity connecting `Student`, `Tutor`, and `Course`. Tracks registration state (`PendingConfirmation`, `Confirmed`, `Cancelled`).
* **`Payment`:** Auto-generated upon enrollment to manage student transaction details and payment statuses.
* **`TutorFee`:** Auto-generated upon enrollment to track compensation records for tutors.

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

When `ASPNETCORE_ENVIRONMENT` is `Development` (the default with `dotnet run` from Visual Studio or `launchSettings.json`) the app also creates demo accounts and two sample French tutors:

| Role | Email | Password |
|---|---|---|
| Admin | `admin@linguaflow.com` | `AdminPassword123!` |
| Tutor | `tutor@linguaflow.com` | `TutorPassword123!` |
| Student | `student@linguaflow.com` | `StudentPassword123!` |

In any other environment **no account is created from the code**. To create the first admin, set `Seed__AdminEmail` and `Seed__AdminPassword` (environment variables or configuration) before the first start.

*(New accounts must confirm their email. There is no email sender yet, so in Development the confirmation link is shown on the page after registering. Email delivery is on the roadmap.)*

---

## 🧪 Tests

```bash
dotnet test
```

The tests run the real repositories, services and the whole web application against an in-memory SQLite database, so unique indexes and foreign keys are enforced. They cover:

* **Enrollment rules:** creating the pending payment and tutor fee, duplicate and unknown course/tutor, enrolling again after cancelling, students answering only their own enrollments, valid statuses only.
* **Student and tutor services:** unique emails, deleting records that have enrollments, filtering by name and language.
* **Startup data:** roles, catalog and demo accounts in Development, and no accounts from the code in Production.
* **The running application:** registration (role and student profile), login, admin pages closed to students, antiforgery protection on forms, the full enroll → confirm flow, and the admin pages.

---

## 📋 Roadmap / Upcoming Features

- [ ] **Tutor Identity Integration:** Full user account registration, login, and dashboard access for Tutors.  
- [ ] **Payment  Integration:** Complete processing, and record-keeping for received payments in the Admin Panel.  
- [ ] **Email Notifications:** Automated email delivery for payment details and meeting scheduling upon course enrollment.  
 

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
