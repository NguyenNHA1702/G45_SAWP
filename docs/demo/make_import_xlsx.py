#!/usr/bin/env python3
"""Creates Excel files for testing the imports: students (new and update), classes of a Draft year, staff accounts.

The script signs in as Office Staff (and as System Administrator for the class and staff files), reads the data of the
running API and prepares rows that fit it:
  - student import: student codes that are free (new students) or that exist (updates), real guardians for the sibling
    cases;
  - class import: the Draft school year, active students placed in the grade that fits their age, active Teachers as
    homeroom teachers;
  - staff import: emails and staff codes that are free, and the ones that are taken, for the duplicate cases.
It only reads: nothing is created or changed, not even with --check, which uses the import previews only.

Files are named <type>_<timestamp>.xlsx, e.g. new-ok_2026-12-13_13-30-05.xlsx. The first sheets are the import file
(one sheet; two, "Lop" and "HocSinh", for the class import). The last sheet, "Expected", says what each row should give
and what the whole file should give; the imports do not read it.

Usage (from the repository root; needs Python 3 with openpyxl, docs/dependencies.md):
  python3 docs/demo/make_import_xlsx.py --list                 the types and what they test
  python3 docs/demo/make_import_xlsx.py                        every type
  python3 docs/demo/make_import_xlsx.py new-ok class-ok        only these types
  python3 docs/demo/make_import_xlsx.py --rows 20 new-ok       20 rows (class-ok: students per class)
  python3 docs/demo/make_import_xlsx.py --check                also send each file to the import preview and
                                                               compare the result with the "Expected" sheet

Settings (environment): SAWP_API (default http://localhost:5299), SAWP_OFFICE_EMAIL, SAWP_ADMIN_EMAIL, SAWP_PASSWORD
(default: the seeded Office Staff and System Administrator accounts of the development database).
"""
import argparse
import json
import os
import re
import sys
import urllib.error
import urllib.parse
import socket
import urllib.request
import uuid
from datetime import datetime
from pathlib import Path

from openpyxl import Workbook
from openpyxl.styles import Font

API = os.environ.get("SAWP_API", "http://localhost:5299")
OFFICE_EMAIL = os.environ.get("SAWP_OFFICE_EMAIL", "giaovu@sawp.edu.vn")
ADMIN_EMAIL = os.environ.get("SAWP_ADMIN_EMAIL", "admin@sawp.edu.vn")
PASSWORD = os.environ.get("SAWP_PASSWORD", "Password@123")  # the seeded development password (demo-data.yaml)

# docs/demo/output is ignored by git
DEFAULT_OUTPUT = Path(__file__).resolve().parent / "output" / "import_files"

XLSX_TYPE = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet"
STUDENTS_PER_REQUEST = 1000
# The user list of the Administrator returns at most 100 users per page
USERS_PER_REQUEST = 100
DEFAULT_ROWS = 5

# The phone numbers of the demo data (students.pools.phones in demo-data.yaml). They belong to the team: a demo opens calls
# and Zalo chats from the imported numbers, so a made-up number could reach a stranger.
DEMO_PHONES = ["0965481905", "0363263505", "0325708358", "0973660589"]

# The three imports
STUDENT_IMPORT = "student"
CLASS_IMPORT = "class"
STAFF_IMPORT = "staff"

# The columns of the app's template, in order (StudentImporter.TemplateColumns)
HEADERS = [
    "Mã học sinh (*)",
    "Họ và tên (*)",
    "Ngày sinh (dd/MM/yyyy) (*)",
    "Giới tính (Nam/Nữ) (*)",
    "Họ tên phụ huynh (*)",
    "SĐT phụ huynh (10 số) (SĐT hoặc Email *)",
    "Quan hệ (Bố/Mẹ/Người giám hộ) (*)",
    "Email phụ huynh (SĐT hoặc Email *)",
    "Địa chỉ thường trú (học sinh và phụ huynh) (*)",
]
# The keys of a row, in the order of HEADERS
FIELDS = ["code", "name", "birth_date", "gender", "guardian_name", "phone", "relationship", "email", "address"]

MODE_NEW = "New"
MODE_UPDATE = "Update"

# What a row should give in the preview
OK = "OK"
WARNING = "Warning"
ERROR = "Error"

STUDENT_NAMES = ["Nguyễn Minh An", "Trần Gia Bảo", "Lê Ngọc Chi", "Phạm Đức Duy", "Hoàng Thu Hà", "Vũ Khánh Linh",
                 "Đặng Hải Nam", "Bùi Quỳnh Như", "Đỗ Thanh Sơn", "Ngô Bảo Trâm"]
STUDENT_GENDERS = ["Nam", "Nam", "Nữ", "Nam", "Nữ", "Nữ", "Nam", "Nữ", "Nam", "Nữ"]
GUARDIAN_NAMES = ["Nguyễn Văn Hùng", "Trần Thị Mai", "Lê Quốc Việt", "Phạm Thu Hương", "Hoàng Minh Tuấn",
                  "Vũ Thị Lan", "Đặng Văn Long", "Bùi Ngọc Ánh", "Đỗ Văn Thắng", "Ngô Thị Hạnh"]
GUARDIAN_RELATIONSHIPS = ["Bố", "Mẹ", "Bố", "Mẹ", "Bố", "Mẹ", "Bố", "Mẹ", "Bố", "Mẹ"]


class CannotPrepare(Exception):
    """The database has no data that fits a file type; the text says what is missing."""


# ---------------------------------------------------------------------------------------------------------------------
# API
# ---------------------------------------------------------------------------------------------------------------------

def ipv4_address_url(url):
    """The URL with its host name replaced by the host's IPv4 address: "http://localhost:5299" -> "http://127.0.0.1:5299".
    "localhost" can resolve to ::1 first, which an API listening on IPv4 only does not answer."""
    parts = urllib.parse.urlsplit(url)
    if parts.hostname is None:
        return url
    port = parts.port
    if port is None:
        port = 443 if parts.scheme == "https" else 80
    addresses = socket.getaddrinfo(parts.hostname, port, socket.AF_INET, socket.SOCK_STREAM)
    return urllib.parse.urlunsplit((parts.scheme, f"{addresses[0][4][0]}:{port}", parts.path, parts.query, parts.fragment))


# The API runs on this computer: connect directly, never through the shell's HTTP_PROXY / HTTPS_PROXY / ALL_PROXY
DIRECT_OPENER = urllib.request.build_opener(urllib.request.ProxyHandler({}))


class Api:
    def __init__(self):
        self.token = None
        self.base = ipv4_address_url(API)

    def send(self, method, path, body=None, content_type=None):
        """Sends a request and returns (HTTP status, JSON answer). A refused request is an answer too, not an error."""
        request = urllib.request.Request(self.base + path, data=body, method=method)
        if content_type is not None:
            request.add_header("Content-Type", content_type)
        if self.token is not None:
            request.add_header("Authorization", "Bearer " + self.token)
        try:
            with DIRECT_OPENER.open(request, timeout=60) as response:
                return response.status, json.loads(response.read())
        except urllib.error.HTTPError as error:
            text = error.read().decode("utf-8", "replace")
            try:
                return error.code, json.loads(text)
            except ValueError:
                return error.code, {"message": text[:200]}
        except urllib.error.URLError as error:
            sys.exit(f"Cannot reach the API at {API}: {error.reason}. Start it, or set SAWP_API.")

    def sign_in(self, email):
        body = json.dumps({"email": email, "password": PASSWORD}).encode("utf-8")
        status, answer = self.send("POST", "/api/Auth/login", body, "application/json")
        data = answer.get("data") or {}
        self.token = answer.get("token") or data.get("token")
        if self.token is None:
            sys.exit(f"Sign-in as {email} failed ({status}): {answer.get('message')}")

    def read(self, path, what):
        """The data of a GET request; stops the script when it is refused."""
        status, answer = self.send("GET", path)
        if status != 200:
            sys.exit(f"Reading {what} failed ({status}): {answer.get('message')}")
        return answer["data"]

    def all_students(self):
        """Every student with its guardians, sorted by student code."""
        students_by_id = {}
        page = 1
        while True:
            query = urllib.parse.urlencode({"pageIndex": page, "pageSize": STUDENTS_PER_REQUEST})
            items = self.read(f"/api/students?{query}", "the students")["items"]
            for student in items:
                students_by_id[student["id"]] = student
            if len(items) < STUDENTS_PER_REQUEST:
                break
            page += 1
        return sorted(students_by_id.values(), key=lambda student: student["studentCode"])

    def all_users(self):
        """Every account (Administrator only), staff and Parents, with its status, roles and staff code."""
        users = []
        page = 1
        while True:
            query = urllib.parse.urlencode({"pageIndex": page, "pageSize": USERS_PER_REQUEST})
            data = self.read(f"/api/admin/users?{query}", "the accounts")
            users.extend(data["items"])
            if page >= data["totalPages"]:
                break
            page += 1
        return users

    def upload(self, path, file_path, fields=None):
        """Uploads a file (and form fields) to an import preview, which saves nothing."""
        boundary = uuid.uuid4().hex
        start = ""
        for name, value in (fields or {}).items():
            start += f"--{boundary}\r\nContent-Disposition: form-data; name=\"{name}\"\r\n\r\n{value}\r\n"
        start += (
            f"--{boundary}\r\n"
            f'Content-Disposition: form-data; name="file"; filename="{file_path.name}"\r\n'
            f"Content-Type: {XLSX_TYPE if file_path.suffix == '.xlsx' else 'text/csv'}\r\n\r\n"
        )
        end = f"\r\n--{boundary}--\r\n"
        body = start.encode("utf-8") + file_path.read_bytes() + end.encode("utf-8")
        return self.send("POST", path, body, f"multipart/form-data; boundary={boundary}")


