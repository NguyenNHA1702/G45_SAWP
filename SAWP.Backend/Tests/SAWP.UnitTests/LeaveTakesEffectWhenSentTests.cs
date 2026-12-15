using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Core.Configuration;
using Core.Constants;
using Core.DTOs;
using Core.Entities;
using Core.Enums;
using Core.Interfaces;
using FluentAssertions;
using Microsoft.Extensions.Options;
using Moq;
using Services.Implementations;
using Services.Interfaces;
using Xunit;

namespace SAWP.UnitTests;

/// <summary>
/// OVR-74: a leave request takes effect when it is sent. The meal is cancelled at submission (unless it is kept), the
/// attendance sheet suggests Vắng không phép until the request is approved (then Vắng có phép), a rejection keeps
/// Vắng không phép, and cancelling a waiting request gives the meals back before the cutoff.
/// </summary>
public class LeaveTakesEffectWhenSentTests : TestBase
{
    // A Tuesday, a school day; the clock is at 07:45, before the 08:15 cutoff
    private static readonly DateTime SchoolDay = new(2026, 11, 24);
    private const int ParentUserId = 20;
    private const int StudentId = 1;

    private readonly Mock<ILunchService> _lunchServiceMock = new();
    private readonly Mock<ISchoolClock> _clockMock = new();
    private readonly LeaveRequestService _leaveService;
    private readonly AttendanceService _attendanceService;

