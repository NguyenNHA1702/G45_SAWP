#!/usr/bin/env python3
"""Creates every file needed to demo the features of SAWP that take an upload, in one folder per feature group.

Folders are named <feature group number>_<feature group> after the feature groups of Report 3 (the SRS), e.g.
02_student_and_guardian_records:
  - Excel imports: students, add new and update (02), classes of a Draft school year (03), staff accounts (09);
  - attachments: a Parent's leave request (04), administrative requests (06: the Parent's files, the document Office
    Staff issue, the signed decision of the School Board), contact book posts (10).
Each group has normal files first, then the files each upload refuses: a wrong type, a type in disguise, code inside a
file, an empty file, a file over the size limit, a name over 150 characters, one file more than allowed.

The Excel rows are made by make_import_xlsx.py from the data of the running API, so they fit the database they are
made for: free student codes and emails for new rows, stored students and guardians for updates and conflicts, the
Draft school year and its Teachers for the class files. The script only reads: nothing is created or changed, not even
with --check, which sends each Excel file to its import preview only. Attachments are never uploaded by the script;
it checks each one against the upload rules of the API (UploadValidationHelper) instead. Make the files again after
the database is reset or after an import was confirmed.

The images and PDFs are sample documents, marked "TÀI LIỆU MẪU - CHỈ DÙNG ĐỂ DEMO", with made-up names.

Output (git ignores docs/demo/output):
  docs/demo/output/demo_files/<UTC yyyy-MM-dd_HH-mm>/
    README.md                                        the index: each file, its screen, what it shows, the expected result
    02_student_and_guardian_records/01_new-ok.xlsx   numbered in the order of a demo
    04_attendance_and_leave/01_giay_kham_benh.jpg
    ...
Each Excel file also has a last sheet "Expected" with the result of every row; the imports do not read it.

Usage (from the repository root; needs Python 3 with openpyxl and Pillow, a running API, the DejaVu fonts, and
LibreOffice for the .doc / .xls files; docs/dependencies.md):
  python3 docs/demo/make_demo_files.py             make every file
  python3 docs/demo/make_demo_files.py --check     also send each Excel file to its import preview and
                                                   compare the answer with the "Expected" sheet
  python3 docs/demo/make_demo_files.py --out DIR   another output folder

Settings (environment) as for make_import_xlsx.py: SAWP_API (default http://localhost:5299), SAWP_OFFICE_EMAIL,
SAWP_ADMIN_EMAIL, SAWP_PASSWORD. The API is reached directly over IPv4; proxy settings are ignored.
"""
import argparse
import shutil
import subprocess
import sys
import tempfile
import zipfile
from datetime import datetime, timezone
from pathlib import Path

from PIL import Image, ImageDraw, ImageFont

# make_import_xlsx.py is next to this script
sys.path.insert(0, str(Path(__file__).resolve().parent))
import make_import_xlsx as generator  # noqa: E402

# docs/demo/output is ignored by git
DEFAULT_OUTPUT_ROOT = Path(__file__).resolve().parent / "output" / "demo_files"

# The feature groups of Report 3 that take an upload, numbered and named as in the SRS
GROUP_STUDENTS = "02_student_and_guardian_records"
GROUP_CLASSES = "03_school_year_and_class"
GROUP_LEAVE = "04_attendance_and_leave"
GROUP_REQUESTS = "06_administrative_requests"
GROUP_ADMIN = "09_system_administration_and_audit"
GROUP_CONTACT_BOOK = "10_home_school_communication"

# Where each import is opened in the app, for the index
STUDENT_NEW_SCREEN = "Office Staff, /students, [Nhập Excel], mode Chỉ thêm mới"
STUDENT_UPDATE_SCREEN = "Office Staff, /students, [Nhập Excel], mode Chỉ cập nhật"
CLASS_SCREEN = "Office Staff, /classes, a Draft school year, [Nhập xếp lớp từ Excel file]"
CLASS_ACTIVE_SCREEN = "Not on a screen (the Active year has no class import button); the import preview API only"
STAFF_SCREEN = "System Administrator, /admin/users, [Nhập Nhân sự (.xlsx)]"

