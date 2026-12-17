import type { ImportMessageDto } from './import.types';
// UC-21 Import Class Assignments

// Import workflow: planned redesign, see docs/import-workflow-redesign.md. Do not change the import flow, its
// validation messages or its result model unless the team agreed on the task; keep the rules listed there.
// OVR-56: one mode; the file replaces the Draft school year's classes and class assignments.

export interface ClassImportClassRowDto {
  rowNumber: number;
  className: string;
  grade: string;
  homeroomTeacherCode?: string | null;
  isValid: boolean;
  /** No longer sent by the server (the texts are in messages); kept for older answers. */
  errors?: string[];
  /** The same errors with the column each one is about (OVR-53), so the result file marks the cell. */
  messages?: ImportMessageDto[];
}

export interface ClassImportStudentRowDto {
  rowNumber: number;
  studentCode: string;
  fullName?: string | null;
  className: string;
  /** The age differs from the standard age of the class's grade (OVR-23, BR-79): a warning to acknowledge. */
  hasAgeWarning?: boolean;
  isValid: boolean;
  /** No longer sent by the server (the texts are in messages); kept for older answers. */
  errors?: string[];
  /** The same errors with the column each one is about (OVR-53), so the result file marks the cell. */
  messages?: ImportMessageDto[];
}

/** One student of the file whose age differs from the standard age of the class's grade (OVR-23, BR-79). */
export interface ClassImportAgeWarningDto {
  studentCode: string;
  fullName: string;
  className: string;
  /** MSG99 (older than the grade) or MSG324 (younger than the grade). */
  messageCode: string;
  /** The warning text with its values filled in; students with the same text are shown together. */
  text: string;
}

export interface ClassImportRowsDto {
  /** UC-21 step 4 (OVR-23, OVR-53): Office Staff acknowledged every warning of the preview (ages, capacity, empty classes). */
  warningsAcknowledged?: boolean;
  classes: ClassImportClassRowDto[];
  students: ClassImportStudentRowDto[];
}

export interface ClassImportClassSummaryDto {
  className: string;
  grade: number;
  isNew: boolean;
  studentCount: number;
  capacity: number;
  homeroomTeacherCode?: string | null;
  homeroomTeacherName?: string | null;
  isChanged: boolean;
  isRemoved: boolean;
  studentCodes: string[];
}

export interface ClassImportStudentChangeDto {
  studentCode: string;
  fullName: string;
  fromClass?: string | null;
  toClass?: string | null;
}

export interface ClassImportTeacherChangeDto {
  className: string;
  fromTeacher?: string | null;
  toTeacher?: string | null;
}

export interface ClassImportDiffDto {
  classesAdded: string[];
  classesRemoved: string[];
  studentsAdded: ClassImportStudentChangeDto[];
  studentsRemoved: ClassImportStudentChangeDto[];
  studentsMoved: ClassImportStudentChangeDto[];
  teacherChanges: ClassImportTeacherChangeDto[];
}

export interface ClassImportPreviewDto {
  schoolYearId: number;
  schoolYearName: string;
  isReimport: boolean;
  classes: ClassImportClassRowDto[];
  students: ClassImportStudentRowDto[];
  classSummaries: ClassImportClassSummaryDto[];
  diff: ClassImportDiffDto;
  /** Every warning as one sentence each: the class warnings, then the age warnings. */
  warnings: string[];
  /** The class warnings only: a class larger than its capacity, a class without students (OVR-53). */
  classWarnings?: string[];
  /** The age warnings (OVR-23, BR-79), one per student, so the screen can group the students under each warning text. */
  ageWarnings?: ClassImportAgeWarningDto[];
  validClassRows: number;
  invalidClassRows: number;
  validStudentRows: number;
  invalidStudentRows: number;
}

export interface ClassImportResultDto {
  classesCreated: number;
  classesRemoved: number;
  studentsAdded: number;
  studentsMoved: number;
  studentsRemoved: number;
  teacherChanges: number;
  classesToReview: number;
  skippedRows: number;
  errors: string[];
  warnings: string[];
  /** Every row of both sheets as checked at the confirm step: valid rows were imported (for the result file). */
  classes?: ClassImportClassRowDto[];
  students?: ClassImportStudentRowDto[];
}

/** Rows to write into a class import result file, per sheet (backend `ClassImportWorkbookDto`). */
export interface ClassImportWorkbookDto {
  classes: ImportInvalidRowDto[];
  students: ImportInvalidRowDto[];
}

/** A row for a result file: the cell values in template order and the row's messages. */
export interface ImportInvalidRowDto {
  rowNumber: number;
  values: string[];
  messages: ImportMessageDto[];
}
