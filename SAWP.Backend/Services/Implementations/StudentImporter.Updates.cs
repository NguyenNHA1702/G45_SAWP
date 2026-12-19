using System.Text.Json;
using Core.Common;
using Core.Constants;
using Core.DTOs;
using Core.Entities;
using Core.Enums;
using Microsoft.EntityFrameworkCore;

namespace Services.Implementations;

// UC-10 A6 "Update Students": the checks, preview and confirm of the update-only import. A row changes an existing
// student and that student's primary guardian; an empty cell means "no change". The preview and the confirm step run the
// same checks (CheckUpdateRowsAsync) on all rows together, because rows of siblings change the same guardian record.
public partial class StudentImporter
{
    /// <summary>Written to the audit values of every record an update import changes; MSG336 tells imports apart by it.</summary>
    private const string UpdateImportSource = "Excel import (update only)";

    /// <summary>The date format of MSG336.</summary>
    private const string WarningDateFormat = "dd/MM/yyyy";

    /// <summary>The name shown in MSG336 when the audit entry has no user, or the user no longer exists.</summary>
    private const string UnknownEditor = "người dùng khác";

    /// <summary>Everything one row of an update file would do.</summary>
    private sealed class UpdatePlan
    {
        public ImportStudentRowDto Row { get; init; } = null!;
        public Student? Student { get; set; }

        /// <summary>The student's primary guardian and its link; null when the student has none.</summary>
        public Guardian? Guardian { get; set; }
        public StudentGuardian? Link { get; set; }

        /// <summary>How many students the guardian record is linked to (more than one: siblings).</summary>
        public int StudentsSharingGuardian { get; set; }
        /// <summary>OVR-75: every stored link of the guardian record (this student's too), to compare Bố and Mẹ.</summary>
        public List<StoredGuardianLink> GuardianLinks { get; set; } = new();

        // New values; null means "no change"
        public string? FullName { get; set; }
        public DateTime? DateOfBirth { get; set; }
        public string? Gender { get; set; }
        public string? ResidentialArea { get; set; }
        public string? GuardianName { get; set; }
        public string? GuardianPhone { get; set; }
        public string? GuardianEmail { get; set; }
        public string? GuardianAddress { get; set; }
        public RelationshipTypes? Relationship { get; set; }

        public List<ImportMessageDto> Messages { get; } = new();
        public List<StudentAgeWarning> AgeWarnings { get; set; } = new();

        /// <summary>MSG336 and MSG337, kept apart until the row is known to have no error.</summary>
        public List<ImportMessageDto> RecordWarnings { get; } = new();

        public bool ChangesStudent => FullName != null || DateOfBirth != null || Gender != null || ResidentialArea != null;
        public bool ChangesGuardianRecord => GuardianName != null || GuardianPhone != null || GuardianEmail != null || GuardianAddress != null;
        public bool HasChanges => ChangesStudent || ChangesGuardianRecord || Relationship != null;
        public bool HasErrors => Messages.Any(m => m.Severity == ImportSeverities.Error);
    }

    #region Preview and confirm

    /// <summary>Fills the preview of every row of an update file (UC-10 step 3).</summary>
    private async Task PreviewUpdateRowsAsync(
        List<ImportStudentRowDto> rows, int schoolYearStartYear, HashSet<int> phoneNumberCellRows, CancellationToken ct)
    {
        var plans = await CheckUpdateRowsAsync(rows, schoolYearStartYear, confirmStep: false, phoneNumberCellRows, ct);
        foreach (var plan in plans)
        {
            var item = plan.Row;
            var dobText = item.DateOfBirth;
            item.HasAgeWarning = !plan.HasErrors && plan.AgeWarnings.Count > 0;
            item.HasRecordWarning = !plan.HasErrors && plan.RecordWarnings.Count > 0;

            item.Messages = new List<ImportMessageDto>(plan.Messages);
            if (!plan.HasErrors)
            {
                foreach (var ageWarning in plan.AgeWarnings)
                {
                    item.Messages.Add(ImportMessageDto.Warning(ColDateOfBirth, dobText, ageWarning.Text, ageWarning.MessageCode));
                }
                item.Messages.AddRange(plan.RecordWarnings);
            }

            // The same date in one unambiguous form for the preview table and the confirm step
            if (StudentValidationHelper.TryParseExcelDateSlashOnly(dobText, out var dob))
            {
                item.DateOfBirth = dob.ToString("yyyy-MM-dd");
            }
            item.Errors = Texts(item.Messages);
            item.IsValid = item.Errors.Count == 0;
            item.ErrorMessage = item.IsValid ? null : string.Join(" ", item.Errors);
            item.Outcome = UpdateOutcomeOf(item);
        }
    }

