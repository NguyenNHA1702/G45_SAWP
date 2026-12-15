import type { ImportMessageDto, ImportMode, ImportRowOutcome, ImportRowResultDto } from './import.types';

export interface StudentProfileDto {
  id: number;
  studentCode: string;
  fullName: string;
  dateOfBirth: string;
  gender: string;
  address?: string;
  residentialArea?: string;
  isSpecialNeeds?: boolean;
  specialNeedsNotes?: string;
  avatarUrl?: string;
  status: string;
  enrollmentDate: string;
  currentClassId?: number;
  currentClassName?: string;
  homeroomTeacherName?: string;
  primaryGuardianName?: string;
  primaryGuardianPhone?: string;
  guardiansCount: number;
  guardians?: StudentGuardianItemDto[];
}

/** A guardian record entered on a form (no user account is created, BR-64 / BR-66). */
export interface GuardianInputDto {
  fullName: string;
  phoneNumber?: string;
  email?: string;
  occupation?: string;
  address?: string;
  /** RelationshipTypes: 1 Father, 2 Mother, 3 Guardian, 4 Other */
  relationship: number;
  isPrimaryContact?: boolean;
}

/** Request body of POST /students (same field names as the backend CreateStudentDto). */
export interface CreateStudentDto {
  studentCode: string;
  fullName: string;
  dateOfBirth: string;
  gender: string;
  residentialArea?: string;
  isSpecialNeeds?: boolean;
  specialNeedsNotes?: string;
  /** OVR-23 (BR-79): Office Staff acknowledged the age warning the last save answered with. */
  ageWarningAcknowledged?: boolean;
  initialGuardian?: GuardianInputDto;
}

export interface UpdateStudentDto {
  fullName: string;
  dateOfBirth: string;
  gender: string;
  address?: string;
  residentialArea?: string;
  isSpecialNeeds?: boolean;
  specialNeedsNotes?: string;
  avatarUrl?: string;
  status?: string;
  /** OVR-23 (BR-79): Office Staff acknowledged the age warning of a changed date of birth. */
  ageWarningAcknowledged?: boolean;
  parentFullName?: string;
  parentPhone?: string;
  parentRelationship?: string;
}

export interface StudentFilterDto {
  pageIndex?: number;
  pageSize?: number;
  keyword?: string;
  searchTerm?: string;
  classId?: number;
  unassignedOnly?: boolean;
  grade?: number;
  status?: string;
}

export interface DuplicateCheckResultDto {
  isDuplicate: boolean;
  message?: string;
  existingStudent?: StudentProfileDto;
}

export interface ResolveDuplicateStudentDto {
  studentCode?: string;
  action?: 'Merge' | 'Overwrite' | 'Rename';
  newStudentCode?: string;
  profileData?: CreateStudentDto;
  resolutionAction?: 'Merge' | 'Overwrite' | 'Rename';
  existingStudentId?: number;
  newStudentData?: CreateStudentDto;
}

// Import workflow: planned redesign, see docs/import-workflow-redesign.md. Do not change the import flow, its
// validation messages or its result model unless the team agreed on the task; keep the rules listed there.
export interface ImportStudentRowDto {
  rowNumber: number;
  studentCode: string;
  fullName: string;
  dateOfBirth: string;
  gender: string;
  className?: string;
  residentialArea?: string;
  guardianName?: string;
  guardianPhone?: string;
  guardianEmail?: string;
  relationship?: string;
  /** Preview (UC-09 step 3): new guardian record, existing one reused, or a conflict to fix in the file. */
  guardianMatch?: 'None' | 'New' | 'Reused' | 'Conflict';
  guardianMatchNote?: string;
  /** Has an email address and no account: an account can be requested later (BR-64). */
  guardianEligibleForAccount?: boolean;
  /** Preview: the row has an age warning (OVR-23, BR-79) to acknowledge before the import. */
  hasAgeWarning?: boolean;
  /** Update preview only (UC-09 A6): the row has a warning about a record it changes (MSG336, MSG337). */
  hasRecordWarning?: boolean;
  isValid: boolean;
  isDuplicate: boolean;
  errorMessage?: string;
  /** Every check the row failed, one message each. */
  errors?: string[];
  /** What happens to the row (design A). */
  outcome?: ImportRowOutcome;
  /** Every finding of the row with its column and the value as typed (errors and warnings). */
  messages?: ImportMessageDto[];
}