# The Excel files: (folder, file type of make_import_xlsx.py, screen, what to show in the demo). In the order of a demo:
# the normal case first, then warnings, then errors, then files refused as a whole.
IMPORT_FILES = [
    (GROUP_STUDENTS, "new-ok", STUDENT_NEW_SCREEN, "Normal: new families; confirm creates the students and guardian records, no accounts."),
    (GROUP_STUDENTS, "new-warning", STUDENT_NEW_SCREEN, "Warning: an age outside 6 to 10 needs the tick before confirming."),
    (GROUP_STUDENTS, "new-reuse-guardian", STUDENT_NEW_SCREEN, "Normal: a guardian already in SAWP, same data, is reused."),
    (GROUP_STUDENTS, "new-sibling-ok", STUDENT_NEW_SCREEN, "Normal: siblings in one file share one new guardian record."),
    (GROUP_STUDENTS, "new-invalid", STUDENT_NEW_SCREEN, "Errors: one row per rule of a new row; nothing is saved."),
    (GROUP_STUDENTS, "new-many-errors", STUDENT_NEW_SCREEN, "Errors: 60 rows with three mistakes, grouped by column with row counts."),
    (GROUP_STUDENTS, "new-guardian-conflict", STUDENT_NEW_SCREEN, "Errors: a stored guardian's email with another name, phone or address."),
    (GROUP_STUDENTS, "new-sibling-conflict", STUDENT_NEW_SCREEN, "Errors: siblings whose rows disagree about their shared guardian."),
    (GROUP_STUDENTS, "new-relationship-clash", STUDENT_NEW_SCREEN, "Errors: one guardian as Bố of one student and Mẹ of another; Người giám hộ is accepted."),
    (GROUP_STUDENTS, "update-ok", STUDENT_UPDATE_SCREEN, "Normal: new guardian phones; empty cells change nothing."),
    (GROUP_STUDENTS, "update-no-change", STUDENT_UPDATE_SCREEN, "Normal: the stored values again; nothing to change."),
    (GROUP_STUDENTS, "update-warning", STUDENT_UPDATE_SCREEN, "Warning: a changed guardian name needs the tick."),
    (GROUP_STUDENTS, "update-sibling-ok", STUDENT_UPDATE_SCREEN, "Normal: two siblings, the same new phone; the shared record changes once."),
    (GROUP_STUDENTS, "update-invalid", STUDENT_UPDATE_SCREEN, "Errors: unknown code, values not allowed, a code twice, an account holder's email."),
    (GROUP_STUDENTS, "update-sibling-conflict", STUDENT_UPDATE_SCREEN, "Errors: two siblings with different new phones."),
    (GROUP_STUDENTS, "update-relationship-clash", STUDENT_UPDATE_SCREEN, "Errors: one sibling changed from Bố to Mẹ while the other stays Bố."),
    (GROUP_STUDENTS, "update-large-ok", STUDENT_UPDATE_SCREEN, "Normal, large: every student of the school, many changes."),
    (GROUP_STUDENTS, "update-large-invalid", STUDENT_UPDATE_SCREEN, "Errors, large: mistakes spread through every student of the school."),
    (GROUP_STUDENTS, "student-wrong-header", STUDENT_NEW_SCREEN, "Refused: a renamed column; the message names the column."),
    (GROUP_STUDENTS, "student-header-only", STUDENT_NEW_SCREEN, "Refused: the template without data rows."),
    (GROUP_STUDENTS, "student-too-many-rows", STUDENT_NEW_SCREEN, "Refused: 5,001 rows, one over the limit."),
    (GROUP_STUDENTS, "student-long-cell", STUDENT_NEW_SCREEN, "Refused: one cell over 250 characters, named without its text."),
    (GROUP_STUDENTS, "student-not-xlsx", STUDENT_NEW_SCREEN, "Refused: a .csv file; only .xlsx is read."),
    (GROUP_CLASSES, "class-ok", CLASS_SCREEN, "Normal: classes with Teachers and students of the right age."),
    (GROUP_CLASSES, "class-warning", CLASS_SCREEN, "Warnings: a class over 35 students, an empty class, an age outside the grade."),
    (GROUP_CLASSES, "class-invalid", CLASS_SCREEN, "Errors: one row per rule of both sheets; nothing is saved."),
    (GROUP_CLASSES, "class-many-errors", CLASS_SCREEN, "Errors: 300 students without a code, one group with its row count."),
    (GROUP_CLASSES, "class-missing-sheet", CLASS_SCREEN, "Refused: the sheet HocSinh is missing."),
    (GROUP_CLASSES, "class-not-draft", CLASS_ACTIVE_SCREEN, "Refused: a valid file sent to the Active year; only a Draft year is imported."),
    (GROUP_ADMIN, "staff-ok", STAFF_SCREEN, "Normal: accounts of every role, created locked, without a password."),
    (GROUP_ADMIN, "staff-warning", STAFF_SCREEN, "Warning: an email that is on a guardian record."),
    (GROUP_ADMIN, "staff-invalid", STAFF_SCREEN, "Errors: one row per rule of a staff row; nothing is saved."),
    (GROUP_ADMIN, "staff-old-template", STAFF_SCREEN, "Refused: the old template with a username column."),
    (GROUP_ADMIN, "staff-header-only", STAFF_SCREEN, "Refused: the template without data rows."),
    (GROUP_ADMIN, "staff-too-many-rows", STAFF_SCREEN, "Refused: 1,001 rows, one over the limit."),
]


