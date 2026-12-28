using Linguaflow.DAL;
using LinguaFlow.Models;

namespace LinguaFlow.BLL
{
    /// <summary>A block of time as typed in a form, before it is checked.</summary>
    public record BlockInput(DayOfWeek Day, int StartMinute, int EndMinute);

    public enum ScheduleOutcome
    {
        Saved,
        TutorNotFound,
        Invalid
    }

    public record ScheduleResult(ScheduleOutcome Outcome, IReadOnlyList<string> Errors);

    public record PreparedSchedule(List<TutorAvailability> Blocks, IReadOnlyList<string> Errors);

    /// <summary>The weekly schedule of each tutor: the blocks of time students pick lessons from.</summary>
    public class TutorScheduleService
    {
        private readonly TutorAvailabilityRepository _repository;
        private readonly TutorRepository _tutorRepository;

        public TutorScheduleService(TutorAvailabilityRepository repository, TutorRepository tutorRepository)
        {
            _repository = repository;
            _tutorRepository = tutorRepository;
        }

        public List<TutorAvailability> GetBlocks(int tutorId) => _repository.GetByTutor(tutorId);

        /// <summary>
        /// Checks the blocks without saving anything. Returns the blocks ready to save (touching blocks joined into one,
        /// so a 1.5 hour lesson can cross the join) and every problem found.
        /// </summary>
        public PreparedSchedule Prepare(IEnumerable<BlockInput> blocks)
        {
            var errors = new List<string>();
            var valid = new List<BlockInput>();

            foreach (var block in blocks)
            {
                var error = Check(block);
                if (error == null)
                {
                    valid.Add(block);
                }
                else
                {
                    errors.Add(error);
                }
            }

            var joined = new List<TutorAvailability>();

            foreach (var day in valid.GroupBy(b => b.Day).OrderBy(g => WeeklySchedule.DayOrder(g.Key)))
            {
                TutorAvailability? current = null;

                foreach (var block in day.OrderBy(b => b.StartMinute))
                {
                    if (current != null && block.StartMinute < current.EndMinute)
                    {
                        errors.Add($"{day.Key}: {WeeklySchedule.FormatTime(block.StartMinute)} to {WeeklySchedule.FormatTime(block.EndMinute)} overlaps {WeeklySchedule.FormatTime(current.StartMinute)} to {WeeklySchedule.FormatTime(current.EndMinute)}.");
                    }
                    else if (current != null && block.StartMinute == current.EndMinute)
                    {
                        current.EndMinute = block.EndMinute;
                    }
                    else
                    {
                        current = new TutorAvailability { Day = day.Key, StartMinute = block.StartMinute, EndMinute = block.EndMinute };
                        joined.Add(current);
                    }
                }
            }

            return new PreparedSchedule(joined, errors);
        }

        /// <summary>Checks the blocks and, if all are fine, replaces the tutor's schedule. Nothing is saved when any block is wrong.</summary>
        public ScheduleResult Replace(int tutorId, IEnumerable<BlockInput> blocks)
        {
            if (_tutorRepository.GetById(tutorId) == null)
            {
                return new ScheduleResult(ScheduleOutcome.TutorNotFound, Array.Empty<string>());
            }

            var prepared = Prepare(blocks);

            if (prepared.Errors.Count > 0)
            {
                return new ScheduleResult(ScheduleOutcome.Invalid, prepared.Errors);
            }

            _repository.ReplaceAll(tutorId, prepared.Blocks);
            return new ScheduleResult(ScheduleOutcome.Saved, Array.Empty<string>());
        }

        private static string? Check(BlockInput block)
        {
            if (!Enum.IsDefined(typeof(DayOfWeek), block.Day))
            {
                return "Choose a day of the week.";
            }

            var text = $"{block.Day} {WeeklySchedule.FormatTime(block.StartMinute)} to {WeeklySchedule.FormatTime(block.EndMinute)}";

            if (block.StartMinute < 0 || block.EndMinute > WeeklySchedule.MinutesPerDay)
            {
                return $"{text}: times must be within one day.";
            }

            if (block.StartMinute % WeeklySchedule.StepMinutes != 0 || block.EndMinute % WeeklySchedule.StepMinutes != 0)
            {
                return $"{text}: times must be on the hour or the half hour.";
            }

            if (block.EndMinute <= block.StartMinute)
            {
                return $"{text}: the end must be after the start.";
            }

            if (block.EndMinute - block.StartMinute < WeeklySchedule.MinimumBlockMinutes)
            {
                return $"{text}: a block must be at least 1 hour long, the shortest lesson.";
            }

            return null;
        }
    }
}
