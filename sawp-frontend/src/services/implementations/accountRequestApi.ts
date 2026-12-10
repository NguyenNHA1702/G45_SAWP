import { apiClient } from '../apiClient';
import { unwrap } from '../../utils/apiError';
import type { ApiResponse, PaginatedResult } from '../../types/common.types';
import type {
  AccountRequestRowCheckDto,
  CreateParentAccountsDto,
  CreateParentAccountsResultDto,
  EmailChangeRequestDto,
  GuardianWithAccountDto,
  GuardianWithoutAccountDto,
  ParentAccountRowDto,
} from '../../types/accountRequest.types';

/**
 * UC-67 Create Parent Accounts (Office Staff) and the read-only list of created accounts (System Administrator), plus
 * the Parent email change requests. Errors are thrown with the API's message (asApiError).
 */
export const accountRequestApi = {
  guardiansWithoutAccountPaged: (search?: string, pageIndex = 1, pageSize = 25): Promise<ApiResponse<PaginatedResult<GuardianWithoutAccountDto>>> =>
    unwrap(apiClient.get('/account-requests/guardians-without-account/paged', {
      params: { ...(search ? { search } : {}), pageIndex, pageSize },
    })),

  checkRows: (guardianIds: number[]): Promise<ApiResponse<AccountRequestRowCheckDto[]>> =>
    unwrap(apiClient.post('/account-requests/check', { guardianIds })),

  createAccounts: (payload: CreateParentAccountsDto): Promise<ApiResponse<CreateParentAccountsResultDto>> =>
    unwrap(apiClient.post('/account-requests', payload)),

  /** Office Staff get the rows they created; the System Administrator gets every row. */
  createdPaged: (search?: string, pageIndex = 1, pageSize = 20): Promise<ApiResponse<PaginatedResult<ParentAccountRowDto>>> =>
    unwrap(apiClient.get('/account-requests/created/paged', {
      params: { ...(search ? { search } : {}), pageIndex, pageSize },
    })),

  resendActivation: (itemId: number, email?: string): Promise<ApiResponse<ParentAccountRowDto>> =>
    unwrap(apiClient.post(`/account-requests/items/${itemId}/resend-activation`, { email })),

  guardiansWithAccountPaged: (search?: string, pageIndex = 1, pageSize = 25): Promise<ApiResponse<PaginatedResult<GuardianWithAccountDto>>> =>
    unwrap(apiClient.get('/account-requests/guardians-with-account/paged', {
      params: { ...(search ? { search } : {}), pageIndex, pageSize },
    })),

  createEmailChange: (payload: { guardianId: number; newEmail: string; reason: string }): Promise<ApiResponse<EmailChangeRequestDto>> =>
    unwrap(apiClient.post('/account-requests/email-change', payload)),

  myEmailChangePaged: (pageIndex = 1, pageSize = 20): Promise<ApiResponse<PaginatedResult<EmailChangeRequestDto>>> =>
    unwrap(apiClient.get('/account-requests/email-change/mine', { params: { pageIndex, pageSize } })),

  reviewEmailChangePaged: (status?: string, search?: string, pageIndex = 1, pageSize = 20): Promise<ApiResponse<PaginatedResult<EmailChangeRequestDto>>> =>
    unwrap(apiClient.get('/account-requests/email-change/review', {
      params: { ...(status ? { status } : {}), ...(search ? { search } : {}), pageIndex, pageSize },
    })),

  decideEmailChange: (id: number, decision: { approve: boolean; rejectReason?: string }): Promise<ApiResponse<EmailChangeRequestDto>> =>
    unwrap(apiClient.post(`/account-requests/email-change/${id}/decide`, decision)),

  resendEmailChangeLink: (id: number): Promise<ApiResponse<boolean>> =>
    unwrap(apiClient.post(`/account-requests/email-change/${id}/resend`)),
};
