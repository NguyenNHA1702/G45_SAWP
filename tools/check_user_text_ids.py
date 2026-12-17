#!/usr/bin/env python3
"""Finds requirement ids in the texts the user sees, in the C# and TypeScript source code (comments are skipped).

AGENTS.md: no use case, rule, decision or message id ("UC-21", "BR-61", "OVR-23", "MSG99") in a text the user sees:
UI labels, toasts, dialogs, API error messages, import result texts and generated files. Name the rule in a code
comment instead.

The app shows every text exactly as it is: nothing removes such ids at run time, because texts typed by users (a
contact note "BR-01") may hold the same patterns and must never be changed. So the slips are found here, in the source,
before a user sees them.

How it reads the source: each language's own compiler parses the files, so comments, strings over several lines,
interpolated strings and JSX text are read exactly as the compiler sees them:
  - C#: tools/UserTextReader (a small console program on Roslyn, the C# compiler), built on first use;
  - TypeScript: tools/user_text_reader.cjs (Node, with the TypeScript compiler of sawp-frontend/node_modules).
Each reader prints the texts it finds; this script chooses the files and applies the id rules below.

What is checked:
  - SAWP.Backend: string literals and interpolated strings of every .cs file (not tests, migrations or build output).
    In SystemMessages.cs only the text of each message (its fourth argument).
  - sawp-frontend/src: string literals, template literals and the on-screen text between JSX tags of every .ts and
    .tsx file. In constants/messages.ts only the "content" of each message.
What is not a finding:
  - comments; attributes ([Route("…")]); calls to the server log or the browser console; module names of imports;
    string types (type Mode = "new");
  - a literal that is only a code, e.g. "MSG48" or 'BR-61' used as a key;
  - filled-in parts of a text: "{studentName}", "${user.email}", $"{SystemMessages.MSG23.Content}".

Needs: the .NET SDK (dotnet) and Node, as for the app itself, and "npm install" done in sawp-frontend.

Usage (from the folder "code"):
  python3 tools/check_user_text_ids.py          prints each finding as file:line, the id and the text
Exit code 0 when nothing is found, 1 when something is found, 2 when a reader could not run.
"""

import json
import os
import re
import subprocess
import sys

# A requirement id: one of the id prefixes of the SRS and our decisions, a hyphen or underscore, then digits.
# Matches: "UC-21", "BR-61", "OVR-23", "WFL-3", "GAP-03", "SRS-1", "TC_CTB_17". Not: "HS2026048", "1A", "BR" alone.
PREFIXED_REQUIREMENT_ID = re.compile(r'\b(?:UC|BR|OVR|WFL|GAP|SRS|TC)[-_]\d+')

# A message id: "MSG" and digits as a word. Matches: "MSG99", "MSG139". Not: "MSG" alone, "SMSG1".
MESSAGE_ID = re.compile(r'\bMSG\d+\b')



# A filled-in part of a text, removed before the check: "{studentName}", "${user.email}",
# "{SystemMessages.MSG23.Content}". It is a placeholder or code, not words the user reads.
FILLED_IN_PART = re.compile(r'\$?\{[^{}]*\}')

# Two letters in a row. A literal without them once its ids are taken out is a code ("MSG48"), not a text.
TWO_LETTERS = re.compile(r'[^\W\d_]{2}')



# Folders that hold no source we write: build output, packages, generated migrations and tests
SKIPPED_FOLDERS = {'bin', 'obj', 'node_modules', 'dist', 'Migrations', 'Tests', '.git'}


def requirement_id_in(text):
    """The first requirement id in the text, or None."""
    prefixed = PREFIXED_REQUIREMENT_ID.search(text)
    if prefixed is not None:
        return prefixed.group(0)
    message = MESSAGE_ID.search(text)
    if message is not None:
        return message.group(0)
    return None


def is_only_a_code(text):
    """True for a literal that holds no words once its ids are taken out, e.g. "MSG48" or 'BR-61'."""
    without_ids = MESSAGE_ID.sub('', PREFIXED_REQUIREMENT_ID.sub('', text))
    return TWO_LETTERS.search(without_ids) is None


def source_files(folder, extensions):
    """Every file with one of the extensions under the folder, outside the skipped folders."""
    for base, folders, files in os.walk(folder):
        folders[:] = [name for name in folders if name not in SKIPPED_FOLDERS]
        for name in sorted(files):
            if name.endswith('.d.ts') or name.endswith('.test.ts') or name.endswith('.spec.ts'):
                continue
            if name.endswith(extensions):
                yield os.path.join(base, name)

# The C# reader's project and the TypeScript reader, next to this script.
TOOLS_FOLDER = os.path.dirname(os.path.abspath(__file__))
CSHARP_READER_PROJECT = os.path.join(TOOLS_FOLDER, 'UserTextReader', 'UserTextReader.csproj')
TYPESCRIPT_READER = os.path.join(TOOLS_FOLDER, 'user_text_reader.cjs')


def texts_from_reader(command, paths):
    """Runs a reader with the file paths on its input; returns its (file, line, text) records."""
    try:
        finished = subprocess.run(command, input='\n'.join(paths) + '\n', capture_output=True, text=True,
                                  encoding='utf-8')
    except FileNotFoundError as error:
        print(f'Cannot run {command[0]}: {error}', file=sys.stderr)
        sys.exit(2)
    if finished.returncode != 0:
        print(f'The reader {" ".join(command)} failed:\n{finished.stdout[-2000:]}{finished.stderr[-2000:]}',
              file=sys.stderr)
        sys.exit(2)
    records = []
    for line in finished.stdout.splitlines():
        if line.strip() == '':
            continue
        record = json.loads(line)
        records.append((record['file'], record['line'], record['text']))
    return records


def csharp_texts(paths):
    """The texts of the C# files, read by the Roslyn reader (dotnet run builds it on first use)."""
    command = ['dotnet', 'run', '--project', CSHARP_READER_PROJECT, '--configuration', 'Release', '--verbosity',
               'quiet']
    return texts_from_reader(command, paths)


def typescript_texts(paths):
    """The texts of the TypeScript files, read by the TypeScript compiler."""
    return texts_from_reader(['node', TYPESCRIPT_READER], paths)


def main():
    code_folder = os.path.dirname(TOOLS_FOLDER)
    backend = os.path.join(code_folder, 'SAWP.Backend')
    frontend = os.path.join(code_folder, 'sawp-frontend', 'src')
    csharp_paths = list(source_files(backend, ('.cs',)))
    typescript_paths = list(source_files(frontend, ('.ts', '.tsx')))
    records = csharp_texts(csharp_paths) + typescript_texts(typescript_paths)

    count = 0
    for path, number, text in records:
        words = FILLED_IN_PART.sub('', text)
        found_id = requirement_id_in(words)
        if found_id is None or is_only_a_code(words):
            continue
        one_line = ' '.join(text.split())
        print(f'{os.path.relpath(path, code_folder)}:{number}: {found_id} in {one_line[:200]}')
        count += 1

    file_count = len(csharp_paths) + len(typescript_paths)
    print(f'{count} text(s) with a requirement id in {file_count} source files.', file=sys.stderr)
    return 1 if count > 0 else 0


if __name__ == '__main__':
    sys.exit(main())
