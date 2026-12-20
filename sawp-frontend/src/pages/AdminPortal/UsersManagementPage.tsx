import { useNavigate } from 'react-router';
import { useCallback, useEffect, useState } from 'react';
import {
  Link2,
  Lock,
  Mail,
  Pencil,
  Plus,
  RefreshCw,
  Search,
  Shield,
  Trash2,
  Unlock,
  Upload,
  UserCog,
  X,
} from 'lucide-react';
import toast from 'react-hot-toast';
import { getAuthUser } from '../../services/apiClient';
import { adminApi } from '../../services/implementations/adminApi';
import { ProfileLinkModal } from '../../components/admin/ProfileLinkModal';
import { UserRole, type AdminUserDto, type RoleOptionDto } from '../../types/admin.types';
import { getSystemMessage, SYSTEM_MESSAGES, MSG65_PLACEHOLDER_ROLES } from '../../constants/messages';
import { useConfirm } from '../../contexts/ConfirmContext';
import {
  STAFF_DEPARTMENT_MAX_LENGTH,
  STAFF_POSITION_MAX_LENGTH,
  validateEmailAddress,
  validateOptionalText,
  validatePersonFullName,
  validatePhoneNumber,
  validateStaffCode,
} from '../../utils/validation';
import { CustomSelect } from '../../components/common/CustomSelect';
import NameCaseHint from '../../components/common/NameCaseHint';

/** Account state (BR-63): Pending Activation is neither active nor locked. */
const STATUS_BADGE: Record<AdminUserDto['status'], { label: string; className: string }> = {
  Active: { label: 'Hoạt động', className: 'badge badge--mint' },
  PendingActivation: { label: 'Chờ kích hoạt', className: 'badge badge--amber' },
  Deactivated: { label: 'Đã khóa', className: 'badge badge--pink' },
};