# ---------------------------------------------------------------------------------------------------------------------
# Preparing rows
# ---------------------------------------------------------------------------------------------------------------------

def primary_guardian(student):
    for guardian in student["guardians"]:
        if guardian["isPrimaryContact"]:
            return guardian
    return None


class Data:
    """The students in SAWP, and the values that new rows may use."""

    def __init__(self, students, now, row_count):
        self.students = students
        self.now = now
        self.row_count = row_count
        self.run = now.strftime("%y%m%d%H%M%S")
        self.used_codes = {student["studentCode"].upper() for student in students}
        self.next_code = 1
        self.next_guardian = 1
        # The school years and accounts, read only when a class or staff file is made (SchoolData)
        self.school = None

        # The students of each primary guardian: two or more are siblings who share one guardian record
        self.students_by_guardian = {}
        for student in students:
            guardian = primary_guardian(student)
            if guardian is not None:
                self.students_by_guardian.setdefault(guardian["guardianId"], []).append(student)

    def new_code(self):
        """A student code that is not in SAWP and was not given to another row of this run."""
        while True:
            code = f"HS{self.run}{self.next_code:03d}"
            self.next_code += 1
            if code not in self.used_codes:
                self.used_codes.add(code)
                return code

    def new_phone(self, *other_than):
        """One of the demo phone numbers, in turn; never one of `other_than` (e.g. the number stored now)."""
        allowed = [phone for phone in DEMO_PHONES if phone not in other_than]
        return allowed[self.next_guardian % len(allowed)]

    def new_row(self):
        """A complete, valid row: a new student with a new guardian."""
        number = self.next_guardian
        self.next_guardian += 1
        pick = (number - 1) % len(STUDENT_NAMES)
        # 7 to 9 years old in the current year, so the age is standard whichever year the school year started
        birth_year = self.now.year - 7 - number % 3
        return {
            "code": self.new_code(),
            "name": STUDENT_NAMES[pick],
            "birth_date": f"{number % 28 + 1:02d}/{number % 12 + 1:02d}/{birth_year}",
            "gender": STUDENT_GENDERS[pick],
            "guardian_name": GUARDIAN_NAMES[pick],
            "phone": self.new_phone(),
            "relationship": GUARDIAN_RELATIONSHIPS[pick],
            "email": f"ph.{self.run}.{number}@example.com",
            "address": f"Số {number} Phố Huế, Hai Bà Trưng, Hà Nội",
        }

    def new_sibling_of(self, row):
        """A new student with the same guardian as another row."""
        sibling = self.new_row()
        for field in ("guardian_name", "phone", "relationship", "email", "address"):
            sibling[field] = row[field]
        return sibling

    def students_with_own_guardian(self, count):
        """Students whose primary guardian has no other student, so that updating one row changes one family."""
        found = []
        for students in self.students_by_guardian.values():
            if len(students) == 1:
                found.append(students[0])
        if len(found) < count:
            raise CannotPrepare(f"needs {count} students whose guardian has no other student; SAWP has {len(found)}")
        return found[:count]

    def stored_siblings(self):
        """Two students in SAWP who share their primary guardian."""
        for students in self.students_by_guardian.values():
            if len(students) >= 2:
                return students[0], students[1]
        raise CannotPrepare("needs two students who share a primary guardian; import a new-sibling-ok file first")

    def student_with_guardian_email(self, with_account=None):
        """A student whose primary guardian has an email no other guardian uses; optionally with / without an account."""
        guardian_ids_by_email = {}
        for student in self.students:
            for guardian in student["guardians"]:
                email = (guardian["email"] or "").lower()
                guardian_ids_by_email.setdefault(email, set()).add(guardian["guardianId"])
        for student in self.students:
            guardian = primary_guardian(student)
            if guardian is None or not guardian["email"]:
                continue
            if len(guardian_ids_by_email[guardian["email"].lower()]) > 1:
                continue
            has_account = guardian["userId"] is not None
            if with_account is None or with_account == has_account:
                return student
        raise CannotPrepare(f"needs a student whose primary guardian has an email (account: {with_account})")


def update_row(student, **cells):
    """A row of an update file: the code and only the cells that change. An empty cell means "no change"."""
    row = {field: "" for field in FIELDS}
    row["code"] = student["studentCode"]
    row.update(cells)
    return row


def changed(row, **cells):
    """A copy of a row with some cells replaced."""
    copy = dict(row)
    copy.update(cells)
    return copy


def expect(row, result, text="", note=""):
    """A row with what it should give: the result, a part of the message it should show, and what the row tests."""
    return {"row": row, "result": result, "text": text, "note": note}


# ---------------------------------------------------------------------------------------------------------------------
# File types: each function returns the rows with what they should give
# ---------------------------------------------------------------------------------------------------------------------

def new_ok(data):
    """New students, each with a new guardian: every row is valid."""
    return [expect(data.new_row(), OK, note="new student, new guardian") for _ in range(data.row_count)]


def new_invalid(data):
    """One row per error of a new student: the file is refused."""
    if len(data.students) == 0:
        raise CannotPrepare("needs a student in SAWP for the row with an existing code")
    existing_code = data.students[0]["studentCode"]
    next_year = data.now.year + 1
    twice = data.new_row()
    return [
        expect(data.new_row(), OK, note="valid row: still not saved, because the other rows are refused"),
        expect(changed(data.new_row(), code=""), ERROR, "Thiếu mã học sinh", "no student code"),
        expect(changed(data.new_row(), code="ABC 01"), ERROR, "không hợp lệ", "student code in a wrong format"),
        expect(changed(data.new_row(), code=existing_code), ERROR, "đã tồn tại", "student code already in SAWP"),
        expect(twice, OK, note="first of two rows with one code"),
        expect(changed(data.new_row(), code=twice["code"]), ERROR, "trùng lặp", "second row with the same code"),
        expect(changed(data.new_row(), name="An"), ERROR, "", "student name of one word"),
        expect(changed(data.new_row(), birth_date="2019-03-01"), ERROR, "dd/MM/yyyy", "date in another format"),
        expect(changed(data.new_row(), birth_date=f"01/03/{next_year}"), ERROR, "", "date of birth in the future"),
        expect(changed(data.new_row(), gender="Khác"), ERROR, "Giới tính", "gender other than Nam / Nữ"),
        expect(changed(data.new_row(), guardian_name=""), ERROR, "phụ huynh", "no guardian name"),
        expect(changed(data.new_row(), phone="12345"), ERROR, "SĐT", "phone that is not 10 digits from 0"),
        expect(changed(data.new_row(), phone="", email=""), ERROR, "cần ít nhất một", "neither phone nor email"),
        expect(changed(data.new_row(), email="khong-phai-email"), ERROR, "Email", "email in a wrong format"),
        expect(changed(data.new_row(), relationship="Ông"), ERROR, "Quan hệ", "relationship not in the list"),
        expect(changed(data.new_row(), address=""), ERROR, "địa chỉ", "no address"),
    ]


def new_warning(data):
    """New students with a warning: an unusual age."""
    old_enough_to_warn = f"01/03/{data.now.year - 14}"
    return [
        expect(data.new_row(), OK, note="valid row without a warning"),
        expect(changed(data.new_row(), birth_date=old_enough_to_warn), WARNING, "", "older than 10: needs the tick"),
    ]


def new_row_with_stored_guardian(data, guardian):
    """A new student with the data of a guardian record that is already in SAWP."""
    row = changed(data.new_row(), guardian_name=guardian["fullName"], email=guardian["email"])
    # A stored Bố or Mẹ stays Bố or Mẹ: the other one would be refused (OVR-75)
    stored_relationship = relationship_of(guardian)
    if stored_relationship in RELATIONSHIP_WORDS:
        row["relationship"] = RELATIONSHIP_WORDS[stored_relationship]
    if guardian["phoneNumber"]:
        row["phone"] = guardian["phoneNumber"]
    if guardian["address"]:
        row["address"] = guardian["address"]
    return row


def new_reuse_guardian(data):
    """A new student whose guardian is already in SAWP, with the same data: the stored record is reused."""
    student = data.student_with_guardian_email()
    row = new_row_with_stored_guardian(data, primary_guardian(student))
    return [expect(row, OK, note=f"reuses the guardian of {student['studentCode']}")]