    public LeaveTakesEffectWhenSentTests()
    {
        _clockMock.Setup(c => c.Today).Returns(SchoolDay);
        _clockMock.Setup(c => c.Now).Returns(SchoolDay.AddHours(7).AddMinutes(45));
        _clockMock.Setup(c => c.ToSchoolTime(It.IsAny<DateTime>())).Returns((DateTime utc) => utc.AddHours(7));
        _lunchServiceMock
            .Setup(l => l.CancelMealForLeaveAsync(It.IsAny<int>(), It.IsAny<DateTime>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(ApiResponse<bool>.Ok(true));
        _lunchServiceMock
            .Setup(l => l.RestoreMealForStudentAsync(It.IsAny<int>(), It.IsAny<DateTime>(), It.IsAny<string>(), It.IsAny<int>(),
                It.IsAny<IReadOnlyList<UserRoles>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(ApiResponse<bool>.Ok(true));

        var options = Options.Create(new SchoolOptions
        {
            LunchCutoffTime = "08:15",
            AfternoonCutoffTime = "13:30",
            LeaveEscalationThresholdDays = 3,
            MaxLeaveSchoolDays = 30,
            MaxLeaveCalendarSpanDays = 60
        });
        _leaveService = new LeaveRequestService(UnitOfWorkMock.Object, _lunchServiceMock.Object, _clockMock.Object, options,
            new Mock<Infrastructure.ExternalServices.IFileStorageService>().Object, AuditServiceMock.Object);
        _attendanceService = new AttendanceService(UnitOfWorkMock.Object, _clockMock.Object, AuditServiceMock.Object, options);
    }

    #region Submission

    /// <summary>The repositories a submission reads; returns the list the new leave detail is added to.</summary>
    private List<LeaveRequest> ArrangeSubmission(bool hasActiveLunch = true)
    {
        var guardian = new Guardian
        {
            Id = 1,
            UserId = ParentUserId,
            StudentGuardians = new List<StudentGuardian> { new() { ManagesInApp = true, StudentId = StudentId, GuardianId = 1 } }
        };
        SetupRepository(new List<Guardian> { guardian });
        var adminRequests = new List<AdministrativeRequest>();
        SetupRepository(adminRequests);
        var leaveRequests = new List<LeaveRequest>();
        var leaveRepoMock = SetupRepository(leaveRequests);
        leaveRepoMock.Setup(r => r.AddAsync(It.IsAny<LeaveRequest>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((LeaveRequest leave, CancellationToken _) =>
            {
                leave.Id = 1;
                leaveRequests.Add(leave);
                var parent = adminRequests.Find(a => a.Id == leave.AdministrativeRequestId);
                if (parent != null) parent.LeaveRequest = leave;
                return leave;
            });
        SetupRepository(new List<LunchRegistration>
        {
            new() { StudentId = StudentId, Date = SchoolDay, IsActive = hasActiveLunch }
        });
        SetupRepository(new List<ClassAssignment>
        {
            new() { StudentId = StudentId, ClassId = 1, IsActive = true, Class = new Class { ClassName = "1A", HomeroomTeacher = new StaffProfile { UserId = 30 } } }
        });
        SetupRepository(new List<Notification>());
        return leaveRequests;
    }

    private static CreateLeaveRequestDto LeaveFor(LeaveSession session, bool keepLunch) => new()
    {
        StudentId = StudentId,
        StartDate = SchoolDay,
        EndDate = SchoolDay,
        Session = session,
        KeepLunchService = keepLunch,
        Reason = "Con bị sốt"
    };

    [Fact]
    public async Task OVR74_01_Submit_FullDay_CancelsTheMealAtOnce()
    {
        // Arrange
        var leaveRequests = ArrangeSubmission();

        // Act
        var result = await _leaveService.SubmitLeaveRequestAsync(ParentUserId, LeaveFor(LeaveSession.FullDay, keepLunch: false));

        // Assert: the meal is cancelled when the request is sent, not when it is approved
        result.Success.Should().BeTrue();
        _lunchServiceMock.Verify(l => l.CancelMealForLeaveAsync(StudentId, SchoolDay, It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Once);
        leaveRequests.Should().ContainSingle().Which.IsLunchCancelled.Should().BeTrue();
    }

    [Theory]
    [InlineData(LeaveSession.Morning, true)]     // [Vẫn giữ suất ăn bán trú] ticked
    [InlineData(LeaveSession.Afternoon, false)]  // an afternoon leave keeps the lunch
    public async Task OVR74_02_Submit_KeptLunchOrAfternoon_CancelsNoMeal(LeaveSession session, bool keepLunch)
    {
        // Arrange
        var leaveRequests = ArrangeSubmission();

        // Act
        var result = await _leaveService.SubmitLeaveRequestAsync(ParentUserId, LeaveFor(session, keepLunch));

        // Assert
        result.Success.Should().BeTrue();
        _lunchServiceMock.Verify(l => l.CancelMealForLeaveAsync(It.IsAny<int>(), It.IsAny<DateTime>(), It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
        leaveRequests.Should().ContainSingle().Which.IsLunchCancelled.Should().BeFalse();
    }

    #endregion

    #region Cancel and reject

    [Fact]
    public async Task OVR74_03_CancelWaitingRequest_GivesTheMealBack()
    {
        // Arrange: a waiting request whose meal was cancelled when it was sent
        var leave = new LeaveRequest { Id = 1, StartDate = SchoolDay, EndDate = SchoolDay, Session = LeaveSession.FullDay, IsLunchCancelled = true };
        var request = new AdministrativeRequest
        {
            Id = 1, RequestNumber = "LR-1", RequestType = RequestTypes.Leave, RequesterUserId = ParentUserId,
            StudentId = StudentId, Status = RequestStatus.Submitted, LeaveRequest = leave
        };
        SetupRepository(new List<AdministrativeRequest> { request });
        SetupRepository(new List<LunchRegistration>
        {
            new() { StudentId = StudentId, Date = SchoolDay, IsActive = false, CancellationSource = LunchCancellationSource.Leave }
        });
        SetupRepository(new List<Notification>());

        // Act
        var result = await _leaveService.CancelLeaveRequestAsync(1, ParentUserId);

        // Assert
        result.Success.Should().BeTrue();
        request.Status.Should().Be(RequestStatus.Cancelled);
        _lunchServiceMock.Verify(l => l.RestoreMealForStudentAsync(StudentId, SchoolDay, It.IsAny<string>(), ParentUserId,
            It.IsAny<IReadOnlyList<UserRoles>>(), It.IsAny<CancellationToken>()), Times.Once);
        result.Message.Should().Contain("khôi phục suất ăn");
    }

    [Fact]
    public async Task OVR74_04_Reject_KeepsTheAbsenceUnexcusedAndTheMealCancelled()
    {
        // Arrange: a waiting one-day request reviewed by the School Board
        var leave = new LeaveRequest { Id = 1, StartDate = SchoolDay, EndDate = SchoolDay, Session = LeaveSession.FullDay, IsLunchCancelled = true };
        var request = new AdministrativeRequest
        {
            Id = 1, RequestNumber = "LR-1", RequestType = RequestTypes.Leave, RequesterUserId = ParentUserId,
            StudentId = StudentId, Status = RequestStatus.Submitted, LeaveRequest = leave
        };
        SetupRepository(new List<AdministrativeRequest> { request });
        SetupRepository(new List<SchoolCalendarDay>());
        SetupRepository(new List<Notification>());

        // Act
        var result = await _leaveService.ReviewLeaveRequestAsync(1, 40,
            new ReviewLeaveRequestDto { IsApproved = false, ReviewerNotes = "Không đủ lý do" }, new[] { UserRoles.SchoolBoard });

        // Assert: nothing is given back; the days stay Vắng không phép
        result.Success.Should().BeTrue();
        request.Status.Should().Be(RequestStatus.Rejected);
        result.Data!.MealSyncMessage.Should().Contain("vắng không phép");
        _lunchServiceMock.Verify(l => l.RestoreMealForStudentAsync(It.IsAny<int>(), It.IsAny<DateTime>(), It.IsAny<string>(), It.IsAny<int>(),
            It.IsAny<IReadOnlyList<UserRoles>>(), It.IsAny<CancellationToken>()), Times.Never);
        leave.IsLunchCancelled.Should().BeTrue();
    }

    #endregion

    #region Attendance sheet

    /// <summary>A one-student class whose student has a leave request in the given state.</summary>
    private void ArrangeSheet(RequestStatus leaveStatus)
    {
        SetupRepository(new List<Class> { new() { Id = 1, ClassName = "1A", HomeroomTeacherId = 10, Status = "Active" } });
        SetupRepository(new List<StaffProfile> { new() { Id = 10, UserId = 30 } });
        SetupRepository(new List<SchoolCalendarDay>());
        StudentRepoMock.Setup(s => s.GetActiveRosterAsync(1, SchoolDay, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<Student> { new() { Id = StudentId, StudentCode = "HS001", FullName = "Em A" } });
        AttendanceRepoMock.Setup(a => a.GetDailyClassAttendanceAsync(1, SchoolDay, AttendanceSession.Morning, false, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<AttendanceRecord>());
        AttendanceRepoMock.Setup(a => a.GetActiveLeavesCoveringDateAsync(It.IsAny<IEnumerable<int>>(), SchoolDay, AttendanceSession.Morning, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Dictionary<int, LeaveIndicatorDto>
            {
                [StudentId] = new LeaveIndicatorDto { LeaveRequestId = 5, AdministrativeRequestId = 9, RequestNumber = "LR-001", Status = leaveStatus }
            });
        LunchRepoMock.Setup(l => l.GetRegistrationsForStudentsAsync(It.IsAny<IEnumerable<int>>(), SchoolDay, It.IsAny<bool>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Dictionary<int, LunchRegistration>());
    }

    [Theory]
    [InlineData(RequestStatus.Submitted, AttendanceStatus.UnexcusedAbsence)]
    [InlineData(RequestStatus.NeedMoreInfo, AttendanceStatus.UnexcusedAbsence)]
    [InlineData(RequestStatus.Rejected, AttendanceStatus.UnexcusedAbsence)]
    [InlineData(RequestStatus.Approved, AttendanceStatus.ExcusedAbsence)]
    public async Task OVR74_05_Sheet_SuggestsTheStatusOfTheRequest(RequestStatus leaveStatus, AttendanceStatus expected)
    {
        // Arrange
        ArrangeSheet(leaveStatus);

        // Act
        var result = await _attendanceService.GetAttendanceSheetAsync(1, SchoolDay, AttendanceSession.Morning, 30, new[] { UserRoles.Teacher });

        // Assert: the status is filled in (the Teacher can still change it); no remark, the sheet shows the request itself
        result.Success.Should().BeTrue();
        var entry = result.Data!.Entries[0];
        entry.SuggestedStatus.Should().Be(expected);
        entry.Status.Should().Be(expected);
        entry.Remarks.Should().BeNull();
        entry.Leave!.AdministrativeRequestId.Should().Be(9);
    }

    #endregion
}
