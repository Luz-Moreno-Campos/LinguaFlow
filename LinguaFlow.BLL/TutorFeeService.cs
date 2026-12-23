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

        public decimal GetPendingFeesTotal()
        {
            return _tutorFeeRepository.SumPendingFees();
        }
    }
}