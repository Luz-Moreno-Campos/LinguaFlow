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

    public enum CancelOutcome
    {
        Updated,

        /// <summary>The enrollment does not exist or belongs to another student.</summary>
        NotFound,

        /// <summary>The enrollment is no longer waiting for the student's answer.</summary>
        NotPending
    }

    public enum StatusChangeOutcome
    {
        Updated,
        NotFound,
        InvalidStatus,

        /// <summary>The reason is empty or longer than the allowed length.</summary>
        ReasonRequired,

        /// <summary>The enrollment already has that status.</summary>
        Unchanged
    }

    public enum MarkPaidOutcome
    {
        Updated,
        NotFound,
        AlreadyPaid,

        /// <summary>The payment method is not one of the allowed ones.</summary>
        InvalidMethod,

        /// <summary>The card provider reported a different amount or currency than the payment.</summary>
        AmountMismatch
    }
}
