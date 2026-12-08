import { useEffect, useMemo, useState } from 'react';
import { Ban, RefreshCw, Search, Soup, Users, UtensilsCrossed } from 'lucide-react';
import toast from 'react-hot-toast';
import { lunchApi } from '../../services/implementations/lunchApi';
import { formatDateDDMMYYYY } from '../../constants/lunch';
import { getDishCategoryInfo } from '../../constants/dishCategories';
import { DatePickerPill } from '../../components/common/DatePickerPill';
import type { DailyMealBoard, StudentMealOperationItem } from '../../types/lunch.types';
import { CustomSelect } from '../../components/common/CustomSelect';

// The homeroom Teacher's class lunch list (UC-33 A2). Every registered student gets the same lunch (OVR-14):
// the page shows who eats, who cancelled and the day's one menu. It shows no diet or allergy data; a student's
// special needs are in the special-support note of the class roster.

const CELL_STYLE = { padding: '10px 12px' };
const HEADER_CELL_STYLE = { padding: '10px 12px', fontWeight: 700, fontSize: 'var(--type-label)' };

function getTodayIso(): string {
  const today = new Date();
  const month = String(today.getMonth() + 1).padStart(2, '0');
  const day = String(today.getDate()).padStart(2, '0');
  return `${today.getFullYear()}-${month}-${day}`;
}

function formatCancelSource(source: StudentMealOperationItem['cancellationSource']): string {
  switch (source) {
    case 'Parent':
    case 1:
      return 'Phụ huynh hủy';
    case 'Leave':
    case 2:
      return 'Đơn xin nghỉ';
    case 'Attendance':
    case 3:
      return 'Điểm danh vắng';
    case 'Staff':
    case 4:
      return 'Giáo vụ / Bếp';
    default:
      return 'Khác';
  }
}

function formatDateTimeDDMMYYYY(iso?: string | null): string {
  if (!iso) {
    return '—';
  }
  const date = new Date(iso);
  if (Number.isNaN(date.getTime())) {
    return formatDateDDMMYYYY(iso);
  }
  const hours = String(date.getHours()).padStart(2, '0');
  const minutes = String(date.getMinutes()).padStart(2, '0');
  return `${formatDateDDMMYYYY(date)} ${hours}:${minutes}`;
}

/** True when the student's code or name contains the search text (letter case ignored). */
function matchesSearch(student: StudentMealOperationItem, searchText: string): boolean {
  const query = searchText.trim().toLowerCase();
  if (!query) {
    return true;
  }
  if (student.studentName.toLowerCase().includes(query)) {
    return true;
  }
  return student.studentCode.toLowerCase().includes(query);
}

function MealStatusBadge({ isActive }: { isActive: boolean }) {
  if (isActive) {
    return (
      <span className="badge badge--mint" style={{ border: '1px solid var(--color-fg)', fontWeight: 700 }}>
        Đang ăn bán trú
      </span>
    );
  }
  return (
    <span className="badge badge--amber" style={{ border: '1px solid var(--color-fg)', fontWeight: 700 }}>
      Đã hủy
    </span>
  );
}

function SummaryCard({ title, value, background }: { title: string; value: number; background?: string }) {
  return (
    <div className="card" style={{ padding: 18, background: background }}>
      <div style={{ fontSize: 'var(--type-label)', fontWeight: 700, color: 'var(--text-primary)' }}>{title}</div>
      <div style={{ fontSize: 'var(--type-display)', fontWeight: 900, color: 'var(--text-primary)', marginTop: 4 }}>{value}</div>
    </div>
  );
}

