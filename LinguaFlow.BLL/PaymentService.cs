using Linguaflow.DAL;
using LinguaFlow.Models;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace LinguaFlow.BLL
{
    public class PaymentService
    {
        private readonly PaymentRepository _paymentRepository;

        public PaymentService(PaymentRepository paymentRepository)
        {
            _paymentRepository = paymentRepository;
        }

        public List<Payment> GetAll()
        {
            return _paymentRepository.GetAll();
        }

        /// <summary>
        /// The admin records that the student's payment was received. This also confirms the enrollment
        /// when it was waiting for payment (a cancelled enrollment stays cancelled).
        /// </summary>
        public MarkPaidOutcome MarkAsPaid(int paymentId, string method)
        {
            var payment = _paymentRepository.GetById(paymentId);

            if (payment == null)
            {
                return MarkPaidOutcome.NotFound;
            }

            if (payment.Status == PaymentStatus.Paid)
            {
                return MarkPaidOutcome.AlreadyPaid;
            }

            if (!PaymentMethods.IsValid(method))
            {
                return MarkPaidOutcome.InvalidMethod;
            }

            payment.Status = PaymentStatus.Paid;
            payment.Method = method;
            payment.PaidAt = DateTime.UtcNow;

            if (payment.Enrollment.Status == EnrollmentStatus.PendingConfirmation
                || payment.Enrollment.Status == "Pending Confirmation")
            {
                payment.Enrollment.Status = EnrollmentStatus.Confirmed;
            }

            _paymentRepository.Save();

            return MarkPaidOutcome.Updated;
        }

        public int GetEnrollmentId(int paymentId)
        {
            return _paymentRepository.GetById(paymentId)!.EnrollmentId;
        }

        public decimal GetPaidPaymentsTotal()
        {
            return _paymentRepository.SumPaidPayments();
        }

        public decimal GetPendingPaymentsTotal()
        {
            return _paymentRepository.SumPendingPayments();
        }
    }
}
