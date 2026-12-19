import React, { useEffect, useState } from 'react';
import { useConfirm } from '../../contexts/ConfirmContext';
import { Check, GraduationCap, UserCheck } from 'lucide-react';
import toast from 'react-hot-toast';
import { GeometricModal } from '../common/GeometricModal';
import { classApi } from '../../services/implementations/classApi';
import type { ClassSummaryDto, TeacherOptionDto } from '../../types/class.types';
import { CustomSelect } from '../common/CustomSelect';

interface AssignTeacherModalProps {
  open: boolean;
  onClose: () => void;
  targetClass: ClassSummaryDto | null;
  onAssigned: () => void;
}

export const AssignTeacherModal: React.FC<AssignTeacherModalProps> = ({
  open,
  onClose,
  targetClass,
  onAssigned,
}) => {
  // The app's confirmation dialog, in place of the browser's window.confirm
  const confirm = useConfirm();
  const [teachers, setTeachers] = useState<TeacherOptionDto[]>([]);
  const [selectedUserId, setSelectedUserId] = useState<number | undefined>(undefined);
  const [loading, setLoading] = useState(false);
  const [submitting, setSubmitting] = useState(false);
  const [unassigning, setUnassigning] = useState(false);

  useEffect(() => {
    if (open && targetClass) {
      loadTeachers();
      setSelectedUserId(targetClass.homeroomTeacherUserId);
    }
  }, [open, targetClass]);

  const loadTeachers = async () => {
    setLoading(true);
    try {
      const res = await classApi.getEligibleTeachers(targetClass?.schoolYearId);
      if (res.success && res.data) {
        setTeachers(res.data);
      }
    } catch {
      toast.error('Lỗi khi tải danh sách giáo viên.');
    } finally {
      setLoading(false);
    }
  };

  const handleUnassign = async () => {
    if (!targetClass) return;
    if (!(await confirm({ title: 'Gỡ giáo viên chủ nhiệm', body: `Bạn có chắc chắn muốn gỡ Giáo viên chủ nhiệm khỏi lớp ${targetClass.className}?`, confirmText: 'Gỡ' }))) {
      return;
    }
    setUnassigning(true);
    try {
      const res = await classApi.unassignHomeroomTeacher(targetClass.id);
      if (res.success) {
        toast.success(`Đã gỡ GVCN của lớp ${targetClass.className} thành công!`);
        onAssigned();
        onClose();
      } else {
        toast.error(res.errors?.[0] || res.message || 'Gỡ GVCN thất bại.');
      }
    } catch (err: any) {
      toast.error(err.response?.data?.errors?.[0] || err.response?.data?.message || 'Lỗi khi gỡ GVCN.');
    } finally {
      setUnassigning(false);
    }
  };

  const handleAssign = async () => {
    if (!targetClass || !selectedUserId) {
      toast.error('Vui lòng chọn một giáo viên!');
      return;
    }

    setSubmitting(true);
    try {
      const selectedTeacher = teachers.find((t) => t.userId === selectedUserId);
      const staffProfileId = selectedTeacher?.staffProfileId || selectedTeacher?.staffId;
      const res = await classApi.assignHomeroomTeacher(targetClass.id, selectedUserId, staffProfileId);
      if (res.success) {
        toast.success(`Phân công GVCN cho lớp ${targetClass.className} thành công!`);
        onAssigned();
        onClose();
      } else {
        const errorMsg = res.errors?.[0] || res.message || 'Phân công thất bại.';
        toast.error(errorMsg);
      }
    } catch (err: any) {
      const serverError = err.response?.data?.errors?.[0] || err.response?.data?.message || 'Lỗi khi phân công giáo viên chủ nhiệm.';
      toast.error(serverError);
    } finally {
      setSubmitting(false);
    }
  };

  if (!targetClass) return null;

  return (
    <GeometricModal
      open={open}
      onClose={onClose}
      title={`Phân công GVCN: Lớp ${targetClass.className}`}
      badgeText="Phân công GVCN"
      badgeColor="mint"
      icon={<GraduationCap size={24} color="#1E293B" strokeWidth={2.5} />}
      iconBg="var(--color-quaternary)"
      maxWidth="md"
    >
      <div style={{ display: 'flex', flexDirection: 'column', gap: 16 }}>
        <p style={{ fontSize: 'var(--type-helper)', color: 'var(--text-secondary)' }}>
          Lưu ý: Mỗi lớp học chỉ có 01 Giáo viên chủ nhiệm chính thức, và một giáo viên
          chỉ làm chủ nhiệm tối đa 01 lớp trong cùng năm học.
        </p>

        {loading ? (
          <div style={{ textAlign: 'center', padding: 20 }}>Đang tải danh sách giáo viên đủ điều kiện...</div>
        ) : (
          <div className="field">
            <label className="label">Chọn Giáo viên chủ nhiệm</label>
            <CustomSelect
              className="select"
              value={selectedUserId || ''}
              searchable
              searchPlaceholder="Tìm theo tên hoặc mã GV..."
              onChange={(e) => setSelectedUserId(e.target.value ? Number(e.target.value) : undefined)}
            >
              <option value="">-- Chọn giáo viên --</option>
              {teachers.map((t) => {
                const assignedClass = t.currentHomeroomClassName || t.currentAssignedClass;
                const secondaryLabel = t.staffCode;
                return (
                  <option key={t.userId} value={t.userId}>
                    {t.fullName}
                    {secondaryLabel ? ` (${secondaryLabel})` : ''}
                    {assignedClass
                      ? ` - Đang CN lớp: ${assignedClass}`
                      : ' - Chưa chủ nhiệm lớp nào'}
                  </option>
                );
              })}
            </CustomSelect>
          </div>
        )}

        {/* Selected teacher preview card */}
        {selectedUserId && (
          <div
            className="card"
            style={{
              display: 'flex',
              alignItems: 'center',
              gap: 12,
              background: 'var(--color-bg)',
              boxShadow: 'none',
              padding: 12,
            }}
          >
            <UserCheck size={28} color="var(--color-quaternary)" />
            <div>
              <div style={{ fontWeight: 700 }}>
                {teachers.find((t) => t.userId === selectedUserId)?.fullName}
              </div>
              <div style={{ fontSize: 'var(--type-helper)', color: 'var(--text-secondary)' }}>
                {(() => {
                  const selected = teachers.find((t) => t.userId === selectedUserId);
                  if (!selected) return null;
                  const parts = [];
                  if (selected.staffCode) parts.push(`Mã GV: ${selected.staffCode}`);
                  if (selected.department) parts.push(selected.department);
                  if (selected.email) parts.push(selected.email);
                  if (selected.phone) parts.push(`SĐT: ${selected.phone}`);
                  return parts.length > 0 ? parts.join(' • ') : 'Giáo viên cơ hữu';
                })()}
              </div>
            </div>
          </div>
        )}

        <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', gap: 10, marginTop: 10 }}>
          <div>
            {(targetClass.homeroomTeacherStaffId || targetClass.homeroomTeacherUserId || targetClass.homeroomTeacherName) && (
              <button
                type="button"
                className="btn btn--danger"
                onClick={handleUnassign}
                disabled={submitting || unassigning}
              >
                {unassigning ? 'Đang gỡ...' : 'Gỡ GVCN'}
              </button>
            )}
          </div>
          <div style={{ display: 'flex', gap: 10 }}>
            <button type="button" className="btn btn--secondary" onClick={onClose} disabled={submitting || unassigning}>
              Hủy
            </button>
            <button
              type="button"
              className="btn btn--primary"
              onClick={handleAssign}
              disabled={!selectedUserId || submitting || unassigning}
            >
              {submitting ? 'Đang lưu...' : 'Lưu phân công'}
              <Check size={18} />
            </button>
          </div>
        </div>
      </div>
    </GeometricModal>
  );
};