export default function TeacherBoardingPage() {
  const [selectedDate, setSelectedDate] = useState<string>(getTodayIso);
  const [selectedClassId, setSelectedClassId] = useState<number | undefined>(undefined);
  const [board, setBoard] = useState<DailyMealBoard | null>(null);
  const [loading, setLoading] = useState<boolean>(false);
  const [searchQuery, setSearchQuery] = useState<string>('');

  const fetchData = async (date: string, classId?: number) => {
    try {
      setLoading(true);
      const boardData = await lunchApi.getDailyMealBoard(date, classId);
      setBoard(boardData);
    } catch {
      toast.error('Không thể tải danh sách bán trú của lớp.');
    } finally {
      setLoading(false);
    }
  };

  useEffect(() => {
    fetchData(selectedDate, selectedClassId);
  }, [selectedDate, selectedClassId]);

  const studentMeals = board?.studentMeals ?? [];
  const todayDishes = board?.dishes ?? [];

  const cancelledStudents = useMemo(() => studentMeals.filter((student) => !student.isActive), [studentMeals]);

  const filteredStudents = useMemo(
    () => studentMeals.filter((student) => matchesSearch(student, searchQuery)),
    [studentMeals, searchQuery]
  );

  let classLabel = 'Lớp chủ nhiệm';
  if (board && board.classBreakdowns.length > 0) {
    classLabel = board.classBreakdowns.map((breakdown) => breakdown.className).join(', ');
  }

  let emptyListText = 'Không có dữ liệu bán trú phù hợp.';
  if (loading) {
    emptyListText = 'Đang tải danh sách bán trú...';
  }
  let emptyCancelledText = 'Chưa có học sinh nào hủy suất ăn trong ngày này.';
  if (loading) {
    emptyCancelledText = 'Đang tải...';
  }

  return (
    <div className="container pop-in" style={{ paddingBottom: 60 }}>
      <header className="page-header" style={{ marginBottom: 20 }}>
        <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'flex-start', flexWrap: 'wrap', gap: 16 }}>
          <div>
            <div style={{ display: 'inline-flex', alignItems: 'center', gap: 8, marginBottom: 6 }}>
              <span className="badge badge--amber" style={{ border: '1.5px solid var(--color-fg)', fontWeight: 800 }}>
                <Soup size={13} /> Bán trú lớp {classLabel}
              </span>
            </div>
            <h1 className="page-title" style={{ margin: 0 }}>
              Danh Sách <span className="squiggle">Bán Trú Lớp</span>
            </h1>
            <p className="page-subtitle" style={{ marginTop: 6 }}>
              Học sinh ăn bán trú, học sinh đã hủy suất và thực đơn chung của ngày.
            </p>
          </div>

          <div className="mobile-header-actions">
            <DatePickerPill value={selectedDate} onChange={setSelectedDate} ariaLabel="Chọn ngày bán trú" />

            {board && board.classBreakdowns.length > 1 && (
              <CustomSelect
                className="input"
                value={selectedClassId ?? ''}
                onChange={(e) => setSelectedClassId(e.target.value ? Number(e.target.value) : undefined)}
                style={{ width: 'auto', minWidth: 130 }}
              >
                <option value="">Tất cả lớp</option>
                {board.classBreakdowns.map((breakdown) => (
                  <option key={breakdown.classId} value={breakdown.classId}>
                    Lớp {breakdown.className}
                  </option>
                ))}
              </CustomSelect>
            )}

            <button
              type="button"
              className="btn btn--secondary"
              onClick={() => fetchData(selectedDate, selectedClassId)}
              disabled={loading}
            >
              <RefreshCw size={15} className={loading ? 'spin' : ''} /> Làm mới
            </button>
          </div>
        </div>
      </header>

      {/* Counts: registered, eating, cancelled */}
      <div style={{ display: 'grid', gridTemplateColumns: 'repeat(auto-fit, minmax(190px, 1fr))', gap: 16, marginBottom: 24 }}>
        <SummaryCard title="Đăng ký bán trú" value={board?.totalInitialRegistered ?? 0} />
        <SummaryCard title="Suất thực ăn" value={board?.totalActiveToCook ?? 0} background="var(--color-quaternary-soft)" />
        <SummaryCard title="Hủy suất trong ngày" value={cancelledStudents.length} background="var(--color-tertiary-soft)" />
      </div>

      {/* The day's one menu */}
      <section className="card" style={{ padding: 20, marginBottom: 24 }}>
        <div style={{ display: 'flex', alignItems: 'center', gap: 10, marginBottom: 12 }}>
          <UtensilsCrossed size={18} />
          <h2 style={{ margin: 0, fontSize: 'var(--type-heading-2)', fontWeight: 800 }}>
            Thực đơn ngày {formatDateDDMMYYYY(selectedDate)}
          </h2>
        </div>
        {todayDishes.length > 0 ? (
          <ul style={{ margin: 0, paddingLeft: 20, fontSize: 'var(--type-body)', lineHeight: 1.7, color: 'var(--text-primary)' }}>
            {todayDishes.map((dish) => (
              <li key={dish.id}>
                {dish.name}{' '}
                <span style={{ color: 'var(--text-secondary)', fontSize: 'var(--type-helper)' }}>
                  ({getDishCategoryInfo(dish.category).label})
                </span>
              </li>
            ))}
          </ul>
        ) : (
          <div style={{ fontSize: 'var(--type-body)', color: 'var(--text-secondary)' }}>
            {board?.serviceRemarks || 'Tổ Bán trú chưa cấu hình thực đơn chi tiết cho ngày này.'}
          </div>
        )}
      </section>

      {/* Class lunch list (TC_BDS_35) */}
      <section className="card" style={{ padding: 20 }}>
        <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', flexWrap: 'wrap', gap: 12, marginBottom: 16 }}>
          <div style={{ display: 'flex', alignItems: 'center', gap: 10 }}>
            <Users size={18} />
            <h2 style={{ margin: 0, fontSize: 'var(--type-heading-2)', fontWeight: 800 }}>
              Danh sách bán trú lớp ({formatDateDDMMYYYY(selectedDate)})
            </h2>
          </div>

          <div className="responsive-filter-bar">
            <div style={{ position: 'relative', flex: '1 1 200px', minWidth: 0 }}>
              <Search size={14} style={{ position: 'absolute', left: 12, top: '50%', transform: 'translateY(-50%)', color: 'var(--text-secondary)' }} />
              <input
                type="text"
                className="input"
                placeholder="Tìm mã HS, tên..."
                aria-label="Tìm học sinh theo mã hoặc tên"
                value={searchQuery}
                onChange={(e) => setSearchQuery(e.target.value)}
                style={{ paddingLeft: 34 }}
              />
            </div>
          </div>
        </div>

        <div className="desktop-table-wrap" style={{ overflowX: 'auto' }}>
          <table style={{ width: '100%', borderCollapse: 'collapse', fontSize: 'var(--type-body)' }}>
            <thead>
              <tr style={{ borderBottom: '2px solid var(--color-fg)', textAlign: 'left', background: '#F8FAFC' }}>
                <th style={HEADER_CELL_STYLE}>Mã HS</th>
                <th style={HEADER_CELL_STYLE}>Họ và tên</th>
                <th style={HEADER_CELL_STYLE}>Lớp</th>
                <th style={HEADER_CELL_STYLE}>Trạng thái</th>
                <th style={HEADER_CELL_STYLE}>Lý do hủy</th>
              </tr>
            </thead>
            <tbody>
              {filteredStudents.length === 0 ? (
                <tr>
                  <td colSpan={5} style={{ padding: 24, textAlign: 'center', color: 'var(--text-secondary)' }}>
                    {emptyListText}
                  </td>
                </tr>
              ) : (
                filteredStudents.map((student) => (
                  <tr key={`${student.studentId}-${student.registrationId}`} style={{ borderBottom: '1px solid var(--color-border)' }}>
                    <td style={{ ...CELL_STYLE, fontWeight: 700 }}>{student.studentCode}</td>
                    <td style={{ ...CELL_STYLE, fontWeight: 700 }}>{student.studentName}</td>
                    <td style={CELL_STYLE}>{student.className}</td>
                    <td style={CELL_STYLE}>
                      <MealStatusBadge isActive={student.isActive} />
                    </td>
                    <td style={{ ...CELL_STYLE, color: 'var(--text-secondary)' }}>{student.cancellationReason || '—'}</td>
                  </tr>
                ))
              )}
            </tbody>
          </table>
        </div>

        <div className="mobile-card-list">
          {filteredStudents.length === 0 ? (
            <div style={{ padding: 20, textAlign: 'center', color: 'var(--text-secondary)' }}>{emptyListText}</div>
          ) : (
            filteredStudents.map((student) => (
              <div key={`m-${student.studentId}-${student.registrationId}`} className="mobile-item-card">
                <div className="mobile-item-card__head">
                  <div>
                    <strong style={{ fontSize: 'var(--type-body)', color: 'var(--text-primary)' }}>{student.studentName}</strong>
                    <div className="mobile-item-card__meta">
                      <span>{student.studentCode}</span>
                      <span>•</span>
                      <span>Lớp {student.className}</span>
                    </div>
                  </div>
                  <MealStatusBadge isActive={student.isActive} />
                </div>
                {student.cancellationReason && (
                  <div style={{ fontSize: 'var(--type-helper)', color: 'var(--text-secondary)' }}>
                    Lý do hủy: {student.cancellationReason}
                  </div>
                )}
              </div>
            ))
          )}
        </div>
      </section>

      {/* A12: students whose meal was cancelled that day */}
      <section className="card" style={{ padding: 20, marginTop: 24 }}>
        <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', flexWrap: 'wrap', gap: 12, marginBottom: 16 }}>
          <div style={{ display: 'flex', alignItems: 'center', gap: 10 }}>
            <Ban size={18} color="var(--text-warning)" />
            <h2 style={{ margin: 0, fontSize: 'var(--type-heading-2)', fontWeight: 800 }}>
              Số lượng học sinh hủy suất ăn trong ngày ({formatDateDDMMYYYY(selectedDate)})
            </h2>
          </div>
          <span className="badge badge--amber" style={{ border: '1.5px solid var(--color-fg)', fontWeight: 800 }}>
            {cancelledStudents.length} học sinh đã hủy suất
          </span>
        </div>

        <div className="desktop-table-wrap" style={{ overflowX: 'auto' }}>
          <table style={{ width: '100%', borderCollapse: 'collapse', fontSize: 'var(--type-body)' }}>
            <thead>
              <tr style={{ borderBottom: '2px solid var(--color-fg)', textAlign: 'left', background: '#FFFBEB' }}>
                <th style={HEADER_CELL_STYLE}>Mã HS</th>
                <th style={HEADER_CELL_STYLE}>Họ và tên</th>
                <th style={HEADER_CELL_STYLE}>Lớp</th>
                <th style={HEADER_CELL_STYLE}>Nguồn hủy</th>
                <th style={HEADER_CELL_STYLE}>Lý do hủy</th>
                <th style={HEADER_CELL_STYLE}>Thời gian hủy</th>
              </tr>
            </thead>
            <tbody>
              {cancelledStudents.length === 0 ? (
                <tr>
                  <td colSpan={6} style={{ padding: 20, textAlign: 'center', color: 'var(--text-secondary)' }}>
                    {emptyCancelledText}
                  </td>
                </tr>
              ) : (
                cancelledStudents.map((student) => (
                  <tr key={`cancelled-${student.studentId}-${student.registrationId}`} style={{ borderBottom: '1px solid var(--color-border)' }}>
                    <td style={{ ...CELL_STYLE, fontWeight: 700 }}>{student.studentCode}</td>
                    <td style={{ ...CELL_STYLE, fontWeight: 700 }}>{student.studentName}</td>
                    <td style={CELL_STYLE}>{student.className}</td>
                    <td style={CELL_STYLE}>
                      <span className="badge badge--pink" style={{ border: '1px solid var(--color-fg)', fontWeight: 700 }}>
                        {formatCancelSource(student.cancellationSource)}
                      </span>
                    </td>
                    <td style={{ ...CELL_STYLE, color: 'var(--text-primary)' }}>{student.cancellationReason || 'Không ghi chú'}</td>
                    <td style={{ ...CELL_STYLE, color: 'var(--text-secondary)', fontWeight: 600 }}>
                      {formatDateTimeDDMMYYYY(student.cancelledAt)}
                    </td>
                  </tr>
                ))
              )}
            </tbody>
          </table>
        </div>

        <div className="mobile-card-list">
          {cancelledStudents.length === 0 ? (
            <div style={{ padding: 20, textAlign: 'center', color: 'var(--text-secondary)' }}>{emptyCancelledText}</div>
          ) : (
            cancelledStudents.map((student) => (
              <div key={`m-cancelled-${student.studentId}-${student.registrationId}`} className="mobile-item-card">
                <div className="mobile-item-card__head">
                  <div>
                    <strong style={{ fontSize: 'var(--type-body)', color: 'var(--text-primary)' }}>{student.studentName}</strong>
                    <div className="mobile-item-card__meta">
                      <span>{student.studentCode}</span>
                      <span>•</span>
                      <span>Lớp {student.className}</span>
                    </div>
                  </div>
                  <span className="badge badge--pink" style={{ border: '1px solid var(--color-fg)', fontWeight: 700 }}>
                    {formatCancelSource(student.cancellationSource)}
                  </span>
                </div>
                <div style={{ fontSize: 'var(--type-helper)', color: 'var(--text-primary)' }}>
                  Lý do: <strong>{student.cancellationReason || 'Không ghi chú'}</strong>
                </div>
                <div style={{ fontSize: 'var(--type-helper)', color: 'var(--text-secondary)', fontWeight: 600 }}>
                  Thời gian hủy: {formatDateTimeDDMMYYYY(student.cancelledAt)}
                </div>
              </div>
            ))
          )}
        </div>
      </section>
    </div>
  );
}
