#!/usr/bin/env python3
"""Full demo seeder: fills the operational data through the API, day by day, on the dev school clock.

Run after the API has started on a fresh database (start-fresh.sh does this). The database bootstrap
(DbInitializer) only creates roles, the demo accounts, the school year and the classes 1A-1C when Seed:DemoData is
false (the default). Everything else is created here through the API, moving the school clock
(POST /api/dev/clock) to each school day, so the dates are real business dates and the timestamps the app records
match them.

All demo data comes from SAWP.Backend/Infrastructure/Data/SeedData/demo-data.yaml, the file the C# DbInitializer
(Seed:DemoData = true) reads too. Both apply the same rules (no random numbers), so they create the same students,
lunch registrations, attendance, leave requests, dish catalog and weekly menus. The contact notes, contact-book
evaluations, announcements, requests and the demo-day items are made only by this script.

Needs PyYAML (pip install pyyaml).

Usage: python3 docs/demo/seed_demo_via_api.py [--api http://localhost:5299/api] [--demo-time 2026-12-01T07:30:00]
                                              [--parallel 8]

Requests that do not depend on each other (the attendance sheets of one session, the evaluations of one class, the lunch
registrations) are sent several at a time; everything else, and every move of the school clock, waits for the requests
before it. --parallel 1 sends one request at a time.

The script talks to the API directly over IPv4: proxy settings of the shell (HTTP_PROXY, HTTPS_PROXY, ALL_PROXY) are
ignored, and a host name such as "localhost" is replaced by its IPv4 address (127.0.0.1).
"""
import argparse
import datetime as dt
import json
import os
import socket
import sys
import urllib.error
import urllib.parse
import urllib.request
from concurrent.futures import ThreadPoolExecutor

try:
    import yaml
except ImportError:
    sys.exit("PyYAML is missing: pip install pyyaml")

DATA_FILE = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", "SAWP.Backend",
                         "Infrastructure", "Data", "SeedData", "demo-data.yaml")
if not os.path.isfile(DATA_FILE):
    sys.exit(f"Demo data file not found: {os.path.normpath(DATA_FILE)}\n"
             "Expected <repo>/SAWP.Backend/Infrastructure/Data/SeedData/demo-data.yaml, two levels above docs/demo/.")
with open(DATA_FILE, encoding="utf-8") as f:
    DATA = yaml.safe_load(f)

PASSWORD = DATA["password"]
TODAY_STAMP = "T00:00:00"
ACCOUNTS = {a["email"]: a for a in DATA["accounts"]}
DEFAULT_PARALLEL_REQUESTS = 8                # how many independent requests are sent at the same time
PARENT_EMAIL = "parent1@gmail.com"           # the demo Parent of HS001


def parse_date(text):
    return dt.date.fromisoformat(text)


START = parse_date(DATA["history"]["start"])
END = parse_date(DATA["history"]["end"])
HOLIDAYS = {parse_date(k): v for k, v in DATA["history"]["holidays"].items()}
MAKEUP_SATURDAYS = {parse_date(k): v for k, v in DATA["history"]["makeup_saturdays"].items()}
CLASS_TEACHER = {c["name"]: c["teacher"] for c in DATA["classes"]}


# ----- Rules (the same as DemoSeedData.cs) -----
def fmt(template, n):
    """Formats n like C# string.Format: "{0:000}" pads with zeros to the number of zeros."""
    import re
    return re.sub(r"\{0(?::(0+))?\}", lambda m: str(n).zfill(len(m.group(1) or "")), template)



def pick(pool_name, rule, n):
    pool = DATA["students"]["pools"][pool_name]
    return pool[(n * rule.get("mul", 1) + rule.get("add", 0)) % len(pool)]


def class_of(n):
    """The class of student n, or None for a student without a class (after the students of the classes)."""
    upto = 0
    for c in DATA["classes"]:
        upto += c["students"]
        if n <= upto:
            return c
    return None


ASSIGNED_COUNT = sum(c["students"] for c in DATA["classes"])
STUDENT_COUNT = ASSIGNED_COUNT + DATA["students"]["unassigned"]["count"]


def guardian_owner(n):
    """The student whose guardian record student n uses: itself, or its sibling's (a student has one guardian)."""
    for link in DATA["students"]["sibling_links"]:
        if link["student"] == n:
            return guardian_owner(link["guardian_of"])
    return n


def guardian_of(n):
    """The one guardian of student n: a sibling's guardian, a demo Parent account, or one generated from the rules."""
    owner = guardian_owner(n)
    if owner != n:
        return guardian_of(owner)
    for child in DATA["students"]["parent_children"]:
        if child["n"] == n:
            account = ACCOUNTS[child["account"]]
            return {
                "fullName": account["name"], "phoneNumber": account.get("phone") or "", "email": account["email"],
                "occupation": account["guardian"]["occupation"], "address": account["guardian"]["address"],
                "relationship": child["relationship"], "isPrimaryContact": True,
            }
    g = DATA["students"]["guardian"]
    return {
        "fullName": f"{pick('guardian_prefix', g['name']['prefix'], n)} {pick('given', g['name']['given'], n)}",
        "phoneNumber": pick("phones", g["phone"], n),
        "email": None if n % g["no_email_every"] == 0 else fmt(g["email_format"], n),
        "occupation": pick("occupations", g["occupation"], n),
        "address": pick("areas", g["address"], n),
        "relationship": g["relationship_cycle"][n % len(g["relationship_cycle"])],
        "isPrimaryContact": True,
    }


