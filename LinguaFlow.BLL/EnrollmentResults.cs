using LinguaFlow.Models;

namespace LinguaFlow.BLL
{
    public enum EnrollmentError
    {
        None,
        CourseNotFound,
        TutorNotFound,
        AlreadyEnrolled
    }

    public class EnrollResult
    {
        public Enrollment? Enrollment { get; private init; }

        public EnrollmentError Error { get; private init; }

        public bool Succeeded => Error == EnrollmentError.None;

        public static EnrollResult Success(Enrollment enrollment)
        {
            return new EnrollResult { Enrollment = enrollment, Error = EnrollmentError.None };
        }

        public static EnrollResult Failure(EnrollmentError error)
        {
            return new EnrollResult { Error = error };
        }
    }

    public enum RespondOutcome
    {
        Updated,

        /// <summary>The enrollment does not exist or belongs to another student.</summary>
        NotFound,

        /// <summary>The enrollment is no longer waiting for the student's answer.</summary>
        NotPending,

        /// <summary>The student tried to confirm, but the admin has not marked the payment as received yet.</summary>
        PaymentRequired
    }

    public enum MarkPaidOutcome
    {
        Updated,
        NotFound,
        AlreadyPaid,

        /// <summary>The payment method is not one of the allowed ones.</summary>
        InvalidMethod
    }
}
