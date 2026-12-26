using Linguaflow.DAL;
using LinguaFlow.Models;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace LinguaFlow.BLL
{
    public class TutorFeeService
    {
        private readonly TutorFeeRepository _tutorFeeRepository;

        public TutorFeeService(TutorFeeRepository tutorFeeRepository)
        {
            _tutorFeeRepository = tutorFeeRepository;
        }

        public List<TutorFee> GetByTutorId(int tutorId)
        {
            return _tutorFeeRepository.GetByTutorId(tutorId);
        }

        public List<TutorFee> GetAll()
        {
            return _tutorFeeRepository.GetAll();
        }

        /// <summary>The admin records that the tutor's fee was paid out.</summary>
        public MarkPaidOutcome MarkAsPaid(int feeId)
        {
            var fee = _tutorFeeRepository.GetById(feeId);

            if (fee == null)
            {
                return MarkPaidOutcome.NotFound;
            }

            if (fee.Status == PaymentStatus.Paid)
            {
                return MarkPaidOutcome.AlreadyPaid;
            }

            fee.Status = PaymentStatus.Paid;
            fee.PaidAt = DateTime.UtcNow;
            _tutorFeeRepository.Save();

            return MarkPaidOutcome.Updated;
        }

        public decimal GetPendingFeesTotal()
        {
            return _tutorFeeRepository.SumPendingFees();
        }
    }
}