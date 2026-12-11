import type { ImportMode } from '../../types/import.types';
import { apiClient } from '../apiClient';
import type { ApiResponse, PaginatedResult } from '../../types/common.types';
import type {
  CreateStudentDto,
  DuplicateCheckResultDto,
  GuardianRecordDto,
  ImportStudentRowDto,
  LinkGuardianRequestDto,
  ImportStudentsConfirmDto,
  ImportStudentsResultDto,
  ResolveDuplicateStudentDto,
  StudentFilterDto,
  StudentProfileDto,
  UpdateStudentDto,
} from '../../types/student.types';

export const studentApi = {
  async getStudents(filter: StudentFilterDto = {}): Promise<ApiResponse<PaginatedResult<StudentProfileDto>>> {
    const res = await apiClient.get<ApiResponse<PaginatedResult<StudentProfileDto>>>('/students', {
      params: filter,
    });
    return res.data;
  },

  async getStudentProfile(id: number): Promise<ApiResponse<StudentProfileDto>> {
    const res = await apiClient.get<ApiResponse<StudentProfileDto>>(`/students/${id}`);
    return res.data;
  },

  async createStudent(payload: CreateStudentDto): Promise<ApiResponse<StudentProfileDto>> {
    const res = await apiClient.post<ApiResponse<StudentProfileDto>>('/students', payload);
    return res.data;
  },

  async updateStudent(id: number, payload: UpdateStudentDto): Promise<ApiResponse<StudentProfileDto>> {
    const res = await apiClient.put<ApiResponse<StudentProfileDto>>(`/students/${id}`, payload);
    return res.data;
  },

  async activateStudent(id: number): Promise<ApiResponse<boolean>> {
    const res = await apiClient.post<ApiResponse<boolean>>(`/students/${id}/activate`);
    return res.data;
  },

  /** UC-08 A2 (BR-81): deletes a student created by mistake, only while it has no history. */
  async deleteStudent(id: number): Promise<ApiResponse<boolean>> {
    const res = await apiClient.delete<ApiResponse<boolean>>(`/students/${id}`);
    return res.data;
  },

  async checkDuplicate(studentCode: string): Promise<ApiResponse<DuplicateCheckResultDto>> {
    const res = await apiClient.get<ApiResponse<DuplicateCheckResultDto>>('/students/check-duplicate', {
      params: { studentCode },
    });
    return res.data;
  },

  async resolveDuplicate(payload: ResolveDuplicateStudentDto): Promise<ApiResponse<StudentProfileDto>> {
    const res = await apiClient.post<ApiResponse<StudentProfileDto>>('/students/resolve-duplicate', payload);
    return res.data;
  },

  // Import workflow: planned redesign, see docs/import-workflow-redesign.md. Do not change the import flow, its
  // validation messages or its result model unless the team agreed on the task; keep the rules listed there.
  async parseExcel(file: File, mode: ImportMode): Promise<ApiResponse<ImportStudentRowDto[]>> {
    const formData = new FormData();
    formData.append('file', file);
    formData.append('mode', mode);
    const res = await apiClient.post<ApiResponse<ImportStudentRowDto[]>>('/students/import/parse', formData, {
      headers: { 'Content-Type': 'multipart/form-data' },
      timeout: 300000,
    });
    return res.data;
  },

  async confirmImport(payload: ImportStudentsConfirmDto): Promise<ApiResponse<ImportStudentsResultDto>> {
    const res = await apiClient.post<ApiResponse<ImportStudentsResultDto>>('/students/import/confirm', payload, {
      timeout: 300000,
    });
    return res.data;
  },

  // UC-10 Link or Unlink Guardian to Student
  async searchGuardianRecords(search: string): Promise<ApiResponse<GuardianRecordDto[]>> {
    const res = await apiClient.get<ApiResponse<GuardianRecordDto[]>>('/students/guardian-records', { params: { search } });
    return res.data;
  },

  async linkGuardian(studentId: number, payload: LinkGuardianRequestDto): Promise<ApiResponse<StudentProfileDto>> {
    const res = await apiClient.post<ApiResponse<StudentProfileDto>>(`/students/${studentId}/guardians`, payload);
    return res.data;
  },

  async updateGuardianLink(
    studentId: number,
    guardianId: number,
    payload: { relationship: number; isPrimaryContact: boolean },
  ): Promise<ApiResponse<StudentProfileDto>> {
    const res = await apiClient.put<ApiResponse<StudentProfileDto>>(`/students/${studentId}/guardians/${guardianId}`, payload);
    return res.data;
  },

  async unlinkGuardian(studentId: number, guardianId: number): Promise<ApiResponse<StudentProfileDto>> {
    const res = await apiClient.delete<ApiResponse<StudentProfileDto>>(`/students/${studentId}/guardians/${guardianId}`);
    return res.data;
  },

  async updateGuardianContact(
    guardianId: number,
    payload: {
      fullName: string;
      phoneNumber?: string;
      email?: string;
      occupation?: string;
      address?: string;
    },
  ): Promise<ApiResponse<GuardianRecordDto>> {
    const res = await apiClient.put<ApiResponse<GuardianRecordDto>>(`/students/guardians/${guardianId}`, payload);
    return res.data;
  },

  async getStudentHistory(studentId: number): Promise<ApiResponse<import('../../types/student.types').StudentHistoryDto>> {
    const res = await apiClient.get<ApiResponse<import('../../types/student.types').StudentHistoryDto>>(`/students/${studentId}/history`);
    return res.data;
  },

  /** The refused preview rows as a workbook to fix and import again (design B). */
  /**
   * OVR-17 option: the chosen file with the student and guardian names re-cased where only the capital letters were
   * wrong, checked, with a "Kết quả" column. Nothing is saved; the user reviews it and imports it again.
   */
  async downloadNameCaseReview(file: File, mode: ImportMode): Promise<Blob> {
    const formData = new FormData();
    formData.append('file', file);
    formData.append('mode', mode);
    const res = await apiClient.post('/students/import/normalize-names', formData, {
      headers: { 'Content-Type': 'multipart/form-data' },
      responseType: 'blob',
      timeout: 300000,
    });
    return res.data;
  },

  async downloadInvalidRows(rows: ImportStudentRowDto[]): Promise<Blob> {
    const res = await apiClient.post('/students/import/invalid-rows', rows, { responseType: 'blob' });
    return res.data;
  },

  async downloadTemplate(): Promise<Blob> {
    const res = await apiClient.get('/students/import/template', {
      responseType: 'blob',
    });
    return res.data;
  },
};
