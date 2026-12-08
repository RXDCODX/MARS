#!/usr/bin/env python3
"""Интерактивный ввод для скриптов MARS в духе opencode.

Основная реализация на обе платформы: scripts/windows/common.ps1 и
scripts/unix/common.sh зовут этот файл, а собственное меню рисуют только как
запасной путь, когда Python недоступен. Две копии одного диалога разошлись бы
молча — как разошлись бы две копии фильтров покрытия, поэтому штатный диалог
один.

Режимы:

    select  список с фильтром, стрелками и необязательной строкой «своё»
    text    однострочный ввод с блочным курсором
    confirm два варианта, переключаемых стрелками

Результат пишется в --output как UTF-8 ровно тем значением, без перевода
строки. Сам диалог рисуется только в stderr: stdout остаётся свободен, и
обёртка читает файл, а не перехватывает поток.

Вариант select задаётся как `--option "заголовок[<TAB>описание[<TAB>категория]]"`:
описание и категория рисуются приглушённо и участвуют в фильтре, но в
результат попадает только заголовок. Обёртки платформ
(scripts/windows/common.ps1 и scripts/unix/common.sh) принимают вариант в виде
`Заголовок|Описание` и преобразуют первый `|` в TAB; ни заголовок, ни описание
не должны содержать `|`, иначе вторая половина уйдёт в описание целиком.
Вариант без `|` — это один заголовок без описания.

В неинтерактивном окружении (stdin или stderr не терминал, либо
MARS_NONINTERACTIVE задан непустым значением, кроме 0/false/no без учёта
регистра) диалог не запускается: в файл сразу пишется значение по умолчанию, в
терминал не печатается ничего, код возврата 0. Это важно для CI и для
конвейеров, где иначе скрипт ждал бы нажатия клавиши вечно, а также для
перенаправленного stderr, куда ANSI-последовательности попадать не должны.

Коды возврата: 0 — выбрано, 3 — отмена (Esc/Ctrl-C), 2 — ошибка аргументов.
Обёртки превращают отмену выбора или текста в код 130 с сообщением «Отменено.»,
а отмену подтверждения — в ответ «нет»: скрипт продолжает по отрицательной
ветке и не выглядит упавшим.
"""

import argparse
import os
import re
import select
import shutil
import sys

DEFAULT_CUSTOM_LABEL = "ввести своё значение"

# --- ANSI -------------------------------------------------------------------

RESET = "\x1b[0m"
BOLD = "\x1b[1m"
MUTED = "\x1b[2m"
REVERSE = "\x1b[7m"
CURSOR_HIDE = "\x1b[?25l"
CURSOR_SHOW = "\x1b[?25h"

STYLES = {"bold": BOLD, "muted": MUTED}

ANSI_PATTERN = re.compile(r"\x1b\[[0-9;?]*[A-Za-z]")

# Отмена и «назад» — отдельные значения, чтобы не путать пустую строку
# (легальный ввод) с отказом.
CANCEL = object()
BACK = object()


def apply_style(style, text):
    """Оборачивает текст в ANSI-стиль, не трогая пустую строку."""
    if not style or not text:
        return text

    return STYLES.get(style, "") + text + RESET


def visible_length(text):
    """Длина строки без учёта ANSI-последовательностей."""
    return len(ANSI_PATTERN.sub("", text))


def visible_truncate(text, width):
    """Обрезает строку с учётом только видимых символов и ставит «…».

    Режется именно готовая строка со стилями, поэтому escape-код не может
    оказаться разрубленным посередине: ANSI-последовательность либо
    копируется целиком, либо остаётся за границей.
    """
    if width <= 0:
        return ""

    if visible_length(text) <= width:
        return text

    result = []
    visible = 0
    index = 0

    while index < len(text):
        match = ANSI_PATTERN.match(text, index)

        if match:
            result.append(match.group(0))
            index = match.end()
            continue

        if visible >= width - 1:
            break

        result.append(text[index])
        visible += 1
        index += 1

    return "".join(result) + "…" + RESET


def truncate(text, width):
    """Обрезает строку до width видимых символов, добавляя «…»."""
    if width <= 0:
        return ""

    if len(text) <= width:
        return text

    if width == 1:
        return "…"

    return text[: width - 1] + "…"


# --- Модель списка ----------------------------------------------------------


