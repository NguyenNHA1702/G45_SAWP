import { useEffect, useMemo, useRef, useState } from 'react';
import { Link, useLocation, useSearchParams } from 'react-router';
import {
  Calendar,
  CalendarCheck2,
  Eye,
  Filter,
  GraduationCap,
  Printer,
  RefreshCw,
  Search,
  Soup,
  Users,
  UtensilsCrossed,
} from 'lucide-react';
import toast from 'react-hot-toast';
import { classApi } from '../../services/implementations/classApi';
import { lunchApi } from '../../services/implementations/lunchApi';
import { StudentDetailModal } from '../../components/students/StudentDetailModal';
import { GeometricModal } from '../../components/common/GeometricModal';
import { PhoneContact } from '../../components/common/PhoneContact';
import { PrintSheet } from '../../components/common/PrintSheet';
import type { ClassRosterDto } from '../../types/class.types';
import type { DailyMealBoard, StudentMealOperationItem } from '../../types/lunch.types';
import { formatDDMMYYYY, todayIso } from '../../utils/date';
import { CustomSelect } from '../../components/common/CustomSelect';
import { PaginationBar } from '../../components/common/PaginationBar';

/** Shown when the address asks for a student who is not in the Teacher's homeroom class (or for no valid student). */
const STUDENT_NOT_IN_CLASS_TEXT = 'Không tìm thấy học sinh này trong lớp chủ nhiệm của bạn.';