    /// <summary>
    /// The confirm of an update-only import (OVR-13): every row is checked again against the stored records; one refused
    /// row means nothing is saved. Each changed student and guardian gets its own audit entry with the old and new values.
    /// </summary>
    private async Task<ApiResponse<ImportStudentsResultDto>> ImportUpdatesAsync(
        ImportStudentsConfirmDto request, SchoolYear? schoolYear, ImportStudentsResultDto result, int? actorUserId, CancellationToken ct)
    {
        var startYear = StudentAgeRule.StartYearOf(schoolYear?.StartDate, DateTime.UtcNow);
        var plans = await CheckUpdateRowsAsync(request.ValidRows, startYear, confirmStep: true, new HashSet<int>(), ct);

        var refused = new Dictionary<int, List<ImportMessageDto>>();
        foreach (var plan in plans)
        {
            var errors = plan.Messages.Where(m => m.Severity == ImportSeverities.Error).ToList();
            // BR-77: a warning that was not acknowledged refuses the row
            if (errors.Count == 0 && !request.AgeWarningsAcknowledged)
            {
                foreach (var ageWarning in plan.AgeWarnings)
                {
                    errors.Add(ImportMessageDto.Error(ColDateOfBirth, plan.Row.DateOfBirth, ageWarning.Text, ageWarning.MessageCode));
                }
            }
            if (!request.RecordWarningsAcknowledged)
            {
                foreach (var warning in plan.RecordWarnings)
                {
                    errors.Add(ImportMessageDto.Error(warning.Column, warning.Value, warning.Text, warning.Code));
                }
            }
            if (errors.Count > 0)
            {
                refused[plan.Row.RowNumber] = errors;
            }
        }
        if (refused.Count > 0)
        {
            return Refuse(request.ValidRows, refused, result);
        }

        await _unitOfWork.BeginTransactionAsync(ct);
        try
        {
            foreach (var plan in plans)
            {
                var student = plan.Student!;
                if (!plan.HasChanges)
                {
                    result.UnchangedCount++;
                    result.RowResults.Add(new ImportRowResultDto { RowNumber = plan.Row.RowNumber, Key = student.StudentCode, Imported = false,
                        Messages = new List<ImportMessageDto> { ImportMessageDto.Info("Không có thay đổi.") } });
                    continue;
                }

                if (plan.ChangesStudent)
                {
                    await ApplyStudentChangesAsync(plan, actorUserId, ct);
                }
                if (plan.Relationship != null)
                {
                    await ApplyRelationshipAsync(plan, actorUserId, ct);
                }

                result.SuccessCount++;
                result.ImportedStudentCodes.Add(student.StudentCode);
                var notes = plan.Messages.Where(m => m.Severity == ImportSeverities.Info).ToList();
                notes.Add(ImportMessageDto.Info("Đã cập nhật học sinh."));
                result.RowResults.Add(new ImportRowResultDto { RowNumber = plan.Row.RowNumber, Key = student.StudentCode, Imported = true, Messages = notes });
            }

            // A guardian record shared by siblings is changed, and audited, once
            var plansByGuardian = plans.Where(p => p.ChangesGuardianRecord).GroupBy(p => p.Guardian!.Id);
            foreach (var sameGuardian in plansByGuardian)
            {
                await ApplyGuardianChangesAsync(sameGuardian.ToList(), actorUserId, ct);
                result.GuardiansUpdated++;
            }

            var acknowledgedWarnings = plans.SelectMany(p => p.RecordWarnings, (p, warning) => new { p.Student!.StudentCode, MessageCode = warning.Code }).ToList();
            await _auditService.LogActionAsync(actorUserId, AuditActions.StudentBulkImport, nameof(Student), null, null,
                new
                {
                    Mode = ImportModes.Update, UpdatedCount = result.SuccessCount, result.UnchangedCount,
                    result.GuardiansUpdated, AcknowledgedWarnings = acknowledgedWarnings
                }, null, ct);
            await _unitOfWork.SaveChangesAsync(ct);
            await _unitOfWork.CommitTransactionAsync(ct);
        }
        catch (Exception)
        {
            await _unitOfWork.RollbackTransactionAsync(CancellationToken.None);
            return ApiResponse<ImportStudentsResultDto>.Fail(SystemMessages.MSG50,
                new List<string> { "Không có học sinh nào được cập nhật: đã xảy ra lỗi hệ thống khi lưu. Vui lòng thử lại sau." });
        }
        return ApiResponse<ImportStudentsResultDto>.Ok(result, SystemMessages.MSG48);
    }

    private async Task ApplyStudentChangesAsync(UpdatePlan plan, int? actorUserId, CancellationToken ct)
    {
        var student = plan.Student!;
        var oldValues = new { student.FullName, student.DateOfBirth, student.Gender, student.ResidentialArea };
        if (plan.FullName != null) student.FullName = plan.FullName;
        if (plan.DateOfBirth != null) student.DateOfBirth = plan.DateOfBirth.Value;
        if (plan.Gender != null) student.Gender = plan.Gender;
        if (plan.ResidentialArea != null) student.ResidentialArea = plan.ResidentialArea;
        await _unitOfWork.Repository<Student>().UpdateAsync(student, ct);
        await _auditService.LogActionAsync(actorUserId, AuditActions.StudentUpdate, nameof(Student), student.Id.ToString(), oldValues,
            new
            {
                student.FullName, student.DateOfBirth, student.Gender, student.ResidentialArea,
                Source = UpdateImportSource, AcknowledgedAgeWarnings = plan.AgeWarnings
            }, null, ct);
    }

    private async Task ApplyRelationshipAsync(UpdatePlan plan, int? actorUserId, CancellationToken ct)
    {
        var link = plan.Link!;
        var oldValues = new { Relationship = link.Relationship.ToString(), link.IsPrimaryContact };
        link.Relationship = plan.Relationship!.Value;
        await _auditService.LogActionAsync(actorUserId, AuditActions.StudentGuardianUpdate, nameof(StudentGuardian),
            $"{link.StudentId}:{link.GuardianId}", oldValues,
            new { Relationship = link.Relationship.ToString(), link.IsPrimaryContact, Source = UpdateImportSource }, null, ct);
    }

