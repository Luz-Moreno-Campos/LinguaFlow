using LinguaFlow.Models;
using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Linguaflow.DAL
{
    public class PaymentRepository
    {
        private readonly LinguaFlowContext _context;

        public PaymentRepository(LinguaFlowContext context)
        {
            _context = context;
        }

        public List<Payment> GetAll()
        {
            return _context.Payments
                .Include(p => p.Enrollment).ThenInclude(e => e.Student)
                .Include(p => p.Enrollment).ThenInclude(e => e.Course)
                .OrderBy(p => p.Status == "Pending" ? 0 : 1)
                .ThenByDescending(p => p.CreatedAt)
                .ToList();
        }

        public Payment? GetById(int id)
        {
            return _context.Payments
                .Include(p => p.Enrollment)
                .FirstOrDefault(p => p.Id == id);
        }

        /// <summary>Saves new payments (each with its tutor fee) together: all of them or none.</summary>
        public void AddRange(IEnumerable<Payment> payments)
        {
            _context.Payments.AddRange(payments);
            _context.SaveChanges();
        }

        public void Save()
        {
            _context.SaveChanges();
        }

        public decimal SumPaidPayments()
        {
            return _context.Payments
                .Where(p => p.Status == "Paid")
                .Sum(p => p.Amount);
        }

        public decimal SumPendingPayments()
        {
            return _context.Payments
                .Where(p => p.Status == "Pending")
                .Sum(p => p.Amount);
        }
    }
}
