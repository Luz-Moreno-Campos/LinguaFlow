using LinguaFlow.Models;
using Microsoft.EntityFrameworkCore;

namespace Linguaflow.DAL
{
    public class TutorAvailabilityRepository
    {
        private readonly LinguaFlowContext _context;

        public TutorAvailabilityRepository(LinguaFlowContext context)
        {
            _context = context;
        }

        /// <summary>A tutor's blocks, Monday first and earliest first.</summary>
        public List<TutorAvailability> GetByTutor(int tutorId)
        {
            return _context.TutorAvailabilities
                .AsNoTracking()
                .Where(a => a.TutorId == tutorId)
                .ToList()
                .OrderBy(a => WeeklySchedule.DayOrder(a.Day))
                .ThenBy(a => a.StartMinute)
                .ToList();
        }

        /// <summary>Replaces the tutor's whole schedule in one save, so it is never left half changed.</summary>
        public void ReplaceAll(int tutorId, IEnumerable<TutorAvailability> blocks)
        {
            var existing = _context.TutorAvailabilities.Where(a => a.TutorId == tutorId).ToList();
            _context.TutorAvailabilities.RemoveRange(existing);

            foreach (var block in blocks)
            {
                block.TutorId = tutorId;
                _context.TutorAvailabilities.Add(block);
            }

            _context.SaveChanges();
        }
    }
}