export default function UsersManagementPage() {
  const navigate = useNavigate();
  const [users, setUsers] = useState<AdminUserDto[]>([]);
  const [roles, setRoles] = useState<RoleOptionDto[]>([]);
  const [loading, setLoading] = useState(true);
  const [pageIndex, setPageIndex] = useState(1);
  const [totalPages, setTotalPages] = useState(0);
  const [totalCount, setTotalCount] = useState(0);

  const [searchInput, setSearchInput] = useState('');
  const [searchQuery, setSearchQuery] = useState('');
  const [roleFilter, setRoleFilter] = useState('');
  const [statusFilter, setStatusFilter] = useState<string>('');

  // Create modal
  const [showCreateModal, setShowCreateModal] = useState(false);
  const [newFullName, setNewFullName] = useState('');
  const [newEmail, setNewEmail] = useState('');
  const [newPhone, setNewPhone] = useState('');
  // UC-54 step 3: one initial role per new account, EnableNow unchecked by default
  const [newRole, setNewRole] = useState<string>(UserRole.Teacher);
  const [enableNow, setEnableNow] = useState<boolean>(false);
  // OVR-54: optional staff profile fields, as in the staff import; empty fields stay empty
  const [newStaffCode, setNewStaffCode] = useState('');
  const [newPosition, setNewPosition] = useState('');
  const [newDepartment, setNewDepartment] = useState('');

  // UC-54 A8 (OVR-66): the staff profile edit of one staff account
  const [staffEditUser, setStaffEditUser] = useState<AdminUserDto | null>(null);
  const [staffEditCode, setStaffEditCode] = useState('');
  const [staffEditPosition, setStaffEditPosition] = useState('');
  const [staffEditDepartment, setStaffEditDepartment] = useState('');

  // Edit roles modal
  const [editingRolesUser, setEditingRolesUser] = useState<AdminUserDto | null>(null);
  const [selectedRoles, setSelectedRoles] = useState<string[]>([]);

  // Reset password modal

  // Change email modal (BR-69, UC-54 A2: staff only, excluding self & Parents)
  const [emailChangeUser, setEmailChangeUser] = useState<AdminUserDto | null>(null);
  const [emailChangeVal, setEmailChangeVal] = useState('');

  // Profile link window, read only (OVR-61)
  const [linkingUser, setLinkingUser] = useState<AdminUserDto | null>(null);

  // The email address of the signed-in administrator (OVR-09: the email is the sign-in name).
  let currentUserEmail = '';
  try {
    const signedInUser = JSON.parse(getAuthUser() ?? '{}');
    if (typeof signedInUser?.email === 'string') {
      currentUserEmail = signedInUser.email;
    }
  } catch {
    currentUserEmail = '';
  }

  /** True when the row is the administrator's own account (it cannot be disabled, deleted or reset here). */
  function isOwnAccount(user: AdminUserDto): boolean {
    return currentUserEmail !== '' && user.email.toLowerCase() === currentUserEmail.toLowerCase();
  }

  const confirm = useConfirm();
  const formatMsg65 = (roleText: string) =>
    SYSTEM_MESSAGES.MSG65.content.replace(MSG65_PLACEHOLDER_ROLES, roleText);


  const loadData = useCallback(async () => {
    setLoading(true);
    try {
      const [usersRes, rolesRes] = await Promise.all([
        adminApi.getUsers({
          pageIndex,
          pageSize: 15,
          role: roleFilter || undefined,
          status: (statusFilter || undefined) as 'Active' | 'PendingActivation' | 'Deactivated' | undefined,
          search: searchQuery || undefined,
        }),
        adminApi.getRoles(),
      ]);

      if (usersRes.success && usersRes.data) {
        setUsers(usersRes.data.items);
        setTotalPages(usersRes.data.totalPages);
        setTotalCount(usersRes.data.totalCount);
      }
      if (rolesRes.success && rolesRes.data) {
        setRoles(rolesRes.data);
      }
    } catch {
      toast.error(getSystemMessage('MSG50')?.content || 'Đã xảy ra lỗi hệ thống.');
    } finally {
      setLoading(false);
    }
  }, [pageIndex, roleFilter, statusFilter, searchQuery]);

  useEffect(() => {
    loadData();
  }, [loadData]);

  const showApiError = (code: string | null, fallback: string, errors?: string[] | null) => {
    const sysMsg = code ? getSystemMessage(code)?.content : undefined;
    toast.error(errors?.[0] || sysMsg || fallback);
  };

  const handleCreateUser = async (e: React.FormEvent) => {
    e.preventDefault();
    const validationErr =
      validatePersonFullName(newFullName) ||
      validateEmailAddress(newEmail, true) ||
      validatePhoneNumber(newPhone) ||
      // OVR-66 (BR-83): a Teacher account needs a staff code in the fixed format
      validateStaffCode(newStaffCode, newRole === UserRole.Teacher) ||
      validateOptionalText(newPosition, 'chức vụ', STAFF_POSITION_MAX_LENGTH) ||
      validateOptionalText(newDepartment, 'tổ / bộ phận', STAFF_DEPARTMENT_MAX_LENGTH);
    if (validationErr) {
      toast.error(validationErr);
      return;
    }

    if (enableNow && !(await confirm({ title: 'Kích hoạt tài khoản ngay', body: formatMsg65(newRole) }))) {
      return;
    }

    try {
      const res = await adminApi.createUser({
        fullName: newFullName.trim(), // OVR-16: trimmed only, never collapsed
        email: newEmail.trim(),
        phoneNumber: newPhone.trim() || undefined,
        roles: [newRole],
        enableNow,
        staffCode: newStaffCode.trim() || undefined,
        position: newPosition.trim() || undefined,
        department: newDepartment.trim() || undefined,
      });
      if (res.success) {
        toast.success(getSystemMessage('MSG38')?.content || res.message);
        // The account exists, but the activation email could not be sent (MSG59)
        res.errors?.forEach((m) => toast.error(m, { duration: 8000 }));
        setShowCreateModal(false);
        setNewFullName('');
        setNewEmail('');
        setNewPhone('');
        setNewRole(UserRole.Teacher);
        setEnableNow(false);
        setNewStaffCode('');
        setNewPosition('');
        setNewDepartment('');
        loadData();
      } else {
        showApiError(res.code, res.message, res.errors);
      }
    } catch (err: unknown) {
      const msg = (err as { response?: { data?: { message?: string; errors?: string[] } } })?.response?.data;
      toast.error(msg?.errors?.[0] || msg?.message || getSystemMessage('MSG01')?.content || 'Lỗi tạo tài khoản.');
    }
  };

  /** True for an account with a school staff role: Parent and System Administrator accounts have no staff profile to edit. */
  function isStaffAccount(user: AdminUserDto): boolean {
    let hasStaffRole = false;
    for (const role of user.roles) {
      if (role !== UserRole.Parent && role !== UserRole.Admin) {
        hasStaffRole = true;
      }
    }
    return hasStaffRole;
  }

  const openStaffEdit = (user: AdminUserDto) => {
    setStaffEditUser(user);
    setStaffEditCode(user.staffCode ?? '');
    setStaffEditPosition(user.position ?? '');
    setStaffEditDepartment(user.department ?? '');
  };

  // UC-54 A8 (OVR-66): the same checks as at creation; an empty field becomes empty
  const handleSaveStaffProfile = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!staffEditUser) return;
    const isTeacher = staffEditUser.roles.includes(UserRole.Teacher);
    const validationErr =
      validateStaffCode(staffEditCode, isTeacher) ||
      validateOptionalText(staffEditPosition, 'chức vụ', STAFF_POSITION_MAX_LENGTH) ||
      validateOptionalText(staffEditDepartment, 'tổ / bộ phận', STAFF_DEPARTMENT_MAX_LENGTH);
    if (validationErr) {
      toast.error(validationErr);
      return;
    }
    try {
      const res = await adminApi.updateStaffProfile(staffEditUser.id, {
        staffCode: staffEditCode.trim(),
        position: staffEditPosition.trim(),
        department: staffEditDepartment.trim(),
      });
      if (res.success) {
        toast.success(getSystemMessage('MSG47')?.content || res.message); // MSG47
        setStaffEditUser(null);
        loadData();
      } else {
        showApiError(res.code, res.message, res.errors);
      }
    } catch (err: unknown) {
      const msg = (err as { response?: { data?: { message?: string; errors?: string[] } } })?.response?.data;
      toast.error(msg?.errors?.[0] || msg?.message || getSystemMessage('MSG01')?.content || 'Không lưu được hồ sơ nhân sự.');
    }
  };

  const handleSaveRoles = async () => {
    if (!editingRolesUser) return;
    if (selectedRoles.length > 0 && !(await confirm({ title: 'Cập nhật vai trò', body: formatMsg65(selectedRoles.join(', ')) }))) {
      return;
    }
    try {
      const res = await adminApi.updateUserRoles(editingRolesUser.id, selectedRoles);
      if (res.success) {
        toast.success(getSystemMessage('MSG40')?.content || res.message);
        setEditingRolesUser(null);
        loadData();
      } else {
        showApiError(res.code, res.message, res.errors);
      }
    } catch (err: unknown) {
      const msg = (err as { response?: { data?: { message?: string; errors?: string[] } } })?.response?.data;
      toast.error(msg?.errors?.[0] || msg?.message || 'Không thể cập nhật vai trò.');
    }
  };

  const handleToggleStatus = async (user: AdminUserDto) => {
    const targetIsActive = user.status === 'Deactivated';
    const confirmText = targetIsActive
      ? formatMsg65(user.roles.join(', ') || 'Chưa phân vai trò')
      : `${getSystemMessage('MSG45')?.content || 'Bạn có chắc chắn muốn thực hiện thao tác này?'}\n(Khóa tài khoản ${user.email})`;
    if (!(await confirm({ title: targetIsActive ? 'Kích hoạt tài khoản' : 'Khóa tài khoản', body: confirmText }))) {
      return;
    }
    try {
      const res = await adminApi.updateUserStatus(user.id, targetIsActive);
      if (res.success) {
        toast.success(
          targetIsActive
            ? getSystemMessage('MSG08')?.content || 'Đã kích hoạt tài khoản.'
            : getSystemMessage('MSG39')?.content || 'Đã vô hiệu hóa tài khoản người dùng.'
        );
        loadData();
      } else {
        showApiError(res.code, res.message, res.errors);
      }
    } catch (err: unknown) {
      const msg = (err as { response?: { data?: { message?: string; errors?: string[] } } })?.response?.data;
      toast.error(msg?.errors?.[0] || msg?.message || 'Không thể đổi trạng thái tài khoản.');
    }
  };

  const handleResendActivation = async (user: AdminUserDto) => {
    try {
      const res = await adminApi.resendActivationLink(user.id);
      if (res.success) {
        toast.success(`Đã gửi lại liên kết kích hoạt tới ${user.email}.`);
      } else {
        showApiError(res.code, res.message, res.errors);
      }
    } catch (err: unknown) {
      const msg = (err as { response?: { data?: { message?: string; errors?: string[] } } })?.response?.data;
      toast.error(msg?.errors?.[0] || msg?.message || getSystemMessage('MSG59')?.content || 'Không gửi được email kích hoạt.');
    }
  };

  const handleDeleteUser = async (user: AdminUserDto) => {
    const confirmText = getSystemMessage('MSG45')?.content || 'Bạn có chắc chắn muốn thực hiện thao tác này?';
    if (!(await confirm({ title: 'Xóa tài khoản', body: `${confirmText}\n(Xóa vĩnh viễn tài khoản ${user.email})`, confirmText: 'Xóa' }))) {
      return;
    }
    try {
      const res = await adminApi.deleteUser(user.id);
      if (res.success) {
        toast.success(`Đã xóa tài khoản ${user.email}.`);
        loadData();
      } else {
        showApiError(res.code, res.message, res.errors);
      }
    } catch (err: unknown) {
      const msg = (err as { response?: { data?: { message?: string; errors?: string[] } } })?.response?.data;
      toast.error(msg?.errors?.[0] || msg?.message || 'Không thể xóa tài khoản.');
    }
  };

  return (
    <div style={{ display: 'flex', flexDirection: 'column', gap: 20 }}>
      {/* Header */}
      <div className="card" style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', flexWrap: 'wrap', gap: 12 }}>
        <div>
          <span className="badge badge--violet" style={{ marginBottom: 8 }}>
            <UserCog size={13} /> Quản trị hệ thống
          </span>
          <h1 style={{ margin: '4px 0 4px' }}>Quản lý Tài khoản & Phân quyền</h1>
          <p style={{ margin: 0, color: 'var(--text-secondary)', fontSize: 'var(--type-helper)' }}>
            Cấp tài khoản mới, phân quyền vai trò, khóa/mở khóa, đặt lại mật khẩu và nhập nhân sự Excel.
          </p>
        </div>

        <div style={{ display: 'flex', gap: 10, flexWrap: 'wrap' }}>
          {/* Import workflow: staff import with preview and confirm, see docs/import-workflow-redesign.md */}
          <button type="button" className="btn btn--secondary btn--sm" onClick={() => navigate('/admin/users/import')}>
            <Upload size={15} /> Nhập Nhân sự (.xlsx)
          </button>
          <button type="button" className="btn btn--primary btn--sm" onClick={() => setShowCreateModal(true)}>
            <Plus size={15} /> Tạo tài khoản
          </button>
        </div>
      </div>

      {/* Filters */}
      <div className="card">
        <form
          onSubmit={(e) => {
            e.preventDefault();
            const query = searchInput.trim();
            // The list reloads by itself when the page or the query changes; with the same ones, "Lọc" reloads it
            if (pageIndex === 1 && query === searchQuery) {
              void loadData();
              return;
            }
            setPageIndex(1);
            setSearchQuery(query);
          }}
          style={{ display: 'flex', gap: 12, flexWrap: 'wrap', alignItems: 'center' }}
        >
          <div style={{ position: 'relative', flex: '1 1 240px' }}>
            <Search size={16} style={{ position: 'absolute', left: 12, top: '50%', transform: 'translateY(-50%)', color: 'var(--text-secondary)' }} />
            <input
              type="text"
              className="input"
              style={{ paddingLeft: 36, width: '100%' }}
              placeholder="Tìm theo họ tên, email, SĐT..."
              value={searchInput}
              onChange={(e) => setSearchInput(e.target.value)}
            />
          </div>

          <CustomSelect
            className="input"
            style={{ width: 170 }}
            value={roleFilter}
            onChange={(e) => {
              setPageIndex(1);
              setRoleFilter(e.target.value);
            }}
          >
            <option value="">Tất cả vai trò</option>
            {roles.map((r) => (
              <option key={r.id} value={r.name}>{r.name}</option>
            ))}
          </CustomSelect>

          <CustomSelect
            className="input"
            style={{ width: 160 }}
            value={statusFilter}
            onChange={(e) => {
              setPageIndex(1);
              setStatusFilter(e.target.value);
            }}
          >
            <option value="">Mọi trạng thái</option>
            <option value="Active">Đang hoạt động</option>
            <option value="PendingActivation">Chờ kích hoạt</option>
            <option value="Deactivated">Đã khóa</option>
          </CustomSelect>

          <button type="submit" className="btn btn--primary btn--sm">Lọc</button>
          <button type="button" className="btn btn--secondary btn--sm" onClick={loadData} aria-label="Tải lại danh sách" title="Tải lại danh sách">
            <RefreshCw size={14} aria-hidden="true" />
          </button>
        </form>
      </div>

      {/* Table */}
      <div className="card" style={{ padding: 0, overflow: 'hidden' }}>
        {loading ? (
          <div style={{ padding: 40, textAlign: 'center', color: 'var(--text-secondary)' }}>Đang tải danh sách tài khoản...</div>
        ) : users.length === 0 ? (
          <div style={{ padding: 40, textAlign: 'center', fontWeight: 700 }}>
            {getSystemMessage('MSG43')?.content || 'Không có dữ liệu phù hợp để hiển thị.'}
          </div>
        ) : (
          <>
            <div className="desktop-table-wrap" style={{ overflowX: 'auto' }}>
              <table style={{ width: '100%', minWidth: 780, borderCollapse: 'collapse', fontSize: 'var(--type-helper)' }}>
                <thead>
                  <tr style={{ background: 'var(--color-muted)', borderBottom: 'var(--border)' }}>
                    <th style={{ padding: '12px 14px', textAlign: 'left', fontWeight: 800 }}>Tài khoản</th>
                    <th style={{ padding: '12px 14px', textAlign: 'left', fontWeight: 800 }}>Liên hệ</th>
                    <th style={{ padding: '12px 14px', textAlign: 'left', fontWeight: 800 }}>Vai trò</th>
                    <th style={{ padding: '12px 14px', textAlign: 'center', fontWeight: 800 }}>Trạng thái</th>
                    <th style={{ padding: '12px 14px', textAlign: 'center', fontWeight: 800 }}>Thao tác</th>
                  </tr>
                </thead>
                <tbody>
                  {users.map((u) => (
                    <tr key={u.id} style={{ borderBottom: '1px solid var(--color-border)' }}>
                      <td style={{ padding: '10px 14px' }}>
                        <div style={{ fontWeight: 700 }}>{u.fullName}</div>
                      </td>
                      <td style={{ padding: '10px 14px' }}>
                        <div style={{ wordBreak: 'break-word' }}>{u.email}</div>
                        {u.phoneNumber && <div style={{ fontSize: 'var(--type-helper)', color: 'var(--text-secondary)' }}>{u.phoneNumber}</div>}
                      </td>
                      <td style={{ padding: '10px 14px' }}>
                        <div style={{ display: 'flex', gap: 6, flexWrap: 'wrap' }}>
                          {u.roles.map((r) => (
                            <span key={r} className="badge badge--violet">{r}</span>
                          ))}
                        </div>
                      </td>
                      <td style={{ padding: '10px 14px', textAlign: 'center' }}>
                        <span className={STATUS_BADGE[u.status].className}>{STATUS_BADGE[u.status].label}</span>
                      </td>
                      <td style={{ padding: '10px 14px' }}>
                        <div style={{ display: 'flex', gap: 6, justifyContent: 'center', flexWrap: 'wrap' }}>
                          <button
                            type="button"
                            className="btn btn--secondary btn--sm"
                            disabled={isOwnAccount(u) || u.status === 'Active'}
                            title={
                              isOwnAccount(u)
                                ? 'Không thể tự sửa vai trò của chính mình'
                                : u.status === 'Active'
                                  ? (getSystemMessage('MSG64')?.content || 'Tài khoản đã kích hoạt/có dữ liệu liên kết')
                                  : 'Phân quyền vai trò'
                            }
                            onClick={() => {
                              setEditingRolesUser(u);
                              setSelectedRoles(u.roles);
                            }}
                          >
                            <Shield size={14} /> Quyền
                          </button>
                          <button
                            type="button"
                            className="btn btn--secondary btn--sm"
                            title="Xem hồ sơ người giám hộ hoặc nhân sự liên kết với tài khoản"
                            onClick={() => setLinkingUser(u)}
                          >
                            <Link2 size={14} /> Hồ sơ
                          </button>
                          {isStaffAccount(u) && (
                            <button
                              type="button"
                              className="btn btn--secondary btn--sm"
                              title="Sửa mã nhân viên, chức vụ và tổ / bộ phận"
                              aria-label={`Sửa hồ sơ nhân sự ${u.email}`}
                              onClick={() => openStaffEdit(u)}
                            >
                              <Pencil size={14} /> Sửa hồ sơ nhân sự
                            </button>
                          )}
                          {!u.roles.includes('Parent') && !isOwnAccount(u) && u.status !== 'Deactivated' && (
                            <button
                              type="button"
                              className="btn btn--secondary btn--sm"
                              title="Đổi email đăng nhập (gửi link xác nhận qua email mới)"
                              onClick={() => {
                                setEmailChangeUser(u);
                                setEmailChangeVal('');
                              }}
                            >
                              <Mail size={14} /> Đổi Email
                            </button>
                          )}
                          {u.status === 'PendingActivation' && (
                            <button
                              type="button"
                              className="btn btn--secondary btn--sm"
                              title="Gửi lại liên kết kích hoạt qua email"
                              onClick={() => handleResendActivation(u)}
                            >
                              <Mail size={14} /> Gửi lại link
                            </button>
                          )}
                          <button
                            type="button"
                            className="btn btn--secondary btn--sm"
                            disabled={isOwnAccount(u)}
                            title={
                              isOwnAccount(u)
                                ? 'Không thể tự khóa tài khoản đang đăng nhập'
                                : u.status === 'Deactivated'
                                  ? 'Mở khóa tài khoản'
                                  : 'Khóa tài khoản'
                            }
                            onClick={() => handleToggleStatus(u)}
                          >
                            {u.status === 'Deactivated' ? <Unlock size={14} /> : <Lock size={14} />}
                            {u.status === 'Deactivated' ? 'Mở' : 'Khóa'}
                          </button>
                          {(u.status === 'PendingActivation' || u.canDelete) && (
                            <button
                              type="button"
                              className="btn btn--secondary btn--sm"
                              style={{ color: 'var(--text-error)', borderColor: '#FCA5A5' }}
                              title="Xóa tài khoản chưa kích hoạt"
                              onClick={() => handleDeleteUser(u)}
                            >
                              <Trash2 size={14} /> Xóa
                            </button>
                          )}
                        </div>
                      </td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>

            {/* Mobile Card List (<= 768px) */}
            <div className="mobile-card-list" style={{ padding: 12 }}>
              {users.map((u) => (
                <div key={u.id} className="mobile-item-card">
                  <div className="mobile-item-card__head">
                    <div style={{ minWidth: 0 }}>
                      <div style={{ fontWeight: 800, fontSize: 'var(--type-body)', wordBreak: 'break-word' }}>{u.fullName}</div>
                      <div style={{ fontSize: 'var(--type-helper)', color: 'var(--text-secondary)', wordBreak: 'break-word' }}>{u.email}</div>
                    </div>
                    <span className={STATUS_BADGE[u.status].className} style={{ flexShrink: 0 }}>
                      {STATUS_BADGE[u.status].label}
                    </span>
                  </div>

                  <div style={{ fontSize: 'var(--type-helper)', display: 'flex', flexDirection: 'column', gap: 4 }}>
                    <div style={{ wordBreak: 'break-all' }}>
                      <strong>Email:</strong> {u.email}
                    </div>
                    {u.phoneNumber && (
                      <div>
                        <strong>SĐT:</strong> {u.phoneNumber}
                      </div>
                    )}
                    <div style={{ display: 'flex', gap: 6, flexWrap: 'wrap', marginTop: 2 }}>
                      {u.roles.map((r) => (
                        <span key={r} className="badge badge--violet">{r}</span>
                      ))}
                    </div>
                  </div>

                  <div className="mobile-item-card__foot" style={{ justifyContent: 'flex-start' }}>
                    <button
                      type="button"
                      className="btn btn--secondary btn--sm"
                      disabled={isOwnAccount(u) || u.status === 'Active'}
                      onClick={() => {
                        setEditingRolesUser(u);
                        setSelectedRoles(u.roles);
                      }}
                    >
                      <Shield size={14} /> Quyền
                    </button>
                    <button
                      type="button"
                      className="btn btn--secondary btn--sm"
                      onClick={() => setLinkingUser(u)}
                    >
                      <Link2 size={14} /> Hồ sơ
                    </button>
                    {!u.roles.includes('Parent') && !isOwnAccount(u) && u.status !== 'Deactivated' && (
                      <button
                        type="button"
                        className="btn btn--secondary btn--sm"
                        onClick={() => {
                          setEmailChangeUser(u);
                          setEmailChangeVal('');
                        }}
                      >
                        <Mail size={14} /> Đổi Email
                      </button>
                    )}
                    {u.status === 'PendingActivation' && (
                      <button
                        type="button"
                        className="btn btn--secondary btn--sm"
                        onClick={() => handleResendActivation(u)}
                      >
                        <Mail size={14} /> Gửi lại link
                      </button>
                    )}
                    <button
                      type="button"
                      className="btn btn--secondary btn--sm"
                      disabled={isOwnAccount(u)}
                      onClick={() => handleToggleStatus(u)}
                    >
                      {u.status === 'Deactivated' ? <Unlock size={14} /> : <Lock size={14} />}
                      {u.status === 'Deactivated' ? 'Mở' : 'Khóa'}
                    </button>
                    {(u.status === 'PendingActivation' || u.canDelete) && (
                      <button
                        type="button"
                        className="btn btn--secondary btn--sm"
                        style={{ color: 'var(--text-error)', borderColor: '#FCA5A5' }}
                        onClick={() => handleDeleteUser(u)}
                      >
                        <Trash2 size={14} /> Xóa
                      </button>
                    )}
                  </div>
                </div>
              ))}
            </div>
          </>
        )}

        <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', padding: '12px 16px', borderTop: 'var(--border)' }}>
          <span style={{ fontSize: 'var(--type-helper)', color: 'var(--text-secondary)' }}>
            Tổng {totalCount} tài khoản • Trang {pageIndex}/{Math.max(1, totalPages)}
          </span>
          <div style={{ display: 'flex', gap: 8 }}>
            <button type="button" className="btn btn--secondary btn--sm" disabled={pageIndex <= 1} onClick={() => setPageIndex(pageIndex - 1)}>
              Trước
            </button>
            <button type="button" className="btn btn--secondary btn--sm" disabled={pageIndex >= totalPages} onClick={() => setPageIndex(pageIndex + 1)}>
              Sau
            </button>
          </div>
        </div>
      </div>

      {/* Create User Modal */}
      {showCreateModal && (
        <div style={{ position: 'fixed', inset: 0, background: 'rgba(15, 23, 42, 0.55)', display: 'grid', placeItems: 'center', zIndex: 1000, padding: 16 }}>
          <form onSubmit={handleCreateUser} noValidate className="card" style={{ width: '100%', maxWidth: 520, display: 'flex', flexDirection: 'column', gap: 12 }}>
            <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center' }}>
              <h3 style={{ margin: 0 }}>Tạo tài khoản mới</h3>
              <button type="button" className="btn btn--secondary btn--sm" onClick={() => setShowCreateModal(false)}><X size={15} /></button>
            </div>
            <div>
              <input data-dev-fill="Trần Minh Đức" className="input" placeholder="Họ và tên *" value={newFullName} onChange={(e) => setNewFullName(e.target.value)} />
              <NameCaseHint value={newFullName} onAccept={setNewFullName} />
            </div>
            <input className="input" type="email" placeholder="Email *" value={newEmail} onChange={(e) => setNewEmail(e.target.value)} />
            <input className="input" placeholder="Số điện thoại" value={newPhone} onChange={(e) => setNewPhone(e.target.value)} />
            {/* OVR-66: required for a Teacher (the class import names a homeroom Teacher by it, UC-21), optional otherwise */}
            <input
              className="input"
              aria-label="Mã nhân viên"
              placeholder={newRole === UserRole.Teacher ? 'Mã nhân viên * (ví dụ: GV001)' : 'Mã nhân viên (không bắt buộc)'}
              value={newStaffCode}
              onChange={(e) => setNewStaffCode(e.target.value)}
            />
            <input
              data-dev-fill="Giáo viên chủ nhiệm"
              className="input"
              aria-label="Chức vụ"
              placeholder="Chức vụ (không bắt buộc)"
              value={newPosition}
              onChange={(e) => setNewPosition(e.target.value)}
            />
            <input
              data-dev-fill="Tổ chuyên môn khối 3"
              className="input"
              aria-label="Tổ / Bộ phận"
              placeholder="Tổ / Bộ phận (không bắt buộc)"
              value={newDepartment}
              onChange={(e) => setNewDepartment(e.target.value)}
            />
            <label style={{ display: 'flex', alignItems: 'center', gap: 8, fontSize: 'var(--type-helper)', cursor: 'pointer', fontWeight: 600 }}>
              <input
                type="checkbox"
                checked={enableNow}
                onChange={(e) => setEnableNow(e.target.checked)}
              />
              Kích hoạt tài khoản ngay (gửi liên kết đặt mật khẩu tới email)
            </label>
            <p style={{ margin: 0, fontSize: 'var(--type-helper)', color: 'var(--text-secondary)' }}>
              {enableNow
                ? 'Tài khoản sẽ ở trạng thái Chờ kích hoạt và gửi ngay liên kết đặt mật khẩu tới email trên.'
                : 'Mặc định tài khoản được tạo ở trạng thái Vô hiệu hóa (chưa gửi email). Bạn có thể bật kích hoạt sau.'}
            </p>
            <div>
              <div style={{ fontWeight: 700, fontSize: 'var(--type-helper)', marginBottom: 6 }}>Vai trò:</div>
              <div style={{ display: 'flex', gap: 8, flexWrap: 'wrap' }}>
                {/* Never Parent (UC-14) or System Administrator (BR-80, OVR-24) */}
                {roles.filter((r) => r.name !== UserRole.Parent && r.name !== UserRole.Admin).map((r) => (
                  <label key={r.id} style={{ display: 'flex', alignItems: 'center', gap: 6, fontSize: 'var(--type-helper)', cursor: 'pointer' }}>
                    <input
                      type="radio"
                      name="newRole"
                      value={r.name}
                      checked={newRole === r.name}
                      onChange={() => setNewRole(r.name)}
                    />
                    {r.name}
                  </label>
                ))}
              </div>
            </div>
            <div style={{ display: 'flex', justifyContent: 'flex-end', gap: 10, marginTop: 6 }}>
              <button type="button" className="btn btn--secondary btn--sm" onClick={() => setShowCreateModal(false)}>Hủy</button>
              <button type="submit" className="btn btn--primary btn--sm">Tạo tài khoản</button>
            </div>
          </form>
        </div>
      )}

      {/* Edit Roles Modal */}
      {editingRolesUser && (
        <div style={{ position: 'fixed', inset: 0, background: 'rgba(15, 23, 42, 0.55)', display: 'grid', placeItems: 'center', zIndex: 1000, padding: 16 }}>
          <div className="card" style={{ width: '100%', maxWidth: 440, display: 'flex', flexDirection: 'column', gap: 14 }}>
            <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center' }}>
              <h3 style={{ margin: 0 }}>Phân quyền: {editingRolesUser.email}</h3>
              <button type="button" className="btn btn--secondary btn--sm" onClick={() => setEditingRolesUser(null)}><X size={15} /></button>
            </div>
            <div style={{ display: 'flex', flexDirection: 'column', gap: 8 }}>
              {editingRolesUser.roles.includes(UserRole.Parent) ? (
                <p style={{ margin: 0, fontSize: 'var(--type-helper)', color: 'var(--text-secondary)' }}>
                  Tài khoản Phụ huynh do Giáo vụ tạo từ hồ sơ người giám hộ, không thể chuyển sang vai trò khác.
                </p>
              ) : editingRolesUser.roles.includes(UserRole.Admin) ? (
                <p style={{ margin: 0, fontSize: 'var(--type-helper)', color: 'var(--text-secondary)' }}>
                  Vai trò Quản trị hệ thống chỉ do đơn vị vận hành SAWP cấp hoặc thu hồi, ngoài giao diện SAWP.
                </p>
              ) : (
                roles
                  .filter((r) => r.name !== UserRole.Parent && r.name !== UserRole.Admin)
                  .map((r) => (
                    <label key={r.id} style={{ display: 'flex', alignItems: 'center', gap: 8, cursor: 'pointer' }}>
                      {/* BR-73: an account has one role, so the editor offers one choice */}
                      <input
                        type="radio"
                        name="account-role"
                        checked={selectedRoles.includes(r.name)}
                        onChange={() => setSelectedRoles([r.name])}
                      />
                      <strong>{r.name}</strong>
                      {r.description && <span style={{ fontSize: 'var(--type-helper)', color: 'var(--text-secondary)' }}>— {r.description}</span>}
                    </label>
                  ))
              )}
            </div>
            <div style={{ display: 'flex', justifyContent: 'flex-end', gap: 10 }}>
              <button type="button" className="btn btn--secondary btn--sm" onClick={() => setEditingRolesUser(null)}>Hủy</button>
              {!editingRolesUser.roles.includes(UserRole.Parent) && !editingRolesUser.roles.includes(UserRole.Admin) && (
                <button type="button" className="btn btn--primary btn--sm" onClick={handleSaveRoles}>Lưu vai trò</button>
              )}
            </div>
          </div>
        </div>
      )}

      {/* Change Staff Email Modal (BR-69, UC-54 A2) */}
      {emailChangeUser && (
        <div style={{ position: 'fixed', inset: 0, background: 'rgba(15, 23, 42, 0.55)', display: 'grid', placeItems: 'center', zIndex: 1000, padding: 16 }}>
          <form
            noValidate
            className="card"
            style={{ width: '100%', maxWidth: 440, display: 'flex', flexDirection: 'column', gap: 14 }}
            onSubmit={async (e) => {
              e.preventDefault();
              const err = validateEmailAddress(emailChangeVal, true);
              if (err) {
                toast.error(err);
                return;
              }
              try {
                const res = await adminApi.changeUserEmail(emailChangeUser.id, emailChangeVal.trim());
                if (res.success) {
                  toast.success(res.message || 'Đã gửi liên kết xác nhận tới email mới.');
                  setEmailChangeUser(null);
                  setEmailChangeVal('');
                } else {
                  showApiError(res.code, res.message, res.errors);
                }
              } catch (err2: unknown) {
                const msg = (err2 as { response?: { data?: { message?: string; errors?: string[] } } })?.response?.data;
                toast.error(msg?.errors?.[0] || msg?.message || 'Không thể gửi yêu cầu đổi email.');
              }
            }}
          >
            <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center' }}>
              <h3 style={{ margin: 0 }}>Đổi email: {emailChangeUser.fullName}</h3>
              <button type="button" className="btn btn--secondary btn--sm" onClick={() => setEmailChangeUser(null)}><X size={15} /></button>
            </div>
            <p style={{ margin: 0, fontSize: 'var(--type-helper)', color: 'var(--text-secondary)' }}>
              Email hiện tại: <strong>{emailChangeUser.email}</strong>. Hệ thống sẽ gửi link xác nhận tới email mới; email cũ vẫn hoạt động cho đến khi người dùng xác nhận.
            </p>
            <input
              type="email"
              className="input"
              placeholder="Nhập địa chỉ email mới *"
              value={emailChangeVal}
              onChange={(e) => setEmailChangeVal(e.target.value)}
            />
            <div style={{ display: 'flex', justifyContent: 'flex-end', gap: 10 }}>
              <button type="button" className="btn btn--secondary btn--sm" onClick={() => setEmailChangeUser(null)}>Hủy</button>
              <button type="submit" className="btn btn--primary btn--sm">Gửi liên kết xác nhận</button>
            </div>
          </form>
        </div>
      )}

      {/* UC-54 A8 (OVR-66): Sửa hồ sơ nhân sự */}
      {staffEditUser && (
        <div style={{ position: 'fixed', inset: 0, background: 'rgba(15, 23, 42, 0.55)', display: 'grid', placeItems: 'center', zIndex: 1000, padding: 16 }}>
          <form
            noValidate
            className="card"
            aria-label="Sửa hồ sơ nhân sự"
            onSubmit={handleSaveStaffProfile}
            style={{ width: '100%', maxWidth: 440, display: 'flex', flexDirection: 'column', gap: 12 }}
          >
            <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center' }}>
              <h3 style={{ margin: 0 }}>Sửa hồ sơ nhân sự: {staffEditUser.fullName}</h3>
              <button type="button" className="btn btn--secondary btn--sm" aria-label="Đóng" onClick={() => setStaffEditUser(null)}><X size={15} /></button>
            </div>
            <label style={{ display: 'flex', flexDirection: 'column', gap: 4, fontSize: 'var(--type-helper)' }}>
              {staffEditUser.roles.includes(UserRole.Teacher) ? 'Mã nhân viên *' : 'Mã nhân viên'}
              <input className="input" value={staffEditCode} onChange={(e) => setStaffEditCode(e.target.value)} />
            </label>
            <label style={{ display: 'flex', flexDirection: 'column', gap: 4, fontSize: 'var(--type-helper)' }}>
              Chức vụ
              <input data-dev-fill="Giáo viên chủ nhiệm" className="input" value={staffEditPosition} onChange={(e) => setStaffEditPosition(e.target.value)} />
            </label>
            <label style={{ display: 'flex', flexDirection: 'column', gap: 4, fontSize: 'var(--type-helper)' }}>
              Tổ / Bộ phận
              <input data-dev-fill="Tổ chuyên môn khối 3" className="input" value={staffEditDepartment} onChange={(e) => setStaffEditDepartment(e.target.value)} />
            </label>
            <div style={{ display: 'flex', justifyContent: 'flex-end', gap: 10 }}>
              <button type="button" className="btn btn--secondary btn--sm" onClick={() => setStaffEditUser(null)}>Hủy</button>
              <button type="submit" className="btn btn--primary btn--sm">Lưu</button>
            </div>
          </form>
        </div>
      )}

      <ProfileLinkModal user={linkingUser} onClose={() => setLinkingUser(null)} />
    </div>
  );
}
