using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Core.Constants;
using Core.DTOs;
using Core.Entities;
using Core.Enums;
using Core.Interfaces;
using FluentAssertions;
using Moq;
using Services.Implementations;
using Xunit;

namespace SAWP.UnitTests;

public class RequestWorkflowEngineTests : TestBase
{
    private readonly RequestWorkflowEngine _service;

    public RequestWorkflowEngineTests()
    {
        _service = new RequestWorkflowEngine(UnitOfWorkMock.Object, AuditServiceMock.Object);

        SetupRepository(new List<UserRole>());
        SetupRepository(new List<Notification>());
        SetupRepository(new List<StudentGuardian>());
        SetupRepository(new List<ClassAssignment>());
        SetupRepository(new List<Class>());
        SetupRepository(new List<AdministrativeRequest>());
        SetupRepository(new List<ClassTransferDetail>());
        SetupRepository(new List<DocumentRequestDetail>());
        SetupRepository(new List<Guardian>());
        SetupRepository(new List<AuditLog>());
        SetupRepository(new List<StaffProfile>());
    }

    #region Method 33: SubmitClassTransferRequestAsync (UTCID01 - UTCID08)

    [Fact]
    public async Task UTCID01_SubmitClassTransfer_Success()
    {
        // Arrange
        var guardian = new Guardian
        {
            Id = 1,
            UserId = 20,
            StudentGuardians = new List<StudentGuardian> { new() { ManagesInApp = true, StudentId = 10, GuardianId = 1 } }
        };
        SetupRepository(new List<Guardian> { guardian });

        var student = new Student { Id = 10, FullName = "Em A" };
        StudentRepoMock.Setup(r => r.GetByIdAsync(10, It.IsAny<CancellationToken>()))
            .ReturnsAsync(student);

        var currentClass = new Class { Id = 1, ClassName = "1A", Grade = 1 };
        var targetClass = new Class { Id = 2, ClassName = "1B", Grade = 1 };
        SetupRepository(new List<Class> { currentClass, targetClass });

        var assignment = new ClassAssignment { Id = 100, StudentId = 10, ClassId = 1, Class = currentClass, IsActive = true };
        SetupRepository(new List<ClassAssignment> { assignment });

        var request = new ClassTransferRequestDto
        {
            StudentId = 10,
            TargetClassId = 2,
            TransferReason = "Chuyển gần nhà bạn thân"
        };

        // Act
        var result = await _service.SubmitClassTransferRequestAsync(20, request);

        // Assert
        result.Should().NotBeNull();
        result.Success.Should().BeTrue();
        result.Code.Should().Be(SystemMessages.MSG30.Code);
    }

    [Fact]
    public async Task UTCID02_SubmitClassTransfer_MissingRequiredFields_Fails()
    {
        // Arrange
        var request = new ClassTransferRequestDto { StudentId = 0, TargetClassId = 0, TransferReason = "" };

        // Act
        var result = await _service.SubmitClassTransferRequestAsync(20, request);

        // Assert
        result.Should().NotBeNull();
        result.Success.Should().BeFalse();
        result.Code.Should().Be(SystemMessages.MSG01.Code);
    }

    [Fact]
    public async Task UTCID03_SubmitClassTransfer_RequesterNotLinked_Fails()
    {
        // Arrange
        SetupRepository(new List<Guardian>()); // No guardian or unlinked
        var request = new ClassTransferRequestDto { StudentId = 10, TargetClassId = 2, TransferReason = "Reason" };

        // Act
        var result = await _service.SubmitClassTransferRequestAsync(20, request);

        // Assert
        result.Should().NotBeNull();
        result.Success.Should().BeFalse();
        result.Code.Should().Be(SystemMessages.MSG10.Code);
    }

    [Fact]
    public async Task UTCID04_SubmitClassTransfer_StudentNotFound_Fails()
    {
        // Arrange
        var guardian = new Guardian
        {
            Id = 1,
            UserId = 20,
            StudentGuardians = new List<StudentGuardian> { new() { ManagesInApp = true, StudentId = 999, GuardianId = 1 } }
        };
        SetupRepository(new List<Guardian> { guardian });
        StudentRepoMock.Setup(r => r.GetByIdAsync(999, It.IsAny<CancellationToken>()))
            .ReturnsAsync((Student?)null);

        var request = new ClassTransferRequestDto { StudentId = 999, TargetClassId = 2, TransferReason = "Reason" };

        // Act
        var result = await _service.SubmitClassTransferRequestAsync(20, request);

        // Assert
        result.Should().NotBeNull();
        result.Success.Should().BeFalse();
        result.Code.Should().Be(SystemMessages.MSG11.Code);
    }

