import React, { useEffect, useState } from 'react';
import { DateInput } from '../common/DateInput';
import { useConfirm } from '../../contexts/ConfirmContext';
import {
  Calendar,
  CheckCircle,
  Clock,
  GraduationCap,
  MapPin,
  Pencil,
  Phone,
  Save,
  ShieldCheck,
  Trash2,
  User,
  Users,
  X,
} from 'lucide-react';
import toast from 'react-hot-toast';
import { GeometricModal } from '../common/GeometricModal';
import { PhoneContact } from '../common/PhoneContact';
import { studentApi } from '../../services/implementations/studentApi';
import { getAuthUser } from '../../services/apiClient';
import { StudentGuardiansSection } from './StudentGuardiansSection';
import { formatDDMMYYYY, todayIso } from '../../utils/date';
import { AGE_WARNING_ACKNOWLEDGEMENT_ONE, ageWarningTextsOf } from '../../utils/ageWarnings';
import { AgeWarningNotice } from './AgeWarningNotice';
import { validatePersonFullName } from '../../utils/validation';
import type { StudentHistoryDto, StudentProfileDto } from '../../types/student.types';
import { CustomSelect } from '../common/CustomSelect';
import NameCaseHint from '../common/NameCaseHint';
import { ConfirmDialog } from '../common/ConfirmDialog';
import { SYSTEM_MESSAGES, MSG326_PLACEHOLDER_STUDENT_CODE, MSG326_PLACEHOLDER_STUDENT_NAME } from '../../constants/messages';
import { asApiError } from '../../utils/apiError';

export interface StudentDetailModalProps {
  open: boolean;
  onClose: () => void;
  student?: StudentProfileDto | null;
  studentId?: number | null;
  homeroomTeacherPhone?: string | null;
  onUpdated?: (student: StudentProfileDto) => void;
}