# ---------------------------------------------------------------------------------------------------------------------
# Attachments: the upload rules of the API, sample documents, and the files each upload refuses
# ---------------------------------------------------------------------------------------------------------------------

MEGABYTE = 1024 * 1024
# The longest file name an upload takes (UploadValidationHelper.MaxFileNameLength)
MAX_FILE_NAME_LENGTH = 150


class UploadRules:
    """What one upload of the API takes: the extensions, the size and the number of files (as in the code, 18/12/2026)."""

    def __init__(self, extensions, max_bytes, max_files):
        self.extensions = extensions
        self.max_bytes = max_bytes
        self.max_files = max_files


# Leave request attachments (LeaveRequestService) and administrative request files (RequestsController)
LEAVE_RULES = UploadRules([".jpg", ".jpeg", ".png", ".pdf"], 10 * MEGABYTE, 5)
REQUEST_RULES = UploadRules([".jpg", ".jpeg", ".png", ".pdf"], 10 * MEGABYTE, 5)
# Contact book post attachments (ContactBookController, EContactBookService)
CONTACT_BOOK_RULES = UploadRules([".jpg", ".jpeg", ".png", ".pdf", ".doc", ".docx", ".xls", ".xlsx"], 5 * MEGABYTE, 10)

# The first bytes each type must start with (UploadValidationHelper): the file's "signature"
PDF_SIGNATURE = b"%PDF"
PNG_SIGNATURE = b"\x89PNG\r\n\x1a\n"
JPEG_SIGNATURE = b"\xff\xd8\xff"
ZIP_SIGNATURE = b"PK\x03\x04"                          # .docx and .xlsx are zip packages
OLE2_SIGNATURE = b"\xd0\xcf\x11\xe0\xa1\xb1\x1a\xe1"   # .doc and .xls (Office 97-2003)
SIGNATURE_BY_EXTENSION = {
    ".pdf": PDF_SIGNATURE, ".png": PNG_SIGNATURE, ".jpg": JPEG_SIGNATURE, ".jpeg": JPEG_SIGNATURE,
    ".docx": ZIP_SIGNATURE, ".xlsx": ZIP_SIGNATURE, ".doc": OLE2_SIGNATURE, ".xls": OLE2_SIGNATURE,
}
# Texts the API refuses inside any upload (a script hidden in a file)
CODE_MARKERS = ["<?php", "<?=", "<script"]

# The texts of the API's refusals (UploadValidationHelper)
EMPTY_FILE_TEXT = "Vui lòng chọn tệp tin cần tải lên."
NAME_TOO_LONG_TEXT = f"Tên tệp tin không hợp lệ hoặc vượt quá {MAX_FILE_NAME_LENGTH} ký tự."
CODE_INSIDE_TEXT = "Nội dung tệp chứa mã không hợp lệ."
SIGNATURE_MISMATCH_TEXT = "Nội dung tệp không khớp với phần mở rộng định dạng hoặc tệp đã bị hư hỏng."


def upload_verdict(path, rules):
    """What the API answers to this file, by the same checks in the same order as UploadValidationHelper: "accepted",
    or the refusal text. The script never uploads the file."""
    size = path.stat().st_size
    if size == 0:
        return EMPTY_FILE_TEXT
    if size > rules.max_bytes:
        return f"Kích thước tệp không được vượt quá {rules.max_bytes // MEGABYTE}MB."
    if len(path.name) > MAX_FILE_NAME_LENGTH:
        return NAME_TOO_LONG_TEXT
    extension = path.suffix.lower()
    if extension not in rules.extensions:
        return f"Định dạng tệp không được hỗ trợ. Chỉ chấp nhận: {', '.join(rules.extensions)}."
    start = path.read_bytes()[:512]
    start_text = start.decode("latin-1").lower()
    for marker in CODE_MARKERS:
        if marker in start_text:
            return CODE_INSIDE_TEXT
    if not start.startswith(SIGNATURE_BY_EXTENSION[extension]):
        return SIGNATURE_MISMATCH_TEXT
    return "accepted"


