using Core.Common;
using Core.Constants;
using Core.DTOs;
using Core.Entities;
using Core.Enums;
using Core.Interfaces;
using Microsoft.EntityFrameworkCore;
using Services.Interfaces;

namespace Services.Implementations;

public class StudentService : IStudentService
{
    private readonly IUnitOfWork _unitOfWork;
    private readonly IAuditService _auditService;

    private readonly ISchoolClock _clock;

    public StudentService(IUnitOfWork unitOfWork, IAuditService auditService, ISchoolClock clock)
    {
        _unitOfWork = unitOfWork;
        _auditService = auditService;
        _clock = clock;
    }

    public async Task<ApiResponse<StudentProfileDto>> GetStudentProfileAsync(
        int studentId,
        int? requestingUserId = null,
        string? requestingUserRole = null,
        CancellationToken cancellationToken = default)
    {
        var isDeniedRole = string.Equals(requestingUserRole, UserRoles.ServiceStaff.ToString(), StringComparison.OrdinalIgnoreCase)
            || string.Equals(requestingUserRole, UserRoles.Admin.ToString(), StringComparison.OrdinalIgnoreCase);
        if (isDeniedRole)
        {
            return ApiResponse<StudentProfileDto>.Fail(SystemMessages.MSG10);
        }

        var fastLookup = await _unitOfWork.Students.GetStudentProfileDtoAsync(studentId, cancellationToken);
        if (fastLookup != null)
        {
            if (!string.IsNullOrEmpty(requestingUserRole) && requestingUserId.HasValue)
            {
                if (string.Equals(requestingUserRole, UserRoles.Parent.ToString(), StringComparison.OrdinalIgnoreCase))
                {
                    if (!fastLookup.GuardianUserIds.Contains(requestingUserId.Value))
                    {
                        return ApiResponse<StudentProfileDto>.Fail(SystemMessages.MSG10);
                    }
                }
                else if (string.Equals(requestingUserRole, UserRoles.Teacher.ToString(), StringComparison.OrdinalIgnoreCase))
                {
                    if (!fastLookup.HomeroomTeacherUserIds.Contains(requestingUserId.Value))
                    {
                        return ApiResponse<StudentProfileDto>.Fail(SystemMessages.MSG10);
                    }
                }
            }

            return ApiResponse<StudentProfileDto>.Ok(fastLookup.Profile);
        }

        var student = await _unitOfWork.Students.GetStudentWithProfileAsync(studentId, cancellationToken);
        if (student == null)
        {
            return ApiResponse<StudentProfileDto>.Fail(SystemMessages.MSG11);
        }

        // BR-06, BR-07, BR-51: Data Scope Authorization
        if (!string.IsNullOrEmpty(requestingUserRole) && requestingUserId.HasValue)
        {
            if (string.Equals(requestingUserRole, UserRoles.Parent.ToString(), StringComparison.OrdinalIgnoreCase))
            {
                var isLinked = student.StudentGuardians.Any(sg => ParentScope.IsManagedBy(sg, requestingUserId.Value)); // OVR-12
                if (!isLinked)
                {
                    return ApiResponse<StudentProfileDto>.Fail(SystemMessages.MSG10);
                }
            }
            else if (string.Equals(requestingUserRole, UserRoles.Teacher.ToString(), StringComparison.OrdinalIgnoreCase))
            {
                var isHomeroom = student.ClassAssignments
                    .Any(ca => ca.IsActive && ca.Class.HomeroomTeacher != null && ca.Class.HomeroomTeacher.UserId == requestingUserId.Value);
                if (!isHomeroom)
                {
                    return ApiResponse<StudentProfileDto>.Fail(SystemMessages.MSG10);
                }
            }
        }

        var profileDto = MapToStudentProfileDto(student);
        return ApiResponse<StudentProfileDto>.Ok(profileDto);
    }

    public async Task<ApiResponse<PaginatedResult<StudentProfileDto>>> GetStudentsPagedAsync(
        StudentFilterDto filter,
        CancellationToken cancellationToken = default)
    {
        var baseQuery = _unitOfWork.Repository<Student>()
            .Query()
            .AsNoTracking();

        var searchTerm = !string.IsNullOrWhiteSpace(filter.SearchTerm) ? filter.SearchTerm : filter.Keyword;
        if (!string.IsNullOrWhiteSpace(searchTerm))
        {
            var term = System.Text.RegularExpressions.Regex.Replace(searchTerm.Trim(), @"\s+", " ").ToLower();
            baseQuery = baseQuery.Where(s => s.StudentCode.ToLower().Contains(term)
                || s.FullName.ToLower().Contains(term)
                || (s.ResidentialArea != null && s.ResidentialArea.ToLower().Contains(term))
                || s.StudentGuardians.Any(sg => sg.Guardian.FullName.ToLower().Contains(term)));
        }

        if (!string.IsNullOrWhiteSpace(filter.Status))
        {
            baseQuery = baseQuery.Where(s => s.Status == filter.Status);
        }

        if (filter.ClassId.HasValue)
        {
            baseQuery = baseQuery.Where(s => s.ClassAssignments.Any(ca => ca.IsActive && ca.ClassId == filter.ClassId.Value));
        }
        else if (filter.UnassignedOnly == true)
        {
            baseQuery = baseQuery.Where(s => !s.ClassAssignments.Any(ca => ca.IsActive && (ca.Class.SchoolYear == null || ca.Class.SchoolYear.IsActive)));
        }

        if (filter.Grade.HasValue)
        {
            baseQuery = baseQuery.Where(s => s.ClassAssignments.Any(ca => ca.IsActive && ca.Class.Grade == filter.Grade.Value));
        }

        if (filter.SchoolYearId.HasValue)
        {
            baseQuery = baseQuery.Where(s => s.ClassAssignments.Any(ca => ca.IsActive && ca.Class.SchoolYearId == filter.SchoolYearId.Value));
        }

        var pageIndex = filter.PageIndex <= 0 ? 1 : filter.PageIndex;
        var pageSize = filter.PageSize <= 0 ? 20 : filter.PageSize;

        var totalItems = await baseQuery.CountAsync(cancellationToken);
        if (totalItems == 0 || (pageIndex - 1) * pageSize >= totalItems)
        {
            return ApiResponse<PaginatedResult<StudentProfileDto>>.Ok(
                new PaginatedResult<StudentProfileDto>(new List<StudentProfileDto>(), totalItems, pageIndex, pageSize));
        }

        // Two-step pageIds fetch avoids 4x split-query re-evaluation and keeps sort grants minimal
        var pageIds = await baseQuery
            .OrderByDescending(s => s.CreatedAt)
            .ThenByDescending(s => s.Id)
            .Skip((pageIndex - 1) * pageSize)
            .Take(pageSize)
            .Select(s => s.Id)
            .ToListAsync(cancellationToken);

        var rows = await _unitOfWork.Repository<Student>()
            .Query()
            .AsNoTracking()
            .Where(s => pageIds.Contains(s.Id))
            .Select(s => new
            {
                s.Id,
                s.StudentCode,
                s.FullName,
                s.DateOfBirth,
                s.Gender,
                s.EnrollmentDate,
                s.Status,
                s.ResidentialArea,
                s.IsSpecialNeeds,
                s.SpecialNeedsNotes,
                s.CreatedAt,
                ActiveClass = s.ClassAssignments
                    .Where(ca => ca.IsActive && (ca.Class.SchoolYear == null || ca.Class.SchoolYear.IsActive))
                    .Select(ca => new
                    {
                        ca.Class.Id,
                        ca.Class.ClassName,
                        ca.Class.Grade,
                        HomeroomTeacherName = ca.Class.HomeroomTeacher != null && ca.Class.HomeroomTeacher.User != null
                            ? ca.Class.HomeroomTeacher.User.FullName
                            : null
                    })
                    .FirstOrDefault(),
                Guardians = s.StudentGuardians
                    .Select(sg => new
                    {
                        sg.GuardianId,
                        sg.Guardian.UserId,
                        sg.Guardian.FullName,
                        sg.Guardian.PhoneNumber,
                        sg.Guardian.Email,
                        sg.Guardian.Occupation,
                        sg.Guardian.Address,
                        Relationship = (int)sg.Relationship,
                        RelationshipName = sg.Relationship.ToString(),
                        sg.IsPrimaryContact
                    })
                    .ToList()
            })
            .ToListAsync(cancellationToken);

        var orderMap = pageIds
            .Select((id, idx) => new { id, idx })
            .ToDictionary(x => x.id, x => x.idx);

        var dtoList = rows
            .OrderBy(r => orderMap[r.Id])
            .Select(r =>
            {
                var primaryGuardian = r.Guardians.FirstOrDefault(g => g.IsPrimaryContact) ?? r.Guardians.FirstOrDefault();
                return new StudentProfileDto
                {
                    Id = r.Id,
                    StudentCode = r.StudentCode,
                    FullName = r.FullName,
                    DateOfBirth = r.DateOfBirth,
                    Gender = r.Gender,
                    EnrollmentDate = r.EnrollmentDate,
                    Status = r.Status,
                    Address = r.ResidentialArea ?? primaryGuardian?.Address,
                    ResidentialArea = r.ResidentialArea,
                    IsSpecialNeeds = r.IsSpecialNeeds,
                    SpecialNeedsNotes = r.SpecialNeedsNotes,
                    CurrentClassId = r.ActiveClass?.Id,
                    CurrentClassName = r.ActiveClass?.ClassName,
                    CurrentGrade = r.ActiveClass?.Grade,
                    HomeroomTeacherName = r.ActiveClass?.HomeroomTeacherName,
                    PrimaryGuardianName = primaryGuardian?.FullName,
                    PrimaryGuardianPhone = primaryGuardian?.PhoneNumber,
                    GuardiansCount = r.Guardians.Count,
                    CreatedAt = r.CreatedAt,
                    Guardians = r.Guardians.Select(g => new StudentGuardianItemDto
                    {
                        GuardianId = g.GuardianId,
                        UserId = g.UserId,
                        FullName = g.FullName,
                        PhoneNumber = g.PhoneNumber,
                        Email = g.Email,
                        Occupation = g.Occupation,
                        Address = g.Address,
                        Relationship = g.Relationship,
                        RelationshipName = g.RelationshipName,
                        IsPrimaryContact = g.IsPrimaryContact
                    }).ToList()
                };
            })
            .ToList();

        var paginated = new PaginatedResult<StudentProfileDto>(dtoList, totalItems, pageIndex, pageSize);
        return ApiResponse<PaginatedResult<StudentProfileDto>>.Ok(paginated);
    }