export default function HomeroomRosterPage() {
  const [roster, setRoster] = useState<ClassRosterDto | null>(null);
  const [mealBoard, setMealBoard] = useState<DailyMealBoard | null>(null);
  const [trayModalStudent, setTrayModalStudent] = useState<StudentMealOperationItem | null>(null);
  const [loading, setLoading] = useState(false);
  // True once the first load of the class has ended, with or without a class
  const [rosterLoaded, setRosterLoaded] = useState(false);
  const [detailModalOpen, setDetailModalOpen] = useState(false);
  const [selectedStudentId, setSelectedStudentId] = useState<number | null>(null);
  const [searchParams, setSearchParams] = useSearchParams();
  const location = useLocation();

  // Search & Filter state
  const [searchQuery, setSearchQuery] = useState('');
  const [genderFilter, setGenderFilter] = useState<'ALL' | 'Nam' | 'Nữ'>('ALL');
  const [pageIndex, setPageIndex] = useState(1);
  const [pageSize, setPageSize] = useState(10);

  useEffect(() => {
    loadMyClass();
  }, []);

  const loadMyClass = async () => {
    setLoading(true);
    try {
      const res = await classApi.getMyHomeroomClass();
      if (res.success && res.data) {
        setRoster(res.data);
        try {
          const board = await lunchApi.getDailyMealBoard(todayIso(), res.data.classId);
          setMealBoard(board);
        } catch {
          setMealBoard(null);
        }
      }
    } catch (err: any) {
      if (err.response?.status === 404) {
        setRoster(null);
      } else {
        toast.error('Lỗi khi tải danh sách lớp chủ nhiệm.');
      }
    } finally {
      setLoading(false);
      setRosterLoaded(true);
    }
  };

  // ?studentId=… (e.g. from the attendance sheet's info button) opens that student's record once. The value comes from
  // the address bar, so anything may be in it: it opens a record only when it is the id of a student of this class
  // (the server refuses other students too); any other value gets a message. Either way the parameter is removed, so a
  // reload or the back button does not act on it again.
  const consumedStudentRef = useRef<string | null>(null);

  // Opens the requested student's record once (from location.state or a legacy ?studentId=… link) and keeps URL clean.
  useEffect(() => {
    const stateStudentId = (location.state as { studentId?: number } | null)?.studentId;
    const requestedValue = stateStudentId !== undefined && stateStudentId !== null
      ? String(stateStudentId)
      : searchParams.get('studentId');
    if (requestedValue === null || !rosterLoaded || loading) return;
    const normalized = requestedValue.trim();
    if (consumedStudentRef.current === normalized && searchParams.toString().length === 0) return;
    consumedStudentRef.current = normalized;

    const studentOfThisClass = (roster?.students ?? []).find((s) => String(s.studentId) === normalized);
    if (studentOfThisClass) {
      setSelectedStudentId(studentOfThisClass.studentId);
      setDetailModalOpen(true);
    } else {
      toast.error(STUDENT_NOT_IN_CLASS_TEXT);
    }
    if (searchParams.toString().length > 0) {
      const remainingParams = new URLSearchParams(searchParams);
      remainingParams.delete('studentId');
      setSearchParams(remainingParams, { replace: true });
    }
  }, [location.state, searchParams, setSearchParams, roster, rosterLoaded, loading]);

  const mealByStudentId = useMemo(() => {
    const map = new Map<number, StudentMealOperationItem>();
    for (const item of mealBoard?.studentMeals ?? []) {
      map.set(item.studentId, item);
    }
    return map;
  }, [mealBoard]);

  // Every registered student gets the same lunch (OVR-14): the tray shows the day's one menu.
  const getTrayDishes = (): string[] => {
    const dishNames: string[] = [];
    for (const dish of mealBoard?.dishes ?? []) {
      dishNames.push(dish.name);
    }
    return dishNames;
  };

  const totalCount = roster?.totalEnrolled ?? roster?.totalStudents ?? roster?.students?.length ?? 0;
  const yearLabel = roster?.academicYear || roster?.schoolYearName || '2026 - 2027';
  const maleCount = roster?.students?.filter((s) => s.gender === 'Nam').length ?? 0;
  const femaleCount = roster?.students?.filter((s) => s.gender === 'Nữ').length ?? 0;

  // Filter students
  const filteredStudents = useMemo(() => {
    const list = roster?.students ?? [];
    return list.filter((s) => {
      if (genderFilter !== 'ALL' && s.gender !== genderFilter) return false;
      if (searchQuery.trim()) {
        const q = searchQuery.toLowerCase().trim();
        const matchName = s.fullName.toLowerCase().includes(q);
        const matchCode = s.studentCode.toLowerCase().includes(q);
        const matchGuardian = (s.primaryGuardianName || '').toLowerCase().includes(q);
        const matchPhone = (s.primaryGuardianPhone || '').includes(q);
        const matchEmergency = (s.emergencyContactPhone || '').includes(q);
        if (!matchName && !matchCode && !matchGuardian && !matchPhone && !matchEmergency) return false;
      }
      return true;
    });
  }, [roster?.students, genderFilter, searchQuery]);

  useEffect(() => {
    setPageIndex(1);
  }, [genderFilter, searchQuery, pageSize]);

  const pagedStudents = useMemo(() => {
    const start = (pageIndex - 1) * pageSize;
    return filteredStudents.slice(start, start + pageSize);
  }, [filteredStudents, pageIndex, pageSize]);

  return (
    <div className="container" style={{ paddingBottom: 60 }}>
      {/* Page Header */}
      <header className="page-header" style={{ marginBottom: 24 }}>
        <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'flex-start', flexWrap: 'wrap', gap: 16 }}>
          <div>
            <div style={{ display: 'flex', gap: 8, alignItems: 'center', marginBottom: 8, flexWrap: 'wrap' }}>
              <span className="badge badge--violet" style={{ border: 'var(--border-subtle)', padding: '5px 14px', borderRadius: 'var(--radius-full)', fontWeight: 800 }}>
                <GraduationCap size={15} /> Cổng Giáo Viên Chủ Nhiệm
              </span>
              <span className="badge badge--amber" style={{ border: 'var(--border-subtle)', padding: '5px 14px', borderRadius: 'var(--radius-full)', fontWeight: 800 }}>
                <Calendar size={14} /> Năm học {yearLabel}
              </span>
            </div>
            <h1 style={{ margin: '4px 0 8px' }}>
              Danh Sách <span className="squiggle">Lớp Chủ Nhiệm</span>
            </h1>
            <p style={{ color: 'var(--text-secondary)', margin: 0, fontSize: 'var(--type-body)' }}>
              Xem danh sách chính thức học sinh của lớp, thông tin liên lạc phụ huynh và hồ sơ chuyên cần.
            </p>
          </div>

          {roster && (
            <div className="no-print" style={{ display: 'flex', gap: 10, flexWrap: 'wrap', alignItems: 'center' }}>
              <button
                type="button"
                className="btn btn--secondary btn--sm"
                onClick={() => window.print()}
                style={{
                  borderRadius: 'var(--radius-full)',
                  border: 'var(--border-subtle)',
                  boxShadow: 'var(--shadow-soft)',
                  fontWeight: 800,
                  padding: '8px 18px',
                  display: 'inline-flex',
                  alignItems: 'center',
                  gap: 6,
                }}
              >
                <Printer size={15} /> In danh sách
              </button>
              <Link
                to="/teacher/boarding"
                className="btn btn--secondary btn--sm"
                style={{
                  textDecoration: 'none',
                  borderRadius: 'var(--radius-full)',
                  border: 'var(--border-subtle)',
                  boxShadow: 'var(--shadow-soft)',
                  fontWeight: 800,
                  padding: '8px 18px',
                  display: 'inline-flex',
                  alignItems: 'center',
                  gap: 6,
                }}
              >
                <Soup size={15} /> Bán trú lớp
              </Link>
              <Link
                to="/teacher/attendance"
                className="btn btn--primary btn--sm"
                style={{
                  textDecoration: 'none',
                  borderRadius: 'var(--radius-full)',
                  border: 'var(--border-subtle)',
                  boxShadow: 'var(--shadow-soft)',
                  fontWeight: 800,
                  padding: '8px 22px',
                  background: 'var(--color-accent)',
                  color: 'var(--text-inverse)',
                  display: 'inline-flex',
                  alignItems: 'center',
                  gap: 8,
                }}
              >
                <CalendarCheck2 size={16} /> Điểm danh ngay
              </Link>
            </div>
          )}
        </div>
      </header>

      {loading ? (
        <div className="card" style={{ textAlign: 'center', padding: 48, border: 'var(--border-subtle)', boxShadow: 'var(--shadow-soft)', borderRadius: 'var(--radius-lg)' }}>
          <RefreshCw size={32} className="spin" color="var(--color-accent)" style={{ margin: '0 auto 12px' }} />
          <div style={{ fontWeight: 700 }}>Đang tải danh sách lớp của bạn...</div>
        </div>
      ) : !roster ? (
        <div className="card empty-state" style={{ textAlign: 'center', padding: 48, border: 'var(--border-subtle)', boxShadow: 'var(--shadow-soft)', borderRadius: 'var(--radius-lg)' }}>
          <GraduationCap size={48} color="var(--color-muted-fg)" style={{ margin: '0 auto 12px' }} />
          <h3>Bạn chưa được phân công làm Chủ nhiệm lớp nào</h3>
          <p style={{ color: 'var(--text-secondary)', maxWidth: 460, margin: '0 auto 16px' }}>
            Giáo viên chỉ có quyền truy xuất danh sách của lớp mà mình được phân công chủ nhiệm. Vui lòng liên hệ Ban Giáo vụ để được phân công lớp.
          </p>
          <button type="button" className="btn btn--secondary btn--sm" onClick={loadMyClass} style={{ borderRadius: 'var(--radius-full)' }}>
            <RefreshCw size={15} /> Kiểm tra lại
          </button>
        </div>
      ) : (
        <>
          {/* Top 3 Class KPI Cards */}
          <div
            style={{
              display: 'grid',
              gridTemplateColumns: 'repeat(auto-fit, minmax(260px, 1fr))',
              gap: 16,
              marginBottom: 24,
            }}
          >
            {/* Card 1: Thông tin Lớp */}
            <div
              className="card"
              style={{
                background: '#FFFDF5',
                border: 'var(--border-subtle)',
                boxShadow: 'var(--shadow-soft)',
                borderRadius: 'var(--radius-lg)',
                padding: '20px 22px',
                display: 'flex',
                alignItems: 'center',
                gap: 16,
              }}
            >
              <div
                style={{
                  width: 50,
                  height: 50,
                  borderRadius: '50%',
                  background: '#EDE9FE',
                  border: 'var(--border-subtle)',
                  boxShadow: 'var(--shadow-soft)',
                  display: 'grid',
                  placeItems: 'center',
                  flexShrink: 0,
                }}
              >
                <GraduationCap size={24} color="var(--color-accent)" strokeWidth={2.5} />
              </div>
              <div>
                <div style={{ fontSize: 'var(--type-display)', fontFamily: 'var(--font-heading)', fontWeight: 800, color: 'var(--text-primary)' }}>
                  Lớp {roster.className}
                </div>
                <div style={{ fontSize: 'var(--type-helper)', textTransform: 'uppercase', color: 'var(--text-secondary)', fontWeight: 700, marginTop: 2 }}>
                  Khối {roster.grade} • Sức chứa {roster.capacity} học sinh
                </div>
              </div>
            </div>

            {/* Card 2: Hero Metric - Sĩ số Học sinh */}
            <div
              className="card"
              style={{
                background: '#ECFDF5',
                border: '2.5px solid #059669',
                boxShadow: 'var(--shadow-soft)',
                borderRadius: 'var(--radius-lg)',
                padding: '20px 22px',
                display: 'flex',
                alignItems: 'center',
                gap: 16,
              }}
            >
              <div
                style={{
                  width: 50,
                  height: 50,
                  borderRadius: '50%',
                  background: '#A7F3D0',
                  border: 'var(--border-subtle)',
                  boxShadow: 'var(--shadow-soft)',
                  display: 'grid',
                  placeItems: 'center',
                  flexShrink: 0,
                }}
              >
                <Users size={24} color="#047857" strokeWidth={2.5} />
              </div>
              <div>
                <div style={{ fontSize: 'var(--type-display)', fontFamily: 'var(--font-heading)', fontWeight: 900, color: 'var(--text-success)' }}>
                  {totalCount} học sinh
                </div>
                <div style={{ fontSize: 'var(--type-helper)', textTransform: 'uppercase', color: 'var(--text-success)', fontWeight: 800, marginTop: 2 }}>
                  ✓ {maleCount} Nam • {femaleCount} Nữ
                </div>
              </div>
            </div>
          </div>

          {/* Search & Filter Toolbar */}
          <div
            style={{
              display: 'flex',
              gap: 12,
              flexWrap: 'wrap',
              alignItems: 'center',
              padding: '14px 18px',
              background: '#FFFDF5',
              borderRadius: 'var(--radius-md)',
              marginBottom: 20,
              border: 'var(--border-subtle)',
              boxShadow: 'var(--shadow-soft)',
            }}
          >
            {/* Search Input */}
            <div style={{ position: 'relative', flex: 1, minWidth: 220 }}>
              <Search
                size={16}
                color="var(--color-muted-fg)"
                style={{ position: 'absolute', left: 12, top: '50%', transform: 'translateY(-50%)' }}
              />
              <input
                type="text"
                className="input"
                placeholder="Tìm tên, mã học sinh, tên phụ huynh, SĐT..."
                value={searchQuery}
                onChange={(e) => setSearchQuery(e.target.value)}
                style={{
                  paddingLeft: 36,
                  fontSize: 'var(--type-helper)',
                  borderRadius: 'var(--radius-full)',
                  border: 'var(--border-subtle)',
                }}
              />
            </div>

            {/* Gender filter */}
            <div style={{ display: 'flex', alignItems: 'center', gap: 6 }}>
              <Filter size={15} color="var(--color-muted-fg)" />
              <CustomSelect
                className="select"
                aria-label="Lọc theo giới tính"
                value={genderFilter}
                onChange={(e) => setGenderFilter(e.target.value as 'ALL' | 'Nam' | 'Nữ')}
                style={{
                  minWidth: 150,
                  padding: '6px 14px',
                  fontSize: 'var(--type-helper)',
                  borderRadius: 'var(--radius-full)',
                  border: 'var(--border-subtle)',
                }}
              >
                <option value="ALL">Tất cả giới tính</option>
                <option value="Nam">Chỉ học sinh Nam</option>
                <option value="Nữ">Chỉ học sinh Nữ</option>
              </CustomSelect>
            </div>
          </div>

          {/* Quick summary badges */}
          <div style={{ display: 'flex', gap: 8, marginBottom: 16, alignItems: 'center', flexWrap: 'wrap' }}>
            <span className="badge badge--violet" style={{ border: '1.5px solid var(--color-fg)', fontWeight: 700 }}>
              Tìm thấy: <strong>{filteredStudents.length}</strong> / <strong>{totalCount}</strong> học sinh
            </span>
            <span className="badge badge--mint" style={{ border: '1.5px solid var(--color-fg)', fontWeight: 700 }}>
              Nam: <strong>{filteredStudents.filter((s) => s.gender === 'Nam').length}</strong>
            </span>
            <span className="badge badge--pink" style={{ border: '1.5px solid var(--color-fg)', fontWeight: 700 }}>
              Nữ: <strong>{filteredStudents.filter((s) => s.gender === 'Nữ').length}</strong>
            </span>
            {searchQuery && (
              <span className="badge badge--amber" style={{ border: '1.5px solid var(--color-fg)' }}>
                Từ khóa: &quot;{searchQuery}&quot;
              </span>
            )}
          </div>

          {/* Official Roster Data Table Card */}
          <div
            className="card"
            style={{
              border: 'var(--border-subtle)',
              boxShadow: 'var(--shadow-soft)',
              borderRadius: 'var(--radius-lg)',
              padding: 0,
              overflow: 'hidden',
            }}
          >
            <div className="desktop-table-wrap" style={{ overflowX: 'auto' }}>
              <table style={{ width: '100%', borderCollapse: 'collapse', fontSize: 'var(--type-body)' }}>
                <thead>
                  <tr style={{ borderBottom: 'var(--border-subtle)', background: '#F8FAFC' }}>
                    <th style={{ padding: '10px 8px', textAlign: 'center', width: 42, whiteSpace: 'nowrap', fontWeight: 800, fontSize: 'var(--type-label)' }}>STT</th>
                    <th style={{ padding: '10px 8px', textAlign: 'left', width: 96, whiteSpace: 'nowrap', fontWeight: 800, fontSize: 'var(--type-label)' }}>Mã HS</th>
                    <th style={{ padding: '10px 10px', textAlign: 'left', minWidth: 145, whiteSpace: 'nowrap', fontWeight: 800, fontSize: 'var(--type-label)' }}>Họ và tên</th>
                    <th style={{ padding: '10px 8px', textAlign: 'center', width: 96, whiteSpace: 'nowrap', fontWeight: 800, fontSize: 'var(--type-label)' }}>Ngày sinh</th>
                    <th style={{ padding: '10px 8px', textAlign: 'center', width: 72, whiteSpace: 'nowrap', fontWeight: 800, fontSize: 'var(--type-label)' }}>Giới tính</th>
                    <th style={{ padding: '10px 10px', textAlign: 'left', minWidth: 155, whiteSpace: 'nowrap', fontWeight: 800, fontSize: 'var(--type-label)' }}>Phụ huynh liên hệ</th>
                    <th style={{ padding: '10px 8px', textAlign: 'center', width: 96, whiteSpace: 'nowrap', fontWeight: 800, fontSize: 'var(--type-label)' }}>Trạng thái</th>
                    <th style={{ padding: '10px 8px', textAlign: 'center', width: 112, whiteSpace: 'nowrap', fontWeight: 800, fontSize: 'var(--type-label)' }}>Bán trú</th>
                    <th className="no-print" style={{ padding: '10px 8px', textAlign: 'center', width: 96, whiteSpace: 'nowrap', fontWeight: 800, fontSize: 'var(--type-label)' }}>Hành động</th>
                  </tr>
                </thead>
                <tbody>
                  {pagedStudents.length > 0 ? (
                    pagedStudents.map((s, idx) => {
                      const meal = mealByStudentId.get(s.studentId);
                      return (
                      <tr
                        key={s.studentId}
                        style={{ borderBottom: '1px solid var(--color-border)', transition: 'background 0.15s' }}
                        onMouseEnter={(e) => (e.currentTarget.style.background = '#FFFDF5')}
                        onMouseLeave={(e) => (e.currentTarget.style.background = 'transparent')}
                      >
                        <td style={{ padding: '10px 8px', textAlign: 'center', fontWeight: 600 }}>
                          {(pageIndex - 1) * pageSize + idx + 1}
                        </td>
                        <td style={{ padding: '10px 8px' }}>
                          <button
                            type="button"
                            onClick={() => {
                              setSelectedStudentId(s.studentId);
                              setDetailModalOpen(true);
                            }}
                            style={{ background: 'none', border: 'none', padding: 0, cursor: 'pointer' }}
                            title="Bấm để xem hồ sơ học sinh"
                          >
                            <span className="badge badge--violet" style={{ border: '1.5px solid var(--color-fg)', fontWeight: 800 }}>
                              {s.studentCode}
                            </span>
                          </button>
                        </td>
                        <td style={{ padding: '10px 10px' }}>
                          <button
                            type="button"
                            onClick={() => {
                              setSelectedStudentId(s.studentId);
                              setDetailModalOpen(true);
                            }}
                            style={{
                              background: 'none',
                              border: 'none',
                              padding: 0,
                              cursor: 'pointer',
                              textAlign: 'left',
                            }}
                            title="Bấm để xem hồ sơ học sinh"
                          >
                            <strong style={{ fontSize: 'var(--type-body)', color: 'var(--text-primary)' }}>
                              {s.fullName}
                            </strong>
                          </button>
                          {/* OVR-14: allergies, diets and other needs live in the special-support note of the
                              student record (kept by Office Staff); the homeroom Teacher reads it here. */}
                          {s.isSpecialNeeds && (
                            <div
                              data-testid="special-support-note"
                              style={{ marginTop: 4, fontSize: 'var(--type-helper)', color: 'var(--text-secondary)', fontWeight: 600 }}
                            >
                              Hỗ trợ đặc biệt: {s.specialNeedsNotes || 'Không có ghi chú'}
                            </div>
                          )}
                        </td>
                        <td style={{ padding: '10px 8px', textAlign: 'center', color: 'var(--text-secondary)', fontWeight: 600, whiteSpace: 'nowrap' }}>
                          {formatDDMMYYYY(s.dateOfBirth)}
                        </td>
                        <td style={{ padding: '10px 8px', textAlign: 'center' }}>
                          {s.gender === 'Nam' ? (
                            <span className="badge badge--mint" style={{ border: '1px solid #059669', padding: '2px 8px' }}>
                              Nam
                            </span>
                          ) : (
                            <span className="badge badge--pink" style={{ border: '1px solid #E11D48', padding: '2px 8px' }}>
                              Nữ
                            </span>
                          )}
                        </td>
                        <td style={{ padding: '10px 10px', fontWeight: 600 }}>
                          <div>{s.primaryGuardianName || <span style={{ color: 'var(--text-secondary)' }}>Chưa cập nhật</span>}</div>
                          {s.primaryGuardianPhone && (
                            <div style={{ marginTop: 6 }}>
                              <PhoneContact
                                phone={s.primaryGuardianPhone}
                                ownerLabel={`phụ huynh ${s.primaryGuardianName || ''} của ${s.fullName}`}
                                compact
                              />
                            </div>
                          )}
                        </td>
                        <td style={{ padding: '10px 8px', textAlign: 'center' }}>
                          <span className="badge badge--mint" style={{ border: '1.5px solid var(--color-fg)', fontWeight: 700, whiteSpace: 'nowrap' }}>
                            {s.status === 'Active' ? 'Đang học' : s.status}
                          </span>
                        </td>
                        <td style={{ padding: '10px 8px', textAlign: 'center' }}>
                          {meal && meal.isActive ? (
                            <div style={{ display: 'inline-flex', flexDirection: 'column', alignItems: 'center', gap: 4 }}>
                              <span className="badge badge--mint" style={{ border: '1px solid var(--color-fg)', fontWeight: 700, whiteSpace: 'nowrap' }}>
                                Đã đăng ký
                              </span>
                              <button
                                type="button"
                                className="btn btn--secondary btn--sm no-print"
                                style={{ padding: '2px 8px', fontSize: 'var(--type-helper)', minHeight: 22, whiteSpace: 'nowrap' }}
                                onClick={() => setTrayModalStudent(meal)}
                              >
                                <UtensilsCrossed size={11} /> Khay ăn
                              </button>
                            </div>
                          ) : meal ? (
                            <span className="badge badge--pink" style={{ fontSize: 'var(--type-helper)', whiteSpace: 'nowrap' }}>Đã hủy suất</span>
                          ) : (
                            <span style={{ color: 'var(--text-secondary)', fontSize: 'var(--type-helper)' }}>Chưa ĐK</span>
                          )}
                        </td>
                        <td className="no-print" style={{ padding: '10px 8px', textAlign: 'center' }}>
                          <button
                            type="button"
                            className="btn btn--secondary btn--sm"
                            style={{
                              padding: '4px 9px',
                              fontSize: 'var(--type-helper)',
                              borderRadius: 'var(--radius-full)',
                              border: '1.5px solid var(--color-fg)',
                              gap: 4,
                              whiteSpace: 'nowrap',
                            }}
                            onClick={() => {
                              setSelectedStudentId(s.studentId);
                              setDetailModalOpen(true);
                            }}
                            title="Xem chi tiết hồ sơ học sinh"
                          >
                            <Eye size={13} /> Chi tiết
                          </button>
                        </td>
                      </tr>
                    );
                  })
                  ) : (
                    <tr>
                      <td colSpan={9} style={{ textAlign: 'center', padding: '36px', color: 'var(--text-secondary)' }}>
                        Không tìm thấy học sinh nào phù hợp với bộ lọc tìm kiếm.
                      </td>
                    </tr>
                  )}
                </tbody>
              </table>
            </div>

            <div className="mobile-card-list" style={{ padding: 12 }}>
              {pagedStudents.length > 0 ? (
                pagedStudents.map((s, idx) => (
                    <div key={`m-${s.studentId}`} className="mobile-item-card">
                      <div className="mobile-item-card__head">
                        <div style={{ minWidth: 0 }}>
                          <div style={{ display: 'flex', alignItems: 'center', gap: 6, flexWrap: 'wrap' }}>
                            <span style={{ fontWeight: 800, fontSize: 'var(--type-helper)', color: 'var(--text-secondary)' }}>
                              #{(pageIndex - 1) * pageSize + idx + 1}
                            </span>
                            <strong style={{ fontSize: 'var(--type-body)', color: 'var(--text-primary)' }}>{s.fullName}</strong>
                          </div>
                          <div className="mobile-item-card__meta" style={{ marginTop: 4 }}>
                            <span className="badge badge--violet" style={{ border: '1px solid var(--color-fg)', fontWeight: 700, padding: '1px 6px' }}>
                              {s.studentCode}
                            </span>
                            <span>{formatDDMMYYYY(s.dateOfBirth)}</span>
                            <span>•</span>
                            <span>{s.gender}</span>
                          </div>
                        </div>
                        <span className="badge badge--mint" style={{ border: '1.5px solid var(--color-fg)', fontWeight: 700 }}>
                          {s.status === 'Active' ? 'Đang học' : s.status}
                        </span>
                      </div>

                      <div style={{ fontSize: 'var(--type-body)', display: 'flex', flexDirection: 'column', gap: 6 }}>
                        <span>Phụ huynh: <strong>{s.primaryGuardianName || 'Chưa cập nhật'}</strong></span>
                        {s.primaryGuardianPhone && (
                          <PhoneContact
                            phone={s.primaryGuardianPhone}
                            ownerLabel={`phụ huynh ${s.primaryGuardianName || ''} của ${s.fullName}`}
                            compact
                          />
                        )}
                      </div>

                      <div className="mobile-item-card__foot" style={{ justifyContent: 'flex-end' }}>
                        <button
                          type="button"
                          className="btn btn--secondary btn--sm"
                          style={{ padding: '4px 10px', fontSize: 'var(--type-helper)' }}
                          onClick={() => {
                            setSelectedStudentId(s.studentId);
                            setDetailModalOpen(true);
                          }}
                        >
                          <Eye size={13} /> Chi tiết
                        </button>
                      </div>
                    </div>
                ))
              ) : (
                <div style={{ textAlign: 'center', padding: 24, color: 'var(--text-secondary)' }}>
                  Không tìm thấy học sinh nào phù hợp với bộ lọc tìm kiếm.
                </div>
              )}
            </div>
          </div>

          <PaginationBar
            pageIndex={pageIndex}
            pageSize={pageSize}
            totalCount={filteredStudents.length}
            onPageChange={setPageIndex}
            onPageSizeChange={(size) => {
              setPageSize(size);
              setPageIndex(1);
            }}
            pageSizeOptions={[10, 20, 50, 100]}
            itemLabel="học sinh"
          />
        </>
      )}

      {selectedStudentId && (
        <StudentDetailModal
          open={detailModalOpen}
          studentId={selectedStudentId}
          onClose={() => setDetailModalOpen(false)}
        />
      )}

      {trayModalStudent && (
        <GeometricModal
          open={!!trayModalStudent}
          onClose={() => setTrayModalStudent(null)}
          title={`Khay ăn: ${trayModalStudent.studentName}`}
          badgeText={trayModalStudent.studentCode}
          badgeColor="amber"
          icon={<UtensilsCrossed size={22} color="#1E293B" strokeWidth={2.5} />}
          iconBg="var(--color-tertiary-soft)"
          maxWidth="md"
        >
          <div style={{ display: 'flex', flexDirection: 'column', gap: 12 }}>
            <div>
              <div style={{ fontWeight: 800, fontSize: 'var(--type-helper)', marginBottom: 6 }}>Thực đơn khay ăn hôm nay:</div>
              {getTrayDishes().length > 0 ? (
                <ul style={{ margin: 0, paddingLeft: 20, display: 'flex', flexDirection: 'column', gap: 4 }}>
                  {getTrayDishes().map((dish, idx) => (
                    <li key={idx}>{dish}</li>
                  ))}
                </ul>
              ) : (
                <div style={{ color: 'var(--text-secondary)', fontSize: 'var(--type-helper)' }}>
                  Chưa có thực đơn chi tiết cho ngày hôm nay.
                </div>
              )}
            </div>
            {trayModalStudent.remarks && (
              <div style={{ fontSize: 'var(--type-helper)', color: 'var(--text-secondary)' }}>
                Ghi chú: {trayModalStudent.remarks}
              </div>
            )}
          </div>
        </GeometricModal>
      )}

      {roster && (
        <PrintSheet>
          <PrintableRoster
            className={roster.className}
            yearLabel={yearLabel}
            students={filteredStudents}
            totalCount={totalCount}
            mealByStudentId={mealByStudentId}
          />
        </PrintSheet>
      )}
    </div>
  );
}

