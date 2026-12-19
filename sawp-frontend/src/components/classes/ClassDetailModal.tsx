import React, { useEffect, useState } from 'react';
import { useConfirm } from '../../contexts/ConfirmContext';
import {
  GraduationCap,
  Trash2,
  UserCheck,
  UserPlus,
  Users,
} from 'lucide-react';
import toast from 'react-hot-toast';
import { GeometricModal } from '../common/GeometricModal';
import { ConfirmDialog } from '../common/ConfirmDialog';
import { classApi } from '../../services/implementations/classApi';
import { formatDDMMYYYY } from '../../utils/date';
import type { ClassRosterDto, ClassSummaryDto } from '../../types/class.types';

interface ClassDetailModalProps {
  open: boolean;
  onClose: () => void;
  targetClass: ClassSummaryDto | null;
  onOpenAssignTeacher: (c: ClassSummaryDto) => void;
  onOpenAssignStudents: (c: ClassSummaryDto) => void;
  onRosterUpdated: () => void;
}

export const ClassDetailModal: React.FC<ClassDetailModalProps> = ({
  open,
  onClose,
  targetClass,
  onOpenAssignTeacher,
  onOpenAssignStudents,
  onRosterUpdated,
}) => {
  // The app's confirmation dialog, in place of the browser's window.confirm
  const confirm = useConfirm();
  const [roster, setRoster] = useState<ClassRosterDto | null>(null);
  const [loading, setLoading] = useState(false);
  const [selectedStudentIds, setSelectedStudentIds] = useState<number[]>([]);
  const [removingBatch, setRemovingBatch] = useState(false);
  const [confirmDeleteOpen, setConfirmDeleteOpen] = useState(false);
  const [deletingClass, setDeletingClass] = useState(false);

  useEffect(() => {
    if (open && targetClass) {
      setSelectedStudentIds([]);
      loadRoster();
    }
  }, [open, targetClass]);

  const loadRoster = async () => {
    if (!targetClass) return;
    setLoading(true);
    try {
      const res = await classApi.getClassRoster(targetClass.id);
      if (res.success && res.data) {
        setRoster(res.data);
      }
    } catch {
      toast.error('Lỗi khi tải danh sách học sinh của lớp.');
    } finally {
      setLoading(false);
    }
  };

  const handleToggleStudent = (studentId: number) => {
    setSelectedStudentIds((prev) =>
      prev.includes(studentId) ? prev.filter((id) => id !== studentId) : [...prev, studentId]
    );
  };

  const handleToggleAll = () => {
    if (!roster?.students) return;
    if (selectedStudentIds.length === roster.students.length) {
      setSelectedStudentIds([]);
    } else {
      setSelectedStudentIds(roster.students.map((s) => s.studentId));
    }
  };

  const handleRemoveSelected = async () => {
    if (!targetClass || selectedStudentIds.length === 0) return;

    const removeQuestion = `Bạn có chắc chắn muốn gỡ ${selectedStudentIds.length} học sinh đã chọn khỏi lớp ${targetClass.className}? Thao tác này sẽ đưa các em về trạng thái chưa phân lớp.`;
    if (!(await confirm({ title: 'Gỡ học sinh khỏi lớp', body: removeQuestion, confirmText: 'Gỡ khỏi lớp' }))) {
      return;
    }

    setRemovingBatch(true);
    try {
      const res = await classApi.removeStudentsBatch(targetClass.id, selectedStudentIds);
      if (res.success) {
        toast.success(res.message || `Đã gỡ thành công ${selectedStudentIds.length} học sinh khỏi lớp!`);
        setSelectedStudentIds([]);
        loadRoster();
        onRosterUpdated();
      } else {
        toast.error(res.message || 'Gỡ học sinh thất bại.');
      }
    } catch (err: any) {
      toast.error(err.response?.data?.message || 'Có lỗi xảy ra khi gỡ học sinh khỏi lớp.');
    } finally {
      setRemovingBatch(false);
    }
  };

  const handleRemoveStudent = async (studentId: number, studentName: string) => {
    if (!targetClass) return;
    if (!(await confirm({ title: 'Gỡ học sinh khỏi lớp', body: `Bạn có chắc chắn muốn gỡ học sinh ${studentName} khỏi lớp ${targetClass.className}?`, confirmText: 'Gỡ khỏi lớp' }))) {
      return;
    }

    try {
      const res = await classApi.removeStudent(targetClass.id, studentId);
      if (res.success) {
        toast.success(`Đã gỡ học sinh khỏi lớp!`);
        setSelectedStudentIds((prev) => prev.filter((id) => id !== studentId));
        loadRoster();
        onRosterUpdated();
      } else {
        toast.error(res.message || 'Không thể gỡ học sinh.');
      }
    } catch (err: any) {
      toast.error(err.response?.data?.message || 'Lỗi khi gỡ học sinh.');
    }
  };

  const handleDeleteClass = () => {
    if (!targetClass) return;
    const enrolled = roster?.students?.length ?? targetClass.enrolledCount ?? targetClass.enrolledStudentsCount ?? 0;
    if (enrolled > 0) {
      toast.error(`Không thể xóa lớp học vì lớp đang có ${enrolled} học sinh. Chỉ có thể xóa lớp học khi sĩ số bằng 0.`);
      return;
    }

    if (targetClass.homeroomTeacherStaffId || targetClass.homeroomTeacherUserId || targetClass.homeroomTeacherName) {
      toast.error(`Lớp ${targetClass.className} đang có Giáo viên chủ nhiệm phân công. Vui lòng gỡ GVCN trước khi xóa lớp.`);
      return;
    }

    setConfirmDeleteOpen(true);
  };

  const executeDeleteClass = async () => {
    if (!targetClass) return;
    setDeletingClass(true);
    try {
      const res = await classApi.deleteClass(targetClass.id);
      if (res.success) {
        toast.success(`Đã xóa lớp ${targetClass.className} thành công!`);
        setConfirmDeleteOpen(false);
        onRosterUpdated();
        onClose();
      } else {
        toast.error(res.errors?.[0] || res.message || 'Xóa lớp học thất bại.');
      }
    } catch (err: any) {
      const msg = err.response?.data?.errors?.[0] || err.response?.data?.message || 'Có lỗi xảy ra khi xóa lớp học.';
      toast.error(msg);
    } finally {
      setDeletingClass(false);
    }
  };

  if (!targetClass) return null;

  const canManage = (() => {
    try {
      const raw = window.sessionStorage.getItem('sawp_user') || window.localStorage.getItem('sawp_user');
      if (!raw) return false;
      const parsed = JSON.parse(raw);
      const roles: string[] = parsed?.roles ?? (parsed?.role ? [parsed.role] : []);
      return roles.some((r) => typeof r === 'string' && r.toLowerCase() === 'officestaff');
    } catch {
      return false;
    }
  })();

  const currentEnrolled = roster?.students?.length ?? targetClass.enrolledCount ?? targetClass.enrolledStudentsCount ?? 0;
  const isClassFull = targetClass.capacity > 0 && currentEnrolled >= targetClass.capacity;

  return (
    <GeometricModal
      open={open}
      onClose={onClose}
      title={`Chi tiết Lớp ${targetClass.className}`}
      badgeText={`Khối ${targetClass.grade} • Năm học ${targetClass.schoolYearName}`}
      badgeColor="violet"
      icon={<GraduationCap size={24} color="#1E293B" strokeWidth={2.5} />}
      iconBg="var(--color-accent-soft)"
      maxWidth="lg"
    >
      <div style={{ display: 'flex', flexDirection: 'column', gap: 16 }}>
        {/* Top Summary Bar */}
        <div
          style={{
            display: 'grid',
            gridTemplateColumns: '1fr 1fr',
            gap: 12,
            background: 'var(--color-bg)',
            padding: 16,
            borderRadius: 'var(--radius-md)',
            border: 'var(--border)',
          }}
        >
          {/* GVCN */}
          <div>
            <div style={{ fontSize: 'var(--type-helper)', textTransform: 'uppercase', color: 'var(--text-secondary)', fontWeight: 700 }}>
              Giáo viên chủ nhiệm
            </div>
            <div style={{ display: 'flex', alignItems: 'center', gap: 8, marginTop: 4 }}>
              <UserCheck size={18} color="var(--color-quaternary)" />
              <strong style={{ fontSize: 'var(--type-body)' }}>
                {targetClass.homeroomTeacherName || 'Chưa phân công'}
              </strong>
              {canManage && (
                <button
                  type="button"
                  className="btn btn--secondary btn--sm"
                  style={{ padding: '2px 8px', fontSize: 'var(--type-helper)', marginLeft: 'auto' }}
                  onClick={() => onOpenAssignTeacher(targetClass)}
                >
                  {targetClass.homeroomTeacherName ? 'Đổi GVCN' : '+ Phân công'}
                </button>
              )}
            </div>
          </div>

          {/* Class size */}
          <div>
            <div style={{ fontSize: 'var(--type-helper)', textTransform: 'uppercase', color: 'var(--text-secondary)', fontWeight: 700 }}>
              Sĩ số hiện tại
            </div>
            <div style={{ display: 'flex', alignItems: 'center', gap: 10, marginTop: 4 }}>
              <span className="badge badge--mint">
                {currentEnrolled} / {targetClass.capacity} học sinh
              </span>
            </div>
          </div>
        </div>

        {/* Action Row */}
        <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', flexWrap: 'wrap', gap: 8 }}>
          <div style={{ display: 'flex', gap: 8, alignItems: 'center', flexWrap: 'wrap' }}>
            {canManage && (
              <button
                type="button"
                className="btn btn--primary btn--sm"
                onClick={() => onOpenAssignStudents(targetClass)}
                disabled={isClassFull}
              >
                <UserPlus size={16} /> Xếp thêm học sinh
              </button>
            )}
            {canManage && selectedStudentIds.length > 0 && (
              <button
                type="button"
                className="btn btn--secondary btn--sm"
                onClick={handleRemoveSelected}
                disabled={removingBatch}
                title="Gỡ các học sinh đã chọn ra khỏi lớp"
                style={{
                  color: 'var(--text-error)',
                  borderColor: '#FECACA',
                  backgroundColor: '#FEF2F2',
                  fontWeight: 800,
                  gap: 6,
                }}
              >
                <Trash2 size={15} />
                {removingBatch ? 'Đang gỡ...' : `Gỡ ${selectedStudentIds.length} học sinh đã chọn`}
              </button>
            )}
          </div>
          <span style={{ fontSize: 'var(--type-helper)', color: 'var(--text-secondary)' }}>
            {selectedStudentIds.length > 0 ? (
              <>
                Đã chọn <strong>{selectedStudentIds.length}</strong> / <strong>{roster?.students.length ?? 0}</strong> học sinh
              </>
            ) : (
              <>
                Danh sách gồm <strong>{roster?.students.length ?? 0}</strong> học sinh
              </>
            )}
          </span>
        </div>

        {/* Student Roster Table */}
        {loading ? (
          <div style={{ textAlign: 'center', padding: 24 }}>Đang tải danh sách học sinh...</div>
        ) : !roster || roster.students.length === 0 ? (
          <div className="card empty-state" style={{ padding: 28, textAlign: 'center' }}>
            <Users size={36} color="var(--color-muted-fg)" style={{ margin: '0 auto 8px' }} />
            <p style={{ margin: 0, color: 'var(--text-secondary)' }}>
              {canManage ? (
                <>Lớp này hiện chưa có học sinh nào. Bấm nút <strong>&quot;Xếp thêm học sinh&quot;</strong> ở trên để thêm.</>
              ) : (
                'Lớp này hiện chưa có học sinh nào.'
              )}
            </p>
          </div>
        ) : (
          <div className="data-table-wrapper" style={{ maxHeight: 320 }}>
            <table className="data-table">
              <thead>
                <tr>
                  {canManage && (
                    <th style={{ width: 38, textAlign: 'center' }}>
                      <input
                        type="checkbox"
                        checked={roster.students.length > 0 && selectedStudentIds.length === roster.students.length}
                        onChange={handleToggleAll}
                        title="Chọn / Bỏ chọn tất cả học sinh"
                        style={{ cursor: 'pointer', width: 16, height: 16 }}
                      />
                    </th>
                  )}
                  <th>STT</th>
                  <th>Mã HS</th>
                  <th>Họ và tên</th>
                  <th>Ngày sinh</th>
                  <th>Giới tính</th>
                  <th>Phụ huynh</th>
                  <th>SĐT Phụ huynh</th>
                  {canManage && <th style={{ textAlign: 'center' }}>Thao tác</th>}
                </tr>
              </thead>
              <tbody>
                {roster.students.map((s, idx) => {
                  const isSelected = selectedStudentIds.includes(s.studentId);
                  return (
                    <tr
                      key={s.studentId}
                      style={{
                        backgroundColor: isSelected ? 'var(--color-tertiary-soft, #FEF9C3)' : undefined,
                        transition: 'background-color 0.15s ease',
                      }}
                    >
                      {canManage && (
                        <td style={{ textAlign: 'center' }}>
                          <input
                            type="checkbox"
                            checked={isSelected}
                            onChange={() => handleToggleStudent(s.studentId)}
                            style={{ cursor: 'pointer', width: 16, height: 16 }}
                          />
                        </td>
                      )}
                      <td>{idx + 1}</td>
                      <td style={{ fontWeight: 700 }}>{s.studentCode}</td>
                      <td>{s.fullName}</td>
                      <td>{formatDDMMYYYY(s.dateOfBirth)}</td>
                      <td>{s.gender}</td>
                      <td>{s.primaryGuardianName || '-'}</td>
                      <td>{s.primaryGuardianPhone || '-'}</td>
                      {canManage && (
                        <td style={{ textAlign: 'center' }}>
                          <button
                            type="button"
                            className="btn btn--secondary btn--sm"
                            style={{ padding: '4px 8px', color: 'var(--text-error)', borderColor: '#FECACA', backgroundColor: '#FEF2F2' }}
                            onClick={() => handleRemoveStudent(s.studentId, s.fullName)}
                            title="Gỡ học sinh này khỏi lớp"
                          >
                            <Trash2 size={14} /> Gỡ
                          </button>
                        </td>
                      )}
                    </tr>
                  );
                })}
              </tbody>
            </table>
          </div>
        )}

        <div style={{ display: 'flex', justifyContent: canManage ? 'space-between' : 'flex-end', alignItems: 'center', marginTop: 10 }}>
          {canManage && (
            <button
              type="button"
              className="btn btn--secondary btn--sm"
              style={{ color: 'var(--text-error)', borderColor: '#FECACA', backgroundColor: '#FEF2F2', gap: 6 }}
              onClick={handleDeleteClass}
              title="Xóa lớp học (chỉ khi sĩ số = 0)"
            >
              <Trash2 size={15} /> Xóa lớp học
            </button>
          )}
          <button type="button" className="btn btn--secondary" onClick={onClose}>
            Đóng
          </button>
        </div>
      </div>

      <ConfirmDialog
        open={confirmDeleteOpen}
        title={`Xác nhận xóa Lớp ${targetClass.className}`}
        confirmText={deletingClass ? 'Đang xóa...' : 'Xác nhận xóa'}
        cancelText="Hủy"
        busy={deletingClass}
        onConfirm={executeDeleteClass}
        onCancel={() => !deletingClass && setConfirmDeleteOpen(false)}
      >
        <p style={{ margin: 0 }}>
          Bạn có chắc chắn muốn xóa <strong>Lớp {targetClass.className}</strong> khỏi danh sách năm học? Thao tác này không thể hoàn tác.
        </p>
      </ConfirmDialog>
    </GeometricModal>
  );
};