def new_guardian_conflict(data):
    """The email of a stored guardian with another name, phone or address: the file is refused."""
    guardian = primary_guardian(data.student_with_guardian_email())
    stored = f"stored guardian {guardian['fullName']}"
    rows = [expect(data.new_row(), OK, note="valid row: still not saved")]
    # These rows share one email, so each of them also shows that it contradicts the other rows
    rows.append(expect(changed(new_row_with_stored_guardian(data, guardian), guardian_name="Lý Thị Khác Tên"), ERROR,
                       "Email này thuộc về hồ sơ người giám hộ", f"{stored}, another name"))
    if guardian["phoneNumber"]:
        other_phone = data.new_phone(guardian["phoneNumber"])
        rows.append(expect(changed(new_row_with_stored_guardian(data, guardian), phone=other_phone), ERROR,
                           "SĐT phụ huynh khác với hồ sơ đã có", f"{stored}, another phone"))
    if guardian["address"]:
        rows.append(expect(changed(new_row_with_stored_guardian(data, guardian), address="Số 998 Đường Khác, Hà Nội"), ERROR,
                           "Địa chỉ thường trú khác với hồ sơ đã có", f"{stored}, another address"))
    return rows


def new_sibling_ok(data):
    """New siblings with equal guardian data: one shared guardian record per pair."""
    first = data.new_row()
    third = data.new_row()
    return [
        expect(first, OK, note="sibling 1, guardian A"),
        expect(data.new_sibling_of(first), OK, note="sibling 2, guardian A"),
        expect(third, OK, note="sibling 1, guardian B"),
        expect(changed(data.new_sibling_of(third), relationship="Người giám hộ"), OK,
               note="sibling 2, guardian B; another relationship is allowed"),
    ]


def new_sibling_conflict(data):
    """New siblings whose rows disagree about the guardian's name, phone or address: the file is refused."""
    rows = [expect(data.new_row(), OK, note="valid row: still not saved")]
    differences = [
        ("guardian_name", "Lý Văn Khác", "Họ tên phụ huynh khác với row"),
        ("phone", None, "SĐT phụ huynh khác với row"),  # None: another demo phone than the first sibling's
        ("address", "Số 999 Đường Khác, Hà Nội", "Địa chỉ thường trú khác với row"),
    ]
    for field, other_value, text in differences:
        first = data.new_row()
        if field == "phone":
            other_value = data.new_phone(first["phone"])
        second = changed(data.new_sibling_of(first), **{field: other_value})
        rows.append(expect(first, ERROR, text, f"siblings with a different {field} (1 of 2)"))
        rows.append(expect(second, ERROR, text, f"siblings with a different {field} (2 of 2)"))
    return rows


def update_ok(data):
    """A new phone number for the guardians of stored students; every other cell is empty."""
    rows = []
    for student in data.students_with_own_guardian(data.row_count):
        data.next_guardian += 1
        guardian = primary_guardian(student)
        rows.append(expect(update_row(student, phone=data.new_phone(guardian["phoneNumber"])), OK,
                           note=f"guardian phone, now {guardian['phoneNumber'] or 'empty'}"))
    return rows


def update_no_change(data):
    """Stored values again: nothing to update."""
    rows = []
    for student in data.students_with_own_guardian(min(data.row_count, 3)):
        rows.append(expect(update_row(student, name=student["fullName"], gender=student["gender"]), OK,
                           note="same name and gender as in SAWP"))
    return rows


def update_warning(data):
    """A changed guardian name: needs the tick for changed records."""
    student = data.students_with_own_guardian(1)[0]
    stored_name = primary_guardian(student)["fullName"]
    new_name = "Lý Thị Đổi Tên"
    return [expect(update_row(student, guardian_name=new_name), WARNING, "Đổi họ tên người giám hộ",
                   f"guardian name, now {stored_name}")]


def update_invalid(data):
    """One row per error of an update: the file is refused."""
    students = data.students_with_own_guardian(5)
    other_phone = data.new_phone(primary_guardian(students[0])["phoneNumber"])
    rows = [
        expect(update_row(students[0], phone=other_phone), OK, note="valid row: still not saved"),
        expect(changed(update_row(students[0]), code=data.new_code(), name="Nguyễn Văn Mới"), ERROR,
               "chưa có trong SAWP", "student code not in SAWP"),
        expect(update_row(students[1], gender="Khác"), ERROR, "Giới tính", "gender other than Nam / Nữ"),
        expect(update_row(students[2], phone="12345"), ERROR, "SĐT", "phone that is not 10 digits from 0"),
        expect(update_row(students[3], name=students[3]["fullName"]), OK, note="first of two rows with one code"),
        expect(update_row(students[3], name=students[3]["fullName"]), ERROR, "trùng lặp", "second row with the same code"),
    ]
    used_codes = {item["row"]["code"] for item in rows}

    try:
        student = data.student_with_guardian_email(with_account=True)
    except CannotPrepare as reason:
        print(f"  update-invalid: left out the row that changes an account's email ({reason})")
    else:
        if student["studentCode"] not in used_codes:
            rows.append(expect(update_row(student, email=f"moi.{data.run}@example.com"), ERROR, "đã có tài khoản",
                               "email of a guardian who has a Parent account"))
            used_codes.add(student["studentCode"])

    for student in data.students_with_own_guardian(len(used_codes) + 1):
        has_account = primary_guardian(student)["userId"] is not None
        if student["studentCode"] not in used_codes and not has_account:
            rows.append(expect(update_row(student, email=OFFICE_EMAIL), ERROR, "tài khoản nhân sự",
                               "email of a staff account"))
            break
    return rows


def update_sibling_ok(data):
    """Two stored siblings with the same new guardian phone: the shared record changes once."""
    first, second = data.stored_siblings()
    data.next_guardian += 1
    phone = data.new_phone(primary_guardian(first)["phoneNumber"])
    return [
        expect(update_row(first, phone=phone), OK, note="sibling 1, new guardian phone"),
        expect(update_row(second, phone=phone), OK, note="sibling 2, the same new phone"),
    ]


def update_sibling_conflict(data):
    """Two stored siblings with different new guardian phones: the file is refused."""
    first, second = data.stored_siblings()
    text = "SĐT phụ huynh khác với row"
    stored_phone = primary_guardian(first)["phoneNumber"]
    first_phone = data.new_phone(stored_phone)
    second_phone = data.new_phone(stored_phone, first_phone)
    return [
        expect(update_row(first, phone=first_phone), ERROR, text, "sibling 1, new guardian phone"),
        expect(update_row(second, phone=second_phone), ERROR, text, "sibling 2, another phone"),
    ]


# The relationship of a guardian link as the student list gives it (RelationshipTypes): 1 Father, 2 Mother
RELATIONSHIP_FATHER = 1
RELATIONSHIP_MOTHER = 2
# The words of the relationship column for them
RELATIONSHIP_WORDS = {RELATIONSHIP_FATHER: "Bố", RELATIONSHIP_MOTHER: "Mẹ"}
# A part of MSG349, the error of one guardian who would be Bố of one student and Mẹ of another (OVR-75)
FATHER_AND_MOTHER_TEXT = "không thể vừa là Bố vừa là Mẹ"


def relationship_of(guardian):
    """1 (Father), 2 (Mother) or another number, from a guardian of the student list (a number or the enum name)."""
    value = guardian.get("relationship")
    if isinstance(value, int):
        return value
    names = {"Father": RELATIONSHIP_FATHER, "Mother": RELATIONSHIP_MOTHER}
    return names.get(str(value), 0)


def stored_parent_with_email(data):
    """A student whose primary guardian is its Bố or Mẹ and has an email that no other guardian record uses."""
    guardian_ids_by_email = {}
    for student in data.students:
        for guardian in student["guardians"]:
            email = (guardian["email"] or "").lower()
            guardian_ids_by_email.setdefault(email, set()).add(guardian["guardianId"])
    for student in data.students:
        guardian = primary_guardian(student)
        if guardian is None or not guardian["email"]:
            continue
        if len(guardian_ids_by_email[guardian["email"].lower()]) > 1:
            continue
        if relationship_of(guardian) in RELATIONSHIP_WORDS:
            return student
    raise CannotPrepare("needs a student whose primary guardian is its Bố or Mẹ and has an email of its own")


def opposite_parent(relationship):
    """"Mẹ" for a Father, "Bố" for a Mother."""
    if relationship == RELATIONSHIP_FATHER:
        return RELATIONSHIP_WORDS[RELATIONSHIP_MOTHER]
    return RELATIONSHIP_WORDS[RELATIONSHIP_FATHER]