    public async Task<ApiResponse<StudentProfileDto>> CreateStudentAsync(
        CreateStudentDto request,
        int? actorUserId = null,
        CancellationToken cancellationToken = default)
    {
        // 1. Validation: every field is checked as typed (only leading/trailing spaces ignored) and every error is
        // returned together, so the user can correct them all at once
        var errors = new List<string>();
        var code = request.StudentCode?.Trim() ?? string.Empty;
        if (code.Length == 0)
        {
            errors.Add("Mã học sinh là bắt buộc.");
        }
        else if (!StudentValidationHelper.IsValidStudentCode(code))
        {
            errors.Add($"Mã học sinh '{code}' không hợp lệ ({StudentValidationHelper.StudentCodeRule}).");
        }

        var nameErr = StudentValidationHelper.ValidateFullName(request.FullName, "họ và tên học sinh");
        if (nameErr != null)
        {
            errors.Add(nameErr);
        }

        if (!string.IsNullOrWhiteSpace(request.Gender) && !StudentValidationHelper.TryNormalizeGender(request.Gender, out _))
        {
            errors.Add("Giới tính không hợp lệ. Vui lòng chọn 'Nam' hoặc 'Nữ'.");
        }

        // Date of birth (OVR-23, BR-79): only a date that is not real or lies in the future is an error; the age is
        // a warning, checked below once every error is fixed
        if (request.DateOfBirth == DateTime.MinValue || request.DateOfBirth.Year < StudentAgeRule.EarliestBirthYear)
        {
            errors.Add("Vui lòng nhập ngày sinh hợp lệ của học sinh.");
        }
        else
        {
            var birthDateError = StudentAgeRule.BirthDateError(request.DateOfBirth, _clock.Today);
            if (birthDateError != null)
            {
                errors.Add(birthDateError);
            }
        }

        // Same length rules as the import; a longer value would fail at the database (Students columns)
        errors.AddRange(ValidateStudentTextFields(request.ResidentialArea, request.SpecialNeedsNotes));

        // OVR-15: a student is always created with its primary guardian
        errors.AddRange(ValidateGuardianInput(request.InitialGuardian ?? new GuardianInputDto()));

        if (errors.Count > 0)
        {
            return ApiResponse<StudentProfileDto>.Fail(SystemMessages.MSG01, errors);
        }

        // 2. Duplicate Student Code Check (BR-09, MSG12)
        var exists = await _unitOfWork.Students.ExistsByStudentCodeAsync(code, null, cancellationToken);
        if (exists)
        {
            return ApiResponse<StudentProfileDto>.Fail(SystemMessages.MSG12);
        }

        // Guardian matched before anything is saved: a conflicting identity card number / email stops the creation
        var (guardianMatch, matchErrors) = await MatchGuardianAsync(request.InitialGuardian!, null, cancellationToken);
        if (matchErrors.Count > 0)
        {
            return ApiResponse<StudentProfileDto>.Fail(SystemMessages.MSG01, matchErrors);
        }

        // OVR-23 (BR-79): a new student has no class, so the age is compared with the standard primary-school ages of
        // the active school year (MSG98); Office Staff acknowledge the warning before the student is saved
        var schoolYearStartYear = await SchoolYearStartYearWithoutClassAsync(cancellationToken);
        var ageWarnings = StudentPlacements.WarningsFor(request.DateOfBirth, null, schoolYearStartYear, code);
        if (ageWarnings.Count > 0 && !request.AgeWarningAcknowledged)
        {
            return StudentPlacements.AgeWarningAnswer<StudentProfileDto>(ageWarnings);
        }

        // 3. Create Student
        var student = new Student
        {
            StudentCode = code,
            FullName = request.FullName.Trim(),
            DateOfBirth = request.DateOfBirth,
            Gender = request.Gender.Trim(),
            EnrollmentDate = _clock.Now,
            Status = string.IsNullOrWhiteSpace(request.Status) ? "Active" : request.Status,
            AvatarUrl = request.AvatarUrl,
            ResidentialArea = request.ResidentialArea?.Trim(),
            IsSpecialNeeds = request.IsSpecialNeeds,
            SpecialNeedsNotes = request.SpecialNeedsNotes?.Trim(),
            CreatedAt = _clock.Now
        };

        await _unitOfWork.Students.AddAsync(student, cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        // OVR-18: a new student has no class yet; placement is done by the class-assignment import or by
        // assigning students to a class, where the school year is explicit.

        // 5. Initial guardian: a guardian record, never a user account (BR-64, BR-66)
        var guardian = await CreateOrReuseGuardianAsync(request.InitialGuardian!, guardianMatch, cancellationToken);
        // The first guardian of a new student is its primary contact (BR-13)
        await LinkGuardianRecordAsync(student.Id, guardian, request.InitialGuardian!.Relationship, true, cancellationToken);

        await _unitOfWork.SaveChangesAsync(cancellationToken);

        await _auditService.LogActionAsync(
            actorUserId,
            AuditActions.StudentCreate,
            nameof(Student),
            student.Id.ToString(),
            null,
            new { student.StudentCode, student.FullName, student.DateOfBirth, student.Gender, student.Status, AcknowledgedAgeWarnings = ageWarnings },
            null, // TODO: pass the client IP address; it is not recorded yet.
            cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        var reloaded = await _unitOfWork.Students.GetStudentWithProfileAsync(student.Id, cancellationToken);
        return ApiResponse<StudentProfileDto>.Ok(MapToStudentProfileDto(reloaded ?? student), SystemMessages.MSG08);
    }

    public async Task<ApiResponse<StudentProfileDto>> UpdateStudentAsync(
        int studentId,
        UpdateStudentDto request,
        int? actorUserId = null,
        CancellationToken cancellationToken = default)
    {
        var student = await _unitOfWork.Students.GetStudentWithProfileAsync(studentId, cancellationToken);
        if (student == null)
        {
            return ApiResponse<StudentProfileDto>.Fail(SystemMessages.MSG11);
        }

        if (request.DateOfBirth == default || request.DateOfBirth.Year < 1900)
        {
            return ApiResponse<StudentProfileDto>.Fail(
                SystemMessages.MSG01,
                new List<string> { "Vui lòng nhập ngày sinh hợp lệ của học sinh." });
        }

        // OVR-23 (BR-79): only a date that is not real or lies in the future is an error; the age is a warning below
        var updateBirthDateError = StudentAgeRule.BirthDateError(request.DateOfBirth, _clock.Today);
        if (updateBirthDateError != null)
        {
            return ApiResponse<StudentProfileDto>.Fail(SystemMessages.MSG01, new List<string> { updateBirthDateError });
        }

        var nameErr = StudentValidationHelper.ValidateFullName(request.FullName, "họ và tên học sinh");
        if (nameErr != null)
        {
            return ApiResponse<StudentProfileDto>.Fail(SystemMessages.MSG01, new List<string> { nameErr });
        }

        var textErrors = ValidateStudentTextFields(request.ResidentialArea, request.SpecialNeedsNotes);
        if (textErrors.Count > 0)
        {
            return ApiResponse<StudentProfileDto>.Fail(SystemMessages.MSG01, textErrors);
        }

        var validUpdateGenders = new[] { "Nam", "Nữ", "Male", "Female" };
        if (!string.IsNullOrWhiteSpace(request.Gender) && !validUpdateGenders.Contains(request.Gender.Trim(), StringComparer.OrdinalIgnoreCase))
        {
            return ApiResponse<StudentProfileDto>.Fail(
                SystemMessages.MSG01,
                new List<string> { "Giới tính không hợp lệ. Vui lòng chọn 'Nam' hoặc 'Nữ'." });
        }

        var validStatuses = new[] { "Active", "Inactive", "Archived", "Draft" };
        var normalizedStatus = string.IsNullOrWhiteSpace(request.Status) ? student.Status : request.Status.Trim();
        var matchedStatus = validStatuses.FirstOrDefault(s => string.Equals(s, normalizedStatus, StringComparison.OrdinalIgnoreCase));
        if (matchedStatus == null)
        {
            return ApiResponse<StudentProfileDto>.Fail(
                SystemMessages.MSG01,
                new List<string> { "Trạng thái học sinh không hợp lệ (Active, Inactive, Archived)." });
        }

        var currentActiveAssignments = student.ClassAssignments?.Where(ca => ca.IsActive).ToList() ?? new List<ClassAssignment>();

        // CurrentClassId moves the student to another class (an API path no screen uses: classes are assigned with
        // UC-18 and UC-21); its target class is loaded once here and used below
        var movesToAnotherClass = request.CurrentClassId.HasValue
            && (currentActiveAssignments.Count == 0 || currentActiveAssignments.Any(ca => ca.ClassId != request.CurrentClassId.Value));
        Class? moveTargetClass = null;
        if (movesToAnotherClass)
        {
            moveTargetClass = await _unitOfWork.Classes.GetClassWithDetailsAsync(request.CurrentClassId!.Value, cancellationToken);
        }

        // OVR-23 (BR-79): a changed date of birth is compared with the grade of the student's class (and of the
        // Draft-year class), or with the standard primary-school ages when the student has no class; a move to
        // another class is compared with that class's grade. Office Staff acknowledge the warning before saving.
        // An unchanged date of birth is not checked again, so editing other fields asks nothing.
        var ageWarnings = new List<StudentAgeWarning>();
        var dateOfBirthChanged = request.DateOfBirth.Date != student.DateOfBirth.Date;
        if (moveTargetClass != null && moveTargetClass.SchoolYear != null)
        {
            var moveStartYear = StudentAgeRule.StartYearOf(moveTargetClass.SchoolYear.StartDate, _clock.Today);
            var moveWarning = StudentAgeRule.WarningForGrade(request.DateOfBirth, moveTargetClass.Grade, moveStartYear);
            if (moveWarning != null)
            {
                moveWarning.StudentCode = student.StudentCode;
                ageWarnings.Add(moveWarning);
            }
        }
        else if (dateOfBirthChanged)
        {
            var placements = await PlacementsOfAsync(student, cancellationToken);
            var schoolYearStartYear = await SchoolYearStartYearWithoutClassAsync(cancellationToken);
            ageWarnings.AddRange(StudentPlacements.WarningsFor(request.DateOfBirth, placements, schoolYearStartYear, student.StudentCode));
        }

        if (ageWarnings.Count > 0 && !request.AgeWarningAcknowledged)
        {
            return StudentPlacements.AgeWarningAnswer<StudentProfileDto>(ageWarnings);
        }

        var oldValues = new { student.FullName, student.DateOfBirth, student.Gender, student.Status };

        student.FullName = request.FullName.Trim();
        student.DateOfBirth = request.DateOfBirth;
        student.Gender = request.Gender.Trim();
        student.Status = matchedStatus;
        student.ResidentialArea = request.ResidentialArea?.Trim();
        student.IsSpecialNeeds = request.IsSpecialNeeds;
        student.SpecialNeedsNotes = request.SpecialNeedsNotes?.Trim();
        if (!string.IsNullOrWhiteSpace(request.AvatarUrl))
        {
            student.AvatarUrl = request.AvatarUrl;
        }

        // If CurrentClassId changed
        if (request.CurrentClassId.HasValue)
        {
            var activeAssignments = currentActiveAssignments;
            if (movesToAnotherClass)
            {
                var targetClass = moveTargetClass;
                if (targetClass != null)
                {
                    if (string.Equals(targetClass.SchoolYear?.Status, SchoolYearStatuses.Archived, StringComparison.OrdinalIgnoreCase))
                    {
                        return ApiResponse<StudentProfileDto>.Fail(SystemMessages.MSG01, new List<string> { "Không thể chuyển học sinh vào lớp thuộc năm học đã lưu trữ (Archived)." });
                    }

                    var isDraftYearClass = string.Equals(targetClass.SchoolYear?.Status, SchoolYearStatuses.Draft, StringComparison.OrdinalIgnoreCase);

                    var enrolledCount = targetClass.ClassAssignments.Count(ca => ca.IsActive || ca.IsDraft);
                    if (targetClass.Capacity > 0 && enrolledCount >= targetClass.Capacity)
                    {
                        return ApiResponse<StudentProfileDto>.Fail(
                            SystemMessages.MSG01,
                            new List<string> { $"Lớp {targetClass.ClassName} đã đủ sĩ số tối đa ({targetClass.Capacity} học sinh). Không thể chuyển học sinh vào lớp này." });
                    }

                    if (!isDraftYearClass)
                    {
                        foreach (var oldCa in activeAssignments)
                        {
                            oldCa.IsActive = false;
                            oldCa.EndDate = _clock.Today;
                            await _unitOfWork.Repository<ClassAssignment>().UpdateAsync(oldCa, cancellationToken);
                        }
                    }
                    else
                    {
                        var existingDraftAssignments = (student.ClassAssignments ?? new List<ClassAssignment>())
                            .Where(ca => ca.IsDraft && ca.Class?.SchoolYearId == targetClass.SchoolYearId)
                            .ToList();
                        foreach (var oldDraft in existingDraftAssignments)
                        {
                            await _unitOfWork.Repository<ClassAssignment>().DeleteAsync(oldDraft, cancellationToken);
                        }
                    }

                    var newAssignment = new ClassAssignment
                    {
                        ClassId = targetClass.Id,
                        StudentId = student.Id,
                        AcademicYear = targetClass.SchoolYear?.YearName ?? _clock.Now.Year.ToString(),
                        StartDate = _clock.Today,
                        IsActive = !isDraftYearClass,
                        IsDraft = isDraftYearClass
                    };
                    await _unitOfWork.Repository<ClassAssignment>().AddAsync(newAssignment, cancellationToken);
                }
            }
        }

        await _unitOfWork.Students.UpdateAsync(student, cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        await _auditService.LogActionAsync(
            actorUserId,
            AuditActions.StudentUpdate,
            nameof(Student),
            student.Id.ToString(),
            oldValues,
            new { student.FullName, student.DateOfBirth, student.Gender, student.Status, AcknowledgedAgeWarnings = ageWarnings },
            null, // TODO: pass the client IP address; it is not recorded yet.
            cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        var reloaded = await _unitOfWork.Students.GetStudentWithProfileAsync(student.Id, cancellationToken);
        return ApiResponse<StudentProfileDto>.Ok(MapToStudentProfileDto(reloaded ?? student), SystemMessages.MSG08);
    }

    public async Task<ApiResponse<DuplicateCheckResultDto>> CheckDuplicateAsync(
        string studentCode,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(studentCode))
        {
            return ApiResponse<DuplicateCheckResultDto>.Fail(SystemMessages.MSG01, new List<string> { "Mã học sinh không được để trống." });
        }

        var normalizedCode = studentCode.Trim().ToUpperInvariant();
        var existing = await _unitOfWork.Students.GetByStudentCodeAsync(normalizedCode, cancellationToken);

        if (existing != null)
        {
            return ApiResponse<DuplicateCheckResultDto>.Ok(new DuplicateCheckResultDto
            {
                IsDuplicate = true,
                StudentCode = normalizedCode,
                ExistingStudent = MapToStudentProfileDto(existing),
                Message = $"Mã học sinh '{normalizedCode}' đã tồn tại trong hệ thống (Học sinh: {existing.FullName})."
            }, SystemMessages.MSG12);
        }

        return ApiResponse<DuplicateCheckResultDto>.Ok(new DuplicateCheckResultDto
        {
            IsDuplicate = false,
            StudentCode = normalizedCode,
            ExistingStudent = null,
            Message = $"Mã học sinh '{normalizedCode}' hợp lệ (chưa tồn tại)."
        });
    }

    public async Task<ApiResponse<StudentProfileDto>> ResolveDuplicateAsync(
        ResolveDuplicateStudentDto request,
        int? actorUserId = null,
        CancellationToken cancellationToken = default)
    {
        var studentCode = !string.IsNullOrWhiteSpace(request.StudentCode)
            ? request.StudentCode
            : (request.ProfileData?.StudentCode ?? request.NewStudentData?.StudentCode);

        if (string.IsNullOrWhiteSpace(studentCode) && request.ExistingStudentId.HasValue)
        {
            var existingById = await _unitOfWork.Students.GetByIdAsync(request.ExistingStudentId.Value, cancellationToken);
            if (existingById != null)
            {
                studentCode = existingById.StudentCode;
            }
        }

        if (string.IsNullOrWhiteSpace(studentCode))
        {
            return ApiResponse<StudentProfileDto>.Fail(SystemMessages.MSG01, new List<string> { "Mã học sinh là bắt buộc." });
        }

        var normalizedCode = studentCode.Trim().ToUpperInvariant();
        var existing = await _unitOfWork.Students.GetByStudentCodeAsync(normalizedCode, cancellationToken);

        var action = !string.IsNullOrWhiteSpace(request.Action) ? request.Action : (request.ResolutionAction ?? "Merge");
        var profileData = request.ProfileData ?? request.NewStudentData ?? new CreateStudentDto();

        GuardianMatch? mergeGuardianMatch = null;
        if (profileData.InitialGuardian != null && !string.IsNullOrWhiteSpace(profileData.InitialGuardian.FullName))
        {
            var (match, matchErrors) = await MatchGuardianAsync(profileData.InitialGuardian, existing?.Id, cancellationToken);
            if (matchErrors.Count > 0)
            {
                return ApiResponse<StudentProfileDto>.Fail(SystemMessages.MSG01, matchErrors);
            }
            mergeGuardianMatch = match;
        }

        if (string.Equals(action, "Rename", StringComparison.OrdinalIgnoreCase))
        {
            if (string.IsNullOrWhiteSpace(request.NewStudentCode))
            {
                return ApiResponse<StudentProfileDto>.Fail(SystemMessages.MSG01, new List<string> { "Vui lòng nhập mã học sinh mới khi chọn hành động Đổi mã (Rename)." });
            }

            // Kept as typed; CreateStudentAsync checks its format
            var newNormalizedCode = request.NewStudentCode.Trim();
            var codeExists = await _unitOfWork.Students.ExistsByStudentCodeAsync(newNormalizedCode, null, cancellationToken);
            if (codeExists)
            {
                return ApiResponse<StudentProfileDto>.Fail(SystemMessages.MSG12, new List<string> { $"Mã học sinh mới '{newNormalizedCode}' cũng đã tồn tại." });
            }

            // Create new student with renamed code
            var createDto = profileData;
            createDto.StudentCode = newNormalizedCode;
            return await CreateStudentAsync(createDto, actorUserId, cancellationToken);
        }

        if (existing == null)
        {
            // No conflict in DB, can create fresh
            var createDto = profileData;
            createDto.StudentCode = studentCode.Trim();
            return await CreateStudentAsync(createDto, actorUserId, cancellationToken);
        }

        // Action: "Merge" or "Overwrite"
        var oldValues = new { existing.FullName, existing.DateOfBirth, existing.Gender, existing.Status };
        // OVR-23 (BR-79): the age warnings of a changed date of birth that Office Staff acknowledged
        var duplicateAgeWarnings = new List<StudentAgeWarning>();

        if (profileData != null)
        {
            if (!string.IsNullOrWhiteSpace(profileData.FullName))
            {
                var dupNameErr = StudentValidationHelper.ValidateFullName(profileData.FullName, "họ và tên học sinh");
                if (dupNameErr != null)
                {
                    return ApiResponse<StudentProfileDto>.Fail(SystemMessages.MSG01, new List<string> { dupNameErr });
                }
            }

            if (profileData.DateOfBirth != DateTime.MinValue)
            {
                var duplicateBirthDateError = StudentAgeRule.BirthDateError(profileData.DateOfBirth, _clock.Today);
                if (duplicateBirthDateError != null)
                {
                    return ApiResponse<StudentProfileDto>.Fail(SystemMessages.MSG01, new List<string> { duplicateBirthDateError });
                }

                // OVR-23 (BR-79): a changed date of birth gets the same age warning as the update form
                if (profileData.DateOfBirth.Date != existing.DateOfBirth.Date)
                {
                    var placements = await PlacementsOfAsync(existing, cancellationToken);
                    var schoolYearStartYear = await SchoolYearStartYearWithoutClassAsync(cancellationToken);
                    duplicateAgeWarnings = StudentPlacements.WarningsFor(profileData.DateOfBirth, placements, schoolYearStartYear, existing.StudentCode);
                    if (duplicateAgeWarnings.Count > 0 && !profileData.AgeWarningAcknowledged)
                    {
                        return StudentPlacements.AgeWarningAnswer<StudentProfileDto>(duplicateAgeWarnings);
                    }
                }
            }

            var validDupGenders = new[] { "Nam", "Nữ", "Male", "Female" };
            if (!string.IsNullOrWhiteSpace(profileData.Gender) && !validDupGenders.Contains(profileData.Gender.Trim(), StringComparer.OrdinalIgnoreCase))
            {
                return ApiResponse<StudentProfileDto>.Fail(
                    SystemMessages.MSG01,
                    new List<string> { "Giới tính không hợp lệ. Vui lòng chọn 'Nam' hoặc 'Nữ'." });
            }

            var resolveTextErrors = ValidateStudentTextFields(profileData.ResidentialArea, null);
            if (resolveTextErrors.Count > 0)
            {
                return ApiResponse<StudentProfileDto>.Fail(SystemMessages.MSG01, resolveTextErrors);
            }

            if (!string.IsNullOrWhiteSpace(profileData.FullName))
            {
                existing.FullName = profileData.FullName.Trim();
            }

            if (profileData.DateOfBirth != default)
            {
                existing.DateOfBirth = profileData.DateOfBirth;
            }

            if (!string.IsNullOrWhiteSpace(profileData.Gender))
            {
                existing.Gender = profileData.Gender.Trim();
            }

            if (!string.IsNullOrWhiteSpace(profileData.AvatarUrl))
            {
                existing.AvatarUrl = profileData.AvatarUrl;
            }

            if (!string.IsNullOrWhiteSpace(profileData.ResidentialArea))
            {
                existing.ResidentialArea = profileData.ResidentialArea.Trim();
            }

            // Set Student Status = 'Active' per workflow diagram
            existing.Status = "Active";

            // If guardian info provided, merge guardian
            if (mergeGuardianMatch != null)
            {
                var guardian = await CreateOrReuseGuardianAsync(profileData.InitialGuardian!, mergeGuardianMatch, cancellationToken);
                await LinkGuardianRecordAsync(existing.Id, guardian, profileData.InitialGuardian!.Relationship,
                    profileData.InitialGuardian.IsPrimaryContact ? true : null, cancellationToken);
            }
        }
        else
        {
            existing.Status = "Active";
        }

        await _unitOfWork.Students.UpdateAsync(existing, cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        await _auditService.LogActionAsync(
            actorUserId,
            AuditActions.StudentResolveDuplicate,
            nameof(Student),
            existing.Id.ToString(),
            oldValues,
            new { Resolution = action, StudentCode = normalizedCode, existing.FullName, existing.DateOfBirth, existing.Gender, existing.Status, AcknowledgedAgeWarnings = duplicateAgeWarnings },
            null, // TODO: pass the client IP address; it is not recorded yet.
            cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        var reloaded = await _unitOfWork.Students.GetStudentWithProfileAsync(existing.Id, cancellationToken);
        return ApiResponse<StudentProfileDto>.Ok(MapToStudentProfileDto(reloaded ?? existing), SystemMessages.MSG08);
    }

    /// <summary>The placeholders of MSG326–MSG328.</summary>
    private const string StudentCodePlaceholder = "{mã học sinh}";
    private const string HistoryPlaceholder = "{dữ liệu}";

    /// <summary>
    /// UC-09 A2 (OVR-30, BR-81): deletes a student created by mistake. Only while the student has no history: no class
    /// assignment (Draft school years included), attendance record, lunch registration, administrative request or
    /// evaluation, and no Parent account linked to this student only. The guardian links go with the student; guardian
    /// records linked to no other student are deleted too, unless a Parent account creation record refers to them. The
    /// database refuses the delete as well when history exists (Restrict links).
    /// </summary>
    public async Task<ApiResponse<bool>> DeleteStudentAsync(int studentId, int? actorUserId = null, CancellationToken cancellationToken = default)
    {
        var student = await _unitOfWork.Repository<Student>().Query()
            .Include(s => s.StudentGuardians).ThenInclude(sg => sg.Guardian).ThenInclude(g => g.StudentGuardians)
            .FirstOrDefaultAsync(s => s.Id == studentId, cancellationToken);
        if (student == null)
        {
            return ApiResponse<bool>.Fail(SystemMessages.MSG11);
        }

        // BR-81: what the student already has, in the words of MSG328
        var history = new List<string>();
        if (await _unitOfWork.Repository<ClassAssignment>().Query().AnyAsync(ca => ca.StudentId == studentId, cancellationToken))
        {
            history.Add("xếp lớp");
        }
        if (await _unitOfWork.Repository<AttendanceRecord>().Query().AnyAsync(ar => ar.StudentId == studentId, cancellationToken))
        {
            history.Add("điểm danh");
        }
        if (await _unitOfWork.Repository<LunchRegistration>().Query().AnyAsync(lr => lr.StudentId == studentId, cancellationToken))
        {
            history.Add("đăng ký bán trú");
        }
        if (await _unitOfWork.Repository<AdministrativeRequest>().Query().AnyAsync(r => r.StudentId == studentId, cancellationToken))
        {
            history.Add("đơn từ");
        }
        if (await _unitOfWork.Repository<StudentEvaluation>().Query().AnyAsync(se => se.StudentId == studentId, cancellationToken))
        {
            history.Add("phiếu nhận xét");
        }

        // A guardian record linked to this student only goes with it; one with a Parent account is history
        var guardiansOfThisStudentOnly = new List<Guardian>();
        foreach (var link in student.StudentGuardians)
        {
            var guardian = link.Guardian;
            var linkedToOtherStudents = false;
            foreach (var otherLink in guardian.StudentGuardians)
            {
                if (otherLink.StudentId != studentId)
                {
                    linkedToOtherStudents = true;
                }
            }
            if (!linkedToOtherStudents)
            {
                guardiansOfThisStudentOnly.Add(guardian);
            }
        }
        var hasParentAccountOfThisStudentOnly = false;
        foreach (var guardian in guardiansOfThisStudentOnly)
        {
            if (guardian.UserId != null)
            {
                hasParentAccountOfThisStudentOnly = true;
            }
        }
        if (hasParentAccountOfThisStudentOnly)
        {
            history.Add("tài khoản phụ huynh");
        }

        if (history.Count > 0)
        {
            // E2: nothing is deleted (MSG328)
            var refused = SystemMessages.MSG328.Content
                .Replace(StudentCodePlaceholder, student.StudentCode)
                .Replace(HistoryPlaceholder, string.Join(", ", history));
            return ApiResponse<bool>.Fail(refused, new List<string> { refused }, SystemMessages.MSG328.Code);
        }

        // A guardian record that a Parent account creation record refers to is kept (the record must stay readable)
        var guardianIds = new List<int>();
        foreach (var guardian in guardiansOfThisStudentOnly)
        {
            guardianIds.Add(guardian.Id);
        }
        var guardiansInCreationRecords = (await _unitOfWork.Repository<AccountRequestItem>().Query()
                .Where(i => guardianIds.Contains(i.GuardianId))
                .Select(i => i.GuardianId)
                .ToListAsync(cancellationToken))
            .ToHashSet();

        var deletedGuardians = new List<object>();
        var keptGuardianIds = new List<int>();
        foreach (var guardian in guardiansOfThisStudentOnly)
        {
            if (guardiansInCreationRecords.Contains(guardian.Id))
            {
                keptGuardianIds.Add(guardian.Id);
                continue;
            }
            deletedGuardians.Add(new { guardian.Id, guardian.FullName });
            await _unitOfWork.Repository<Guardian>().DeleteAsync(guardian, cancellationToken);
        }

        var oldValues = new
        {
            student.Id,
            student.StudentCode,
            student.FullName,
            DateOfBirth = student.DateOfBirth.ToString("yyyy-MM-dd"),
            DeletedGuardians = deletedGuardians,
            KeptGuardianIds = keptGuardianIds
        };
        // The guardian links go with the student (Cascade)
        await _unitOfWork.Repository<Student>().DeleteAsync(student, cancellationToken);
        await _auditService.LogActionAsync(actorUserId, AuditActions.StudentDelete, nameof(Student), studentId.ToString(),
            oldValues, null, null, cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        var deleted = SystemMessages.MSG327.Content.Replace(StudentCodePlaceholder, student.StudentCode);
        return ApiResponse<bool>.Ok(true, deleted, SystemMessages.MSG327.Code);
    }

    public async Task<ApiResponse<bool>> ActivateStudentAsync(
        int studentId,
        int? actorUserId = null,
        CancellationToken cancellationToken = default)
    {
        var student = await _unitOfWork.Repository<Student>().GetByIdAsync(studentId, cancellationToken);
        if (student == null)
        {
            return ApiResponse<bool>.Fail(SystemMessages.MSG11);
        }

        student.Status = "Active";
        await _unitOfWork.Students.UpdateAsync(student, cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        await _auditService.LogActionAsync(
            actorUserId,
            AuditActions.StudentActivate,
            nameof(Student),
            student.Id.ToString(),
            null,
            new { student.StudentCode, student.Status },
            null, // TODO: pass the client IP address; it is not recorded yet.
            cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return ApiResponse<bool>.Ok(true, SystemMessages.MSG08);
    }

    #region UC-11 Link or Unlink Guardian to Student (SSAWP-152)

    public async Task<ApiResponse<List<GuardianRecordDto>>> SearchGuardianRecordsAsync(string? search, CancellationToken ct = default)
    {
        var q = search?.Trim().ToLower() ?? string.Empty;
        if (q.Length < 2)
        {
            return ApiResponse<List<GuardianRecordDto>>.Ok(new List<GuardianRecordDto>());
        }

        // Office Staff pick the record themselves; searching by phone is fine here (no automatic linking, BR-66)
        var items = await _unitOfWork.Repository<Guardian>().Query()
            .AsNoTracking()
            .Where(g => g.FullName.ToLower().Contains(q)
                        || (g.Email != null && g.Email.ToLower().Contains(q))
                        || (g.PhoneNumber != null && g.PhoneNumber.Contains(q)))
            .OrderBy(g => g.FullName)
            .Take(20)
            .Select(g => new GuardianRecordDto
            {
                Id = g.Id,
                FullName = g.FullName,
                PhoneNumber = g.PhoneNumber,
                Email = g.Email,
                HasAccount = g.UserId != null,
                LinkedStudentCount = g.StudentGuardians.Count
            })
            .ToListAsync(ct);
        return ApiResponse<List<GuardianRecordDto>>.Ok(items);
    }

    public async Task<ApiResponse<StudentProfileDto>> LinkGuardianAsync(int studentId, LinkGuardianRequestDto request, int? actorUserId = null, CancellationToken ct = default)
    {
        var student = await _unitOfWork.Repository<Student>().GetByIdAsync(studentId, ct);
        if (student == null)
        {
            return ApiResponse<StudentProfileDto>.Fail(SystemMessages.MSG11);
        }
        if (!Enum.IsDefined(typeof(RelationshipTypes), request.Relationship))
        {
            return ApiResponse<StudentProfileDto>.Fail(SystemMessages.MSG01, new List<string> { "Quan hệ với học sinh không hợp lệ." });
        }

        Guardian? guardian;
        var reused = false;
        if (request.GuardianId.HasValue)
        {
            guardian = await _unitOfWork.Repository<Guardian>().GetByIdAsync(request.GuardianId.Value, ct);
            if (guardian == null)
            {
                return ApiResponse<StudentProfileDto>.Fail(SystemMessages.MSG11);
            }
        }
        else if (request.NewGuardian != null && !string.IsNullOrWhiteSpace(request.NewGuardian.FullName))
        {
            var (match, matchErrors) = await MatchGuardianAsync(request.NewGuardian, studentId, ct);
            if (matchErrors.Count > 0)
            {
                return ApiResponse<StudentProfileDto>.Fail(SystemMessages.MSG01, matchErrors);
            }
            reused = match.Kind == GuardianMatchKind.Reused;
            guardian = await CreateOrReuseGuardianAsync(request.NewGuardian, match, ct);
        }
        else
        {
            return ApiResponse<StudentProfileDto>.Fail(SystemMessages.MSG01, new List<string> { "Vui lòng chọn hoặc nhập thông tin người giám hộ." });
        }

        // OVR-75: a guardian picked from the search is checked here; a new or reused one was checked in MatchGuardianAsync
        if (request.GuardianId.HasValue)
        {
            var pickedWithLinks = await _unitOfWork.Repository<Guardian>().Query()
                .Include(g => g.StudentGuardians).ThenInclude(sg => sg.Student)
                .FirstOrDefaultAsync(g => g.Id == guardian.Id, ct);
            var relationshipClash = pickedWithLinks == null
                ? null
                : GuardianRelationshipRule.ClashWithStoredLinks(pickedWithLinks, ToRelationship(request.Relationship), studentId);
            if (relationshipClash != null)
            {
                return ApiResponse<StudentProfileDto>.Fail(SystemMessages.MSG01, new List<string> { relationshipClash });
            }
        }

        var links = (await _unitOfWork.Repository<StudentGuardian>().FindAsync(sg => sg.StudentId == studentId, ct)).ToList();
        if (links.Any(sg => sg.GuardianId == guardian.Id))
        {
            // E1: duplicate relationship
            return ApiResponse<StudentProfileDto>.Fail(SystemMessages.MSG01, new List<string> { "Người giám hộ này đã được liên kết với học sinh." });
        }
        if (links.Count >= 1)
        {
            return ApiResponse<StudentProfileDto>.Fail(SystemMessages.MSG01, new List<string> { "Mỗi học sinh chỉ được liên kết tối đa 1 người giám hộ." });
        }

        // BR-13: a student without a primary guardian gets this one as primary
        var isPrimary = request.IsPrimaryContact || !links.Any(sg => sg.IsPrimaryContact);
        await LinkGuardianRecordAsync(studentId, guardian, request.Relationship, isPrimary, ct);

        await _auditService.LogActionAsync(actorUserId, AuditActions.StudentGuardianLink, nameof(StudentGuardian), $"{studentId}:{guardian.Id}",
            null, new { StudentId = studentId, GuardianId = guardian.Id, guardian.FullName, Relationship = ToRelationship(request.Relationship).ToString(), IsPrimaryContact = isPrimary, ReusedRecord = reused },
            null, ct);
        await _unitOfWork.SaveChangesAsync(ct);

        return await ReloadProfileAsync(studentId, ct);
    }

    public async Task<ApiResponse<StudentProfileDto>> UpdateGuardianLinkAsync(int studentId, int guardianId, UpdateGuardianLinkRequestDto request, int? actorUserId = null, CancellationToken ct = default)
    {
        var student = await _unitOfWork.Repository<Student>().GetByIdAsync(studentId, ct);
        var links = (await _unitOfWork.Repository<StudentGuardian>().FindAsync(sg => sg.StudentId == studentId, ct)).ToList();
        var link = links.FirstOrDefault(sg => sg.GuardianId == guardianId);
        if (student == null || link == null)
        {
            return ApiResponse<StudentProfileDto>.Fail(SystemMessages.MSG11);
        }
        if (!Enum.IsDefined(typeof(RelationshipTypes), request.Relationship))
        {
            return ApiResponse<StudentProfileDto>.Fail(SystemMessages.MSG01, new List<string> { "Quan hệ với học sinh không hợp lệ." });
        }
        // OVR-75: the guardian may not be this student's Mother while the Father of another student, or the other way round
        var guardianWithLinks = await _unitOfWork.Repository<Guardian>().Query()
            .Include(g => g.StudentGuardians).ThenInclude(sg => sg.Student)
            .FirstOrDefaultAsync(g => g.Id == guardianId, ct);
        if (guardianWithLinks != null)
        {
            var relationshipClash = GuardianRelationshipRule.ClashWithStoredLinks(guardianWithLinks, ToRelationship(request.Relationship), studentId);
            if (relationshipClash != null)
            {
                return ApiResponse<StudentProfileDto>.Fail(SystemMessages.MSG01, new List<string> { relationshipClash });
            }
        }
        if (link.IsPrimaryContact && !request.IsPrimaryContact && IsActive(student))
        {
            // BR-13: choose another primary guardian instead
            return ApiResponse<StudentProfileDto>.Fail(SystemMessages.MSG01, new List<string> { "Học sinh đang học cần có một người giám hộ chính. Hãy chọn người giám hộ chính khác trước." });
        }

        var old = new { Relationship = link.Relationship.ToString(), link.IsPrimaryContact };
        if (request.IsPrimaryContact)
        {
            foreach (var other in links.Where(sg => sg.GuardianId != guardianId && sg.IsPrimaryContact))
            {
                other.IsPrimaryContact = false;
            }
        }
        link.Relationship = ToRelationship(request.Relationship);
        link.IsPrimaryContact = request.IsPrimaryContact;

        await _auditService.LogActionAsync(actorUserId, AuditActions.StudentGuardianUpdate, nameof(StudentGuardian), $"{studentId}:{guardianId}",
            old, new { Relationship = link.Relationship.ToString(), link.IsPrimaryContact }, null, ct);
        await _unitOfWork.SaveChangesAsync(ct);

        return await ReloadProfileAsync(studentId, ct);
    }

    public async Task<ApiResponse<StudentProfileDto>> UnlinkGuardianAsync(int studentId, int guardianId, int? actorUserId = null, CancellationToken ct = default)
    {
        var student = await _unitOfWork.Repository<Student>().GetByIdAsync(studentId, ct);
        var link = (await _unitOfWork.Repository<StudentGuardian>().FindAsync(sg => sg.StudentId == studentId && sg.GuardianId == guardianId, ct)).FirstOrDefault();
        if (student == null || link == null)
        {
            return ApiResponse<StudentProfileDto>.Fail(SystemMessages.MSG11);
        }

        // E1, BR-13: an active student keeps a primary guardian
        if (link.IsPrimaryContact && IsActive(student))
        {
            return ApiResponse<StudentProfileDto>.Fail(SystemMessages.MSG01, new List<string> { "Không thể gỡ người giám hộ chính của học sinh đang học. Hãy chọn người giám hộ chính khác trước." });
        }

        await _unitOfWork.Repository<StudentGuardian>().DeleteAsync(link, ct);
        // A1: the removed relationship is kept in the audit log; the guardian record itself stays
        await _auditService.LogActionAsync(actorUserId, AuditActions.StudentGuardianUnlink, nameof(StudentGuardian), $"{studentId}:{guardianId}",
            new { StudentId = studentId, GuardianId = guardianId, Relationship = link.Relationship.ToString(), link.IsPrimaryContact }, null, null, ct);
        await _unitOfWork.SaveChangesAsync(ct);

        return await ReloadProfileAsync(studentId, ct);
    }

    public async Task<ApiResponse<GuardianRecordDto>> UpdateGuardianContactAsync(int guardianId, UpdateGuardianContactDto request, int? actorUserId = null, CancellationToken ct = default)
    {
        var guardian = await _unitOfWork.Repository<Guardian>().GetByIdAsync(guardianId, ct);
        if (guardian == null)
        {
            return ApiResponse<GuardianRecordDto>.Fail(SystemMessages.MSG11);
        }

        // Every field is checked as typed (only leading/trailing spaces ignored); all errors are returned together.
        // A single format error keeps its own SRS message code (MSG122, MSG123).
        var errors = new List<(SystemMessage? Message, string Text)>();
        // OVR-15: the record keeps its address and at least one of phone / email (an account holder's email counts)
        var keptEmail = guardian.UserId != null ? guardian.Email : request.Email;
        errors.AddRange(StudentValidationHelper.MissingGuardianFields(request.FullName, request.Address, request.PhoneNumber, keptEmail)
            .Where(m => m != StudentValidationHelper.GuardianNameMissing)
            .Select(m => ((SystemMessage?)null, m)));
        if (StudentValidationHelper.ValidateFullName(request.FullName, "họ tên người giám hộ") is { } gNameErr)
        {
            errors.Add((null, gNameErr));
        }
        if (!StudentValidationHelper.IsValidPhone(request.PhoneNumber))
        {
            errors.Add((SystemMessages.MSG122, SystemMessages.MSG122.Content));
        }
        if (ValidateGuardianExtras(request.Occupation, request.Address) is { } extrasErr)
        {
            errors.Add((null, extrasErr));
        }

        var normalizedMail = GuardianMatcher.NormalizeEmail(request.Email);
        if (guardian.UserId != null)
        {
            var currentMail = GuardianMatcher.NormalizeEmail(guardian.Email);
            if (!string.IsNullOrWhiteSpace(request.Email) && !string.Equals(normalizedMail, currentMail, StringComparison.OrdinalIgnoreCase))
            {
                errors.Add((null, "Người giám hộ đã có tài khoản đăng nhập: đổi email ở mục Đổi email phụ huynh của trang Tài khoản phụ huynh."));
            }
        }
        else if (!string.IsNullOrWhiteSpace(request.Email) && !EmailAddressRules.IsValid(request.Email))
        {
            errors.Add((SystemMessages.MSG123, SystemMessages.MSG123.Content));
        }

        if (errors.Count == 1 && errors[0].Message != null)
        {
            return ApiResponse<GuardianRecordDto>.Fail(errors[0].Message!);
        }
        if (errors.Count > 0)
        {
            return ApiResponse<GuardianRecordDto>.Fail(SystemMessages.MSG01, errors.Select(e => e.Text).ToList());
        }

        // Duplicates are checked once the fields are valid
        var duplicates = new List<string>();
        if (guardian.UserId == null && normalizedMail.Length > 0
            && await _unitOfWork.Repository<Guardian>().Query().AsNoTracking()
                .AnyAsync(g => g.Id != guardianId && g.Email != null && g.Email.ToLower() == normalizedMail, ct))
        {
            duplicates.Add("Email này đã thuộc về một hồ sơ người giám hộ khác.");
        }
        if (duplicates.Count > 0)
        {
            return ApiResponse<GuardianRecordDto>.Fail(SystemMessages.MSG01, duplicates);
        }

        var oldValues = new { guardian.FullName, guardian.PhoneNumber, guardian.Email, guardian.Occupation, guardian.Address };

        guardian.FullName = request.FullName.Trim();
        guardian.PhoneNumber = string.IsNullOrWhiteSpace(request.PhoneNumber) ? null : request.PhoneNumber.Trim();
        guardian.Occupation = string.IsNullOrWhiteSpace(request.Occupation) ? null : request.Occupation.Trim();
        guardian.Address = string.IsNullOrWhiteSpace(request.Address) ? null : request.Address.Trim();
        if (guardian.UserId == null)
        {
            guardian.Email = string.IsNullOrWhiteSpace(request.Email) ? null : request.Email.Trim();
        }

        await _unitOfWork.Repository<Guardian>().UpdateAsync(guardian, ct);
        await GuardianAccountContact.CopyToAccountAsync(_unitOfWork, guardian, ct);
        await _auditService.LogActionAsync(
            actorUserId,
            AuditActions.GuardianContactUpdate,
            nameof(Guardian),
            guardian.Id.ToString(),
            oldValues,
            new { guardian.FullName, guardian.PhoneNumber, guardian.Email, guardian.Occupation, guardian.Address },
            null,
            ct);
        await _unitOfWork.SaveChangesAsync(ct);

        var linkedCount = await _unitOfWork.Repository<StudentGuardian>().Query()
            .AsNoTracking()
            .CountAsync(sg => sg.GuardianId == guardian.Id, ct);

        return ApiResponse<GuardianRecordDto>.Ok(new GuardianRecordDto
        {
            Id = guardian.Id,
            FullName = guardian.FullName,
            PhoneNumber = guardian.PhoneNumber,
            Email = guardian.Email,
            HasAccount = guardian.UserId != null,
            LinkedStudentCount = linkedCount
        }, SystemMessages.MSG08);
    }

    public async Task<ApiResponse<StudentHistoryDto>> GetStudentHistoryAsync(int studentId, int? requestingUserId = null, string? requestingUserRole = null, CancellationToken ct = default)
    {
        var isDeniedRole = string.Equals(requestingUserRole, UserRoles.ServiceStaff.ToString(), StringComparison.OrdinalIgnoreCase)
            || string.Equals(requestingUserRole, UserRoles.Admin.ToString(), StringComparison.OrdinalIgnoreCase);
        if (isDeniedRole)
        {
            return ApiResponse<StudentHistoryDto>.Fail(SystemMessages.MSG10);
        }

        var student = await _unitOfWork.Students.GetStudentWithProfileAsync(studentId, ct);
        if (student == null)
        {
            return ApiResponse<StudentHistoryDto>.Fail(SystemMessages.MSG11);
        }

        if (!string.IsNullOrEmpty(requestingUserRole) && requestingUserId.HasValue)
        {
            if (string.Equals(requestingUserRole, UserRoles.Parent.ToString(), StringComparison.OrdinalIgnoreCase))
            {
                var isLinked = student.StudentGuardians.Any(sg => ParentScope.IsManagedBy(sg, requestingUserId.Value)); // OVR-12
                if (!isLinked) return ApiResponse<StudentHistoryDto>.Fail(SystemMessages.MSG10);
            }
            else if (string.Equals(requestingUserRole, UserRoles.Teacher.ToString(), StringComparison.OrdinalIgnoreCase))
            {
                var isHomeroom = student.ClassAssignments
                    .Any(ca => ca.IsActive && ca.Class.HomeroomTeacher != null && ca.Class.HomeroomTeacher.UserId == requestingUserId.Value);
                if (!isHomeroom) return ApiResponse<StudentHistoryDto>.Fail(SystemMessages.MSG10);
            }
        }

        var enrollmentHistory = student.ClassAssignments
            .OrderByDescending(ca => ca.IsActive)
            .ThenByDescending(ca => ca.StartDate)
            .Select(ca => new StudentEnrollmentHistoryItemDto
            {
                AssignmentId = ca.Id,
                AcademicYear = ca.AcademicYear,
                ClassId = ca.ClassId,
                ClassName = ca.Class?.ClassName ?? string.Empty,
                Grade = ca.Class?.Grade ?? 0,
                HomeroomTeacherName = ca.Class?.HomeroomTeacher?.User?.FullName,
                StartDate = ca.StartDate,
                EndDate = ca.EndDate,
                IsActive = ca.IsActive,
                IsDraft = ca.IsDraft
            })
            .ToList();

        var attendanceList = await _unitOfWork.Repository<AttendanceRecord>().Query()
            .AsNoTracking()
            .Include(a => a.Class)
            .Where(a => a.StudentId == studentId)
            .OrderByDescending(a => a.Date)
            .ThenByDescending(a => a.Session)
            .ToListAsync(ct);

        var attendanceSummary = new StudentAttendanceHistorySummaryDto
        {
            TotalDays = attendanceList.Count,
            PresentCount = attendanceList.Count(a => a.Status == AttendanceStatus.Present),
            AbsentExcusedCount = attendanceList.Count(a => a.Status == AttendanceStatus.ExcusedAbsence),
            AbsentUnexcusedCount = attendanceList.Count(a => a.Status == AttendanceStatus.UnexcusedAbsence),
            LateCount = attendanceList.Count(a => a.Status == AttendanceStatus.Late),
            RecentRecords = attendanceList.Take(20).Select(a => new StudentAttendanceHistoryItemDto
            {
                Date = a.Date,
                Session = a.Session.ToString(),
                Status = a.Status.ToString(),
                ClassName = a.Class?.ClassName,
                Remarks = a.Remarks
            }).ToList()
        };

        var requestsList = await _unitOfWork.Repository<AdministrativeRequest>().Query()
            .AsNoTracking()
            .Include(r => r.LeaveRequest)
            .Include(r => r.ClassTransferDetail).ThenInclude(ctd => ctd!.FromClass)
            .Include(r => r.ClassTransferDetail).ThenInclude(ctd => ctd!.ToClass)
            .Include(r => r.DocumentRequestDetail)
            .Where(r => r.StudentId == studentId)
            .OrderByDescending(r => r.SubmissionDate)
            .Take(30)
            .ToListAsync(ct);

        var requests = requestsList.Select(r =>
        {
            string? summary = null;
            if (r.LeaveRequest != null)
            {
                summary = $"Nghỉ {r.LeaveRequest.StartDate:dd/MM/yyyy} - {r.LeaveRequest.EndDate:dd/MM/yyyy}: {r.LeaveRequest.Reason}";
            }
            else if (r.ClassTransferDetail != null)
            {
                summary = $"Chuyển lớp {r.ClassTransferDetail.FromClass?.ClassName} -> {r.ClassTransferDetail.ToClass?.ClassName}: {r.ClassTransferDetail.TransferReason}";
            }
            else if (r.DocumentRequestDetail != null)
            {
                summary = $"{r.DocumentRequestDetail.DocumentType}: {r.DocumentRequestDetail.Purpose}";
            }
            return new StudentRequestHistoryItemDto
            {
                RequestId = r.Id,
                RequestNumber = r.RequestNumber,
                RequestType = r.RequestType,
                Status = r.Status.ToString(),
                SubmissionDate = r.SubmissionDate,
                ProcessedDate = r.ProcessedDate,
                Summary = summary
            };
        }).ToList();

        var lunchList = await _unitOfWork.Repository<LunchRegistration>().Query()
            .AsNoTracking()
            .Where(l => l.StudentId == studentId)
            .OrderByDescending(l => l.Date)
            .ToListAsync(ct);

        var lunchSummary = new StudentLunchHistorySummaryDto
        {
            ActiveRegistrationsCount = lunchList.Count(l => l.IsActive),
            CancelledCount = lunchList.Count(l => !l.IsActive && l.CancellationSource != null),
            RecentRegistrations = lunchList.Take(15).Select(l => new StudentLunchHistoryItemDto
            {
                Date = l.Date,
                IsActive = l.IsActive,
                CancellationSource = l.CancellationSource?.ToString()
            }).ToList()
        };

        var auditLogs = new List<StudentAuditHistoryItemDto>();
        var canSeeAudit = string.Equals(requestingUserRole, UserRoles.OfficeStaff.ToString(), StringComparison.OrdinalIgnoreCase)
            || string.Equals(requestingUserRole, UserRoles.SchoolBoard.ToString(), StringComparison.OrdinalIgnoreCase);
        if (canSeeAudit)
        {
            auditLogs = await _unitOfWork.Repository<AuditLog>().Query()
                .AsNoTracking()
                .Include(a => a.User)
                .Where(a => a.EntityName == nameof(Student) && a.EntityId == studentId.ToString())
                .OrderByDescending(a => a.Timestamp)
                .Take(30)
                .Select(a => new StudentAuditHistoryItemDto
                {
                    Timestamp = a.Timestamp,
                    Action = a.Action,
                    ActorName = a.User != null ? a.User.FullName : null,
                    OldValues = a.OldValues,
                    NewValues = a.NewValues
                })
                .ToListAsync(ct);
        }

        return ApiResponse<StudentHistoryDto>.Ok(new StudentHistoryDto
        {
            StudentId = student.Id,
            StudentCode = student.StudentCode,
            FullName = student.FullName,
            Status = student.Status,
            EnrollmentDate = student.EnrollmentDate,
            EnrollmentHistory = enrollmentHistory,
            AttendanceSummary = attendanceSummary,
            Requests = requests,
            LunchSummary = lunchSummary,
            AuditLogs = auditLogs
        });
    }

    /// <summary>Permanent address and special-needs notes: optional, no HTML, at most the column length.</summary>
    /// <summary>
    /// The student's class in the active school year and in a Draft school year (OVR-23, BR-79), from the database; the
    /// classes loaded with the student when the database lookup finds none.
    /// </summary>
    private async Task<List<StudentPlacements.Placement>> PlacementsOfAsync(Student student, CancellationToken cancellationToken)
    {
        var placementsByStudentId = await StudentPlacements.LoadAsync(_unitOfWork, new[] { student.Id }, cancellationToken);
        if (placementsByStudentId.TryGetValue(student.Id, out var placements) && placements.Count > 0)
        {
            return placements;
        }
        return StudentPlacements.FromLoadedAssignments(student, _clock.Today);
    }

    /// <summary>
    /// The school year whose start year counts a student's age when the student has no class (OVR-23, BR-79): the
    /// active school year, or the current calendar year when no school year is active (as in the student import).
    /// </summary>
    private async Task<int> SchoolYearStartYearWithoutClassAsync(CancellationToken cancellationToken)
    {
        // A test double may leave the class repository unset
        if (_unitOfWork.Classes == null)
        {
            return _clock.Today.Year;
        }

        var activeSchoolYear = await _unitOfWork.Classes.GetActiveSchoolYearAsync(cancellationToken);
        return StudentAgeRule.StartYearOf(activeSchoolYear?.StartDate, _clock.Today);
    }

    private static List<string> ValidateStudentTextFields(string? residentialArea, string? specialNeedsNotes)
    {
        var errors = new List<string>();
        if (TextValidationHelper.ValidateOptionalText(residentialArea, "địa chỉ thường trú",
                StudentValidationHelper.ResidentialAreaMaxLength) is { } addressError)
        {
            errors.Add(addressError);
        }
        if (TextValidationHelper.ValidateOptionalText(specialNeedsNotes, "ghi chú hỗ trợ đặc biệt",
                StudentValidationHelper.SpecialNeedsNotesMaxLength) is { } notesError)
        {
            errors.Add(notesError);
        }
        return errors;
    }

    private static bool IsActive(Student student) => string.Equals(student.Status, "Active", StringComparison.OrdinalIgnoreCase);

    private async Task<ApiResponse<StudentProfileDto>> ReloadProfileAsync(int studentId, CancellationToken ct)
    {
        var reloaded = await _unitOfWork.Students.GetStudentWithProfileAsync(studentId, ct);
        return reloaded == null
            ? ApiResponse<StudentProfileDto>.Fail(SystemMessages.MSG11)
            : ApiResponse<StudentProfileDto>.Ok(MapToStudentProfileDto(reloaded), SystemMessages.MSG08);
    }

    #endregion

    #region Helper Methods

    /// <summary>
    /// The guardian fields of a form (create student, link a new guardian), checked as typed (only leading/trailing
    /// spaces ignored); every failing check is returned. The same rules as the import and the contact update.
    /// </summary>
    private static List<string> ValidateGuardianInput(GuardianInputDto input)
    {
        // OVR-15: name, relationship, address and a phone number or an email (at least one) are required
        var errors = StudentValidationHelper.MissingGuardianFields(input.FullName, input.Address, input.PhoneNumber, input.Email);
        if (!string.IsNullOrWhiteSpace(input.FullName)
            && StudentValidationHelper.ValidateFullName(input.FullName, "họ tên phụ huynh") is { } nameErr)
        {
            errors.Add(nameErr);
        }
        if (!Enum.IsDefined(typeof(RelationshipTypes), input.Relationship))
        {
            errors.Add("Quan hệ với học sinh không hợp lệ.");
        }
        if (!StudentValidationHelper.IsValidPhone(input.PhoneNumber))
        {
            errors.Add(SystemMessages.MSG122.Content);
        }
        if (!string.IsNullOrWhiteSpace(input.Email) && !EmailAddressRules.IsValid(input.Email))
        {
            errors.Add(SystemMessages.MSG123.Content);
        }
        if (ValidateGuardianExtras(input.Occupation, input.Address) is { } extrasErr)
        {
            errors.Add(extrasErr);
        }
        return errors;
    }

    /// <summary>
    /// UC-10 A3 / BR-66 for forms: checks the guardian fields, then finds the guardian record to reuse by exact
    /// guardian-record email (never phone or name). Returns every field error, or the conflict. OVR-67: guardian
    /// data that differs from the record is refused, with one error per field. OVR-75: a reused record that is the
    /// Father of another student cannot become this student's Mother, and the other way round. <paramref name="studentId"/>
    /// is the student being changed (null for a new student); its own link is not compared.
    /// </summary>
    private async Task<(GuardianMatch Match, List<string> Errors)> MatchGuardianAsync(GuardianInputDto input, int? studentId, CancellationToken ct)
    {
        var errors = ValidateGuardianInput(input);
        if (errors.Count > 0)
        {
            return (new GuardianMatch(GuardianMatchKind.None, null, null), errors);
        }

        var mail = GuardianMatcher.NormalizeEmail(input.Email);
        var candidates = mail.Length == 0
            ? new List<Guardian>()
            : await _unitOfWork.Repository<Guardian>().Query()
                .Include(g => g.StudentGuardians).ThenInclude(sg => sg.Student)
                .Where(g => g.Email != null && g.Email.ToLower() == mail)
                .ToListAsync(ct);

        var match = GuardianMatcher.Match(input.FullName, input.Email, candidates);
        if (match.Kind == GuardianMatchKind.Conflict)
        {
            return (match, new List<string> { match.Note! });
        }
        if (match.Kind == GuardianMatchKind.Reused)
        {
            var errorsAgainstRecord = DifferencesFromRecord(match.Record!, input);
            var relationshipClash = GuardianRelationshipRule.ClashWithStoredLinks(match.Record!, ToRelationship(input.Relationship), studentId);
            if (relationshipClash != null)
            {
                errorsAgainstRecord.Add(relationshipClash);
            }
            return (match, errorsAgainstRecord);
        }
        return (match, new List<string>());
    }

    /// <summary>OVR-67: the fields of the form that differ from the stored guardian record (MSG347, MSG348).</summary>
    private static List<string> DifferencesFromRecord(Guardian record, GuardianInputDto input)
    {
        var checks = new[]
        {
            GuardianDifferences.NameError(record, input.FullName),
            GuardianDifferences.ValueError(record, "Số điện thoại", record.PhoneNumber, input.PhoneNumber),
            GuardianDifferences.ValueError(record, "Địa chỉ phụ huynh", record.Address, input.Address),
            GuardianDifferences.ValueError(record, "Nghề nghiệp", record.Occupation, input.Occupation)
        };

        var differences = new List<string>();
        foreach (var error in checks)
        {
            if (error != null)
            {
                differences.Add(error);
            }
        }
        return differences;
    }

    /// <summary>Occupation and address are optional; when given they must fit their columns (100 / 250) and hold no HTML.</summary>
    private static string? ValidateGuardianExtras(string? occupation, string? address) =>
        TextValidationHelper.ValidateOptionalText(occupation, "nghề nghiệp", 100)
        ?? TextValidationHelper.ValidateOptionalText(address, "địa chỉ", 250);

    /// <summary>The reused record (only its empty fields are filled) or a new guardian record; never a user account.</summary>
    private async Task<Guardian> CreateOrReuseGuardianAsync(GuardianInputDto input, GuardianMatch match, CancellationToken ct)
    {
        if (match.Kind == GuardianMatchKind.Reused && match.Record != null)
        {
            var record = match.Record;
            var contactFilled = GuardianMatcher.FillEmptyFields(record, input.PhoneNumber, input.Email);
            if (contactFilled) await GuardianAccountContact.CopyToAccountAsync(_unitOfWork, record, ct);
            if (string.IsNullOrWhiteSpace(record.Occupation) && !string.IsNullOrWhiteSpace(input.Occupation)) record.Occupation = input.Occupation.Trim();
            if (string.IsNullOrWhiteSpace(record.Address) && !string.IsNullOrWhiteSpace(input.Address)) record.Address = input.Address.Trim();
            return record;
        }

        var guardian = new Guardian
        {
            FullName = input.FullName.Trim(),
            PhoneNumber = string.IsNullOrWhiteSpace(input.PhoneNumber) ? null : input.PhoneNumber.Trim(),
            Email = string.IsNullOrWhiteSpace(input.Email) ? null : input.Email.Trim(),
            Occupation = input.Occupation?.Trim(),
            Address = input.Address?.Trim(),
            CreatedAt = _clock.Now
        };
        await _unitOfWork.Repository<Guardian>().AddAsync(guardian, ct);
        await _unitOfWork.SaveChangesAsync(ct);
        return guardian;
    }

    /// <summary>
    /// Adds the student-guardian link if missing; a primary link makes the student's other links non-primary (BR-13).
    /// <paramref name="isPrimaryRequest"/> null = primary only when the student has no primary guardian yet.
    /// </summary>
    private async Task LinkGuardianRecordAsync(int studentId, Guardian guardian, int relationship, bool? isPrimaryRequest, CancellationToken ct)
    {
        var repo = _unitOfWork.Repository<StudentGuardian>();
        var links = (await repo.FindAsync(sg => sg.StudentId == studentId, ct)).ToList();
        if (links.Any(sg => sg.GuardianId == guardian.Id))
        {
            return;
        }

        var isPrimary = isPrimaryRequest ?? !links.Any(sg => sg.IsPrimaryContact);

        if (isPrimary)
        {
            foreach (var other in links.Where(sg => sg.IsPrimaryContact))
            {
                other.IsPrimaryContact = false;
            }
        }

        await repo.AddAsync(new StudentGuardian
        {
            StudentId = studentId,
            GuardianId = guardian.Id,
            Relationship = ToRelationship(relationship),
            IsPrimaryContact = isPrimary,
            // OVR-12 (BR-12): the next contact in calling order; the first guardian of a student manages the child
            ContactOrder = links.Count == 0 ? 1 : links.Max(sg => sg.ContactOrder) + 1,
            ManagesInApp = !links.Any(sg => sg.ManagesInApp)
        }, ct);
    }

    private static RelationshipTypes ToRelationship(int value) =>
        Enum.IsDefined(typeof(RelationshipTypes), value) ? (RelationshipTypes)value : RelationshipTypes.Guardian;

    private static StudentProfileDto MapToStudentProfileDto(Student student)
    {
        var activeAssignment = student.ClassAssignments.FirstOrDefault(ca => ca.IsActive);
        var activeClass = activeAssignment?.Class;
        var primaryGuardian = student.StudentGuardians.FirstOrDefault(sg => sg.IsPrimaryContact)?.Guardian
                              ?? student.StudentGuardians.FirstOrDefault()?.Guardian;

        return new StudentProfileDto
        {
            Id = student.Id,
            StudentCode = student.StudentCode,
            FullName = student.FullName,
            DateOfBirth = student.DateOfBirth,
            Gender = student.Gender,
            EnrollmentDate = student.EnrollmentDate,
            Status = student.Status,
            AvatarUrl = student.AvatarUrl,
            Address = student.ResidentialArea ?? primaryGuardian?.Address,
            ResidentialArea = student.ResidentialArea,
            IsSpecialNeeds = student.IsSpecialNeeds,
            SpecialNeedsNotes = student.SpecialNeedsNotes,
            CurrentClassId = activeClass?.Id,
            CurrentClassName = activeClass?.ClassName,
            CurrentGrade = activeClass?.Grade,
            HomeroomTeacherName = activeClass?.HomeroomTeacher?.User?.FullName,
            PrimaryGuardianName = primaryGuardian?.FullName,
            PrimaryGuardianPhone = primaryGuardian?.PhoneNumber,
            GuardiansCount = student.StudentGuardians.Count,
            CreatedAt = student.CreatedAt,
            Guardians = student.StudentGuardians.Select(sg => new StudentGuardianItemDto
            {
                GuardianId = sg.GuardianId,
                UserId = sg.Guardian.UserId,
                FullName = sg.Guardian.FullName,
                PhoneNumber = sg.Guardian.PhoneNumber,
                Email = sg.Guardian.Email,
                Occupation = sg.Guardian.Occupation,
                Address = sg.Guardian.Address,
                Relationship = (int)sg.Relationship,
                RelationshipName = sg.Relationship.ToString(),
                IsPrimaryContact = sg.IsPrimaryContact
            }).ToList()
        };
    }

    #endregion
}