/** Borders and padding of the printed roster's cells (black on white, so it prints the same on any printer). */
const PRINT_CELL_STYLE = { border: '1px solid #000000', padding: '4px 6px', textAlign: 'left' as const, verticalAlign: 'top' as const };

interface PrintableRosterProps {
  className: string;
  yearLabel: string;
  /** The students the filters keep, every page of the table, in the table's order. */
  students: ClassRosterDto['students'];
  totalCount: number;
  mealByStudentId: Map<number, StudentMealOperationItem>;
}

/**
 * The class roster as printed by "In danh sách": every student the filters keep (not only the page of the table on
 * screen), with the parent's name and phone number written out instead of the contact buttons.
 */
function PrintableRoster({ className, yearLabel, students, totalCount, mealByStudentId }: PrintableRosterProps) {
  const filtered = students.length !== totalCount;
  return (
    <div style={{ fontSize: '11pt', fontFamily: 'var(--font-body)' }}>
      <h1 style={{ fontSize: '16pt', margin: '0 0 4px' }}>Danh sách lớp {className}</h1>
      <div style={{ marginBottom: 12 }}>
        Năm học {yearLabel} • {students.length} học sinh{filtered ? ` (đã lọc, lớp có ${totalCount} học sinh)` : ''}
      </div>
      <table style={{ width: '100%', borderCollapse: 'collapse' }}>
        <thead>
          <tr>
            <th style={PRINT_CELL_STYLE}>STT</th>
            <th style={PRINT_CELL_STYLE}>Mã HS</th>
            <th style={PRINT_CELL_STYLE}>Họ và tên</th>
            <th style={PRINT_CELL_STYLE}>Ngày sinh</th>
            <th style={PRINT_CELL_STYLE}>Giới tính</th>
            <th style={PRINT_CELL_STYLE}>Phụ huynh liên hệ</th>
            <th style={PRINT_CELL_STYLE}>Số điện thoại</th>
            <th style={PRINT_CELL_STYLE}>Bán trú</th>
          </tr>
        </thead>
        <tbody>
          {students.map((student, index) => {
            const meal = mealByStudentId.get(student.studentId);
            let lunchText = 'Chưa ĐK';
            if (meal && meal.isActive) {
              lunchText = 'Đã đăng ký';
            } else if (meal) {
              lunchText = 'Đã hủy suất';
            }
            return (
              <tr key={student.studentId} style={{ breakInside: 'avoid' }}>
                <td style={PRINT_CELL_STYLE}>{index + 1}</td>
                <td style={PRINT_CELL_STYLE}>{student.studentCode}</td>
                <td style={PRINT_CELL_STYLE}>
                  {student.fullName}
                  {student.isSpecialNeeds && (
                    <div>Hỗ trợ đặc biệt: {student.specialNeedsNotes || 'Không có ghi chú'}</div>
                  )}
                </td>
                <td style={PRINT_CELL_STYLE}>{formatDDMMYYYY(student.dateOfBirth)}</td>
                <td style={PRINT_CELL_STYLE}>{student.gender}</td>
                <td style={PRINT_CELL_STYLE}>{student.primaryGuardianName || 'Chưa cập nhật'}</td>
                <td style={PRINT_CELL_STYLE}>{student.primaryGuardianPhone || ''}</td>
                <td style={PRINT_CELL_STYLE}>{lunchText}</td>
              </tr>
            );
          })}
        </tbody>
      </table>
    </div>
  );
}