def new_relationship_clash(data):
    """OVR-75: one guardian would be Bố of one student and Mẹ of another (a stored guardian, and two rows of one new
    guardian): the file is refused. The same guardian as Người giám hộ is accepted."""
    student = stored_parent_with_email(data)
    guardian = primary_guardian(student)
    stored_word = RELATIONSHIP_WORDS[relationship_of(guardian)]
    as_opposite = changed(new_row_with_stored_guardian(data, guardian), relationship=opposite_parent(relationship_of(guardian)))
    as_guardian = changed(new_row_with_stored_guardian(data, guardian), relationship="Người giám hộ")
    father = changed(data.new_row(), relationship="Bố")
    mother = changed(data.new_sibling_of(father), relationship="Mẹ")
    return [
        expect(data.new_row(), OK, note="valid row: still not saved"),
        expect(as_opposite, ERROR, FATHER_AND_MOTHER_TEXT,
               f"stored guardian, {stored_word} of {student['studentCode']}, given as {opposite_parent(relationship_of(guardian))}"),
        expect(as_guardian, OK, note="the same stored guardian as Người giám hộ: allowed"),
        expect(father, ERROR, FATHER_AND_MOTHER_TEXT, "new guardian as Bố (1 of 2)"),
        expect(mother, ERROR, FATHER_AND_MOTHER_TEXT, "the same new guardian as Mẹ (2 of 2)"),
    ]


# How many rows of each mistake the file with many errors has, to show the errors grouped by column
MANY_WITHOUT_CONTACT = 25
MANY_WRONG_GENDER = 20
MANY_WRONG_DATE = 15


def new_many_errors(data):
    """Many rows with the same few mistakes (no phone or email, a gender not allowed, a date in another format): the
    preview groups them by column, one closable group each. The file is refused."""
    rows = [expect(data.new_row(), OK, note="valid row: still not saved")]
    for _ in range(MANY_WITHOUT_CONTACT):
        rows.append(expect(changed(data.new_row(), phone="", email=""), ERROR, "cần ít nhất một", "neither phone nor email"))
    for _ in range(MANY_WRONG_GENDER):
        rows.append(expect(changed(data.new_row(), gender="Khác"), ERROR, "Giới tính", "gender other than Nam / Nữ"))
    for _ in range(MANY_WRONG_DATE):
        rows.append(expect(changed(data.new_row(), birth_date="2019-03-01"), ERROR, "dd/MM/yyyy", "date in another format"))
    return rows


def update_relationship_clash(data):
    """OVR-75 in an update: one of two stored siblings gets the other parent's relationship; the guardian would be Bố
    of one and Mẹ of the other. The file is refused."""
    for students in data.students_by_guardian.values():
        if len(students) < 2:
            continue
        first, second = students[0], students[1]
        relationship = relationship_of(primary_guardian(first))
        if relationship not in RELATIONSHIP_WORDS or relationship_of(primary_guardian(second)) != relationship:
            continue
        return [
            expect(update_row(first, relationship=opposite_parent(relationship)), ERROR, FATHER_AND_MOTHER_TEXT,
                   f"sibling 1 changed from {RELATIONSHIP_WORDS[relationship]} to {opposite_parent(relationship)}"),
            expect(update_row(second), OK, note=f"sibling 2 stays {RELATIONSHIP_WORDS[relationship]}"),
        ]
    raise CannotPrepare("needs two stored siblings whose shared guardian is Bố of both or Mẹ of both")


# A student code of the demo data: "HS" and digits only (HS001 … HS200). Matches: "HS001", "HS2026045".
# Not: "HSMXR9SEAHX2" or "HSGRMXR39OIW7" (left by test runs on the same database).
PLAIN_STUDENT_CODE = re.compile(r"^HS\d+$")
# Every how many rows of a large file a row gets each kind of change or mistake
EVERY_SECOND = 2
EVERY_FIFTH = 5
EVERY_TENTH = 10
EVERY_TWELFTH = 12
EVERY_FIFTEENTH = 15
# How many codes appear twice, and how many guardian names change, in the large file with mistakes
REPEATED_CODES = 3
CHANGED_GUARDIAN_NAMES = 3


def large_file_students(data):
    """The students of a large update file: the demo data first (plain codes), then the others; every student unless
    --rows is given."""
    demo = [student for student in data.students if PLAIN_STUDENT_CODE.match(student["studentCode"])]
    others = [student for student in data.students if not PLAIN_STUDENT_CODE.match(student["studentCode"])]
    ordered = sorted(demo, key=lambda student: student["studentCode"]) + others
    count = len(ordered)
    if data.row_count != DEFAULT_ROWS:
        count = min(data.row_count, len(ordered))
    if count == 0:
        raise CannotPrepare("needs students in SAWP")
    return ordered[:count]


def has_own_guardian(data, student):
    """True when the student's primary guardian has no other student: a change of the guardian changes one family."""
    guardian = primary_guardian(student)
    return guardian is not None and len(data.students_by_guardian[guardian["guardianId"]]) == 1


def update_large_ok(data):
    """A large update, the normal case: every student of the school, new guardian phones and addresses for many, the
    others unchanged. Valid: the import can be confirmed."""
    rows = []
    for number, student in enumerate(large_file_students(data)):
        if has_own_guardian(data, student) and number % EVERY_SECOND == 0:
            data.next_guardian += 1
            cells = {"phone": data.new_phone(primary_guardian(student)["phoneNumber"])}
            note = "new guardian phone"
            if number % EVERY_FIFTH == 0:
                cells["address"] = f"Số {number + 1} Thôn Thượng, Tân Lập, Đan Phượng, Hà Nội"
                note = "new guardian phone and address"
            rows.append(expect(update_row(student, **cells), OK, note=note))
        else:
            rows.append(expect(update_row(student), OK, note="no change: only the code"))
    return rows


def update_large_invalid(data):
    """A large update with mistakes spread through it: unknown codes, a gender and phones that are not allowed, codes
    twice, and changed guardian names (warnings). The file is refused."""
    rows = []
    students = large_file_students(data)
    changed_names = 0
    for number, student in enumerate(students):
        own = has_own_guardian(data, student)
        if number % EVERY_TENTH == EVERY_TENTH - 1:
            rows.append(expect(changed(update_row(student), code=data.new_code(), name=student["fullName"]), ERROR,
                               "chưa có trong SAWP", "student code not in SAWP"))
        elif number % EVERY_TWELFTH == EVERY_TWELFTH - 1:
            rows.append(expect(update_row(student, gender="Khác"), ERROR, "Giới tính", "gender other than Nam / Nữ"))
        elif own and number % EVERY_FIFTEENTH == EVERY_FIFTEENTH - 1:
            rows.append(expect(update_row(student, phone="12345"), ERROR, "SĐT", "phone that is not 10 digits from 0"))
        elif own and changed_names < CHANGED_GUARDIAN_NAMES and number % EVERY_FIFTH == 1:
            changed_names += 1
            rows.append(expect(update_row(student, guardian_name="Lý Thị Đổi Tên"), WARNING, "Đổi họ tên người giám hộ",
                               "changed guardian name"))
        elif own and number % EVERY_SECOND == 0:
            data.next_guardian += 1
            rows.append(expect(update_row(student, phone=data.new_phone(primary_guardian(student)["phoneNumber"])), OK,
                               note="new guardian phone: valid"))
        else:
            rows.append(expect(update_row(student), OK, note="no change: only the code"))
    # A few codes twice: the second row of each is refused
    for student in students[:REPEATED_CODES]:
        rows.append(expect(update_row(student), ERROR, "trùng lặp", "the same code again"))
    return rows


# ---------------------------------------------------------------------------------------------------------------------
# A file to write: its sheets, and what each row and the whole file should give
# ---------------------------------------------------------------------------------------------------------------------

def file_spec(import_name, mode=""):
    """An empty description of a file. The file types below fill in its sheets and expectations."""
    return {
        "import": import_name,
        "mode": mode,
        # (sheet name, header row, rows of cells)
        "sheets": [],
        # One entry per row: sheet, row number, key (code or email), result, part of the message, what the row tests
        "expected": [],
        # The whole file is refused when it is read: a part of the message, or None
        "refused": None,
        # Warnings about the whole file (class import): a part of each warning text
        "warnings": [],
        # The school year the class file is sent to
        "year_id": None,
    }


def expect_row(spec, sheet, number, key, result, text="", note=""):
    spec["expected"].append({"sheet": sheet, "row": number, "key": key, "result": result, "text": text, "note": note})


STUDENT_SHEET = "DanhSachHocSinh"


def student_spec(mode, rows):
    """The student import file of the rows of a student file type."""
    spec = file_spec(STUDENT_IMPORT, mode)
    cells = [[item["row"][field] for field in FIELDS] for item in rows]
    spec["sheets"].append((STUDENT_SHEET, HEADERS, cells))
    for number, item in enumerate(rows, start=2):
        expect_row(spec, STUDENT_SHEET, number, item["row"]["code"], item["result"], item["text"], item["note"])
    return spec


# ---------------------------------------------------------------------------------------------------------------------
# Files refused as a whole when they are read (IMP-F rules): the preview lists no rows
# ---------------------------------------------------------------------------------------------------------------------

