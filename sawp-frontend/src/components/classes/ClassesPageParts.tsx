import {
  Calendar,
  CalendarPlus,
  CheckCircle2,
  ClipboardCheck,
  FileSpreadsheet,
  GraduationCap,
  Pencil,
  PlusCircle,
  Power,
  RefreshCw,
  Sparkles,
  Trash2,
  UserCheck,
  UserPlus,
  Users,
} from 'lucide-react';
import { CustomSelect } from '../common/CustomSelect';
import type { ClassSummaryDto, SchoolYearDto } from '../../types/class.types';

/*
 * The parts of the Office Staff classes page (/classes). The page keeps the data, the state and the dialogs; these
 * components only draw what they are given and report presses through their handlers.
 */

/** The label of a school year in the year picker, with its state. */
function schoolYearLabel(year: SchoolYearDto): string {
  let state = '';
  if (year.isActive) {
    state = '(Hiện tại)';
  } else if (year.status === 'Draft') {
    state = '(Bản nháp)';
  } else if (year.status === 'Archived') {
    state = '(Đã lưu trữ)';
  }
  return `Năm học ${year.yearName} ${state}`;
}

/** Number of students enrolled in a class (older answers of the server name the field differently). */
function enrolledCountOf(schoolClass: ClassSummaryDto): number {
  return schoolClass.enrolledCount ?? schoolClass.enrolledStudentsCount ?? 0;
}

interface SchoolYearPickerProps {
  schoolYears: SchoolYearDto[];
  selectedYearId: number | undefined;
  activeSchoolYear: SchoolYearDto | null;
  isDraftYear: boolean;
  canManage: boolean;
  onSelectYear: (yearId: number | undefined) => void;
  onCreateYear: () => void;
  onDeleteYear: () => void;
}

/** The school year picker, with the buttons to create a year and to delete a Draft year. */
function SchoolYearPicker({
  schoolYears,
  selectedYearId,
  activeSchoolYear,
  isDraftYear,
  canManage,
  onSelectYear,
  onCreateYear,
  onDeleteYear,
}: SchoolYearPickerProps) {
  let deleteTitle = 'Xóa năm học Bản nháp này cùng các lớp và dữ liệu xếp lớp';
  if (!activeSchoolYear) {
    deleteTitle = 'Chưa chọn năm học';
  } else if (!isDraftYear) {
    deleteTitle = 'Chỉ có thể xóa năm học ở trạng thái Bản nháp';
  }

  return (
    <div style={{ display: 'flex', alignItems: 'center', gap: 8, flexWrap: 'wrap', maxWidth: '100%' }}>
      <div style={{ display: 'inline-flex', alignItems: 'center', gap: 6, maxWidth: '100%' }}>
        <Calendar size={14} color="var(--color-tertiary)" style={{ flexShrink: 0 }} />
        <CustomSelect
          className="select"
          style={{ width: 'auto', minHeight: 32, padding: '2px 12px', fontSize: 'var(--type-helper)', fontWeight: 700, maxWidth: '100%' }}
          value={selectedYearId ?? ''}
          onChange={(e) => onSelectYear(e.target.value ? Number(e.target.value) : undefined)}
        >
          {schoolYears.map((year) => (
            <option key={year.id} value={year.id}>
              {schoolYearLabel(year)}
            </option>
          ))}
        </CustomSelect>
      </div>
      {canManage && (
        <>
          <button
            type="button"
            className="btn btn--secondary btn--sm"
            style={{ minHeight: 32, padding: '2px 10px', fontSize: 'var(--type-helper)', gap: 4 }}
            onClick={onCreateYear}
            title="Khởi tạo năm học mới"
          >
            <CalendarPlus size={14} color="var(--color-tertiary)" />
            + Năm học mới
          </button>
          <button
            type="button"
            className="btn btn--secondary btn--sm"
            style={{
              minHeight: 32,
              padding: '2px 10px',
              fontSize: 'var(--type-helper)',
              gap: 4,
              color: !isDraftYear ? 'var(--text-disabled)' : 'var(--text-error)',
              borderColor: !isDraftYear ? '#CBD5E1' : '#FECACA',
              backgroundColor: !isDraftYear ? '#F1F5F9' : '#FEF2F2',
              cursor: !isDraftYear ? 'not-allowed' : 'pointer',
              opacity: !isDraftYear ? 0.6 : 1,
            }}
            disabled={!isDraftYear}
            onClick={onDeleteYear}
            title={deleteTitle}
          >
            <Trash2 size={13} /> Xóa năm học
          </button>
        </>
      )}
    </div>
  );
}

