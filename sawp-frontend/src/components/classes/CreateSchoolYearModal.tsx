import React, { useState } from 'react';
import FieldError from '../common/FieldError';
import { DateInput } from '../common/DateInput';
import type { DateTextState } from '../common/DateInput';
import { Calendar, CalendarPlus, Check, Sparkles } from 'lucide-react';
import toast from 'react-hot-toast';
import { GeometricModal } from '../common/GeometricModal';
import { classApi } from '../../services/implementations/classApi';
import type { SchoolYearDto } from '../../types/class.types';
import { schoolNow } from '../../utils/date';

/** The error of a date box whose text is not a date in the DD/MM/YYYY form. */
const DATE_FORMAT_ERROR = 'Ngày không hợp lệ: hãy nhập theo dạng DD/MM/YYYY, ví dụ 01/09/2027.';

/** The errors of the form, each shown under its own field; `form` is an answer of the server, shown above the buttons. */
interface SchoolYearFormErrors {
  startDate?: string;
  endDate?: string;
  form?: string;
}

/**
 * The school year name, built from the years of the two dates: start 01/09/2027 and end 31/05/2028 give "2027-2028".
 * Empty while a date is missing.
 */
function schoolYearName(startDate: string, endDate: string): string {
  if (!startDate || !endDate) return '';
  return `${startDate.slice(0, 4)}-${endDate.slice(0, 4)}`;
}

/** Shortest and longest school year, in days. */
const MIN_SCHOOL_YEAR_DAYS = 60;
const MAX_SCHOOL_YEAR_DAYS = 450;

const MILLISECONDS_PER_DAY = 1000 * 3600 * 24;

/** Adds an error to a field unless the field already has one (the first problem of a field is the one to fix first). */
function addError(errors: SchoolYearFormErrors, field: 'startDate' | 'endDate', message: string) {
  if (!errors[field]) {
    errors[field] = message;
  }
}

/** Checks the form and returns every problem found, by field, so the user sees them all at once. */
function validateSchoolYear(
  startDate: string,
  endDate: string,
  currentYear: number,
  existingYears: SchoolYearDto[],
): SchoolYearFormErrors {
  const errors: SchoolYearFormErrors = {};

  if (!startDate) {
    addError(errors, 'startDate', 'Vui lòng chọn ngày bắt đầu năm học.');
  }
  if (!endDate) {
    addError(errors, 'endDate', 'Vui lòng chọn ngày kết thúc năm học.');
  }
  if (!startDate || !endDate) {
    return errors;
  }

  const start = new Date(startDate);
  const end = new Date(endDate);
  if (start >= end) {
    addError(errors, 'endDate', 'Ngày bắt đầu phải trước ngày kết thúc năm học.');
    return errors;
  }

  // The name is built from the two years, so the rules of the name are rules of the dates
  const startYear = start.getFullYear();
  const endYear = end.getFullYear();
  const minAllowedYear = currentYear - 5;
  const maxAllowedYear = currentYear + 5;
  if (startYear < minAllowedYear || startYear > maxAllowedYear) {
    addError(errors, 'startDate', `Năm bắt đầu năm học phải nằm trong khoảng từ ${minAllowedYear} đến ${maxAllowedYear}.`);
  }
  if (endYear !== startYear + 1) {
    addError(
      errors,
      'endDate',
      `Năm của ngày kết thúc (${endYear}) phải bằng năm của ngày bắt đầu (${startYear}) + 1, để tên năm học là ${startYear}-${startYear + 1}.`,
    );
  }

  for (const year of existingYears) {
    const yearStart = new Date(year.startDate).toISOString().slice(0, 10);
    const yearEnd = new Date(year.endDate).toISOString().slice(0, 10);
    if (yearStart <= endDate && startDate <= yearEnd) {
      addError(errors, 'startDate', `Khoảng thời gian bị chồng lấn với năm học '${year.yearName}'.`);
    }
  }

  const days = (end.getTime() - start.getTime()) / MILLISECONDS_PER_DAY;
  if (days < MIN_SCHOOL_YEAR_DAYS) {
    addError(errors, 'endDate', 'Thời lượng năm học quá ngắn (tối thiểu 60 ngày). Vui lòng kiểm tra lại ngày.');
  }
  if (days > MAX_SCHOOL_YEAR_DAYS) {
    addError(
      errors,
      'endDate',
      'Thời lượng năm học không được vượt quá 15 tháng (tối đa 450 ngày). Vui lòng kiểm tra lại năm bắt đầu/kết thúc.',
    );
  }
  return errors;
}

