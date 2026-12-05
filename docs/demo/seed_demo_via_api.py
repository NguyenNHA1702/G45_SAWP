#!/usr/bin/env python3
"""Full demo seeder: fills the operational data through the API, day by day, on the dev school clock.

Run after the API has started on a fresh database (start-fresh.sh does this). The database bootstrap
(DbInitializer) only creates roles, the demo accounts, the school year and the classes 1A-1C when Seed:DemoData is
false (set it in appsettings.Local.json). Everything else is created here through the API, moving the school clock
(POST /api/dev/clock) to each school day, so the dates are real business dates and the timestamps the app records
match them.

All demo data comes from SAWP.Backend/Infrastructure/Data/SeedData/demo-data.yaml, the file the C# DbInitializer
(Seed:DemoData = true) reads too. Both apply the same rules (no random numbers), so they create the same students,
lunch registrations, attendance and leave requests. The dish catalog and weekly menu templates are seeded by the C#
side only; the contact notes, contact-book evaluations, announcements and the document request only by this script.

Needs PyYAML (pip install pyyaml).

Usage: python3 docs/demo/seed_demo_via_api.py [--api http://localhost:5299/api] [--demo-time 2026-12-01T07:30:00]
"""
import argparse
import datetime as dt
import json
import os
import sys
import urllib.error
import urllib.request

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
PARENT = next(a for a in DATA["accounts"] if a["role"] == "Parent")
PARENT_EMAIL = PARENT["email"]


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
    upto = 0
    for c in DATA["classes"]:
        upto += c["students"]
        if n <= upto:
            return c
    raise ValueError(n)


def student_rows():
    """Student number -> generated student and guardian fields."""
    rules = DATA["students"]
    g = rules["guardian"]
    rows = {}
    for n in range(1, sum(c["students"] for c in DATA["classes"]) + 1):
        cls = class_of(n)
        year = parse_date(DATA["school_year"]["start"]).year - (cls["grade"] + 5)
        special = rules["special_needs_every"] > 0 and n % rules["special_needs_every"] == 0
        guardian = {
            "fullName": f"{pick('guardian_prefix', g['name']['prefix'], n)} {pick('given', g['name']['given'], n)}",
            "phoneNumber": pick("phones", g["phone"], n),
            "email": None if n % g["no_email_every"] == 0 else fmt(g["email_format"], n),
            "identityCardNumber": fmt(g["identity_format"], n),
            "occupation": pick("occupations", g["occupation"], n),
            "address": pick("areas", g["address"], n),
            "relationship": g["relationship_cycle"][n % len(g["relationship_cycle"])],
            "isPrimaryContact": True,
        }
        if n == rules["parent1_student"]["n"]:
            guardian.update({
                "fullName": rules["parent1_student"]["guardian_name"], "phoneNumber": PARENT["phone"], "email": PARENT_EMAIL,
                "identityCardNumber": PARENT["guardian"]["identity_card"], "occupation": PARENT["guardian"]["occupation"],
                "address": PARENT["guardian"]["address"], "relationship": rules["parent1_student"]["relationship"]})
        rows[n] = {
            "code": fmt(rules["code_format"], n),
            "class": cls["name"],
            "body": {
                "studentCode": fmt(rules["code_format"], n),
                "fullName": f"{pick('surnames', rules['name']['surname'], n)} {pick('middle', rules['name']['middle'], n)} {pick('given', rules['name']['given'], n)}",
                "dateOfBirth": dt.date(year, (n * rules["birth"]["month_mul"]) % 12 + 1, (n * rules["birth"]["day_mul"]) % 28 + 1).isoformat() + TODAY_STAMP,
                "gender": "Nam" if rules["gender_male_if_odd"] and n % 2 == 1 else "Nữ",
                "status": "Active",
                "residentialArea": pick("areas", rules["area"], n),
                "isSpecialNeeds": special,
                "specialNeedsNotes": rules["special_needs_note"] if special else None,
                "initialGuardian": guardian,
            },
        }
    return rows


def lunch_registered(n):
    every = DATA["lunch"]["not_registered_every"]
    return every <= 0 or n % every != 0


def lunch_meal(n):
    lunch = DATA["lunch"]
    if lunch["special_diet_every"] > 0 and n % lunch["special_diet_every"] == 0:
        return "SpecialDiet"
    if lunch["vegetarian_every"] > 0 and n % lunch["vegetarian_every"] == 0:
        return "VegetarianLunch"
    return "StandardLunch"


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


