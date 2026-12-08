#!/usr/bin/env python3
"""Сверяет и пересобирает файлы окружения MARS по их шаблонам.

Единственная реализация алгоритма: и scripts/windows/env-sync.ps1, и
scripts/unix/env-sync.sh зовут этот файл. Две независимые реализации одного и
того же разошлись бы молча — ровно так, как это случилось бы с копией фильтров
покрытия, поэтому обёртки платформ ничего не разбирают сами.

Зачем это нужно. Шаблон `.env.development.example` / `.env.production.example`
лежит в git и обновляется вместе с кодом, а реальный файл `.env.development` /
`.env.production` в git не попадает и живёт своей жизнью. Отставший файл не
ломает compose сразу: он пишет «variable is not set. Defaulting to a blank
string» и поднимает стенд с ПУСТЫМ портом, а docker на пустом порту выдаёт
случайный хост-порт. Снаружи это выглядит как работающий стенд.

`check` только читает и печатает имена ключей. `sync` создаёт отсутствующий файл
из шаблона, а существующий пересобирает построчно по шаблону: комментарии,
пустые строки и порядок ключей (а значит, и номера строк) остаются шаблонными,
значения берутся из реального файла. Ключи, которых в шаблоне нет, сохраняются
и дописываются в конец под отдельным заголовком. Перед заменой делается
`<файл>.bak`, запись идёт через временный файл и `os.replace`.

Значения не печатаются никогда: это секреты стенда. Наружу выходят только имена
ключей, счётчики и имена файлов.
"""

import argparse
import os
import re
import shutil
import sys
import tempfile

# Строка ключа: имя переменной окружения в начале строки, затем `=`. Шаблоны
# пишут ключи без отступа, но пробелы вокруг `=` допускаются. Реальный файл
# может быть написан для `source`: тогда перед ключом стоит `export`. Без этого
# префикса строка `export KEY=secret` не считалась ключом, и sync молча заменял
# секрет значением из шаблона.
KEY_PATTERN = re.compile(r"^[ \t]*(?:export[ \t]+)?([A-Za-z_][A-Za-z0-9_]*)[ \t]*=")

EXTRAS_HEADER = "# --- Ключи, которых нет в шаблоне (сохранены env-sync) ---"

# Имя среды -> (шаблон, реальный файл). Оба имени относительны корня репозитория.
ENVIRONMENTS = {
    "dev": (".env.development.example", ".env.development"),
    "prod": (".env.production.example", ".env.production"),
}
ENVIRONMENT_ORDER = ("dev", "prod")


# --- Чтение и разбор -------------------------------------------------------

def read_text(path):
    """Читает файл без перевода окончаний строк и без UTF-8 BOM.

    `utf-8-sig` снимает BOM только в начале файла. Без него BOM приклеивался к
    имени первого ключа, ключ не распознавался, и sync заменял секрет первой
    строки значением из шаблона.
    """
    with open(path, "r", encoding="utf-8-sig", newline="") as handle:
        return handle.read()


def split_lines(text):
    """Разбивает текст на пары (содержимое, окончание строки).

    Окончание сохраняется отдельно, чтобы пересборка не меняла CRLF на LF и не
    добавляла завершающий перевод строки там, где его не было.
    """
    lines = []
    start = 0
    length = len(text)

    while start < length:
        newline = text.find("\n", start)

        if newline == -1:
            lines.append((text[start:], ""))
            break

        content = text[start:newline]

        if content.endswith("\r"):
            lines.append((content[:-1], "\r\n"))
        else:
            lines.append((content, "\n"))

        start = newline + 1

    return lines


def detect_newline(text):
    """Стиль перевода строки файла: CRLF, если он встречается первым."""
    position = text.find("\n")

    if position > 0 and text[position - 1] == "\r":
        return "\r\n"

    return "\n"