# The largest number of data rows per file (StudentImporter, StaffImporter)
STUDENT_MAX_ROWS = 5000
STAFF_MAX_ROWS = 1000
# The longest text a cell may hold (ImportFileGuard.MaxCellLength)
MAX_CELL_LENGTH = 250


def refused_file(spec, refusal):
    """Marks a file as refused as a whole, with a part of the refusal; its rows are not read."""
    spec["refused"] = refusal
    for item in spec["expected"]:
        item["result"] = ""
        item["note"] = "not read: the whole file is refused"
    return spec


def student_wrong_header(data):
    """A column header renamed ("Mã HS" instead of "Mã học sinh (*)"): refused, the message names the column."""
    spec = student_spec(MODE_NEW, [expect(data.new_row(), OK)])
    headers = ["Mã HS"] + HEADERS[1:]
    spec["sheets"][0] = (STUDENT_SHEET, headers, spec["sheets"][0][2])
    return refused_file(spec, "Column A")


def student_header_only(data):
    """The template with its header and no data row: refused."""
    spec = student_spec(MODE_NEW, [])
    # MSG115, an SRS message: its text keeps the SRS words "Tệp" and "dòng"
    return refused_file(spec, "không có dòng dữ liệu")


def student_too_many_rows(data):
    """One row more than the limit of 5,000: refused before any row is checked."""
    rows = [expect(data.new_row(), OK) for _ in range(STUDENT_MAX_ROWS + 1)]
    return refused_file(student_spec(MODE_NEW, rows), f"tối đa {STUDENT_MAX_ROWS} rows")


def student_long_cell(data):
    """One address cell longer than 250 characters: the file is refused right after it is opened, naming the cell
    without its text."""
    long_address = ("Số 12 Phố Huế, Hai Bà Trưng, Hà Nội; " * 10)[:MAX_CELL_LENGTH + 50]
    rows = [expect(data.new_row(), OK), expect(changed(data.new_row(), address=long_address), OK)]
    return refused_file(student_spec(MODE_NEW, rows), f"tối đa {MAX_CELL_LENGTH} ký tự")


def student_not_xlsx(data):
    """A .csv file with the template's columns: only .xlsx files are read."""
    spec = student_spec(MODE_NEW, [expect(data.new_row(), OK)])
    spec["extension"] = "csv"
    return refused_file(spec, ".xlsx")


# ---------------------------------------------------------------------------------------------------------------------
# Class import (UC-21): sheets "Lop" and "HocSinh" of a Draft school year. The file replaces the Draft's classes.
# ---------------------------------------------------------------------------------------------------------------------

CLASSES_SHEET = "Lop"
CLASS_STUDENTS_SHEET = "HocSinh"
# The headers of the app's template (ClassImporter)
CLASS_HEADERS = ["Class name", "Grade", "Homeroom teacher code"]
CLASS_STUDENT_HEADERS = ["Student code", "Full name", "Class name"]
# A class created by the import holds at most this many students (ClassImporter.DefaultCapacity)
CLASS_CAPACITY = 35
LOWEST_GRADE = 1
HIGHEST_GRADE = 5
# The standard age of grade 1 in the year the school year starts (StudentAgeRule): grade 2 is 7, and so on
STANDARD_AGE_OF_GRADE_ONE = 6
DRAFT = "Draft"
ACTIVE = "Active"
TEACHER_ROLE = "Teacher"


class SchoolData:
    """What the class and staff files need besides the students: the school years and the accounts."""

    def __init__(self, office_api, admin_api, data):
        self.data = data
        self.years = office_api.read("/api/classes/school-years", "the school years")
        self.users = admin_api.all_users()
        self.emails = {user["email"].lower() for user in self.users}
        self.staff_codes = {user["staffCode"] for user in self.users if user["staffCode"]}
        self.teachers = []
        for user in self.users:
            is_teacher = TEACHER_ROLE in user["roles"]
            if is_teacher and user["status"] == ACTIVE and user["staffCode"]:
                self.teachers.append(user)
        self.teachers.sort(key=lambda user: user["staffCode"])
        self.other_staff = [user for user in self.users if user["staffCode"] and TEACHER_ROLE not in user["roles"]]
        self.active_students = [student for student in data.students if student["status"] == ACTIVE]

    def year(self, status):
        for year in self.years:
            if year["status"] == status:
                return year
        raise CannotPrepare(f"needs a school year in the {status} state; create one first (Office Staff, school years)")

    @staticmethod
    def start_year(year):
        return int(year["startDate"][:4])

    @staticmethod
    def fitting_grade(student, start_year):
        """The grade whose standard age the student has in the school year (StudentAgeRule)."""
        age = start_year - int(student["dateOfBirth"][:4])
        return age - STANDARD_AGE_OF_GRADE_ONE + LOWEST_GRADE

    def students_by_fitting_grade(self, start_year):
        """Active students per grade 1 to 5 whose age is the standard age of that grade."""
        by_grade = {grade: [] for grade in range(LOWEST_GRADE, HIGHEST_GRADE + 1)}
        for student in self.active_students:
            grade = self.fitting_grade(student, start_year)
            if grade in by_grade:
                by_grade[grade].append(student)
        return by_grade

    def teacher(self, index):
        if index >= len(self.teachers):
            raise CannotPrepare(f"needs {index + 1} active Teacher accounts with a staff code; SAWP has {len(self.teachers)}")
        return self.teachers[index]["staffCode"]


def class_student_result(school, student, grade, start_year):
    """OK, or Warning when the student's age is not the standard age of the class's grade (BR-79)."""
    if school.fitting_grade(student, start_year) == grade:
        return OK
    return WARNING


def class_file(school, year):
    spec = file_spec(CLASS_IMPORT)
    spec["year_id"] = year["id"]
    spec["sheets"].append((CLASSES_SHEET, CLASS_HEADERS, []))
    spec["sheets"].append((CLASS_STUDENTS_SHEET, CLASS_STUDENT_HEADERS, []))
    return spec


def add_class_row(spec, name, grade, teacher_code, result, text="", note=""):
    rows = spec["sheets"][0][2]
    rows.append([name, grade, teacher_code])
    expect_row(spec, CLASSES_SHEET, len(rows) + 1, name, result, text, note)


def add_student_row(spec, code, full_name, class_name, result, text="", note=""):
    rows = spec["sheets"][1][2]
    rows.append([code, full_name, class_name])
    expect_row(spec, CLASS_STUDENTS_SHEET, len(rows) + 1, code, result, text, note)


def class_ok(data):
    """Classes of the Draft year, each with active students of the fitting age: every row is valid, no warning."""
    school = data.school
    year = school.year(DRAFT)
    start_year = school.start_year(year)
    by_grade = school.students_by_fitting_grade(start_year)
    grades = [grade for grade, students in by_grade.items() if len(students) > 0]
    if len(grades) == 0:
        raise CannotPrepare(f"needs active students aged 6 to 10 in {start_year}")

    spec = class_file(school, year)
    for index, grade in enumerate(grades):
        name = f"{grade}A"
        is_last = index == len(grades) - 1
        if is_last:
            add_class_row(spec, name, str(grade), "", OK, note="class without a homeroom teacher (optional)")
        else:
            add_class_row(spec, name, str(grade), school.teacher(index), OK, note="class with a homeroom teacher")
    for grade in grades:
        for number, student in enumerate(by_grade[grade][:data.row_count]):
            if number == 0:
                add_student_row(spec, student["studentCode"], student["fullName"], f"{grade}A", OK,
                                note="full name as in SAWP (cross-check)")
            elif number == 1:
                add_student_row(spec, student["studentCode"], student["fullName"].upper(), f"{grade}A", OK,
                                note="full name in capitals: matches, letter case is ignored")
            else:
                add_student_row(spec, student["studentCode"], "", f"{grade}A", OK, note="no full name (optional)")
    return spec


def class_warning(data):
    """A class over its capacity, a class without students and students of another age: warnings to tick."""
    school = data.school
    year = school.year(DRAFT)
    start_year = school.start_year(year)
    over_capacity = CLASS_CAPACITY + 1
    if len(school.active_students) < over_capacity:
        raise CannotPrepare(f"needs {over_capacity} active students; SAWP has {len(school.active_students)}")

    # The grade where most students have the standard age, so that most rows are without an age warning
    by_grade = school.students_by_fitting_grade(start_year)
    grade = max(by_grade, key=lambda one_grade: len(by_grade[one_grade]))
    fitting = by_grade[grade]
    others = [student for student in school.active_students if student not in fitting]
    if len(others) == 0:
        raise CannotPrepare(f"needs an active student whose age is not the standard age of grade {grade}")
    # Students of the grade's age, and one of another age for the age warning, then more if the grade has too few
    students = (fitting[:over_capacity - 1] + others)[:over_capacity]
    big_class = f"{grade}A"
    empty_grade = HIGHEST_GRADE if grade != HIGHEST_GRADE else LOWEST_GRADE
    empty_class = f"{empty_grade}B"

    spec = class_file(school, year)
    add_class_row(spec, big_class, str(grade), school.teacher(0), OK, note=f"{over_capacity} students: over capacity")
    add_class_row(spec, empty_class, str(empty_grade), "", OK, note="no student on sheet HocSinh")
    for student in students:
        result = class_student_result(school, student, grade, start_year)
        note = "age of the grade"
        text = ""
        if result == WARNING:
            note = "another age than the grade's: age warning"
            text = f"Học sinh {student['studentCode']}"
        add_student_row(spec, student["studentCode"], "", big_class, result, text, note)
    spec["warnings"].append(f"Lớp {big_class} có {over_capacity} học sinh, vượt sĩ số tối đa {CLASS_CAPACITY}")
    spec["warnings"].append(f"Lớp {empty_class} chưa có học sinh nào")
    return spec


