// Không dùng enum (erasableSyntaxOnly) -> const object + union type cùng tên
export const AttendanceStatus = {
  Present: 'Present',
  Late: 'Late',
  ExcusedAbsence: 'ExcusedAbsence',
  UnexcusedAbsence: 'UnexcusedAbsence',
} as const;
export type AttendanceStatus = (typeof AttendanceStatus)[keyof typeof AttendanceStatus];

export type RequestStatus = 'Submitted' | 'UnderReview' | 'Approved' | 'Rejected' | 'Cancelled' | 'NeedMoreInfo';
export type AttendanceSession = 'Morning' | 'Afternoon';
export type LeaveSession = 'Morning' | 'Afternoon' | 'FullDay';
export type LunchCancellationSource = 'Parent' | 'Leave' | 'Attendance' | 'Staff';
export type SheetLockReason = 'PastDay' | 'NotAssigned' | 'NonSchoolDay' | 'Future' | 'EmptyRoster' | 'AlreadySubmitted';
export type ReattendanceRequestStatus = 'Pending' | 'Unlocked' | 'Completed' | 'Rejected';

export interface ReattendanceRequest {
  id: number;
  classId: number;
  className: string;
  date: string;
  session: AttendanceSession;
  requestedByUserId: number | null;
  requesterName: string;
  reason: string;
  status: ReattendanceRequestStatus;
  reviewedByUserId: number | null;
  reviewedByName: string | null;
  reviewNote: string | null;
  createdAt: string;
  unlockedAt: string | null;
  completedAt: string | null;
}

export interface TeacherClassOption {
  classId: number;
  className: string;
  grade: number;
  schoolYearName?: string | null;
  studentCount?: number;
  accessReason: 'Homeroom' | 'FirstPeriod' | 'SchoolAdmin';
  isSubmitted: boolean;
}

export interface LeaveIndicator {
  leaveRequestId: number;
  /** The id of the request itself, to open it from the attendance sheet (OVR-74). */
  administrativeRequestId: number;
  requestNumber: string;
  status: RequestStatus;
  startDate: string;
  endDate: string;
  session: LeaveSession;
  reason: string;
}

export interface AttendanceSheetEntry {
  studentId: number;
  studentCode: string;
  fullName: string;
  avatarUrl: string | null;
  recordId: number | null;
  status: AttendanceStatus | null;
  suggestedStatus: AttendanceStatus;
  remarks: string | null;
  leave: LeaveIndicator | null;
  hasLunch: boolean;
  lunchCancelledBy: LunchCancellationSource | null;
  /** OVR-10 (UC-24 A1): contact notes of the record, newest first; empty for roles that may not see them. */
  contactNotes: AbsenceContactNote[];
}

export interface AttendanceSummary {
  total: number;
  present: number;
  late: number;
  excusedAbsence: number;
  unexcusedAbsence: number;
  notMarked: number;
}

export interface AttendanceSheet {
  classId: number;
  className: string;
  date: string;
  session: AttendanceSession;
  isSchoolDay: boolean;
  canEdit: boolean;
  lockReason: SheetLockReason | null;
  submittedAt: string | null;
  submittedByName: string | null;
  lastUpdatedAt: string | null;
  isReattendanceUnlocked?: boolean;
  unlockNote?: string | null;
  unlockedByName?: string | null;
  unlockedAt?: string | null;
  hasPendingReattendanceRequest?: boolean;
  pendingReattendanceReason?: string | null;
  pendingReattendanceRequestedAt?: string | null;
  entries: AttendanceSheetEntry[];
  summary: AttendanceSummary;
}

export interface DailyAttendanceEntry {
  studentId: number;
  status: AttendanceStatus;
  remarks: string | null;
}

export interface SubmitAttendanceSheetPayload {
  date: string; // yyyy-MM-dd
  session: AttendanceSession;
  entries: DailyAttendanceEntry[];
  correctionReason?: string | null;
}

export interface CorrectAttendancePayload {
  status: AttendanceStatus;
  remarks: string | null;
  correctionReason: string;
}

export interface AttendanceSubmitResult {
  summary: AttendanceSummary;
  lunchDeductedCount: number;
  lunchRestoredCount: number;
  lunchRestoreSkippedCount: number;
  warnings: string[];
}

// ===== OVR-10: contact notes on unexcused absences (UC-24 A1, A2; BR-62) =====
export type ContactChannel = 'Phone' | 'Zalo' | 'InPerson' | 'Other';
export type ContactOutcome = 'Reached' | 'NotReached';

export interface AbsenceContactNote {
  id: number;
  attendanceRecordId: number;
  contactedAt: string; // UTC
  channel: ContactChannel;
  outcome: ContactOutcome;
  note: string;
  createdByUserId: number;
  createdByName: string | null;
  createdAt: string; // UTC
  isSuperseded: boolean;
  supersededAt: string | null; // UTC
  supersededByName: string | null;
  supersedeReason: string | null;
  /** The current user may mark the note superseded (its author or Office Staff, note in effect). */
  canSupersede: boolean;
}

export interface CreateContactNotePayload {
  contactedAt: string; // ISO, UTC
  channel: ContactChannel | null;
  outcome: ContactOutcome | null;
  note: string;
}

/** An unexcused absence with no contact note in effect (UC-24 A2). */
export interface AbsenceWithoutContactNote {
  recordId: number;
  studentId: number;
  studentCode: string;
  fullName: string;
  classId: number;
  className: string;
  grade: number;
  homeroomTeacherName: string | null;
  date: string;
  session: AttendanceSession;
  remarks: string | null;
  supersededNoteCount: number;
}

export interface AttendanceDay {
  date: string;
  session: AttendanceSession;
  status: AttendanceStatus;
  remarks: string | null;
  leaveRequestNumber: string | null;
}

export interface StudentAttendanceHistory {
  studentId: number;
  fullName: string;
  className: string | null;
  from: string;
  to: string;
  days: AttendanceDay[];
  summary: AttendanceSummary;
}

export interface StudentAttendanceRow {
  studentId: number;
  studentCode: string;
  fullName: string;
  present: number;
  late: number;
  excusedAbsence: number;
  unexcusedAbsence: number;
  notMarked?: number;
}

export interface ClassAttendanceSummary {
  classId: number;
  className: string;
  from: string;
  to: string;
  schoolDays: number;
  totals: AttendanceSummary;
  attendanceRate: number;
  students: StudentAttendanceRow[];
}

export interface ClassMatrixCell {
  date: string;
  session: AttendanceSession;
  status: AttendanceStatus;
  remarks: string | null;
  leaveRequestNumber: string | null;
}

export interface ClassMatrixStudent {
  studentId: number;
  studentCode: string;
  fullName: string;
  joinedDate: string;
  present: number;
  late: number;
  excusedAbsence: number;
  unexcusedAbsence: number;
  cells: ClassMatrixCell[];
}

export interface ClassAttendanceMatrix {
  classId: number;
  className: string;
  from: string;
  to: string;
  dates: string[];
  students: ClassMatrixStudent[];
}
