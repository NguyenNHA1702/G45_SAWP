#!/usr/bin/env python3
"""Change the use case ids of text files from the old numbers to the new ones (uc_id_map.tsv), in one pass.

    python3 convert_uc_ids.py --check FILE…     show every line that would change; writes nothing
    python3 convert_uc_ids.py --write FILE…     change the files

Never convert a file twice: UC-06 (old) becomes UC-07, and a second run would make it UC-08. The script writes each converted file
into converted_files.tsv next to it and refuses that file the next time. A file written after 14/12/2026 may have the new ids
already: read the README first.

It works on text (code, Markdown, TSV). For .docx and .xlsx use the map in the tool that builds them."""
import datetime
import re
import sys
from pathlib import Path

HERE = Path(__file__).resolve().parent
MAP_FILE = HERE / 'uc_id_map.tsv'
LOG_FILE = HERE / 'converted_files.tsv'
# The root of this repository: the log names each file by its path from here, so it is the same on every computer.
REPOSITORY_ROOT = HERE.parent.parent
NO_NEW_ID = '-'

# An id. Matches UC-06, UC06, UC_06, uc-06 and UC 06; does not match UC-101, GUC-06 or UC-ID.
USE_CASE_ID = re.compile(r'(?<![A-Za-z0-9])(UC|uc)([-_ ]?)(\d{2})(?!\d)')


def read_map():
    """{old number: new number, or None for a retired use case}"""
    numbers = {}
    for line in MAP_FILE.read_text(encoding='utf-8').splitlines()[1:]:
        old_id, new_id = line.split('\t')[:2]
        numbers[old_id[3:]] = None if new_id == NO_NEW_ID else new_id[3:]
    return numbers


def convert(text, numbers):
    """(new text, retired or unknown ids found). Those ids stay as they are: a person decides what the sentence should say."""
    left = []

    def change(match):
        new_number = numbers.get(match.group(3))
        if new_number is None:
            left.append(match.group(0))
            return match.group(0)
        return match.group(1) + match.group(2) + new_number

    return USE_CASE_ID.sub(change, text), left


def path_in_repository(file):
    """The file's path from the repository root with forward slashes, e.g. docs/import-spec.md."""
    return file.relative_to(REPOSITORY_ROOT).as_posix()


def converted_files():
    if not LOG_FILE.exists():
        return set()
    lines = LOG_FILE.read_text(encoding='utf-8').splitlines()[1:]
    return {line.split('\t')[1] for line in lines}


def main():
    if len(sys.argv) < 3 or sys.argv[1] not in ('--check', '--write'):
        raise SystemExit(__doc__)
    numbers = read_map()
    done = converted_files()
    for name in sys.argv[2:]:
        file = Path(name).resolve()
        if path_in_repository(file) in done:
            print(f'SKIPPED  {name}: converted before (converted_files.tsv)')
            continue
        old_text = file.read_text(encoding='utf-8')
        new_text, left = convert(old_text, numbers)
        changed = 0
        for old_line, new_line in zip(old_text.splitlines(), new_text.splitlines()):
            if old_line != new_line:
                changed += 1
                if sys.argv[1] == '--check':
                    print(f'- {old_line.strip()[:160]}\n+ {new_line.strip()[:160]}')
        print(f'{"CHECKED" if sys.argv[1] == "--check" else "WRITTEN"}  {name}: {changed} lines')
        if left:
            print(f'  BY HAND: no new id for {", ".join(sorted(set(left)))}')
        if sys.argv[1] == '--write' and changed:
            file.write_text(new_text, encoding='utf-8')
            if not LOG_FILE.exists():
                LOG_FILE.write_text('date\tfile\tlines\n', encoding='utf-8')
            with LOG_FILE.open('a', encoding='utf-8') as log:
                log.write(f'{datetime.datetime.now():%Y-%m-%d %H:%M}\t{path_in_repository(file)}\t{changed}\n')


if __name__ == '__main__':
    main()
