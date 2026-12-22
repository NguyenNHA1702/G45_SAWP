# Remove legacy ProcessRequestAsync / ProcessRequestDto (B13)

## Context

`IRequestWorkflowEngine.ProcessRequestAsync`, its implementation `RequestWorkflowEngine.ProcessRequestAsync`, and `ProcessRequestDto` were leftover legacy APIs retained for backward compatibility (`cleanup-backlog.md` item `B13`). A full search across controllers, services, and frontend API clients confirmed no HTTP endpoint on `RequestsController` or any other caller invokes `ProcessRequestAsync`; modern administrative review actions use `RequestAmendmentAsync`, `EndorseTransferAsync`, `EndorseDocumentAsync`, `DirectIssueDocumentAsync`, `StaffRejectRequestAsync`, `ProcessBoardDecisionAsync`, and `ExecuteClassTransferAsync`.

Example: keeping `ProcessRequestAsync` allowed a generic single-step status update without role-specific workflow guards, attachment checks, or sub-type detail handling, while appearing in unit-test method coverage inventories as if it were an active endpoint.

## Decision and Change

- **Decision (`docs/cleanup-backlog.md` item `B13`)**: Remove the unused legacy `ProcessRequestAsync` method and `ProcessRequestDto` DTO, and synchronize unit-test coverage and test documentation (`Report5.1_Unit_Test.xlsm`) with the active 21-method `IRequestWorkflowEngine` contract.
- **Files changed**:
  - `SAWP.Backend/Core/DTOs/Requests/RequestDtos.cs`: Removed `ProcessRequestDto`.
  - `SAWP.Backend/Services/Interfaces/IRequestWorkflowEngine.cs`: Removed `ProcessRequestAsync`.
  - `SAWP.Backend/Services/Implementations/RequestWorkflowEngine.cs`: Removed `ProcessRequestAsync` and renamed `#region Legacy & Helper Methods` to `#region Helper Methods`.
  - `SAWP.Backend/Tests/SAWP.UnitTests/RequestWorkflowEngineTests.cs`: Removed `#region Method 45: ProcessRequestAsync`, fixed stale document-issuance/return-to-staff test expectations (`EndorseDocument`, `DirectIssueDocument`, `NewFlow_BoardReturnToStaff`), and added coverage for `SubmitOtherRequestAsync` (unlinked parent), `GetRequestHistoryAsync` (not found / unauthorized), `CancelRequestAsync` (unauthorized), `StaffRejectRequestAsync` (short reason / invalid status), `GetRequestStatisticsAsync`, `GetMyRequestsPagedAsync`, `GetOfficeStaffRequestsPagedAsync`, and `GetSchoolBoardRequestsPagedAsync`.
  - `docs/cleanup-backlog.md`: Marked `B13` as `Done`.

## Verification

- Ran `dotnet test SAWP.Backend/Tests/SAWP.UnitTests/SAWP.UnitTests.csproj --filter "FullyQualifiedName~RequestWorkflowEngineTests"`: 115 passed, 0 failed, 0 skipped.
