// Import workflow: planned redesign, see docs/import-workflow-redesign.md. Do not change the import flow, its
// validation messages or its result model unless the team agreed on the task; keep the rules listed there.

/** Severity of an import message (backend `ImportSeverities`). */
export type ImportSeverity = 'Error' | 'Warning' | 'Info';

/** What happens to one import row (backend `ImportRowOutcomes`). */
export type ImportRowOutcome = 'Create' | 'Reuse' | 'Warning' | 'Duplicate' | 'Error' | 'Update' | 'NoChange';

/** OVR-13: the mode picked before uploading (no combined mode). */
export type ImportMode = 'New' | 'Update';

/** One finding about an import row: the template column, the value as typed, the SRS message id if any. */
export interface ImportMessageDto {
  severity: ImportSeverity;
  column?: string | null;
  value?: string | null;
  code?: string | null;
  text: string;
  /**
   * Where the values of the file are in `text` (start and length, in string units), set by the server: the web client
   * shows them as keys without searching the text. None when the text marks no value (then the values are searched).
   */
  keys?: ImportTextKey[] | null;
}

/** One value of the file inside a message text (backend `ImportTextKey`). */
export interface ImportTextKey {
  start: number;
  length: number;
}

/** What the confirm step did with one row it was sent (backend `ImportRowResultDto`). */
export interface ImportRowResultDto {
  rowNumber: number;
  key: string;
  imported: boolean;
  messages: ImportMessageDto[];
}

/** One row of the staff import file, as typed, with its result (backend `StaffImportRowDto`). */
export interface StaffImportRowDto {
  rowNumber: number;
  fullName: string;
  email: string;
  phoneNumber?: string | null;
  role: string;
  staffCode?: string | null;
  position?: string | null;
  department?: string | null;
  isValid: boolean;
  outcome: ImportRowOutcome;
  messages: ImportMessageDto[];
}

export interface StaffImportConfirmDto {
  rows: StaffImportRowDto[];
  /** "Kích hoạt tài khoản ngay": Pending Activation with an activation link instead of Disabled. */
  enableNow: boolean;
  /** BR-77: the Administrator has read the warnings of the file (for example MSG338) and imports it anyway. */
  warningsAcknowledged: boolean;
}

export interface StaffImportResultDto {
  createdCount: number;
  skippedCount: number;
  enableNow: boolean;
  activationLinksNotSent: string[];
  rows: StaffImportRowDto[];
}
