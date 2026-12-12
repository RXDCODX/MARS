(() => {
    "use strict";

    const columnWidthsKey = "mars-media-storage-column-widths-v4";
    const previewKey = "mars-media-storage-preview";
    const minColumnWidth = 64;
    const maxColumnWidth = 1000;

    const query = selector => document.querySelector(selector);
    const queryAll = selector => Array.from(document.querySelectorAll(selector));

    /* ------------------------------------------------------ колонки ---- */

    function readSavedWidths() {
        try {
            const value = JSON.parse(localStorage.getItem(columnWidthsKey) || "{}");
            return value && typeof value === "object" ? value : {};
        } catch {
            return {};
        }
    }

    function saveColumnWidth(name, width) {
        try {
            localStorage.setItem(
                columnWidthsKey,
                JSON.stringify({ ...readSavedWidths(), [name]: width })
            );
        } catch {
            // Хранилище может быть недоступно: изменение ширины работает до перезагрузки.
        }
    }

    function initResizableTable(table) {
        const columns = new Map(
            Array.from(table.querySelectorAll("col[data-column]")).map(column => [
                column.dataset.column,
                column,
            ])
        );
        const savedWidths = readSavedWidths();

        for (const [name, column] of columns) {
            const saved = Number(savedWidths[name]);
            if (Number.isFinite(saved) && saved >= minColumnWidth && saved <= maxColumnWidth) {
                column.style.width = `${saved}px`;
            }
        }

        for (const header of table.querySelectorAll("th[data-resize-column]")) {
            const name = header.dataset.resizeColumn;
            const column = columns.get(name);
            if (!column) continue;

            const handle = document.createElement("span");
            handle.className = "column-resizer";
            handle.setAttribute("role", "separator");
            handle.setAttribute("aria-orientation", "vertical");
            handle.setAttribute("aria-label", `Изменить ширину столбца «${header.textContent.trim()}»`);
            handle.tabIndex = 0;
            header.append(handle);

            handle.addEventListener("pointerdown", event => {
                if (event.button !== 0) return;
                event.preventDefault();

                const startX = event.clientX;
                const startWidth = column.getBoundingClientRect().width;
                handle.setPointerCapture(event.pointerId);

                const move = moveEvent => {
                    const width = Math.min(
                        maxColumnWidth,
                        Math.max(minColumnWidth, startWidth + moveEvent.clientX - startX)
                    );
                    column.style.width = `${Math.round(width)}px`;
                };

                const finish = finishEvent => {
                    if (finishEvent.pointerId !== event.pointerId) return;
                    handle.removeEventListener("pointermove", move);
                    handle.removeEventListener("pointerup", finish);
                    handle.removeEventListener("pointercancel", finish);
                    saveColumnWidth(name, Math.round(column.getBoundingClientRect().width));
                };

                handle.addEventListener("pointermove", move);
                handle.addEventListener("pointerup", finish);
                handle.addEventListener("pointercancel", finish);
            });

            handle.addEventListener("keydown", event => {
                if (event.key !== "ArrowLeft" && event.key !== "ArrowRight") return;
                event.preventDefault();
                const delta = event.key === "ArrowRight" ? 12 : -12;
                const width = Math.min(
                    maxColumnWidth,
                    Math.max(minColumnWidth, column.getBoundingClientRect().width + delta)
                );
                column.style.width = `${Math.round(width)}px`;
                saveColumnWidth(name, Math.round(width));
            });
        }
    }

    /* ------------------------------------------------- выбор файлов ---- */

    function initSelection() {
        const form = query("[data-bulk-form]");
        if (!form) return;

        const countLabel = query("[data-bulk-count]");
        const selectAll = query("[data-select-all]");
        const rows = () => queryAll("input.row-check");
        const selected = () => rows().filter(input => input.checked);
        const actionable = Array.from(
            form.querySelectorAll("button[type='submit'], button[data-open-dialog]")
        );

        const refresh = () => {
            const checked = selected().length;
            const total = rows().length;

            for (const input of rows()) {
                input.closest("tr")?.classList.toggle("is-checked", input.checked);
            }

            if (countLabel) {
                countLabel.textContent =
                    checked === 0
                        ? "Ничего не выбрано"
                        : `Выбрано: ${checked} из ${total}`;
                countLabel.classList.toggle("is-active", checked > 0);
            }

            for (const button of actionable) {
                button.disabled = checked === 0;
            }

            if (selectAll) {
                selectAll.checked = total > 0 && checked === total;
                selectAll.indeterminate = checked > 0 && checked < total;
                selectAll.disabled = total === 0;
            }
        };

        document.addEventListener("change", event => {
            if (event.target instanceof HTMLInputElement && event.target.classList.contains("row-check")) {
                refresh();
            }
        });

        selectAll?.addEventListener("change", () => {
            for (const input of rows()) {
                input.checked = selectAll.checked;
            }
            refresh();
        });

        refresh();
    }

    /* -------------------------------------------------- предпросмотр --- */

    function applyPreviewState(collapsed) {
        document.documentElement.dataset.preview = collapsed ? "collapsed" : "expanded";
        for (const button of queryAll("[data-toggle-preview]")) {
            button.setAttribute("aria-expanded", collapsed ? "false" : "true");
            button.setAttribute(
                "aria-label",
                collapsed ? "Развернуть панель предпросмотра" : "Свернуть панель предпросмотра"
            );
            button.title = collapsed ? "Развернуть панель" : "Свернуть панель";
        }
    }

    function initPreview() {
        applyPreviewState(document.documentElement.dataset.preview === "collapsed");

        for (const button of queryAll("[data-toggle-preview]")) {
            button.addEventListener("click", () => {
                const collapsed = document.documentElement.dataset.preview !== "collapsed";
                applyPreviewState(collapsed);
                try {
                    localStorage.setItem(previewKey, collapsed ? "collapsed" : "expanded");
                } catch {
                    // Без хранилища состояние живёт до перезагрузки.
                }
            });
        }
    }

    /* ------------------------------------------------------- диалоги --- */

    function getDialog(id) {
        const dialog = document.getElementById(id);
        return dialog instanceof HTMLDialogElement ? dialog : null;
    }

    function prepareReplaceDialog(dialog, opener) {
        const path = opener.dataset.filePath || "";
        const name = opener.dataset.fileName || path.split("/").pop() || path;
        const pathInput = dialog.querySelector("#replacement-path");
        const fileInput = dialog.querySelector("#replacement-file");
        const description = dialog.querySelector("#replace-dialog-description");
        const validation = dialog.querySelector("#replacement-validation");
        const submit = dialog.querySelector("#replacement-submit");

        if (pathInput) pathInput.value = path;
        if (fileInput) {
            fileInput.value = "";
            fileInput.dataset.expectedExtension = getExtension(name);
            fileInput.accept = fileInput.dataset.expectedExtension || "";
        }
        if (description) {
            description.textContent = `Новый файл заменит «${name}». Расширение должно совпадать с оригиналом.`;
        }
        if (validation) validation.textContent = "";
        if (submit) submit.disabled = true;
    }

    function prepareMoveDialog(dialog, opener) {
        const entryInput = dialog.querySelector("#move-entry-id");
        const description = dialog.querySelector("#move-dialog-description");
        if (entryInput) entryInput.value = opener.dataset.entryId || "";
        if (description) {
            description.textContent = `Переместить «${opener.dataset.fileName || "файл"}» в другой каталог.`;
        }
    }

    function initDialogs() {
        document.addEventListener("click", event => {
            const opener = event.target.closest("[data-open-dialog]");
            if (opener) {
                const dialog = getDialog(opener.dataset.openDialog);
                if (!dialog) return;

                if (dialog.id === "replace-dialog") prepareReplaceDialog(dialog, opener);
                if (dialog.id === "move-dialog") prepareMoveDialog(dialog, opener);

                if (!dialog.open) dialog.showModal();
                return;
            }

            const closer = event.target.closest("[data-close-dialog]");
            if (closer) closer.closest("dialog")?.close();
        });

        // Клик по подложке закрывает диалог: событие приходит на сам <dialog>.
        for (const dialog of queryAll("dialog.dialog")) {
            dialog.addEventListener("click", event => {
                if (event.target === dialog) dialog.close();
            });
        }
    }

    /* --------------------------------------------- замена: расширение -- */

    function getExtension(fileName) {
        const name = String(fileName || "").split(/[\\/]/).pop();
        const index = name.lastIndexOf(".");
        return index > 0 ? name.slice(index).toLowerCase() : "";
    }

    function initReplacementValidation() {
        const form = document.getElementById("replace-form");
        const input = document.getElementById("replacement-file");
        const validation = document.getElementById("replacement-validation");
        const submit = document.getElementById("replacement-submit");
        if (!form || !input || !validation || !submit) return;

        const validate = () => {
            const file = input.files?.[0];
            if (!file) {
                validation.textContent = "";
                submit.disabled = true;
                return false;
            }

            const expected = input.dataset.expectedExtension || "";
            const actual = getExtension(file.name);
            const matches = actual === expected;
            validation.textContent = matches
                ? `Формат совпадает (${actual || "без расширения"}).`
                : `Формат не совпадает: ожидается ${expected || "без расширения"}, выбран ${actual || "без расширения"}.`;
            validation.classList.toggle("is-error", !matches);
            submit.disabled = !matches;
            return matches;
        };

        input.addEventListener("change", validate);
        form.addEventListener("submit", event => {
            if (!validate()) event.preventDefault();
        });
    }

    /* ------------------------------------------------------- дерево ---- */

    function initTree() {
        document.addEventListener("click", event => {
            const toggle = event.target.closest("[data-tree-toggle]");
            if (!toggle) return;
            const folder = toggle.closest(".tree__folder");
            if (!folder) return;

            const isOpen = folder.classList.toggle("is-open");
            toggle.setAttribute("aria-expanded", isOpen ? "true" : "false");
            const label = isOpen ? toggle.dataset.labelCollapse : toggle.dataset.labelExpand;
            if (label) {
                toggle.setAttribute("aria-label", label);
                toggle.title = label;
            }
        });

        const tree = query("[data-tree-scroll]");
        const active = tree?.querySelector(".tree__link.is-active");
        if (!tree || !active) return;

        const treeRect = tree.getBoundingClientRect();
        const activeRect = active.getBoundingClientRect();
        if (activeRect.top < treeRect.top) {
            tree.scrollTop -= treeRect.top - activeRect.top + 8;
        } else if (activeRect.bottom > treeRect.bottom) {
            tree.scrollTop += activeRect.bottom - treeRect.bottom + 8;
        }
    }

    /* ------------------------------------------------- строка и меню --- */

    function initRowNavigation() {
        document.addEventListener("click", event => {
            if (event.target.closest("a, button, form, input, select, textarea, label, summary, dialog")) {
                return;
            }
            const row = event.target.closest("tr[data-preview-url]");
            if (row?.dataset.previewUrl) window.location.assign(row.dataset.previewUrl);
        });
    }

    function positionMenu(menu) {
        const trigger = document.querySelector(`[popovertarget="${menu.id}"]`);
        if (!trigger) return;

        const gap = 6;
        const rect = trigger.getBoundingClientRect();
        menu.style.left = "0px";
        menu.style.top = "0px";

        const menuRect = menu.getBoundingClientRect();
        const left = Math.min(
            Math.max(8, rect.right - menuRect.width),
            window.innerWidth - menuRect.width - 8
        );
        const below = rect.bottom + gap;
        const top =
            below + menuRect.height > window.innerHeight - 8
                ? Math.max(8, rect.top - menuRect.height - gap)
                : below;

        menu.style.left = `${Math.round(left)}px`;
        menu.style.top = `${Math.round(top)}px`;
    }

    function closeOpenMenus() {
        for (const menu of queryAll("[data-row-menu]")) {
            if (menu.matches(":popover-open")) menu.hidePopover();
        }
    }

    function initRowMenus() {
        document.addEventListener("toggle", event => {
            const menu = event.target;
            if (!(menu instanceof HTMLElement) || !menu.hasAttribute("data-row-menu")) return;
            if (event.newState === "open") positionMenu(menu);
        }, true);

        const scroller = query("[data-table-wrap]");
        scroller?.addEventListener("scroll", closeOpenMenus, { passive: true });
        window.addEventListener("resize", closeOpenMenus);
    }

    /* --------------------------------------------------------- баннер -- */

    function initBanner() {
        document.addEventListener("click", event => {
            const dismiss = event.target.closest("[data-dismiss-banner]");
            if (!dismiss) return;
            dismiss.closest("[data-banner]")?.remove();
        });
    }

    /* ------------------------------------------------------ git-статус -- */

    function initGitStatus() {
        const container = query("[data-git-status]");
        const text = container?.querySelector("[data-git-status-text]");
        const url = container?.dataset.gitStatusUrl;
        if (!container || !text || !url || container.dataset.gitStatusPending !== "true") return;

        const maxAttempts = 24;
        const intervalMs = 5000;
        let attempts = 0;

        const render = status => {
            if (!status || typeof status !== "object") return;
            const pending = status.pendingPaths?.length ?? 0;
            text.textContent = status.isRepositoryReady
                ? `Git: ${status.currentBranch || "—"} · ожидают синхронизации: ${pending}`
                : `Git: ${status.error || "репозиторий не готов"}`;
        };

        // Обход рабочей копии идёт в фоне на сервере: опрос возвращает
        // последний снимок мгновенно и завершается, когда обновление закончилось.
        const poll = async () => {
            attempts += 1;
            try {
                const response = await fetch(url, {
                    headers: { Accept: "application/json" },
                    cache: "no-store",
                });
                const payload = await response.json();
                render(payload?.result);
                if (response.headers.get("X-Git-Status-Refreshing") !== "true" || attempts >= maxAttempts) {
                    return;
                }
            } catch {
                if (attempts >= maxAttempts) return;
            }

            window.setTimeout(poll, intervalMs);
        };

        window.setTimeout(poll, 1200);
    }

    /* ------------------------------------------------------------ init -- */

    queryAll("table[data-resizable-columns]").forEach(initResizableTable);
    initSelection();
    initPreview();
    initDialogs();
    initReplacementValidation();
    initTree();
    initRowNavigation();
    initRowMenus();
    initBanner();
    initGitStatus();
})();
