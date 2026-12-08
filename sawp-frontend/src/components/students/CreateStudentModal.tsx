import { useEffect, useState } from 'react';
import { AlertCircle, Check, UserPlus } from 'lucide-react';
import toast from 'react-hot-toast';
import { GeometricModal } from '../common/GeometricModal';
import { studentApi } from '../../services/implementations/studentApi';
import type { CreateStudentDto, StudentProfileDto } from '../../types/student.types';
import { CustomSelect } from '../common/CustomSelect';
import { STUDENT_CODE_REGEX, STUDENT_CODE_RULE, guardianFieldErrors, validatePersonFullName } from '../../utils/validation';
import { toastErrors } from '../../utils/errorToast';
import NameCaseHint from '../common/NameCaseHint';

/** What the form edits; sent to the API with the backend's field names (toCreateStudentPayload). */
interface StudentFormState {
  studentCode: string;
  fullName: string;
  dateOfBirth: string;
  gender: string;
  address?: string;
  parentFullName?: string;
  parentPhone?: string;
  parentEmail?: string;
  parentAddress?: string;
  parentRelationship?: string;
}

const RELATIONSHIP_VALUE: Record<string, number> = { 'Bố': 1, 'Mẹ': 2, 'Người giám hộ': 3 };

/**
 * Maps the form to POST /students. OVR-18: a student is created without a class; placement is done later by the
 * class-assignment import or by assigning students to a class, where the school year is explicit.
 */
const toCreateStudentPayload = (f: StudentFormState): CreateStudentDto => {
  const guardianName = f.parentFullName?.trim();
  return {
    studentCode: f.studentCode.trim(),
    fullName: f.fullName.trim(),
    dateOfBirth: f.dateOfBirth,
    gender: f.gender,
    residentialArea: f.address?.trim() || undefined,
    // OVR-15: every new student has its primary guardian
    initialGuardian: {
      fullName: guardianName ?? '',
      phoneNumber: f.parentPhone?.trim() || undefined,
      email: f.parentEmail?.trim() || undefined,
      address: f.parentAddress?.trim() || undefined,
      relationship: RELATIONSHIP_VALUE[f.parentRelationship ?? ''] ?? 3,
      isPrimaryContact: true,
    },
  };
};

interface CreateStudentModalProps {
  open: boolean;
  onClose: () => void;
  onCreated: (student: StudentProfileDto) => void;
  onDuplicateDetected: (pending: CreateStudentDto, existing: StudentProfileDto) => void;
}

const createInitialFormState = (): StudentFormState => ({
  studentCode: '',
  fullName: '',
  dateOfBirth: '2020-01-01',
  gender: 'Nam',
  address: '',
  parentFullName: '',
  parentPhone: '',
  parentEmail: '',
  parentAddress: '',
  parentRelationship: 'Bố',
});