def student_rows():
    """Student number -> generated student and guardian fields. "class" is None for a student without a class."""
    rules = DATA["students"]
    rows = {}
    for n in range(1, STUDENT_COUNT + 1):
        cls = class_of(n)
        if cls is None:
            grade = rules["unassigned"]["grade"]
        else:
            grade = cls["grade"]
        year = parse_date(DATA["school_year"]["start"]).year - (grade + 5)
        special = rules["special_needs_every"] > 0 and n % rules["special_needs_every"] == 0
        rows[n] = {
            "code": fmt(rules["code_format"], n),
            "class": None if cls is None else cls["name"],
            "body": {
                "studentCode": fmt(rules["code_format"], n),
                "fullName": f"{pick('surnames', rules['name']['surname'], n)} {pick('middle', rules['name']['middle'], n)} {pick('given', rules['name']['given'], n)}",
                "dateOfBirth": dt.date(year, (n * rules["birth"]["month_mul"]) % 12 + 1, (n * rules["birth"]["day_mul"]) % 28 + 1).isoformat() + TODAY_STAMP,
                "gender": "Nam" if rules["gender_male_if_odd"] and n % 2 == 1 else "Nữ",
                "status": "Active",
                "residentialArea": pick("areas", rules["area"], n),
                "isSpecialNeeds": special,
                "specialNeedsNotes": rules["special_needs_note"] if special else None,
                "initialGuardian": guardian_of(n),
            },
        }
    return rows


def lunch_registered(n):
    """Whether student n eats at school; students without a class are not registered."""
    if n > ASSIGNED_COUNT:
        return False
    every = DATA["lunch"]["not_registered_every"]
    return every <= 0 or n % every != 0


def attendance_status(n, d, s):
    """Status of student n on school day d (0-based), session s (0 morning, 1 afternoon)."""
    leave = DATA["leave"]
    if n == leave["student"] and d in leave["day_indices"]:
        return "ExcusedAbsence"
    a = DATA["attendance"]
    fa = a["frequent_absentee"]
    modulus = fa["modulus"] if n % fa["n_mod"] == fa["n_rem"] else fa["low_modulus"]
    if (n * 7 + d * 13 + s * 5) % modulus == 0:
        return "ExcusedAbsence" if (n + d) % a["excused_if"]["mod"] < a["excused_if"]["below"] else "UnexcusedAbsence"
    if (n * 3 + d * 5 + s * 11) % a["late_modulus"] == 0:
        return "Late"
    return "Present"


def ipv4_address_url(url):
    """The same URL with its host name replaced by the host's IPv4 address.

    "localhost" can resolve to the IPv6 address ::1 first, and an API that listens only on IPv4 is then not reached.
    Example: "http://localhost:5299/api" -> "http://127.0.0.1:5299/api". A host that is already an IPv4 address is
    kept as it is.
    """
    parts = urllib.parse.urlsplit(url)
    host = parts.hostname
    if host is None:
        return url
    port = parts.port
    if port is None:
        port = 443 if parts.scheme == "https" else 80
    # Ask only for IPv4 addresses (AF_INET); the first one is used
    addresses = socket.getaddrinfo(host, port, socket.AF_INET, socket.SOCK_STREAM)
    ipv4_address = addresses[0][4][0]
    return urllib.parse.urlunsplit((parts.scheme, f"{ipv4_address}:{port}", parts.path, parts.query, parts.fragment))


# An opener without proxies: the API runs on this computer, so HTTP_PROXY / HTTPS_PROXY / ALL_PROXY settings of the
# shell are ignored (an empty ProxyHandler turns off the proxies urllib would read from the environment).
DIRECT_OPENER = urllib.request.build_opener(urllib.request.ProxyHandler({}))