class Api:
    def __init__(self, base):
        self.base = base.rstrip("/")
        self.errors = []
        self.counts = {}

    def call(self, method, path, token=None, body=None):
        """Returns (ok, data_or_message). Failures are recorded, never raised."""
        data = None if body is None else json.dumps(body).encode("utf-8")
        req = urllib.request.Request(self.base + path, data=data, method=method)
        req.add_header("Content-Type", "application/json")
        if token:
            req.add_header("Authorization", "Bearer " + token)
        try:
            with urllib.request.urlopen(req, timeout=60) as resp:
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
        ok, data = self.call("POST", "/Auth/login", body={"username": email, "password": PASSWORD})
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


def dump_rules():
    """Prints every generated student with its lunch and attendance rules; DemoSeedDataTests.cs prints the same lines."""
    days = school_days()
    letter = {"Present": "P", "ExcusedAbsence": "E", "UnexcusedAbsence": "U", "Late": "L"}
    print(f"days|{len(days)}|{days[0].isoformat()}|{days[-1].isoformat()}")
    for n, row in student_rows().items():
        b, g = row["body"], row["body"]["initialGuardian"]
        att = "".join(letter[attendance_status(n, d, s)] for d in range(len(days)) for s in (0, 1))
        print("|".join([str(n), b["studentCode"], b["fullName"], b["dateOfBirth"][:10], b["gender"], b["residentialArea"],
                        str(b["isSpecialNeeds"]).lower(), g["fullName"], g["phoneNumber"], g["email"] or "-", g["identityCardNumber"],
                        g["occupation"], g["address"], str(g["relationship"]), row["class"],
                        str(lunch_registered(n)).lower(), lunch_meal(n), att]))


