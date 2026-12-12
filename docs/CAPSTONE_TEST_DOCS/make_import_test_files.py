#!/usr/bin/env python3
"""Generates the student-import test workbooks (.xlsx) from import_test_cases.yaml.

The YAML file is the source that is committed; the workbooks are build output and are never committed (no binary
Excel files in the repository, see README.md). Each file has a valid `base` row and every row lists only the fields it
changes, plus the expected preview result.

Needs PyYAML and openpyxl (pip install pyyaml openpyxl).

Usage:
  python3 docs/CAPSTONE_TEST_DOCS/make_import_test_files.py            # writes docs/CAPSTONE_TEST_DOCS/out/*.xlsx
  python3 docs/CAPSTONE_TEST_DOCS/make_import_test_files.py --out DIR  # writes the workbooks to DIR
"""
import argparse
from pathlib import Path

import yaml
from openpyxl import Workbook
from openpyxl.styles import Font

HERE = Path(__file__).resolve().parent
SOURCE = HERE / "import_test_cases.yaml"


def load_cases(path: Path = SOURCE) -> dict:
    with path.open(encoding="utf-8") as f:
        return yaml.safe_load(f)


def merged_rows(file_spec: dict) -> list[dict]:
    """The rows of one file, each the file's base row with the row's own fields on top."""
    base = file_spec.get("base") or {}
    return [{**base, **row} for row in file_spec["rows"]]


def describe(expect) -> str:
    if expect == "valid":
        return "valid"
    if expect.get("age_warning"):
        return "valid, its age warning must be acknowledged"
    if expect.get("duplicate"):
        return "duplicate code"
    return "errors: " + " | ".join(expect["errors"])


def write_workbook(file_spec: dict, columns: list[dict], out_dir: Path) -> Path:
    wb = Workbook()
    ws = wb.active
    ws.title = "DanhSachHocSinh"
    ws.append([c["header"] for c in columns])
    for cell in ws[1]:
        cell.font = Font(bold=True)
    for row in merged_rows(file_spec):
        # Every value is written as text, as typed: codes and phone numbers keep their leading zeros
        ws.append([str(row.get(c["key"], "") or "") for c in columns])
    for col in ws.iter_cols(min_row=1, max_row=ws.max_row):
        for cell in col:
            cell.number_format = "@"
        ws.column_dimensions[col[0].column_letter].width = max(len(str(c.value or "")) for c in col) + 4
    path = out_dir / f"{file_spec['name']}.xlsx"
    wb.save(path)
    return path


def main() -> None:
    parser = argparse.ArgumentParser(description=__doc__.splitlines()[0])
    parser.add_argument("--out", type=Path, default=HERE / "out", help="output folder (default: out/ next to this script)")
    args = parser.parse_args()

    cases = load_cases()
    args.out.mkdir(parents=True, exist_ok=True)
    for file_spec in cases["files"]:
        path = write_workbook(file_spec, cases["columns"], args.out)
        print(f"{path}  - {file_spec['purpose']}")
        for i, row in enumerate(merged_rows(file_spec), start=2):
            note = f"  ({row['note']})" if row.get("note") else ""
            print(f"    row {i} {row.get('code', '')}: {describe(row['expect'])}{note}")


if __name__ == "__main__":
    main()