class Api:
    def __init__(self, base, parallel_requests=DEFAULT_PARALLEL_REQUESTS):
        self.base = ipv4_address_url(base.rstrip("/"))
        self.parallel_requests = parallel_requests
        self.errors = []
        self.counts = {}

    def call(self, method, path, token=None, body=None):
        """Sends a JSON request. Returns (ok, data_or_message). Failures are recorded, never raised."""
        data = None if body is None else json.dumps(body).encode("utf-8")
        return self.send(method, path, token, data, "application/json")

    def call_all(self, requests):
        """Sends JSON requests that do not depend on each other, several at a time, and waits for all of them.
        `requests` is a list of (method, path, token, body). Returns how many succeeded."""
        succeeded = 0
        with ThreadPoolExecutor(max_workers=self.parallel_requests) as pool:
            running = []
            for method, path, token, body in requests:
                running.append(pool.submit(self.call, method, path, token, body))
            for request in running:
                ok, _ = request.result()
                if ok:
                    succeeded += 1
        return succeeded

    def upload(self, path, token, file_name, content, content_type):
        """Sends one file as the form field "file" (multipart/form-data), as the browser does."""
        boundary = "----sawp-demo-seed-boundary"
        head = (f"--{boundary}\r\n"
                f'Content-Disposition: form-data; name="file"; filename="{file_name}"\r\n'
                f"Content-Type: {content_type}\r\n\r\n").encode("utf-8")
        tail = f"\r\n--{boundary}--\r\n".encode("utf-8")
        return self.send("POST", path, token, head + content + tail, "multipart/form-data; boundary=" + boundary)

    def send(self, method, path, token, data, content_type):
        req = urllib.request.Request(self.base + path, data=data, method=method)
        req.add_header("Content-Type", content_type)
        if token:
            req.add_header("Authorization", "Bearer " + token)
        try:
            with DIRECT_OPENER.open(req, timeout=60) as resp:
                raw = resp.read().decode("utf-8") or "null"
                payload = json.loads(raw)
                return True, (payload.get("data") if isinstance(payload, dict) and "data" in payload else payload)
        except urllib.error.HTTPError as e:
            text = e.read().decode("utf-8", "replace")
            msg = text[:300]
            try:
                msg = json.loads(text).get("message") or msg
            except Exception:
                pass
            self.errors.append(f"{method} {path}: HTTP {e.code} {msg}")
            return False, msg
        except Exception as e:  # network errors
            self.errors.append(f"{method} {path}: {e}")
            return False, str(e)

    def count(self, key, n=1):
        self.counts[key] = self.counts.get(key, 0) + n

    def login(self, email):
        ok, data = self.call("POST", "/Auth/login", body={"email": email, "password": PASSWORD})
        if not ok:
            sys.exit(f"Cannot sign in as {email}: {data}")
        return data["token"]

    def set_clock(self, when):
        ok, data = self.call("POST", "/dev/clock", body={"schoolTime": when.strftime("%Y-%m-%dT%H:%M:%S")})
        if not ok:
            sys.exit("Dev clock is not available (Development only): " + str(data))


def school_days():
    days, d = [], START
    while d <= END:
        if d in MAKEUP_SATURDAYS or (d.weekday() < 5 and d not in HOLIDAYS):
            days.append(d)
        d += dt.timedelta(days=1)
    return days


def new_id(data):
    """The id of a created resource: the API returns either the bare id or an object with an id."""
    if isinstance(data, int):
        return data
    if isinstance(data, dict):
        return data.get("id")
    return None


def iso(d):
    return d.strftime("%Y-%m-%d") + TODAY_STAMP


# The school's time zone is UTC+7 (Vietnam, no daylight saving time).
SCHOOL_UTC_OFFSET = dt.timedelta(hours=7)


def utc_iso(school_time):
    """A school time as a UTC instant ("...Z"), the way the browser sends a time the user picked.
    A time without a zone would be read as UTC, seven hours late."""
    return (school_time - SCHOOL_UTC_OFFSET).strftime("%Y-%m-%dT%H:%M:%S") + "Z"


# A one-page PDF: the document file Office Staff upload before sending a document request to the Board (MSG261)
# or issuing it to the Parent.
DRAFT_DOCUMENT_PDF = (
    b"%PDF-1.4\n1 0 obj<</Type/Catalog/Pages 2 0 R>>endobj\n"
    b"2 0 obj<</Type/Pages/Kids[3 0 R]/Count 1>>endobj\n"
    b"3 0 obj<</Type/Page/Parent 2 0 R/MediaBox[0 0 595 842]>>endobj\n"
    b"trailer<</Root 1 0 R>>\n%%EOF\n")


def dump_rules():
    """Prints every generated student with its lunch and attendance rules; DemoSeedDataTests.cs prints the same lines."""
    days = school_days()
    letter = {"Present": "P", "ExcusedAbsence": "E", "UnexcusedAbsence": "U", "Late": "L"}
    print(f"days|{len(days)}|{days[0].isoformat()}|{days[-1].isoformat()}")
    for n, row in student_rows().items():
        b, g = row["body"], row["body"]["initialGuardian"]
        att = ""
        if row["class"] is not None:
            att = "".join(letter[attendance_status(n, d, s)] for d in range(len(days)) for s in (0, 1))
        print("|".join([str(n), b["studentCode"], b["fullName"], b["dateOfBirth"][:10], b["gender"], b["residentialArea"],
                        str(b["isSpecialNeeds"]).lower(), g["fullName"], g["phoneNumber"], g["email"] or "-",
                        g["occupation"], g["address"], str(g["relationship"]), row["class"] or "-",
                        str(lunch_registered(n)).lower(), att]))


def at(day, hour, minute=0):
    """The school time `hour:minute` on `day`."""
    return dt.datetime.combine(day, dt.time(hour, minute))


def is_same_month(a, b):
    return a.year == b.year and a.month == b.month


def demo_days(history_days):
    """The school days around the demo day: the history, then the demo day and the weekdays after it, at least to the
    end of the demo day's month. Returns (all days, index of the demo day)."""
    demo_day = dt.datetime.fromisoformat(DATA["history"]["demo_time"]).date()
    days = list(history_days)
    ahead = DATA["demo_day"]["lunch_days_ahead"] + 5
    d = demo_day
    while ahead > 0 or is_same_month(d, demo_day):
        if d.weekday() < 5 and d not in HOLIDAYS:
            days.append(d)
            ahead -= 1
        d += dt.timedelta(days=1)
    return days, days.index(demo_day)


