// Header-edge drag for the Skills, Tracks, Results, and Team Analysis tables.
// Blazor owns the saved widths and writes them back onto <col> after each render.
// This file only measures, tracks the pointer, and reports the result.

(function () {
    var storageKey = "umaparser-column-widths";
    var minWidth = 36;
    var hosts = new Map();
    var drag = null;

    function widthsOf(table) {
        var row = table && table.tHead && table.tHead.rows[0];
        if (!row) {
            return [];
        }

        var widths = [];
        for (var i = 0; i < row.cells.length; i++) {
            widths.push(Math.ceil(row.cells[i].getBoundingClientRect().width));
        }

        return widths;
    }

    function apply(table, widths) {
        var group = table.querySelector("colgroup");
        if (!group) {
            return widths;
        }

        var sum = 0;
        for (var i = 0; i < widths.length && i < group.children.length; i++) {
            var width = Math.max(minWidth, Math.round(widths[i]));
            widths[i] = width;
            group.children[i].style.width = width + "px";
            sum += width;
        }

        table.classList.add("sized");
        table.style.tableLayout = "fixed";
        table.style.width = sum + "px";
        return widths;
    }

    function idsOf(table) {
        var row = table.tHead.rows[0];
        var ids = [];
        for (var i = 0; i < row.cells.length; i++) {
            ids.push(row.cells[i].getAttribute("data-col") || "");
        }

        return ids;
    }

    function finishDrag(event) {
        if (!drag || event.pointerId !== drag.pointerId) {
            return;
        }

        var state = drag;
        drag = null;
        document.documentElement.classList.remove("is-col-resize");
        if (!state.started) {
            return;
        }

        var host = hosts.get(state.table.getAttribute("data-grid") || "");
        if (!host) {
            return;
        }

        host.invokeMethodAsync("CommitWidths", state.colId, idsOf(state.table), state.widths).catch(function () { });
    }

    window.umaColumns = {
        load: function () {
            try {
                return localStorage.getItem(storageKey) || "";
            } catch (e) {
                return "";
            }
        },
        save: function (json) {
            try {
                localStorage.setItem(storageKey, json);
            } catch (e) { }
        },
        register: function (grid, dotNet) {
            hosts.set(grid, dotNet);
        },
        unregister: function (grid) {
            hosts.delete(grid);
        },
        measure: function (table) {
            return widthsOf(table);
        }
    };

    function resetColumn(table, colId) {
        var host = hosts.get(table.getAttribute("data-grid") || "");
        if (!host) {
            return;
        }

        host.invokeMethodAsync("ResetWidth", colId).catch(function () { });
    }

    document.addEventListener("pointerdown", function (event) {
        var handle = event.target.closest && event.target.closest(".col-resize");
        if (!handle || event.button !== 0) {
            return;
        }

        var th = handle.closest("th");
        var table = handle.closest("table");
        if (!th || !table || !table.tHead || !table.tHead.rows[0]) {
            return;
        }

        event.preventDefault();
        event.stopPropagation();
        var colId = th.getAttribute("data-col") || "";
        if (event.detail > 1) {
            drag = null;
            document.documentElement.classList.remove("is-col-resize");
            resetColumn(table, colId);
            return;
        }

        var cells = table.tHead.rows[0].cells;
        var index = -1;
        for (var i = 0; i < cells.length; i++) {
            if (cells[i] === th) {
                index = i;
                break;
            }
        }

        if (index < 0) {
            return;
        }

        drag = {
            pointerId: event.pointerId,
            index: index,
            startX: event.clientX,
            startWidth: 0,
            widths: null,
            table: table,
            started: false,
            colId: colId
        };
        try {
            handle.setPointerCapture(event.pointerId);
        } catch (e) { }
    }, true);

    document.addEventListener("pointermove", function (event) {
        if (!drag || event.pointerId !== drag.pointerId) {
            return;
        }

        var dx = event.clientX - drag.startX;
        if (!drag.started) {
            if (Math.abs(dx) <= 2) {
                return;
            }

            var widths = widthsOf(drag.table);
            if (drag.index >= widths.length) {
                return;
            }

            drag.started = true;
            drag.widths = widths;
            drag.startWidth = widths[drag.index];
            drag.before = drag.table.classList.contains("sized") ? widths.slice() : null;
            apply(drag.table, widths);
            document.documentElement.classList.add("is-col-resize");
        }

        drag.widths[drag.index] = Math.max(minWidth, drag.startWidth + dx);
        apply(drag.table, drag.widths);
    }, true);

    document.addEventListener("pointerup", finishDrag, true);
    document.addEventListener("pointercancel", finishDrag, true);

    // detail on pointerdown is not set by every input path. dblclick covers a
    // double-click on the grip, including when the first press never became a drag.
    document.addEventListener("dblclick", function (event) {
        var handle = event.target.closest && event.target.closest(".col-resize");
        if (!handle) {
            return;
        }

        var th = handle.closest("th");
        var table = handle.closest("table");
        if (!th || !table) {
            return;
        }

        event.preventDefault();
        event.stopPropagation();
        drag = null;
        document.documentElement.classList.remove("is-col-resize");
        resetColumn(table, th.getAttribute("data-col") || "");
    }, true);
})();
