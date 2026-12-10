// UC-67 Create Parent Accounts (OVR-25): Office Staff create the accounts directly; the System Administrator reads the
// list of created accounts. UC-11 A2 (OVR-21): Office Staff change a Parent account's email, with no review.

/** Outcome of one guardian row; Active is shown once the holder has set the password. */
export type ParentAccountRowStatus = 'AccountCreated' | 'Active' | 'NotCreated' | 'EmailFailed';

export interface GuardianWithoutAccountDto {
  guardianId: number;
  fullName: string;
  email?: string;
  phoneNumber?: string;
  students: string[];
  checkResult: string;
  checkMessage?: string;
  /** True when every check passed, so Office Staff can select the guardian. */
  canCreate: boolean;
}

export interface AccountRequestRowCheckDto {
  guardianId: number;
  fullName: string;
  email?: string;
  checkResult: string;
  message?: string;
  passed: boolean;
}

/** UC-67 step 4: the guardians Office Staff confirmed, and where they were selected. */
export interface CreateParentAccountsDto {
  guardianIds: number[];
  source: 'Manual' | 'Import';
  sourceReference?: string;
}

/** One guardian row of a creation: the step 6 result and a row of the created accounts list. */
export interface ParentAccountRowDto {
  itemId: number;
  creationId: number;
  guardianId: number;
  guardianName: string;
  /** The guardian record's email at creation time. */
  email?: string;
  /** The guardian record's email now (it may have been corrected, UC-11 A1). */
  currentEmail?: string;
  students: string[];
  status: ParentAccountRowStatus;
  checkResult?: string;
  reason?: string;
  createdUserId?: number;
  createdByName: string;
  createdAt: string;
  source: 'Manual' | 'Import';
  sourceReference?: string;
}

export interface CreateParentAccountsResultDto {
  creationId: number;
  /** Accounts created, those whose activation email failed included. */
  created: number;
  emailFailed: number;
  notCreated: number;
  rows: ParentAccountRowDto[];
}

export const PARENT_ACCOUNT_STATUS: Record<ParentAccountRowStatus, { label: string; badge: string }> = {
  AccountCreated: { label: 'Đã tạo, chờ kích hoạt', badge: 'badge badge--amber' },
  Active: { label: 'Đã kích hoạt', badge: 'badge badge--mint' },
  NotCreated: { label: 'Không tạo', badge: 'badge badge--pink' },
  EmailFailed: { label: 'Lỗi gửi email kích hoạt', badge: 'badge badge--pink' },
};

export const SOURCE_LABEL: Record<ParentAccountRowDto['source'], string> = {
  Manual: 'Chọn trên danh sách',
  Import: 'Từ kết quả nhập Excel',
};

/** A Parent account with its guardian record, on the email change tab (UC-11 A2). */
export interface GuardianWithAccountDto {
  guardianId: number;
  userId: number;
  fullName: string;
  currentEmail: string;
  phoneNumber?: string;
  accountStatus: string;
  students: string[];
  /** The new email of a change whose confirmation link is still open. */
  pendingNewEmail?: string;
}

/** UC-11 A2: the new email for the Parent account of a guardian record (BR-69). */
export interface ChangeParentEmailDto {
  guardianId: number;
  newEmail: string;
}