    /// <summary>The rows of one guardian record: their values do not contradict each other (checked before).</summary>
    private async Task ApplyGuardianChangesAsync(List<UpdatePlan> plans, int? actorUserId, CancellationToken ct)
    {
        var guardian = plans[0].Guardian!;
        var oldValues = GuardianContactValues.Of(guardian);
        foreach (var plan in plans)
        {
            if (plan.GuardianName != null) guardian.FullName = plan.GuardianName;
            if (plan.GuardianPhone != null) guardian.PhoneNumber = plan.GuardianPhone;
            if (plan.GuardianEmail != null) guardian.Email = plan.GuardianEmail;
            if (plan.GuardianAddress != null) guardian.Address = plan.GuardianAddress;
        }
        await _unitOfWork.Repository<Guardian>().UpdateAsync(guardian, ct);
        await GuardianAccountContact.CopyToAccountAsync(_unitOfWork, guardian, ct);
        await _auditService.LogActionAsync(actorUserId, AuditActions.GuardianContactUpdate, nameof(Guardian), guardian.Id.ToString(), oldValues,
            new
            {
                guardian.FullName, guardian.PhoneNumber, guardian.Email, guardian.Occupation, guardian.Address,
                Source = UpdateImportSource
            }, null, ct);
    }

    /// <summary>Update only: Error > Warning > Update > No change.</summary>
    private static string UpdateOutcomeOf(ImportStudentRowDto item)
    {
        if (item.Messages.Any(m => m.Severity == ImportSeverities.Error)) return ImportRowOutcomes.Error;
        if (item.Messages.Any(m => m.Severity == ImportSeverities.Warning)) return ImportRowOutcomes.Warning;
        return item.Messages.Any(m => m.Severity == ImportSeverities.Info && m.Column != null)
            ? ImportRowOutcomes.Update
            : ImportRowOutcomes.NoChange;
    }

    #endregion

    #region Checks

    /// <summary>One plan per row, in file order, with the row's errors, changes and warnings.</summary>
    private async Task<List<UpdatePlan>> CheckUpdateRowsAsync(
        List<ImportStudentRowDto> rows, int schoolYearStartYear, bool confirmStep, HashSet<int> phoneNumberCellRows, CancellationToken ct)
    {
        var plans = await LoadUpdatePlansAsync(rows, ct);

        // OVR-23 (BR-79): a changed date of birth is compared with the grade of the student's class
        var studentIds = plans.Where(p => p.Student != null).Select(p => p.Student!.Id).ToList();
        var placementsByStudentId = await StudentPlacements.LoadAsync(_unitOfWork, studentIds, ct);

        var seenCodes = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var plan in plans)
        {
            var code = plan.Row.StudentCode?.Trim() ?? string.Empty;
            if (!CheckStudentCode(plan, code))
            {
                continue;
            }
            if (!seenCodes.Add(code))
            {
                plan.Messages.Add(ImportMessageDto.Error(ColCode, code, $"Mã học sinh '{ImportText.Key(code)}' bị trùng lặp trong Excel file."));
            }
            placementsByStudentId.TryGetValue(plan.Student!.Id, out var placements);
            CheckStudentCells(plan, placements, schoolYearStartYear, confirmStep);
            CheckGuardianCells(plan, phoneNumberCellRows.Contains(plan.Row.RowNumber));
        }

        CheckRowsAgainstEachOther(plans);
        CheckGuardianRelationships(plans);
        await CheckNewGuardianEmailsAsync(plans, ct);

