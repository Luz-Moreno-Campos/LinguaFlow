using LinguaFlow.Models;

namespace LinguaFlow.Tests
{
    public class StudentServiceTests
    {
        [Fact]
        public void Create_DuplicateEmail_Throws()
        {
            using var db = new TestDatabase();

            Assert.Throws<InvalidOperationException>(() => db.Students.CreateStudent(
                new Student { FirstName = "Other", LastName = "Person", Email = "ana@email.com" }));
        }

        [Fact]
        public void Create_NewStudent_IsSavedAndFoundByEmail()
        {
            using var db = new TestDatabase();

            db.Students.CreateStudent(new Student { FirstName = "Eva", LastName = "Ruiz", Email = "eva@email.com" });

            Assert.Equal("Eva", db.Students.GetByEmail("eva@email.com").FirstName);
        }

        [Fact]
        public void Update_EmailOfAnotherStudent_Throws()
        {
            using var db = new TestDatabase();
            var ben = db.Students.GetStudentById(db.Ben.Id);
            ben.Email = "ana@email.com";

            Assert.Throws<InvalidOperationException>(() => db.Students.UpdateStudent(ben));
        }

        [Fact]
        public void Update_KeepingTheSameEmail_IsAllowed()
        {
            using var db = new TestDatabase();
            var ben = db.Students.GetStudentById(db.Ben.Id);
            ben.FirstName = "Benjamin";

            db.Students.UpdateStudent(ben);

            Assert.Equal("Benjamin", db.Students.GetStudentById(db.Ben.Id).FirstName);
        }

        [Fact]
        public void Delete_StudentWithEnrollments_ThrowsAndKeepsTheStudent()
        {
            using var db = new TestDatabase();
            db.Enrollments.Enroll(db.Ana.Id, db.Business.Id, db.Claire.Id, db.Lessons(db.Claire.Id));

            Assert.Throws<InvalidOperationException>(() => db.Students.DeleteStudent(db.Ana.Id));
            Assert.NotNull(db.Students.GetStudentById(db.Ana.Id));
        }

        [Fact]
        public void Delete_StudentWithoutEnrollments_IsRemoved()
        {
            using var db = new TestDatabase();

            db.Students.DeleteStudent(db.Ben.Id);

            Assert.Null(db.Students.GetStudentById(db.Ben.Id));
        }

        [Fact]
        public void GetStudents_FiltersByNameAndByLanguageOfTheirTutors()
        {
            using var db = new TestDatabase();
            db.Enrollments.Enroll(db.Ana.Id, db.Business.Id, db.Claire.Id, db.Lessons(db.Claire.Id));
            db.Context.ChangeTracker.Clear();

            Assert.Single(db.Students.GetStudents("Ana", null));
            Assert.Empty(db.Students.GetStudents("Nobody", null));
            Assert.Single(db.Students.GetStudents(null, db.French.Id));
            Assert.Empty(db.Students.GetStudents(null, db.Spanish.Id));
        }

        [Fact]
        public void GetStudentWithDetails_IncludesCourseTutorAndLanguage()
        {
            using var db = new TestDatabase();
            db.Enrollments.Enroll(db.Ana.Id, db.Business.Id, db.Claire.Id, db.Lessons(db.Claire.Id));
            db.Context.ChangeTracker.Clear();

            var student = db.Students.GetStudentWithDetails(db.Ana.Id)!;

            var enrollment = Assert.Single(student.Enrollments);
            Assert.Equal("Business", enrollment.Course.Title);
            Assert.Equal("French", enrollment.Tutor.Language.Name);
        }
    }

    public class TutorServiceTests
    {
        [Fact]
        public void GetById_IncludesTheLanguage()
        {
            using var db = new TestDatabase();

            Assert.Equal("French", db.Tutors.GetById(db.Claire.Id).Language.Name);
        }

        [Fact]
        public void GetTutors_FiltersByNameAndLanguage()
        {
            using var db = new TestDatabase();

            Assert.Equal(2, db.Tutors.GetTutors(null, db.French.Id).Count);
            Assert.Empty(db.Tutors.GetTutors(null, db.Spanish.Id));
            Assert.Equal("Claire", Assert.Single(db.Tutors.GetTutors("Dub", null)).FirstName);
        }

        [Fact]
        public void GetTutorsByLanguage_ReturnsOnlyThatLanguage()
        {
            using var db = new TestDatabase();

            Assert.Equal(2, db.Tutors.GetTutorsByLanguage(db.French.Id).Count);
            Assert.Empty(db.Tutors.GetTutorsByLanguage(db.Spanish.Id));
        }

        [Fact]
        public void Delete_TutorWithEnrollments_ThrowsAndKeepsTheTutor()
        {
            using var db = new TestDatabase();
            db.Enrollments.Enroll(db.Ana.Id, db.Business.Id, db.Claire.Id, db.Lessons(db.Claire.Id));

            Assert.Throws<InvalidOperationException>(() => db.Tutors.DeleteTutor(db.Claire.Id));
            Assert.NotNull(db.Tutors.GetById(db.Claire.Id));
        }

        [Fact]
        public void Delete_TutorWithoutEnrollments_IsRemoved()
        {
            using var db = new TestDatabase();

            db.Tutors.DeleteTutor(db.Julien.Id);

            Assert.Null(db.Tutors.GetById(db.Julien.Id));
        }
    }
}