class Row:
    """Строка списка: значение, пояснение и правый ярлык-категория."""

    __slots__ = ("value", "title", "description", "category", "custom")

    def __init__(self, title, description="", category="", custom=False):
        self.value = title
        self.title = title
        self.description = description
        self.category = category
        self.custom = custom


def filter_rows(rows, query):
    """Строки, у которых запрос встречается в заголовке, пояснении или ярлыке.

    Сравнение — casefold, поэтому регистр не важен и для кириллицы.
    """
    needle = query.casefold()

    if not needle:
        return list(rows)

    result = []

    for row in rows:
        haystack = (row.title, row.description, row.category)

        if any(needle in (item or "").casefold() for item in haystack):
            result.append(row)

    return result


def move_index(index, delta, count, wrap=True):
    """Новый индекс после сдвига.

    wrap — переход через край: вверх с первой строки уводит на последнюю.
    Без wrap индекс упирается в край и остаётся в диапазоне.
    """
    if count <= 0:
        return -1

    if wrap:
        return (index + delta) % count

    return max(0, min(index + delta, count - 1))


def window_offset(offset, index, count, max_rows):
    """Начало окна списка: выделенная строка всегда видна."""
    if count <= 0:
        return 0

    if max_rows < 1:
        max_rows = 1

    if count <= max_rows:
        return 0

    if index < offset:
        offset = index

    if index >= offset + max_rows:
        offset = index - max_rows + 1

    return max(0, min(offset, count - max_rows))


def reconcile_index(rows, previous, fallback):
    """Индекс после пересборки списка.

    Если прежняя строка ещё видна, выделение остаётся на ней, а не прыгает на
    первую: иначе ввод символа в фильтр сбрасывал бы выбор. Если строка
    исчезла, индекс прижимается к новому диапазону.
    """
    if not rows:
        return -1

    if previous is not None:
        for index, row in enumerate(rows):
            if row.custom == previous.custom and row.value == previous.value:
                return index

    return max(0, min(fallback, len(rows) - 1))


class SelectState:
    """Состояние списка: фильтр, выделение и окно прокрутки.

    Класс ничего не рисует и не читает клавиш: его дёргает цикл ввода, а
    self-test проверяет переходы без терминала.
    """

    def __init__(
        self,
        options,
        default="",
        allow_custom=False,
        custom_label=DEFAULT_CUSTOM_LABEL,
    ):
        self.options = list(options)
        self.default = default or ""
        self.allow_custom = allow_custom
        self.custom_label = custom_label
        self.query = ""
        self.index = 0
        self.offset = 0
        self.rows = []
        self.refresh(initial=True)

    def current(self):
        """Выделенная строка или None, если список пуст."""
        if 0 <= self.index < len(self.rows):
            return self.rows[self.index]

        return None

    def visible_rows(self):
        """Отфильтрованные строки плюс синтетическая «своё значение»."""
        rows = filter_rows(self.options, self.query)

        if self.allow_custom:
            rows.append(
                Row(
                    self.custom_label,
                    description="ввести значение вручную",
                    custom=True,
                )
            )

        return rows

    def refresh(self, initial=False, cap=10):
        """Пересобирает список и восстанавливает выделение."""
        previous = self.current()
        self.rows = self.visible_rows()

        if initial and self.default:
            found = -1

            for index, row in enumerate(self.rows):
                if not row.custom and row.value == self.default:
                    found = index
                    break

            self.index = found if found >= 0 else 0
        else:
            self.index = reconcile_index(self.rows, previous, self.index)

        self.scroll(cap)

    def scroll(self, cap):
        """Держит выделение в окне высотой cap строк."""
        self.offset = window_offset(self.offset, self.index, len(self.rows), cap)

    def set_query(self, text, cap=10):
        """Меняет фильтр и пересобирает список."""
        self.query = text
        self.refresh(cap=cap)

    def move(self, delta, cap=10):
        """Сдвигает выделение с переходом через край."""
        if not self.rows:
            self.index = -1
            self.offset = 0
            return

        self.index = move_index(self.index, delta, len(self.rows), wrap=True)
        self.scroll(cap)

    def select_index(self, index, cap=10):
        """Ставит выделение на конкретную строку, прижимая к диапазону."""
        if not self.rows:
            self.index = -1
            self.offset = 0
            return

        self.index = max(0, min(index, len(self.rows) - 1))
        self.scroll(cap)