def key_of(content):
    """Имя ключа строки или None для пустой строки и комментария."""
    stripped = content.lstrip()

    if not stripped or stripped.startswith("#"):
        return None

    match = KEY_PATTERN.match(content)

    if match is None:
        return None

    return match.group(1)


def value_of(content):
    """Значение строки: всё после первого `=`, дословно, включая кавычки."""
    return content.split("=", 1)[1]


def collect(lines):
    """Ключи файла: порядок первого появления, значения и дубликаты.

    Последнее вхождение дубликата побеждает: так же ведёт себя shell, читающий
    файл окружения, и так же должен вести себя sync.
    """
    values = {}
    order = []
    duplicates = []

    for content, _ending in lines:
        key = key_of(content)

        if key is None:
            continue

        if key in values and key not in duplicates:
            duplicates.append(key)

        if key not in values:
            order.append(key)

        values[key] = value_of(content)

    return values, order, duplicates


def read_lines(path):
    return split_lines(read_text(path))


# --- Пересборка ------------------------------------------------------------

def replace_value(content, value):
    """Подставляет значение в строку ключа, сохраняя всё до первого `=`."""
    separator = content.find("=")
    return content[: separator + 1] + value


def rebuild(template_text, target_text):
    """Собирает новый реальный файл по шаблону и значениям реального файла.

    Возвращает (текст, добавлено, сохранено, лишних).
    """
    template_lines = split_lines(template_text)
    template_values, _template_order, _template_duplicates = collect(template_lines)
    target_values, target_order, _target_duplicates = collect(split_lines(target_text))

    newline = detect_newline(template_text)
    final_newline = template_text.endswith("\n")

    result = []
    added = 0
    preserved = 0

    for content, ending in template_lines:
        key = key_of(content)

        if key is None:
            # Комментарии и пустые строки переносятся дословно: номера строк в
            # шаблоне и в результате обязаны совпасть.
            result.append((content, ending))
            continue

        if key in target_values:
            preserved += 1
            value = target_values[key]
        else:
            added += 1
            value = template_values.get(key, value_of(content))

        result.append((replace_value(content, value), ending))

    # Лишние ключи реального файла не выбрасываются: владелец мог завести их
    # руками, и молчаливая потеря секрета была бы худшим из возможных исходов.
    extras = [key for key in target_order if key not in template_values]

    if extras:
        result.append(("", newline))
        result.append((EXTRAS_HEADER, newline))

        for key in extras:
            result.append(("%s=%s" % (key, target_values[key]), newline))

    return serialize(result, newline, final_newline), added, preserved, len(extras)


def serialize(lines, newline, final_newline):
    """Склеивает строки, сохраняя стиль окончаний и наличие финального перевода."""
    if not lines:
        return ""

    parts = []
    last = len(lines) - 1

    for index, (content, ending) in enumerate(lines):
        if index == last:
            parts.append(content + (newline if final_newline else ""))
        else:
            parts.append(content + (ending if ending else newline))

    return "".join(parts)


def copy_mode(source, destination):
    """Переносит права доступа, если файловая система это позволяет."""
    try:
        shutil.copymode(source, destination)
    except OSError:
        pass


# --- Проверка --------------------------------------------------------------

def selected(environment):
    if environment == "all":
        return list(ENVIRONMENT_ORDER)

    return [environment]