export const CreateStudentModal: React.FC<CreateStudentModalProps> = ({
  open,
  onClose,
  onCreated,
  onDuplicateDetected,
}) => {
  const [formData, setFormData] = useState<StudentFormState>(createInitialFormState);

  const [loading, setLoading] = useState(false);
  const [dupChecking, setDupChecking] = useState(false);
  const [dupWarning, setDupWarning] = useState<string | null>(null);

  useEffect(() => {
    if (open) {
      setFormData(createInitialFormState());
      setDupWarning(null);
    }
  }, [open]);

  const checkCodeDuplicate = async (code: string) => {
    if (!code.trim()) return;
    setDupChecking(true);
    setDupWarning(null);
    try {
      const res = await studentApi.checkDuplicate(code.trim());
      if (res.data?.isDuplicate) {
        setDupWarning(res.data.message || 'Mã học sinh đã tồn tại!');
      }
    } catch {
      // ignore
    } finally {
      setDupChecking(false);
    }
  };

  const currentYear = new Date().getFullYear();
  const maxBirthDate = `${currentYear - 5}-12-31`;
  const minBirthDate = '1920-01-01';

  const handleSubmit = async (e: React.FormEvent) => {
    e.preventDefault();
    // Values are checked as typed (only leading/trailing spaces ignored) and every field error is shown together
    const errors: string[] = [];
    const code = formData.studentCode.trim();
    if (!code) errors.push('Vui lòng nhập Mã học sinh.');
    else if (!STUDENT_CODE_REGEX.test(code)) errors.push(`Mã học sinh '${code}' không hợp lệ (${STUDENT_CODE_RULE}).`);
    const nameErr = validatePersonFullName(formData.fullName, 'Họ và tên học sinh');
    if (nameErr) errors.push(nameErr);
    if (!formData.dateOfBirth) errors.push('Vui lòng chọn ngày sinh của học sinh!');
    errors.push(
      ...guardianFieldErrors({
        fullName: formData.parentFullName ?? '',
        phoneNumber: formData.parentPhone ?? '',
        email: formData.parentEmail ?? '',
        address: formData.parentAddress ?? '',
      }),
    );
    if (errors.length > 0) {
      toastErrors(errors);
      return;
    }

    const birthDate = new Date(formData.dateOfBirth);
    const today = new Date();
    if (isNaN(birthDate.getTime()) || birthDate >= today || birthDate.getFullYear() < 1900) {
      toast.error('Ngày sinh không hợp lệ (không thể là ngày trong tương lai)!');
      return;
    }

    const age = today.getFullYear() - birthDate.getFullYear();
    if (age < 5) {
      toast.error(`Độ tuổi của học sinh không hợp lệ (${age} tuổi). Học sinh tiểu học phải từ 5 tuổi trở lên.`);
      return;
    }

    let allowAgeException = false;
    let ageExceptionReason: string | undefined;
    if (age > 15) {
      const confirmed = window.confirm(
        `Cảnh báo ngoại lệ độ tuổi: Học sinh này ${age} tuổi (vượt quá trần tiểu học 5–15 tuổi).\n\nBạn có chắc chắn muốn xác nhận trường hợp ngoại lệ quá tuổi và lưu hồ sơ này (sẽ ghi nhật ký hệ thống)?`
      );
      if (!confirmed) {
        return;
      }
      allowAgeException = true;
      ageExceptionReason = `Xác nhận ngoại lệ học sinh quá tuổi (${age} tuổi) khi tạo hồ sơ.`;
    }

    setLoading(true);
    const payload: CreateStudentDto = {
      ...toCreateStudentPayload(formData),
      allowAgeException,
      ageExceptionReason,
    };
    try {
      const res = await studentApi.createStudent(payload);

      if (res.success && res.data) {
        toast.success(res.message || 'Tạo hồ sơ học sinh thành công!');
        onCreated(res.data);
        onClose();
      } else {
        toastErrors(res.errors ?? [], res.message || 'Tạo hồ sơ thất bại.');
      }
    } catch (err: any) {
      // 409 Conflict - MSG12 duplicate detection
      if (err.response?.status === 409) {
        toast.error('Mã học sinh đã tồn tại trong hệ thống. Đang chuyển sang màn hình giải quyết trùng lặp.');
        // fetch existing info
        const dupRes = await studentApi.checkDuplicate(formData.studentCode.trim());
        if (dupRes.data?.existingStudent) {
          // The caller shows the duplicate resolution; the form stays as typed underneath it.
          onDuplicateDetected(payload, dupRes.data.existingStudent);
        }
      } else {
        // e.g. MSG01 with the reason (invalid email, conflicting identity card / email of guardian records)
        toastErrors(err.response?.data?.errors ?? [], err.response?.data?.message || 'Lỗi khi tạo hồ sơ học sinh.');
      }
    } finally {
      setLoading(false);
    }
  };

  return (
    <GeometricModal
      open={open}
      onClose={onClose}
      title="Thêm hồ sơ học sinh mới"
      badgeText="Tạo mới hồ sơ"
      badgeColor="mint"
      icon={<UserPlus size={24} color="var(--color-fg)" strokeWidth={2.5} />}
      iconBg="var(--color-quaternary)"
      maxWidth="lg"
    >
      <form onSubmit={handleSubmit} style={{ display: 'flex', flexDirection: 'column', gap: 18 }}>
        {/* Section 1: Thông tin học sinh */}
        <div>
          <h2 style={{ fontSize: 'var(--type-heading-2)', color: 'var(--text-primary)', margin: '0 0 12px' }}>
            1. Thông tin học sinh
          </h2>
          <div className="form-grid-2">
            <div className="field">
              <label className="label" htmlFor="new-student-code">Mã học sinh (*)</label>
              <input
                id="new-student-code"
                type="text"
                className="input"
                placeholder="VD: HS2026001"
                required
                value={formData.studentCode}
                onChange={(e) => {
                  setFormData({ ...formData, studentCode: e.target.value });
                  setDupWarning(null);
                }}
                onBlur={(e) => checkCodeDuplicate(e.target.value)}
              />
              {dupChecking && <small style={{ color: 'var(--text-secondary)', fontSize: 'var(--type-helper)' }}>Đang kiểm tra trùng lặp...</small>}
              {dupWarning && (
                <div role="alert" style={{ color: 'var(--text-error)', fontSize: 'var(--type-helper)', display: 'flex', alignItems: 'center', gap: 4, marginTop: 4 }}>
                  <AlertCircle size={14} /> {dupWarning}
                </div>
              )}
            </div>

            <div className="field">
              <label className="label" htmlFor="new-student-name">Họ và tên (*)</label>
              <input
                id="new-student-name"
                type="text"
                className="input"
                placeholder="Nguyễn Văn An"
                required
                value={formData.fullName}
                onChange={(e) => setFormData({ ...formData, fullName: e.target.value })}
              />
              <NameCaseHint value={formData.fullName} onAccept={(suggestedName) => setFormData({ ...formData, fullName: suggestedName })} />
            </div>

            <div className="field">
              <label className="label" htmlFor="new-student-dob">Ngày sinh (*)</label>
              <input
                id="new-student-dob"
                type="date"
                className="input"
                required
                max={maxBirthDate}
                min={minBirthDate}
                value={formData.dateOfBirth}
                onChange={(e) => setFormData({ ...formData, dateOfBirth: e.target.value })}
              />
              <small style={{ color: 'var(--text-secondary)', fontSize: 'var(--type-helper)', marginTop: 4, display: 'block' }}>
                Độ tuổi tiểu học chuẩn: từ 5 đến 15 tuổi. Trường hợp quá 15 tuổi sẽ yêu cầu xác nhận ngoại lệ khi lưu.
              </small>
            </div>

            <div className="field">
              <label className="label" htmlFor="new-student-gender">Giới tính</label>
              <CustomSelect
                id="new-student-gender"
                className="select"
                value={formData.gender}
                onChange={(e) => setFormData({ ...formData, gender: e.target.value })}
              >
                <option value="Nam">Nam</option>
                <option value="Nữ">Nữ</option>
              </CustomSelect>
            </div>

            <div className="field" style={{ gridColumn: 'span 2' }}>
              <label className="label" htmlFor="new-student-address">Địa chỉ thường trú</label>
              <input
                id="new-student-address"
                type="text"
                className="input"
                placeholder="Số nhà, đường, phường/xã, quận/huyện..."
                value={formData.address || ''}
                onChange={(e) => setFormData({ ...formData, address: e.target.value })}
              />
            </div>

          </div>
        </div>

        <p style={{ margin: 0, fontSize: 'var(--type-helper)', color: 'var(--text-secondary)' }}>
          Học sinh được xếp lớp sau khi tạo hồ sơ, bằng chức năng nhập xếp lớp từ tệp hoặc xếp học sinh vào lớp của năm học
          tương ứng.
        </p>

        {/* Section 2: Thông tin phụ huynh */}
        <div style={{ borderTop: '2px dashed var(--color-border)', paddingTop: 14 }}>
          <h2 style={{ fontSize: 'var(--type-heading-2)', color: 'var(--text-primary)', margin: '0 0 12px' }}>
            2. Thông tin phụ huynh / Người giám hộ
          </h2>
          <div className="form-grid-2">
            <div className="field">
              <label className="label" htmlFor="new-guardian-name">Họ tên phụ huynh (*)</label>
              <input
                id="new-guardian-name"
                type="text"
                className="input"
                placeholder="Nguyễn Văn Nam"
                value={formData.parentFullName || ''}
                onChange={(e) => setFormData({ ...formData, parentFullName: e.target.value })}
              />
              <NameCaseHint value={formData.parentFullName || ''} onAccept={(suggestedName) => setFormData({ ...formData, parentFullName: suggestedName })} />
            </div>

            <div className="field">
              <label className="label" htmlFor="new-guardian-phone">Số điện thoại liên hệ (SĐT hoặc Email *)</label>
              <input
                id="new-guardian-phone"
                type="tel"
                className="input"
                placeholder="0912345678"
                maxLength={10}
                value={formData.parentPhone || ''}
                onChange={(e) => setFormData({ ...formData, parentPhone: e.target.value })}
              />
              <small style={{ color: 'var(--text-secondary)', fontSize: 'var(--type-helper)' }}>
                Bao gồm đúng 10 chữ số, bắt đầu bằng số 0 (ví dụ: 0912345678).
              </small>
            </div>

            <div className="field">
              <label className="label" htmlFor="new-guardian-email">Email phụ huynh (SĐT hoặc Email *)</label>
              <input
                id="new-guardian-email"
                type="email"
                className="input"
                placeholder="ten@example.com"
                value={formData.parentEmail || ''}
                onChange={(e) => setFormData({ ...formData, parentEmail: e.target.value })}
              />
              <small style={{ color: 'var(--text-secondary)', fontSize: 'var(--type-helper)' }}>
                Cần ít nhất SĐT hoặc Email. Cần có email để sau này cấp tài khoản phụ huynh.
              </small>
            </div>

            <div className="field">
              <label className="label" htmlFor="new-guardian-relationship">Mối quan hệ (*)</label>
              <CustomSelect
                id="new-guardian-relationship"
                className="select"
                value={formData.parentRelationship || 'Bố'}
                onChange={(e) => setFormData({ ...formData, parentRelationship: e.target.value })}
              >
                <option value="Bố">Bố</option>
                <option value="Mẹ">Mẹ</option>
                <option value="Người giám hộ">Người giám hộ</option>
              </CustomSelect>
            </div>

            <div className="field" style={{ gridColumn: 'span 2' }}>
              <label className="label" htmlFor="new-guardian-address">Địa chỉ phụ huynh (*)</label>
              <div style={{ display: 'flex', gap: 8 }}>
                <input
                id="new-guardian-address"
                  type="text"
                  className="input"
                  placeholder="Địa chỉ liên hệ của phụ huynh"
                  value={formData.parentAddress || ''}
                  onChange={(e) => setFormData({ ...formData, parentAddress: e.target.value })}
                />
                <button
                  type="button"
                  className="btn btn--secondary btn--sm"
                  disabled={!formData.address?.trim()}
                  onClick={() => setFormData({ ...formData, parentAddress: formData.address })}
                >
                  Giống địa chỉ học sinh
                </button>
              </div>
            </div>
          </div>
        </div>

        {/* Action Buttons */}
        <div style={{ display: 'flex', justifyContent: 'flex-end', gap: 10, marginTop: 10 }}>
          <button type="button" className="btn btn--secondary" onClick={onClose} disabled={loading}>
            Hủy
          </button>
          <button type="submit" className="btn btn--primary" disabled={loading}>
            {loading ? 'Đang tạo...' : 'Lưu hồ sơ học sinh'}
            <Check size={18} />
          </button>
        </div>
      </form>
    </GeometricModal>
  );
};
