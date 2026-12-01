#!/usr/bin/env python3
"""Full demo seeder: fills the operational data through the API, day by day, on the dev school clock.

Run after the API has started on a fresh database (start-fresh.sh does this). The database bootstrap
(DbInitializer) only creates roles, the demo accounts, the school years and the classes 1A-1C. Everything
else is created here through the API, moving the school clock (POST /api/dev/clock) to each school day, so
the dates are real business dates and the timestamps the app records match them.

Timeline: school days from 2026-10-05 to 2026-11-30 (8 weeks, Vietnam time); the clock is left at the demo
start (default 2026-12-01 07:30), where the demo guide starts. Stdlib only; a fixed random seed (45) makes
every run produce the same data.

Usage: python3 scripts/demo/seed_demo_via_api.py [--api http://localhost:5299/api] [--demo-time 2026-12-01T07:30:00]
"""
import argparse
import datetime as dt
import json
import random
import sys
import urllib.error
import urllib.request

PASSWORD = "Password@123"
# Homeroom teacher of each class: teacher<N> with staff code GV<NNN> (same map as the bootstrap and make_demo_import_data.py).
CLASS_TEACHER = {"1A": 1, "1B": 2, "1C": 3, "2A": 4, "2B": 5, "3A": 6, "3B": 7, "3C": 8,
                 "4A": 9, "4B": 10, "5A": 11, "5B": 12, "5C": 13}
START = dt.date(2026, 10, 5)
END = dt.date(2026, 11, 30)
HOLIDAYS = {dt.date(2026, 11, 20): "Ngày Nhà giáo Việt Nam (nghỉ)"}
MAKEUP_SATURDAYS = {dt.date(2026, 10, 17): "Học bù thứ Bảy"}
PARENT_EMAIL = "parent1@gmail.com"

SURNAMES = ["Nguyễn", "Trần", "Lê", "Phạm", "Hoàng", "Huỳnh", "Phan", "Vũ", "Võ", "Đặng", "Bùi", "Đỗ"]
MIDDLE = ["Văn", "Thị", "Minh", "Gia", "Ngọc", "Thanh", "Đức", "Khánh", "Bảo", "Quỳnh"]
GIVEN = ["An", "Bình", "Châu", "Dũng", "Hà", "Huy", "Khang", "Lan", "Linh", "Mai", "Nam", "Nhi", "Phúc", "Quân",
         "Thảo", "Trang", "Tú", "Vy", "Yến", "Anh", "Đạt", "Hải", "Hương", "Long", "Ngân", "Sơn", "Tâm", "Uyên"]
AREAS = ["Phường Bến Nghé", "Phường Đa Kao", "Phường Bình Thạnh", "Xã Tân Lập", "Phường Linh Trung", "Phường An Phú"]
MENUS = ["Cơm trắng, thịt kho trứng, rau luộc, canh bí đỏ", "Cơm trắng, cá kho tộ, canh chua, dưa leo",
         "Cơm trắng, gà rang sả, rau xào thập cẩm, canh rau ngót", "Phở bò (bánh phở), rau thơm, sữa chua",
         "Cơm trắng, sườn xào chua ngọt, đậu hũ sốt cà, canh khoai mỡ"]
