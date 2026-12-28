using LinguaFlow.BLL;
using LinguaFlow.Models;
using LinguaFlow.Models.ViewModels;
using LinguaFlowUI.Schedules;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace LinguaFlowUI.Controllers
{
    public class TutorController : Controller
    {
        private readonly TutorService _tutorService;
        private readonly LanguageService _languageService;
        private readonly CourseService _courseService;
        private readonly TutorScheduleService _scheduleService;

        public TutorController(
            TutorService tutorService,
            LanguageService languageService,
            CourseService courseService,
            TutorScheduleService scheduleService)
        {
            _tutorService = tutorService;
            _languageService = languageService;
            _courseService = courseService;
            _scheduleService = scheduleService;
        }

        [Authorize(Roles = "Admin")]
        [HttpGet]
        public IActionResult Index(string searchName, int? searchLanguageId)
        {
            var tutors = _tutorService.GetTutors(searchName, searchLanguageId);

            var vm = new TutorIndexViewModel
            {
                SearchName = searchName,
                SearchLanguageId = searchLanguageId,
                Languages = _languageService.GetAll(),
                Tutors = tutors.Select(t => new TutorListViewModel
                {
                    Id = t.Id,
                    FirstName = t.FirstName,
                    LastName = t.LastName,
                    LanguageName = t.Language?.Name,
                    Schedule = t.AvailabilitySlots.ToList()
                }).ToList()
            };

            return View(vm);
        }

        [Authorize(Roles = "Admin")]
        [HttpGet]
        public IActionResult Details(int id)
        {
            var tutor = _tutorService.GetById(id);

            if (tutor == null)
                return NotFound();

            return View(BuildDetailViewModel(tutor));
        }

        [AllowAnonymous]
        [HttpGet]
        public IActionResult ByLanguage(int id)
        {
            var language = _languageService.GetById(id);

            if (language == null)
                return NotFound();

            var courses = _courseService.GetAll();
            var tutors = _tutorService.GetTutorsByLanguage(id);

            var vm = new ExploreTutorsViewModel
            {
                Language = language,
                Courses = courses,
                Tutors = tutors
            };

            return View("ExploreByLanguage", vm);
        }

        [Authorize(Roles = "Admin")]
        [HttpGet]
        public IActionResult Create()
        {
            var vm = new TutorCreateViewModel
            {
                Languages = _languageService.GetAll()
            };

            return View(vm);
        }

        [Authorize(Roles = "Admin")]
        [HttpPost]
        public IActionResult Create(TutorCreateViewModel vm)
        {
            var schedule = ScheduleForm.Validate(_scheduleService, vm.Blocks, ModelState);

            if (!ModelState.IsValid)
            {
                vm.Languages = _languageService.GetAll();
                return View(vm);
            }

            var tutor = new Tutor
            {
                FirstName = vm.FirstName,
                LastName = vm.LastName,
                Email = vm.Email.Trim(),
                Bio = vm.Bio,
                LanguageId = vm.LanguageId,
                AvailabilitySlots = schedule.Blocks
            };

            try
            {
                _tutorService.CreateTutor(tutor);
            }
            catch (InvalidOperationException ex)
            {
                ModelState.AddModelError(nameof(vm.Email), ex.Message);
                vm.Languages = _languageService.GetAll();
                return View(vm);
            }

            TempData["SuccessMessage"] = "Tutor created successfully.";

            return RedirectToAction("Index");
        }

        [Authorize(Roles = "Admin")]
        [HttpGet]
        public IActionResult Edit(int id)
        {
            var tutor = _tutorService.GetById(id);

            if (tutor == null)
                return NotFound();

            var vm = new TutorEditViewModel
            {
                Id = tutor.Id,
                FirstName = tutor.FirstName,
                LastName = tutor.LastName,
                Email = tutor.Email,
                EmailIsLocked = !string.IsNullOrEmpty(tutor.Email),
                Bio = tutor.Bio,
                LanguageId = tutor.LanguageId,
                Blocks = ScheduleForm.ToRows(tutor.AvailabilitySlots),
                Languages = _languageService.GetAll()
            };

            return View(vm);
        }

        [Authorize(Roles = "Admin")]
        [HttpPost]
        public IActionResult Edit(TutorEditViewModel vm)
        {
            var existing = _tutorService.GetById(vm.Id);

            if (existing == null)
                return NotFound();

            // The email links the tutor to a login, so once it is set it cannot be changed from the form.
            var emailIsLocked = !string.IsNullOrEmpty(existing.Email);
            var email = emailIsLocked ? existing.Email : vm.Email?.Trim();

            var schedule = ScheduleForm.Validate(_scheduleService, vm.Blocks, ModelState);

            if (!ModelState.IsValid)
            {
                vm.Email = email;
                vm.EmailIsLocked = emailIsLocked;
                vm.Languages = _languageService.GetAll();
                return View(vm);
            }

            // Change the tutor that was just loaded (it is already tracked by the database context).
            existing.FirstName = vm.FirstName;
            existing.LastName = vm.LastName;
            existing.Email = string.IsNullOrWhiteSpace(email) ? null : email;
            existing.Bio = vm.Bio;
            existing.LanguageId = vm.LanguageId;

            try
            {
                _tutorService.UpdateTutor(existing);
                _scheduleService.Replace(existing.Id, schedule.Blocks.Select(b => new BlockInput(b.Day, b.StartMinute, b.EndMinute)));
            }
            catch (InvalidOperationException ex)
            {
                ModelState.AddModelError(nameof(vm.Email), ex.Message);
                vm.EmailIsLocked = emailIsLocked;
                vm.Languages = _languageService.GetAll();
                return View(vm);
            }

            TempData["SuccessMessage"] = "Tutor updated successfully.";

            return RedirectToAction("Index");
        }

        [Authorize(Roles = "Admin")]
        [HttpGet]
        public IActionResult Delete(int id)
        {
            var tutor = _tutorService.GetById(id);

            if (tutor == null)
                return NotFound();

            return View(BuildDetailViewModel(tutor));
        }

        [Authorize(Roles = "Admin")]
        [HttpPost]
        public IActionResult DeleteConfirmed(int id)
        {
            try
            {
                _tutorService.DeleteTutor(id);
                TempData["SuccessMessage"] = "Tutor deleted successfully.";
            }
            catch (InvalidOperationException ex)
            {
                TempData["ErrorMessage"] = ex.Message;
            }

            return RedirectToAction("Index");
        }

        private static TutorDetailViewModel BuildDetailViewModel(Tutor tutor)
        {
            return new TutorDetailViewModel
            {
                Id = tutor.Id,
                FirstName = tutor.FirstName,
                LastName = tutor.LastName,
                Email = tutor.Email,
                Bio = tutor.Bio,
                LanguageName = tutor.Language?.Name,
                Schedule = tutor.AvailabilitySlots.ToList()
            };
        }
    }
}