def confirm_default_index(default):
    """Индекс активной кнопки: 1 — «да», 0 — «нет»."""
    return 1 if str(default).strip().casefold() in ("yes", "y", "да", "1", "true") else 0


def confirm_value(index):
    """Значение для файла результата по индексу кнопки."""
    return "yes" if index == 1 else "no"


# --- Неинтерактивные значения ----------------------------------------------


def noninteractive_select(options, default):
    """Значение выбора без терминала: default, иначе первый вариант."""
    if default:
        return default

    return options[0].value


def noninteractive_text(default):
    return default or ""


def noninteractive_confirm(default):
    return confirm_value(confirm_default_index(default))


# --- Отрисовка --------------------------------------------------------------


def compose_row(segments, width, reverse=False):
    """Собирает строку из кусочков (текст, стиль), обрезая по ширине.

    Для выделенной строки стили игнорируются и вся строка идёт в обратном
    видео: вложенный RESET снял бы подсветку посередине.
    """
    total = sum(len(text) for text, _ in segments)

    if total > width:
        kept = []
        budget = width

        for text, style in segments:
            if budget <= 0:
                break

            piece = text if len(text) <= budget else truncate(text, budget)
            kept.append((piece, style))
            budget -= len(piece)

        segments = kept
        total = sum(len(text) for text, _ in segments)

    pad = " " * max(0, width - total)

    if reverse:
        return RESET + REVERSE + "".join(text for text, _ in segments) + pad + RESET

    return "".join(apply_style(style, text) for text, style in segments) + pad


def render_row(row, selected, default, width):
    """Одна строка списка: маркер, заголовок, пояснение, правый ярлык."""
    if selected:
        marker = "❯ "
    elif default and not row.custom and row.value == default:
        marker = "• "
    else:
        marker = "  "

    segments = [(marker, "muted"), (truncate(row.title, max(1, width - 2)), "")]
    left = sum(len(text) for text, _ in segments)

    if row.description:
        description = "  " + row.description

        if left + len(description) > width:
            description = truncate(description, max(0, width - left))

        segments.append((description, "muted"))
        left += len(description)

    if row.category:
        if left + 1 + len(row.category) <= width:
            segments.append((" " * (width - left - len(row.category)), ""))
        else:
            segments.append((" ", ""))

        segments.append((row.category, "muted"))

    return compose_row(segments, width, reverse=selected)


def render_select(state, title, subtitle, width, cap):
    """Кадр списка."""
    lines = [apply_style("bold", truncate("✦ " + title, width))]

    if subtitle:
        lines.append(apply_style("muted", truncate(subtitle, width)))

    lines.append(truncate("> " + state.query + "█", width))

    if not state.rows:
        lines.append(apply_style("muted", "  нет совпадений"))
    else:
        end = min(len(state.rows), state.offset + cap)

        for index in range(state.offset, end):
            lines.append(
                render_row(
                    state.rows[index],
                    index == state.index,
                    state.default,
                    width,
                )
            )

    hint = "↑/↓ выбрать   enter подтвердить   esc отмена"

    if state.allow_custom:
        hint += "   ✎ свой вариант"

    lines.append(apply_style("muted", truncate(hint, width)))

    return lines


def render_text(title, value, placeholder, width):
    """Кадр однострочного ввода."""
    lines = [apply_style("bold", truncate("✦ " + title, width))]

    if value:
        lines.append(truncate("> " + value + "█", width))
    elif placeholder:
        lines.append(truncate("> █ ", width) + apply_style("muted", placeholder))
    else:
        lines.append("> █")

    lines.append(
        apply_style("muted", truncate("enter подтвердить   esc отмена", width))
    )

    return lines


def render_confirm(title, message, labels, active, width):
    """Кадр подтверждения: две кнопки, активная — в обратном видео."""
    lines = [apply_style("bold", truncate("✦ " + title, width))]

    if message:
        lines.append(apply_style("muted", truncate(message, width)))

    buttons = []

    for index, label in enumerate(labels):
        if index == active:
            buttons.append(REVERSE + "[ " + label + " ]" + RESET)
        else:
            buttons.append(apply_style("muted", "[ " + label + " ]"))

    lines.append(" ".join(buttons))
    lines.append(
        apply_style(
            "muted",
            truncate("←/→ выбрать   enter подтвердить   esc отмена", width),
        )
    )

    return lines