export interface ImportStudentsConfirmDto {
  schoolYearId?: number;
  /** OVR-23 (BR-79): Office Staff acknowledged every age warning of the preview. */
  ageWarningsAcknowledged?: boolean;
  /** UC-09 A6: Office Staff ticked every MSG336 and MSG337 warning of the update preview. */
  recordWarningsAcknowledged?: boolean;
  /** Every row of the file (OVR-13: all or nothing). */
  validRows: ImportStudentRowDto[];
  mode: ImportMode;
}

export interface ImportStudentsResultDto {
  totalRows: number;
  successCount: number;
  skippedCount: number;
  errorCount: number;
  importedStudentCodes: string[];
  errors?: string[];
  guardiansCreated: number;
  guardiansReused: number;
  guardiansWithoutEmail: number;
  guardiansEligibleForAccountIds: number[];
  /** Update only: rows that matched the stored record. */
  unchangedCount?: number;
  /** Update only: guardian records changed (siblings sharing one record count once). */
  guardiansUpdated?: number;
  /** Every row sent to the confirm step with what was done with it (for the result file). */
  rowResults?: ImportRowResultDto[];
}

/** UC-10: a guardian record found by search. */
export interface GuardianRecordDto {
  id: number;
  fullName: string;
  phoneNumber?: string;
  email?: string;
  hasAccount: boolean;
  linkedStudentCount: number;
}

export interface StudentGuardianItemDto {
  guardianId: number;
  userId: number | null;
  fullName: string;
  phoneNumber?: string;
  email?: string;
  occupation?: string;
  address?: string;
  relationship: number;
  relationshipName: string;
  isPrimaryContact: boolean;
}

/** UC-10: link an existing record (guardianId) or a new one (newGuardian). */
export interface LinkGuardianRequestDto {
  guardianId?: number;
  newGuardian?: GuardianInputDto;
  relationship: number;
  isPrimaryContact: boolean;
}

export interface StudentEnrollmentHistoryItemDto {
  assignmentId: number;
  academicYear: string;
  classId: number;
  className: string;
  grade: number;
  homeroomTeacherName?: string;
  startDate: string;
  endDate?: string;
  isActive: boolean;
  isDraft: boolean;
}

export interface StudentAttendanceHistoryItemDto {
  date: string;
  session: string;
  status: string;
  className?: string;
  remarks?: string;
}

export interface StudentAttendanceHistorySummaryDto {
  totalDays: number;
  presentCount: number;
  absentExcusedCount: number;
  absentUnexcusedCount: number;
  lateCount: number;
  recentRecords: StudentAttendanceHistoryItemDto[];
}

export interface StudentRequestHistoryItemDto {
  requestId: number;
  requestNumber: string;
  requestType: string;
  status: string;
  submissionDate: string;
  processedDate?: string;
  summary?: string;
}

export interface StudentLunchHistoryItemDto {
  date: string;
  isActive: boolean;
  isWaitlisted: boolean;
  cancellationSource?: string;
}

export interface StudentLunchHistorySummaryDto {
  activeRegistrationsCount: number;
  cancelledCount: number;
  waitlistedCount: number;
  recentRegistrations: StudentLunchHistoryItemDto[];
}

export interface StudentAuditHistoryItemDto {
  timestamp: string;
  action: string;
  actorName?: string;
  oldValues?: string;
  newValues?: string;
}

export interface StudentHistoryDto {
  studentId: number;
  studentCode: string;
  fullName: string;
  status: string;
  enrollmentDate: string;
  enrollmentHistory: StudentEnrollmentHistoryItemDto[];
  attendanceSummary: StudentAttendanceHistorySummaryDto;
  requests: StudentRequestHistoryItemDto[];
  lunchSummary: StudentLunchHistorySummaryDto;
  auditLogs: StudentAuditHistoryItemDto[];
}