RATINGS = ["Tốt", "Khá", "Xuất sắc", "Tốt", "Tốt", "Khá", "Cần cố gắng"]
BADGES = ["Chăm chỉ", "Lễ phép", "Giúp đỡ bạn", "Sáng tạo", "Gọn gàng"]
NOTES_OK = ["Con học tập tích cực, cần đọc thêm ở nhà.", "Con hòa đồng, tham gia tốt các hoạt động lớp."]
TODAY_STAMP = "T00:00:00"
PHONE_NUMBERS = '''
0973660589
0965481905
0363263505
0325708358
0973660589
'''.splitlines()
PHONE_NUMBERS = [p.strip() for p in PHONE_NUMBERS if p.strip()]
PHONE_NUMBERS = list(dict.fromkeys(PHONE_NUMBERS))  # deduplicate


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


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--api", default="http://localhost:5299/api")
    ap.add_argument("--demo-time", default="2026-12-01T07:30:00")
    args = ap.parse_args()

    api = Api(args.api)
    rng = random.Random(45)
    days = school_days()

    print("Signing in ...")
    office = api.login("giaovu@sawp.edu.vn")
    admin = api.login("admin@sawp.edu.vn")
    teacher1 = api.login("teacher1@sawp.edu.vn")
    parent1 = api.login(PARENT_EMAIL)
    kitchen = api.login("kitchen1@sawp.edu.vn")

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
    year_id = next(y["id"] for y in years if y["yearName"] == "2026-2027")
    ok, classes = api.call("GET", "/Classes", office)
    class_ids = {c["className"]: c["id"] for c in classes if c["schoolYearId"] == year_id}
    for grade in range(2, 6):
        name = f"{grade}A"
        if name not in class_ids:
            ok, cid = api.call("POST", "/Classes", office, {
                "schoolYearId": year_id, "className": name, "grade": grade,
                "roomNumber": f"P{grade}01", "capacity": 35})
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
    per_class = {"1A": 26, "1B": 25, "1C": 25, "2A": 22, "3A": 21, "4A": 20, "5A": 20}
    code_no = 0
    created = []  # (student_id, class_name, guardian_email)
    id_seq = 100000000
    for class_name, count in per_class.items():
        grade = int(class_name[0])
        for _ in range(count):
            code_no += 1
            code = f"HS{code_no:03d}"
            year = 2026 - (grade + 5)
            dob = dt.date(year, rng.randint(1, 12), rng.randint(1, 28))
            gender = rng.choice(["Nam", "Nữ"])
            name = f"{rng.choice(SURNAMES)} {rng.choice(MIDDLE)} {rng.choice(GIVEN)}"
            id_seq += 1
            has_email = rng.random() > 0.10  # ~10% of guardians have no email (UC-67)
            guardian_name = f"{rng.choice(['Nguyễn Văn', 'Trần Thị', 'Lê Quốc', 'Phạm Thu'])} {rng.choice(GIVEN)}"
            special = rng.random() < 0.03
            guardian_input = {
                "fullName": guardian_name,
                "phoneNumber": rng.choice(PHONE_NUMBERS),
                "email": f"guardian{code_no:03d}@example.test" if has_email else None,
                "identityCardNumber": f"0790{id_seq % 100000000:08d}",
                "occupation": rng.choice(["Kỹ sư", "Giáo viên", "Kinh doanh", "Công chức", "Y tá"]),
                "address": rng.choice(AREAS),
                "relationship": rng.choice([1, 2, 3]),
                "isPrimaryContact": True,
            }
            if code == "HS001":  # the demo child of parent1 (demo guide, section 1.1)
                guardian_input.update({"fullName": "Phụ huynh Trần Văn Nam", "phoneNumber": "0912345678",
                                       "email": PARENT_EMAIL, "identityCardNumber": "001200123456",
                                       "occupation": "Kỹ sư", "relationship": 1})
            body = {
                "studentCode": code, "fullName": name, "dateOfBirth": dob.isoformat() + TODAY_STAMP,
                "gender": gender, "initialClassId": class_ids.get(class_name), "status": "Active",
                "residentialArea": rng.choice(AREAS), "isSpecialNeeds": special,
                "specialNeedsNotes": "Cần theo dõi sức khỏe, có hồ sơ y tế." if special else None,
                "initialGuardian": guardian_input,
            }
            if not body["initialClassId"]:
                api.errors.append(f"no class id for {class_name}")
                continue
            ok, data = api.call("POST", "/Students", office, body)
            if ok:
                api.count("student")
                guardian_id = (data.get("guardians") or [{}])[0].get("guardianId")
                created.append((data["id"], class_name, guardian_id))

    # Sibling pairs: the second child of a guardian in another class (UC-48 A1).
    print("Family links ...")
    by_class, guardian_by_student = {}, {}
    for sid, cname, gid in created:
        by_class.setdefault(cname, []).append(sid)
        guardian_by_student[sid] = gid
    for c1, c2 in [("1A", "2A"), ("1B", "3A"), ("1C", "4A")]:
        if by_class.get(c1) and by_class.get(c2) and guardian_by_student.get(by_class[c1][0]):
            ok, _ = api.call("POST", f"/Students/{by_class[c2][0]}/guardians", office, {
                "guardianId": guardian_by_student[by_class[c1][0]], "relationship": 1, "isPrimaryContact": True})
            api.count("sibling_link", 1 if ok else 0)
    homeroom_child = by_class["1A"][0] if by_class.get("1A") else None

    # ----- 2. Lunch service days and registrations (before the first day) -----
    print("Lunch service days and registrations ...")
    api.set_clock(dt.datetime.combine(START - dt.timedelta(days=4), dt.time(7, 0)))
    ok, _ = api.call("PUT", "/Lunch/service-days", kitchen, {
        "dates": [iso(d) for d in days], "isServing": True, "cutoffTime": "08:15",
        "remarks": rng.choice(MENUS)})
    api.count("service_days", len(days) if ok else 0)
    registrants = [sid for sid, _, _ in created if rng.random() < 0.80]
    for sid in registrants:
        kind = rng.random()
        meal = "StandardLunch" if kind < 0.90 else ("VegetarianLunch" if kind < 0.96 else "SpecialDiet")
        remarks = "Dị ứng hải sản, cần món thay thế." if meal == "SpecialDiet" else None
        ok, _ = api.call("POST", "/Lunch/register-batch", kitchen, {
            "studentId": sid, "dates": [iso(d) for d in days], "mealType": meal, "remarks": remarks})
        api.count("lunch_registration", 1 if ok else 0)

    # ----- 3. Leave request for the demo child (parent1 submits, teacher1 reviews) -----
    leave_days = set()
    if homeroom_child:
        leave_days = set(rng.sample(days[2:-2], 3))
        for d in sorted(leave_days):
            api.set_clock(dt.datetime.combine(d - dt.timedelta(days=1), dt.time(18, 0)))
            ok, rid = api.call("POST", "/LeaveRequests", parent1, {
                "studentId": homeroom_child, "startDate": iso(d), "endDate": iso(d), "session": "FullDay",
                "keepLunchService": False, "reason": "Con bị sốt nhẹ, phụ huynh xin nghỉ học."})
            if ok and new_id(rid):
                api.count("leave_request")
                api.set_clock(dt.datetime.combine(d, dt.time(7, 0)))
                api.call("PUT", f"/LeaveRequests/{new_id(rid)}/review",
                         teacher1, {"isApproved": True, "isForwardToSchoolBoard": False,
                                    "isRequestMoreInfo": False, "reviewerNotes": "Đã xác nhận với phụ huynh."})
                api.count("leave_approved")

    # ----- 4. Daily loop: attendance, contact notes, lunch lock, weekly contact book -----
    print(f"Daily loop over {len(days)} school days ...")
    rosters = {}
    for cname, cid in class_ids.items():
        ok, data = api.call("GET", f"/Classes/{cid}/roster", office)
        rosters[cname] = [s["studentId"] for s in (data or {}).get("students", [])] if ok else []

    # Per-student absence propensity: most students almost never miss (Pareto 80/20).
    propensity = {sid: (0.08 if rng.random() < 0.20 else 0.01) for sid, _, _ in created}
    week_no = 0
    last_week = None
    for day in days:
        iso_week = day.isocalendar()[1]
        if iso_week != last_week:
            last_week = iso_week
            week_no += 1
        for session in ("Morning", "Afternoon"):
            api.set_clock(dt.datetime.combine(day, dt.time(7, 0) if session == "Morning" else dt.time(13, 30)))
            for cname, cid in class_ids.items():
                entries = []
                for sid in rosters.get(cname, []):
                    status = "Present"
                    roll = rng.random()
                    if sid == homeroom_child and day in leave_days:
                        status = "ExcusedAbsence"  # matches the approved leave request
                    elif roll < propensity.get(sid, 0.01):
                        status = "ExcusedAbsence" if rng.random() < 0.7 else "UnexcusedAbsence"
                    elif roll < propensity.get(sid, 0.01) + 0.03:
                        status = "Late"
                    entry = {"studentId": sid, "status": status, "remarks": None}
                    if status == "ExcusedAbsence":
                        entry["remarks"] = "Nghỉ có phép, phụ huynh đã báo trước."
                    entries.append(entry)
                ok, _ = api.call("PUT", f"/Attendance/classes/{cid}/sheet", office, {
                    "date": iso(day), "session": session, "entries": entries, "correctionReason": None})
                api.count("attendance_sheet", 1 if ok else 0)

        # Contact notes on the unexcused absences of the day (OVR-10). About 10% are left open for the
        # Office follow-up (UC-23); none are left for the demo day itself.
        api.set_clock(dt.datetime.combine(day, dt.time(16, 0)))
        ok, pending = api.call("GET", "/Attendance/absences-without-contact-note", office)
        for rec in pending or []:
            if rec.get("date", "")[:10] != day.isoformat():
                continue
            if rng.random() < 0.10:
                continue
            outcome = "Reached" if rng.random() < 0.8 else "NotReached"
            ok, _ = api.call("POST", f"/Attendance/records/{rec['recordId']}/contact-notes", office, {
                "contactedAt": dt.datetime.combine(day, dt.time(15, 0)).isoformat(),
                "channel": rng.choice(["Phone", "Zalo"]), "outcome": outcome,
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
                for sid in rosters.get(cname, []):
                    ok, _ = api.call("POST", "/contact-book/evaluations", teacher_tokens[cname], {
                        "studentId": sid, "classId": cid, "evaluationDate": iso(day),
                        "weekNumber": week_no, "rating": rng.choice(RATINGS),
                        "badges": rng.sample(BADGES, 2), "teacherNote": rng.choice(NOTES_OK),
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
    for when, title, content in [
        (dt.date(2026, 10, 8), "Lịch học tuần", "Trường thông báo lịch học và các hoạt động trong tuần."),
        (dt.date(2026, 10, 30), "Họp phụ huynh", "Mời phụ huynh tham dự họp phụ huynh cuối tháng 10."),
        (dt.date(2026, 11, 20), "Nghỉ lễ 20/11", "Nhà trường nghỉ ngày 20/11, học sinh học bù thứ Bảy 17/10."),
    ]:
        api.set_clock(dt.datetime.combine(when, dt.time(8, 0)))
        ok, _ = api.call("POST", "/Notifications/broadcast", office, {
            "targetScope": "All", "targetRole": None, "grade": None, "classId": None,
            "title": title, "content": content, "linkUrl": None})
        api.count("announcement", 1 if ok else 0)

    # ----- 6. Document request for the demo child (submitted, then issued) -----
    if homeroom_child:
        api.set_clock(dt.datetime.combine(dt.date(2026, 11, 16), dt.time(9, 0)))
        ok, rid = api.call("POST", "/Requests/document", parent1, {
            "studentId": homeroom_child, "documentType": "Giấy xác nhận học sinh", "numberOfCopies": 1,
            "purpose": "Nộp cho ngân hàng", "attachmentUrl": None, "isPaperCopyRequested": True})
        api.count("document_request", 1 if ok else 0)
        if ok and new_id(rid):
            api.call("POST", f"/Requests/{new_id(rid)}/direct-issue", office, {
                "certificateNumber": "XN-2026-0001", "issuedDate": "2026-11-16T00:00:00",
                "documentContent": "Học sinh đang theo học lớp 1A.", "documentFileUrl": None,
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