export const StudentDetailModal: React.FC<StudentDetailModalProps> = ({
  open,
  onClose,
  student,
  studentId,
  homeroomTeacherPhone,
  onUpdated,
}) => {
  // The app's confirmation dialog, in place of the browser's window.confirm
  const confirm = useConfirm();
  const [activating, setActivating] = useState(false);
  // UC-09 A2: deleting a student created by mistake (BR-81)
  const [confirmDeleteOpen, setConfirmDeleteOpen] = useState(false);
  const [deleting, setDeleting] = useState(false);
  const [loadedStudent, setLoadedStudent] = useState<StudentProfileDto | null>(null);
  const [loading, setLoading] = useState(false);

  // GAP-02 (UC-13): Tabs & Student History state
  const [activeTab, setActiveTab] = useState<'profile' | 'history'>('profile');
  const [history, setHistory] = useState<StudentHistoryDto | null>(null);
  const [loadingHistory, setLoadingHistory] = useState(false);

  // SC-04: Inline edit state
  const [isEditing, setIsEditing] = useState(false);
  const [savingEdit, setSavingEdit] = useState(false);
  const [statusUpdating, setStatusUpdating] = useState(false);
  const [editForm, setEditForm] = useState({
    fullName: '',
    dateOfBirth: '',
    gender: 'Nam',
    residentialArea: '',
    isSpecialNeeds: false,
    specialNeedsNotes: '',
    status: 'Active',
  });
  // OVR-23 (BR-79): the age warning the last save answered with, and whether Office Staff acknowledged it
  const [ageWarnings, setAgeWarnings] = useState<string[]>([]);
  const [ageWarningAcknowledged, setAgeWarningAcknowledged] = useState(false);

  useEffect(() => {
    setIsEditing(false);
    setActiveTab('profile');
    setHistory(null);
    // A list row may not carry the guardians, so the full profile is always loaded when the modal opens
    const id = studentId ?? student?.id;
    if (student) {
      setLoadedStudent(student);
    }
    if (id && open) {
      setLoading(true);
      studentApi
        .getStudentProfile(id)
        .then((res) => {
          if (res.success && res.data) {
            setLoadedStudent(res.data);
          }
        })
        .catch(() => {
          toast.error('Không thể tải thông tin hồ sơ học sinh.');
        })
        .finally(() => {
          setLoading(false);
        });
    } else if (!student) {
      setLoadedStudent(null);
    }
  }, [student, studentId, open]);

  // The loaded (and, after a change, updated) profile wins over the list row passed in
  const activeStudent = loadedStudent ?? student;
  const canManageGuardians = (() => {
    try {
      const roles: string[] = JSON.parse(getAuthUser() ?? '{}')?.roles ?? [];
      return roles.includes('OfficeStaff');
    } catch {
      return false;
    }
  })();

  useEffect(() => {
    if (!open || activeTab !== 'history' || !activeStudent?.id || history) return;
    setLoadingHistory(true);
    studentApi
      .getStudentHistory(activeStudent.id)
      .then((res) => {
        if (res.success && res.data) {
          setHistory(res.data);
        } else {
          toast.error(res.message || 'Không thể tải lịch sử học sinh.');
        }
      })
      .catch(() => {
        toast.error('Không thể tải lịch sử học sinh.');
      })
      .finally(() => {
        setLoadingHistory(false);
      });
  }, [open, activeTab, activeStudent?.id, history]);

  if (!open) return null;

  if (!activeStudent) {
    return (
      <GeometricModal open={open} onClose={onClose} title="Hồ sơ học sinh" maxWidth="md">
        <div style={{ padding: 32, textAlign: 'center', color: 'var(--text-secondary)' }}>
          {loading ? '⏳ Đang tải thông tin chi tiết học sinh...' : 'Không tìm thấy hồ sơ học sinh.'}
        </div>
      </GeometricModal>
    );
  }

  const startEdit = () => {
    setEditForm({
      fullName: activeStudent.fullName || '',
      dateOfBirth: activeStudent.dateOfBirth ? activeStudent.dateOfBirth.slice(0, 10) : '',
      gender: activeStudent.gender === 'Nữ' || activeStudent.gender === 'Female' ? 'Nữ' : 'Nam',
      residentialArea: activeStudent.residentialArea || activeStudent.address || '',
      isSpecialNeeds: !!activeStudent.isSpecialNeeds,
      specialNeedsNotes: activeStudent.specialNeedsNotes || '',
      status: activeStudent.status || 'Active',
    });
    setAgeWarnings([]);
    setAgeWarningAcknowledged(false);
    setIsEditing(true);
  };

  /** A new date of birth gets a new answer: the old warning and its acknowledgement no longer apply. */
  const changeDateOfBirth = (dateOfBirth: string) => {
    setEditForm({ ...editForm, dateOfBirth });
    setAgeWarnings([]);
    setAgeWarningAcknowledged(false);
  };

  const handleStatusChange = async (newStatus: string) => {
    if (!activeStudent || newStatus === activeStudent.status) return;
    const statusLabel = newStatus === 'Active' ? 'Đang học (Active)' : newStatus === 'Inactive' ? 'Ngừng hoạt động (Inactive)' : 'Lưu trữ / Chuyển trường (Archived)';
    if (newStatus !== 'Active') {
      const ok = await confirm({
        title: 'Chuyển trạng thái học sinh',
        body: `Xác nhận chuyển trạng thái học sinh ${activeStudent.fullName} sang "${statusLabel}"?\n\nHọc sinh ngừng hoạt động sẽ không được đăng ký thêm suất ăn mới và có thể tạm ẩn khỏi vận hành hàng ngày.`,
        confirmText: 'Chuyển trạng thái',
      });
      if (!ok) return;
    }

    setStatusUpdating(true);
    try {
      // The date of birth is sent unchanged, so the API does not check the age again (OVR-23, BR-79)
      const dob = activeStudent.dateOfBirth ? activeStudent.dateOfBirth.slice(0, 10) : '';
      const res = await studentApi.updateStudent(activeStudent.id, {
        fullName: activeStudent.fullName,
        dateOfBirth: dob,
        gender: activeStudent.gender,
        residentialArea: activeStudent.residentialArea || activeStudent.address,
        isSpecialNeeds: activeStudent.isSpecialNeeds,
        specialNeedsNotes: activeStudent.specialNeedsNotes,
        status: newStatus,
      });
      if (res.success && res.data) {
        toast.success(`Đã chuyển trạng thái hồ sơ sang ${statusLabel}!`);
        setLoadedStudent(res.data);
        setHistory(null);
        onUpdated?.(res.data);
      } else {
        toast.error(res.errors?.[0] || res.message || 'Không thể cập nhật trạng thái học sinh.');
      }
    } catch (err: any) {
      toast.error(err?.response?.data?.errors?.[0] || err?.response?.data?.message || 'Lỗi khi cập nhật trạng thái.');
    } finally {
      setStatusUpdating(false);
    }
  };

  const handleSaveEdit = async (e: React.FormEvent) => {
    e.preventDefault();
    // Checked as typed (OVR-16, the shared rule): only leading/trailing spaces are removed
    const cleanedName = editForm.fullName.trim();
    const nameErr = validatePersonFullName(cleanedName, 'Họ và tên học sinh');
    if (nameErr) {
      toast.error(nameErr);
      return;
    }
    if (!editForm.dateOfBirth) {
      toast.error('Vui lòng chọn ngày sinh của học sinh.');
      return;
    }
    // "yyyy-MM-dd" strings compare in date order; a date after today is refused (MSG104), never an age
    const birthDate = new Date(editForm.dateOfBirth);
    const isNotARealDate = isNaN(birthDate.getTime()) || birthDate.getFullYear() < 1900;
    if (isNotARealDate || editForm.dateOfBirth > todayIso()) {
      toast.error('Ngày sinh không hợp lệ (không thể là ngày trong tương lai).');
      return;
    }

    // OVR-23 (BR-79): a changed date of birth may get an age warning; it is saved only once the box is ticked
    const warningShownButNotAcknowledged = ageWarnings.length > 0 && !ageWarningAcknowledged;
    if (warningShownButNotAcknowledged) {
      toast.error('Vui lòng đánh dấu đã kiểm tra cảnh báo độ tuổi trước khi lưu.');
      return;
    }

    if (editForm.status !== activeStudent.status && editForm.status !== 'Active') {
      const ok = await confirm({
        title: 'Chuyển trạng thái học sinh',
        body: `Xác nhận chuyển trạng thái học sinh sang "${editForm.status}"?`,
        confirmText: 'Chuyển trạng thái',
      });
      if (!ok) return;
    }

    setSavingEdit(true);
    try {
      const res = await studentApi.updateStudent(activeStudent.id, {
        fullName: cleanedName,
        dateOfBirth: editForm.dateOfBirth,
        gender: editForm.gender,
        residentialArea: editForm.residentialArea.trim() || undefined,
        isSpecialNeeds: editForm.isSpecialNeeds,
        specialNeedsNotes: editForm.isSpecialNeeds ? editForm.specialNeedsNotes.trim() || undefined : undefined,
        status: editForm.status,
        ageWarningAcknowledged: ageWarningAcknowledged,
      });

      if (res.success && res.data) {
        toast.success('Đã cập nhật hồ sơ học sinh thành công!');
        setLoadedStudent(res.data);
        setHistory(null);
        setIsEditing(false);
        onUpdated?.(res.data);
      } else if (ageWarningTextsOf(res).length > 0) {
        setAgeWarnings(ageWarningTextsOf(res));
      } else {
        toast.error(res.errors?.[0] || res.message || 'Không thể cập nhật hồ sơ học sinh.');
      }
    } catch (err: any) {
      if (ageWarningTextsOf(err?.response?.data).length > 0) {
        // OVR-23 (BR-79): not saved yet; the warning is shown above the buttons with its tick box
        setAgeWarnings(ageWarningTextsOf(err?.response?.data));
      } else {
        toast.error(err?.response?.data?.errors?.[0] || err?.response?.data?.message || 'Lỗi khi cập nhật hồ sơ học sinh.');
      }
    } finally {
      setSavingEdit(false);
    }
  };

  /** UC-09 A2, E2 (BR-81): the server deletes only a student without history (MSG327) and says what it has (MSG328). */
  const handleDelete = async () => {
    if (!activeStudent) return;
    setDeleting(true);
    try {
      const res = await studentApi.deleteStudent(activeStudent.id);
      toast.success(res.message || SYSTEM_MESSAGES.MSG327.content);
      setConfirmDeleteOpen(false);
      onClose();
    } catch (err) {
      const apiErr = asApiError(err);
      toast.error(apiErr.errors?.[0] || apiErr.message);
      setConfirmDeleteOpen(false);
    } finally {
      setDeleting(false);
    }
  };

  const handleActivate = async () => {
    setActivating(true);
    try {
      const res = await studentApi.activateStudent(activeStudent.id);
      if (res.success) {
        toast.success(`Đã kích hoạt hồ sơ học sinh ${activeStudent.fullName} (Active)!`);
        if (onUpdated) {
          onUpdated({ ...activeStudent, status: 'Active' });
        }
        setLoadedStudent((prev) => (prev ? { ...prev, status: 'Active' } : null));
      } else {
        toast.error(res.message || 'Kích hoạt thất bại.');
      }
    } catch (err: any) {
      toast.error(err.response?.data?.message || 'Lỗi khi kích hoạt học sinh.');
    } finally {
      setActivating(false);
    }
  };

  const statusBadgeClass =
    activeStudent.status === 'Active'
      ? 'badge--mint'
      : activeStudent.status === 'Inactive'
      ? 'badge--amber'
      : 'badge--pink';

  return (
    <GeometricModal
      open={open}
      onClose={onClose}
      title={`Hồ sơ: ${activeStudent.fullName}`}
      badgeText={activeStudent.studentCode}
      badgeColor="violet"
      icon={<User size={24} color="#1E293B" strokeWidth={2.5} />}
      iconBg="var(--color-accent-soft)"
      maxWidth="lg"
    >
      <div style={{ display: 'flex', flexDirection: 'column', gap: 18 }}>
        {/* Header Profile summary */}
        <div
          className="card"
          style={{
            display: 'flex',
            alignItems: 'center',
            gap: 16,
            background: 'var(--color-bg)',
            boxShadow: 'none',
          }}
        >
          <div
            style={{
              width: 56,
              height: 56,
              borderRadius: '50%',
              background: 'var(--color-accent)',
              color: 'var(--text-inverse)',
              display: 'grid',
              placeItems: 'center',
              fontSize: 'var(--type-display)',
              fontFamily: 'var(--font-heading)',
              fontWeight: 800,
              border: 'var(--border)',
            }}
          >
            {activeStudent.fullName.charAt(0)}
          </div>
          <div style={{ flex: 1 }}>
            <div style={{ display: 'flex', alignItems: 'center', gap: 8, flexWrap: 'wrap' }}>
              <h3 style={{ margin: 0 }}>{activeStudent.fullName}</h3>
              <span className={`badge ${statusBadgeClass}`}>{activeStudent.status}</span>
              {canManageGuardians && activeTab === 'profile' && !isEditing && (
                <button
                  type="button"
                  className="btn btn--secondary btn--sm"
                  onClick={startEdit}
                  style={{ marginLeft: 'auto', padding: '5px 12px', display: 'inline-flex', alignItems: 'center', gap: 5 }}
                >
                  <Pencil size={14} /> Chỉnh sửa
                </button>
              )}
            </div>
            <div style={{ fontSize: 'var(--type-helper)', color: 'var(--text-secondary)', marginTop: 2 }}>
              Mã định danh: <strong>{activeStudent.studentCode}</strong> • Giới tính: {activeStudent.gender}
            </div>
          </div>
        </div>

        {/* GAP-02 (UC-13): Tabs */}
        <div style={{ display: 'flex', gap: 8, borderBottom: '2px solid var(--color-border)', paddingBottom: 10 }}>
          <button
            type="button"
            className={`btn btn--sm ${activeTab === 'profile' ? 'btn--primary' : 'btn--secondary'}`}
            onClick={() => setActiveTab('profile')}
          >
            <User size={14} /> Hồ sơ chi tiết
          </button>
          <button
            type="button"
            className={`btn btn--sm ${activeTab === 'history' ? 'btn--primary' : 'btn--secondary'}`}
            onClick={() => {
              setIsEditing(false);
              setActiveTab('history');
            }}
          >
            <Clock size={14} /> Lịch sử học sinh
          </button>
        </div>

        {activeTab === 'history' ? (
          <div style={{ display: 'flex', flexDirection: 'column', gap: 14 }}>
            {loadingHistory ? (
              <div style={{ padding: 24, textAlign: 'center', color: 'var(--text-secondary)' }}>
                ⏳ Đang tổng hợp lịch sử học sinh...
              </div>
            ) : !history ? (
              <div style={{ padding: 24, textAlign: 'center', color: 'var(--text-secondary)' }}>
                Không có dữ liệu lịch sử.
              </div>
            ) : (
              <>
                <div style={{ display: 'grid', gridTemplateColumns: 'repeat(4, minmax(0, 1fr))', gap: 10 }}>
                  <div className="card" style={{ padding: 10 }}>
                    <div style={{ fontSize: 'var(--type-helper)', color: 'var(--text-secondary)' }}>Có mặt</div>
                    <div style={{ fontSize: 'var(--type-display)', fontWeight: 800, color: 'var(--text-success)' }}>{history.attendanceSummary.presentCount}</div>
                  </div>
                  <div className="card" style={{ padding: 10 }}>
                    <div style={{ fontSize: 'var(--type-helper)', color: 'var(--text-secondary)' }}>Nghỉ có phép</div>
                    <div style={{ fontSize: 'var(--type-display)', fontWeight: 800 }}>{history.attendanceSummary.absentExcusedCount}</div>
                  </div>
                  <div className="card" style={{ padding: 10 }}>
                    <div style={{ fontSize: 'var(--type-helper)', color: 'var(--text-secondary)' }}>Nghỉ không phép</div>
                    <div style={{ fontSize: 'var(--type-display)', fontWeight: 800, color: 'var(--text-error)' }}>{history.attendanceSummary.absentUnexcusedCount}</div>
                  </div>
                  <div className="card" style={{ padding: 10 }}>
                    <div style={{ fontSize: 'var(--type-helper)', color: 'var(--text-secondary)' }}>Suất ăn bán trú</div>
                    <div style={{ fontSize: 'var(--type-display)', fontWeight: 800, color: 'var(--text-link)' }}>
                      {history.lunchSummary.activeRegistrationsCount} <small style={{ fontSize: 'var(--type-helper)', fontWeight: 500 }}>(Hủy: {history.lunchSummary.cancelledCount})</small>
                    </div>
                  </div>
                </div>

                <div className="card" style={{ padding: 12 }}>
                  <div style={{ fontWeight: 800, fontSize: 'var(--type-helper)', marginBottom: 8 }}>Quá trình xếp lớp</div>
                  {history.enrollmentHistory.length === 0 ? (
                    <div style={{ fontSize: 'var(--type-helper)', color: 'var(--text-secondary)' }}>Chưa có dữ liệu xếp lớp.</div>
                  ) : (
                    <ul style={{ listStyle: 'none', margin: 0, padding: 0, display: 'flex', flexDirection: 'column', gap: 6 }}>
                      {history.enrollmentHistory.map((item) => (
                        <li key={item.assignmentId} style={{ display: 'flex', justifyContent: 'space-between', fontSize: 'var(--type-helper)', padding: '6px 8px', background: 'var(--color-bg)', borderRadius: 6 }}>
                          <span>
                            <strong>Lớp {item.className}</strong> ({item.academicYear}) {item.homeroomTeacherName ? `• GVCN: ${item.homeroomTeacherName}` : ''}
                          </span>
                          <span className={`badge ${item.isActive ? 'badge--mint' : item.isDraft ? 'badge--amber' : 'badge--violet'}`}>
                            {item.isActive ? 'Đang học' : item.isDraft ? 'Bản nháp' : `Kết thúc (${item.endDate ? formatDDMMYYYY(item.endDate) : '-'})`}
                          </span>
                        </li>
                      ))}
                    </ul>
                  )}
                </div>

                <div className="card" style={{ padding: 12 }}>
                  <div style={{ fontWeight: 800, fontSize: 'var(--type-helper)', marginBottom: 8 }}>Đơn từ & yêu cầu hành chính ({history.requests.length})</div>
                  {history.requests.length === 0 ? (
                    <div style={{ fontSize: 'var(--type-helper)', color: 'var(--text-secondary)' }}>Chưa có đơn từ nào.</div>
                  ) : (
                    <ul style={{ listStyle: 'none', margin: 0, padding: 0, display: 'flex', flexDirection: 'column', gap: 6 }}>
                      {history.requests.map((req) => (
                        <li key={req.requestId} style={{ fontSize: 'var(--type-helper)', padding: '6px 8px', background: 'var(--color-bg)', borderRadius: 6 }}>
                          <div style={{ display: 'flex', justifyContent: 'space-between', gap: 8 }}>
                            <span><strong>{req.requestNumber}</strong> • {req.requestType}</span>
                            <span className="badge badge--violet">{req.status}</span>
                          </div>
                          {req.summary && <div style={{ fontSize: 'var(--type-helper)', color: 'var(--text-secondary)', marginTop: 2 }}>{req.summary}</div>}
                        </li>
                      ))}
                    </ul>
                  )}
                </div>

                {history.auditLogs.length > 0 && (
                  <div className="card" style={{ padding: 12 }}>
                    <div style={{ fontWeight: 800, fontSize: 'var(--type-helper)', marginBottom: 8 }}>Nhật ký thao tác hồ sơ ({history.auditLogs.length})</div>
                    <ul style={{ listStyle: 'none', margin: 0, padding: 0, display: 'flex', flexDirection: 'column', gap: 6, maxHeight: 160, overflowY: 'auto' }}>
                      {history.auditLogs.map((log, idx) => (
                        <li key={idx} style={{ fontSize: 'var(--type-helper)', color: 'var(--text-secondary)', display: 'flex', justifyContent: 'space-between', gap: 8 }}>
                          <span><strong>{log.action}</strong> {log.actorName ? `bởi ${log.actorName}` : ''}</span>
                          <span>{formatDDMMYYYY(log.timestamp)}</span>
                        </li>
                      ))}
                    </ul>
                  </div>
                )}
              </>
            )}
          </div>
        ) : (
        <>
        {/* SC-04: Inline Edit Form or Read-only Details Grid */}
        {isEditing ? (
          <form onSubmit={handleSaveEdit} className="card" style={{ padding: 16, display: 'flex', flexDirection: 'column', gap: 12, background: '#FFFDF5' }}>
            <div style={{ fontWeight: 800, fontSize: 'var(--type-helper)', color: 'var(--text-link)', textTransform: 'uppercase' }}>
              Chỉnh sửa thông tin học sinh
            </div>
            <div style={{ display: 'grid', gridTemplateColumns: '1fr 1fr', gap: 12 }}>
              <div className="field" style={{ gridColumn: 'span 2' }}>
                <label className="label">Họ và tên (*)</label>
                <input
                  data-dev-fill="Nguyễn Minh Khang"
                  type="text"
                  className="input"
                  required
                  value={editForm.fullName}
                  onChange={(e) => setEditForm({ ...editForm, fullName: e.target.value })}
                />
                <NameCaseHint value={editForm.fullName} onAccept={(suggestedName) => setEditForm({ ...editForm, fullName: suggestedName })} />
              </div>

              <div className="field">
                <label className="label" htmlFor="edit-student-dob">Ngày sinh (*)</label>
                <DateInput
                  id="edit-student-dob"
                  required
                  min="1920-01-01"
                  max={todayIso()}
                  value={editForm.dateOfBirth}
                  onChange={(isoDate) => changeDateOfBirth(isoDate)}
                  showError
                />
              </div>

              <div className="field">
                <label className="label">Giới tính (*)</label>
                <CustomSelect
                  className="select"
                  value={editForm.gender}
                  onChange={(e) => setEditForm({ ...editForm, gender: e.target.value })}
                >
                  <option value="Nam">Nam</option>
                  <option value="Nữ">Nữ</option>
                </CustomSelect>
              </div>

              <div className="field">
                <label className="label">Trạng thái hồ sơ</label>
                <CustomSelect
                  className="select"
                  value={editForm.status}
                  onChange={(e) => setEditForm({ ...editForm, status: e.target.value })}
                >
                  <option value="Active">Đang học (Active)</option>
                  <option value="Inactive">Ngừng hoạt động (Inactive)</option>
                  <option value="Archived">Chuyển trường / Lưu trữ (Archived)</option>
                </CustomSelect>
              </div>

              <div className="field" style={{ gridColumn: 'span 2' }}>
                <label className="label">Địa chỉ thường trú</label>
                <input
                  data-dev-fill="Số 12 ngõ 45 Trần Duy Hưng, phường Trung Hòa, quận Cầu Giấy, Hà Nội"
                  type="text"
                  className="input"
                  placeholder="Số nhà, đường, phường/xã, quận/huyện..."
                  value={editForm.residentialArea}
                  onChange={(e) => setEditForm({ ...editForm, residentialArea: e.target.value })}
                />
              </div>

              <div className="field" style={{ gridColumn: 'span 2' }}>
                <label style={{ display: 'flex', alignItems: 'center', gap: 8, cursor: 'pointer', fontSize: 'var(--type-helper)', fontWeight: 700 }}>
                  <input
                    type="checkbox"
                    checked={editForm.isSpecialNeeds}
                    onChange={(e) => setEditForm({ ...editForm, isSpecialNeeds: e.target.checked })}
                  />
                  Học sinh cần hỗ trợ đặc biệt
                </label>
                {editForm.isSpecialNeeds && (
                  <input
                    data-dev-fill="Dị ứng hải sản, cần tránh tôm cua trong bữa trưa"
                    type="text"
                    className="input"
                    style={{ marginTop: 6 }}
                    placeholder="Ghi chú hỗ trợ đặc biệt..."
                    value={editForm.specialNeedsNotes}
                    onChange={(e) => setEditForm({ ...editForm, specialNeedsNotes: e.target.value })}
                  />
                )}
              </div>
            </div>

            <AgeWarningNotice
              id="edit-student-age-warning"
              warnings={ageWarnings}
              acknowledgementText={AGE_WARNING_ACKNOWLEDGEMENT_ONE}
              acknowledged={ageWarningAcknowledged}
              onAcknowledgedChange={setAgeWarningAcknowledged}
            />

            <div style={{ display: 'flex', justifyContent: 'flex-end', gap: 8, marginTop: 4 }}>
              <button type="button" className="btn btn--secondary btn--sm" onClick={() => setIsEditing(false)} disabled={savingEdit}>
                <X size={14} /> Hủy
              </button>
              <button type="submit" className="btn btn--primary btn--sm" disabled={savingEdit}>
                <Save size={14} /> {savingEdit ? 'Đang lưu...' : 'Lưu thay đổi'}
              </button>
            </div>
          </form>
        ) : (
        <div style={{ display: 'grid', gridTemplateColumns: '1fr 1fr', gap: 14 }}>
          <div className="card" style={{ padding: 12 }}>
            <div style={{ display: 'flex', alignItems: 'center', gap: 8, color: 'var(--text-secondary)', fontSize: 'var(--type-helper)', textTransform: 'uppercase', fontWeight: 700 }}>
              <Calendar size={14} /> Ngày sinh
            </div>
            <div style={{ fontWeight: 700, marginTop: 4 }}>
              {formatDDMMYYYY(activeStudent.dateOfBirth)}
            </div>
          </div>

          <div className="card" style={{ padding: 12 }}>
            <div style={{ display: 'flex', alignItems: 'center', gap: 8, color: 'var(--text-secondary)', fontSize: 'var(--type-helper)', textTransform: 'uppercase', fontWeight: 700 }}>
              <GraduationCap size={14} /> Lớp đang học
            </div>
            <div style={{ fontWeight: 700, marginTop: 4, color: activeStudent.currentClassName ? 'var(--text-link)' : 'var(--text-secondary)' }}>
              {activeStudent.currentClassName ? `Lớp ${activeStudent.currentClassName}` : 'Chưa xếp lớp'}
            </div>
          </div>

          <div className="card" style={{ padding: 12, gridColumn: 'span 2' }}>
            <div style={{ display: 'flex', alignItems: 'center', gap: 8, color: 'var(--text-secondary)', fontSize: 'var(--type-helper)', textTransform: 'uppercase', fontWeight: 700 }}>
              <Users size={14} /> Giáo viên chủ nhiệm
            </div>
            <div style={{ fontWeight: 700, marginTop: 4 }}>
              {activeStudent.homeroomTeacherName || 'Chưa phân công GVCN'}
              {homeroomTeacherPhone && (
                <div style={{ marginTop: 4 }}>
                  <PhoneContact phone={homeroomTeacherPhone} ownerLabel={`giáo viên ${activeStudent.homeroomTeacherName ?? ''}`.trim()} />
                </div>
              )}
            </div>
          </div>

          <div className="card" style={{ padding: 12, gridColumn: 'span 2' }}>
            <div style={{ display: 'flex', alignItems: 'center', gap: 8, color: 'var(--text-secondary)', fontSize: 'var(--type-helper)', textTransform: 'uppercase', fontWeight: 700 }}>
              <Phone size={14} /> Người giám hộ chính
            </div>
            <div style={{ fontWeight: 700, marginTop: 4 }}>
              {activeStudent.primaryGuardianName || 'Chưa có thông tin'}
              {activeStudent.primaryGuardianPhone && (
                <div style={{ marginTop: 4 }}>
                  <PhoneContact phone={activeStudent.primaryGuardianPhone} ownerLabel={`phụ huynh ${activeStudent.primaryGuardianName ?? ''}`.trim()} />
                </div>
              )}
            </div>
          </div>

          <div className="card" style={{ padding: 12, gridColumn: 'span 2' }}>
            <div style={{ display: 'flex', alignItems: 'center', gap: 8, color: 'var(--text-secondary)', fontSize: 'var(--type-helper)', textTransform: 'uppercase', fontWeight: 700 }}>
              <MapPin size={14} /> Địa chỉ thường trú
            </div>
            <div style={{ fontWeight: 500, marginTop: 4 }}>
              {activeStudent.address || 'Chưa cập nhật'}
            </div>
          </div>
        </div>
        )}

        <StudentGuardiansSection
          student={activeStudent}
          canManage={canManageGuardians}
          onChanged={(updated) => {
            setLoadedStudent(updated);
            onUpdated?.(updated);
          }}
        />
        </>
        )}

        {/* Actions */}
        <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', marginTop: 8, flexWrap: 'wrap', gap: 8 }}>
          <div style={{ display: 'flex', alignItems: 'center', gap: 8, flexWrap: 'wrap' }}>
            {activeStudent.status !== 'Active' ? (
              <button
                type="button"
                className="btn btn--primary btn--sm"
                onClick={handleActivate}
                disabled={activating}
              >
                <ShieldCheck size={16} />
                {activating ? 'Đang kích hoạt...' : 'Kích hoạt hồ sơ (Active)'}
              </button>
            ) : (
              <span className="badge badge--mint">
                <CheckCircle size={14} /> Hồ sơ đang hoạt động
              </span>
            )}
            {canManageGuardians && (
              <CustomSelect
                className="select"
                aria-label="Đổi trạng thái học sinh"
                value={activeStudent.status}
                disabled={statusUpdating}
                onChange={(e) => void handleStatusChange(e.target.value)}
                style={{ width: 'auto', minHeight: 34, fontSize: 'var(--type-helper)' }}
              >
                <option value="Active">Trạng thái: Đang học (Active)</option>
                <option value="Inactive">Ngừng hoạt động (Inactive)</option>
                <option value="Archived">Chuyển trường / Lưu trữ (Archived)</option>
              </CustomSelect>
            )}
          </div>

          <div style={{ display: 'flex', gap: 8, flexWrap: 'wrap' }}>
            {canManageGuardians && (
              <button type="button" className="btn btn--danger btn--sm" disabled={deleting} onClick={() => setConfirmDeleteOpen(true)}>
                <Trash2 size={15} /> Xóa học sinh
              </button>
            )}
          </div>
        </div>
      </div>
      <ConfirmDialog
        open={confirmDeleteOpen}
        title="Xóa hồ sơ học sinh"
        confirmText="Xóa học sinh"
        busy={deleting}
        onConfirm={() => void handleDelete()}
        onCancel={() => setConfirmDeleteOpen(false)}
      >
        {SYSTEM_MESSAGES.MSG326.content
          .replace(MSG326_PLACEHOLDER_STUDENT_CODE, activeStudent.studentCode)
          .replace(MSG326_PLACEHOLDER_STUDENT_NAME, activeStudent.fullName)}
      </ConfirmDialog>
    </GeometricModal>
  );
};