def command_check(root, environment):
    """Только читает.

    Код возврата относится к выбранной среде (или к обеим для `all`): 0 — файл
    в порядке, 1 — файл отсутствует, ключ потерян, есть дубликат или нет
    шаблона. Расхождение двух шаблонов печатается и влияет на код только в
    агрегирующем вызове `--env all`: обёртки для одной среды опрашивают её
    отдельно, и второй отчёт о шаблонах напечатался бы дважды.
    """
    status = 0

    for name in selected(environment):
        template_name, target_name = ENVIRONMENTS[name]
        template_path = os.path.join(root, template_name)
        target_path = os.path.join(root, target_name)

        if not os.path.isfile(template_path):
            print("%s: шаблон %s не найден" % (name, template_name))
            status = 1
            continue

        if not os.path.isfile(target_path):
            # Отсутствующий файл — это не «пока всё хорошо»: интерактивная
            # обёртка по ненулевому коду предложит создать его из шаблона.
            # check при этом остаётся только читающим и ничего не создаёт.
            print("%s: файла %s нет (создаётся только sync)" % (name, target_name))
            status = 1
            continue

        template_values, template_order, _ = collect(read_lines(template_path))
        target_values, target_order, duplicates = collect(read_lines(target_path))

        missing = [key for key in template_order if key not in target_values]
        extra = [key for key in target_order if key not in template_values]

        print("%s: %s" % (name, target_name))

        if missing:
            print("    нет ключей (%d): %s" % (len(missing), ", ".join(missing)))

        if extra:
            print("    лишние ключи (%d): %s" % (len(extra), ", ".join(extra)))

        if duplicates:
            print("    дубликаты ключей (%d): %s" % (len(duplicates), ", ".join(duplicates)))

        # Лишние ключи не считаются рассинхронизацией: sync их намеренно
        # сохраняет, и проверка сразу после успешного sync обязана быть зелёной.
        # А вот отсутствующий ключ и дубликат — это реальная проблема.
        if missing or duplicates:
            status = 1

        if not missing and not duplicates:
            if extra:
                print("    набор ключей полный; лишние сохранены sync")
            else:
                print("    в порядке (ключей %d)" % len(template_values))

    # Расхождение шаблонов — глобальная проблема обеих сред, а не приговор
    # конкретному файлу. Код `check --env <одна среда>` обязан отражать только
    # её файл: иначе обёртка предложила бы «пересобрать» исправный target из-за
    # чужого шаблона. Печатается оно только здесь, в агрегирующем вызове:
    # интерактивная обёртка опрашивает среды по одной, и отчёт о шаблонах иначе
    # дублировался бы.
    if environment == "all" and template_parity(root) != 0:
        status = 1

    return status


def template_parity(root):
    """Сверяет наборы ключей двух шаблонов и печатает расхождения.

    Шаблоны обязаны описывать один и тот же набор переменных: иначе среда,
    поднятая по одному из них, молча получит другой набор ключей.
    """
    available = {}

    for name in ENVIRONMENT_ORDER:
        template_name = ENVIRONMENTS[name][0]
        path = os.path.join(root, template_name)

        if not os.path.isfile(path):
            continue

        values, order, _ = collect(read_lines(path))
        available[name] = (template_name, values, order)

    if len(available) != 2:
        return 0

    dev_name, dev_values, dev_order = available["dev"]
    prod_name, prod_values, prod_order = available["prod"]

    only_dev = [key for key in dev_order if key not in prod_values]
    only_prod = [key for key in prod_order if key not in dev_values]

    print("шаблоны: %s и %s" % (dev_name, prod_name))

    if not only_dev and not only_prod:
        print("    наборы ключей совпадают (ключей %d)" % len(dev_values))
        return 0

    if only_dev:
        print("    только в %s (%d): %s" % (dev_name, len(only_dev), ", ".join(only_dev)))

    if only_prod:
        print("    только в %s (%d): %s" % (prod_name, len(only_prod), ", ".join(only_prod)))

    return 1


# --- Синхронизация ---------------------------------------------------------

