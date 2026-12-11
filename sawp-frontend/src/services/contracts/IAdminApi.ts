import type { StaffImportConfirmDto, StaffImportResultDto, StaffImportRowDto } from '../../types/import.types';
import type { ApiResponse, PaginatedResult } from '../../types/common.types';
import type {
  AdminUserProfileLinkInfoDto,
  AdminUserDto,
  AdminUserQuery,
  CreateUserPayload,
  RoleOptionDto,
  RolePermissionMatrixDto,
  SchoolCalendarDayDto,
  UpdateCalendarDayPayload,
  UpdateCalendarRangePayload,
} from '../../types/admin.types';

export interface IAdminApi {
  getUsers(query: AdminUserQuery): Promise<ApiResponse<PaginatedResult<AdminUserDto>>>;
  getStaff(query: AdminUserQuery): Promise<ApiResponse<PaginatedResult<AdminUserDto>>>;
  getRoles(): Promise<ApiResponse<RoleOptionDto[]>>;
  createUser(payload: CreateUserPayload): Promise<ApiResponse<AdminUserDto>>;
  /** Add or correct the staff code, position and department of a staff account. */
  updateStaffProfile(
    userId: number,
    fields: { staffCode?: string; position?: string; department?: string },
  ): Promise<ApiResponse<AdminUserDto>>;
  updateUserRoles(userId: number, roles: string[]): Promise<ApiResponse<AdminUserDto>>;
  updateUserStatus(userId: number, isActive: boolean): Promise<ApiResponse<boolean>>;
  deleteUser(userId: number): Promise<ApiResponse<boolean>>;
  resendActivationLink(userId: number): Promise<ApiResponse<boolean>>;
  changeUserEmail(userId: number, newEmail: string): Promise<ApiResponse<boolean>>;
  downloadStaffImportTemplate(): Promise<Blob>;
  previewStaffImport(file: File): Promise<ApiResponse<StaffImportRowDto[]>>;
  confirmStaffImport(payload: StaffImportConfirmDto): Promise<ApiResponse<StaffImportResultDto>>;
  downloadStaffInvalidRows(rows: StaffImportRowDto[]): Promise<Blob>;
  getCalendarDays(month?: string, schoolYearId?: number): Promise<ApiResponse<SchoolCalendarDayDto[]>>;
  upsertCalendarDay(payload: UpdateCalendarDayPayload): Promise<ApiResponse<SchoolCalendarDayDto>>;
  upsertCalendarRange(payload: UpdateCalendarRangePayload): Promise<ApiResponse<SchoolCalendarDayDto[]>>;

  // GAP-05: UC-54..UC-57
  getPermissionsMatrix(): Promise<ApiResponse<RolePermissionMatrixDto>>;
  updateRolePermissions(roleId: number, grantedPermissionCodes: string[]): Promise<ApiResponse<boolean>>;
  /** The guardian record or staff profile an account is linked to (read only, OVR-61). */
  getUserProfileLinks(userId: number): Promise<ApiResponse<AdminUserProfileLinkInfoDto>>;
}