class Renderer:
    """Перерисовка кадра поверх предыдущего через ESC[<n>A и ESC[2K."""

    def __init__(self, stream, width):
        self.stream = stream
        self.width = width
        self.drawn = 0

    def write(self, text):
        self.stream.write(text)
        self.stream.flush()

    def draw(self, lines):
        """Рисует кадр, затирая хвост прошлого более высокого кадра."""
        lines = [visible_truncate(line, self.width) for line in lines]
        limit = max(self.drawn, len(lines))
        parts = []

        if self.drawn:
            parts.append("\x1b[%dA" % self.drawn)

        parts.append("\r")

        for index in range(limit):
            parts.append("\x1b[2K\r")

            if index < len(lines):
                parts.append(lines[index])

            parts.append("\r\n")

        self.drawn = limit
        self.write("".join(parts))

    def erase(self):
        """Стирает нарисованный кадр и оставляет курсор на его первой строке."""
        if not self.drawn:
            return

        parts = ["\x1b[%dA" % self.drawn]

        for _ in range(self.drawn):
            parts.append("\x1b[2K\r\r\n")

        parts.append("\x1b[%dA" % self.drawn)

        self.drawn = 0
        self.write("".join(parts))

    def cleanup(self):
        self.erase()
        self.write(CURSOR_SHOW)


# --- Чтение клавиш ----------------------------------------------------------


WINDOWS_KEYS = {
    "G": "home",
    "H": "up",
    "I": "pgup",
    "K": "left",
    "M": "right",
    "O": "end",
    "P": "down",
    "Q": "pgdn",
}

CSI_KEYS = {
    "A": "up",
    "B": "down",
    "C": "right",
    "D": "left",
    "H": "home",
    "F": "end",
    "Z": "shift_tab",
}

TILDE_KEYS = {
    "1": "home",
    "4": "end",
    "5": "pgup",
    "6": "pgdn",
}


def csi_key(symbol):
    """Имя спецклавиши по завершающему символу CSI-последовательности."""
    return CSI_KEYS.get(symbol, "")


def tilde_key(digits):
    """Имя спецклавиши по числу в последовательности `ESC [ <n> ~`."""
    return TILDE_KEYS.get(digits, "")


def normalize_char(char):
    """Обычный символ в токен: спецклавиши — именами, прочее — `c:<символ>`."""
    if char == "\x03":
        return "ctrl_c"

    if char in ("\r", "\n"):
        return "enter"

    if char == "\x1b":
        return "esc"

    if char in ("\x08", "\x7f"):
        return "backspace"

    if char == "\t":
        return "tab"

    return "c:" + char


class WindowsKeyReader:
    """Клавиши через msvcrt: спецклавиши приходят с префиксом \\x00/\\xe0."""

    def __init__(self):
        import msvcrt

        self.msvcrt = msvcrt

    def __call__(self):
        char = self.msvcrt.getwch()

        if char in ("\x00", "\xe0"):
            return WINDOWS_KEYS.get(self.msvcrt.getwch(), "")

        return normalize_char(char)


class UnixKeyReader:
    """Клавиши через termios/select: по байту, escape-последовательности — CSI."""

    def __init__(self, fd):
        self.fd = fd

    def _available(self, timeout=0.03):
        ready, _, _ = select.select([self.fd], [], [], timeout)

        if not ready:
            return b""

        return os.read(self.fd, 1)

    def _utf8(self, first):
        """Дочитывает многобайтовый UTF-8 символ целиком."""
        lead = first[0]

        if lead >= 0xF0:
            length = 4
        elif lead >= 0xE0:
            length = 3
        elif lead >= 0xC0:
            length = 2
        else:
            length = 1

        data = first

        while len(data) < length:
            more = os.read(self.fd, length - len(data))

            if not more:
                break

            data += more

        return data.decode("utf-8", errors="replace")

    def _escape(self):
        """Разбирает последовательность после ESC; одиночный ESC — отмена."""
        second = self._available()

        if not second:
            return "esc"

        if second in (b"[", b"O"):
            third = self._available()

            if not third:
                return "esc"

            symbol = third.decode("latin-1")

            if symbol in CSI_KEYS:
                return csi_key(symbol)

            if third.isdigit():
                digits = symbol

                while True:
                    following = self._available()

                    if not following or following == b"~":
                        break

                    digits += following.decode("latin-1")

                return tilde_key(digits)

        return "esc"

    def __call__(self):
        first = os.read(self.fd, 1)

        if not first:
            return "esc"

        if first == b"\x1b":
            return self._escape()

        if first[0] >= 0x80:
            return normalize_char(self._utf8(first))

        return normalize_char(first.decode("latin-1"))