        foreach (var plan in plans)
        {
            if (plan.Student != null && !plan.HasErrors)
            {
                AddChangeNotes(plan);
            }
        }
        await AddRecordWarningsAsync(plans, ct);
        return plans;
    }

    /// <summary>The stored student, primary guardian and link of every row.</summary>
    private async Task<List<UpdatePlan>> LoadUpdatePlansAsync(List<ImportStudentRowDto> rows, CancellationToken ct)
    {
        var codes = rows.Select(r => (r.StudentCode ?? string.Empty).Trim().ToUpperInvariant()).ToHashSet();
        var allStudents = (await _unitOfWork.Repository<Student>().GetAllAsync(ct)).ToList();
        var students = allStudents
            .Where(s => codes.Contains(s.StudentCode.ToUpperInvariant()))
            .GroupBy(s => s.StudentCode.ToUpperInvariant())
            .ToDictionary(g => g.Key, g => g.First());

        var studentIds = students.Values.Select(s => s.Id).ToList();
        var links = new List<StudentGuardian>();
        var linkRepository = _unitOfWork.Repository<StudentGuardian>();
        // A test double may leave the repository unset; then no student has a guardian
        if (linkRepository != null)
        {
            links = (await linkRepository.FindAsync(link => studentIds.Contains(link.StudentId), ct)).ToList();
        }

        // Primary guardian (BR-13): the link marked primary, which is the contact with calling order 1
        var primaryLinkByStudentId = links
            .Where(link => link.IsPrimaryContact || link.ContactOrder == 1)
            .GroupBy(link => link.StudentId)
            .ToDictionary(g => g.Key, g => g.OrderByDescending(link => link.IsPrimaryContact).First());

        var guardianIds = primaryLinkByStudentId.Values.Select(link => link.GuardianId).Distinct().ToList();
        var guardians = new Dictionary<int, Guardian>();
        var studentCountByGuardianId = new Dictionary<int, int>();
        var linksByGuardianId = new Dictionary<int, List<StoredGuardianLink>>();
        if (guardianIds.Count > 0)
        {
            guardians = (await _unitOfWork.Repository<Guardian>().FindAsync(g => guardianIds.Contains(g.Id), ct)).ToDictionary(g => g.Id);
            var guardianLinks = (await linkRepository!.FindAsync(link => guardianIds.Contains(link.GuardianId), ct)).ToList();
            studentCountByGuardianId = guardianLinks
                .GroupBy(link => link.GuardianId)
                .ToDictionary(g => g.Key, g => g.Count());

            var studentById = new Dictionary<int, Student>();
            foreach (var stored in allStudents)
            {
                studentById[stored.Id] = stored;
            }
            foreach (var guardianLink in guardianLinks)
            {
                studentById.TryGetValue(guardianLink.StudentId, out var linkedStudent);
                var label = GuardianRelationshipRule.StudentLabel(linkedStudent);
                if (!linksByGuardianId.TryGetValue(guardianLink.GuardianId, out var list))
                {
                    list = new List<StoredGuardianLink>();
                    linksByGuardianId[guardianLink.GuardianId] = list;
                }
                list.Add(new StoredGuardianLink(guardianLink.StudentId, guardianLink.Relationship, label));
            }
        }

        var plans = new List<UpdatePlan>();
        foreach (var row in rows)
        {
            var plan = new UpdatePlan { Row = row };
            var code = (row.StudentCode ?? string.Empty).Trim().ToUpperInvariant();
            if (students.TryGetValue(code, out var student))
            {
                plan.Student = student;
                if (primaryLinkByStudentId.TryGetValue(student.Id, out var link) && guardians.TryGetValue(link.GuardianId, out var guardian))
                {
                    plan.Link = link;
                    plan.Guardian = guardian;
                    plan.StudentsSharingGuardian = studentCountByGuardianId[guardian.Id];
                    plan.GuardianLinks = linksByGuardianId.TryGetValue(guardian.Id, out var storedLinks) ? storedLinks : new List<StoredGuardianLink>();
                }
            }
            plans.Add(plan);
        }
        return plans;
    }

    private static bool CheckStudentCode(UpdatePlan plan, string code)
    {
        if (code.Length == 0)
        {
            plan.Messages.Add(ImportMessageDto.Error(ColCode, code, "Thiếu mã học sinh."));
            return false;
        }
        if (!StudentValidationHelper.IsValidStudentCode(code))
        {
            plan.Messages.Add(ImportMessageDto.Error(ColCode, code, $"Mã học sinh '{ImportText.Key(code)}' không hợp lệ ({StudentValidationHelper.StudentCodeRule})."));
            return false;
        }
        if (plan.Student == null)
        {
            plan.Messages.Add(ImportMessageDto.Error(ColCode, code,
                $"Mã học sinh '{ImportText.Key(code)}' chưa có trong SAWP: chế độ Chỉ cập nhật chỉ sửa học sinh đã có."));
            return false;
        }
        return true;
    }

    private static void CheckStudentCells(
        UpdatePlan plan, List<StudentPlacements.Placement>? placements, int schoolYearStartYear, bool confirmStep)
    {
        var student = plan.Student!;
        var name = plan.Row.FullName?.Trim() ?? string.Empty;
        if (name.Length > 0)
        {
            var nameError = StudentValidationHelper.ValidateFullName(name, "họ và tên học sinh");
            if (nameError != null)
                plan.Messages.Add(ImportMessageDto.Error(ColFullName, name, nameError));
            else if (name != student.FullName)
                plan.FullName = name;
        }

        var dobText = plan.Row.DateOfBirth?.Trim() ?? string.Empty;
        if (dobText.Length > 0)
        {
            var dobErrors = CheckBirthDate(dobText, confirmStep, out var dob);
            plan.Messages.AddRange(dobErrors);
            if (dobErrors.Count == 0 && dob.Date != student.DateOfBirth.Date)
            {
                plan.DateOfBirth = dob.Date;
                plan.AgeWarnings = StudentPlacements.WarningsFor(dob, placements, schoolYearStartYear, student.StudentCode);
            }
        }

        var gender = plan.Row.Gender?.Trim() ?? string.Empty;
        if (gender.Length > 0)
        {
            if (!StudentValidationHelper.TryNormalizeGender(gender, out var normalizedGender))
                plan.Messages.Add(ImportMessageDto.Error(ColGender, gender, $"Giới tính '{ImportText.Key(gender)}' không hợp lệ (chỉ chấp nhận đúng 'Nam' hoặc 'Nữ')."));
            else if (normalizedGender != student.Gender)
                plan.Gender = normalizedGender;
        }

        var address = plan.Row.ResidentialArea?.Trim() ?? string.Empty;
        if (address.Length > 0)
        {
            var addressError = TextValidationHelper.ValidateOptionalText(address, "địa chỉ thường trú", StudentValidationHelper.ResidentialAreaMaxLength);
            if (addressError != null)
            {
                plan.Messages.Add(ImportMessageDto.Error(ColAddress, address, addressError));
            }
            else
            {
                // The one address column is the student's address and the primary guardian's
                if (address != student.ResidentialArea) plan.ResidentialArea = address;
                if (plan.Guardian != null && address != plan.Guardian.Address) plan.GuardianAddress = address;
            }
        }
    }

    private static void CheckGuardianCells(UpdatePlan plan, bool phoneIsNumberCell)
    {
        var name = plan.Row.GuardianName?.Trim() ?? string.Empty;
        var phone = plan.Row.GuardianPhone?.Trim() ?? string.Empty;
        var email = plan.Row.GuardianEmail?.Trim() ?? string.Empty;
        var relationship = plan.Row.Relationship?.Trim() ?? string.Empty;

        var hasGuardianCells = name.Length > 0 || phone.Length > 0 || email.Length > 0 || relationship.Length > 0;
        if (!hasGuardianCells)
        {
            return;
        }
        var guardian = plan.Guardian;
        if (guardian == null)
        {
            plan.Messages.Add(ImportMessageDto.Error(ColGuardianName, name,
                "Học sinh chưa có người giám hộ chính: hãy thêm ở mục Người giám hộ, Excel file cập nhật không thêm người giám hộ."));
            return;
        }

        if (name.Length > 0)
        {
            var nameError = StudentValidationHelper.ValidateFullName(name, "họ tên phụ huynh");
            if (nameError != null)
                plan.Messages.Add(ImportMessageDto.Error(ColGuardianName, name, nameError));
            else if (name != guardian.FullName)
                plan.GuardianName = name;
        }

        if (relationship.Length > 0)
        {
            if (!StudentValidationHelper.TryParseRelationship(relationship, out var relationshipType))
            {
                var allowed = string.Join(", ", StudentValidationHelper.ImportRelationships.Keys);
                plan.Messages.Add(ImportMessageDto.Error(ColRelationship, relationship, $"Quan hệ '{ImportText.Key(relationship)}' không hợp lệ (chấp nhận: {allowed})."));
            }
            else if (relationshipType != plan.Link!.Relationship)
            {
                plan.Relationship = relationshipType;
            }
        }

        if (phone.Length > 0)
        {
            if (!StudentValidationHelper.IsValidPhone(phone))
            {
                plan.Messages.Add(phoneIsNumberCell
                    ? ImportMessageDto.Error(ColGuardianPhone, phone, NumberCellError("SĐT phụ huynh", phone))
                    : ImportMessageDto.Error(ColGuardianPhone, phone, $"SĐT phụ huynh '{ImportText.Key(phone)}': {SystemMessages.MSG122.Content}", SystemMessages.MSG122.Code));
            }
            else if (phone != guardian.PhoneNumber)
            {
                plan.GuardianPhone = phone;
            }
        }

        if (email.Length > 0)
        {
            var sameEmail = GuardianMatcher.NormalizeEmail(email) == GuardianMatcher.NormalizeEmail(guardian.Email);
            if (!EmailAddressRules.IsValid(email))
            {
                plan.Messages.Add(ImportMessageDto.Error(ColGuardianEmail, email, $"Email phụ huynh '{ImportText.Key(email)}': {SystemMessages.MSG123.Content}", SystemMessages.MSG123.Code));
            }
            else if (!sameEmail && guardian.UserId != null)
            {
                // BR-69: the account's email changes only through the confirmation link (UC-12 A2)
                plan.Messages.Add(ImportMessageDto.Error(ColGuardianEmail, email,
                    "Phụ huynh đã có tài khoản: không đổi email bằng Excel file. Hãy dùng chức năng đổi email phụ huynh ở trang Tài khoản phụ huynh."));
            }
            else if (!sameEmail)
            {
                plan.GuardianEmail = email;
            }
        }
    }

    /// <summary>
    /// Rows of siblings change one guardian record: when a row changes a value, the other rows of that record must not say
    /// something else. Two rows that give the same new email to different guardian records are refused too.
    /// </summary>
    private static void CheckRowsAgainstEachOther(List<UpdatePlan> plans)
    {
        var rowsByGuardian = plans.Where(p => p.Guardian != null).GroupBy(p => p.Guardian!.Id);
        foreach (var sameGuardian in rowsByGuardian)
        {
            CheckSiblingRows(sameGuardian.ToList());
        }

        var changingEmail = plans.Where(p => p.GuardianEmail != null).ToList();
        foreach (var plan in changingEmail)
        {
            var email = GuardianMatcher.NormalizeEmail(plan.GuardianEmail);
            foreach (var other in changingEmail)
            {
                var sameEmail = GuardianMatcher.NormalizeEmail(other.GuardianEmail) == email;
                if (other.Guardian!.Id != plan.Guardian!.Id && sameEmail)
                {
                    plan.Messages.Add(ImportMessageDto.Error(ColGuardianEmail, plan.GuardianEmail!,
                        $"Row {other.Row.RowNumber} đặt cùng email này cho một phụ huynh khác."));
                }
            }
        }
    }

    /// <summary>
    /// The rows of one guardian record. The filled cells are compared, not only the changes: a row that repeats the stored
    /// value contradicts a sibling's row with a new one.
    /// </summary>
    private static void CheckSiblingRows(List<UpdatePlan> rows)
    {
        foreach (var plan in rows)
        {
            foreach (var other in rows)
            {
                if (ReferenceEquals(plan, other)) continue;

                var row = plan.Row;
                var otherRow = other.Row;

                var nameChanges = plan.GuardianName != null || other.GuardianName != null;
                if (nameChanges) AddContradiction(plan.Messages, otherRow.RowNumber, ColGuardianName, row.GuardianName, otherRow.GuardianName);

                var phoneChanges = plan.GuardianPhone != null || other.GuardianPhone != null;
                if (phoneChanges) AddContradiction(plan.Messages, otherRow.RowNumber, ColGuardianPhone, row.GuardianPhone, otherRow.GuardianPhone);

                var emailChanges = plan.GuardianEmail != null || other.GuardianEmail != null;
                var sameEmail = GuardianMatcher.NormalizeEmail(row.GuardianEmail) == GuardianMatcher.NormalizeEmail(otherRow.GuardianEmail);
                if (emailChanges && !sameEmail) AddContradiction(plan.Messages, otherRow.RowNumber, ColGuardianEmail, row.GuardianEmail, otherRow.GuardianEmail);

                var addressChanges = plan.GuardianAddress != null || other.GuardianAddress != null;
                if (addressChanges) AddContradiction(plan.Messages, otherRow.RowNumber, ColAddress, row.ResidentialArea, otherRow.ResidentialArea);
            }
        }
    }

    /// <summary>A stored link of a guardian record: the student, the relationship and "Name (code)" of the student.</summary>
    private sealed record StoredGuardianLink(int StudentId, RelationshipTypes Relationship, string StudentLabel);

    /// <summary>
    /// OVR-75: after this file, a guardian record may not be Bố of one student and Mẹ of another. The relationship of each
    /// of its students is the stored one, replaced by the row of that student when the row changes it; every row that
    /// changes a relationship into a clash is refused with MSG349, naming the other student (and its row, if in the file).
    /// </summary>
    private static void CheckGuardianRelationships(List<UpdatePlan> plans)
    {
        var rowsByGuardian = plans.Where(p => p.Guardian != null && p.Student != null).GroupBy(p => p.Guardian!.Id);
        foreach (var sameGuardian in rowsByGuardian)
        {
            var rows = sameGuardian.ToList();

            // The relationship each student will have, and how to name that student in a message (its values marked as keys)
            var relationshipByStudentId = new Dictionary<int, RelationshipTypes>();
            var labelByStudentId = new Dictionary<int, string>();
            foreach (var link in rows[0].GuardianLinks)
            {
                relationshipByStudentId[link.StudentId] = link.Relationship;
                labelByStudentId[link.StudentId] = ImportText.Key(link.StudentLabel);
            }
            foreach (var plan in rows)
            {
                if (plan.Relationship == null) continue;
                relationshipByStudentId[plan.Student!.Id] = plan.Relationship.Value;
                var code = plan.Row.StudentCode?.Trim() ?? string.Empty;
                labelByStudentId[plan.Student.Id] = $"{ImportText.Key(code)} (row {plan.Row.RowNumber})";
            }

            foreach (var plan in rows)
            {
                if (plan.Relationship == null) continue;
                foreach (var (otherStudentId, otherRelationship) in relationshipByStudentId)
                {
                    if (otherStudentId == plan.Student!.Id) continue;
                    if (!GuardianRelationshipRule.Contradicts(otherRelationship, plan.Relationship.Value)) continue;
                    var text = GuardianRelationshipRule.Message(plan.Guardian!.FullName, otherRelationship,
                        labelByStudentId[otherStudentId], plan.Relationship.Value);
                    plan.Messages.Add(ImportMessageDto.Error(ColRelationship, plan.Row.Relationship ?? string.Empty, text, SystemMessages.MSG349.Code));
                    break;
                }
            }
        }
    }

    /// <summary>Refuses a row when its cell and the other row's cell are both filled and differ; an empty cell says nothing.</summary>
    private static void AddContradiction(List<ImportMessageDto> messages, int otherRowNumber, string column, string? cell, string? otherCell)
    {
        var value = cell?.Trim() ?? string.Empty;
        var otherValue = otherCell?.Trim() ?? string.Empty;
        if (value.Length == 0 || otherValue.Length == 0 || value == otherValue) return;
        messages.Add(ImportMessageDto.Error(column, value,
            $"{column} khác với row {otherRowNumber} ('{ImportText.Key(otherValue)}') trong khi hai học sinh dùng chung hồ sơ phụ huynh: hãy ghi cùng một giá trị."));
    }

    /// <summary>BR-68: a new email belongs to no other guardian record and to no enabled staff account.</summary>
    private async Task CheckNewGuardianEmailsAsync(List<UpdatePlan> plans, CancellationToken ct)
    {
        var changing = plans.Where(p => p.GuardianEmail != null).ToList();
        if (changing.Count == 0) return;

        var newEmails = changing.Select(p => GuardianMatcher.NormalizeEmail(p.GuardianEmail)).Distinct().ToList();
        var guardians = await _unitOfWork.Repository<Guardian>().GetAllAsync(ct);
        var accounts = await _unitOfWork.Users.Query()
            .Include(u => u.UserRoles).ThenInclude(ur => ur.Role)
            .Where(u => u.Status != AccountStatus.Deactivated && newEmails.Contains(u.Email.ToLower()))
            .ToListAsync(ct);

        foreach (var plan in changing)
        {
            var email = GuardianMatcher.NormalizeEmail(plan.GuardianEmail);
            var usedByGuardian = guardians.Any(g => g.Id != plan.Guardian!.Id && GuardianMatcher.NormalizeEmail(g.Email) == email);
            var usedByStaff = accounts.Any(u => u.Email.ToLowerInvariant() == email && IsStaffAccount(u));
            if (usedByGuardian)
            {
                plan.Messages.Add(ImportMessageDto.Error(ColGuardianEmail, plan.GuardianEmail,
                    "Email này đã thuộc về một hồ sơ người giám hộ khác: người giám hộ khác thì liên kết ở mục Người giám hộ."));
            }
            if (usedByStaff)
            {
                plan.Messages.Add(ImportMessageDto.Error(ColGuardianEmail, plan.GuardianEmail,
                    "Email này đang là email của một tài khoản nhân sự: phụ huynh cần một email khác."));
            }
        }
    }

    /// <summary>A staff account is an account with any role other than Parent (BR-68).</summary>
    private static bool IsStaffAccount(User user)
    {
        return user.UserRoles.Any(ur => ur.Role != null && !ur.Role.Name.Equals(UserRoles.Parent.ToString(), StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>The preview's lines "value in SAWP → value in the file", one per changed field.</summary>
    private static void AddChangeNotes(UpdatePlan plan)
    {
        var student = plan.Student!;
        void Note(string column, string? stored, string? fromFile)
        {
            if (fromFile == null) return;
            plan.Messages.Add(ImportMessageDto.Info(column, fromFile, $"'{ImportText.Key(stored)}' → '{ImportText.Key(fromFile)}'"));
        }

        Note(ColFullName, student.FullName, plan.FullName);
        Note(ColDateOfBirth, student.DateOfBirth.ToString(WarningDateFormat), plan.DateOfBirth?.ToString(WarningDateFormat));
        Note(ColGender, student.Gender, plan.Gender);
        Note(ColAddress, student.ResidentialArea, plan.ResidentialArea);

        var guardian = plan.Guardian;
        if (guardian == null) return;

        Note(ColGuardianName, guardian.FullName, plan.GuardianName);
        if (plan.Relationship != null)
        {
            Note(ColRelationship, RelationshipText(plan.Link!.Relationship), RelationshipText(plan.Relationship.Value));
        }
        Note(ColGuardianPhone, guardian.PhoneNumber, plan.GuardianPhone);
        Note(ColGuardianEmail, guardian.Email, plan.GuardianEmail);
        if (plan.GuardianAddress != null)
        {
            plan.Messages.Add(ImportMessageDto.Info(ColAddress, plan.GuardianAddress,
                $"Địa chỉ phụ huynh: '{ImportText.Key(guardian.Address)}' → '{ImportText.Key(plan.GuardianAddress)}'"));
        }
        if (plan.ChangesGuardianRecord && plan.StudentsSharingGuardian > 1)
        {
            plan.Messages.Add(ImportMessageDto.Info(
                $"Hồ sơ phụ huynh dùng chung cho {plan.StudentsSharingGuardian} học sinh: thay đổi áp dụng cho tất cả."));
        }
    }

    private static string RelationshipText(RelationshipTypes type)
    {
        return StudentValidationHelper.ImportRelationships.First(pair => pair.Value == type).Key;
    }

    #endregion

    #region Warnings about the changed records

    /// <summary>
    /// MSG337: the primary guardian's name changes. MSG336: a record the row changes was changed in SAWP, other than by
    /// an import, after it was last imported. A record no import has written gets no MSG336.
    /// </summary>
    private async Task AddRecordWarningsAsync(List<UpdatePlan> plans, CancellationToken ct)
    {
        var changing = plans.Where(p => p.HasChanges && !p.HasErrors).ToList();
        if (changing.Count == 0) return;

        foreach (var plan in changing.Where(p => p.GuardianName != null))
        {
            plan.RecordWarnings.Add(ImportMessageDto.Warning(ColGuardianName, plan.GuardianName!,
                SystemMessages.MSG337.Content, SystemMessages.MSG337.Code));
        }

        var history = await LoadRecordHistoryAsync(changing, ct);
        var lastEdits = new List<(UpdatePlan Plan, string Column, AuditLog Edit)>();
        foreach (var plan in changing)
        {
            if (plan.ChangesStudent)
            {
                var edit = history.EditSinceLastImport(StudentKey(plan.Student!.Id));
                if (edit != null) lastEdits.Add((plan, ColFullName, edit));
            }
            if (plan.ChangesGuardianRecord || plan.Relationship != null)
            {
                var edit = history.EditSinceLastImport(GuardianKey(plan.Guardian!.Id), LinkKey(plan.Link!));
                if (edit != null) lastEdits.Add((plan, ColGuardianName, edit));
            }
        }
        if (lastEdits.Count == 0) return;

        var editorIds = lastEdits.Where(x => x.Edit.UserId != null).Select(x => x.Edit.UserId!.Value).Distinct().ToList();
        var editors = (await _unitOfWork.Repository<User>().FindAsync(u => editorIds.Contains(u.Id), ct)).ToDictionary(u => u.Id, u => u.FullName);

        foreach (var (plan, column, edit) in lastEdits)
        {
            var editor = UnknownEditor;
            if (edit.UserId != null && editors.TryGetValue(edit.UserId.Value, out var fullName))
            {
                editor = fullName;
            }
            var editedAt = DateTime.SpecifyKind(edit.Timestamp, DateTimeKind.Utc);
            if (_schoolClock != null)
            {
                editedAt = _schoolClock.ToSchoolTime(editedAt);
            }
            var text = SystemMessages.MSG336.Content
                .Replace(SystemMessages.MSG336_PLACEHOLDER_EDITOR, editor)
                .Replace(SystemMessages.MSG336_PLACEHOLDER_DATE, editedAt.ToString(WarningDateFormat, System.Globalization.CultureInfo.InvariantCulture));
            plan.RecordWarnings.Add(ImportMessageDto.Warning(column, string.Empty, text, SystemMessages.MSG336.Code));
        }
    }

    private static string StudentKey(int studentId) => $"{nameof(Student)}:{studentId}";
    private static string GuardianKey(int guardianId) => $"{nameof(Guardian)}:{guardianId}";
    private static string LinkKey(StudentGuardian link) => $"{nameof(StudentGuardian)}:{link.StudentId}:{link.GuardianId}";

    /// <summary>When each record was last imported, and its latest change made in SAWP by anything but an import.</summary>
    private sealed class RecordHistory
    {
        private readonly Dictionary<string, DateTime> _lastImport = new();
        private readonly Dictionary<string, AuditLog> _lastEdit = new();

        public void AddImport(string key, DateTime at)
        {
            if (!_lastImport.TryGetValue(key, out var known) || at > known) _lastImport[key] = at;
        }

        public void AddEdit(string key, AuditLog entry)
        {
            if (!_lastEdit.TryGetValue(key, out var known) || entry.Timestamp > known.Timestamp) _lastEdit[key] = entry;
        }

        /// <summary>
        /// The latest edit of any of the keys (a guardian record and its link count as one record) made after the latest
        /// import of them; null when there is none, or when no import ever wrote them.
        /// </summary>
        public AuditLog? EditSinceLastImport(params string[] keys)
        {
            DateTime? imported = null;
            AuditLog? edit = null;
            foreach (var key in keys)
            {
                if (_lastImport.TryGetValue(key, out var at) && (imported == null || at > imported)) imported = at;
                if (_lastEdit.TryGetValue(key, out var entry) && (edit == null || entry.Timestamp > edit.Timestamp)) edit = entry;
            }
            if (imported == null || edit == null || edit.Timestamp <= imported) return null;
            return edit;
        }
    }

    /// <summary>Reads the audit log of the records the rows change.</summary>
    private async Task<RecordHistory> LoadRecordHistoryAsync(List<UpdatePlan> plans, CancellationToken ct)
    {
        var history = new RecordHistory();
        var auditRepository = _unitOfWork.Repository<AuditLog>();
        // A test double may leave the repository unset; then there is no history
        if (auditRepository == null) return history;

        var studentIds = plans.Select(p => p.Student!.Id).Distinct().ToList();
        var guardianPlans = plans.Where(p => p.Guardian != null).ToList();
        var guardianIds = guardianPlans.Select(p => p.Guardian!.Id).Distinct().ToList();
        // The account of a guardian: its email changes are audited on the User, and change the record too
        var guardianIdByUserId = new Dictionary<int, int>();
        foreach (var plan in guardianPlans)
        {
            var guardian = plan.Guardian!;
            if (guardian.UserId != null) guardianIdByUserId[guardian.UserId.Value] = guardian.Id;
        }

        var studentEntityIds = studentIds.Select(id => id.ToString()).ToList();
        var guardianEntityIds = guardianIds.Select(id => id.ToString()).ToList();
        var linkEntityIds = guardianPlans.Select(p => $"{p.Link!.StudentId}:{p.Link.GuardianId}").Distinct().ToList();
        var userEntityIds = guardianIdByUserId.Keys.Select(id => id.ToString()).ToList();

        var entries = await auditRepository.FindAsync(log =>
            log.Action == AuditActions.StudentBulkImport
            || (log.EntityName == nameof(Student) && log.EntityId != null && studentEntityIds.Contains(log.EntityId)
                && (log.Action == AuditActions.StudentUpdate || log.Action == AuditActions.StudentResolveDuplicate))
            || (log.EntityName == nameof(Guardian) && log.EntityId != null && guardianEntityIds.Contains(log.EntityId)
                && log.Action == AuditActions.GuardianContactUpdate)
            || (log.EntityName == nameof(StudentGuardian) && log.EntityId != null && linkEntityIds.Contains(log.EntityId)
                && log.Action == AuditActions.StudentGuardianUpdate)
            || (log.EntityName == nameof(User) && log.EntityId != null && userEntityIds.Contains(log.EntityId)
                && (log.Action == AuditActions.UserChangeEmail || log.Action == AuditActions.AccountRequestResendActivation)),
            ct);

        foreach (var entry in entries)
        {
            if (entry.Action == AuditActions.StudentBulkImport)
            {
                foreach (var id in ReadIds(entry.NewValues, "ImportedStudentIds")) history.AddImport(StudentKey(id), entry.Timestamp);
                foreach (var id in ReadIds(entry.NewValues, "CreatedGuardianIds")) history.AddImport(GuardianKey(id), entry.Timestamp);
                continue;
            }

            if (entry.EntityName == nameof(User))
            {
                if (ChangedAccountEmail(entry))
                {
                    history.AddEdit(GuardianKey(guardianIdByUserId[int.Parse(entry.EntityId!)]), entry);
                }
                continue;
            }

            var key = $"{entry.EntityName}:{entry.EntityId}";
            var fromImport = ReadText(entry.NewValues, "Source") == UpdateImportSource;
            if (fromImport) history.AddImport(key, entry.Timestamp);
            else history.AddEdit(key, entry);
        }
        return history;
    }

    /// <summary>
    /// Whether an entry on an account records an email that did change: a confirmed change (UC-12 A2), or an activation
    /// link sent again to a corrected address. A change that only waits for its confirmation link does not count.
    /// </summary>
    private static bool ChangedAccountEmail(AuditLog entry)
    {
        if (entry.Action == AuditActions.UserChangeEmail)
        {
            return ReadText(entry.NewValues, "Email") != null;
        }
        return ReadText(entry.OldValues, "Email") != null;
    }

    private static string? ReadText(string? json, string property)
    {
        if (json == null) return null;
        using var document = JsonDocument.Parse(json);
        var root = document.RootElement;
        if (root.ValueKind != JsonValueKind.Object || !root.TryGetProperty(property, out var value)) return null;
        if (value.ValueKind != JsonValueKind.String) return null;
        return value.GetString();
    }

    private static List<int> ReadIds(string? json, string property)
    {
        var ids = new List<int>();
        if (json == null) return ids;
        using var document = JsonDocument.Parse(json);
        var root = document.RootElement;
        if (root.ValueKind != JsonValueKind.Object || !root.TryGetProperty(property, out var value)) return ids;
        if (value.ValueKind != JsonValueKind.Array) return ids;
        foreach (var element in value.EnumerateArray())
        {
            ids.Add(element.GetInt32());
        }
        return ids;
    }

    #endregion

    /// <summary>
    /// The date of birth as typed (dd/MM/yyyy; yyyy-MM-dd from the preview at confirm): an error only when it is not a
    /// real date or lies in the future (OVR-23, BR-79). The age is checked by the caller.
    /// </summary>
    private static List<ImportMessageDto> CheckBirthDate(string dobText, bool confirmStep, out DateTime dob)
    {
        var errors = new List<ImportMessageDto>();
        if (!StudentValidationHelper.TryParseExcelDateSlashOnly(dobText, out dob)
            && !(confirmStep && DateTime.TryParseExact(dobText, "yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture,
                System.Globalization.DateTimeStyles.None, out dob)))
        {
            errors.Add(ImportMessageDto.Error(ColDateOfBirth, dobText,
                $"Ngày sinh '{ImportText.Key(dobText)}' không đúng định dạng bắt buộc dd/MM/yyyy (không dùng dd-MM-yyyy hoặc chữ)."));
            return errors;
        }
        var birthDateError = StudentAgeRule.BirthDateError(dob, DateTime.UtcNow.Date);
        if (birthDateError != null)
        {
            errors.Add(ImportMessageDto.Error(ColDateOfBirth, dobText, birthDateError));
        }
        return errors;
    }
}