interface ClassesPageHeaderProps extends SchoolYearPickerProps {
  isArchivedYear: boolean;
  onActivateYear: () => void;
  onImport: () => void;
  onCreateClass: () => void;
}

/** The page title with the school year picker and the page's main actions. */
export function ClassesPageHeader(props: ClassesPageHeaderProps) {
  const { canManage, isDraftYear, isArchivedYear, onActivateYear, onImport, onCreateClass } = props;
  return (
    <header className="page-header" style={{ marginBottom: 20, position: 'relative', zIndex: 1 }}>
      <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'flex-start', flexWrap: 'wrap', gap: 16 }}>
        <div style={{ minWidth: 0, maxWidth: '100%' }}>
          <div style={{ display: 'flex', gap: 10, alignItems: 'center', marginBottom: 8, flexWrap: 'wrap' }}>
            <span className="badge badge--violet">
              <Sparkles size={14} /> Quản trị Lớp học & Xếp lớp
            </span>
            <SchoolYearPicker {...props} />
          </div>
          <h1 style={{ margin: '4px 0 8px' }}>
            Lớp học & <span className="squiggle">Xếp lớp đầu năm</span>
          </h1>
          <p style={{ color: 'var(--text-secondary)', margin: 0 }}>
            Khởi tạo danh sách lớp, phân công giáo viên chủ nhiệm và nhập kết quả xếp lớp do nhà trường quyết định vào năm học Bản nháp.
          </p>
        </div>

        {canManage && (
          <div style={{ display: 'flex', gap: 10, flexWrap: 'wrap' }}>
            {isDraftYear && (
              <>
                <button
                  type="button"
                  className="btn btn--secondary btn--sm"
                  onClick={onActivateYear}
                  title="Kích hoạt năm học khi tất cả các lớp đã được rà soát"
                >
                  <Power size={16} /> Kích hoạt năm học
                </button>
                <button
                  type="button"
                  className="btn btn--primary"
                  onClick={onImport}
                  title="Nhập danh sách lớp, giáo viên chủ nhiệm và xếp lớp học sinh từ Excel file"
                >
                  <FileSpreadsheet size={18} /> Nhập xếp lớp từ Excel file
                </button>
              </>
            )}
            {!isArchivedYear && (
              <button type="button" className="btn btn--primary" onClick={onCreateClass} title="Thêm một lớp học đơn lẻ">
                <PlusCircle size={18} /> + Thêm lớp học
              </button>
            )}
          </div>
        )}
      </div>
    </header>
  );
}

/** The notice that a Draft year is not visible yet, with how many classes are reviewed. */
export function DraftYearBanner({
  yearName,
  reviewedClassesCount,
  totalClasses,
}: {
  yearName: string | undefined;
  reviewedClassesCount: number;
  totalClasses: number;
}) {
  return (
    <div
      className="card"
      data-testid="draft-year-banner"
      style={{ padding: '12px 16px', marginBottom: 16, borderStyle: 'dashed', display: 'flex', gap: 10, alignItems: 'center', flexWrap: 'wrap' }}
    >
      <ClipboardCheck size={20} />
      <span style={{ fontSize: 'var(--type-helper)' }}>
        Năm học <strong>{yearName}</strong> đang ở trạng thái <strong>Bản nháp</strong>: chưa hiển thị với Giáo viên và Phụ
        huynh. Đã rà soát <strong>{reviewedClassesCount} / {totalClasses}</strong> lớp; chỉ kích hoạt được khi tất cả các lớp
        đã được rà soát.
      </span>
    </div>
  );
}