# Sample documents: an A4 page at 150 dpi, black text on white, with a frame and a round stamp
PAGE_SIZE = (1240, 1754)
PAGE_MARGIN = 90
SAMPLE_MARK = "TÀI LIỆU MẪU - CHỈ DÙNG ĐỂ DEMO"
FONT_REGULAR = "/usr/share/fonts/truetype/dejavu/DejaVuSans.ttf"
FONT_BOLD = "/usr/share/fonts/truetype/dejavu/DejaVuSans-Bold.ttf"
TITLE_SIZE = 46
TEXT_SIZE = 30
LINE_SPACING = 52


def font(path, size):
    try:
        return ImageFont.truetype(path, size)
    except OSError:
        return ImageFont.load_default()


def sample_page(title, lines):
    """A page of a sample document: the sample mark, a title, lines of text and a stamp, all in Vietnamese."""
    page = Image.new("RGB", PAGE_SIZE, "white")
    draw = ImageDraw.Draw(page)
    width, height = PAGE_SIZE
    draw.rectangle([PAGE_MARGIN // 2, PAGE_MARGIN // 2, width - PAGE_MARGIN // 2, height - PAGE_MARGIN // 2], outline="black", width=3)
    draw.text((PAGE_MARGIN, PAGE_MARGIN), SAMPLE_MARK, fill="black", font=font(FONT_BOLD, TEXT_SIZE))
    draw.text((width // 2, PAGE_MARGIN + 140), title, fill="black", font=font(FONT_BOLD, TITLE_SIZE), anchor="mm")
    top = PAGE_MARGIN + 240
    for number, line in enumerate(lines):
        draw.text((PAGE_MARGIN, top + number * LINE_SPACING), line, fill="black", font=font(FONT_REGULAR, TEXT_SIZE))
    stamp_center = (width - 330, height - 380)
    radius = 130
    draw.ellipse([stamp_center[0] - radius, stamp_center[1] - radius, stamp_center[0] + radius, stamp_center[1] + radius],
                 outline="black", width=6)
    draw.text(stamp_center, "MẪU", fill="black", font=font(FONT_BOLD, TITLE_SIZE), anchor="mm")
    return page


def save_png(page, path):
    page.save(path, "PNG", optimize=True)


def save_jpg(page, path):
    page.save(path, "JPEG", quality=85)


def save_pdf(page, path):
    page.save(path, "PDF", resolution=150)


def save_padded_pdf(page, path, target_bytes):
    """A real PDF made larger than a limit: bytes after its end are allowed by the format and ignored by readers."""
    save_pdf(page, path)
    missing = target_bytes - path.stat().st_size
    if missing > 0:
        with path.open("ab") as stream:
            stream.write(b"\n%" + b"0" * (missing - 2))


DOCX_CONTENT_TYPES = (
    '<?xml version="1.0" encoding="UTF-8" standalone="yes"?>'
    '<Types xmlns="http://schemas.openxmlformats.org/package/2006/content-types">'
    '<Default Extension="rels" ContentType="application/vnd.openxmlformats-package.relationships+xml"/>'
    '<Default Extension="xml" ContentType="application/xml"/>'
    '<Override PartName="/word/document.xml" '
    'ContentType="application/vnd.openxmlformats-officedocument.wordprocessingml.document.main+xml"/></Types>'
)
DOCX_RELATIONSHIPS = (
    '<?xml version="1.0" encoding="UTF-8" standalone="yes"?>'
    '<Relationships xmlns="http://schemas.openxmlformats.org/package/2006/relationships">'
    '<Relationship Id="rId1" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/officeDocument" '
    'Target="word/document.xml"/></Relationships>'
)


def save_docx(title, lines, path):
    """A Word document with a title and paragraphs, written as the parts of the package (no extra library)."""
    paragraphs = [f"<w:p><w:r><w:rPr><w:b/></w:rPr><w:t>{title}</w:t></w:r></w:p>"]
    for line in [SAMPLE_MARK] + lines:
        paragraphs.append(f"<w:p><w:r><w:t xml:space=\"preserve\">{line}</w:t></w:r></w:p>")
    document = (
        '<?xml version="1.0" encoding="UTF-8" standalone="yes"?>'
        '<w:document xmlns:w="http://schemas.openxmlformats.org/wordprocessingml/2006/main"><w:body>'
        + "".join(paragraphs) + "</w:body></w:document>"
    )
    with zipfile.ZipFile(path, "w", zipfile.ZIP_DEFLATED) as package:
        package.writestr("[Content_Types].xml", DOCX_CONTENT_TYPES)
        package.writestr("_rels/.rels", DOCX_RELATIONSHIPS)
        package.writestr("word/document.xml", document)


def save_xlsx(title, header, rows, path):
    workbook = generator.Workbook()
    sheet = workbook.active
    sheet.title = "BangDiem"
    sheet.append([title])
    sheet.append([SAMPLE_MARK])
    sheet.append(header)
    for row in rows:
        sheet.append(row)
    workbook.save(path)


def convert_with_libreoffice(source, extension, path):
    """An Office 97-2003 file (.doc / .xls) converted from a .docx / .xlsx by LibreOffice; False when it is missing."""
    office = shutil.which("soffice") or shutil.which("libreoffice")
    if office is None:
        return False
    with tempfile.TemporaryDirectory() as folder:
        filter_name = {"doc": "doc:MS Word 97", "xls": "xls:MS Excel 97"}[extension]
        result = subprocess.run([office, "--headless", "--convert-to", filter_name, "--outdir", folder, str(source)],
                                capture_output=True, timeout=120)
        converted = Path(folder) / (source.stem + "." + extension)
        if result.returncode != 0 or not converted.exists():
            return False
        shutil.copyfile(converted, path)
    return True


# The sample documents of each feature (title, lines)
MEDICAL_NOTE = ("GIẤY KHÁM BỆNH", [
    "Phòng khám Nhi Khoa Ánh Dương (mẫu)",
    "Họ và tên bệnh nhi: Nguyễn Minh An",
    "Ngày sinh: 15/03/2019",
    "Chẩn đoán: Sốt siêu vi",
    "Đề nghị cho cháu nghỉ học 02 ngày để theo dõi.",
    "Hà Nội, ngày 01 tháng 12 năm 2026",
])
APPOINTMENT_NOTE = ("GIẤY HẸN TÁI KHÁM", [
    "Bệnh viện Nhi (mẫu)",
    "Bệnh nhi: Trần Gia Bảo",
    "Hẹn tái khám: 08 giờ 00, ngày 03/12/2026",
    "Gia đình đưa cháu đến đúng giờ.",
])
RESIDENCE_NOTE = ("GIẤY XÁC NHẬN CƯ TRÚ", [
    "Công an phường (mẫu)",
    "Xác nhận: hộ gia đình ông Nguyễn Văn Hùng",
    "Địa chỉ: Số 12 Phố Huế, Hai Bà Trưng, Hà Nội",
    "Dùng để bổ sung hồ sơ chuyển lớp.",
])
HANDWRITTEN_REQUEST = ("ĐƠN ĐỀ NGHỊ", [
    "Kính gửi: Ban Giám hiệu nhà trường",
    "Tôi là: Trần Thị Mai, phụ huynh em Trần Gia Bảo, lớp 2A",
    "Đề nghị nhà trường cấp giấy xác nhận học sinh.",
    "Lý do: bổ sung hồ sơ.",
])
ISSUED_CERTIFICATE = ("GIẤY XÁC NHẬN HỌC SINH", [
    "Trường Tiểu học (mẫu)",
    "Xác nhận em: Trần Gia Bảo",
    "Ngày sinh: 02/05/2019, đang học lớp 2A",
    "Năm học 2026-2027",
    "Giấy có giá trị đến hết năm học.",
])
SIGNED_DECISION = ("QUYẾT ĐỊNH CHUYỂN LỚP", [
    "Hiệu trưởng Trường Tiểu học (mẫu)",
    "Chuyển học sinh Nguyễn Minh An từ lớp 1A sang lớp 1B",
    "Ngày có hiệu lực: 07/12/2026",
    "Đã ký và đóng dấu (mẫu)",
])
CLASS_NOTICE = ("THÔNG BÁO LỚP 1A", [
    "Kính gửi quý phụ huynh lớp 1A",
    "Thứ Sáu tuần này lớp có buổi sinh hoạt ngoại khóa.",
    "Phụ huynh cho các con mặc đồng phục thể dục.",
    "Giáo viên chủ nhiệm: Nguyễn Thị Thu Trang",
])
ACTIVITY_PHOTO = ("HOẠT ĐỘNG NGOẠI KHÓA", [
    "Lớp 1A tham quan vườn rau của trường",
    "Ngày 28/11/2026",
])
WEEKLY_SCORES = ("BẢNG THEO DÕI TUẦN", ["Học sinh", "Đọc", "Viết", "Toán"],
                 [["Nguyễn Minh An", "Tốt", "Khá", "Tốt"], ["Trần Gia Bảo", "Khá", "Tốt", "Tốt"],
                  ["Lê Ngọc Chi", "Tốt", "Tốt", "Khá"]])


def make_document(maker):
    """A function that writes one sample document in one format to a path."""
    def write(path):
        title, lines = maker["document"]
        page = sample_page(title, lines)
        maker["save"](page, path)
    return write


def padded_pdf(document, target_bytes):
    def write(path):
        title, lines = document
        save_padded_pdf(sample_page(title, lines), path, target_bytes)
    return write


def text_file(text):
    def write(path):
        path.write_text(text, encoding="utf-8")
    return write


def image_as(document, image_format):
    """A sample page saved as GIF or WEBP: real images of a type the uploads do not take."""
    def write(path):
        title, lines = document
        sample_page(title, lines).save(path, image_format)
    return write


def empty_file(path):
    path.write_bytes(b"")


def docx_file(document):
    def write(path):
        title, lines = document
        save_docx(title, lines, path)
    return write


def xlsx_file(table):
    def write(path):
        title, header, rows = table
        save_xlsx(title, header, rows, path)
    return write


def office_97_file(make_source, source_extension, extension):
    def write(path):
        with tempfile.TemporaryDirectory() as folder:
            source = Path(folder) / ("source." + source_extension)
            make_source(source)
            if not convert_with_libreoffice(source, extension, path):
                raise FileNotFoundError("LibreOffice (soffice) is needed for ." + extension)
    return write


def document(doc, save):
    return make_document({"document": doc, "save": save})


def many_files(doc, count):
    """A folder of small images, one more than an upload takes at a time."""
    def write(folder):
        folder.mkdir(exist_ok=True)
        title, lines = doc
        for number in range(1, count + 1):
            save_png(sample_page(f"{title} ({number}/{count})", lines), folder / f"anh_{number:02d}.png")
    return write


# A file name of 151 characters or more, with the stem in plain letters
LONG_NAME_STEM = "giay_kham_benh_cua_hoc_sinh_nguyen_minh_an_lop_1a_nam_hoc_2026_2027_" * 3

LEAVE_SCREEN = "Parent, /parent/leave-requests, [Gửi đơn xin nghỉ mới], attachments"
REQUEST_PARENT_SCREEN = "Parent, /parent/requests, a new request, [Tệp minh chứng đính kèm]"
REQUEST_OFFICE_SCREEN = "Office Staff, /office/requests, review a document request, the issued document"
REQUEST_BOARD_SCREEN = "School Board, /board/requests, approve, [Tải lên bản văn bản đã gắn chữ ký số / đóng dấu]"
CONTACT_BOOK_SCREEN = "Teacher, /teacher/contact-book, a new post, [Tải lên tệp đính kèm]"


def attachment_cases(group, screen, rules, valid, extra_valid=()):
    """The normal files of an upload, then every kind of file it refuses. valid: (file name, writer, what it shows)."""
    limit_mb = rules.max_bytes // MEGABYTE
    over_limit = rules.max_bytes + MEGABYTE // 2
    first_document = MEDICAL_NOTE if group == GROUP_LEAVE else (CLASS_NOTICE if group == GROUP_CONTACT_BOOK else RESIDENCE_NOTE)
    cases = [(group, name, writer, screen, rules, show) for name, writer, show in list(valid) + list(extra_valid)]
    refused = [
        ("ghi_chu.txt", text_file("Ghi chú của phụ huynh: cháu bị sốt, xin cho cháu nghỉ."), "Refused: a text file, a type the upload does not take."),
        ("anh_dong.gif", image_as(first_document, "GIF"), "Refused: a GIF image, a type the upload does not take."),
        ("anh_chup.webp", image_as(first_document, "WEBP"), "Refused: a WEBP image, a type the upload does not take."),
        ("tai_lieu_gia.pdf", text_file("Đây không phải là tệp PDF, chỉ là chữ được đặt tên .pdf."), "Refused: text named .pdf; the content does not match the type."),
        ("anh_co_ma.png", text_file("<script>alert('demo')</script>"), "Refused: a script hidden in a file named .png."),
        ("tep_rong.pdf", empty_file, "Refused: an empty file."),
        (f"qua_{limit_mb}MB.pdf", padded_pdf(first_document, over_limit), f"Refused: a real PDF over the {limit_mb} MB limit."),
        (LONG_NAME_STEM[:MAX_FILE_NAME_LENGTH] + ".png", document(first_document, save_png), "Refused: a file name over 150 characters."),
    ]
    for name, writer, show in refused:
        cases.append((group, name, writer, screen, rules, show))
    count = rules.max_files + 1
    cases.append((group, f"{count}_tep_mot_luc", many_files(first_document, count), screen, rules,
                  f"Refused: {count} files chosen at once, one more than the {rules.max_files} allowed (a folder)."))
    return cases


ATTACHMENT_FILES = (
    attachment_cases(GROUP_LEAVE, LEAVE_SCREEN, LEAVE_RULES, [
        ("giay_kham_benh.jpg", document(MEDICAL_NOTE, save_jpg), "Normal: a photo of a medical note (JPG)."),
        ("giay_hen_tai_kham.png", document(APPOINTMENT_NOTE, save_png), "Normal: a scan of an appointment note (PNG)."),
        ("giay_kham_benh.pdf", document(MEDICAL_NOTE, save_pdf), "Normal: the medical note as a PDF."),
    ])
    + attachment_cases(GROUP_REQUESTS, REQUEST_PARENT_SCREEN, REQUEST_RULES, [
        ("giay_xac_nhan_cu_tru.pdf", document(RESIDENCE_NOTE, save_pdf), "Normal: a Parent's supporting document for a class transfer (PDF)."),
        ("don_de_nghi_viet_tay.jpg", document(HANDWRITTEN_REQUEST, save_jpg), "Normal: a photo of a handwritten request (JPG)."),
        ("anh_giay_to.png", document(RESIDENCE_NOTE, save_png), "Normal: a picture of a document (PNG)."),
    ], extra_valid=[
        ("giay_xac_nhan_hoc_sinh.pdf", document(ISSUED_CERTIFICATE, save_pdf), f"Normal: the document Office Staff issue ({REQUEST_OFFICE_SCREEN})."),
        ("quyet_dinh_chuyen_lop_da_ky.pdf", document(SIGNED_DECISION, save_pdf), f"Normal: the signed decision of the School Board ({REQUEST_BOARD_SCREEN})."),
    ])
    + attachment_cases(GROUP_CONTACT_BOOK, CONTACT_BOOK_SCREEN, CONTACT_BOOK_RULES, [
        ("thong_bao_lop.pdf", document(CLASS_NOTICE, save_pdf), "Normal: a class notice (PDF)."),
        ("anh_hoat_dong.jpg", document(ACTIVITY_PHOTO, save_jpg), "Normal: a photo of a class activity (JPG)."),
        ("anh_hoat_dong.png", document(ACTIVITY_PHOTO, save_png), "Normal: the same picture as PNG."),
        ("thong_bao_lop.docx", docx_file(CLASS_NOTICE), "Normal: the notice as a Word document (DOCX)."),
        ("bang_theo_doi_tuan.xlsx", xlsx_file(WEEKLY_SCORES), "Normal: a weekly table as an Excel file (XLSX)."),
        ("thong_bao_lop.doc", office_97_file(docx_file(CLASS_NOTICE), "docx", "doc"), "Normal: Word 97-2003 (DOC)."),
        ("bang_theo_doi_tuan.xls", office_97_file(xlsx_file(WEEKLY_SCORES), "xlsx", "xls"), "Normal: Excel 97-2003 (XLS)."),
    ])
)


def read_arguments():
    parser = argparse.ArgumentParser(description="Creates every file needed to demo the uploads of SAWP.")
    parser.add_argument("--out", type=Path, default=None, help="output folder (default: a new timestamped folder)")
    parser.add_argument("--check", action="store_true", help="send each Excel file to its import preview (saves nothing)")
    return parser.parse_args()


def expected_summary(spec):
    """What the preview should give for the whole file, in a few words."""
    if spec["refused"]:
        return f"Refused as a whole: \"{spec['refused']}\""
    counts = {generator.OK: 0, generator.WARNING: 0, generator.ERROR: 0}
    for item in spec["expected"]:
        if item["result"] in counts:
            counts[item["result"]] += 1
    parts = [f"{counts[generator.OK]} OK"]
    if counts[generator.WARNING]:
        parts.append(f"{counts[generator.WARNING]} warning")
    if counts[generator.ERROR]:
        parts.append(f"{counts[generator.ERROR]} error (file refused at confirm)")
    for warning in spec["warnings"]:
        parts.append(f"file warning \"{warning}\"")
    return ", ".join(parts)


def write_index(folder, made, skipped, made_at):
    """README.md of the folder: per feature group, every file with its screen, what it shows and the expected result."""
    lines = [
        "# Demo files for the uploads of SAWP",
        "",
        f"Made {made_at} UTC by `docs/demo/make_demo_files.py`. The Excel files fit the database of the",
        "running API as it was then: make them again after a reset or after confirming an import. Each Excel file has a",
        "last sheet \"Expected\" with the result of every row; the imports do not read it. The images and PDFs are sample",
        "documents with made-up names. The expected result of an attachment follows the upload rules of the API; the",
        "browser refuses some of them before uploading, with its own message.",
    ]
    groups = []
    for item in made:
        if item["group"] not in groups:
            groups.append(item["group"])
    for group in sorted(groups):
        lines += ["", f"## {group}", "", "| File | Screen | What it shows | Expected |", "|---|---|---|---|"]
        for item in made:
            if item["group"] == group:
                lines.append(f"| `{item['name']}` | {item['screen']} | {item['show']} | {item['expected']} |")
    if skipped:
        lines += ["", "## Not made", ""]
        for name, reason in skipped:
            lines.append(f"- `{name}`: {reason}")
    (folder / "README.md").write_text("\n".join(lines) + "\n", encoding="utf-8")


class GroupNumbers:
    """The next file number of each feature group folder: 01, 02, ..."""

    def __init__(self):
        self.next_by_group = {}

    def next(self, group):
        number = self.next_by_group.get(group, 1)
        self.next_by_group[group] = number + 1
        return f"{number:02d}"


def make_import_files(folder, numbers, made, skipped, check):
    """The Excel files of the three imports. Returns how many differ from their import preview (with --check)."""
    office = generator.Api()
    office.sign_in(generator.OFFICE_EMAIL)
    admin = generator.Api()
    admin.sign_in(generator.ADMIN_EMAIL)
    apis = {generator.OFFICE_EMAIL: office, generator.ADMIN_EMAIL: admin}
    students = office.all_students()
    data = generator.Data(students, datetime.now(), generator.DEFAULT_ROWS)
    data.school = generator.SchoolData(office, admin, data)
    print(f"API {office.base}: {len(students)} students, {len(data.school.users)} accounts, "
          f"{len(data.school.years)} school years")

    differing = 0
    for group, name, screen, show in IMPORT_FILES:
        import_name, mode, prepare = generator.FILE_TYPES[name]
        try:
            prepared = prepare(data)
        except generator.CannotPrepare as reason:
            print(f"[skipped] {name}: {reason}")
            skipped.append((name, str(reason)))
            continue
        spec = prepared
        # Most student types give rows; the types of files refused as a whole give the finished file
        if import_name == generator.STUDENT_IMPORT and isinstance(prepared, list):
            spec = generator.student_spec(mode, prepared)
        group_folder = folder / group
        group_folder.mkdir(exist_ok=True)
        extension = spec.get("extension", "xlsx")
        path = group_folder / f"{numbers.next(group)}_{name}.{extension}"
        generator.write_file(path, spec)
        expected = expected_summary(spec)
        status = "created"
        if check:
            differences = generator.check_file(apis, path, spec)
            status = "checked"
            if differences:
                differing += 1
                status = "DIFFERS"
                expected += " (the preview differs)"
            for difference in differences:
                print(f"    {difference}")
        print(f"[{status}] {path.relative_to(folder)}: {expected}")
        made.append({"group": group, "name": path.name, "screen": screen, "show": show, "expected": expected})
    return differing


def make_attachment_files(folder, numbers, made, skipped):
    """The images, PDFs and Office files of the uploads, each checked against the upload rules of the API."""
    for group, name, write, screen, rules, show in ATTACHMENT_FILES:
        group_folder = folder / group
        group_folder.mkdir(exist_ok=True)
        path = group_folder / f"{numbers.next(group)}_{name}"
        try:
            write(path)
        except FileNotFoundError as reason:
            print(f"[skipped] {group}/{name}: {reason}")
            skipped.append((f"{group}/{name}", str(reason)))
            continue
        if path.is_dir():
            files = sorted(path.iterdir())
            verdicts = {upload_verdict(one, rules) for one in files}
            expected = f"{len(files)} files, each one {', '.join(sorted(verdicts))}; together refused (at most {rules.max_files})"
        else:
            verdict = upload_verdict(path, rules)
            expected = "Accepted" if verdict == "accepted" else f"Refused: \"{verdict}\""
            refused_on_purpose = show.startswith("Refused")
            if refused_on_purpose == (verdict == "accepted"):
                expected += " (NOT WHAT THE FILE IS MADE FOR)"
        print(f"[created] {path.relative_to(folder)}: {expected}")
        made.append({"group": group, "name": path.name, "screen": screen, "show": show, "expected": expected})


def main():
    arguments = read_arguments()
    made_at = datetime.now(timezone.utc).strftime("%Y-%m-%d_%H-%M")
    folder = arguments.out or DEFAULT_OUTPUT_ROOT / made_at
    folder.mkdir(parents=True, exist_ok=True)

    numbers = GroupNumbers()
    made = []
    skipped = []
    differing = make_import_files(folder, numbers, made, skipped, arguments.check)
    make_attachment_files(folder, numbers, made, skipped)

    write_index(folder, made, skipped, made_at)
    print(f"{len(made)} files and README.md in {folder}; {len(skipped)} not made")
    if differing:
        print(f"{differing} Excel files differ from what the preview gives")
        return 1
    return 0


if __name__ == "__main__":
    sys.exit(main())