def class_invalid(data):
    """One row per error of the classes sheet and of the students sheet: the file is refused."""
    school = data.school
    year = school.year(DRAFT)
    start_year = school.start_year(year)
    if len(school.active_students) < 4:
        raise CannotPrepare("needs 4 active students")
    if len(school.other_staff) == 0:
        raise CannotPrepare("needs a staff account other than a Teacher with a staff code")
    unknown_teacher = "GVX" + data.run
    first_teacher = school.teacher(0)
    second_teacher = school.teacher(1)
    third_teacher = school.teacher(2)

    spec = class_file(school, year)
    add_class_row(spec, "1A", "1", first_teacher, OK, note="valid row: still not saved")
    add_class_row(spec, "", "2", "", ERROR, "Thiếu tên lớp", "no class name")
    add_class_row(spec, "2B", "2", "", ERROR, "xuất hiện nhiều lần", "class name twice (1 of 2)")
    add_class_row(spec, "2B", "2", "", ERROR, "xuất hiện nhiều lần", "class name twice (2 of 2)")
    add_class_row(spec, "2C", "", "", ERROR, "Thiếu khối lớp", "no grade")
    add_class_row(spec, "3C", "03", "", ERROR, "một chữ số từ 1 đến 5", "grade with a leading zero")
    add_class_row(spec, "6A", "6", "", ERROR, "một chữ số từ 1 đến 5", "grade 6")
    add_class_row(spec, "3c", "3", "", ERROR, "viết hoa chữ cái phân lớp", "section letter in lower case")
    add_class_row(spec, "4A", "3", "", ERROR, "không hợp lệ với Khối 3", "class name of another grade")
    add_class_row(spec, "4B", "4", unknown_teacher, ERROR, "Không tìm thấy giáo viên", "unknown teacher code")
    add_class_row(spec, "5A", "5", second_teacher.lower(), ERROR, "khác chữ hoa", "teacher code in lower case")
    add_class_row(spec, "5B", "5", school.other_staff[0]["staffCode"], ERROR, "không phải tài khoản Giáo viên",
                  "staff code of an account that is not a Teacher")
    add_class_row(spec, "1B", "1", third_teacher, ERROR, "xuất hiện nhiều lần", "teacher code twice (1 of 2)")
    add_class_row(spec, "1C", "1", third_teacher, ERROR, "xuất hiện nhiều lần", "teacher code twice (2 of 2)")

    first, second, third, fourth = school.active_students[:4]
    placed = class_student_result(school, first, 1, start_year)
    add_student_row(spec, first["studentCode"], "", "1A", placed, f"Học sinh {first['studentCode']}" if placed == WARNING else "",
                    "valid row: still not saved")
    add_student_row(spec, "", "", "1A", ERROR, "Thiếu mã học sinh", "no student code")
    add_student_row(spec, second["studentCode"], "", "1A", ERROR, "xuất hiện nhiều lần", "student code twice (1 of 2)")
    add_student_row(spec, second["studentCode"], "", "1A", ERROR, "xuất hiện nhiều lần", "student code twice (2 of 2)")
    add_student_row(spec, "HSX" + data.run, "", "1A", ERROR, "Không tìm thấy học sinh", "student code not in SAWP")
    lower_code = third["studentCode"].lower()
    if lower_code != third["studentCode"]:
        add_student_row(spec, lower_code, "", "1A", ERROR, "khác chữ hoa", "student code in lower case")
    add_student_row(spec, fourth["studentCode"], "Lý Văn Khác Tên", "1A", ERROR, "không khớp với hồ sơ",
                    "full name that is not the student's")
    for student in school.active_students[4:]:
        if student["studentCode"] in (first["studentCode"], second["studentCode"], third["studentCode"]):
            continue
        add_student_row(spec, student["studentCode"], "", "", ERROR, "Thiếu tên lớp", "no class name")
        break
    rest = school.active_students[5:9]
    cases = [
        ("5D", "không có ở sheet Lop", "class that is not on sheet Lop"),
        ("3C", "không hợp lệ ở sheet Lop", "class of a refused row of sheet Lop"),
        ("1a", "phải viết đúng như ở sheet Lop", "class name in another letter case than on sheet Lop"),
    ]
    for student, (class_name, text, note) in zip(rest, cases):
        add_student_row(spec, student["studentCode"], "", class_name, ERROR, text, note)
    inactive = [student for student in data.students if student["status"] != ACTIVE]
    if len(inactive) > 0:
        add_student_row(spec, inactive[0]["studentCode"], "", "1A", ERROR, "không ở trạng thái đang học",
                        "student who is not active")
    return spec


# Students without a code in the class file with many errors (a column of codes left empty)
MANY_STUDENTS_WITHOUT_CODE = 300


def class_many_errors(data):
    """300 students without a student code (a column left empty): the preview shows one group with the row count,
    not 300 lines. The file is refused."""
    school = data.school
    year = school.year(DRAFT)
    spec = class_file(school, year)
    add_class_row(spec, "1A", "1", school.teacher(0), OK, note="valid class row")
    for number in range(MANY_STUDENTS_WITHOUT_CODE):
        name = STUDENT_NAMES[number % len(STUDENT_NAMES)]
        add_student_row(spec, "", name, "1A", ERROR, "Thiếu mã học sinh", "no student code")
    return spec


def class_missing_sheet(data):
    """A class file without the sheet "HocSinh": refused, the message names the missing sheet."""
    school = data.school
    spec = class_file(school, school.year(DRAFT))
    add_class_row(spec, "1A", "1", "", OK)
    spec["sheets"] = spec["sheets"][:1]
    return refused_file(spec, "thiếu sheet 'HocSinh'")


def class_not_draft(data):
    """A valid file sent to the Active school year: refused, only a Draft year takes a class file."""
    spec = class_ok(data)
    spec["year_id"] = data.school.year(ACTIVE)["id"]
    spec["refused"] = "trạng thái Bản nháp"
    for item in spec["expected"]:
        item["result"] = ""
        item["note"] = "not read: the whole file is refused"
    return spec


# ---------------------------------------------------------------------------------------------------------------------
# Staff account import (UC-54 A6): sheet "NhanSu", new accounts only
# ---------------------------------------------------------------------------------------------------------------------

STAFF_SHEET = "NhanSu"
# The headers of the app's template (StaffImporter.TemplateColumns)
STAFF_HEADERS = ["Họ và tên (*)", "Email (*)", "SĐT (10 số)", "Vai trò (*)", "Mã nhân viên", "Chức vụ", "Tổ / Bộ phận"]
# The header of the username column of the templates before OVR-09
FORMER_USERNAME_HEADER = "Tên đăng nhập (*)"
ROLE_TEACHER = "Giáo viên"
ROLE_OFFICE = "Giáo vụ / Văn phòng"
ROLE_KITCHEN = "Nhân viên Bếp / Bán trú"
ROLE_BOARD = "Ban Giám hiệu"
STAFF_ROLES = [ROLE_TEACHER, ROLE_OFFICE, ROLE_KITCHEN, ROLE_BOARD]
STAFF_NAMES = ["Nguyễn Thị Thu Trang", "Trần Văn Khoa", "Lê Thị Minh Thư", "Phạm Quốc Bảo", "Hoàng Thị Yến",
               "Vũ Đức Thịnh", "Đặng Thị Kim Oanh", "Bùi Văn Phúc", "Đỗ Thị Hồng Nhung", "Ngô Văn Tài"]
# Chức vụ and Tổ / Bộ phận take at most 100 characters
STAFF_TEXT_MAX = 100