def main():
    if "--dump-rules" in sys.argv:
        dump_rules()
        return
    ap = argparse.ArgumentParser()
    ap.add_argument("--api", default="http://localhost:5299/api")
    ap.add_argument("--demo-time", default=DATA["history"]["demo_time"])
    args = ap.parse_args()

    api = Api(args.api)
    days = school_days()

    print("Signing in ...")
    office = api.login("giaovu@sawp.edu.vn")
    admin = api.login("admin@sawp.edu.vn")
    teacher1 = api.login("teacher1@sawp.edu.vn")
    parent1 = api.login(PARENT_EMAIL)
    kitchen = api.login("kitchen1@sawp.edu.vn")

    ok, existing = api.call("GET", "/Students?pageSize=1", office)
    if ok and (existing or {}).get("totalCount", len((existing or {}).get("items", []))) > 0:
        sys.exit("The database already has students, so the API seeded the demo data itself (Seed:DemoData = true).\n"
                 "Set \"Seed\": { \"DemoData\": false } in SAWP.Backend/API/appsettings.Local.json, drop the database "
                 "(docs/demo/reset-db.sh), restart the API and run this script again.")

    # ----- 1. Master data: calendar, classes, students, guardians -----
    print("Calendar ...")
    api.set_clock(dt.datetime.combine(START, dt.time(7, 0)))
    for d, note in HOLIDAYS.items():
        api.call("PUT", "/Admin/calendar/day", admin, {"date": iso(d), "isSchoolDay": False, "note": note})
        api.count("calendar_holiday")
    for d, note in MAKEUP_SATURDAYS.items():
        api.call("PUT", "/Admin/calendar/day", admin, {"date": iso(d), "isSchoolDay": True, "note": note})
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
                "roomNumber": spec["room"], "capacity": spec["capacity"]})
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

    print("Students and guardians ...")
    rows = student_rows()
    created = {}  # student number -> (student_id, class name, guardian_id)
    for n, row in rows.items():
        body = dict(row["body"], initialClassId=class_ids.get(row["class"]))
        if not body["initialClassId"]:
            api.errors.append(f"no class id for {row['class']}")
            continue
        ok, data = api.call("POST", "/Students", office, body)
        if ok:
            api.count("student")
            created[n] = (data["id"], row["class"], (data.get("guardians") or [{}])[0].get("guardianId"))

    # Siblings: a student also belongs to the guardian of another student (UC-48 A1).
    print("Family links ...")
    for link in DATA["students"]["sibling_links"]:
        student, guardian = created.get(link["student"]), created.get(link["guardian_of"])
        if student and guardian and guardian[2]:
            ok, _ = api.call("POST", f"/Students/{student[0]}/guardians", office, {
                "guardianId": guardian[2], "relationship": rows[link["guardian_of"]]["body"]["initialGuardian"]["relationship"],
                "isPrimaryContact": True})
            api.count("sibling_link", 1 if ok else 0)
    demo_child = created.get(DATA["leave"]["student"], (None,))[0]

    # ----- 2. Lunch service days and registrations (before the first day) -----
    print("Lunch service days and registrations ...")
    api.set_clock(dt.datetime.combine(START - dt.timedelta(days=4), dt.time(7, 0)))
    menus = DATA["lunch"]["menus"]
    for m, menu in enumerate(menus):  # one call per menu: the days that share a remark
        dates = [iso(d) for i, d in enumerate(days) if i % len(menus) == m]
        ok, _ = api.call("PUT", "/Lunch/service-days", kitchen, {
            "dates": dates, "isServing": True, "cutoffTime": DATA["lunch"]["cutoff"], "remarks": menu})
        api.count("service_days", len(dates) if ok else 0)
    for n, (sid, _, _) in created.items():
        if not lunch_registered(n):
            continue
        meal = lunch_meal(n)
        remarks = DATA["lunch"]["special_diet_remarks"] if meal == "SpecialDiet" else None
        ok, _ = api.call("POST", "/Lunch/register-batch", kitchen, {
            "studentId": sid, "dates": [iso(d) for d in days], "mealType": meal, "remarks": remarks})
        api.count("lunch_registration", 1 if ok else 0)

    # ----- 3. Approved leave requests of the demo child (parent1 submits, its homeroom teacher reviews) -----
    leave_days = set()
    if demo_child:
        for i in DATA["leave"]["day_indices"]:
            d = days[i]
            leave_days.add(d)
            api.set_clock(dt.datetime.combine(d - dt.timedelta(days=1), dt.time(18, 0)))
            ok, rid = api.call("POST", "/LeaveRequests", parent1, {
                "studentId": demo_child, "startDate": iso(d), "endDate": iso(d), "session": "FullDay",
                "keepLunchService": False, "reason": DATA["leave"]["reason"]})
            if ok and new_id(rid):
                api.count("leave_request")
                api.set_clock(dt.datetime.combine(d, dt.time(7, 0)))
                api.call("PUT", f"/LeaveRequests/{new_id(rid)}/review",
                         teacher1, {"isApproved": True, "isForwardToSchoolBoard": False,
                                    "isRequestMoreInfo": False, "reviewerNotes": DATA["leave"]["reviewer_notes"]})
                api.count("leave_approved")

    # ----- 4. Daily loop: attendance, contact notes, lunch lock, weekly contact book -----
    print(f"Daily loop over {len(days)} school days ...")
    rosters = {}
    for cname, cid in class_ids.items():
        ok, data = api.call("GET", f"/Classes/{cid}/roster", office)
        rosters[cname] = [s["studentId"] for s in (data or {}).get("students", [])] if ok else []

    n_of_sid = {sid: n for n, (sid, _, _) in created.items()}
    week_no = 0
    last_week = None
    for d_idx, day in enumerate(days):
        iso_week = day.isocalendar()[1]
        if iso_week != last_week:
            last_week = iso_week
            week_no += 1
        for s_idx, session in enumerate(("Morning", "Afternoon")):
            api.set_clock(dt.datetime.combine(day, dt.time(7, 0) if session == "Morning" else dt.time(13, 30)))
            for cname, cid in class_ids.items():
                entries = []
                for sid in rosters.get(cname, []):
                    status = attendance_status(n_of_sid[sid], d_idx, s_idx) if sid in n_of_sid else "Present"
                    entry = {"studentId": sid, "status": status, "remarks": None}
                    if status == "ExcusedAbsence":
                        entry["remarks"] = DATA["attendance"]["excused_remarks"]
                    elif status == "Late":
                        entry["remarks"] = DATA["attendance"]["late_remarks"]
                    entries.append(entry)
                ok, _ = api.call("PUT", f"/Attendance/classes/{cid}/sheet", office, {
                    "date": iso(day), "session": session, "entries": entries, "correctionReason": None})
                api.count("attendance_sheet", 1 if ok else 0)

        # Contact notes on the unexcused absences of the day (OVR-10). About 10% are left open for the
        # Office follow-up (UC-23); none are left for the demo day itself.
        api.set_clock(dt.datetime.combine(day, dt.time(16, 0)))
        ok, pending = api.call("GET", "/Attendance/absences-without-contact-note", office)
        cn = DATA["activity"]["contact_notes"]
        todays = [r for r in (pending or []) if r.get("date", "")[:10] == day.isoformat()]
        for i, rec in enumerate(todays, 1):
            if i % cn["skip_every"] == 0:  # left open for the Office follow-up
                continue
            outcome = "NotReached" if i % cn["not_reached_every"] == 0 else "Reached"
            ok, _ = api.call("POST", f"/Attendance/records/{rec['recordId']}/contact-notes", office, {
                "contactedAt": dt.datetime.combine(day, dt.time(15, 0)).isoformat(),
                "channel": ["Phone", "Zalo"][i % 2], "outcome": outcome,
                "note": "Đã liên hệ phụ huynh qua điện thoại." if outcome == "Reached" else "Chưa liên lạc được."})
            api.count("contact_note", 1 if ok else 0)

        # Lock the day's meal list after the afternoon session.
        api.call("POST", "/Lunch/lock-day", kitchen, {"date": iso(day), "notes": "Khóa suất ăn cuối ngày."})
        api.count("lunch_locked")

        # Weekly evaluations on Friday (BR-61), then the weekly class post, by each class's homeroom teacher.
        if day.weekday() == 4 and day != days[-1]:
            for cname, cid in class_ids.items():
                if cname not in teacher_tokens:
                    continue
                act = DATA["activity"]
                for sid in rosters.get(cname, []):
                    ok, _ = api.call("POST", "/contact-book/evaluations", teacher_tokens[cname], {
                        "studentId": sid, "classId": cid, "evaluationDate": iso(day),
                        "weekNumber": week_no, "rating": act["ratings"][(sid + week_no) % len(act["ratings"])],
                        "badges": [act["badges"][(sid + week_no) % len(act["badges"])], act["badges"][(sid + week_no + 2) % len(act["badges"])]],
                        "teacherNote": act["teacher_notes"][(sid + week_no) % len(act["teacher_notes"])],
                        "privateRemind": None})
                    api.count("evaluation", 1 if ok else 0)
                api.call("POST", f"/contact-book/classes/{cid}/evaluations/finalize-week", teacher_tokens[cname])
                ok, _ = api.call("POST", "/contact-book/posts", teacher_tokens[cname], {
                    "classId": cid, "title": f"Nhận xét tuần {week_no}",
                    "content": f"Lớp {cname} hoàn thành tuần {week_no}: các bạn chăm chỉ, cần nhắc nhở thêm về nề nếp.",
                    "category": "General", "isPinned": week_no == 1, "allowComments": True,
                    "attachmentUrls": None, "attachments": None})
                api.count("class_post", 1 if ok else 0)

    # ----- 5. School-wide announcements -----
    print("Announcements ...")
    for a in DATA["activity"]["announcements"]:
        when, title, content = parse_date(a["date"]), a["title"], a["content"]
        api.set_clock(dt.datetime.combine(when, dt.time(8, 0)))
        ok, _ = api.call("POST", "/Notifications/broadcast", office, {
            "targetScope": "All", "targetRole": None, "grade": None, "classId": None,
            "title": title, "content": content, "linkUrl": None})
        api.count("announcement", 1 if ok else 0)

    # ----- 6. Document request for the demo child (submitted, then issued) -----
    if demo_child:
        dr = DATA["activity"]["document_request"]
        api.set_clock(dt.datetime.combine(parse_date(dr["date"]), dt.time(9, 0)))
        ok, rid = api.call("POST", "/Requests/document", parent1, {
            "studentId": demo_child, "documentType": dr["type"], "numberOfCopies": 1,
            "purpose": dr["purpose"], "attachmentUrl": None, "isPaperCopyRequested": True})
        api.count("document_request", 1 if ok else 0)
        if ok and new_id(rid):
            api.call("POST", f"/Requests/{new_id(rid)}/direct-issue", office, {
                "certificateNumber": dr["certificate"], "issuedDate": dr["date"] + TODAY_STAMP,
                "documentContent": dr["content"], "documentFileUrl": None,
                "staffNotes": None, "isPaperCopy": True})

    # ----- 7. Leave the clock at the demo start -----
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

if __name__ == "__main__":
    main()