def enable_windows_console():
    """Включает VT-последовательности и UTF-8 в консоли Windows."""
    if os.name != "nt":
        return

    try:
        import ctypes

        kernel32 = ctypes.windll.kernel32
        kernel32.SetConsoleOutputCP.argtypes = [ctypes.c_uint]
        kernel32.GetStdHandle.restype = ctypes.c_void_p
        kernel32.GetConsoleMode.argtypes = [
            ctypes.c_void_p,
            ctypes.POINTER(ctypes.c_uint32),
        ]
        kernel32.SetConsoleMode.argtypes = [ctypes.c_void_p, ctypes.c_uint32]

        kernel32.SetConsoleOutputCP(65001)
        handle = kernel32.GetStdHandle(-11)
        mode = ctypes.c_uint32()

        if kernel32.GetConsoleMode(handle, ctypes.byref(mode)):
            kernel32.SetConsoleMode(handle, mode.value | 0x0004)
    except (AttributeError, OSError):
        # Консоль может быть перенаправлена: диалог тогда просто не нарисуется
        # стрелками, но ввод останется рабочим. Падать из-за этого незачем.
        pass

    # Кириллица и блок курсора должны уходить в поток UTF-8: при
    # перенаправленном stderr кодировка по умолчанию иначе зависит от локали.
    if hasattr(sys.stderr, "reconfigure"):
        try:
            sys.stderr.reconfigure(encoding="utf-8")
        except (AttributeError, ValueError, OSError):
            pass


# --- Циклы ввода ------------------------------------------------------------


def run_text_input(
    value,
    title,
    placeholder,
    allow_empty,
    default,
    width,
    reader,
    renderer,
):
    """Однострочный ввод. Возвращает строку, CANCEL (Ctrl-C) или BACK (Esc)."""
    value = value or ""

    while True:
        renderer.draw(render_text(title, value, placeholder, width))
        key = reader()

        if key == "ctrl_c":
            return CANCEL

        if key == "esc":
            return BACK

        if key == "enter":
            if value:
                return value

            if default:
                return default

            if allow_empty:
                return ""

            continue

        if key == "backspace":
            value = value[:-1]
        elif key.startswith("c:"):
            char = key[2:]

            if char.isprintable():
                value += char


def run_select(state, title, subtitle, width, cap, reader, renderer):
    """Список с фильтром. Возвращает выбранное значение или CANCEL."""
    state.scroll(cap)

    while True:
        renderer.draw(render_select(state, title, subtitle, width, cap))
        key = reader()

        if key in ("esc", "ctrl_c"):
            return CANCEL

        if key in ("up", "shift_tab"):
            state.move(-1, cap)
        elif key == "down":
            state.move(1, cap)
        elif key in ("c:j", "c:k") and not state.query:
            # j/k — движение, пока фильтр пуст; как только пользователь начал
            # печатать, эти же клавиши обязаны попадать в фильтр, иначе
            # набрать запрос с ними нельзя.
            state.move(1 if key == "c:j" else -1, cap)
        elif key == "home":
            state.select_index(0, cap)
        elif key == "end":
            state.select_index(len(state.rows) - 1, cap)
        elif key == "pgup":
            state.move(-cap, cap)
        elif key == "pgdn":
            state.move(cap, cap)
        elif key == "backspace":
            state.set_query(state.query[:-1], cap)
        elif key == "enter":
            row = state.current()

            if row is None:
                continue

            if row.custom:
                custom = run_text_input(
                    "",
                    "Своё значение",
                    state.custom_label,
                    True,
                    "",
                    width,
                    reader,
                    renderer,
                )

                if custom is CANCEL:
                    return CANCEL

                if custom is BACK:
                    continue

                return custom

            return row.value
        elif key.startswith("c:"):
            char = key[2:]

            if char.isprintable():
                state.set_query(state.query + char, cap)