def command_sync(root, environment, force):
    """Создаёт отсутствующие файлы и пересобирает существующие.

    Возвращает 0 при успехе, 1 при отсутствующем шаблоне и 2, если существующий
    файл не разрешено перезаписывать без --force.
    """
    plans = []

    # Сначала проверяются все среды: отказ на второй не должен оставить первую
    # уже перезаписанной.
    for name in selected(environment):
        template_name, target_name = ENVIRONMENTS[name]
        template_path = os.path.join(root, template_name)
        target_path = os.path.join(root, target_name)

        if not os.path.isfile(template_path):
            sys.stderr.write("    x %s: шаблон %s не найден\n" % (name, template_name))
            return 1

        exists = os.path.isfile(target_path)

        if exists and not force:
            sys.stderr.write(
                "    x %s: файл %s уже существует. Пересоберите его с --force\n"
                "      (сначала будет сделан %s.bak); без --force env-sync не трогает секреты.\n"
                % (name, target_name, target_name)
            )
            return 2

        plans.append((name, template_name, template_path, target_name, target_path, exists))

    for name, template_name, template_path, target_name, target_path, exists in plans:
        if not exists:
            # Путь создания: шаблон копируется дословно, без разбора.
            shutil.copyfile(template_path, target_path)
            copy_mode(template_path, target_path)
            print("%s: создан %s из %s" % (name, target_name, template_name))
            continue

        template_text = read_text(template_path)
        target_text = read_text(target_path)
        rebuilt, added, preserved, extra = rebuild(template_text, target_text)

        backup_path = target_path + ".bak"
        shutil.copyfile(target_path, backup_path)
        copy_mode(target_path, backup_path)

        temporary_path = target_path + ".tmp"

        with open(temporary_path, "w", encoding="utf-8", newline="") as handle:
            handle.write(rebuilt)

        copy_mode(target_path, temporary_path)
        os.replace(temporary_path, target_path)

        print("%s: %s пересобран из %s" % (name, target_name, template_name))
        print(
            "    добавлено ключей: %d, сохранено значений: %d, лишних ключей: %d."
            % (added, preserved, extra)
        )
        print("    резервная копия: %s" % os.path.basename(backup_path))

    return 0


# --- Самопроверка ----------------------------------------------------------

def expect(condition, message):
    if not condition:
        raise AssertionError(message)


def write_file(path, text):
    with open(path, "w", encoding="utf-8", newline="") as handle:
        handle.write(text)


def snapshot(root):
    """Снимок файлов каталога: имена, размеры и mtime — для проверки «не пишет»."""
    result = {}

    for directory, _directories, filenames in os.walk(root):
        for filename in filenames:
            path = os.path.join(directory, filename)
            stat = os.stat(path)
            result[os.path.relpath(path, root)] = (stat.st_size, stat.st_mtime_ns)

    return result


