import type { ImportMessageDto } from './import.types';
// UC-69 Import Class Assignments

// Import workflow: planned redesign, see docs/import-workflow-redesign.md. Do not change the import flow, its
// validation messages or its result model unless the team agreed on the task; keep the rules listed there.
export type ClassImportMode = 'Replace' | 'Merge';

export interface ClassImportClassRowDto {
  rowNumber: number;
  className: string;
  grade: string;
  homeroomTeacherCode?: string | null;
  isValid: boolean;
  errors: string[];
}

export interface ClassImportStudentRowDto {
  rowNumber: number;
  studentCode: string;
  fullName?: string | null;
  className: string;
  /** The age differs from the standard age of the class's grade (OVR-23, BR-79): a warning to acknowledge. */
  hasAgeWarning?: boolean;
  isValid: boolean;
  errors: string[];
}

export interface ClassImportRowsDto {
  mode: ClassImportMode;
  /** OVR-23 (BR-79): Office Staff acknowledged every age warning of the preview. */
  ageWarningsAcknowledged?: boolean;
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
  mode: ClassImportMode;
  isReimport: boolean;
  classes: ClassImportClassRowDto[];
  students: ClassImportStudentRowDto[];
  classSummaries: ClassImportClassSummaryDto[];
  diff: ClassImportDiffDto;
  warnings: string[];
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