interface CreateSchoolYearModalProps {
  open: boolean;
  onClose: () => void;
  onYearCreated: (newYear: SchoolYearDto) => void;
  existingYears?: SchoolYearDto[];
}

export const CreateSchoolYearModal: React.FC<CreateSchoolYearModalProps> = ({
  open,
  onClose,
  onYearCreated,
  existingYears = [],
}) => {
  const currentYear = schoolNow().getFullYear();
  const nextYear = currentYear + 1;

  const [startDate, setStartDate] = useState(`${nextYear}-09-01`);
  const [endDate, setEndDate] = useState(`${nextYear + 1}-05-31`);
  // Whether the text typed in each date box is a date; text that is not one is kept as typed and reported
  const [startDateText, setStartDateText] = useState<DateTextState>('valid');
  const [endDateText, setEndDateText] = useState<DateTextState>('valid');
  const [loading, setLoading] = useState(false);
  const [errors, setErrors] = useState<SchoolYearFormErrors>({});

  // Read-only: always the years of the two dates
  const yearName = schoolYearName(startDate, endDate);

  const handleSubmit = async (e: React.FormEvent) => {
    e.preventDefault();

    const found = validateSchoolYear(startDate, endDate, currentYear, existingYears);
    // A box whose text is not a date: its own error, instead of a check on the last date it held
    if (startDateText === 'invalid') found.startDate = DATE_FORMAT_ERROR;
    if (endDateText === 'invalid') found.endDate = DATE_FORMAT_ERROR;
    setErrors(found);
    if (found.startDate || found.endDate) {
      return;
    }

    setLoading(true);
    try {
      const res = await classApi.createSchoolYear({
        yearName,
        startDate,
        endDate,
      });

      if (res.success && res.data) {
        toast.success(`Đã khởi tạo năm học '${res.data.yearName}' thành công!`);
        onYearCreated(res.data);
        onClose();
      } else {
        setErrors({ form: res.message || 'Không thể tạo năm học mới.' });
      }
    } catch (err: any) {
      const message =
        err?.response?.data?.errors?.[0] ||
        err?.response?.data?.message ||
        (err instanceof Error ? err.message : 'Lỗi khi khởi tạo năm học mới.');
      setErrors({ form: message });
    } finally {
      setLoading(false);
    }
  };

  return (
    <GeometricModal
      open={open}
      onClose={onClose}
      title="Khởi tạo Năm học mới"
      badgeText="Năm học mới"
      badgeColor="amber"
      icon={<CalendarPlus size={24} color="#1E293B" strokeWidth={2.5} />}
      iconBg="#FEF08A"
      maxWidth="md"
    >
      <form noValidate onSubmit={handleSubmit} style={{ display: 'flex', flexDirection: 'column', gap: 16 }}>
        <div className="banner banner--info" style={{ fontSize: 'var(--type-helper)' }}>
          <Sparkles size={18} color="var(--color-tertiary)" style={{ flexShrink: 0, marginTop: 2 }} />
          <div>
            Khởi tạo chu kỳ năm học mới cho nhà trường theo khung kế hoạch của Sở GD&ĐT.
            Sau khi tạo, Giáo vụ có thể bắt đầu <strong>khởi tạo danh sách lớp mục tiêu</strong> cho năm học này.
          </div>
        </div>

        {/* Tên năm học */}
        <div className="field">
          <label className="label" htmlFor="school-year-name">
            Tên năm học
          </label>
          <input
            type="text"
            className="input"
            id="school-year-name"
            value={yearName}
            readOnly
            aria-describedby="school-year-name-hint"
            style={{ background: 'var(--color-muted)', cursor: 'default' }}
          />
          <div id="school-year-name-hint" style={{ fontSize: 'var(--type-helper)', color: 'var(--text-secondary)', marginTop: 4 }}>
            Tự động theo năm của ngày bắt đầu và ngày kết thúc bên dưới.
          </div>
          <div style={{ fontSize: 'var(--type-helper)', color: 'var(--text-secondary)', marginTop: 4 }}>
            Định dạng thông lệ: <strong>YYYY-YYYY</strong> (Ví dụ: 2027-2028)
          </div>
        </div>

        {/* Ngày bắt đầu & Kết thúc */}
        <div style={{ display: 'grid', gridTemplateColumns: 'repeat(auto-fit, minmax(min(100%, 220px), 1fr))', gap: 14 }}>
          <div className="field">
            <label className="label" htmlFor="school-year-start">
              Ngày bắt đầu năm học <span style={{ color: 'var(--text-success)' }}>*</span>
            </label>
            <DateInput
              id="school-year-start"
              value={startDate}
              onChange={(isoDate) => {
                setStartDate(isoDate);
                // A changed field drops its old error; the next press of the button checks it again
                setErrors((previous) => ({ ...previous, startDate: undefined, form: undefined }));
              }}
              onTextStateChange={(state) => {
                setStartDateText(state);
                setErrors((previous) => ({ ...previous, startDate: undefined, form: undefined }));
              }}
              ariaInvalid={errors.startDate ? true : undefined}
              ariaDescribedBy={errors.startDate ? 'school-year-start-error' : undefined}
            />
            <FieldError id="school-year-start-error" message={errors.startDate} />
            <div style={{ fontSize: 'var(--type-helper)', color: 'var(--text-secondary)', marginTop: 4 }}>
              Thường là ngày tựu trường (Tháng 8 hoặc 01/09)
            </div>
          </div>

          <div className="field">
            <label className="label" htmlFor="school-year-end">
              Ngày kết thúc năm học <span style={{ color: 'var(--text-success)' }}>*</span>
            </label>
            <DateInput
              id="school-year-end"
              value={endDate}
              onChange={(isoDate) => {
                setEndDate(isoDate);
                // A changed field drops its old error; the next press of the button checks it again
                setErrors((previous) => ({ ...previous, endDate: undefined, form: undefined }));
              }}
              onTextStateChange={(state) => {
                setEndDateText(state);
                setErrors((previous) => ({ ...previous, endDate: undefined, form: undefined }));
              }}
              ariaInvalid={errors.endDate ? true : undefined}
              ariaDescribedBy={errors.endDate ? 'school-year-end-error' : undefined}
            />
            <FieldError id="school-year-end-error" message={errors.endDate} />
            <div style={{ fontSize: 'var(--type-helper)', color: 'var(--text-secondary)', marginTop: 4 }}>
              Thường là ngày bế giảng (Cuối tháng 5 năm sau)
            </div>
          </div>

          <div
            style={{
              gridColumn: '1 / -1',
              fontSize: 'var(--type-helper)',
              color: 'var(--text-primary)',
              backgroundColor: '#F8FAFC',
              border: '1.5px dashed #CBD5E1',
              padding: '8px 12px',
              borderRadius: 'var(--radius-sm)',
              display: 'flex',
              alignItems: 'center',
              gap: 8,
              fontWeight: 600,
            }}
          >
            <Calendar size={15} color="var(--color-accent)" />
            <span>Định dạng ngày tháng: <strong>DD/MM/YYYY (Ngày/Tháng/Năm)</strong></span>
          </div>
        </div>

        {/* UC-15 step 2, BR-72: a new school year is always created as a Draft */}
        <div
          style={{
            backgroundColor: '#F8FAFC',
            border: '2px solid #E2E8F0',
            borderRadius: 14,
            padding: '12px 14px',
            fontSize: 'var(--type-helper)',
            color: 'var(--text-secondary)',
            fontWeight: 500,
          }}
        >
          Năm học mới được tạo ở trạng thái <strong>Bản nháp</strong>. Sau khi nhập dữ liệu xếp lớp và rà soát từng lớp,
          Giáo vụ kích hoạt năm học để thay thế năm học hiện tại.
        </div>

        {errors.form && (
          <div className="banner banner--danger" role="alert" data-testid="school-year-form-error">
            {errors.form}
          </div>
        )}

        {/* Actions */}
        <div style={{ display: 'flex', justifyContent: 'flex-end', gap: 10, marginTop: 10 }}>
          <button
            type="button"
            className="btn btn--secondary"
            onClick={onClose}
            disabled={loading}
          >
            Hủy
          </button>
          <button
            type="submit"
            className="btn btn--primary"
            disabled={loading}
          >
            <Check size={16} />
            {loading ? 'Đang tạo...' : 'Khởi tạo năm học'}
          </button>
        </div>
      </form>
    </GeometricModal>
  );
};
