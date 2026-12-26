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

        /// <summary>The admin records that the student's payment was received.</summary>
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
            _paymentRepository.Save();

            return MarkPaidOutcome.Updated;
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
