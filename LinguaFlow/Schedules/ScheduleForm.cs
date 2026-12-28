using LinguaFlow.BLL;
using LinguaFlow.Models;
using LinguaFlow.Models.ViewModels;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace LinguaFlowUI.Schedules
{
    /// <summary>Turns the rows of the schedule form into checked blocks, and the saved blocks back into form rows.</summary>
    public static class ScheduleForm
    {
        /// <summary>The key the schedule errors are stored under in ModelState (the schedule editor shows them).</summary>
        public const string ErrorKey = "Blocks";

        /// <summary>
        /// Reads the form rows (rows with nothing filled in are ignored) and checks them. Every problem is added to
        /// the ModelState, so the caller only has to look at ModelState.IsValid.
        /// </summary>
        public static PreparedSchedule Validate(
            TutorScheduleService service, IEnumerable<ScheduleBlockInput>? rows, ModelStateDictionary modelState)
        {
            var inputs = new List<BlockInput>();
            var incomplete = false;

            foreach (var row in rows ?? Enumerable.Empty<ScheduleBlockInput>())
            {
                if (row.Day == null && row.StartMinute == null && row.EndMinute == null)
                {
                    continue;
                }

                if (row.Day == null || row.StartMinute == null || row.EndMinute == null)
                {
                    incomplete = true;
                    continue;
                }

                inputs.Add(new BlockInput(row.Day.Value, row.StartMinute.Value, row.EndMinute.Value));
            }

            if (incomplete)
            {
                modelState.AddModelError(ErrorKey, "Fill in the day, the start and the end of every block, or clear the row.");
            }

            var prepared = service.Prepare(inputs);

            foreach (var error in prepared.Errors)
            {
                modelState.AddModelError(ErrorKey, error);
            }

            return prepared;
        }

        public static List<ScheduleBlockInput> ToRows(IEnumerable<TutorAvailability> blocks)
        {
            return blocks
                .OrderBy(b => WeeklySchedule.DayOrder(b.Day))
                .ThenBy(b => b.StartMinute)
                .Select(b => new ScheduleBlockInput { Day = b.Day, StartMinute = b.StartMinute, EndMinute = b.EndMinute })
                .ToList();
        }
    }
}