const STAT_VALUE_STYLE = { fontSize: 'var(--type-display)', fontFamily: 'var(--font-heading)', fontWeight: 800 } as const;
const STAT_LABEL_STYLE = {
  fontSize: 'var(--type-helper)',
  textTransform: 'uppercase',
  color: 'var(--text-secondary)',
  fontWeight: 700,
} as const;

/** The counters above the class list: classes, enrolled students against capacity, and reviewed classes of a Draft year. */
export function ClassStatsCards({
  classes,
  isDraftYear,
}: {
  classes: ClassSummaryDto[];
  isDraftYear: boolean;
}) {
  const totalClasses = classes.length;
  let totalEnrolled = 0;
  let totalCapacity = 0;
  let reviewedClassesCount = 0;
  for (const schoolClass of classes) {
    totalEnrolled += enrolledCountOf(schoolClass);
    totalCapacity += schoolClass.capacity;
    if (schoolClass.isReviewed) reviewedClassesCount += 1;
  }
  const fillRate = totalCapacity > 0 ? Math.round((totalEnrolled / totalCapacity) * 100) : 0;

  return (
    <div style={{ display: 'grid', gridTemplateColumns: 'repeat(auto-fit, minmax(220px, 1fr))', gap: 16, marginBottom: 24 }}>
      <div className="stat-card">
        <div className="stat-icon" style={{ background: 'var(--color-accent-soft)' }}>
          <GraduationCap size={22} color="var(--color-accent)" strokeWidth={2.5} />
        </div>
        <div>
          <div style={STAT_VALUE_STYLE}>{totalClasses}</div>
          <div style={STAT_LABEL_STYLE}>Tổng số lớp học</div>
        </div>
      </div>

      <div className="stat-card">
        <div className="stat-icon" style={{ background: 'var(--color-quaternary-soft)' }}>
          <Users size={22} color="var(--color-quaternary)" strokeWidth={2.5} />
        </div>
        <div style={{ flex: 1 }}>
          <div style={STAT_VALUE_STYLE}>
            {totalEnrolled} / {totalCapacity}
          </div>
          <div style={{ ...STAT_LABEL_STYLE, marginBottom: 4 }}>Sĩ số / Chỉ tiêu lớp học ({fillRate}%)</div>
          <div className="progress-track" style={{ height: 8 }}>
            <div className="progress-fill" style={{ width: `${Math.min(fillRate, 100)}%` }} />
          </div>
        </div>
      </div>

      {isDraftYear && (
        <div className="stat-card">
          <div className="stat-icon" style={{ background: 'var(--color-tertiary-soft)' }}>
            <ClipboardCheck size={22} color="var(--color-tertiary)" strokeWidth={2.5} />
          </div>
          <div>
            <div style={STAT_VALUE_STYLE}>
              {reviewedClassesCount} / {totalClasses}
            </div>
            <div style={STAT_LABEL_STYLE}>Lớp đã rà soát</div>
          </div>
        </div>
      )}
    </div>
  );
}

const GRADES = [1, 2, 3, 4, 5];