def run_confirm(title, message, yes_label, no_label, default, width, reader, renderer):
    """Подтверждение. Возвращает "yes"/"no" или CANCEL."""
    labels = [no_label, yes_label]
    active = confirm_default_index(default)

    while True:
        renderer.draw(render_confirm(title, message, labels, active, width))
        key = reader()

        if key in ("esc", "ctrl_c"):
            return CANCEL

        if key in ("left", "right", "tab", "shift_tab"):
            active = 1 - active
        elif key == "enter":
            return confirm_value(active)
        elif key in ("c:y", "c:Y", "c:д", "c:Д"):
            return "yes"
        elif key in ("c:n", "c:N", "c:н", "c:Н"):
            return "no"


# --- Аргументы и запуск -----------------------------------------------------


def parse_option(text):
    """Вариант выбора: `заголовок[TAB описание[TAB категория]]`."""
    parts = text.split("\t")
    description = parts[1] if len(parts) > 1 else ""
    category = parts[2] if len(parts) > 2 else ""

    return Row(parts[0], description, category)


def build_parser():
    parser = argparse.ArgumentParser(
        prog="mars_prompt.py",
        description="Интерактивный ввод для скриптов MARS (режимы select/text/confirm).",
    )
    parser.add_argument("--selftest", action="store_true", help="прогнать самопроверку")
    parser.add_argument("mode", nargs="?", choices=["select", "text", "confirm"])
    parser.add_argument("--title", default="")
    parser.add_argument("--subtitle", default="")
    parser.add_argument("--default", default="")
    parser.add_argument("--placeholder", default="")
    parser.add_argument("--message", default="")
    parser.add_argument("--option", action="append", default=[])
    parser.add_argument("--allow-custom", action="store_true")
    parser.add_argument("--allow-empty", action="store_true")
    parser.add_argument("--custom-label", default=DEFAULT_CUSTOM_LABEL)
    parser.add_argument("--yes-label", default="Да")
    parser.add_argument("--no-label", default="Нет")
    parser.add_argument("--output", default="")

    return parser


def usage_error(message):
    sys.stderr.write("mars_prompt: %s\n" % message)
    return 2


def validate(arguments):
    """Проверяет аргументы. Возвращает код ошибки или 0."""
    if arguments.mode is None:
        return usage_error("не задан режим: select, text или confirm.")

    if not arguments.output:
        return usage_error("не задан --output — результат писать некуда.")

    if not arguments.title:
        return usage_error("не задан --title.")

    if arguments.mode == "select" and not arguments.option:
        return usage_error("режим select требует хотя бы один --option.")

    if arguments.mode == "confirm" and arguments.default:
        if arguments.default.strip().casefold() not in ("yes", "no"):
            return usage_error("--default для confirm — yes или no.")

    return 0


def disabled_by_env(value):
    """MARS_NONINTERACTIVE выключает диалог, кроме пустого и «ложных» значений.

    `0`, `false` и `no` в переменной означают «не задано»: их выставляет окружение
    CI или шаблон конфигурации, и выключенный ими диалог молча брал бы значение по
    умолчанию там, где пользователь ждал выбора.
    """
    return (value or "").strip().casefold() not in ("", "0", "false", "no")


def windows_console(handle_id):
    """Настоящая ли консоль за стандартным handle Windows.

    `sys.stdin.isatty()` истинно и для `NUL`: перенаправленный из NUL stdin
    считался бы терминалом, и `msvcrt.getwch()` ждал бы ввода вечно.
    `GetConsoleMode` отличает именно консольный handle от файла или канала.
    """
    try:
        import ctypes

        kernel32 = ctypes.windll.kernel32
        kernel32.GetStdHandle.restype = ctypes.c_void_p
        kernel32.GetConsoleMode.argtypes = [
            ctypes.c_void_p,
            ctypes.POINTER(ctypes.c_uint32),
        ]
        handle = kernel32.GetStdHandle(handle_id)

        if not handle or handle == ctypes.c_void_p(-1).value:
            return False

        mode = ctypes.c_uint32()

        return bool(kernel32.GetConsoleMode(handle, ctypes.byref(mode)))
    except (AttributeError, OSError):
        return False