class StaffRows:
    """Staff rows with emails and staff codes that are free in SAWP and in the file."""

    def __init__(self, data):
        self.data = data
        self.number = 0

    def row(self, role=ROLE_TEACHER, **cells):
        self.number += 1
        number = self.number
        code = ""
        if role == ROLE_TEACHER:
            code = f"GV{self.data.run}{number:02d}"
        elif role == ROLE_KITCHEN:
            code = f"NV-{self.data.run}{number:02d}"
        row = {
            "name": STAFF_NAMES[(number - 1) % len(STAFF_NAMES)],
            "email": f"nv.{self.data.run}.{number}@example.com",
            "phone": DEMO_PHONES[number // 2 % len(DEMO_PHONES)] if number % 2 == 0 else "",
            "role": role,
            "code": code,
            "position": "Giáo viên bộ môn" if role == ROLE_TEACHER else "",
            "department": f"Tổ {number % 5 + 1}" if role == ROLE_TEACHER else "",
        }
        row.update(cells)
        return row


STAFF_FIELDS = ["name", "email", "phone", "role", "code", "position", "department"]


def staff_file(items, headers=None):
    """items: (row, result, part of the message, what the row tests)."""
    spec = file_spec(STAFF_IMPORT)
    cells = [[row[field] for field in STAFF_FIELDS] for row, _, _, _ in items]
    spec["sheets"].append((STAFF_SHEET, headers or STAFF_HEADERS, cells))
    for number, (row, result, text, note) in enumerate(items, start=2):
        expect_row(spec, STAFF_SHEET, number, row["email"], result, text, note)
    return spec


def staff_ok(data):
    """New staff accounts of every role that can be imported: every row is valid."""
    rows = StaffRows(data)
    items = []
    for number in range(data.row_count):
        role = STAFF_ROLES[number % len(STAFF_ROLES)]
        note = f"{role}, staff code {'required' if role == ROLE_TEACHER else 'optional'}"
        items.append((rows.row(role), OK, "", note))
    return staff_file(items)


def staff_invalid(data):
    """One row per error of a staff row: the file is refused."""
    school = data.school
    rows = StaffRows(data)
    taken_email = sorted(school.emails)[0]
    if len(school.staff_codes) == 0:
        raise CannotPrepare("needs a staff account with a staff code")
    taken_code = sorted(school.staff_codes)[0]
    twice_email = rows.row()
    twice_code = rows.row()
    items = [
        (rows.row(), OK, "", "valid row: still not saved"),
        (rows.row(name=""), ERROR, "Thiếu họ và tên", "no name"),
        (rows.row(name="Trang"), ERROR, "", "name of one word"),
        (rows.row(name="nguyễn thị trang"), ERROR, "", "name in lower case"),
        (rows.row(email=""), ERROR, "Thiếu email", "no email"),
        (rows.row(email="khong-phai-email"), ERROR, "không hợp lệ", "email in a wrong format"),
        (rows.row(email=taken_email), ERROR, "đã có trong hệ thống", "email of an account in SAWP"),
        (twice_email, OK, "", "first of two rows with one email"),
        (rows.row(email=twice_email["email"].upper()), ERROR, "đã có ở row", "the same email again, in capitals"),
        (rows.row(phone="12345"), ERROR, "10 chữ số", "phone that is not 10 digits from 0"),
        (rows.row(role=""), ERROR, "Thiếu vai trò", "no role"),
        (rows.row(role="Phụ huynh"), ERROR, "tài khoản phụ huynh", "Parent role: not imported"),
        (rows.row(role="Quản trị hệ thống"), ERROR, "không hợp lệ", "System Administrator role: not imported"),
        (rows.row(role="giáo viên"), ERROR, "không hợp lệ", "role label in lower case"),
        (rows.row(code=""), ERROR, "cần có mã nhân viên", "Teacher without a staff code"),
        (rows.row(code="gv01"), ERROR, "Mã nhân viên phải bắt đầu", "staff code in lower case"),
        (rows.row(code=taken_code), ERROR, "đã có trong hệ thống", "staff code of an account in SAWP"),
        (twice_code, OK, "", "first of two rows with one staff code"),
        (rows.row(code=twice_code["code"]), ERROR, "đã có ở row", "the same staff code again"),
        (rows.row(position="Giáo viên " + "x" * STAFF_TEXT_MAX), ERROR, f"vượt quá {STAFF_TEXT_MAX} ký tự",
         "position over 100 characters"),
        (rows.row(department="<b>Tổ 1</b>"), ERROR, "thẻ HTML", "department with HTML"),
    ]
    return staff_file(items)


def staff_warning(data):
    """An email of a guardian record without an account: a warning to tick, the row is still imported."""
    school = data.school
    rows = StaffRows(data)
    for student in data.students:
        for guardian in student["guardians"]:
            email = (guardian["email"] or "").strip()
            if email and guardian["userId"] is None and email.lower() not in school.emails:
                items = [
                    (rows.row(), OK, "", "valid row without a warning"),
                    (rows.row(ROLE_OFFICE, email=email), WARNING, "người giám hộ",
                     f"email of the guardian record of {guardian['fullName']}"),
                ]
                return staff_file(items)
    raise CannotPrepare("needs a guardian record with an email and no Parent account")


def staff_old_template(data):
    """A file in the template before sign-in by email (a username column first): the whole file is refused."""
    rows = StaffRows(data)
    items = [(rows.row(), "", "", "not read: the whole file is refused")]
    spec = staff_file(items, [FORMER_USERNAME_HEADER] + STAFF_HEADERS)
    username, cells = "nv" + data.run, spec["sheets"][0][2]
    spec["sheets"][0] = (STAFF_SHEET, [FORMER_USERNAME_HEADER] + STAFF_HEADERS, [[username] + cells[0]])
    spec["refused"] = "Column A"  # the header check names the column; old templates have no reason of their own
    return spec


def staff_header_only(data):
    """The staff template with its header and no data row: refused."""
    return refused_file(staff_file([]), "không có row dữ liệu")


def staff_too_many_rows(data):
    """One row more than the limit of 1,000: refused before any row is checked."""
    rows = StaffRows(data)
    items = [(rows.row(), OK, "", "") for _ in range(STAFF_MAX_ROWS + 1)]
    return refused_file(staff_file(items), f"tối đa {STAFF_MAX_ROWS} rows")


# name -> (import, mode of the student import, function)
FILE_TYPES = {
    "new-ok": (STUDENT_IMPORT, MODE_NEW, new_ok),
    "new-invalid": (STUDENT_IMPORT, MODE_NEW, new_invalid),
    "new-warning": (STUDENT_IMPORT, MODE_NEW, new_warning),
    "new-reuse-guardian": (STUDENT_IMPORT, MODE_NEW, new_reuse_guardian),
    "new-guardian-conflict": (STUDENT_IMPORT, MODE_NEW, new_guardian_conflict),
    "new-sibling-ok": (STUDENT_IMPORT, MODE_NEW, new_sibling_ok),
    "new-sibling-conflict": (STUDENT_IMPORT, MODE_NEW, new_sibling_conflict),
    "new-relationship-clash": (STUDENT_IMPORT, MODE_NEW, new_relationship_clash),
    "new-many-errors": (STUDENT_IMPORT, MODE_NEW, new_many_errors),
    "student-wrong-header": (STUDENT_IMPORT, MODE_NEW, student_wrong_header),
    "student-header-only": (STUDENT_IMPORT, MODE_NEW, student_header_only),
    "student-too-many-rows": (STUDENT_IMPORT, MODE_NEW, student_too_many_rows),
    "student-long-cell": (STUDENT_IMPORT, MODE_NEW, student_long_cell),
    "student-not-xlsx": (STUDENT_IMPORT, MODE_NEW, student_not_xlsx),
    "update-ok": (STUDENT_IMPORT, MODE_UPDATE, update_ok),
    "update-no-change": (STUDENT_IMPORT, MODE_UPDATE, update_no_change),
    "update-warning": (STUDENT_IMPORT, MODE_UPDATE, update_warning),
    "update-invalid": (STUDENT_IMPORT, MODE_UPDATE, update_invalid),
    "update-sibling-ok": (STUDENT_IMPORT, MODE_UPDATE, update_sibling_ok),
    "update-sibling-conflict": (STUDENT_IMPORT, MODE_UPDATE, update_sibling_conflict),
    "update-relationship-clash": (STUDENT_IMPORT, MODE_UPDATE, update_relationship_clash),
    "update-large-ok": (STUDENT_IMPORT, MODE_UPDATE, update_large_ok),
    "update-large-invalid": (STUDENT_IMPORT, MODE_UPDATE, update_large_invalid),
    "class-ok": (CLASS_IMPORT, "", class_ok),
    "class-warning": (CLASS_IMPORT, "", class_warning),
    "class-invalid": (CLASS_IMPORT, "", class_invalid),
    "class-not-draft": (CLASS_IMPORT, "", class_not_draft),
    "class-many-errors": (CLASS_IMPORT, "", class_many_errors),
    "class-missing-sheet": (CLASS_IMPORT, "", class_missing_sheet),
    "staff-ok": (STAFF_IMPORT, "", staff_ok),
    "staff-invalid": (STAFF_IMPORT, "", staff_invalid),
    "staff-warning": (STAFF_IMPORT, "", staff_warning),
    "staff-old-template": (STAFF_IMPORT, "", staff_old_template),
    "staff-header-only": (STAFF_IMPORT, "", staff_header_only),
    "staff-too-many-rows": (STAFF_IMPORT, "", staff_too_many_rows),
}


# ---------------------------------------------------------------------------------------------------------------------
# Writing and checking a file
# ---------------------------------------------------------------------------------------------------------------------

def write_csv(path, spec):
    """A file in another format than .xlsx (student-not-xlsx): the first sheet as comma-separated text."""
    _, headers, rows = spec["sheets"][0]
    lines = [",".join(headers)]
    for cells in rows:
        lines.append(",".join(str(cell) for cell in cells))
    path.write_text("\n".join(lines) + "\n", encoding="utf-8")


def write_file(path, spec):
    if spec.get("extension", "xlsx") != "xlsx":
        write_csv(path, spec)
        return
    workbook = Workbook()
    workbook.remove(workbook.active)
    for name, headers, rows in spec["sheets"]:
        sheet = workbook.create_sheet(name)
        sheet.append(headers)
        for cells in rows:
            sheet.append(cells)
        for cells in sheet.iter_rows():
            for cell in cells:
                cell.number_format = "@"  # text, so that Excel keeps the leading zero of a phone number or a grade
        for cell in sheet[1]:
            cell.font = Font(bold=True)

    expected = workbook.create_sheet("Expected")
    expected.append(["Import", spec["import"]])
    if spec["mode"]:
        expected.append(["Import mode", spec["mode"]])
    if spec["refused"]:
        expected.append(["Whole file", "refused", spec["refused"]])
    for warning in spec["warnings"]:
        expected.append(["Whole file", "warning", warning])
    expected.append([])
    header_row = expected.max_row + 1
    expected.append(["Sheet", "Row", "Code or email", "Result", "Message contains", "What the row tests"])
    for item in spec["expected"]:
        expected.append([item["sheet"], item["row"], item["key"], item["result"], item["text"], item["note"]])
    for cell in expected[header_row]:
        cell.font = Font(bold=True)

    for sheet in workbook.worksheets:
        for column in sheet.columns:
            longest = max(len(str(cell.value or "")) for cell in column)
            sheet.column_dimensions[column[0].column_letter].width = min(longest + 3, 60)
    workbook.save(path)


def result_of(severities):
    if ERROR in severities:
        return ERROR
    if WARNING in severities:
        return WARNING
    return OK


def preview_file(apis, path, spec):
    """Sends the file to its import preview. Returns (HTTP status, answer, results per (sheet, row), file warnings).
    A result is (OK / Warning / Error, the texts of the row's messages)."""
    results = {}
    warnings = []
    if spec["import"] == STUDENT_IMPORT:
        status, answer = apis[OFFICE_EMAIL].upload("/api/students/import/parse", path, {"mode": spec["mode"]})
        for row in answer.get("data") or []:
            severities = {message["severity"] for message in row["messages"]}
            texts = " | ".join(message["text"] for message in row["messages"])
            results[(STUDENT_SHEET, row["rowNumber"])] = (result_of(severities), texts)
    elif spec["import"] == STAFF_IMPORT:
        status, answer = apis[ADMIN_EMAIL].upload("/api/admin/staff/import/preview", path)
        for row in answer.get("data") or []:
            severities = {message["severity"] for message in row["messages"]}
            texts = " | ".join(message["text"] for message in row["messages"])
            results[(STAFF_SHEET, row["rowNumber"])] = (result_of(severities), texts)
    else:
        status, answer = apis[OFFICE_EMAIL].upload(f"/api/classes/school-years/{spec['year_id']}/import/preview", path)
        data = answer.get("data") or {}
        warnings = data.get("warnings") or []
        # The error texts are in each row's messages (the older "errors" list is no longer sent)
        for row in data.get("classes") or []:
            errors = [message["text"] for message in row.get("messages", []) if message["severity"] == ERROR]
            result = ERROR if errors else OK
            results[(CLASSES_SHEET, row["rowNumber"])] = (result, " | ".join(errors))
        for row in data.get("students") or []:
            errors = [message["text"] for message in row.get("messages", []) if message["severity"] == ERROR]
            texts = list(errors)
            result = OK
            if errors:
                result = ERROR
            elif row["hasAgeWarning"]:
                result = WARNING
                # The age warning is listed with the file's warnings and names the student code
                texts += [warning for warning in warnings if f"Học sinh {row['studentCode']} " in warning]
            results[(CLASS_STUDENTS_SHEET, row["rowNumber"])] = (result, " | ".join(texts))
    return status, answer, results, warnings


def check_file(apis, path, spec):
    """Compares the import preview with what each row and the file should give. Returns the differences, one text each."""
    status, answer, results, warnings = preview_file(apis, path, spec)
    if spec["refused"]:
        message = f"{answer.get('message')} {' '.join(answer.get('errors') or [])}"
        if status == 200:
            return ["the file was read, but it should be refused as a whole"]
        if spec["refused"].lower() not in message.lower():
            return [f"the file was refused, but without '{spec['refused']}': {message}"]
        return []
    if status != 200:
        return [f"the file was not read ({status}): {answer.get('message')} {answer.get('errors') or ''}"]

    differences = []
    for item in spec["expected"]:
        where = f"{item['sheet']} row {item['row']} ({item['note']})"
        found = results.get((item["sheet"], item["row"]))
        if found is None:
            differences.append(f"{where}: missing in the preview")
            continue
        result, texts = found
        if result != item["result"]:
            differences.append(f"{where}: expected {item['result']}, got {result}. {texts}")
        elif item["text"].lower() not in texts.lower():
            differences.append(f"{where}: no message with '{item['text']}'. {texts}")
    all_warnings = " | ".join(warnings)
    for warning in spec["warnings"]:
        if warning.lower() not in all_warnings.lower():
            differences.append(f"file: no warning with '{warning}'. {all_warnings}")
    return differences


def read_arguments():
    parser = argparse.ArgumentParser(description="Creates Excel files for testing the student, class and staff imports.")
    parser.add_argument("types", nargs="*", metavar="type", help="file types to create (default: all; see --list)")
    parser.add_argument("--list", action="store_true", help="list the file types and stop")
    parser.add_argument("--rows", type=int, default=DEFAULT_ROWS,
                        help="rows of new-ok, update-ok and staff-ok; students per class of class-ok (default 5)")
    parser.add_argument("--out", type=Path, default=DEFAULT_OUTPUT, help="output folder")
    parser.add_argument("--check", action="store_true", help="send each file to the import preview (saves nothing)")
    arguments = parser.parse_args()
    for name in arguments.types:
        if name not in FILE_TYPES:
            parser.error(f"unknown type '{name}'; known types: {', '.join(FILE_TYPES)}")
    if arguments.rows < 1:
        parser.error("--rows must be at least 1")
    return arguments


def main():
    arguments = read_arguments()
    if arguments.list:
        for name, (import_name, mode, function) in FILE_TYPES.items():
            label = f"{import_name} {mode}".strip()
            print(f"{name:25} {label:15} {function.__doc__}")
        return 0

    names = arguments.types or list(FILE_TYPES)
    office = Api()
    office.sign_in(OFFICE_EMAIL)
    apis = {OFFICE_EMAIL: office}
    now = datetime.now()
    students = office.all_students()
    print(f"{len(students)} students read from {API}")
    data = Data(students, now, arguments.rows)
    # The class and staff files also need the school years and the accounts (the account list is the Administrator's)
    needs_school = any(FILE_TYPES[name][0] != STUDENT_IMPORT for name in names)
    if needs_school:
        admin = Api()
        admin.sign_in(ADMIN_EMAIL)
        apis[ADMIN_EMAIL] = admin
        data.school = SchoolData(office, admin, data)
        print(f"{len(data.school.users)} accounts and {len(data.school.years)} school years read")
    arguments.out.mkdir(parents=True, exist_ok=True)

    failed = False
    for name in names:
        import_name, mode, prepare = FILE_TYPES[name]
        try:
            prepared = prepare(data)
        except CannotPrepare as reason:
            print(f"[skipped] {name}: {reason}")
            # Asked for by name and not made: the caller should notice
            if arguments.types:
                failed = True
            continue
        spec = prepared
        # Most student types give rows; the types of files refused as a whole give the finished file
        if import_name == STUDENT_IMPORT and isinstance(prepared, list):
            spec = student_spec(mode, prepared)
        extension = spec.get("extension", "xlsx")
        path = arguments.out / f"{name}_{now.strftime('%Y-%m-%d_%H-%M-%S')}.{extension}"
        write_file(path, spec)
        label = f"{import_name} {mode}".strip()
        if not arguments.check:
            print(f"[created] {path} ({label}, {len(spec['expected'])} rows)")
            continue
        differences = check_file(apis, path, spec)
        if len(differences) == 0:
            print(f"[checked] {path} ({label}, {len(spec['expected'])} rows)")
        else:
            failed = True
            print(f"[DIFFERS] {path} ({label}, {len(spec['expected'])} rows)")
            for difference in differences:
                print(f"    {difference}")
    if failed:
        return 1
    return 0


if __name__ == "__main__":
    sys.exit(main())
