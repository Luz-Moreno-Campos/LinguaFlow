// The lesson form: the start times offered depend on the day and the length, so a student can only pick a time
// that fits in the tutor's free times. The server checks everything again when the form is sent.
(function () {
    var picker = document.getElementById("lessonPicker");
    if (!picker) { return; }

    var free = JSON.parse(document.getElementById("freeTimes").textContent);
    var body = document.getElementById("lessonRows");
    var template = document.getElementById("lessonRowTemplate");
    var summary = document.getElementById("lessonSummary");

    function allowedStarts(day, length) {
        var allowed = {};
        (free[day] || []).forEach(function (interval) {
            for (var start = interval[0]; start + length <= interval[1]; start += 30) {
                allowed[start] = true;
            }
        });
        return allowed;
    }

    function refreshRow(row) {
        var day = row.querySelector(".js-lesson-day").value;
        var length = parseInt(row.querySelector(".js-lesson-length").value, 10);
        var start = row.querySelector(".js-lesson-start");
        var allowed = day && length ? allowedStarts(day, length) : null;

        Array.prototype.forEach.call(start.options, function (option) {
            if (option.value === "") { return; }
            var ok = allowed === null ? false : allowed[option.value] === true;
            option.hidden = !ok;
            option.disabled = !ok;
        });

        if (start.value !== "" && start.selectedOptions[0].disabled) {
            start.value = "";
        }
    }

    function renumber() {
        var rows = body.querySelectorAll("tr");
        var minutes = 0;

        rows.forEach(function (row, index) {
            row.querySelectorAll("select").forEach(function (select) {
                select.name = select.name.replace(/lessons\[[^\]]*\]/, "lessons[" + index + "]");
            });
            var length = parseInt(row.querySelector(".js-lesson-length").value, 10);
            if (row.querySelector(".js-lesson-day").value && row.querySelector(".js-lesson-start").value && length) {
                minutes += length;
            }
        });

        summary.textContent = minutes > 0 ? "Hours a week: " + (minutes / 60) : "";
    }

    function refreshAll() {
        body.querySelectorAll("tr").forEach(refreshRow);
        renumber();
    }

    document.getElementById("addLesson").addEventListener("click", function () {
        body.appendChild(template.content.cloneNode(true));
        refreshAll();
    });

    body.addEventListener("click", function (event) {
        var button = event.target.closest(".js-remove-lesson");
        if (!button) { return; }
        button.closest("tr").remove();
        refreshAll();
    });

    body.addEventListener("change", function (event) {
        var row = event.target.closest("tr");
        if (row) { refreshRow(row); }
        renumber();
    });

    document.getElementById("lessonForm").addEventListener("submit", renumber);
    refreshAll();
})();