def is_interactive():
    """Можно ли читать клавиши: терминал у stdin и stderr, режим не выключен.

    stderr проверяется наравне с stdin: диалог рисуется туда, и при
    перенаправленном stderr (лог, файл) ANSI-последовательности попали бы в
    него. Без терминала на обоих потоках диалог не запускается — вместо него
    сразу пишется значение по умолчанию.
    """
    if disabled_by_env(os.environ.get("MARS_NONINTERACTIVE", "")):
        return False

    if os.name == "nt":
        return windows_console(-10) and windows_console(-12)

    try:
        return sys.stdin.isatty() and sys.stderr.isatty()
    except (AttributeError, ValueError):
        return False


def noninteractive_value(arguments):
    if arguments.mode == "select":
        return noninteractive_select(
            [parse_option(option) for option in arguments.option],
            arguments.default,
        )

    if arguments.mode == "text":
        return noninteractive_text(arguments.default)

    return noninteractive_confirm(arguments.default)


def write_result(path, value):
    """Пишет результат ровно значением, без перевода строки."""
    with open(path, "w", encoding="utf-8", newline="") as handle:
        handle.write(value)


def main(argv=None):
    arguments = build_parser().parse_args(argv)

    if arguments.selftest:
        run_selftest()
        sys.stdout.write("mars_prompt selftest: OK\n")
        return 0

    error = validate(arguments)

    if error:
        return error

    if not is_interactive():
        write_result(arguments.output, noninteractive_value(arguments))
        return 0

    enable_windows_console()

    restore = None
    reader = None

    if os.name == "nt":
        reader = WindowsKeyReader()
    else:
        import termios
        import tty

        descriptor = sys.stdin.fileno()
        saved = termios.tcgetattr(descriptor)
        tty.setraw(descriptor)
        reader = UnixKeyReader(descriptor)

        def restore():
            termios.tcsetattr(descriptor, termios.TCSADRAIN, saved)

    size = shutil.get_terminal_size((80, 24))
    width = max(4, size.columns - 1)
    cap = max(3, size.lines - 8)
    renderer = Renderer(sys.stderr, width)
    result = CANCEL

    try:
        renderer.write(CURSOR_HIDE)

        if arguments.mode == "select":
            state = SelectState(
                [parse_option(option) for option in arguments.option],
                default=arguments.default,
                allow_custom=arguments.allow_custom,
                custom_label=arguments.custom_label,
            )
            result = run_select(
                state,
                arguments.title,
                arguments.subtitle,
                width,
                cap,
                reader,
                renderer,
            )
        elif arguments.mode == "text":
            result = run_text_input(
                "",
                arguments.title,
                arguments.placeholder,
                arguments.allow_empty,
                arguments.default,
                width,
                reader,
                renderer,
            )

            if result is BACK:
                result = CANCEL
        else:
            result = run_confirm(
                arguments.title,
                arguments.message,
                arguments.yes_label,
                arguments.no_label,
                arguments.default,
                width,
                reader,
                renderer,
            )
    except KeyboardInterrupt:
        # Ctrl-C в msvcrt приходит исключением, а не символом \x03. Это отмена,
        # а не сбой: терминал восстанавливается в finally, трассировки нет.
        result = CANCEL
    finally:
        renderer.cleanup()

        if restore is not None:
            restore()

    if result is CANCEL:
        return 3

    write_result(arguments.output, result)

    return 0


# --- Самопроверка -----------------------------------------------------------