def request_id(api, token, request_number):
    """The id of the administrative request with this number, from the Parent's own request list."""
    ok, mine = api.call("GET", "/Requests/my-requests", token)
    for item in (mine or []) if ok else []:
        if item.get("requestNumber") == request_number:
            return item.get("id")
    api.errors.append(f"request {request_number} not found in the Parent's list")
    return None


def items_of(data):
    """The list of a response that is either a list or a page ({"items": [...]})."""
    if isinstance(data, list):
        return data
    if isinstance(data, dict):
        return data.get("items") or []
    return []


def main():
    if "--dump-rules" in sys.argv:
        dump_rules()
        return
    ap = argparse.ArgumentParser()
    ap.add_argument("--api", default="http://localhost:5299/api")
    ap.add_argument("--demo-time", default=DATA["history"]["demo_time"])
    ap.add_argument("--parallel", type=int, default=DEFAULT_PARALLEL_REQUESTS,
                    help="independent requests sent at the same time (default: %(default)s)")
    args = ap.parse_args()
    if args.parallel < 1:
        ap.error("--parallel must be at least 1")

    api = Api(args.api, args.parallel)
    print(f"API: {api.base} (direct IPv4 connection, proxy settings ignored)")
    days = school_days()

    print("Signing in ...")
    office = api.login("giaovu@sawp.edu.vn")
    board = api.login("hieutruong@sawp.edu.vn")
    kitchen = api.login("kitchen1@sawp.edu.vn")
    parent_tokens = {}
    for account in DATA["accounts"]:
        if account["role"] == "Parent":
            parent_tokens[account["email"]] = api.login(account["email"])
    parent1 = parent_tokens[PARENT_EMAIL]

    ok, existing = api.call("GET", "/Students?pageSize=1", office)
    if ok and (existing or {}).get("totalCount", len((existing or {}).get("items", []))) > 0:
        sys.exit("The database already has students, so the API seeded the demo data itself (Seed:DemoData = true).\n"
                 "Remove \"DemoData\": true from SAWP.Backend/API/appsettings.Local.json (off by default), drop the database "
                 "(docs/demo/reset-db.sh), restart the API and run this script again.")

    # ----- 1. Master data: calendar, classes, students, guardians -----
    # Office Staff keep the school calendar (UC-20)
    print("Calendar ...")
    api.set_clock(at(START, 7))
    for d, note in HOLIDAYS.items():
        api.call("PUT", "/Admin/calendar/day", office, {"date": iso(d), "isSchoolDay": False, "note": note})
        api.count("calendar_holiday")
    for d, note in MAKEUP_SATURDAYS.items():
        api.call("PUT", "/Admin/calendar/day", office, {"date": iso(d), "isSchoolDay": True, "note": note})
        api.count("calendar_makeup")

    print("Classes ...")
    ok, years = api.call("GET", "/Classes/school-years", office)
    year_id = next(y["id"] for y in years if y["yearName"] == DATA["school_year"]["name"])
    ok, classes = api.call("GET", "/Classes", office)
    class_ids = {c["className"]: c["id"] for c in classes if c["schoolYearId"] == year_id}
    for spec in DATA["classes"]:
        name = spec["name"]
        if name not in class_ids:
            ok, cid = api.call("POST", "/Classes", office, {
                "schoolYearId": year_id, "className": name, "grade": spec["grade"],
                "capacity": spec["capacity"]})
            if ok:
                class_ids[name] = cid if isinstance(cid, int) else cid.get("id")
                api.count("class")

    # Homeroom teachers for the active year: assign the teacher of each class that has none yet.
    ok, eligible = api.call("GET", "/Classes/eligible-teachers", office)
    staff_by_code = {t["staffCode"]: t for t in (eligible or [])}
    homeroom_of = {c["className"]: c.get("homeroomTeacherUserId") for c in classes if c["schoolYearId"] == year_id}
    teacher_tokens = {}
    for cname, cid in class_ids.items():
        n = CLASS_TEACHER.get(cname)
        if n is None:
            continue
        teacher_tokens[cname] = api.login(f"teacher{n}@sawp.edu.vn")
        staff = staff_by_code.get(f"GV{n:03d}")
        if staff and homeroom_of.get(cname) is None:
            ok, _ = api.call("POST", f"/Classes/{cid}/assign-homeroom-teacher", office, {
                "staffProfileId": staff["staffProfileId"], "teacherUserId": staff["userId"],
                "effectiveDate": iso(START)})
            api.count("homeroom_assigned", 1 if ok else 0)

    # A student is created without a class (OVR-18) and with one guardian; a sibling gets its sibling's guardian
    # (matched by email), a child of a demo Parent account the account's guardian record.
    print("Students and guardians ...")
    rows = student_rows()
    created = {}  # student number -> (student_id, class name or None)
    for n, row in rows.items():
        ok, data = api.call("POST", "/Students", office, row["body"])
        if ok:
            api.count("student")
            created[n] = (data["id"], row["class"])

    # Class placement (UC-18): every student of a class at once; the unassigned students stay without a class
    print("Class placement ...")
    for cname, cid in class_ids.items():
        ids = []
        for n, (sid, student_class) in created.items():
            if student_class == cname:
                ids.append(sid)
        if ids:
            ok, _ = api.call("POST", f"/Classes/{cid}/assign-students", office, {"studentIds": ids})
            api.count("students_placed", len(ids) if ok else 0)
    demo_child = created.get(DATA["leave"]["student"], (None,))[0]

    # ----- 2. Lunch service days and registrations (before the first day), also for the days after the demo day -----
    print("Lunch service days and registrations ...")
    all_days, demo_index = demo_days(days)
    demo_day = all_days[demo_index]
    lunch_ahead = all_days[demo_index:demo_index + DATA["demo_day"]["lunch_days_ahead"]]
    rest_of_month = [d for d in all_days[demo_index:] if is_same_month(d, demo_day)]
    registered_days = days + lunch_ahead
    whole_month_days = days + rest_of_month
    # Lunch is served on every day somebody is registered for: the longer of the two lists
    lunch_days = max(registered_days, whole_month_days, key=len)
    api.set_clock(at(START - dt.timedelta(days=4), 7))
    menus = DATA["lunch"]["menus"]
    for m, menu in enumerate(menus):  # one call per menu: the days that share a remark
        dates = [iso(d) for i, d in enumerate(lunch_days) if i % len(menus) == m]
        ok, _ = api.call("PUT", "/Lunch/service-days", kitchen, {
            "dates": dates, "isServing": True, "cutoffTime": DATA["lunch"]["cutoff"], "remarks": menu})
        api.count("service_days", len(dates) if ok else 0)
    seed_menus(api, kitchen, lunch_days)
    registrations = []
    for n, (sid, _) in created.items():
        if not lunch_registered(n):
            continue
        student_days = registered_days
        if n in DATA["demo_day"]["lunch_whole_month_students"]:
            student_days = whole_month_days
        # One standard lunch for every registered student (OVR-14): no meal type, no diet remark
        registrations.append(("POST", "/Lunch/register-batch", kitchen,
                              {"studentId": sid, "dates": [iso(d) for d in student_days]}))
    api.count("lunch_registration", api.call_all(registrations))

    # ----- 3. Approved leave requests of the demo child (parent1 sends, its homeroom teacher approves) -----
    if demo_child:
        for i in DATA["leave"]["day_indices"]:
            d = days[i]
            api.set_clock(at(d - dt.timedelta(days=1), 18))
            ok, rid = api.call("POST", "/LeaveRequests", parent1, {
                "studentId": demo_child, "startDate": iso(d), "endDate": iso(d), "session": "FullDay",
                "keepLunchService": False, "reason": DATA["leave"]["reason"]})
            if ok and new_id(rid):
                api.count("leave_request")
                api.set_clock(at(d, 7))
                ok, _ = api.call("PUT", f"/LeaveRequests/{new_id(rid)}/review", teacher_tokens["1A"], {
                    "isApproved": True, "isForwardToSchoolBoard": False, "isRequestMoreInfo": False,
                    "reviewerNotes": DATA["leave"]["reviewer_notes"]})
                api.count("leave_approved", 1 if ok else 0)

    # ----- 4. Daily loop: attendance by the homeroom teachers, contact notes, lunch lock, weekly contact book -----
    print(f"Daily loop over {len(days)} school days ...")
    rosters = {}
    for cname, cid in class_ids.items():
        ok, data = api.call("GET", f"/Classes/{cid}/roster", office)
        rosters[cname] = [s["studentId"] for s in (data or {}).get("students", [])] if ok else []

    n_of_sid = {sid: n for n, (sid, _) in created.items()}
    last_note_1a = None  # a contact note of class 1A, superseded on the demo day
    week_no = 0
    last_week = None
    for d_idx, day in enumerate(days):
        iso_week = day.isocalendar()[1]
        if iso_week != last_week:
            last_week = iso_week
            week_no += 1
        for s_idx, session in enumerate(("Morning", "Afternoon")):
            api.set_clock(at(day, 7) if session == "Morning" else at(day, 13, 30))
            sheets = []
            for cname, cid in class_ids.items():
                if cname not in teacher_tokens:
                    continue
                entries = []
                for sid in rosters.get(cname, []):
                    status = attendance_status(n_of_sid[sid], d_idx, s_idx) if sid in n_of_sid else "Present"
                    entry = {"studentId": sid, "status": status, "remarks": None}
                    if status == "ExcusedAbsence":
                        entry["remarks"] = DATA["attendance"]["excused_remarks"]
                    elif status == "Late":
                        entry["remarks"] = DATA["attendance"]["late_remarks"]
                    entries.append(entry)
                sheets.append(("PUT", f"/Attendance/classes/{cid}/sheet", teacher_tokens[cname], {
                    "date": iso(day), "session": session, "entries": entries, "correctionReason": None}))
            api.count("attendance_sheet", api.call_all(sheets))

        # Contact notes by the homeroom Teacher on the unexcused absences of the day (OVR-10). About 10% are left
        # open for the Office Staff follow-up (UC-24).
        api.set_clock(at(day, 16))
        ok, pending = api.call("GET", "/Attendance/absences-without-contact-note", office)
        cn = DATA["activity"]["contact_notes"]
        todays = [r for r in items_of(pending) if r.get("date", "")[:10] == day.isoformat()]
        for i, rec in enumerate(todays, 1):
            if i % cn["skip_every"] == 0:  # left open for the Office follow-up
                continue
            token = teacher_tokens.get(rec.get("className"), office)
            outcome = "NotReached" if i % cn["not_reached_every"] == 0 else "Reached"
            ok, note = api.call("POST", f"/Attendance/records/{rec['recordId']}/contact-notes", token, {
                "contactedAt": utc_iso(at(day, 15)),
                "channel": ["Phone", "Zalo"][i % 2], "outcome": outcome,
                "note": "Đã liên hệ phụ huynh qua điện thoại." if outcome == "Reached" else "Chưa liên lạc được."})
            api.count("contact_note", 1 if ok else 0)
            if ok and rec.get("className") == "1A" and new_id(note):
                last_note_1a = new_id(note)

        # Lock the day's meal list after the afternoon session.
        api.call("POST", "/Lunch/lock-day", kitchen, {"date": iso(day), "notes": "Khóa suất ăn cuối ngày."})
        api.count("lunch_locked")

        # Weekly evaluations on Friday (BR-61), then the weekly class post, by each class's homeroom teacher.
        if day.weekday() == 4 and day != days[-1]:
            for cname, cid in class_ids.items():
                if cname not in teacher_tokens:
                    continue
                act = DATA["activity"]
                evaluations = []
                for sid in rosters.get(cname, []):
                    evaluations.append(("POST", "/contact-book/evaluations", teacher_tokens[cname], {
                        "studentId": sid, "classId": cid, "evaluationDate": iso(day),
                        "weekNumber": week_no, "rating": act["ratings"][(sid + week_no) % len(act["ratings"])],
                        "badges": [act["badges"][(sid + week_no) % len(act["badges"])], act["badges"][(sid + week_no + 2) % len(act["badges"])]],
                        "teacherNote": act["teacher_notes"][(sid + week_no) % len(act["teacher_notes"])],
                        "privateRemind": None}))
                api.count("evaluation", api.call_all(evaluations))
                api.call("POST", f"/contact-book/classes/{cid}/evaluations/finalize-week", teacher_tokens[cname])
                ok, _ = api.call("POST", "/contact-book/posts", teacher_tokens[cname], {
                    "classId": cid, "title": f"Nhận xét tuần {week_no}",
                    "content": f"Lớp {cname} hoàn thành tuần {week_no}: các bạn chăm chỉ, cần nhắc nhở thêm về nề nếp.",
                    "category": "General", "isPinned": week_no == 1, "allowComments": True,
                    "attachmentUrls": None, "attachments": None})
                api.count("class_post", 1 if ok else 0)

    # ----- 5. Announcements: school-wide, to one role, to one class (UC-48) -----
    print("Announcements ...")
    for a in DATA["activity"]["announcements"]:
        api.set_clock(at(parse_date(a["date"]), 8))
        scope = a.get("scope", "All")
        ok, _ = api.call("POST", "/Notifications/broadcast", office, {
            "targetScope": scope, "targetRole": a.get("role"), "grade": None,
            "classId": class_ids.get(a["class"]) if "class" in a else None,
            "title": a["title"], "content": a["content"], "linkUrl": None})
        api.count("announcement", 1 if ok else 0)

    # ----- 6. Document request for the demo child (submitted, then issued) -----
    if demo_child:
        dr = DATA["activity"]["document_request"]
        api.set_clock(at(parse_date(dr["date"]), 9))
        ok, number = api.call("POST", "/Requests/document", parent1, {
            "studentId": demo_child, "documentType": dr["type"], "numberOfCopies": 1,
            "purpose": dr["purpose"], "attachmentUrl": None, "isPaperCopyRequested": True})
        api.count("document_request", 1 if ok else 0)
        rid = request_id(api, parent1, number) if ok else None
        if rid:
            api.set_clock(at(parse_date(dr["date"]), 15))
            # The stamped document the Parent downloads (direct issue needs its file)
            ok, uploaded = api.upload("/Requests/upload-attachment", office, "giay-xac-nhan-da-dong-dau.pdf",
                                      DRAFT_DOCUMENT_PDF, "application/pdf")
            file_url = uploaded.get("url") if ok and isinstance(uploaded, dict) else None
            ok, _ = api.call("POST", f"/Requests/{rid}/direct-issue", office, {
                "certificateNumber": dr["certificate"], "issuedDate": dr["date"] + TODAY_STAMP,
                "documentContent": dr["content"], "documentFileUrl": file_url,
                "staffNotes": None, "isPaperCopy": True})
            api.count("document_issued", 1 if ok else 0)

    # ----- 7. The demo day: what each role finds waiting -----
    print("Demo day ...")
    seed_demo_day(api, all_days, demo_index, created, class_ids, teacher_tokens, parent_tokens, office, board, last_note_1a)

    # ----- 8. Leave the clock at the demo start -----
    api.set_clock(dt.datetime.fromisoformat(args.demo_time))

    print("\nSeeded:")
    for k in sorted(api.counts):
        print(f"  {k}: {api.counts[k]}")
    print(f"Errors: {len(api.errors)} (grouped by request, first message shown)")
    groups = {}
    for e in api.errors:
        key = e.split(" HTTP ")[0] if " HTTP " in e else e[:80]
        groups.setdefault(key, [0, e])
        groups[key][0] += 1
    for key, (n, example) in sorted(groups.items(), key=lambda kv: -kv[1][0]):
        print(f"  {n:4d} x {example[:240]}")
    if api.errors:
        sys.exit(1)


