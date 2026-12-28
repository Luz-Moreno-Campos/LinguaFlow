// The weekly schedule form: add and remove rows. The rows are named Blocks[0], Blocks[1]... and are renumbered
// every time, so the server always receives a list without gaps.
(function () {
    var editor = document.getElementById("scheduleEditor");
    if (!editor) { return; }

    var body = document.getElementById("scheduleRows");
    var template = document.getElementById("scheduleRowTemplate");

    function renumber() {
        var rows = body.querySelectorAll("tr");
        rows.forEach(function (row, index) {
            row.querySelectorAll("select").forEach(function (select) {
                select.name = select.name.replace(/Blocks\[[^\]]*\]/, "Blocks[" + index + "]");
            });
        });
    }

    document.getElementById("addBlock").addEventListener("click", function () {
        body.appendChild(template.content.cloneNode(true));
        renumber();
    });

    body.addEventListener("click", function (event) {
        var button = event.target.closest(".js-remove-block");
        if (!button) { return; }
        button.closest("tr").remove();
        renumber();
    });

    editor.closest("form").addEventListener("submit", renumber);
    renumber();
})();