def run_selftest():
    """Проверки логики без терминала: фильтр, переходы, подтверждение."""
    rows = [
        Row("Alpha", "первая строка", "core"),
        Row("Beta", "вторая строка", "extra"),
        Row("Gamma", "третья строка", ""),
    ]

    # Фильтр: регистронезависимая подстрока в заголовке и в описании.
    assert [row.value for row in filter_rows(rows, "ALP")] == ["Alpha"]
    assert [row.value for row in filter_rows(rows, "вторая")] == ["Beta"]
    assert [row.value for row in filter_rows(rows, "")] == ["Alpha", "Beta", "Gamma"]
    assert filter_rows(rows, "zzz") == []

    # Обёртки передают `Заголовок|Описание`, превращая «|» в TAB: значение —
    # заголовок, описание сохраняется отдельно и в результат не попадает.
    parsed = parse_option("Up\tподнять стенд")
    assert parsed.value == "Up"
    assert parsed.title == "Up"
    assert parsed.description == "поднять стенд"
    assert parse_option("Up\tподнять стенд").category == ""
    assert parse_option("Up").description == ""

    tagged = parse_option("Up\tподнять стенд\tcore")
    assert tagged.value == "Up"
    assert tagged.description == "поднять стенд"
    assert tagged.category == "core"

    # Сдвиг с переходом через край и прижатие к диапазону.
    assert move_index(0, -1, 3) == 2
    assert move_index(2, 1, 3) == 0
    assert move_index(1, 5, 3) == 0
    assert move_index(0, -1, 3, wrap=False) == 0
    assert move_index(2, 1, 3, wrap=False) == 2
    assert move_index(0, 1, 0) == -1

    # Окно прокрутки держит выделение видимым.
    assert window_offset(0, 0, 20, 5) == 0
    assert window_offset(0, 5, 20, 5) == 1
    assert window_offset(10, 3, 20, 5) == 3
    assert window_offset(0, 0, 3, 5) == 0

    # Согласование выделения после сужения фильтра.
    state = SelectState(rows, allow_custom=False)
    state.select_index(2)
    assert state.current().value == "Gamma"
    state.set_query("alph")
    assert len(state.rows) == 1
    assert state.index == 0
    assert state.current().value == "Alpha"

    # Строка «своё значение» добавляется последней и не участвует в фильтре.
    plain = SelectState(rows, allow_custom=False)
    assert len(plain.rows) == 3
    assert [row.value for row in plain.rows] == ["Alpha", "Beta", "Gamma"]

    with_custom = SelectState(rows, allow_custom=True)
    assert len(with_custom.rows) == 4
    assert with_custom.rows[-1].custom
    with_custom.set_query("bet")
    assert len(with_custom.rows) == 2
    assert with_custom.rows[0].value == "Beta"
    assert with_custom.rows[-1].custom

    # Переход через край включает синтетическую строку.
    with_custom = SelectState(rows, allow_custom=True)
    with_custom.select_index(3)
    with_custom.move(1)
    assert with_custom.index == 0
    with_custom.move(-1)
    assert with_custom.index == 3

    # Подтверждение: yes/no и пустое значение по умолчанию.
    assert confirm_default_index("yes") == 1
    assert confirm_default_index("YES") == 1
    assert confirm_default_index("no") == 0
    assert confirm_default_index("") == 0
    assert confirm_value(0) == "no"
    assert confirm_value(1) == "yes"

    # Синонимы подтверждения: да — 1, нет — 0.
    for value in ("yes", "y", "Y", "1", "true", "да", "ДА"):
        assert confirm_default_index(value) == 1, value

    for value in ("no", "n", "N", "0", "false", "нет", ""):
        assert confirm_default_index(value) == 0, value

    # MARS_NONINTERACTIVE: 0/false/no/пусто — «не задано», остальное выключает.
    for value in ("", "   ", "0", "false", "FALSE", "No", "no"):
        assert not disabled_by_env(value), value

    for value in ("1", "true", "TRUE", "yes", "on", "anything", " 1 "):
        assert disabled_by_env(value), value

    # Токены отмены и Shift-Tab: ESC — отмена, ESC[Z — переключение/назад.
    assert normalize_char("\x1b") == "esc"
    assert normalize_char("\x03") == "ctrl_c"
    assert normalize_char("\r") == "enter"
    assert normalize_char("\t") == "tab"
    assert csi_key("Z") == "shift_tab"
    assert csi_key("A") == "up"
    assert csi_key("D") == "left"
    assert csi_key("") == ""
    assert tilde_key("5") == "pgup"
    assert tilde_key("99") == ""
    assert "\x0f" not in WINDOWS_KEYS

    # Неинтерактивные значения.
    assert noninteractive_select(rows, "Beta") == "Beta"
    assert noninteractive_select(rows, "") == "Alpha"
    assert noninteractive_text("готово") == "готово"
    assert noninteractive_text("") == ""
    assert noninteractive_confirm("yes") == "yes"
    assert noninteractive_confirm("no") == "no"
    assert noninteractive_confirm("") == "no"


if __name__ == "__main__":
    sys.exit(main())