def run_selftest():
    import contextlib
    import io

    def invoke(argv):
        stdout_buffer = io.StringIO()
        stderr_buffer = io.StringIO()

        # stderr перехватывается вместе с stdout: отказ `sync` без --force —
        # штатный сценарий самопроверки, и его текст не должен протекать в
        # настоящий stderr, как и секреты, если они туда попадут.
        with contextlib.redirect_stdout(stdout_buffer), contextlib.redirect_stderr(stderr_buffer):
            code = main(argv)

        return code, stdout_buffer.getvalue() + stderr_buffer.getvalue()

    # --- Основной сценарий: LF, значения, дубликаты, лишние ключи ---------
    with tempfile.TemporaryDirectory(prefix="env-sync-selftest-") as root:
        template_name, target_name = ENVIRONMENTS["dev"]
        prod_template_name = ENVIRONMENTS["prod"][0]

        template_text = (
            "# Заголовок шаблона\n"
            "A=1\n"
            "\n"
            "# Комментарий\n"
            "B=2\n"
            "C=\n"
            'D="quoted value"\n'
            "E=template-default\n"
        )
        target_text = (
            "A=secret\n"
            "B=changed\n"
            "A=lastdup\n"
            "C=\n"
            'D="keep me"\n'
            "EXTRA=extra-value\n"
        )
        prod_template_text = "A=1\nB=2\nC=\nD=x\nE=y\n"

        write_file(os.path.join(root, template_name), template_text)
        write_file(os.path.join(root, prod_template_name), prod_template_text)
        write_file(os.path.join(root, target_name), target_text)

        backup_path = os.path.join(root, target_name + ".bak")

        code, output = invoke(["check", "--root", root, "--env", "dev"])
        expect(code == 1, "check до sync должен вернуть 1")
        expect("E" in output, "check не показал отсутствующий ключ E")
        expect("EXTRA" in output, "check не показал лишний ключ EXTRA")
        expect("A" in output, "check не показал дубликат A")
        expect("secret" not in output, "check напечатал значение")
        expect("extra-value" not in output, "check напечатал значение")

        before = snapshot(root)
        code, _output = invoke(["check", "--root", root, "--env", "dev"])
        expect(code == 1, "повторный check должен вернуть 1")
        expect(snapshot(root) == before, "check изменил файлы — он обязан только читать")

        before = snapshot(root)
        code, output = invoke(["sync", "--root", root, "--env", "dev"])
        expect(code == 2, "sync без --force должен вернуть 2")
        expect("--force" in output, "отказ sync без --force не попал в перехваченный вывод")
        expect("secret" not in output, "sync напечатал значение")
        expect("extra-value" not in output, "sync напечатал значение")
        expect(snapshot(root) == before, "sync без --force изменил файлы")

        code, output = invoke(["sync", "--root", root, "--env", "dev", "--force"])
        expect(code == 0, "sync --force должен вернуть 0")
        expect("secret" not in output, "sync напечатал значение")
        expect("extra-value" not in output, "sync напечатал значение")

        result = read_text(os.path.join(root, target_name))
        lines = [content for content, _ending in split_lines(result)]

        expect(len(lines) == 11, "пересборка потеряла или добавила строки: %d" % len(lines))
        expect(lines[0] == "# Заголовок шаблона", "потерян комментарий шаблона")
        expect(lines[1] == "A=lastdup", "дубликат должен разрешаться последним значением")
        expect(lines[2] == "", "потеряна пустая строка шаблона")
        expect(lines[3] == "# Комментарий", "потерян комментарий шаблона")
        expect(lines[4] == "B=changed", "значение B не сохранено")
        expect(lines[5] == "C=", "пустое значение C не сохранено")
        expect(lines[6] == 'D="keep me"', "значение D в кавычках не сохранено")
        expect(lines[7] == "E=template-default", "отсутствующий ключ E не заполнен шаблоном")
        expect(lines[8] == "", "нет пустой строки перед блоком лишних ключей")
        expect(lines[9] == EXTRAS_HEADER, "нет заголовка блока лишних ключей")
        expect(lines[10] == "EXTRA=extra-value", "лишний ключ EXTRA не сохранён")
        expect(result.endswith("\n"), "потерян завершающий перевод строки")
        expect("\r" not in result, "LF-файл получил CRLF")

        expect(os.path.isfile(backup_path), "не создан .bak")
        expect(read_text(backup_path) == target_text, ".bak не совпадает с исходным файлом")

        code, _output = invoke(["check", "--root", root, "--env", "dev"])
        expect(code == 0, "check после sync должен вернуть 0")

    # --- CRLF сохраняется --------------------------------------------------
    with tempfile.TemporaryDirectory(prefix="env-sync-selftest-crlf-") as root:
        template_name, target_name = ENVIRONMENTS["dev"]
        prod_template_name = ENVIRONMENTS["prod"][0]

        template_text = "# Шаблон\r\nA=1\r\nB=2\r\n"
        prod_template_text = "A=1\r\nB=2\r\n"
        target_text = "A=keep\r\nB=keep\r\n"

        write_file(os.path.join(root, template_name), template_text)
        write_file(os.path.join(root, prod_template_name), prod_template_text)
        write_file(os.path.join(root, target_name), target_text)

        code, _output = invoke(["sync", "--root", root, "--env", "dev", "--force"])
        expect(code == 0, "sync CRLF должен вернуть 0")

        result = read_text(os.path.join(root, target_name))
        expect(result.endswith("\r\n"), "CRLF-файл потерял завершающий перевод строки")
        expect("\n" not in result.replace("\r\n", ""), "в CRLF-файле появился одиночный LF")
        expect("A=keep\r\n" in result, "значение CRLF-файла не сохранено")

    # --- Создание отсутствующего файла без --force -------------------------
    with tempfile.TemporaryDirectory(prefix="env-sync-selftest-create-") as root:
        template_name, target_name = ENVIRONMENTS["dev"]
        prod_template_name = ENVIRONMENTS["prod"][0]

        template_text = "# Шаблон\nA=1\n"
        prod_template_text = "A=1\n"

        write_file(os.path.join(root, template_name), template_text)
        write_file(os.path.join(root, prod_template_name), prod_template_text)

        code, _output = invoke(["sync", "--root", root, "--env", "dev"])
        expect(code == 0, "создание файла без --force должно вернуть 0")
        expect(
            read_text(os.path.join(root, target_name)) == template_text,
            "созданный файл не совпадает с шаблоном",
        )

        code, _output = invoke(["check", "--root", root, "--env", "dev"])
        expect(code == 0, "check только что созданного файла должен вернуть 0")

    # --- Отсутствующий target: check даёт 1 и ничего не создаёт -----------
    with tempfile.TemporaryDirectory(prefix="env-sync-selftest-missing-") as root:
        template_name, target_name = ENVIRONMENTS["dev"]
        prod_template_name = ENVIRONMENTS["prod"][0]

        template_text = "# Шаблон\nA=1\n"
        write_file(os.path.join(root, template_name), template_text)
        write_file(os.path.join(root, prod_template_name), template_text)

        before = snapshot(root)
        code, output = invoke(["check", "--root", root, "--env", "dev"])

        expect(code == 1, "check отсутствующего файла должен вернуть 1")
        expect("нет" in output, "check не сообщил об отсутствующем файле")
        expect("A" not in output, "check разобрал несуществующий файл")
        expect(
            not os.path.isfile(os.path.join(root, target_name)),
            "check создал отсутствующий файл",
        )
        expect(snapshot(root) == before, "check изменил каталог")

    # --- BOM, export, дубликаты и значения с `=` --------------------------
    with tempfile.TemporaryDirectory(prefix="env-sync-selftest-bom-") as root:
        template_name, target_name = ENVIRONMENTS["dev"]
        prod_template_name = ENVIRONMENTS["prod"][0]

        template_text = (
            "# Заголовок шаблона\n"
            "A=1\n"
            "B=2\n"
            "C=\n"
            'D="q"\n'
            "E=template\n"
        )
        # Первая строка несёт BOM, вторая написана для `source` с export,
        # затем пустое значение, значение в кавычках, дубликат A и лишний ключ
        # со знаком `=` внутри значения.
        target_text = (
            "\ufeffA=bom-secret\n"
            "export B=exported\n"
            "C=\n"
            'D="quoted"\n'
            "A=dup-last\n"
            "EXTRA=v=with=eq\n"
        )

        write_file(os.path.join(root, template_name), template_text)
        write_file(os.path.join(root, prod_template_name), template_text)
        write_file(os.path.join(root, target_name), target_text)

        with open(os.path.join(root, target_name), "rb") as handle:
            original_bytes = handle.read()

        code, output = invoke(["sync", "--root", root, "--env", "dev", "--force"])
        expect(code == 0, "sync BOM/export должен вернуть 0")
        expect("bom-secret" not in output, "sync напечатал значение")
        expect("exported" not in output, "sync напечатал значение")

        result = read_text(os.path.join(root, target_name))
        lines = [content for content, _ending in split_lines(result)]

        expect(not result.startswith("\ufeff"), "пересобранный файл сохранил BOM")
        expect(lines[0] == "# Заголовок шаблона", "потерян комментарий шаблона")
        expect(lines[1] == "A=dup-last", "дубликат/BOM разрешены не последним значением")
        expect(lines[2] == "B=exported", "значение из `export KEY=` не сохранено")
        expect(lines[3] == "C=", "пустое значение не сохранено")
        expect(lines[4] == 'D="quoted"', "значение в кавычках не сохранено")
        expect(lines[5] == "E=template", "отсутствующий ключ не заполнен шаблоном")
        expect(lines[7] == EXTRAS_HEADER, "нет заголовка блока лишних ключей")
        expect(lines[8] == "EXTRA=v=with=eq", "лишний ключ с `=` потерян")
        expect(result.endswith("\n"), "потерян завершающий перевод строки")

        with open(os.path.join(root, target_name + ".bak"), "rb") as handle:
            backup_bytes = handle.read()

        expect(backup_bytes == original_bytes, ".bak не совпадает с исходным файлом")

        code, _output = invoke(["check", "--root", root, "--env", "dev"])
        expect(code == 0, "check после sync BOM/export должен вернуть 0")

    # --- Расхождение шаблонов ----------------------------------------------
    with tempfile.TemporaryDirectory(prefix="env-sync-selftest-parity-") as root:
        dev_template_name, dev_target_name = ENVIRONMENTS["dev"]
        prod_template_name, prod_target_name = ENVIRONMENTS["prod"]

        write_file(os.path.join(root, dev_template_name), "A=1\nB=2\n")
        write_file(os.path.join(root, prod_template_name), "A=1\nC=3\n")
        # Оба реальных файла полностью соответствуют своим шаблонам: расхождение
        # шаблонов не должно превращаться в «этот файл сломан».
        write_file(os.path.join(root, dev_target_name), "A=dev-secret\nB=dev-secret\n")
        write_file(os.path.join(root, prod_target_name), "A=prod-secret\nC=prod-secret\n")

        code, output = invoke(["check", "--root", root, "--env", "dev"])
        expect(code == 0, "расхождение шаблонов не должно ломать check одной среды")
        expect(
            "шаблоны:" not in output,
            "check одной среды не должен печатать расхождение шаблонов",
        )
        expect("dev-secret" not in output, "check напечатал значение")

        code, output = invoke(["check", "--root", root, "--env", "all"])
        expect(code == 1, "расхождение шаблонов должно давать код 1 для all")
        expect("B" in output, "не показан ключ, которого нет в боевом шаблоне")
        expect("C" in output, "не показан ключ, которого нет в dev-шаблоне")
        expect("prod-secret" not in output, "check напечатал значение")
        expect(
            output.count("шаблоны:") == 1,
            "расхождение шаблонов напечатано не один раз",
        )