# The longest date range one "apply a weekly menu" call accepts.
MAX_MENU_APPLY_DAYS = 62


def seed_menus(api, kitchen, lunch_days):
    """The dish catalog, the weekly menu templates and template A applied to every service day (UC-33), as the
    C# seed does. A makeup Saturday gets Monday's menu (the app's own rule)."""
    by_category = {}
    for dish in DATA["dishes"]:
        by_category.setdefault(dish["category"], []).append(dish["name"])
    for category, names in by_category.items():
        ok, _ = api.call("POST", "/lunch/dishes/batch", kitchen, {"category": category, "isActive": True, "names": names})
        api.count("dish", len(names) if ok else 0)
    ok, dishes = api.call("GET", "/lunch/dishes", kitchen)
    dish_id = {}
    for dish in items_of(dishes):
        dish_id[dish["name"]] = dish["id"]

    week = DATA["menu_weeks"]["standard_week"]
    template_ids = []
    for spec in DATA["menu_templates"]:
        items = []
        for weekday in range(1, 6):  # Monday = 1 .. Friday = 5
            names = week[(weekday - 1 + spec["shift"]) % 5]
            for order, name in enumerate(names, 1):
                if name in dish_id:
                    items.append({"dayOfWeek": weekday, "dishId": dish_id[name], "sortOrder": order})
        ok, template = api.call("POST", "/lunch/menu-templates", kitchen, {
            "name": spec["name"], "description": spec["description"], "isActive": True, "items": items})
        if ok and new_id(template):
            template_ids.append(new_id(template))
            api.count("menu_template")
    if not template_ids:
        return

    first, last = lunch_days[0], lunch_days[-1]
    chunk_start = first
    while chunk_start <= last:
        chunk_end = min(last, chunk_start + dt.timedelta(days=MAX_MENU_APPLY_DAYS - 1))
        ok, result = api.call("POST", f"/lunch/menu-templates/{template_ids[0]}/apply", kitchen, {
            "fromDate": iso(chunk_start), "toDate": iso(chunk_end), "cutoffTime": DATA["lunch"]["cutoff"],
            "overwriteExistingMenus": True})
        if ok and isinstance(result, dict):
            api.count("menu_days", len(result.get("appliedDates") or []))
        chunk_start = chunk_end + dt.timedelta(days=1)