/** The grade tabs ("all grades", grade 1 to 5) and the reload button. */
export function GradeFilterBar({
  selectedGrade,
  loading,
  onSelectGrade,
  onReload,
}: {
  selectedGrade: number | undefined;
  loading: boolean;
  onSelectGrade: (grade: number | undefined) => void;
  onReload: () => void;
}) {
  return (
    <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', marginBottom: 20, flexWrap: 'wrap', gap: 12 }}>
      <div className="pill-tabs">
        <button
          type="button"
          className={`pill-tab ${selectedGrade === undefined ? 'pill-tab--active' : ''}`}
          aria-pressed={selectedGrade === undefined}
          onClick={() => onSelectGrade(undefined)}
        >
          Tất cả khối lớp
        </button>
        {GRADES.map((grade) => (
          <button
            key={grade}
            type="button"
            className={`pill-tab ${selectedGrade === grade ? 'pill-tab--active' : ''}`}
            aria-pressed={selectedGrade === grade}
            onClick={() => onSelectGrade(grade)}
          >
            Khối {grade}
          </button>
        ))}
      </div>

      <button type="button" className="btn btn--secondary btn--sm" onClick={onReload} title="Tải lại danh sách">
        <RefreshCw size={14} className={loading ? 'animate-spin' : ''} />
        Làm mới
      </button>
    </div>
  );
}

/** Shown while the classes load. */
export function ClassesLoading() {
  return (
    <div className="card" style={{ padding: 48, textAlign: 'center' }}>
      <RefreshCw size={32} className="animate-spin" color="var(--color-muted-fg)" style={{ margin: '0 auto 12px' }} />
      <div style={{ fontWeight: 700, color: 'var(--text-secondary)' }}>Đang tải danh sách lớp học...</div>
    </div>
  );
}

/** Shown when the year (or the chosen grade) has no classes, with the ways to add some. */
export function ClassesEmptyState({
  canImport,
  canCreateClass,
  onImport,
  onCreateClass,
}: {
  canImport: boolean;
  canCreateClass: boolean;
  onImport: () => void;
  onCreateClass: () => void;
}) {
  return (
    <div className="card" style={{ padding: 48, textAlign: 'center', borderStyle: 'dashed' }}>
      <GraduationCap size={48} color="var(--color-muted-fg)" style={{ margin: '0 auto 12px' }} />
      <h3 style={{ margin: '0 0 6px' }}>Chưa có lớp học nào</h3>
      <p style={{ color: 'var(--text-secondary)', margin: '0 0 16px' }}>
        Năm học này chưa có lớp học nào cho khối đã chọn. Bạn có thể thêm lớp học mới hoặc nhập xếp lớp từ Excel file.
      </p>
      <div style={{ display: 'flex', gap: 12, justifyContent: 'center', flexWrap: 'wrap' }}>
        {canImport && (
          <button type="button" className="btn btn--secondary" onClick={onImport}>
            <FileSpreadsheet size={18} /> Nhập xếp lớp từ Excel file
          </button>
        )}
        {canCreateClass && (
          <button type="button" className="btn btn--primary" onClick={onCreateClass}>
            <PlusCircle size={18} /> + Thêm lớp học
          </button>
        )}
      </div>
    </div>
  );
}

/** The review state of a class in a Draft year, or "inactive" for a class that no longer runs. */
function ClassStateBadge({ schoolClass, isDraftYear }: { schoolClass: ClassSummaryDto; isDraftYear: boolean }) {
  if (isDraftYear) {
    if (schoolClass.isReviewed) {
      return (
        <span className="badge badge--green" style={{ fontSize: 'var(--type-helper)', whiteSpace: 'nowrap' }}>
          <CheckCircle2 size={12} /> Đã rà soát
        </span>
      );
    }
    return (
      <span className="badge badge--orange" style={{ fontSize: 'var(--type-helper)', whiteSpace: 'nowrap' }}>
        Chưa rà soát
      </span>
    );
  }
  if (schoolClass.status === 'Inactive') {
    return (
      <span className="badge badge--pink" style={{ fontSize: 'var(--type-helper)', whiteSpace: 'nowrap' }}>
        Ngừng HĐ
      </span>
    );
  }
  return null;
}

const CARD_SMALL_BUTTON_STYLE = {
  padding: '3px 8px',
  minHeight: 24,
  fontSize: 'var(--type-helper)',
  fontWeight: 700,
  gap: 4,
  borderRadius: 6,
} as const;