    [Fact]
    public async Task UTCID05_SubmitClassTransfer_StudentHasNoActiveClass_Fails()
    {
        // Arrange
        var guardian = new Guardian
        {
            Id = 1,
            UserId = 20,
            StudentGuardians = new List<StudentGuardian> { new() { ManagesInApp = true, StudentId = 10, GuardianId = 1 } }
        };
        SetupRepository(new List<Guardian> { guardian });
        StudentRepoMock.Setup(r => r.GetByIdAsync(10, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Student { Id = 10, FullName = "Em A" });

        SetupRepository(new List<ClassAssignment>()); // No active assignment

        var request = new ClassTransferRequestDto { StudentId = 10, TargetClassId = 2, TransferReason = "Reason" };

        // Act
        var result = await _service.SubmitClassTransferRequestAsync(20, request);

        // Assert
        result.Should().NotBeNull();
        result.Success.Should().BeFalse();
        result.Code.Should().Be(SystemMessages.MSG01.Code);
    }

    [Fact]
    public async Task UTCID06_SubmitClassTransfer_TargetClassSameAsCurrent_Fails()
    {
        // Arrange
        var guardian = new Guardian
        {
            Id = 1,
            UserId = 20,
            StudentGuardians = new List<StudentGuardian> { new() { ManagesInApp = true, StudentId = 10, GuardianId = 1 } }
        };
        SetupRepository(new List<Guardian> { guardian });
        StudentRepoMock.Setup(r => r.GetByIdAsync(10, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Student { Id = 10, FullName = "Em A" });

        var currentClass = new Class { Id = 1, ClassName = "1A", Grade = 1 };
        SetupRepository(new List<ClassAssignment> { new() { StudentId = 10, ClassId = 1, Class = currentClass, IsActive = true } });

        var request = new ClassTransferRequestDto { StudentId = 10, TargetClassId = 1, TransferReason = "Reason" };

        // Act
        var result = await _service.SubmitClassTransferRequestAsync(20, request);

        // Assert
        result.Should().NotBeNull();
        result.Success.Should().BeFalse();
        result.Code.Should().Be(SystemMessages.MSG01.Code);
    }

    [Fact]
    public async Task UTCID07_SubmitClassTransfer_TargetClassNotFound_Fails()
    {
        // Arrange
        var guardian = new Guardian
        {
            Id = 1,
            UserId = 20,
            StudentGuardians = new List<StudentGuardian> { new() { ManagesInApp = true, StudentId = 10, GuardianId = 1 } }
        };
        SetupRepository(new List<Guardian> { guardian });
        StudentRepoMock.Setup(r => r.GetByIdAsync(10, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Student { Id = 10, FullName = "Em A" });

        var currentClass = new Class { Id = 1, ClassName = "1A", Grade = 1 };
        SetupRepository(new List<ClassAssignment> { new() { StudentId = 10, ClassId = 1, Class = currentClass, IsActive = true } });
        SetupRepository(new List<Class> { currentClass }); // target class 999 does not exist

        var request = new ClassTransferRequestDto { StudentId = 10, TargetClassId = 999, TransferReason = "Reason" };

        // Act
        var result = await _service.SubmitClassTransferRequestAsync(20, request);

        // Assert
        result.Should().NotBeNull();
        result.Success.Should().BeFalse();
        result.Code.Should().Be(SystemMessages.MSG01.Code);
    }

    [Fact]
    public async Task UTCID08_SubmitClassTransfer_CrossGradeTransfer_Fails()
    {
        // Arrange
        var guardian = new Guardian
        {
            Id = 1,
            UserId = 20,
            StudentGuardians = new List<StudentGuardian> { new() { ManagesInApp = true, StudentId = 10, GuardianId = 1 } }
        };
        SetupRepository(new List<Guardian> { guardian });
        StudentRepoMock.Setup(r => r.GetByIdAsync(10, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Student { Id = 10, FullName = "Em A" });

        var currentClass = new Class { Id = 1, ClassName = "1A", Grade = 1 };
        var targetClass = new Class { Id = 5, ClassName = "2A", Grade = 2 };
        SetupRepository(new List<Class> { currentClass, targetClass });
        SetupRepository(new List<ClassAssignment> { new() { StudentId = 10, ClassId = 1, Class = currentClass, IsActive = true } });

        var request = new ClassTransferRequestDto { StudentId = 10, TargetClassId = 5, TransferReason = "Reason" };

        // Act
        var result = await _service.SubmitClassTransferRequestAsync(20, request);

        // Assert
        result.Should().NotBeNull();
        result.Success.Should().BeFalse();
        result.Code.Should().Be(SystemMessages.MSG01.Code);
    }

    #endregion

    #region Method 34: SubmitDocumentRequestAsync (UTCID01 - UTCID05)

    [Fact]
    public async Task UTCID01_SubmitDocumentRequest_Success()
    {
        // Arrange
        var guardian = new Guardian
        {
            Id = 1,
            UserId = 20,
            StudentGuardians = new List<StudentGuardian> { new() { ManagesInApp = true, StudentId = 10, GuardianId = 1 } }
        };
        SetupRepository(new List<Guardian> { guardian });
        StudentRepoMock.Setup(r => r.GetByIdAsync(10, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Student { Id = 10, FullName = "Em A" });

        var request = new DocumentIssuanceRequestDto
        {
            StudentId = 10,
            DocumentType = "Giấy xác nhận học sinh",
            Purpose = "Xin visa",
            NumberOfCopies = 2
        };

        // Act
        var result = await _service.SubmitDocumentRequestAsync(20, request);

        // Assert
        result.Should().NotBeNull();
        result.Success.Should().BeTrue();
        result.Code.Should().Be(SystemMessages.MSG30.Code);
    }

    [Fact]
    public async Task UTCID02_SubmitDocumentRequest_MissingFields_Fails()
    {
        // Arrange
        var request = new DocumentIssuanceRequestDto { StudentId = 10, DocumentType = "", Purpose = "" };

        // Act
        var result = await _service.SubmitDocumentRequestAsync(20, request);

        // Assert
        result.Should().NotBeNull();
        result.Success.Should().BeFalse();
        result.Code.Should().Be(SystemMessages.MSG01.Code);
    }

    [Fact]
    public async Task UTCID03_SubmitDocumentRequest_RequesterNotLinked_Fails()
    {
        // Arrange
        SetupRepository(new List<Guardian>());
        var request = new DocumentIssuanceRequestDto { StudentId = 10, DocumentType = "Giấy xác nhận", Purpose = "Bổ sung hồ sơ Visa" };

        // Act
        var result = await _service.SubmitDocumentRequestAsync(20, request);

        // Assert
        result.Should().NotBeNull();
        result.Success.Should().BeFalse();
        result.Code.Should().Be(SystemMessages.MSG10.Code);
    }

    [Fact]
    public async Task UTCID04_SubmitDocumentRequest_StudentNotFound_Fails()
    {
        // Arrange
        var guardian = new Guardian
        {
            Id = 1,
            UserId = 20,
            StudentGuardians = new List<StudentGuardian> { new() { ManagesInApp = true, StudentId = 999, GuardianId = 1 } }
        };
        SetupRepository(new List<Guardian> { guardian });
        StudentRepoMock.Setup(r => r.GetByIdAsync(999, It.IsAny<CancellationToken>()))
            .ReturnsAsync((Student?)null);

        var request = new DocumentIssuanceRequestDto { StudentId = 999, DocumentType = "Giấy xác nhận", Purpose = "Bổ sung hồ sơ Visa" };

        // Act
        var result = await _service.SubmitDocumentRequestAsync(20, request);

        // Assert
        result.Should().NotBeNull();
        result.Success.Should().BeFalse();
        result.Code.Should().Be(SystemMessages.MSG11.Code);
    }

    [Fact]
    public async Task UTCID05_SubmitDocumentRequest_ForcesSingleDigitalCopy()
    {
        // Arrange
        var guardian = new Guardian
        {
            Id = 1,
            UserId = 20,
            StudentGuardians = new List<StudentGuardian> { new() { ManagesInApp = true, StudentId = 10, GuardianId = 1 } }
        };
        SetupRepository(new List<Guardian> { guardian });
        StudentRepoMock.Setup(r => r.GetByIdAsync(10, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Student { Id = 10, FullName = "Em A" });

        var docDetails = new List<DocumentRequestDetail>();
        SetupRepository(docDetails);

        var request = new DocumentIssuanceRequestDto
        {
            StudentId = 10,
            DocumentType = "Giấy xác nhận học sinh",
            Purpose = "Xin visa du học",
            NumberOfCopies = 5,
            IsPaperCopyRequested = true
        };

        // Act
        var result = await _service.SubmitDocumentRequestAsync(20, request);

        // Assert
        result.Should().NotBeNull();
        result.Success.Should().BeTrue();
        docDetails.Should().ContainSingle();
        docDetails[0].NumberOfCopies.Should().Be(1);
        docDetails[0].IsPaperCopyRequested.Should().BeFalse();
    }

    [Fact]
    public async Task SubmitDocumentRequest_SchoolTransferDocument_IsRejectedWithMSG01()
    {
        var request = new DocumentIssuanceRequestDto
        {
            StudentId = 10,
            DocumentType = "Đơn xin chuyển trường",
            Purpose = "Gia đình chuyển nơi ở sang tỉnh khác"
        };

        var result = await _service.SubmitDocumentRequestAsync(20, request);

        result.Should().NotBeNull();
        result.Success.Should().BeFalse();
        result.Code.Should().Be(SystemMessages.MSG01.Code);
    }

    [Theory]
    [InlineData("&lt;script&gt;alert(1)&lt;/script&gt;")]
    [InlineData("&#60;b&#62;test&#60;/b&#62;")]
    public async Task SubmitDocumentRequest_RejectsEncodedHtmlPurpose(string invalidPurpose)
    {
        var request = new DocumentIssuanceRequestDto
        {
            StudentId = 10,
            DocumentType = "Giấy xác nhận học sinh đang theo học",
            Purpose = invalidPurpose,
            NumberOfCopies = 1
        };

        var result = await _service.SubmitDocumentRequestAsync(20, request);

        result.Should().NotBeNull();
        result.Success.Should().BeFalse();
        result.Code.Should().Be(SystemMessages.MSG01.Code);
    }

    [Theory]
    [InlineData("Bản sao Học bạ Tiểu học (có đóng dấu xác nhận của trường)")]
    [InlineData("Giấy xác nhận hoàn thành chương trình")]
    [InlineData("Đơn xin cấp lại / trích lục hồ sơ học tập")]
    public async Task DirectIssueDocument_RejectsBoardRequiredDocumentTypes(string docType)
    {
        var req = new AdministrativeRequest
        {
            Id = 55,
            RequestType = RequestTypes.Document,
            Status = RequestStatus.Submitted,
            RequiresAmendment = false,
            DocumentRequestDetail = new DocumentRequestDetail
            {
                DocumentType = docType,
                Purpose = "Nộp hồ sơ"
            }
        };
        SetupRepository(new List<AdministrativeRequest> { req });

        var dto = new StaffDirectIssueDocumentDto
        {
            DocumentFileUrl = "/uploads/doc.pdf",
            StaffNotes = "Đã kiểm tra"
        };

        var result = await _service.DirectIssueDocumentAsync(55, 2, dto);

        result.Should().NotBeNull();
        result.Success.Should().BeFalse();
        result.Code.Should().Be(SystemMessages.MSG272.Code);
    }

    [Fact]
    public async Task SubmitDocumentRequest_DuplicatePendingSameType_FailsWithMSG09()
    {
        var guardian = new Guardian
        {
            Id = 1,
            UserId = 20,
            StudentGuardians = new List<StudentGuardian> { new() { ManagesInApp = true, StudentId = 10, GuardianId = 1 } }
        };
        SetupRepository(new List<Guardian> { guardian });
        StudentRepoMock.Setup(r => r.GetByIdAsync(10, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Student { Id = 10, FullName = "Em A" });

        var existingPending = new AdministrativeRequest
        {
            Id = 100,
            RequesterUserId = 20,
            StudentId = 10,
            RequestType = RequestTypes.Document,
            Status = RequestStatus.UnderReview,
            DocumentRequestDetail = new DocumentRequestDetail { DocumentType = "Giấy xác nhận học sinh" }
        };
        SetupRepository(new List<AdministrativeRequest> { existingPending });

        var request = new DocumentIssuanceRequestDto
        {
            StudentId = 10,
            DocumentType = "Giấy xác nhận học sinh",
            Purpose = "Xin visa du học",
            NumberOfCopies = 1
        };

        var result = await _service.SubmitDocumentRequestAsync(20, request);

        result.Should().NotBeNull();
        result.Success.Should().BeFalse();
        result.Code.Should().Be(SystemMessages.MSG09.Code);
    }

    #endregion

    #region Method 35: GetMyRequestsAsync (UTCID01 - UTCID03)

    [Fact]
    public async Task UTCID01_GetMyRequests_ReturnsList()
    {
        // Arrange
        var requests = new List<AdministrativeRequest>
        {
            new() { Id = 1, RequesterUserId = 20, RequestType = RequestTypes.ClassTransfer, Status = RequestStatus.Submitted, Student = new Student { FullName = "Em A" } }
        };
        SetupRepository(requests);

        // Act
        var result = await _service.GetMyRequestsAsync(20);

        // Assert
        result.Should().NotBeNull();
        result.Success.Should().BeTrue();
        result.Data.Should().HaveCount(1);
    }

    [Fact]
    public async Task UTCID02_GetMyRequests_FilterByStudent_ReturnsFiltered()
    {
        // Arrange
        var requests = new List<AdministrativeRequest>
        {
            new() { Id = 1, RequesterUserId = 20, StudentId = 10, RequestType = RequestTypes.ClassTransfer, Status = RequestStatus.Submitted },
            new() { Id = 2, RequesterUserId = 20, StudentId = 11, RequestType = RequestTypes.Document, Status = RequestStatus.Submitted }
        };
        SetupRepository(requests);

        // Act
        var result = await _service.GetMyRequestsAsync(20, 10);

        // Assert
        result.Should().NotBeNull();
        result.Success.Should().BeTrue();
        result.Data.Should().HaveCount(1);
        result.Data![0].StudentId.Should().Be(10);
    }

    [Fact]
    public async Task UTCID03_GetMyRequests_Empty_ReturnsEmptyList()
    {
        // Arrange
        SetupRepository(new List<AdministrativeRequest>());

        // Act
        var result = await _service.GetMyRequestsAsync(20);

        // Assert
        result.Should().NotBeNull();
        result.Success.Should().BeTrue();
        result.Data.Should().BeEmpty();
    }

    #endregion

    #region Method 36: GetRequestDetailAsync (UTCID01 - UTCID02)

    [Fact]
    public async Task UTCID01_GetRequestDetail_Found()
    {
        // Arrange
        var req = new AdministrativeRequest
        {
            Id = 1,
            RequestNumber = "REQ-CT-001",
            RequestType = RequestTypes.ClassTransfer,
            RequesterUser = new User { FullName = "Phu Huynh A" },
            Student = new Student { FullName = "Em A" }
        };
        SetupRepository(new List<AdministrativeRequest> { req });

        // Act
        var result = await _service.GetRequestDetailAsync(1, 20);

        // Assert
        result.Should().NotBeNull();
        result.Success.Should().BeTrue();
        result.Data!.RequestNumber.Should().Be("REQ-CT-001");
    }

    [Fact]
    public async Task UTCID02_GetRequestDetail_NotFound_Fails()
    {
        // Arrange
        SetupRepository(new List<AdministrativeRequest>());

        // Act
        var result = await _service.GetRequestDetailAsync(999, 20);

        // Assert
        result.Should().NotBeNull();
        result.Success.Should().BeFalse();
    }

    [Fact]
    public async Task GetRequestDetail_UnauthorizedParent_FailsWithMSG10()
    {
        var req = new AdministrativeRequest
        {
            Id = 1,
            RequestNumber = "REQ-CT-001",
            RequesterUserId = 20,
            StudentId = 10,
            RequestType = RequestTypes.ClassTransfer
        };
        SetupRepository(new List<AdministrativeRequest> { req });
        SetupRepository(new List<UserRole>
        {
            new() { UserId = 99, Role = new Role { Name = UserRoles.Parent.ToString() } }
        });
        SetupRepository(new List<StudentGuardian>());

        var result = await _service.GetRequestDetailAsync(1, 99);

        result.Should().NotBeNull();
        result.Success.Should().BeFalse();
        result.Code.Should().Be(SystemMessages.MSG10.Code);
    }

    #endregion

    #region Method 37: ResubmitRequestAsync (UTCID01 - UTCID04)

    [Fact]
    public async Task UTCID01_ResubmitRequest_Success()
    {
        // Arrange
        var req = new AdministrativeRequest
        {
            Id = 1,
            RequesterUserId = 20,
            RequiresAmendment = true,
            ClassTransferDetail = new ClassTransferDetail { TransferReason = "Old Reason" }
        };
        SetupRepository(new List<AdministrativeRequest> { req });

        var resubmit = new ResubmitRequestDto { TransferReason = "Updated Reason" };

        // Act
        var result = await _service.ResubmitRequestAsync(1, 20, resubmit);

        // Assert
        result.Should().NotBeNull();
        result.Success.Should().BeTrue();
        result.Code.Should().Be(SystemMessages.MSG08.Code);
        req.RequiresAmendment.Should().BeFalse();
        req.ClassTransferDetail.TransferReason.Should().Be("Updated Reason");
    }

    [Fact]
    public async Task UTCID02_ResubmitRequest_NotFound_Fails()
    {
        // Arrange
        SetupRepository(new List<AdministrativeRequest>());
        var resubmit = new ResubmitRequestDto { TransferReason = "Updated" };

        // Act
        var result = await _service.ResubmitRequestAsync(999, 20, resubmit);

        // Assert
        result.Should().NotBeNull();
        result.Success.Should().BeFalse();
    }

    [Fact]
    public async Task UTCID03_ResubmitRequest_NotRequester_Forbidden()
    {
        // Arrange
        var req = new AdministrativeRequest { Id = 1, RequesterUserId = 20, RequiresAmendment = true };
        SetupRepository(new List<AdministrativeRequest> { req });

        var resubmit = new ResubmitRequestDto();

        // Act
        var result = await _service.ResubmitRequestAsync(1, 25, resubmit); // 25 != 20

        // Assert
        result.Should().NotBeNull();
        result.Success.Should().BeFalse();
        result.Code.Should().Be(SystemMessages.MSG10.Code);
    }

    [Fact]
    public async Task UTCID04_ResubmitRequest_NotRequiresAmendment_Fails()
    {
        // Arrange
        var req = new AdministrativeRequest { Id = 1, RequesterUserId = 20, RequiresAmendment = false };
        SetupRepository(new List<AdministrativeRequest> { req });

        var resubmit = new ResubmitRequestDto();

        // Act
        var result = await _service.ResubmitRequestAsync(1, 20, resubmit);

        // Assert
        result.Should().NotBeNull();
        result.Success.Should().BeFalse();
        result.Code.Should().Be(SystemMessages.MSG09.Code);
    }

    #endregion

    #region Method 38: GetOfficeStaffRequestsAsync (UTCID01 - UTCID03)

    [Fact]
    public async Task UTCID01_GetOfficeStaffRequests_All_ReturnsList()
    {
        // Arrange
        var requests = new List<AdministrativeRequest>
        {
            new() { Id = 1, RequestType = RequestTypes.ClassTransfer, Status = RequestStatus.Submitted },
            new() { Id = 2, RequestType = RequestTypes.Document, Status = RequestStatus.Submitted }
        };
        SetupRepository(requests);

        // Act
        var result = await _service.GetOfficeStaffRequestsAsync();

        // Assert
        result.Should().NotBeNull();
        result.Success.Should().BeTrue();
        result.Data.Should().HaveCount(2);
    }

    [Fact]
    public async Task UTCID02_GetOfficeStaffRequests_FilterByType_ReturnsFiltered()
    {
        // Arrange
        var requests = new List<AdministrativeRequest>
        {
            new() { Id = 1, RequestType = RequestTypes.ClassTransfer, Status = RequestStatus.Submitted },
            new() { Id = 2, RequestType = RequestTypes.Document, Status = RequestStatus.Submitted }
        };
        SetupRepository(requests);

        // Act
        var result = await _service.GetOfficeStaffRequestsAsync(RequestTypes.ClassTransfer);

        // Assert
        result.Should().NotBeNull();
        result.Success.Should().BeTrue();
        result.Data.Should().HaveCount(1);
    }

    [Fact]
    public async Task UTCID03_GetOfficeStaffRequests_FilterByStatus_ReturnsFiltered()
    {
        // Arrange
        var requests = new List<AdministrativeRequest>
        {
            new() { Id = 1, RequestType = RequestTypes.ClassTransfer, Status = RequestStatus.Submitted },
            new() { Id = 2, RequestType = RequestTypes.ClassTransfer, Status = RequestStatus.Approved }
        };
        SetupRepository(requests);

        // Act
        var result = await _service.GetOfficeStaffRequestsAsync(status: "Submitted");

        // Assert
        result.Should().NotBeNull();
        result.Success.Should().BeTrue();
        result.Data.Should().HaveCount(1);
    }

    [Fact]
    public async Task UTCID04_GetOfficeStaffRequests_FilterByTypeAndStatus_ReturnsFiltered()
    {
        var requests = new List<AdministrativeRequest>
        {
            new() { Id = 1, RequestType = RequestTypes.ClassTransfer, Status = RequestStatus.Submitted },
            new() { Id = 2, RequestType = RequestTypes.Document, Status = RequestStatus.Submitted },
            new() { Id = 3, RequestType = RequestTypes.Document, Status = RequestStatus.Approved }
        };
        SetupRepository(requests);

        var result = await _service.GetOfficeStaffRequestsAsync(RequestTypes.Document, "Submitted");

        result.Should().NotBeNull();
        result.Success.Should().BeTrue();
        result.Data.Should().ContainSingle();
        result.Data![0].Id.Should().Be(2);
    }

    #endregion

    #region Method 39: RequestAmendmentAsync (UTCID01 - UTCID05)

    [Fact]
    public async Task UTCID01_RequestAmendment_Success()
    {
        // Arrange
        var req = new AdministrativeRequest { Id = 1, Status = RequestStatus.Submitted, RequiresAmendment = false };
        SetupRepository(new List<AdministrativeRequest> { req });

        var amendment = new StaffAmendmentDto { AmendmentNotes = "Vui lòng bổ sung sổ hộ khẩu" };

        // Act
        var result = await _service.RequestAmendmentAsync(1, 10, amendment);

        // Assert
        result.Should().NotBeNull();
        result.Success.Should().BeTrue();
        result.Code.Should().Be(SystemMessages.MSG08.Code);
        req.RequiresAmendment.Should().BeTrue();
        req.AmendmentNotes.Should().Be("Vui lòng bổ sung sổ hộ khẩu");
    }

    [Fact]
    public async Task UTCID02_RequestAmendment_MissingNotes_Fails()
    {
        // Arrange
        var amendment = new StaffAmendmentDto { AmendmentNotes = "" };

        // Act
        var result = await _service.RequestAmendmentAsync(1, 10, amendment);

        // Assert
        result.Should().NotBeNull();
        result.Success.Should().BeFalse();
        result.Code.Should().Be(SystemMessages.MSG01.Code);
    }

    [Fact]
    public async Task UTCID03_RequestAmendment_NotFound_Fails()
    {
        // Arrange
        SetupRepository(new List<AdministrativeRequest>());
        var amendment = new StaffAmendmentDto { AmendmentNotes = "Notes" };

        // Act
        var result = await _service.RequestAmendmentAsync(999, 10, amendment);

        // Assert
        result.Should().NotBeNull();
        result.Success.Should().BeFalse();
    }

    [Fact]
    public async Task UTCID04_RequestAmendment_InvalidStatus_Fails()
    {
        // Arrange
        var req = new AdministrativeRequest { Id = 1, Status = RequestStatus.Approved, RequiresAmendment = false };
        SetupRepository(new List<AdministrativeRequest> { req });

        var amendment = new StaffAmendmentDto { AmendmentNotes = "Notes" };

        // Act
        var result = await _service.RequestAmendmentAsync(1, 10, amendment);

        // Assert
        result.Should().NotBeNull();
        result.Success.Should().BeFalse();
        result.Code.Should().Be(SystemMessages.MSG09.Code);
    }

    [Fact]
    public async Task UTCID05_RequestAmendment_AlreadyRequiresAmendment_Fails()
    {
        // Arrange
        var req = new AdministrativeRequest { Id = 1, Status = RequestStatus.Submitted, RequiresAmendment = true };
        SetupRepository(new List<AdministrativeRequest> { req });

        var amendment = new StaffAmendmentDto { AmendmentNotes = "Notes" };

        // Act
        var result = await _service.RequestAmendmentAsync(1, 10, amendment);

        // Assert
        result.Should().NotBeNull();
        result.Success.Should().BeFalse();
        result.Code.Should().Be(SystemMessages.MSG09.Code);
    }

    #endregion

    #region Method 40: EndorseTransferAsync (UTCID01 - UTCID06)

    [Fact]
    public async Task UTCID01_EndorseTransfer_Success_Approve()
    {
        // Arrange
        var targetClass = new Class { Id = 2, ClassName = "1B", Capacity = 35 };
        var transferDetail = new ClassTransferDetail { ToClassId = 2, ToClass = targetClass };
        var req = new AdministrativeRequest
        {
            Id = 1,
            Status = RequestStatus.Submitted,
            ClassTransferDetail = transferDetail
        };
        SetupRepository(new List<AdministrativeRequest> { req });
        SetupRepository(new List<ClassAssignment>()); // 0 enrolled < 35

        var endorse = new StaffEndorseTransferDto { StaffRecommendation = "Đồng ý chuyển lớp", EffectiveDate = DateTime.UtcNow.Date.AddDays(3) };

        // Act
        var result = await _service.EndorseTransferAsync(1, 10, endorse);

        // Assert
        result.Should().NotBeNull();
        result.Success.Should().BeTrue();
        result.Code.Should().Be(SystemMessages.MSG08.Code);
        req.Status.Should().Be(RequestStatus.UnderReview);
    }

    [Fact]
    public async Task UTCID02_EndorseTransfer_Success_RejectRecommendation()
    {
        // Arrange
        var targetClass = new Class { Id = 2, ClassName = "1B", Capacity = 35 };
        var transferDetail = new ClassTransferDetail { ToClassId = 2, ToClass = targetClass };
        var req = new AdministrativeRequest
        {
            Id = 1,
            Status = RequestStatus.Submitted,
            ClassTransferDetail = transferDetail
        };
        SetupRepository(new List<AdministrativeRequest> { req });
        SetupRepository(new List<ClassAssignment>());

        var endorse = new StaffEndorseTransferDto { StaffRecommendation = "Không nên chuyển lớp", EffectiveDate = DateTime.UtcNow.Date.AddDays(3) };

        // Act
        var result = await _service.EndorseTransferAsync(1, 10, endorse);

        // Assert
        result.Should().NotBeNull();
        result.Success.Should().BeTrue();
        req.Status.Should().Be(RequestStatus.UnderReview);
    }

    [Fact]
    public async Task UTCID03_EndorseTransfer_TargetClassFull_Fails()
    {
        // Arrange
        var targetClass = new Class { Id = 2, ClassName = "1B", Capacity = 35 };
        var transferDetail = new ClassTransferDetail { ToClassId = 2, ToClass = targetClass };
        var req = new AdministrativeRequest
        {
            Id = 1,
            Status = RequestStatus.Submitted,
            ClassTransferDetail = transferDetail
        };
        SetupRepository(new List<AdministrativeRequest> { req });

        var fullAssignments = Enumerable.Range(1, 35)
            .Select(i => new ClassAssignment { ClassId = 2, IsActive = true })
            .ToList();
        SetupRepository(fullAssignments);

        var endorse = new StaffEndorseTransferDto { StaffRecommendation = "Đề xuất duyệt" };

        // Act
        var result = await _service.EndorseTransferAsync(1, 10, endorse);

        // Assert
        result.Should().NotBeNull();
        result.Success.Should().BeFalse();
        result.Code.Should().Be(SystemMessages.MSG15.Code);
    }

    [Fact]
    public async Task UTCID04_EndorseTransfer_NotFound_Fails()
    {
        // Arrange
        SetupRepository(new List<AdministrativeRequest>());
        var endorse = new StaffEndorseTransferDto { StaffRecommendation = "Đề xuất" };

        // Act
        var result = await _service.EndorseTransferAsync(999, 10, endorse);

        // Assert
        result.Should().NotBeNull();
        result.Success.Should().BeFalse();
    }

    [Fact]
    public async Task UTCID05_EndorseTransfer_AlreadyUnderReview_Fails()
    {
        // Arrange
        var req = new AdministrativeRequest
        {
            Id = 1,
            Status = RequestStatus.UnderReview,
            ClassTransferDetail = new ClassTransferDetail()
        };
        SetupRepository(new List<AdministrativeRequest> { req });
        var endorse = new StaffEndorseTransferDto { StaffRecommendation = "Đề xuất" };

        // Act
        var result = await _service.EndorseTransferAsync(1, 10, endorse);

        // Assert
        result.Should().NotBeNull();
        result.Success.Should().BeFalse();
        result.Code.Should().Be(SystemMessages.MSG09.Code);
    }

    [Fact]
    public async Task UTCID06_EndorseTransfer_RequiresAmendment_Fails()
    {
        // Arrange
        var req = new AdministrativeRequest
        {
            Id = 1,
            Status = RequestStatus.Submitted,
            RequiresAmendment = true,
            ClassTransferDetail = new ClassTransferDetail()
        };
        SetupRepository(new List<AdministrativeRequest> { req });
        var endorse = new StaffEndorseTransferDto { StaffRecommendation = "Đề xuất" };

        // Act
        var result = await _service.EndorseTransferAsync(1, 10, endorse);

        // Assert
        result.Should().NotBeNull();
        result.Success.Should().BeFalse();
        result.Code.Should().Be(SystemMessages.MSG09.Code);
    }

    #endregion

    #region Method 41: EndorseDocumentAsync (UTCID01 - UTCID05)

    [Fact]
    public async Task UTCID01_EndorseDocument_Success()
    {
        // Arrange
        var docDetail = new DocumentRequestDetail { DocumentType = "Giấy xác nhận", Purpose = "Visa" };
        var req = new AdministrativeRequest
        {
            Id = 1,
            RequestType = RequestTypes.Document,
            Status = RequestStatus.Submitted,
            DocumentRequestDetail = docDetail
        };
        SetupRepository(new List<AdministrativeRequest> { req });

        var endorse = new StaffEndorseDocumentDto
        {
            StaffEndorsement = "Hồ sơ đầy đủ hợp lệ",
            DocumentFileUrl = "/api/requests/attachment-file?path=request_attachments/sample.pdf"
        };

        // Act
        var result = await _service.EndorseDocumentAsync(1, 10, endorse);

        // Assert
        result.Should().NotBeNull();
        result.Success.Should().BeTrue();
        result.Code.Should().Be(SystemMessages.MSG08.Code);
        req.Status.Should().Be(RequestStatus.UnderReview);
        docDetail.IssuedDocumentUrl.Should().Contain("sample.pdf");
    }

    [Fact]
    public async Task UTCID02_EndorseDocument_WithUploadedFile_SetsIssuedUrl()
    {
        // Arrange
        var docDetail = new DocumentRequestDetail { DocumentType = "Giấy xác nhận", Purpose = "Visa" };
        var req = new AdministrativeRequest
        {
            Id = 1,
            RequestType = RequestTypes.Document,
            Status = RequestStatus.Submitted,
            DocumentRequestDetail = docDetail,
            Student = new Student { FullName = "Em A", StudentCode = "HS001" }
        };
        SetupRepository(new List<AdministrativeRequest> { req });

        var endorse = new StaffEndorseDocumentDto
        {
            StaffEndorsement = "Hồ sơ hợp lệ, kính trình BGH",
            DocumentFileUrl = "/api/LeaveRequests/attachment-file?path=request_attachments/sample.pdf"
        };

        // Act
        var result = await _service.EndorseDocumentAsync(1, 10, endorse);

        // Assert
        result.Should().NotBeNull();
        result.Success.Should().BeTrue();
        docDetail.IssuedDocumentUrl.Should().Contain("sample.pdf");
        docDetail.StaffEndorsement.Should().Contain("kính trình BGH");
    }

    [Fact]
    public async Task EndorseDocument_DocumentMissingFile_FailsWithMSG01()
    {
        var req = new AdministrativeRequest
        {
            Id = 1,
            RequestType = RequestTypes.Document,
            Status = RequestStatus.Submitted,
            DocumentRequestDetail = new DocumentRequestDetail { DocumentType = "Giấy xác nhận", Purpose = "Visa" }
        };
        SetupRepository(new List<AdministrativeRequest> { req });

        var result = await _service.EndorseDocumentAsync(1, 10, new StaffEndorseDocumentDto
        {
            StaffEndorsement = "Hồ sơ hợp lệ",
            DocumentFileUrl = null
        });

        result.Success.Should().BeFalse();
        result.Code.Should().Be(SystemMessages.MSG01.Code);
        req.Status.Should().Be(RequestStatus.Submitted);
    }

    [Fact]
    public async Task RQ02_EndorseTransfer_PastEffectiveDate_Fails()
    {
        var req = new AdministrativeRequest
        {
            Id = 1,
            Status = RequestStatus.Submitted,
            Student = new Student { FullName = "Em A" },
            ClassTransferDetail = new ClassTransferDetail { ToClassId = 2, ToClass = new Class { Id = 2, ClassName = "1B", Capacity = 35 } }
        };
        SetupRepository(new List<AdministrativeRequest> { req });
        SetupRepository(new List<ClassAssignment>());

        var result = await _service.EndorseTransferAsync(1, 10, new StaffEndorseTransferDto
        {
            StaffRecommendation = "Đề xuất chuyển lớp",
            EffectiveDate = DateTime.UtcNow.Date.AddDays(-2)
        });

        result.Success.Should().BeFalse();
        result.Code.Should().Be(SystemMessages.MSG01.Code);
    }

    [Fact]
    public async Task RQ03_DirectIssueDocument_FutureIssuedDate_Fails()
    {
        var req = new AdministrativeRequest
        {
            Id = 1,
            RequestType = RequestTypes.Document,
            Status = RequestStatus.Submitted,
            SubmissionDate = DateTime.UtcNow.Date,
            Student = new Student { FullName = "Em A" },
            DocumentRequestDetail = new DocumentRequestDetail { DocumentType = "Giấy xác nhận học sinh đang theo học", Purpose = "Bổ sung hồ sơ" }
        };
        SetupRepository(new List<AdministrativeRequest> { req });

        var result = await _service.DirectIssueDocumentAsync(1, 10, new StaffDirectIssueDocumentDto
        {
            IssuedDate = DateTime.UtcNow.Date.AddDays(5)
        });

        result.Success.Should().BeFalse();
        result.Code.Should().Be(SystemMessages.MSG01.Code);
    }

    [Fact]
    public async Task NewFlow_BoardReturnToStaff_SetsReturnedToStaffAndNotifiesStaff()
    {
        var req = new AdministrativeRequest
        {
            Id = 1,
            RequestNumber = "REQ-DOC-20261124-0001",
            RequestType = RequestTypes.Document,
            Status = RequestStatus.UnderReview,
            Student = new Student { FullName = "Em A" },
            DocumentRequestDetail = new DocumentRequestDetail { DocumentType = "Đơn xin chuyển trường", Purpose = "Chuyển nơi ở" }
        };
        SetupRepository(new List<AdministrativeRequest> { req });
        SetupRepository(new List<UserRole>());
        SetupRepository(new List<Notification>());

        var result = await _service.ProcessBoardDecisionAsync(1, 99, new BoardDecisionDto
        {
            ReturnToStaff = true,
            DecisionNotes = "Thiếu tệp PDF bản scan học bạ, đề nghị giáo vụ bổ sung"
        });

        result.Success.Should().BeTrue();
        req.Status.Should().Be(RequestStatus.ReturnedToStaff);
        req.SchoolBoardNotes.Should().Contain("Thiếu tệp PDF");

        // Verify flow does NOT terminate: Office Staff can re-endorse back to UnderReview
        var reEndorse = await _service.EndorseDocumentAsync(1, 10, new StaffEndorseDocumentDto
        {
            StaffEndorsement = "Đã bổ sung bản scan học bạ, kính trình lại BGH",
            DocumentFileUrl = "/api/LeaveRequests/attachment-file?path=request_attachments/fixed.pdf"
        });
        reEndorse.Success.Should().BeTrue();
        req.Status.Should().Be(RequestStatus.UnderReview);
    }

    [Fact]
    public async Task NewFlow_SubmitOtherRequest_Success()
    {
        var guardian = new Guardian
        {
            Id = 1,
            UserId = 20,
            StudentGuardians = new List<StudentGuardian> { new() { ManagesInApp = true, StudentId = 10, GuardianId = 1 } }
        };
        SetupRepository(new List<Guardian> { guardian });
        StudentRepoMock.Setup(r => r.GetByIdAsync(10, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Student { Id = 10, FullName = "Em A" });
        SetupRepository(new List<AdministrativeRequest>());
        SetupRepository(new List<DocumentRequestDetail>());
        SetupRepository(new List<UserRole>());
        SetupRepository(new List<Notification>());

        var result = await _service.SubmitOtherRequestAsync(20, new OtherRequestDto
        {
            StudentId = 10,
            Title = "Đơn xin đón muộn định kỳ",
            Content = "Gia đình làm ca muộn nên xin đón cháu lúc 17h30 thứ 2 và thứ 4."
        });

        result.Success.Should().BeTrue();
        result.Data.Should().StartWith("REQ-OTH-");
    }

    [Fact]
    public async Task UTCID03_EndorseDocument_NotFound_Fails()
    {
        // Arrange
        SetupRepository(new List<AdministrativeRequest>());
        var endorse = new StaffEndorseDocumentDto();

        // Act
        var result = await _service.EndorseDocumentAsync(999, 10, endorse);

        // Assert
        result.Should().NotBeNull();
        result.Success.Should().BeFalse();
    }

    [Fact]
    public async Task UTCID04_EndorseDocument_InvalidStatus_Fails()
    {
        // Arrange
        var req = new AdministrativeRequest
        {
            Id = 1,
            Status = RequestStatus.Approved,
            DocumentRequestDetail = new DocumentRequestDetail()
        };
        SetupRepository(new List<AdministrativeRequest> { req });
        var endorse = new StaffEndorseDocumentDto();

        // Act
        var result = await _service.EndorseDocumentAsync(1, 10, endorse);

        // Assert
        result.Should().NotBeNull();
        result.Success.Should().BeFalse();
        result.Code.Should().Be(SystemMessages.MSG09.Code);
    }

    [Fact]
    public async Task UTCID05_EndorseDocument_RequiresAmendment_Fails()
    {
        // Arrange
        var req = new AdministrativeRequest
        {
            Id = 1,
            Status = RequestStatus.Submitted,
            RequiresAmendment = true,
            DocumentRequestDetail = new DocumentRequestDetail()
        };
        SetupRepository(new List<AdministrativeRequest> { req });
        var endorse = new StaffEndorseDocumentDto();

        // Act
        var result = await _service.EndorseDocumentAsync(1, 10, endorse);

        // Assert
        result.Should().NotBeNull();
        result.Success.Should().BeFalse();
        result.Code.Should().Be(SystemMessages.MSG09.Code);
    }

    #endregion

    #region Method 42: ExecuteClassTransferAsync (UTCID01 - UTCID04)

    [Fact]
    public async Task UTCID01_ExecuteClassTransfer_Success()
    {
        // Arrange
        var fromClass = new Class { Id = 1, ClassName = "1A" };
        var toClass = new Class { Id = 2, ClassName = "1B" };
        var transferDetail = new ClassTransferDetail { FromClassId = 1, ToClassId = 2, FromClass = fromClass, ToClass = toClass, IsExecuted = false };
        var req = new AdministrativeRequest
        {
            Id = 1,
            StudentId = 10,
            SchoolBoardApprovedAt = DateTime.UtcNow,
            ClassTransferDetail = transferDetail
        };
        SetupRepository(new List<AdministrativeRequest> { req });

        var oldAssignment = new ClassAssignment { Id = 100, StudentId = 10, ClassId = 1, IsActive = true };
        var assignments = new List<ClassAssignment> { oldAssignment };
        SetupRepository(assignments);

        // Act
        var result = await _service.ExecuteClassTransferAsync(1, 10);

        // Assert
        result.Should().NotBeNull();
        result.Success.Should().BeTrue();
        result.Code.Should().Be(SystemMessages.MSG35.Code);
        oldAssignment.IsActive.Should().BeFalse();
        transferDetail.IsExecuted.Should().BeTrue();
        assignments.Should().Contain(ca => ca.ClassId == 2 && ca.IsActive);
    }

    [Fact]
    public async Task UTCID02_ExecuteClassTransfer_NotFound_Fails()
    {
        // Arrange
        SetupRepository(new List<AdministrativeRequest>());

        // Act
        var result = await _service.ExecuteClassTransferAsync(999, 10);

        // Assert
        result.Should().NotBeNull();
        result.Success.Should().BeFalse();
    }

    [Fact]
    public async Task UTCID03_ExecuteClassTransfer_NotApprovedByBoard_Fails()
    {
        // Arrange
        var transferDetail = new ClassTransferDetail { FromClassId = 1, ToClassId = 2, IsExecuted = false };
        var req = new AdministrativeRequest
        {
            Id = 1,
            StudentId = 10,
            SchoolBoardApprovedAt = null, // Not yet approved
            ClassTransferDetail = transferDetail
        };
        SetupRepository(new List<AdministrativeRequest> { req });

        // Act
        var result = await _service.ExecuteClassTransferAsync(1, 10);

        // Assert
        result.Should().NotBeNull();
        result.Success.Should().BeFalse();
        result.Code.Should().Be(SystemMessages.MSG09.Code);
    }

    [Fact]
    public async Task UTCID04_ExecuteClassTransfer_AlreadyExecuted_Fails()
    {
        // Arrange
        var transferDetail = new ClassTransferDetail { FromClassId = 1, ToClassId = 2, IsExecuted = true };
        var req = new AdministrativeRequest
        {
            Id = 1,
            StudentId = 10,
            SchoolBoardApprovedAt = DateTime.UtcNow,
            ClassTransferDetail = transferDetail
        };
        SetupRepository(new List<AdministrativeRequest> { req });

        // Act
        var result = await _service.ExecuteClassTransferAsync(1, 10);

        // Assert
        result.Should().NotBeNull();
        result.Success.Should().BeFalse();
        result.Code.Should().Be(SystemMessages.MSG09.Code);
    }

    #endregion

    #region Method 43: GetSchoolBoardRequestsAsync (UTCID01 - UTCID02)

    [Fact]
    public async Task UTCID01_GetSchoolBoardRequests_All_ReturnsList()
    {
        // Arrange
        var requests = new List<AdministrativeRequest>
        {
            new() { Id = 1, Status = RequestStatus.UnderReview, RequestType = RequestTypes.ClassTransfer },
            new() { Id = 2, Status = RequestStatus.UnderReview, RequestType = RequestTypes.Document }
        };
        SetupRepository(requests);

        // Act
        var result = await _service.GetSchoolBoardRequestsAsync();

        // Assert
        result.Should().NotBeNull();
        result.Success.Should().BeTrue();
        result.Data.Should().HaveCount(2);
    }

    [Fact]
    public async Task UTCID02_GetSchoolBoardRequests_FilterByType_ReturnsFiltered()
    {
        // Arrange
        var requests = new List<AdministrativeRequest>
        {
            new() { Id = 1, Status = RequestStatus.UnderReview, RequestType = RequestTypes.ClassTransfer },
            new() { Id = 2, Status = RequestStatus.UnderReview, RequestType = RequestTypes.Document }
        };
        SetupRepository(requests);

        // Act
        var result = await _service.GetSchoolBoardRequestsAsync(RequestTypes.ClassTransfer);

        // Assert
        result.Should().NotBeNull();
        result.Success.Should().BeTrue();
        result.Data.Should().HaveCount(1);
    }

    [Fact]
    public async Task UTCID03_GetSchoolBoardRequests_FilterByStatusApproved_ReturnsApproved()
    {
        // Arrange
        var requests = new List<AdministrativeRequest>
        {
            new() { Id = 1, Status = RequestStatus.UnderReview, RequestType = RequestTypes.ClassTransfer },
            new() { Id = 2, Status = RequestStatus.Approved, RequestType = RequestTypes.Document, SchoolBoardApprovedAt = DateTime.UtcNow }
        };
        SetupRepository(requests);

        // Act
        var result = await _service.GetSchoolBoardRequestsAsync(null, "Approved");

        // Assert
        result.Should().NotBeNull();
        result.Success.Should().BeTrue();
        result.Data.Should().HaveCount(1);
        result.Data![0].Id.Should().Be(2);
    }

    [Fact]
    public async Task UTCID04_GetSchoolBoardRequests_FilterByStatusRejected_ReturnsRejected()
    {
        // Arrange
        var requests = new List<AdministrativeRequest>
        {
            new() { Id = 1, Status = RequestStatus.UnderReview, RequestType = RequestTypes.ClassTransfer },
            new() { Id = 2, Status = RequestStatus.Rejected, RequestType = RequestTypes.Document, SchoolBoardNotes = "Rejected reason" }
        };
        SetupRepository(requests);

        // Act
        var result = await _service.GetSchoolBoardRequestsAsync(null, "Rejected");

        // Assert
        result.Should().NotBeNull();
        result.Success.Should().BeTrue();
        result.Data.Should().HaveCount(1);
        result.Data![0].Id.Should().Be(2);
    }

    #endregion

    #region Method 44: ProcessBoardDecisionAsync (UTCID01 - UTCID06)

    [Fact]
    public async Task UTCID01_ProcessBoardDecision_ApproveClassTransfer_Success()
    {
        // Arrange
        var req = new AdministrativeRequest
        {
            Id = 1,
            RequestType = RequestTypes.ClassTransfer,
            Status = RequestStatus.UnderReview
        };
        SetupRepository(new List<AdministrativeRequest> { req });

        var decision = new BoardDecisionDto { IsApproved = true, DecisionNotes = "Đồng ý chuyển lớp" };

        // Act
        var result = await _service.ProcessBoardDecisionAsync(1, 5, decision);

        // Assert
        result.Should().NotBeNull();
        result.Success.Should().BeTrue();
        result.Code.Should().Be(SystemMessages.MSG31.Code);
        req.Status.Should().Be(RequestStatus.Approved);
        req.SchoolBoardApprovedAt.Should().NotBeNull();
    }

    [Fact]
    public async Task UTCID02_ProcessBoardDecision_Reject_Success()
    {
        // Arrange
        var req = new AdministrativeRequest
        {
            Id = 1,
            RequestType = RequestTypes.ClassTransfer,
            Status = RequestStatus.UnderReview
        };
        SetupRepository(new List<AdministrativeRequest> { req });

        var decision = new BoardDecisionDto { IsApproved = false, DecisionNotes = "Lớp đích đã đủ sĩ số" };

        // Act
        var result = await _service.ProcessBoardDecisionAsync(1, 5, decision);

        // Assert
        result.Should().NotBeNull();
        result.Success.Should().BeTrue();
        result.Code.Should().Be(SystemMessages.MSG32.Code);
        req.Status.Should().Be(RequestStatus.Rejected);
    }

    [Fact]
    public async Task UTCID03_ProcessBoardDecision_ApproveDocument_IssuesCertificate()
    {
        // Arrange
        var docDetail = new DocumentRequestDetail { DocumentType = "Giấy xác nhận" };
        var req = new AdministrativeRequest
        {
            Id = 1,
            RequestType = RequestTypes.Document,
            Status = RequestStatus.UnderReview,
            DocumentRequestDetail = docDetail
        };
        SetupRepository(new List<AdministrativeRequest> { req });

        var decision = new BoardDecisionDto
        {
            IsApproved = true,
            DecisionNotes = "Đã duyệt và ký số",
            SignedDocumentUrl = "/api/requests/attachment-file?path=request_attachments/signed.pdf"
        };

        // Act
        var result = await _service.ProcessBoardDecisionAsync(1, 5, decision);

        // Assert
        result.Should().NotBeNull();
        result.Success.Should().BeTrue();
        req.Status.Should().Be(RequestStatus.Completed);
        docDetail.CertificateNumber.Should().StartWith("SAWP-");
        docDetail.IssuedDocumentUrl.Should().Be("/api/requests/attachment-file?path=request_attachments/signed.pdf");
    }

    [Fact]
    public async Task StrictFiles_DocumentEndorse_WithoutFile_Fails()
    {
        var req = new AdministrativeRequest
        {
            Id = 1,
            RequestType = RequestTypes.Document,
            Status = RequestStatus.Submitted,
            DocumentRequestDetail = new DocumentRequestDetail { DocumentType = "Giấy xác nhận" }
        };
        SetupRepository(new List<AdministrativeRequest> { req });

        var result = await _service.EndorseDocumentAsync(1, 10, new StaffEndorseDocumentDto
        {
            StaffEndorsement = "Hồ sơ đầy đủ, kính trình BGH",
            DocumentFileUrl = null
        });

        result.Success.Should().BeFalse();
        req.Status.Should().Be(RequestStatus.Submitted);
    }

    [Fact]
    public async Task StrictFiles_OtherEndorse_WithoutFile_Succeeds()
    {
        var req = new AdministrativeRequest
        {
            Id = 1,
            RequestNumber = "REQ-OTH-20261125-0001",
            RequestType = RequestTypes.Other,
            Status = RequestStatus.Submitted,
            Student = new Student { FullName = "Em A" },
            DocumentRequestDetail = new DocumentRequestDetail { DocumentType = "Đơn kiến nghị khác" }
        };
        SetupRepository(new List<AdministrativeRequest> { req });
        SetupRepository(new List<UserRole>());
        SetupRepository(new List<Notification>());

        var result = await _service.EndorseDocumentAsync(1, 10, new StaffEndorseDocumentDto
        {
            StaffEndorsement = "Đã kiểm tra kiến nghị của phụ huynh, kính trình BGH xem xét",
            DocumentFileUrl = null
        });

        result.Success.Should().BeTrue();
        req.Status.Should().Be(RequestStatus.UnderReview);
        req.DocumentRequestDetail.IssuedDocumentUrl.Should().BeNull();
    }

    [Fact]
    public async Task StrictFiles_DocumentDirectIssue_WithoutFile_Fails()
    {
        var req = new AdministrativeRequest
        {
            Id = 1,
            RequestType = RequestTypes.Document,
            Status = RequestStatus.Submitted,
            SubmissionDate = DateTime.UtcNow.Date,
            Student = new Student { FullName = "Em A" },
            DocumentRequestDetail = new DocumentRequestDetail { DocumentType = "Giấy xác nhận" }
        };
        SetupRepository(new List<AdministrativeRequest> { req });

        var result = await _service.DirectIssueDocumentAsync(1, 10, new StaffDirectIssueDocumentDto
        {
            StaffNotes = "Phát hành trực tiếp",
            DocumentFileUrl = ""
        });

        result.Success.Should().BeFalse();
        req.Status.Should().Be(RequestStatus.Submitted);
    }

    [Fact]
    public async Task StrictFiles_OtherDirectIssue_WithoutFile_SucceedsWithoutDummyUrl()
    {
        var req = new AdministrativeRequest
        {
            Id = 1,
            RequestNumber = "REQ-OTH-20261125-0002",
            RequestType = RequestTypes.Other,
            Status = RequestStatus.Submitted,
            SubmissionDate = DateTime.UtcNow.Date,
            StudentId = 1,
            RequesterUserId = 20,
            Student = new Student { Id = 1, FullName = "Em A" },
            DocumentRequestDetail = new DocumentRequestDetail { DocumentType = "Đơn xin đổi món ăn nhẹ" }
        };
        SetupRepository(new List<AdministrativeRequest> { req });
        SetupRepository(new List<StudentGuardian>());
        SetupRepository(new List<Notification>());

        var result = await _service.DirectIssueDocumentAsync(1, 10, new StaffDirectIssueDocumentDto
        {
            StaffNotes = "Nhà bếp đã ghi nhận điều chỉnh thực đơn cho bé",
            DocumentFileUrl = null
        });

        result.Success.Should().BeTrue();
        req.Status.Should().Be(RequestStatus.Completed);
        req.DocumentRequestDetail.IssuedDocumentUrl.Should().BeNull();
    }

    [Fact]
    public async Task StrictFiles_BoardApproveDocument_WithoutSignedFile_Fails()
    {
        var req = new AdministrativeRequest
        {
            Id = 1,
            RequestType = RequestTypes.Document,
            Status = RequestStatus.UnderReview,
            DocumentRequestDetail = new DocumentRequestDetail
            {
                DocumentType = "Giấy xác nhận",
                IssuedDocumentUrl = "/api/requests/attachment-file?path=request_attachments/staff_draft.pdf"
            }
        };
        SetupRepository(new List<AdministrativeRequest> { req });

        var result = await _service.ProcessBoardDecisionAsync(1, 5, new BoardDecisionDto
        {
            IsApproved = true,
            DecisionNotes = "Đồng ý duyệt",
            SignedDocumentUrl = null
        });

        result.Success.Should().BeFalse();
        req.Status.Should().Be(RequestStatus.UnderReview);
    }

    [Fact]
    public async Task StrictFiles_BoardApproveOther_WithoutSignedFile_Succeeds()
    {
        var req = new AdministrativeRequest
        {
            Id = 1,
            RequestType = RequestTypes.Other,
            Status = RequestStatus.UnderReview,
            DocumentRequestDetail = new DocumentRequestDetail
            {
                DocumentType = "Kiến nghị đưa đón"
            }
        };
        SetupRepository(new List<AdministrativeRequest> { req });

        var result = await _service.ProcessBoardDecisionAsync(1, 5, new BoardDecisionDto
        {
            IsApproved = true,
            DecisionNotes = "Đồng ý giải quyết theo đề xuất của giáo vụ",
            SignedDocumentUrl = null
        });

        result.Success.Should().BeTrue();
        req.Status.Should().Be(RequestStatus.Completed);
        req.DocumentRequestDetail.IssuedDocumentUrl.Should().BeNull();
    }

    [Fact]
    public async Task UTCID04_ProcessBoardDecision_NotFound_Fails()
    {
        // Arrange
        SetupRepository(new List<AdministrativeRequest>());
        var decision = new BoardDecisionDto { IsApproved = true };

        // Act
        var result = await _service.ProcessBoardDecisionAsync(999, 5, decision);

        // Assert
        result.Should().NotBeNull();
        result.Success.Should().BeFalse();
    }

    [Fact]
    public async Task UTCID05_ProcessBoardDecision_InvalidStatus_Fails()
    {
        // Arrange
        var req = new AdministrativeRequest
        {
            Id = 1,
            Status = RequestStatus.Submitted // Not UnderReview
        };
        SetupRepository(new List<AdministrativeRequest> { req });
        var decision = new BoardDecisionDto { IsApproved = true };

        // Act
        var result = await _service.ProcessBoardDecisionAsync(1, 5, decision);

        // Assert
        result.Should().NotBeNull();
        result.Success.Should().BeFalse();
        result.Code.Should().Be(SystemMessages.MSG09.Code);
    }

    [Fact]
    public async Task UTCID06_ProcessBoardDecision_RejectWithoutNotes_Fails()
    {
        // Arrange
        var req = new AdministrativeRequest
        {
            Id = 1,
            Status = RequestStatus.UnderReview
        };
        SetupRepository(new List<AdministrativeRequest> { req });
        var decision = new BoardDecisionDto { IsApproved = false, DecisionNotes = "" };

        // Act
        var result = await _service.ProcessBoardDecisionAsync(1, 5, decision);

        // Assert
        result.Should().NotBeNull();
        result.Success.Should().BeFalse();
        result.Code.Should().Be(SystemMessages.MSG01.Code);
    }

    #endregion

    #region Bug Fix Tests (BUG1 - BUG9)

    [Fact]
    public async Task CancelRequest_WhenSubmitted_Succeeds()
    {
        // Arrange
        var req = new AdministrativeRequest
        {
            Id = 10,
            RequestNumber = "REQ-001",
            RequesterUserId = 20,
            Status = RequestStatus.Submitted
        };
        SetupRepository(new List<AdministrativeRequest> { req });
        SetupRepository(new List<UserRole>());

        // Act
        var result = await _service.CancelRequestAsync(10, 20);

        // Assert
        result.Should().NotBeNull();
        result.Success.Should().BeTrue();
        req.Status.Should().Be(RequestStatus.Cancelled);
    }

    [Fact]
    public async Task CancelRequest_WhenUnderReview_FailsWithMSG34()
    {
        // Arrange
        var req = new AdministrativeRequest
        {
            Id = 10,
            RequestNumber = "REQ-001",
            RequesterUserId = 20,
            Status = RequestStatus.UnderReview
        };
        SetupRepository(new List<AdministrativeRequest> { req });
        SetupRepository(new List<UserRole>());

        // Act
        var result = await _service.CancelRequestAsync(10, 20);

        // Assert
        result.Should().NotBeNull();
        result.Success.Should().BeFalse();
        result.Code.Should().Be(SystemMessages.MSG34.Code);
    }

    [Fact]
    public async Task StaffRejectRequest_WhenSubmitted_SucceedsWithMSG32()
    {
        // Arrange
        var req = new AdministrativeRequest
        {
            Id = 11,
            RequestNumber = "REQ-002",
            Status = RequestStatus.Submitted
        };
        SetupRepository(new List<AdministrativeRequest> { req });

        // Act
        var result = await _service.StaffRejectRequestAsync(11, 5, new StaffRejectDto { Reason = "Thiếu giấy tờ công chứng" });

        // Assert
        result.Should().NotBeNull();
        result.Success.Should().BeTrue();
        result.Code.Should().Be(SystemMessages.MSG32.Code);
        req.Status.Should().Be(RequestStatus.Rejected);
        req.ReviewerNotes.Should().Be("Thiếu giấy tờ công chứng");
    }

    [Fact]
    public async Task DirectIssueDocument_SucceedsWithMSG36()
    {
        // Arrange
        var doc = new DocumentRequestDetail { Id = 1, DocumentType = "Giấy xác nhận học sinh" };
        var req = new AdministrativeRequest
        {
            Id = 12,
            RequestNumber = "REQ-003",
            RequestType = RequestTypes.Document,
            Status = RequestStatus.Submitted,
            DocumentRequestDetail = doc
        };
        SetupRepository(new List<AdministrativeRequest> { req });

        // Act
        var result = await _service.DirectIssueDocumentAsync(12, 5, new StaffDirectIssueDocumentDto
        {
            CertificateNumber = "SAWP-2026-DIRECT-01",
            DocumentFileUrl = "/api/requests/attachment-file?path=request_attachments/issued.pdf"
        });

        // Assert
        result.Should().NotBeNull();
        result.Success.Should().BeTrue();
        result.Code.Should().Be(SystemMessages.MSG36.Code);
        req.Status.Should().Be(RequestStatus.Completed);
        doc.CertificateNumber.Should().Be("SAWP-2026-DIRECT-01");
        doc.IssuedDocumentUrl.Should().Contain("issued.pdf");
        doc.IsPaperCopyRequested.Should().BeFalse();
    }

    [Fact]
    public async Task DirectIssueDocument_DocumentMissingFile_FailsWithMSG01()
    {
        var req = new AdministrativeRequest
        {
            Id = 13,
            RequestNumber = "REQ-003B",
            RequestType = RequestTypes.Document,
            Status = RequestStatus.Submitted,
            DocumentRequestDetail = new DocumentRequestDetail { Id = 2, DocumentType = "Giấy xác nhận học sinh" }
        };
        SetupRepository(new List<AdministrativeRequest> { req });

        var result = await _service.DirectIssueDocumentAsync(13, 5, new StaffDirectIssueDocumentDto
        {
            CertificateNumber = "SAWP-2026-DIRECT-02",
            DocumentFileUrl = null
        });

        result.Success.Should().BeFalse();
        result.Code.Should().Be(SystemMessages.MSG01.Code);
        req.Status.Should().Be(RequestStatus.Submitted);
    }

    [Fact]
    public async Task DirectIssueDocument_DocumentMissingCertificateNumber_FailsWithMSG01()
    {
        var req = new AdministrativeRequest
        {
            Id = 14,
            RequestNumber = "REQ-003C",
            RequestType = RequestTypes.Document,
            Status = RequestStatus.Submitted,
            DocumentRequestDetail = new DocumentRequestDetail { Id = 3, DocumentType = "Giấy xác nhận học sinh" }
        };
        SetupRepository(new List<AdministrativeRequest> { req });

        var result = await _service.DirectIssueDocumentAsync(14, 5, new StaffDirectIssueDocumentDto
        {
            CertificateNumber = "",
            DocumentFileUrl = "/api/requests/attachment-file?path=request_attachments/issued.pdf"
        });

        result.Success.Should().BeFalse();
        result.Code.Should().Be(SystemMessages.MSG01.Code);
        req.Status.Should().Be(RequestStatus.Submitted);
    }

    [Fact]
    public async Task ExecuteClassTransfer_DeactivatesAllActiveAssignments_AndCompletes()
    {
        // Arrange
        var targetClass = new Class { Id = 2, ClassName = "1B", Grade = 1, Capacity = 35 };
        var fromClass = new Class { Id = 1, ClassName = "1A", Grade = 1 };
        SetupRepository(new List<Class> { fromClass, targetClass });

        var transferDetail = new ClassTransferDetail
        {
            FromClassId = 1,
            ToClassId = 2,
            FromClass = fromClass,
            ToClass = targetClass,
            IsExecuted = false
        };

        var req = new AdministrativeRequest
        {
            Id = 15,
            RequestNumber = "REQ-004",
            StudentId = 100,
            RequestType = RequestTypes.ClassTransfer,
            Status = RequestStatus.Approved,
            SchoolBoardApprovedAt = DateTime.UtcNow,
            ClassTransferDetail = transferDetail
        };
        SetupRepository(new List<AdministrativeRequest> { req });

        // Two old active assignments (simulating duplicate active bug)
        var old1 = new ClassAssignment { Id = 1, StudentId = 100, ClassId = 1, IsActive = true };
        var old2 = new ClassAssignment { Id = 2, StudentId = 100, ClassId = 1, IsActive = true };
        var assignments = new List<ClassAssignment> { old1, old2 };
        SetupRepository(assignments);

        // Act
        var result = await _service.ExecuteClassTransferAsync(15, 5);

        // Assert
        result.Should().NotBeNull();
        result.Success.Should().BeTrue();
        result.Code.Should().Be(SystemMessages.MSG35.Code);
        req.Status.Should().Be(RequestStatus.Completed);
        old1.IsActive.Should().BeFalse();
        old2.IsActive.Should().BeFalse();
        assignments.Should().Contain(a => a.StudentId == 100 && a.ClassId == 2 && a.IsActive);
        assignments.Count(a => a.StudentId == 100 && a.IsActive).Should().Be(1);
    }

    [Fact]
    public async Task SubmitClassTransfer_DuplicatePendingTransfer_FailsWithMSG09()
    {
        // Arrange
        var guardian = new Guardian
        {
            Id = 1,
            UserId = 20,
            StudentGuardians = new List<StudentGuardian> { new() { ManagesInApp = true, StudentId = 10, GuardianId = 1 } }
        };
        SetupRepository(new List<Guardian> { guardian });
        StudentRepoMock.Setup(r => r.GetByIdAsync(10, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Student { Id = 10, FullName = "Em A" });

        var currentClass = new Class { Id = 1, ClassName = "1A", Grade = 1 };
        var targetClass = new Class { Id = 2, ClassName = "1B", Grade = 1, Capacity = 35 };
        SetupRepository(new List<Class> { currentClass, targetClass });
        SetupRepository(new List<ClassAssignment> { new() { StudentId = 10, ClassId = 1, Class = currentClass, IsActive = true } });

        // Existing pending transfer
        var existingReq = new AdministrativeRequest
        {
            Id = 99,
            StudentId = 10,
            RequestType = RequestTypes.ClassTransfer,
            Status = RequestStatus.Submitted
        };
        SetupRepository(new List<AdministrativeRequest> { existingReq });

        var request = new ClassTransferRequestDto { StudentId = 10, TargetClassId = 2, TransferReason = "Lý do mới" };

        // Act
        var result = await _service.SubmitClassTransferRequestAsync(20, request);

        // Assert
        result.Should().NotBeNull();
        result.Success.Should().BeFalse();
        result.Code.Should().Be(SystemMessages.MSG09.Code);
    }

    [Theory]
    [InlineData(-5)]
    [InlineData(1000000)]
    public async Task SubmitDocumentRequest_IgnoresLegacyCopiesInput_AndSavesSingleCopy(int legacyCopies)
    {
        // Arrange
        var guardian = new Guardian
        {
            Id = 1,
            UserId = 20,
            StudentGuardians = new List<StudentGuardian> { new() { ManagesInApp = true, StudentId = 10, GuardianId = 1 } }
        };
        SetupRepository(new List<Guardian> { guardian });
        StudentRepoMock.Setup(r => r.GetByIdAsync(10, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Student { Id = 10, FullName = "Em A" });

        var docDetails = new List<DocumentRequestDetail>();
        SetupRepository(docDetails);

        var request = new DocumentIssuanceRequestDto
        {
            StudentId = 10,
            DocumentType = "Giấy xác nhận",
            Purpose = "Mục đích hợp lệ",
            NumberOfCopies = legacyCopies
        };

        // Act
        var result = await _service.SubmitDocumentRequestAsync(20, request);

        // Assert
        result.Should().NotBeNull();
        result.Success.Should().BeTrue();
        docDetails.Should().ContainSingle();
        docDetails[0].NumberOfCopies.Should().Be(1);
        docDetails[0].IsPaperCopyRequested.Should().BeFalse();
    }

    [Fact]
    public async Task MultiRoundReturnAndResubmit_PreservesAllHistoryEntries()
    {
        var auditLogs = new List<AuditLog>();
        SetupRepository(auditLogs);

        var guardian = new Guardian
        {
            Id = 1,
            UserId = 20,
            StudentGuardians = new List<StudentGuardian> { new() { ManagesInApp = true, StudentId = 10, GuardianId = 1 } }
        };
        SetupRepository(new List<Guardian> { guardian });
        StudentRepoMock.Setup(r => r.GetByIdAsync(10, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Student { Id = 10, FullName = "Em A" });

        var requests = new List<AdministrativeRequest>();
        SetupRepository(requests);
        SetupRepository(new List<DocumentRequestDetail>());

        var realAuditService = new AuditService(UnitOfWorkMock.Object);
        var clockMock = new Mock<ISchoolClock>();
        clockMock.Setup(c => c.Now).Returns(new DateTime(2026, 11, 25, 1, 30, 0));
        clockMock.Setup(c => c.Today).Returns(new DateTime(2026, 11, 25));
        clockMock.Setup(c => c.ToSchoolTime(It.IsAny<DateTime>())).Returns((DateTime dt) => dt.AddHours(7));

        var engine = new RequestWorkflowEngine(UnitOfWorkMock.Object, realAuditService, clockMock.Object);

        // 1. Parent submits
        var submit = await engine.SubmitDocumentRequestAsync(20, new DocumentIssuanceRequestDto
        {
            StudentId = 10,
            DocumentType = "Giấy xác nhận học sinh đang theo học",
            NumberOfCopies = 1,
            Purpose = "Bổ sung hồ sơ gia đình"
        });
        submit.Success.Should().BeTrue();
        var req = requests.Single();
        var allDetails = await UnitOfWorkMock.Object.Repository<DocumentRequestDetail>().GetAllAsync();
        req.DocumentRequestDetail = allDetails.Single();

        // 2. Staff endorses (round 1)
        var endorse1 = await engine.EndorseDocumentAsync(req.Id, 10, new StaffEndorseDocumentDto
        {
            StaffEndorsement = "Trình BGH lần 1",
            DocumentFileUrl = "/api/requests/attachment-file?path=request_attachments/v1.pdf"
        });
        endorse1.Success.Should().BeTrue();

        // 3. Board returns (round 1)
        var ret1 = await engine.ProcessBoardDecisionAsync(req.Id, 99, new BoardDecisionDto
        {
            ReturnToStaff = true,
            DecisionNotes = "Thiếu dấu đỏ ở trang 1, trình lại"
        });
        ret1.Success.Should().BeTrue();

        // 4. Staff re-endorses (round 2)
        var endorse2 = await engine.EndorseDocumentAsync(req.Id, 10, new StaffEndorseDocumentDto
        {
            StaffEndorsement = "Đã sửa trang 1, trình lại lần 2",
            DocumentFileUrl = "/api/requests/attachment-file?path=request_attachments/v2.pdf"
        });
        endorse2.Success.Should().BeTrue();

        // 5. Board returns again (round 2)
        var ret2 = await engine.ProcessBoardDecisionAsync(req.Id, 99, new BoardDecisionDto
        {
            ReturnToStaff = true,
            DecisionNotes = "Cần ghi rõ năm học 2026-2027"
        });
        ret2.Success.Should().BeTrue();

        // 6. Staff re-endorses (round 3)
        var endorse3 = await engine.EndorseDocumentAsync(req.Id, 10, new StaffEndorseDocumentDto
        {
            StaffEndorsement = "Đã bổ sung năm học 2026-2027, trình lại lần 3",
            DocumentFileUrl = "/api/requests/attachment-file?path=request_attachments/v3.pdf"
        });
        endorse3.Success.Should().BeTrue();

        // 7. Board approves
        var approve = await engine.ProcessBoardDecisionAsync(req.Id, 99, new BoardDecisionDto
        {
            IsApproved = true,
            DecisionNotes = "Đồng ý ký duyệt chính thức",
            SignedDocumentUrl = "/api/requests/attachment-file?path=request_attachments/signed.pdf"
        });
        approve.Success.Should().BeTrue();

        // Act: Fetch history
        var historyRes = await engine.GetRequestHistoryAsync(req.Id, 20);
        historyRes.Success.Should().BeTrue();
        historyRes.Data.Should().HaveCount(7);
        historyRes.Data![0].Action.Should().Be("Nộp yêu cầu");
        historyRes.Data[1].Action.Should().Be("Giáo vụ thẩm định & chuyển tiếp");
        historyRes.Data[1].Description.Should().Contain("Trình BGH lần 1");
        historyRes.Data[2].Action.Should().Be("Ban Giám Hiệu yêu cầu Giáo vụ trình lại");
        historyRes.Data[2].Description.Should().Contain("Thiếu dấu đỏ");
        historyRes.Data[3].Action.Should().Be("Giáo vụ chỉnh sửa & trình lại BGH");
        historyRes.Data[3].Description.Should().Contain("Đã sửa trang 1");
        historyRes.Data[4].Action.Should().Be("Ban Giám Hiệu yêu cầu Giáo vụ trình lại");
        historyRes.Data[4].Description.Should().Contain("năm học 2026-2027");
        historyRes.Data[5].Action.Should().Be("Giáo vụ chỉnh sửa & trình lại BGH");
        historyRes.Data[5].Description.Should().Contain("trình lại lần 3");
        historyRes.Data[6].Action.Should().Be("Ban Giám Hiệu phê duyệt");
        historyRes.Data.All(h => h.Timestamp.Kind == DateTimeKind.Utc).Should().BeTrue();
    }

    [Fact]
    public async Task SchoolClock_AfterMidnightVietnamTime_UsesLocalDateInRequestNumberAndUtcKind()
    {
        var guardian = new Guardian
        {
            Id = 1,
            UserId = 20,
            StudentGuardians = new List<StudentGuardian> { new() { ManagesInApp = true, StudentId = 10, GuardianId = 1 } }
        };
        SetupRepository(new List<Guardian> { guardian });
        StudentRepoMock.Setup(r => r.GetByIdAsync(10, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Student { Id = 10, FullName = "Em A" });

        var requests = new List<AdministrativeRequest>();
        SetupRepository(requests);
        SetupRepository(new List<DocumentRequestDetail>());

        var clockMock = new Mock<ISchoolClock>();
        // 01:30 AM on 25/11/2026 in Vietnam (+07:00)
        clockMock.Setup(c => c.Now).Returns(new DateTime(2026, 11, 25, 1, 30, 0));
        clockMock.Setup(c => c.Today).Returns(new DateTime(2026, 11, 25));

        var engine = new RequestWorkflowEngine(UnitOfWorkMock.Object, AuditServiceMock.Object, clockMock.Object);

        var submit = await engine.SubmitDocumentRequestAsync(20, new DocumentIssuanceRequestDto
        {
            StudentId = 10,
            DocumentType = "Giấy xác nhận học sinh đang theo học",
            NumberOfCopies = 1,
            Purpose = "Nộp hồ sơ đầu ngày 25"
        });

        submit.Success.Should().BeTrue();
        submit.Data.Should().StartWith("REQ-DOC-20261125-");

        // Simulate SQL Server Unspecified DateTimeKind on read-back
        requests[0].SubmissionDate = new DateTime(2026, 11, 24, 18, 30, 0, DateTimeKind.Unspecified);
        var list = await engine.GetMyRequestsAsync(20, 10);
        list.Success.Should().BeTrue();
        list.Data.Should().HaveCount(1);
        list.Data![0].SubmissionDate.Kind.Should().Be(DateTimeKind.Utc);
    }

    [Fact]
    public async Task RQ07_SubmitOtherRequest_WithHtmlOrScript_FailsWithMSG01()
    {
        var result = await _service.SubmitOtherRequestAsync(20, new OtherRequestDto
        {
            StudentId = 10,
            Title = "<b>Tieu de hop le</b>",
            Content = "<script>alert(1)</script> noi dung"
        });

        result.Success.Should().BeFalse();
        result.Code.Should().Be(SystemMessages.MSG01.Code);
    }

    [Fact]
    public async Task RQ08_SubmitClassTransfer_WithoutEffectiveDate_LeavesEffectiveDateNull()
    {
        var guardian = new Guardian
        {
            Id = 1,
            UserId = 20,
            StudentGuardians = new List<StudentGuardian> { new() { ManagesInApp = true, StudentId = 10, GuardianId = 1 } }
        };
        SetupRepository(new List<Guardian> { guardian });
        StudentRepoMock.Setup(r => r.GetByIdAsync(10, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Student { Id = 10, FullName = "Em A" });

        var currentClass = new Class { Id = 1, ClassName = "1A", Grade = 1 };
        var targetClass = new Class { Id = 2, ClassName = "1B", Grade = 1, Capacity = 35 };
        SetupRepository(new List<Class> { currentClass, targetClass });
        SetupRepository(new List<ClassAssignment> { new() { StudentId = 10, ClassId = 1, Class = currentClass, IsActive = true } });

        var details = new List<ClassTransferDetail>();
        SetupRepository(details);

        var result = await _service.SubmitClassTransferRequestAsync(20, new ClassTransferRequestDto
        {
            StudentId = 10,
            TargetClassId = 2,
            TransferReason = "Xin chuyển lớp gần bạn thân"
        });

        result.Success.Should().BeTrue();
        details.Should().HaveCount(1);
        details[0].EffectiveDate.Should().BeNull();
    }

    [Fact]
    public async Task BUG17_ExecuteClassTransfer_BeforeEffectiveDate_FailsWithMSG09()
    {
        var futureDate = DateTime.UtcNow.Date.AddDays(5);
        var fromClass = new Class { Id = 1, ClassName = "1A", Grade = 1 };
        var toClass = new Class { Id = 2, ClassName = "1B", Grade = 1, Capacity = 35 };
        var detail = new ClassTransferDetail
        {
            FromClassId = 1,
            ToClassId = 2,
            FromClass = fromClass,
            ToClass = toClass,
            EffectiveDate = futureDate,
            IsExecuted = false
        };
        var req = new AdministrativeRequest
        {
            Id = 99,
            StudentId = 10,
            SchoolBoardApprovedAt = DateTime.UtcNow,
            Status = RequestStatus.Approved,
            ClassTransferDetail = detail
        };
        SetupRepository(new List<AdministrativeRequest> { req });
        SetupRepository(new List<ClassAssignment> { new() { Id = 1, StudentId = 10, ClassId = 1, IsActive = true } });

        var result = await _service.ExecuteClassTransferAsync(99, 5);

        result.Success.Should().BeFalse();
        result.Code.Should().Be(SystemMessages.MSG09.Code);
        detail.IsExecuted.Should().BeFalse();
        req.Status.Should().Be(RequestStatus.Approved);
    }

    [Fact]
    public async Task BUG_REQ_01_04_AmendmentSetsNeedMoreInfo_ResubmitRestoresSubmitted_AndRejectClearsFlag()
    {
        var stu = new Student { Id = 10, FullName = "Em A" };
        var req = new AdministrativeRequest
        {
            Id = 50,
            RequestNumber = "REQ-OTH-1",
            RequesterUserId = 20,
            StudentId = 10,
            Student = stu,
            RequestType = RequestTypes.Other,
            Status = RequestStatus.Submitted,
            DocumentRequestDetail = new DocumentRequestDetail { DocumentType = "Đề xuất", Purpose = "Nội dung ban đầu" }
        };
        SetupRepository(new List<AdministrativeRequest> { req });
        SetupRepository(new List<StudentGuardian>());
        SetupRepository(new List<UserRole>());
        SetupRepository(new List<Notification>());

        var amend = await _service.RequestAmendmentAsync(50, 10, new StaffAmendmentDto { AmendmentNotes = "Vui lòng ghi rõ hơn" });
        amend.Success.Should().BeTrue();
        req.Status.Should().Be(RequestStatus.NeedMoreInfo);
        req.RequiresAmendment.Should().BeTrue();

        var resubmit = await _service.ResubmitRequestAsync(50, 20, new ResubmitRequestDto { Purpose = "Nội dung chi tiết đã được bổ sung đầy đủ" });
        resubmit.Success.Should().BeTrue();
        req.Status.Should().Be(RequestStatus.Submitted);
        req.RequiresAmendment.Should().BeFalse();

        await _service.RequestAmendmentAsync(50, 10, new StaffAmendmentDto { AmendmentNotes = "Thiếu giấy tờ kèm" });
        var reject = await _service.StaffRejectRequestAsync(50, 10, new StaffRejectDto { Reason = "Không thuộc phạm vi giải quyết" });
        reject.Success.Should().BeTrue();
        req.Status.Should().Be(RequestStatus.Rejected);
        req.RequiresAmendment.Should().BeFalse();
    }

    [Fact]
    public async Task BUG33_DirectIssueDocument_BoardAuthorityDocumentType_ReturnsMSG272()
    {
        var req = new AdministrativeRequest
        {
            Id = 50,
            RequestType = RequestTypes.Document,
            Status = RequestStatus.Submitted,
            DocumentRequestDetail = new DocumentRequestDetail
            {
                DocumentType = "Đơn xin chuyển trường"
            }
        };
        SetupRepository(new List<AdministrativeRequest> { req });

        var result = await _service.DirectIssueDocumentAsync(50, 10, new StaffDirectIssueDocumentDto
        {
            DocumentFileUrl = "/uploads/doc.pdf"
        });

        result.Success.Should().BeFalse();
        result.Code.Should().Be(SystemMessages.MSG272.Code);
    }

    [Fact]
    public async Task B10_SchoolBoardAndStaffLists_IncludeDraftFileUrl_WhileParentListHidesItBeforeApproval()
    {
        var draftUrl = "/api/requests/attachment-file?path=request_attachments/staff_draft.pdf";
        var req = new AdministrativeRequest
        {
            Id = 77,
            RequestNumber = "REQ-DOC-20261213-B10",
            RequesterUserId = 20,
            StudentId = 10,
            RequestType = RequestTypes.Document,
            Status = RequestStatus.UnderReview,
            SubmissionDate = DateTime.UtcNow,
            RequesterUser = new User { Id = 20, FullName = "Phụ huynh A" },
            Student = new Student { Id = 10, StudentCode = "HS010", FullName = "Em A" },
            DocumentRequestDetail = new DocumentRequestDetail
            {
                DocumentType = "Bản sao Học bạ Tiểu học",
                Purpose = "Nộp hồ sơ",
                StaffEndorsement = "Đã kiểm tra đủ hồ sơ",
                DocumentContentDraft = "Bản dự thảo nội dung",
                IssuedDocumentUrl = draftUrl
            }
        };
        SetupRepository(new List<AdministrativeRequest> { req });
        SetupRepository(new List<ClassAssignment>());

        var boardList = await _service.GetSchoolBoardRequestsAsync(status: "UnderReview");
        boardList.Success.Should().BeTrue();
        boardList.Data.Should().ContainSingle();
        boardList.Data![0].DocumentRequest!.IssuedDocumentUrl.Should().Be(draftUrl);
        boardList.Data![0].DocumentRequest!.DocumentContentDraft.Should().Be("Bản dự thảo nội dung");

        var boardPaged = await _service.GetSchoolBoardRequestsPagedAsync(status: "UnderReview");
        boardPaged.Success.Should().BeTrue();
        boardPaged.Data!.Items.Should().ContainSingle();
        boardPaged.Data.Items[0].DocumentRequest!.IssuedDocumentUrl.Should().Be(draftUrl);
        boardPaged.Data.Items[0].DocumentRequest!.DocumentContentDraft.Should().Be("Bản dự thảo nội dung");

        var officePaged = await _service.GetOfficeStaffRequestsPagedAsync(status: "UnderReview");
        officePaged.Success.Should().BeTrue();
        officePaged.Data!.Items.Should().ContainSingle();
        officePaged.Data.Items[0].DocumentRequest!.IssuedDocumentUrl.Should().Be(draftUrl);

        var parentList = await _service.GetMyRequestsAsync(20);
        parentList.Success.Should().BeTrue();
        parentList.Data.Should().ContainSingle();
        parentList.Data![0].DocumentRequest!.IssuedDocumentUrl.Should().BeNull();
        parentList.Data![0].DocumentRequest!.DocumentContentDraft.Should().BeNull();

        var parentPaged = await _service.GetMyRequestsPagedAsync(20);
        parentPaged.Success.Should().BeTrue();
        parentPaged.Data!.Items.Should().ContainSingle();
        parentPaged.Data.Items[0].DocumentRequest!.IssuedDocumentUrl.Should().BeNull();
        parentPaged.Data.Items[0].DocumentRequest!.DocumentContentDraft.Should().BeNull();
    }

    [Fact]
    public async Task B10_GetRequestDetail_ExposesDraftToSchoolBoard_HidesDraftFromParentBeforeApproval()
    {
        var draftUrl = "/api/requests/attachment-file?path=request_attachments/staff_draft.pdf";
        var req = new AdministrativeRequest
        {
            Id = 78,
            RequestNumber = "REQ-DOC-20261213-B10D",
            RequesterUserId = 20,
            StudentId = 10,
            RequestType = RequestTypes.Document,
            Status = RequestStatus.UnderReview,
            SubmissionDate = DateTime.UtcNow,
            RequesterUser = new User { Id = 20, FullName = "Phụ huynh A" },
            Student = new Student { Id = 10, StudentCode = "HS010", FullName = "Em A" },
            DocumentRequestDetail = new DocumentRequestDetail
            {
                DocumentType = "Bản sao Học bạ Tiểu học",
                Purpose = "Nộp hồ sơ",
                DocumentContentDraft = "Bản dự thảo",
                IssuedDocumentUrl = draftUrl
            }
        };
        SetupRepository(new List<AdministrativeRequest> { req });
        SetupRepository(new List<UserRole>
        {
            new() { UserId = 2, Role = new Role { Name = UserRoles.SchoolBoard.ToString() } },
            new() { UserId = 20, Role = new Role { Name = UserRoles.Parent.ToString() } }
        });

        var boardDetail = await _service.GetRequestDetailAsync(78, 2);
        boardDetail.Success.Should().BeTrue();
        boardDetail.Data!.DocumentRequest!.IssuedDocumentUrl.Should().Be(draftUrl);
        boardDetail.Data.DocumentRequest.DocumentContentDraft.Should().Be("Bản dự thảo");

        var parentDetail = await _service.GetRequestDetailAsync(78, 20);
        parentDetail.Success.Should().BeTrue();
        parentDetail.Data!.DocumentRequest!.IssuedDocumentUrl.Should().BeNull();
        parentDetail.Data.DocumentRequest.DocumentContentDraft.Should().BeNull();
    }

    #endregion

    #region Extended Coverage: Other, History, Cancel, StaffReject, Statistics & Pagination

    [Fact]
    public async Task SubmitOtherRequest_UnlinkedParent_FailsWithMSG10()
    {
        SetupRepository(new List<Guardian>());
        var dto = new OtherRequestDto
        {
            StudentId = 10,
            Title = "Đề nghị hỗ trợ xe đưa đón",
            Content = "Gia đình xin đăng ký hỗ trợ xe đưa đón cho học sinh."
        };

        var result = await _service.SubmitOtherRequestAsync(20, dto);

        result.Should().NotBeNull();
        result.Success.Should().BeFalse();
        result.Code.Should().Be(SystemMessages.MSG10.Code);
    }

    [Fact]
    public async Task GetRequestHistory_NotFound_Fails()
    {
        SetupRepository(new List<AdministrativeRequest>());

        var result = await _service.GetRequestHistoryAsync(999, 20);

        result.Should().NotBeNull();
        result.Success.Should().BeFalse();
    }

    [Fact]
    public async Task GetRequestHistory_UnauthorizedParent_FailsWithMSG10()
    {
        var req = new AdministrativeRequest
        {
            Id = 50,
            RequestNumber = "REQ-OTH-50",
            RequesterUserId = 20,
            StudentId = 10,
            RequestType = RequestTypes.Other
        };
        SetupRepository(new List<AdministrativeRequest> { req });
        SetupRepository(new List<UserRole>
        {
            new() { UserId = 99, Role = new Role { Name = UserRoles.Parent.ToString() } }
        });
        SetupRepository(new List<StudentGuardian>());

        var result = await _service.GetRequestHistoryAsync(50, 99);

        result.Should().NotBeNull();
        result.Success.Should().BeFalse();
        result.Code.Should().Be(SystemMessages.MSG10.Code);
    }

    [Fact]
    public async Task CancelRequest_UnauthorizedParent_FailsWithMSG10()
    {
        var req = new AdministrativeRequest
        {
            Id = 61,
            RequesterUserId = 20,
            StudentId = 10,
            Status = RequestStatus.Submitted
        };
        SetupRepository(new List<AdministrativeRequest> { req });
        SetupRepository(new List<UserRole>
        {
            new() { UserId = 99, Role = new Role { Name = UserRoles.Parent.ToString() } }
        });

        var result = await _service.CancelRequestAsync(61, 99);

        result.Should().NotBeNull();
        result.Success.Should().BeFalse();
        result.Code.Should().Be(SystemMessages.MSG10.Code);
    }

    [Fact]
    public async Task StaffRejectRequest_ShortReason_FailsWithMSG01()
    {
        var result = await _service.StaffRejectRequestAsync(1, 2, new StaffRejectDto { Reason = "Sai" });

        result.Should().NotBeNull();
        result.Success.Should().BeFalse();
        result.Code.Should().Be(SystemMessages.MSG01.Code);
    }

    [Fact]
    public async Task StaffRejectRequest_WhenUnderReview_FailsWithMSG09()
    {
        var req = new AdministrativeRequest
        {
            Id = 62,
            RequestType = RequestTypes.Document,
            Status = RequestStatus.UnderReview,
            Student = new Student { Id = 10, FullName = "Em A" }
        };
        SetupRepository(new List<AdministrativeRequest> { req });

        var result = await _service.StaffRejectRequestAsync(62, 2, new StaffRejectDto { Reason = "Hồ sơ không hợp lệ" });

        result.Should().NotBeNull();
        result.Success.Should().BeFalse();
        result.Code.Should().Be(SystemMessages.MSG09.Code);
    }

    [Fact]
    public async Task GetRequestStatistics_Empty_ReturnsZeroCounts()
    {
        SetupRepository(new List<AdministrativeRequest>());

        var result = await _service.GetRequestStatisticsAsync();

        result.Should().NotBeNull();
        result.Success.Should().BeTrue();
        result.Data!.TotalRequests.Should().Be(0);
        result.Data.SubmittedCount.Should().Be(0);
        result.Data.CompletedCount.Should().Be(0);
    }

    [Fact]
    public async Task GetRequestStatistics_MixedRequests_ReturnsAccurateCounts()
    {
        var requests = new List<AdministrativeRequest>
        {
            new() { Id = 1, RequestType = RequestTypes.ClassTransfer, Status = RequestStatus.Submitted, RequiresAmendment = false },
            new() { Id = 2, RequestType = RequestTypes.ClassTransfer, Status = RequestStatus.NeedMoreInfo, RequiresAmendment = true },
            new() { Id = 3, RequestType = RequestTypes.Document, Status = RequestStatus.UnderReview, RequiresAmendment = false },
            new() { Id = 4, RequestType = RequestTypes.Document, Status = RequestStatus.Approved, RequiresAmendment = false },
            new() { Id = 5, RequestType = RequestTypes.Other, Status = RequestStatus.Completed, RequiresAmendment = false },
            new() { Id = 6, RequestType = RequestTypes.Other, Status = RequestStatus.Rejected, RequiresAmendment = false },
            new() { Id = 7, RequestType = RequestTypes.ClassTransfer, Status = RequestStatus.Cancelled, RequiresAmendment = false }
        };
        SetupRepository(requests);

        var result = await _service.GetRequestStatisticsAsync();

        result.Should().NotBeNull();
        result.Success.Should().BeTrue();
        result.Data!.TotalRequests.Should().Be(7);
        result.Data.SubmittedCount.Should().Be(1);
        result.Data.UnderReviewCount.Should().Be(1);
        result.Data.ApprovedCount.Should().Be(1);
        result.Data.CompletedCount.Should().Be(1);
        result.Data.RejectedCount.Should().Be(1);
        result.Data.CancelledCount.Should().Be(1);
        result.Data.ClassTransferCount.Should().Be(3);
        result.Data.DocumentCount.Should().Be(2);
        result.Data.RequiringAmendmentCount.Should().Be(1);
    }

    [Fact]
    public async Task GetMyRequestsPaged_PaginationAndPendingFlags_ReturnsCorrectPage()
    {
        var now = DateTime.UtcNow;
        var requests = new List<AdministrativeRequest>
        {
            new()
            {
                Id = 1, RequestNumber = "REQ-1", RequesterUserId = 20, StudentId = 10,
                RequestType = RequestTypes.ClassTransfer, Status = RequestStatus.Submitted,
                SubmissionDate = now.AddMinutes(-3),
                RequesterUser = new User { Id = 20, FullName = "PH A" },
                Student = new Student { Id = 10, StudentCode = "HS010", FullName = "Em A" },
                ClassTransferDetail = new ClassTransferDetail { TransferReason = "Chuyển lớp" }
            },
            new()
            {
                Id = 2, RequestNumber = "REQ-2", RequesterUserId = 20, StudentId = 10,
                RequestType = RequestTypes.Document, Status = RequestStatus.NeedMoreInfo,
                SubmissionDate = now.AddMinutes(-2),
                RequesterUser = new User { Id = 20, FullName = "PH A" },
                Student = new Student { Id = 10, StudentCode = "HS010", FullName = "Em A" },
                DocumentRequestDetail = new DocumentRequestDetail { DocumentType = "Giấy xác nhận học sinh", Purpose = "Xin visa" }
            },
            new()
            {
                Id = 3, RequestNumber = "REQ-3", RequesterUserId = 20, StudentId = 10,
                RequestType = RequestTypes.Other, Status = RequestStatus.Completed,
                SubmissionDate = now.AddMinutes(-1),
                RequesterUser = new User { Id = 20, FullName = "PH A" },
                Student = new Student { Id = 10, StudentCode = "HS010", FullName = "Em A" }
            },
            new()
            {
                Id = 4, RequestNumber = "REQ-4", RequesterUserId = 20, StudentId = 10,
                RequestType = RequestTypes.Document, Status = RequestStatus.Completed,
                SubmissionDate = now,
                RequesterUser = new User { Id = 20, FullName = "PH A" },
                Student = new Student { Id = 10, StudentCode = "HS010", FullName = "Em A" },
                DocumentRequestDetail = new DocumentRequestDetail { DocumentType = "Bản sao Học bạ Tiểu học", Purpose = "Lưu hồ sơ" }
            },
            new()
            {
                Id = 5, RequestNumber = "REQ-OTHER-PARENT", RequesterUserId = 99, StudentId = 11,
                RequestType = RequestTypes.ClassTransfer, Status = RequestStatus.Submitted,
                SubmissionDate = now.AddMinutes(1)
            }
        };
        SetupRepository(requests);

        var page1 = await _service.GetMyRequestsPagedAsync(20, pageIndex: 1, pageSize: 2);
        var page2 = await _service.GetMyRequestsPagedAsync(20, pageIndex: 2, pageSize: 2);

        page1.Success.Should().BeTrue();
        page1.Data!.TotalCount.Should().Be(4);
        page1.Data.TotalPages.Should().Be(2);
        page1.Data.PageIndex.Should().Be(1);
        page1.Data.PageSize.Should().Be(2);
        page1.Data.Items.Select(x => x.Id).Should().Equal(4, 3);
        page1.Data.HasPendingTransfer.Should().BeTrue();
        page1.Data.PendingTransferRequestNumber.Should().Be("REQ-1");
        page1.Data.PendingDocumentTypes.Should().ContainSingle().Which.Should().Be("Giấy xác nhận học sinh");

        page2.Success.Should().BeTrue();
        page2.Data!.TotalCount.Should().Be(4);
        page2.Data.PageIndex.Should().Be(2);
        page2.Data.Items.Select(x => x.Id).Should().Equal(2, 1);
    }

    [Fact]
    public async Task GetMyRequestsPaged_FilterByStudentTypeAndStatus_ReturnsFiltered()
    {
        var requests = new List<AdministrativeRequest>
        {
            new()
            {
                Id = 1, RequestNumber = "REQ-1", RequesterUserId = 20, StudentId = 10,
                RequestType = RequestTypes.Document, Status = RequestStatus.Submitted,
                SubmissionDate = DateTime.UtcNow,
                DocumentRequestDetail = new DocumentRequestDetail { DocumentType = "Giấy xác nhận" }
            },
            new()
            {
                Id = 2, RequestNumber = "REQ-2", RequesterUserId = 20, StudentId = 10,
                RequestType = RequestTypes.Document, Status = RequestStatus.Completed,
                SubmissionDate = DateTime.UtcNow
            },
            new()
            {
                Id = 3, RequestNumber = "REQ-3", RequesterUserId = 20, StudentId = 12,
                RequestType = RequestTypes.Document, Status = RequestStatus.Submitted,
                SubmissionDate = DateTime.UtcNow
            }
        };
        SetupRepository(requests);

        var result = await _service.GetMyRequestsPagedAsync(20, studentId: 10, requestType: RequestTypes.Document, status: "Submitted");

        result.Success.Should().BeTrue();
        result.Data!.TotalCount.Should().Be(1);
        result.Data.Items.Should().ContainSingle().Which.Id.Should().Be(1);
    }

    [Fact]
    public async Task GetMyRequestsPaged_ClampsInvalidPageAndPageSize()
    {
        var req = new AdministrativeRequest
        {
            Id = 1, RequestNumber = "REQ-1", RequesterUserId = 20, StudentId = 10,
            RequestType = RequestTypes.Other, Status = RequestStatus.Submitted, SubmissionDate = DateTime.UtcNow
        };
        SetupRepository(new List<AdministrativeRequest> { req });

        var zeroResult = await _service.GetMyRequestsPagedAsync(20, pageIndex: 0, pageSize: 0);
        var oversizedResult = await _service.GetMyRequestsPagedAsync(20, pageIndex: -3, pageSize: 500);

        zeroResult.Data!.PageIndex.Should().Be(1);
        zeroResult.Data.PageSize.Should().Be(1);
        zeroResult.Data.Items.Should().ContainSingle();

        oversizedResult.Data!.PageIndex.Should().Be(1);
        oversizedResult.Data.PageSize.Should().Be(100);
        oversizedResult.Data.Items.Should().ContainSingle();
    }

    [Fact]
    public async Task GetMyRequestsPaged_OutOfRangePage_ReturnsEmptyWithTotalCount()
    {
        var req = new AdministrativeRequest
        {
            Id = 1, RequestNumber = "REQ-1", RequesterUserId = 20, StudentId = 10,
            RequestType = RequestTypes.Other, Status = RequestStatus.Submitted, SubmissionDate = DateTime.UtcNow
        };
        SetupRepository(new List<AdministrativeRequest> { req });

        var result = await _service.GetMyRequestsPagedAsync(20, pageIndex: 5, pageSize: 10);

        result.Success.Should().BeTrue();
        result.Data!.TotalCount.Should().Be(1);
        result.Data.TotalPages.Should().Be(1);
        result.Data.PageIndex.Should().Be(5);
        result.Data.Items.Should().BeEmpty();
    }

    [Fact]
    public async Task GetOfficeStaffRequestsPaged_PaginationAndStats_ReturnsPageAndCounts()
    {
        var now = DateTime.UtcNow;
        var requests = new List<AdministrativeRequest>
        {
            new()
            {
                Id = 1, RequestNumber = "REQ-CT-1", RequestType = RequestTypes.ClassTransfer, Status = RequestStatus.Submitted,
                SubmissionDate = now.AddMinutes(-4),
                ClassTransferDetail = new ClassTransferDetail { TransferReason = "Chuyển lớp" }
            },
            new()
            {
                Id = 2, RequestNumber = "REQ-CT-2", RequestType = RequestTypes.ClassTransfer, Status = RequestStatus.Approved,
                SchoolBoardApprovedAt = now,
                SubmissionDate = now.AddMinutes(-3),
                ClassTransferDetail = new ClassTransferDetail { IsExecuted = false }
            },
            new()
            {
                Id = 3, RequestNumber = "REQ-DOC-3", RequestType = RequestTypes.Document, Status = RequestStatus.ReturnedToStaff,
                SubmissionDate = now.AddMinutes(-2),
                DocumentRequestDetail = new DocumentRequestDetail { DocumentType = "Học bạ" }
            },
            new()
            {
                Id = 4, RequestNumber = "REQ-OTH-4", RequestType = RequestTypes.Other, Status = RequestStatus.NeedMoreInfo,
                RequiresAmendment = true, SubmissionDate = now.AddMinutes(-1)
            },
            new()
            {
                Id = 5, RequestNumber = "REQ-DOC-5", RequestType = RequestTypes.Document, Status = RequestStatus.Completed,
                SubmissionDate = now,
                DocumentRequestDetail = new DocumentRequestDetail { DocumentType = "Xác nhận" }
            }
        };
        SetupRepository(requests);

        var page1 = await _service.GetOfficeStaffRequestsPagedAsync(pageIndex: 1, pageSize: 2);
        var page2 = await _service.GetOfficeStaffRequestsPagedAsync(pageIndex: 2, pageSize: 2);

        page1.Success.Should().BeTrue();
        page1.Data!.TotalCount.Should().Be(5);
        page1.Data.TotalPages.Should().Be(3);
        page1.Data.Items.Select(x => x.Id).Should().Equal(5, 4);
        page1.Data.Stats.TotalCount.Should().Be(5);
        page1.Data.Stats.SubmittedCount.Should().Be(1);
        page1.Data.Stats.NeedMoreInfoCount.Should().Be(1);
        page1.Data.Stats.ReturnedToStaffCount.Should().Be(1);
        page1.Data.Stats.ApprovedCount.Should().Be(1);
        page1.Data.Stats.CompletedCount.Should().Be(1);
        page1.Data.Stats.PendingExecutionCount.Should().Be(1);

        page2.Success.Should().BeTrue();
        page2.Data!.Items.Select(x => x.Id).Should().Equal(3, 2);
    }

    [Fact]
    public async Task GetOfficeStaffRequestsPaged_FilterAmendmentAndPendingExecution_Works()
    {
        var now = DateTime.UtcNow;
        var requests = new List<AdministrativeRequest>
        {
            new()
            {
                Id = 1, RequestNumber = "REQ-AMEND", RequestType = RequestTypes.ClassTransfer,
                Status = RequestStatus.NeedMoreInfo, RequiresAmendment = true, SubmissionDate = now
            },
            new()
            {
                Id = 2, RequestNumber = "REQ-EXEC", RequestType = RequestTypes.ClassTransfer,
                Status = RequestStatus.Approved, SchoolBoardApprovedAt = now, SubmissionDate = now,
                ClassTransferDetail = new ClassTransferDetail { IsExecuted = false }
            },
            new()
            {
                Id = 3, RequestNumber = "REQ-DONE", RequestType = RequestTypes.ClassTransfer,
                Status = RequestStatus.Completed, SchoolBoardApprovedAt = now, SubmissionDate = now,
                ClassTransferDetail = new ClassTransferDetail { IsExecuted = true }
            }
        };
        SetupRepository(requests);

        var amendRes = await _service.GetOfficeStaffRequestsPagedAsync(status: "AMENDMENT");
        var pendingExecRes = await _service.GetOfficeStaffRequestsPagedAsync(status: "PENDING_EXECUTION");

        amendRes.Data!.Items.Should().ContainSingle().Which.Id.Should().Be(1);
        pendingExecRes.Data!.Items.Should().ContainSingle().Which.Id.Should().Be(2);
    }

    [Fact]
    public async Task GetOfficeStaffRequestsPaged_FilterReturnedToStaffIncludesNeedMoreInfo()
    {
        var requests = new List<AdministrativeRequest>
        {
            new() { Id = 1, RequestNumber = "REQ-1", RequestType = RequestTypes.Document, Status = RequestStatus.ReturnedToStaff, SubmissionDate = DateTime.UtcNow },
            new() { Id = 2, RequestNumber = "REQ-2", RequestType = RequestTypes.Document, Status = RequestStatus.NeedMoreInfo, SubmissionDate = DateTime.UtcNow },
            new() { Id = 3, RequestNumber = "REQ-3", RequestType = RequestTypes.Document, Status = RequestStatus.Submitted, SubmissionDate = DateTime.UtcNow }
        };
        SetupRepository(requests);

        var result = await _service.GetOfficeStaffRequestsPagedAsync(status: "ReturnedToStaff");

        result.Data!.TotalCount.Should().Be(2);
        result.Data.Items.Select(x => x.Id).Should().BeEquivalentTo(new[] { 1, 2 });
    }

    [Fact]
    public async Task GetOfficeStaffRequestsPaged_SearchByCodeStudentOrParent_ReturnsMatches()
    {
        var requests = new List<AdministrativeRequest>
        {
            new()
            {
                Id = 1, RequestNumber = "REQ-CT-ALPHA", RequestType = RequestTypes.ClassTransfer, Status = RequestStatus.Submitted,
                SubmissionDate = DateTime.UtcNow,
                Student = new Student { Id = 10, StudentCode = "HS010", FullName = "Nguyễn Văn An" },
                RequesterUser = new User { Id = 20, FullName = "Trần Thị Bình" }
            },
            new()
            {
                Id = 2, RequestNumber = "REQ-DOC-BETA", RequestType = RequestTypes.Document, Status = RequestStatus.Submitted,
                SubmissionDate = DateTime.UtcNow,
                Student = new Student { Id = 11, StudentCode = "HS099", FullName = "Lê Minh Châu" },
                RequesterUser = new User { Id = 21, FullName = "Phạm Văn Dũng" }
            }
        };
        SetupRepository(requests);

        var byCode = await _service.GetOfficeStaffRequestsPagedAsync(search: "hs099");
        var byStudent = await _service.GetOfficeStaffRequestsPagedAsync(search: "văn an");
        var byParent = await _service.GetOfficeStaffRequestsPagedAsync(search: "phạm văn dũng");

        byCode.Data!.Items.Should().ContainSingle().Which.Id.Should().Be(2);
        byStudent.Data!.Items.Should().ContainSingle().Which.Id.Should().Be(1);
        byParent.Data!.Items.Should().ContainSingle().Which.Id.Should().Be(2);
    }

    [Fact]
    public async Task GetOfficeStaffRequestsPaged_OutOfRangePage_ReturnsEmptyWithStats()
    {
        var requests = new List<AdministrativeRequest>
        {
            new() { Id = 1, RequestNumber = "REQ-1", RequestType = RequestTypes.Document, Status = RequestStatus.Submitted, SubmissionDate = DateTime.UtcNow }
        };
        SetupRepository(requests);

        var result = await _service.GetOfficeStaffRequestsPagedAsync(pageIndex: 4, pageSize: 20);

        result.Success.Should().BeTrue();
        result.Data!.TotalCount.Should().Be(1);
        result.Data.Stats.TotalCount.Should().Be(1);
        result.Data.Items.Should().BeEmpty();
    }

    [Fact]
    public async Task GetSchoolBoardRequestsPaged_ExcludesSubmittedAndPureNeedMoreInfo()
    {
        var requests = new List<AdministrativeRequest>
        {
            new() { Id = 1, RequestNumber = "REQ-SUB", RequestType = RequestTypes.ClassTransfer, Status = RequestStatus.Submitted, SubmissionDate = DateTime.UtcNow },
            new() { Id = 2, RequestNumber = "REQ-STAFF-NEED", RequestType = RequestTypes.Document, Status = RequestStatus.NeedMoreInfo, SchoolBoardNotes = null, SubmissionDate = DateTime.UtcNow },
            new() { Id = 3, RequestNumber = "REQ-STAFF-REJ", RequestType = RequestTypes.Other, Status = RequestStatus.Rejected, SchoolBoardNotes = null, SubmissionDate = DateTime.UtcNow },
            new() { Id = 4, RequestNumber = "REQ-BOARD-UR", RequestType = RequestTypes.ClassTransfer, Status = RequestStatus.UnderReview, SubmissionDate = DateTime.UtcNow }
        };
        SetupRepository(requests);

        var result = await _service.GetSchoolBoardRequestsPagedAsync();

        result.Success.Should().BeTrue();
        result.Data!.TotalCount.Should().Be(1);
        result.Data.Stats.TotalCount.Should().Be(1);
        result.Data.Stats.UnderReviewCount.Should().Be(1);
        result.Data.Items.Should().ContainSingle().Which.Id.Should().Be(4);
    }

    [Fact]
    public async Task GetSchoolBoardRequestsPaged_PaginationAndApprovedFilter_Works()
    {
        var now = DateTime.UtcNow;
        var requests = new List<AdministrativeRequest>
        {
            new() { Id = 1, RequestNumber = "REQ-1", RequestType = RequestTypes.ClassTransfer, Status = RequestStatus.Approved, SchoolBoardApprovedAt = now.AddMinutes(-3), SubmissionDate = now.AddMinutes(-3) },
            new() { Id = 2, RequestNumber = "REQ-2", RequestType = RequestTypes.ClassTransfer, Status = RequestStatus.Completed, SchoolBoardApprovedAt = now.AddMinutes(-2), SubmissionDate = now.AddMinutes(-2) },
            new() { Id = 3, RequestNumber = "REQ-3", RequestType = RequestTypes.Document, Status = RequestStatus.Approved, SubmissionDate = now.AddMinutes(-1) },
            new() { Id = 4, RequestNumber = "REQ-4", RequestType = RequestTypes.Document, Status = RequestStatus.UnderReview, SubmissionDate = now }
        };
        SetupRepository(requests);

        var page1 = await _service.GetSchoolBoardRequestsPagedAsync(pageIndex: 1, pageSize: 2);
        var approvedPage2 = await _service.GetSchoolBoardRequestsPagedAsync(status: "Approved", pageIndex: 2, pageSize: 2);

        page1.Data!.TotalCount.Should().Be(4);
        page1.Data.TotalPages.Should().Be(2);
        page1.Data.Items.Select(x => x.Id).Should().Equal(4, 3);
        page1.Data.Stats.ApprovedCount.Should().Be(3);

        approvedPage2.Data!.TotalCount.Should().Be(3);
        approvedPage2.Data.Items.Should().ContainSingle().Which.Id.Should().Be(1);
    }

    [Fact]
    public async Task GetSchoolBoardRequestsPaged_FilterReturnedToStaffAndRejectedWithBoardNotes_Works()
    {
        var requests = new List<AdministrativeRequest>
        {
            new() { Id = 1, RequestNumber = "REQ-1", RequestType = RequestTypes.Document, Status = RequestStatus.ReturnedToStaff, SchoolBoardNotes = "Bổ sung số hiệu", SubmissionDate = DateTime.UtcNow },
            new() { Id = 2, RequestNumber = "REQ-2", RequestType = RequestTypes.Other, Status = RequestStatus.NeedMoreInfo, SchoolBoardNotes = "Legacy board return", SubmissionDate = DateTime.UtcNow },
            new() { Id = 3, RequestNumber = "REQ-3", RequestType = RequestTypes.ClassTransfer, Status = RequestStatus.Rejected, SchoolBoardNotes = "Hết chỉ tiêu", SubmissionDate = DateTime.UtcNow },
            new() { Id = 4, RequestNumber = "REQ-4", RequestType = RequestTypes.ClassTransfer, Status = RequestStatus.Rejected, SchoolBoardNotes = null, SubmissionDate = DateTime.UtcNow }
        };
        SetupRepository(requests);

        var returnedRes = await _service.GetSchoolBoardRequestsPagedAsync(status: "ReturnedToStaff");
        var rejectedRes = await _service.GetSchoolBoardRequestsPagedAsync(status: "Rejected");

        returnedRes.Data!.Items.Select(x => x.Id).Should().BeEquivalentTo(new[] { 1, 2 });
        rejectedRes.Data!.Items.Should().ContainSingle().Which.Id.Should().Be(3);
    }

    [Fact]
    public async Task GetSchoolBoardRequestsPaged_SearchAndClamping_Works()
    {
        var requests = new List<AdministrativeRequest>
        {
            new()
            {
                Id = 1, RequestNumber = "REQ-CT-B01", RequestType = RequestTypes.ClassTransfer, Status = RequestStatus.UnderReview,
                SubmissionDate = DateTime.UtcNow,
                Student = new Student { Id = 10, StudentCode = "HS015", FullName = "Hoàng Gia Bảo" }
            },
            new()
            {
                Id = 2, RequestNumber = "REQ-DOC-B02", RequestType = RequestTypes.Document, Status = RequestStatus.UnderReview,
                SubmissionDate = DateTime.UtcNow,
                Student = new Student { Id = 11, StudentCode = "HS016", FullName = "Vũ Thị Lan" }
            }
        };
        SetupRepository(requests);

        var result = await _service.GetSchoolBoardRequestsPagedAsync(requestType: RequestTypes.ClassTransfer, search: "gia bảo", pageIndex: 0, pageSize: 200);

        result.Success.Should().BeTrue();
        result.Data!.PageIndex.Should().Be(1);
        result.Data.PageSize.Should().Be(100);
        result.Data.Items.Should().ContainSingle().Which.Id.Should().Be(1);
    }

    #endregion

    #region Class Transfer Effective Date School Year Bounds

    private RequestWorkflowEngine CreateEngineWithSchoolClock(DateTime schoolToday)
    {
        var clock = new Mock<ISchoolClock>();
        clock.Setup(c => c.Today).Returns(schoolToday.Date);
        clock.Setup(c => c.Now).Returns(schoolToday.Date.AddHours(8));
        clock.Setup(c => c.UtcNow).Returns(schoolToday.Date.AddHours(1));
        return new RequestWorkflowEngine(UnitOfWorkMock.Object, AuditServiceMock.Object, clock.Object);
    }

    [Theory]
    [InlineData("2026-08-25", "2026-08-30", "2026-09-05", "2027-05-31")] // Before school year StartDate
    [InlineData("2026-12-22", "2027-06-05", "2026-09-05", "2027-05-31")] // After school year EndDate
    public async Task SubmitClassTransfer_EffectiveDateOutsideSchoolYear_Fails(
        string todayIso, string effectiveIso, string startIso, string endIso)
    {
        var today = DateTime.Parse(todayIso);
        var engine = CreateEngineWithSchoolClock(today);
        var schoolYear = new SchoolYear
        {
            Id = 1,
            YearName = "2026-2027",
            StartDate = DateTime.Parse(startIso),
            EndDate = DateTime.Parse(endIso),
            IsActive = true
        };
        SetupRepository(new List<SchoolYear> { schoolYear });
        SetupRepository(new List<Guardian>
        {
            new()
            {
                Id = 1,
                UserId = 20,
                StudentGuardians = new List<StudentGuardian> { new() { ManagesInApp = true, StudentId = 10, GuardianId = 1 } }
            }
        });
        StudentRepoMock.Setup(r => r.GetByIdAsync(10, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Student { Id = 10, FullName = "Em A" });

        var currentClass = new Class { Id = 1, ClassName = "1A", Grade = 1, SchoolYearId = 1, SchoolYear = schoolYear };
        var targetClass = new Class { Id = 2, ClassName = "1B", Grade = 1, SchoolYearId = 1, SchoolYear = schoolYear, Capacity = 35 };
        SetupRepository(new List<Class> { currentClass, targetClass });
        SetupRepository(new List<ClassAssignment> { new() { StudentId = 10, ClassId = 1, Class = currentClass, IsActive = true } });

        var result = await engine.SubmitClassTransferRequestAsync(20, new ClassTransferRequestDto
        {
            StudentId = 10,
            TargetClassId = 2,
            TransferReason = "Gia đình chuyển chỗ ở gần trường hơn",
            EffectiveDate = DateTime.Parse(effectiveIso)
        });

        result.Success.Should().BeFalse();
        result.Code.Should().Be(SystemMessages.MSG01.Code);
        result.Errors.Should().Contain(e => e.Contains("05/09/2026") && e.Contains("31/05/2027"));
    }

    [Fact]
    public async Task SubmitClassTransfer_EffectiveDateWithinSchoolYear_Succeeds()
    {
        var engine = CreateEngineWithSchoolClock(new DateTime(2026, 12, 22));
        var schoolYear = new SchoolYear
        {
            Id = 1,
            YearName = "2026-2027",
            StartDate = new DateTime(2026, 9, 5),
            EndDate = new DateTime(2027, 5, 31),
            IsActive = true
        };
        SetupRepository(new List<SchoolYear> { schoolYear });
        SetupRepository(new List<Guardian>
        {
            new()
            {
                Id = 1,
                UserId = 20,
                StudentGuardians = new List<StudentGuardian> { new() { ManagesInApp = true, StudentId = 10, GuardianId = 1 } }
            }
        });
        StudentRepoMock.Setup(r => r.GetByIdAsync(10, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Student { Id = 10, FullName = "Em A" });

        var currentClass = new Class { Id = 1, ClassName = "1A", Grade = 1, SchoolYearId = 1, SchoolYear = schoolYear };
        var targetClass = new Class { Id = 2, ClassName = "1B", Grade = 1, SchoolYearId = 1, SchoolYear = schoolYear, Capacity = 35 };
        SetupRepository(new List<Class> { currentClass, targetClass });
        SetupRepository(new List<ClassAssignment> { new() { StudentId = 10, ClassId = 1, Class = currentClass, IsActive = true } });

        var result = await engine.SubmitClassTransferRequestAsync(20, new ClassTransferRequestDto
        {
            StudentId = 10,
            TargetClassId = 2,
            TransferReason = "Gia đình chuyển chỗ ở gần trường hơn",
            EffectiveDate = new DateTime(2027, 5, 31)
        });

        result.Success.Should().BeTrue();
    }

    [Theory]
    [InlineData("2026-08-25", "2026-09-01")] // Before StartDate
    [InlineData("2026-12-22", "2027-06-01")] // After EndDate
    public async Task EndorseTransfer_EffectiveDateOutsideSchoolYear_Fails(string todayIso, string effectiveIso)
    {
        var engine = CreateEngineWithSchoolClock(DateTime.Parse(todayIso));
        var schoolYear = new SchoolYear
        {
            Id = 1,
            YearName = "2026-2027",
            StartDate = new DateTime(2026, 9, 5),
            EndDate = new DateTime(2027, 5, 31),
            IsActive = true
        };
        var req = new AdministrativeRequest
        {
            Id = 1,
            RequestType = RequestTypes.ClassTransfer,
            Status = RequestStatus.Submitted,
            Student = new Student { FullName = "Em A" },
            ClassTransferDetail = new ClassTransferDetail
            {
                ToClassId = 2,
                ToClass = new Class { Id = 2, ClassName = "1B", Capacity = 35, SchoolYearId = 1, SchoolYear = schoolYear }
            }
        };
        SetupRepository(new List<AdministrativeRequest> { req });
        SetupRepository(new List<ClassAssignment>());

        var result = await engine.EndorseTransferAsync(1, 10, new StaffEndorseTransferDto
        {
            StaffRecommendation = "Đề xuất BGH phê duyệt chuyển lớp",
            EffectiveDate = DateTime.Parse(effectiveIso)
        });

        result.Success.Should().BeFalse();
        result.Code.Should().Be(SystemMessages.MSG01.Code);
        result.Errors.Should().Contain(e => e.Contains("05/09/2026") && e.Contains("31/05/2027"));
    }

    [Theory]
    [InlineData("2026-08-25", "2026-09-04")] // Before StartDate
    [InlineData("2026-12-22", "2027-06-15")] // After EndDate
    public async Task ProcessBoardDecision_ApproveClassTransferOutsideSchoolYear_Fails(string todayIso, string effectiveIso)
    {
        var engine = CreateEngineWithSchoolClock(DateTime.Parse(todayIso));
        var schoolYear = new SchoolYear
        {
            Id = 1,
            YearName = "2026-2027",
            StartDate = new DateTime(2026, 9, 5),
            EndDate = new DateTime(2027, 5, 31),
            IsActive = true
        };
        var req = new AdministrativeRequest
        {
            Id = 1,
            RequestType = RequestTypes.ClassTransfer,
            Status = RequestStatus.UnderReview,
            ClassTransferDetail = new ClassTransferDetail
            {
                ToClassId = 2,
                ToClass = new Class { Id = 2, ClassName = "1B", Capacity = 35, SchoolYearId = 1, SchoolYear = schoolYear }
            }
        };
        SetupRepository(new List<AdministrativeRequest> { req });

        var result = await engine.ProcessBoardDecisionAsync(1, 5, new BoardDecisionDto
        {
            IsApproved = true,
            DecisionNotes = "Phê duyệt chuyển lớp",
            EffectiveDate = DateTime.Parse(effectiveIso)
        });

        result.Success.Should().BeFalse();
        result.Code.Should().Be(SystemMessages.MSG01.Code);
        result.Errors.Should().Contain(e => e.Contains("05/09/2026") && e.Contains("31/05/2027"));
    }

    [Fact]
    public async Task ProcessBoardDecision_SchoolYearAlreadyEnded_Fails()
    {
        var engine = CreateEngineWithSchoolClock(new DateTime(2027, 6, 10));
        var endedYear = new SchoolYear
        {
            Id = 1,
            YearName = "2026-2027",
            StartDate = new DateTime(2026, 9, 5),
            EndDate = new DateTime(2027, 5, 31),
            IsActive = true
        };
        var req = new AdministrativeRequest
        {
            Id = 1,
            RequestType = RequestTypes.ClassTransfer,
            Status = RequestStatus.UnderReview,
            ClassTransferDetail = new ClassTransferDetail
            {
                ToClassId = 2,
                ToClass = new Class { Id = 2, ClassName = "1B", Capacity = 35, SchoolYearId = 1, SchoolYear = endedYear }
            }
        };
        SetupRepository(new List<AdministrativeRequest> { req });

        var result = await engine.ProcessBoardDecisionAsync(1, 5, new BoardDecisionDto
        {
            IsApproved = true,
            DecisionNotes = "Phê duyệt chuyển lớp",
            EffectiveDate = new DateTime(2027, 6, 15)
        });

        result.Success.Should().BeFalse();
        result.Code.Should().Be(SystemMessages.MSG01.Code);
        result.Errors.Should().Contain(e => e.Contains("đã kết thúc"));
    }

    #endregion
}