def seed_demo_day(api, all_days, demo_index, created, class_ids, teacher_tokens, parent_tokens, office, board, last_note_1a):
    """The items of demo_day in demo-data.yaml: requests waiting at each step, lunch cancellations, a re-attendance
    request, a superseded contact note, a comment, a reaction and acknowledged evaluations."""
    spec = DATA["demo_day"]

    def day(offset):
        return all_days[demo_index + offset]

    def student_id(n):
        return created[n][0]

    def class_name(n):
        return created[n][1]

    def parent_token(n):
        """The token of the demo Parent account that manages student n."""
        email = guardian_of(n)["email"]
        return parent_tokens[email]

    # Lunch cancellations by the Parent, before the cutoff (UC-31, the meal-change log of UC-35)
    for item in spec["lunch_cancellations"]:
        api.set_clock(at(day(item["sent"]), 19))
        ok, _ = api.call("POST", "/Lunch/cancel", parent_token(item["student"]), {
            "studentId": student_id(item["student"]), "date": iso(day(item["day"])), "reason": "Gia đình cho con ăn ở nhà."})
        api.count("lunch_cancelled", 1 if ok else 0)

    # Leave requests waiting at each step (UC-26 to UC-28)
    for item in spec["leave"]:
        n = item["student"]
        api.set_clock(at(day(item["sent"]), 19))
        ok, rid = api.call("POST", "/LeaveRequests", parent_token(n), {
            "studentId": student_id(n), "startDate": iso(day(item["from"])), "endDate": iso(day(item["to"])),
            "session": item["session"], "keepLunchService": item.get("keep_lunch", False), "reason": item["reason"]})
        if not (ok and new_id(rid)):
            continue
        api.count("leave_" + item["then"])
        if item["then"] == "pending":
            continue
        review = {"isApproved": False, "isForwardToSchoolBoard": False, "isRequestMoreInfo": False, "reviewerNotes": item["notes"]}
        if item["then"] == "forwarded":
            review["isForwardToSchoolBoard"] = True
        elif item["then"] == "more_info":
            review["isRequestMoreInfo"] = True
        api.set_clock(at(day(item["sent"]), 20))
        api.call("PUT", f"/LeaveRequests/{new_id(rid)}/review", teacher_tokens[class_name(n)], review)

    # Class transfers waiting at each step (UC-37 to UC-40)
    for item in spec["class_transfers"]:
        n = item["student"]
        token = parent_token(n)
        api.set_clock(at(day(item["sent"]), 9))
        ok, number = api.call("POST", "/Requests/class-transfer", token, {
            "studentId": student_id(n), "currentClassId": class_ids[class_name(n)], "targetClassId": class_ids[item["to"]],
            "transferReason": item["reason"], "attachmentUrl": None, "effectiveDate": None})
        rid = request_id(api, token, number) if ok else None
        if not rid:
            continue
        api.count("transfer_" + item["then"])
        if item["then"] == "submitted":
            continue
        # The approved transfer takes effect on the demo day, so Office Staff can apply it in the demo (the app refuses
        # to apply a transfer before its effective date); the endorsed one a week later.
        if item["then"] == "approved":
            effective_day = day(0)
        else:
            effective_day = day(5)
        api.set_clock(at(day(item["sent"]), 15))
        ok, _ = api.call("POST", f"/Requests/{rid}/endorse-transfer", office, {
            "staffRecommendation": item["recommendation"], "effectiveDate": iso(effective_day)})
        if item["then"] == "approved" and ok:
            api.set_clock(at(day(item["sent"] + 1), 10))
            api.call("POST", f"/Requests/{rid}/board-decision", board, {
                "isApproved": True, "returnToStaff": False, "decisionNotes": item["decision"],
                "signedDocumentUrl": None, "effectiveDate": iso(effective_day)})

    # Document requests waiting at each step, and one other request (UC-41 to UC-45)
    for item in spec["documents"]:
        n = item["student"]
        token = parent_token(n)
        api.set_clock(at(day(item["sent"]), 9))
        ok, number = api.call("POST", "/Requests/document", token, {
            "studentId": student_id(n), "documentType": item["type"], "numberOfCopies": 1,
            "purpose": item["purpose"], "attachmentUrl": None, "isPaperCopyRequested": True})
        rid = request_id(api, token, number) if ok else None
        if not rid:
            continue
        api.count("document_" + item["then"])
        api.set_clock(at(day(item["sent"]), 15))
        if item["then"] == "endorsed":
            ok, uploaded = api.upload("/Requests/upload-attachment", office, "giay-xac-nhan-du-thao.pdf",
                                      DRAFT_DOCUMENT_PDF, "application/pdf")
            file_url = uploaded.get("url") if ok and isinstance(uploaded, dict) else None
            api.call("POST", f"/Requests/{rid}/endorse-document", office, {
                "staffEndorsement": item["endorsement"], "documentContentDraft": None, "documentFileUrl": file_url,
                "certificateNumber": None, "issuedDate": None, "isPaperCopyRequested": True})
        elif item["then"] == "amendment":
            api.call("POST", f"/Requests/{rid}/request-amendment", office, {"amendmentNotes": item["notes"]})
    for item in spec["other_requests"]:
        n = item["student"]
        api.set_clock(at(day(item["sent"]), 9))
        ok, _ = api.call("POST", "/Requests/other", parent_token(n), {
            "studentId": student_id(n), "title": item["title"], "content": item["content"], "attachmentUrl": None})
        api.count("other_request", 1 if ok else 0)

    # A contact note marked superseded by its author: the absence is back on the Office follow-up list (UC-24)
    if last_note_1a:
        api.set_clock(at(day(-1), 16, 30))
        ok, _ = api.call("POST", f"/Attendance/contact-notes/{last_note_1a}/supersede", teacher_tokens["1A"],
                         {"reason": spec["superseded_note"]["reason"]})
        api.count("contact_note_superseded", 1 if ok else 0)

    # Class feed: parent1 comments on and reacts to the latest post of 1A; the first post has its comments locked
    feed = spec["feed"]
    cid = class_ids[feed["class"]]
    api.set_clock(at(day(-1), 20))
    ok, posts = api.call("GET", f"/contact-book/classes/{cid}/posts", parent_tokens[PARENT_EMAIL])
    post_ids = sorted(p["id"] for p in items_of(posts))
    if post_ids:
        ok, _ = api.call("POST", f"/contact-book/posts/{post_ids[-1]}/comments", parent_tokens[PARENT_EMAIL], {"content": feed["comment"]})
        api.count("post_comment", 1 if ok else 0)
        ok, _ = api.call("POST", f"/contact-book/posts/{post_ids[-1]}/reactions", parent_tokens[PARENT_EMAIL], {"reactionType": feed["reaction"]})
        api.count("post_reaction", 1 if ok else 0)
        ok, _ = api.call("PATCH", f"/contact-book/posts/{post_ids[0]}/comments-lock", teacher_tokens[feed["class"]])
        api.count("post_comments_locked", 1 if ok else 0)

    # Evaluations: the Parent acknowledges every week but the latest, with a feedback on the last one acknowledged
    ack = spec["acknowledge"]
    token = parent_token(ack["student"])
    ok, evaluations = api.call("GET", f"/contact-book/students/{student_id(ack['student'])}/evaluations", token)
    weeks = sorted(items_of(evaluations), key=lambda e: e.get("weekNumber", 0))
    for i, evaluation in enumerate(weeks[:-1]):
        is_last = i == len(weeks) - 2
        ok, _ = api.call("POST", f"/contact-book/evaluations/{evaluation['id']}/acknowledge", token,
                         {"parentFeedback": ack["feedback"] if is_last else None})
        api.count("evaluation_acknowledged", 1 if ok else 0)

    # Re-attendance: teacher1 asks Office Staff to open the sheet of the day before again (UC-23)
    re = spec["reattendance"]
    api.set_clock(at(day(0), 7, 10))
    ok, _ = api.call("POST", f"/Attendance/classes/{class_ids[re['class']]}/request-reattendance", teacher_tokens[re["class"]], {
        "date": iso(day(re["day"])), "session": re["session"], "reason": re["reason"]})
    api.count("reattendance_request", 1 if ok else 0)


if __name__ == "__main__":
    main()