interface ClassCardProps {
  schoolClass: ClassSummaryDto;
  canManage: boolean;
  isDraftYear: boolean;
  /** The "reviewed" mark of this class is being saved. */
  savingReview: boolean;
  onEdit: () => void;
  onDelete: () => void;
  onAssignTeacher: () => void;
  onAddStudents: () => void;
  onOpenDetail: () => void;
  onMarkReviewed: () => void;
}

/** One class of the list: its name and grade, enrolment, homeroom Teacher and actions. */
export function ClassCard({
  schoolClass,
  canManage,
  isDraftYear,
  savingReview,
  onEdit,
  onDelete,
  onAssignTeacher,
  onAddStudents,
  onOpenDetail,
  onMarkReviewed,
}: ClassCardProps) {
  const enrolled = enrolledCountOf(schoolClass);
  const availableSlots = schoolClass.capacity - enrolled;
  const isFull = availableSlots <= 0;
  const hasTeacher = Boolean(
    schoolClass.homeroomTeacherStaffId || schoolClass.homeroomTeacherUserId || schoolClass.homeroomTeacherName,
  );

  let deleteTitle = 'Xóa lớp học (chỉ khi sĩ số = 0)';
  if (enrolled > 0) {
    deleteTitle = `Không thể xóa vì lớp đang có ${enrolled} học sinh`;
  } else if (hasTeacher) {
    deleteTitle = 'Vui lòng gỡ GVCN trước khi xóa lớp';
  }

  return (
    <div
      className="class-card card request-card-hover"
      style={{
        background: '#FFFFFF',
        border: '1.5px solid #1E293B',
        borderRadius: 16,
        boxShadow: '3px 3px 0 0 #1E293B',
        padding: '16px 18px',
        display: 'flex',
        flexDirection: 'column',
        justifyContent: 'space-between',
      }}
    >
      {/* Header row 1: class name, grade and review status (UC-16 A2) */}
      <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', marginBottom: 8, gap: 8 }}>
        <div style={{ display: 'flex', gap: 6, alignItems: 'center', flexWrap: 'nowrap' }}>
          <span
            style={{
              background: 'var(--color-accent)',
              color: 'var(--text-inverse)',
              fontFamily: 'var(--font-heading)',
              fontWeight: 900,
              fontSize: 'var(--type-body)',
              padding: '3px 10px',
              borderRadius: 'var(--radius-sm)',
              border: '1.5px solid var(--color-ink)',
              whiteSpace: 'nowrap',
              display: 'inline-block',
            }}
          >
            Lớp {schoolClass.className}
          </span>
          <span className="badge badge--yellow" style={{ fontSize: 'var(--type-helper)', whiteSpace: 'nowrap', height: 'fit-content' }}>
            Khối {schoolClass.grade}
          </span>
        </div>
        <ClassStateBadge schoolClass={schoolClass} isDraftYear={isDraftYear} />
      </div>

      {/* Header row 2: edit / delete the class (a class has no room number, OVR-31) */}
      <div style={{ display: 'flex', justifyContent: 'flex-end', alignItems: 'center', marginBottom: 12, minHeight: 28, gap: 6 }}>
        {canManage && (
          <div style={{ display: 'flex', gap: 6, alignItems: 'center' }}>
            <button
              type="button"
              className="btn btn--secondary btn--sm"
              style={CARD_SMALL_BUTTON_STYLE}
              onClick={onEdit}
              title="Chỉnh sửa thông tin lớp học"
            >
              <Pencil size={12} /> Sửa
            </button>
            <button
              type="button"
              className="btn btn--secondary btn--sm"
              style={{
                ...CARD_SMALL_BUTTON_STYLE,
                color: enrolled > 0 ? 'var(--text-disabled)' : 'var(--text-error)',
                borderColor: enrolled > 0 ? '#E2E8F0' : '#FECACA',
                backgroundColor: enrolled > 0 ? '#F1F5F9' : '#FEF2F2',
                cursor: enrolled > 0 ? 'not-allowed' : 'pointer',
                opacity: enrolled > 0 ? 0.6 : 1,
              }}
              disabled={enrolled > 0}
              onClick={onDelete}
              title={deleteTitle}
            >
              <Trash2 size={12} /> Xóa
            </button>
          </div>
        )}
      </div>

      {/* Capacity and enrolment */}
      <div style={{ marginBottom: 14 }}>
        <div style={{ display: 'flex', justifyContent: 'space-between', fontSize: 'var(--type-helper)', marginBottom: 4, fontWeight: 700 }}>
          <span>Sĩ số:</span>
          <span style={{ color: isFull ? 'var(--color-quaternary)' : 'inherit' }}>
            {enrolled} / {schoolClass.capacity} em {isFull ? '(Đầy)' : `(Còn ${availableSlots} chỗ)`}
          </span>
        </div>
        <div className="progress-track">
          <div
            className="progress-fill"
            style={{
              width: `${Math.min((enrolled / schoolClass.capacity) * 100, 100)}%`,
              background: isFull ? 'var(--color-quaternary)' : 'var(--color-tertiary)',
            }}
          />
        </div>
      </div>

      {/* Homeroom Teacher */}
      <div
        style={{
          background: '#F8FAFC',
          border: '1px solid #CBD5E1',
          borderRadius: 'var(--radius-md)',
          padding: '8px 10px',
          marginBottom: 12,
          display: 'flex',
          alignItems: 'center',
          justifyContent: 'space-between',
        }}
      >
        <div style={{ display: 'flex', alignItems: 'center', gap: 8 }}>
          <div
            style={{
              width: 28,
              height: 28,
              borderRadius: 'var(--radius-sm)',
              background: schoolClass.homeroomTeacherName ? 'var(--color-tertiary-soft)' : 'var(--color-muted)',
              display: 'flex',
              alignItems: 'center',
              justifyContent: 'center',
            }}
          >
            <UserCheck size={16} color={schoolClass.homeroomTeacherName ? 'var(--color-tertiary)' : 'var(--color-muted-fg)'} />
          </div>
          <div>
            <div style={{ fontSize: 'var(--type-helper)', textTransform: 'uppercase', color: 'var(--text-secondary)', fontWeight: 800 }}>
              GV Chủ nhiệm
            </div>
            <div style={{ fontSize: 'var(--type-helper)', fontWeight: 700 }}>{schoolClass.homeroomTeacherName || 'Chưa phân công'}</div>
          </div>
        </div>
        {canManage && (
          <button
            type="button"
            className="btn btn--secondary btn--sm"
            style={{ padding: '2px 8px', fontSize: 'var(--type-helper)' }}
            onClick={onAssignTeacher}
          >
            {schoolClass.homeroomTeacherName ? 'Đổi' : '+ Gán'}
          </button>
        )}
      </div>

      {/* Card actions */}
      <div style={{ display: 'grid', gridTemplateColumns: canManage ? '1fr 1fr' : '1fr', gap: 8, marginTop: 'auto' }}>
        {canManage && (
          <button
            type="button"
            className="btn btn--secondary btn--sm"
            onClick={onAddStudents}
            disabled={isFull}
            title="Tiếp nhận học sinh chuyển trường hoặc bổ sung giữa kỳ"
          >
            <UserPlus size={14} /> Bổ sung HS
          </button>
        )}
        <button type="button" className="btn btn--primary btn--sm" onClick={onOpenDetail}>
          <Users size={14} /> Chi tiết lớp
        </button>
      </div>

      {isDraftYear && canManage && !schoolClass.isReviewed && (
        <button
          type="button"
          className="btn btn--secondary btn--sm"
          style={{ marginTop: 8 }}
          onClick={onMarkReviewed}
          disabled={savingReview}
          title="Đã kiểm tra danh sách học sinh, sĩ số và giáo viên chủ nhiệm của lớp"
        >
          <ClipboardCheck size={14} /> {savingReview ? 'Đang lưu...' : 'Đánh dấu đã rà soát'}
        </button>
      )}
    </div>
  );
}