# --- Точка входа -----------------------------------------------------------

def main(argv=None):
    parser = argparse.ArgumentParser(
        description="Сверка и пересборка файлов окружения MARS по шаблонам.",
    )
    parser.add_argument(
        "command",
        nargs="?",
        default="check",
        choices=("check", "sync"),
        help="check (по умолчанию) — только проверить, sync — создать или пересобрать",
    )
    parser.add_argument("--root", default=".", help="корень репозитория")
    parser.add_argument(
        "--env",
        choices=("dev", "prod", "all"),
        default="all",
        help="среда: dev, prod или all",
    )
    parser.add_argument(
        "--force",
        action="store_true",
        help="разрешить пересборку существующего файла",
    )
    parser.add_argument(
        "--selftest",
        action="store_true",
        help="прогнать самопроверку без файлов репозитория",
    )

    arguments = parser.parse_args(argv)

    if arguments.selftest:
        run_selftest()
        print("env_sync selftest: OK")
        return 0

    root = os.path.abspath(arguments.root)

    if not os.path.isdir(root):
        sys.stderr.write("    x Корень репозитория не найден: %s\n" % arguments.root)
        return 2

    if arguments.command == "check":
        return command_check(root, arguments.env)

    return command_sync(root, arguments.env, arguments.force)


if __name__ == "__main__":
    sys.exit(main())
