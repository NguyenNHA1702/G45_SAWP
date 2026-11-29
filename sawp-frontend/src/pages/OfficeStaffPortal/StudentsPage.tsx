import React, { useEffect, useState } from 'react';
import {
  Download,
  Eye,
  FileSpreadsheet,
  Filter,
  GraduationCap,
  Plus,
  RefreshCw,
  Search,
  Sparkles,
  UserPlus,
  Users,
} from 'lucide-react';
import toast from 'react-hot-toast';
import { studentApi } from '../../services/implementations/studentApi';
import { classApi } from '../../services/implementations/classApi';
import { getAuthUser } from '../../services/apiClient';
import { CreateStudentModal } from '../../components/students/CreateStudentModal';
import { DuplicateResolveModal } from '../../components/students/DuplicateResolveModal';
import { ExcelImportModal } from '../../components/students/ExcelImportModal';
import { StudentDetailModal } from '../../components/students/StudentDetailModal';
import { formatDDMMYYYY } from '../../utils/date';
import type {
  CreateStudentDto,
  StudentFilterDto,
  StudentProfileDto,
} from '../../types/student.types';
import type { ClassSummaryDto } from '../../types/class.types';
import { CustomSelect } from '../../components/common/CustomSelect';

export default function StudentsPage() {
  const [students, setStudents] = useState<StudentProfileDto[]>([]);
  const [classes, setClasses] = useState<ClassSummaryDto[]>([]);
  const [totalCount, setTotalCount] = useState(0);
  const [pageIndex, setPageIndex] = useState(1);
  const [pageSize, setPageSize] = useState(20);
  const [keyword, setKeyword] = useState('');
  const [selectedClassFilter, setSelectedClassFilter] = useState<string>('');
  const [loading, setLoading] = useState(false);

  const authUser = (() => {
    try {
      const raw = getAuthUser();
      return raw ? JSON.parse(raw) : null;
    } catch {
      return null;
    }
  })();
  const userRoles: string[] = Array.isArray(authUser?.roles)
    ? authUser.roles
    : authUser?.role
      ? [authUser.role]
      : [];
  const isOfficeStaff = userRoles.some((r) => String(r).toLowerCase() === 'officestaff');

  // Modals state
  const [createModalOpen, setCreateModalOpen] = useState(false);
  const [importModalOpen, setImportModalOpen] = useState(false);
  const [detailModalOpen, setDetailModalOpen] = useState(false);
  const [selectedStudent, setSelectedStudent] = useState<StudentProfileDto | null>(null);

  // Duplicate resolution state
  const [duplicateModalOpen, setDuplicateModalOpen] = useState(false);
  const [pendingStudent, setPendingStudent] = useState<CreateStudentDto | null>(null);
  const [existingStudent, setExistingStudent] = useState<StudentProfileDto | null>(null);

  useEffect(() => {
    loadClasses();
  }, []);

  useEffect(() => {
    loadStudents();
  }, [pageIndex, pageSize, selectedClassFilter]);

  const loadClasses = async () => {
    try {
      const res = await classApi.getClasses();
      if (res.success && res.data) {
        setClasses(res.data);
      }
    } catch {
      // ignore
    }
  };

  const loadStudents = async (overrideKeyword?: string, overrideClassFilter?: string) => {
    setLoading(true);
    try {
      const rawKeyword = overrideKeyword !== undefined ? overrideKeyword : keyword;
      const trimmedSearch = rawKeyword.trim().replace(/\s+/g, ' ') || undefined;
      const classFilterToUse = overrideClassFilter !== undefined ? overrideClassFilter : selectedClassFilter;
      const filter: StudentFilterDto = {
        pageIndex,
        pageSize,
        keyword: trimmedSearch,
        searchTerm: trimmedSearch,
        classId: classFilterToUse && classFilterToUse !== 'unassigned' ? Number(classFilterToUse) : undefined,
        unassignedOnly: classFilterToUse === 'unassigned' ? true : undefined,
      };
      const res = await studentApi.getStudents(filter);
      if (res.success && res.data) {
        setStudents(res.data.items);
        setTotalCount(res.data.totalCount);
      }
    } catch {
      toast.error('Lỗi khi tải danh sách học sinh.');
    } finally {
      setLoading(false);
    }
  };

  const handleSearchSubmit = (e: React.FormEvent) => {
    e.preventDefault();
    if (pageIndex !== 1) {
      setPageIndex(1);
    } else {
      loadStudents();
    }
  };

  const handleDownloadTemplate = async () => {
    try {
      const blob = await studentApi.downloadTemplate();
      const url = window.URL.createObjectURL(blob);
      const a = document.createElement('a');
      a.href = url;
      a.download = 'Mau_Danh_Sach_Hoc_Sinh_SAWP.xlsx';
      document.body.appendChild(a);
      a.click();
      a.remove();
      window.URL.revokeObjectURL(url);
      toast.success('Đã tải tệp mẫu Excel thành công!');
    } catch {
      toast.error('Lỗi khi tải tệp mẫu Excel.');
    }
  };

  // Stats calculation
  const unassignedCount = students.filter((s) => !s.currentClassId).length;

  return (
    <div className="container pop-in">
      {/* Decorative Memphis Shapes */}
      <span className="decor decor--circle" style={{ top: -20, right: 30 }} aria-hidden="true" />
      <span className="decor decor--triangle" style={{ bottom: 30, left: 10 }} aria-hidden="true" />

      {/* Page Header */}
      <header className="page-header" style={{ marginBottom: 24 }}>
        <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'flex-start', flexWrap: 'wrap', gap: 16 }}>
          <div>
            <span className="badge badge--mint" style={{ marginBottom: 8 }}>
              <Sparkles size={14} /> Quản trị Giáo vụ
            </span>
            <h1 style={{ margin: '4px 0 8px' }}>
              Hồ sơ <span className="squiggle">học sinh</span>
            </h1>
            <p style={{ color: 'var(--color-muted-fg)', margin: 0 }}>
              Quản lý hồ sơ định danh học sinh, nhập danh sách Excel hàng loạt, xử lý trùng lặp và phân lớp.
            </p>
          </div>

          {/* Quick Action Candy Buttons */}
          {isOfficeStaff && (
            <div style={{ display: 'flex', gap: 10, flexWrap: 'wrap' }}>
              <button
                type="button"
                className="btn btn--secondary btn--sm"
                onClick={handleDownloadTemplate}
                title="Tải mẫu Excel chuẩn SAWP"
              >
                <Download size={16} /> Mẫu Excel
              </button>
              <button
                type="button"
                className="btn btn--secondary btn--sm"
                onClick={() => setImportModalOpen(true)}
              >
                <FileSpreadsheet size={16} color="var(--color-tertiary)" /> Nhập Excel
              </button>
              <button
                type="button"
                className="btn btn--primary"
                onClick={() => setCreateModalOpen(true)}
              >
                <UserPlus size={18} /> Thêm học sinh mới
              </button>
            </div>
          )}
        </div>
      </header>

      {/* Top Stat Cards */}
      <div
        style={{
          display: 'grid',
          gridTemplateColumns: 'repeat(auto-fit, minmax(220px, 1fr))',
          gap: 16,
          marginBottom: 24,
        }}
      >
        <div className="stat-card">
          <div className="stat-icon" style={{ background: 'var(--color-accent-soft)' }}>
            <Users size={22} color="var(--color-accent)" strokeWidth={2.5} />
          </div>
          <div>
            <div style={{ fontSize: 'var(--fs-2xl)', fontFamily: 'var(--font-heading)', fontWeight: 800 }}>
              {totalCount}
            </div>
            <div style={{ fontSize: 'var(--fs-xs)', textTransform: 'uppercase', color: 'var(--color-muted-fg)', fontWeight: 700 }}>
              Tổng số học sinh
            </div>
          </div>
        </div>

        <div className="stat-card">
          <div className="stat-icon" style={{ background: 'var(--color-secondary-soft)' }}>
            <GraduationCap size={22} color="var(--color-secondary)" strokeWidth={2.5} />
          </div>
          <div>
            <div style={{ fontSize: 'var(--fs-2xl)', fontFamily: 'var(--font-heading)', fontWeight: 800 }}>
              {unassignedCount}
            </div>
            <div style={{ fontSize: 'var(--fs-xs)', textTransform: 'uppercase', color: 'var(--color-muted-fg)', fontWeight: 700 }}>
              Chưa phân lớp
            </div>
          </div>
        </div>
      </div>

      {/* Filter and Search Bar */}
      <div className="card" style={{ marginBottom: 20, padding: 16 }}>
        <form onSubmit={handleSearchSubmit} style={{ display: 'flex', gap: 12, alignItems: 'center', flexWrap: 'wrap' }}>
          <div style={{ position: 'relative', flex: 1, minWidth: 240 }}>
            <Search
              size={18}
              color="var(--color-muted-fg)"
              style={{ position: 'absolute', top: 13, left: 14 }}
            />
            <input
              type="text"
              className="input"
              style={{ paddingLeft: 40 }}
              placeholder="Tìm theo Mã học sinh hoặc Họ tên..."
              value={keyword}
              onChange={(e) => setKeyword(e.target.value)}
            />
          </div>

          <div style={{ minWidth: 160 }}>
            <CustomSelect
              className="select"
              value={selectedClassFilter}
              onChange={(e) => {
                setSelectedClassFilter(e.target.value);
                setPageIndex(1);
              }}
            >
              <option value="">Tất cả các lớp</option>
              <option value="unassigned">Chưa xếp lớp</option>
              {classes.map((c) => (
                <option key={c.id} value={String(c.id)}>
                  Lớp {c.className} (Khối {c.grade})
                </option>
              ))}
            </CustomSelect>
          </div>

          <button type="submit" className="btn btn--primary btn--sm">
            <Filter size={15} /> Lọc kết quả
          </button>

          <button
            type="button"
            className="btn btn--secondary btn--sm"
            onClick={() => {
              setKeyword('');
              setSelectedClassFilter('');
              if (pageIndex !== 1) {
                setPageIndex(1);
              } else {
                loadStudents('', '');
              }
            }}
            title="Làm mới"
          >
            <RefreshCw size={15} />
          </button>
        </form>
      </div>

      {/* Main Students Data Table */}
      {loading ? (
        <div className="card" style={{ textAlign: 'center', padding: 48 }}>
          <RefreshCw size={32} className="spin" color="var(--color-accent)" style={{ margin: '0 auto 12px' }} />
          <div style={{ fontWeight: 700 }}>Đang tải danh sách học sinh...</div>
        </div>
      ) : students.length === 0 ? (
        <div className="card empty-state" style={{ textAlign: 'center', padding: 48 }}>
          <Users size={48} color="var(--color-muted-fg)" style={{ margin: '0 auto 12px' }} />
          <h3>Chưa có học sinh nào phù hợp</h3>
          <p style={{ color: 'var(--color-muted-fg)', maxWidth: 460, margin: '0 auto 16px' }}>
            Không tìm thấy học sinh theo điều kiện lọc. Bạn có thể thêm học sinh mới hoặc nhập dữ liệu hàng loạt từ Excel.
          </p>
          <button
            type="button"
            className="btn btn--primary btn--sm"
            onClick={() => setCreateModalOpen(true)}
          >
            <Plus size={16} /> Thêm học sinh đầu tiên
          </button>
        </div>
      ) : (
        <>
          <div className="mobile-card-list" style={{ marginBottom: 14 }}>
            {students.map((s) => (
              <div key={s.id} className="mobile-item-card">
                <div className="mobile-item-card__head">
                  <div>
                    <span className="badge badge--violet" style={{ fontWeight: 700, marginBottom: 4 }}>
                      {s.studentCode}
                    </span>
                    <div style={{ fontWeight: 800, fontSize: 'var(--fs-base)' }}>{s.fullName}</div>
                  </div>
                  {s.currentClassName ? (
                    <span className="badge badge--mint" style={{ flexShrink: 0 }}>Lớp {s.currentClassName}</span>
                  ) : (
                    <span className="badge badge--muted" style={{ flexShrink: 0 }}>Chưa xếp lớp</span>
                  )}
                </div>

                <div className="mobile-item-card__meta">
                  <span>Ngày sinh: <strong>{formatDDMMYYYY(s.dateOfBirth)}</strong></span>
                  <span>•</span>
                  <span>Giới tính: <strong>{s.gender}</strong></span>
                  {s.homeroomTeacherName && (
                    <>
                      <span>•</span>
                      <span>GVCN: <strong>{s.homeroomTeacherName}</strong></span>
                    </>
                  )}
                </div>

                <div className="mobile-item-card__foot">
                  <div style={{ fontSize: 'var(--fs-xs)', color: 'var(--color-muted-fg)' }}>
                    {s.primaryGuardianName ? (
                      <>
                        PH: <strong style={{ color: 'var(--color-fg)' }}>{s.primaryGuardianName}</strong>
                        {s.primaryGuardianPhone ? ` · ${s.primaryGuardianPhone}` : ''}
                      </>
                    ) : (
                      'Chưa có phụ huynh liên hệ'
                    )}
                  </div>
                  <button
                    type="button"
                    className="btn btn--secondary btn--sm"
                    style={{ padding: '6px 12px' }}
                    onClick={() => {
                      setSelectedStudent(s);
                      setDetailModalOpen(true);
                    }}
                  >
                    <Eye size={15} /> Chi tiết
                  </button>
                </div>
              </div>
            ))}
          </div>

          <div className="data-table-wrapper">
            <table className="data-table desktop-table-wrap">
            <thead>
              <tr>
                <th>Mã HS</th>
                <th>Họ và tên</th>
                <th>Ngày sinh</th>
                <th>Giới tính</th>
                <th>Lớp học</th>
                <th>GV Chủ nhiệm</th>
                <th>Phụ huynh liên hệ</th>
                <th style={{ textAlign: 'right' }}>Thao tác</th>
              </tr>
            </thead>
            <tbody>
              {students.map((s) => (
                <tr key={s.id}>
                  <td>
                    <span className="badge badge--violet" style={{ fontWeight: 700 }}>
                      {s.studentCode}
                    </span>
                  </td>
                  <td>
                    <strong style={{ fontSize: 'var(--fs-base)' }}>{s.fullName}</strong>
                  </td>
                  <td>{formatDDMMYYYY(s.dateOfBirth)}</td>
                  <td>{s.gender}</td>
                  <td>
                    {s.currentClassName ? (
                      <span className="badge badge--mint">Lớp {s.currentClassName}</span>
                    ) : (
                      <span className="badge badge--muted">Chưa xếp lớp</span>
                    )}
                  </td>
                  <td>{s.homeroomTeacherName || '-'}</td>
                  <td>
                    {s.primaryGuardianName ? (
                      <div>
                        <div>{s.primaryGuardianName}</div>
                        {s.primaryGuardianPhone && (
                          <small style={{ color: 'var(--color-muted-fg)' }}>
                            {s.primaryGuardianPhone}
                          </small>
                        )}
                      </div>
                    ) : (
                      <small style={{ color: 'var(--color-muted-fg)' }}>Chưa có</small>
                    )}
                  </td>
                  <td style={{ textAlign: 'right' }}>
                    <button
                      type="button"
                      className="btn btn--secondary btn--sm"
                      style={{ padding: '6px 12px' }}
                      onClick={() => {
                        setSelectedStudent(s);
                        setDetailModalOpen(true);
                      }}
                      title="Xem chi tiết hồ sơ"
                    >
                      <Eye size={15} /> Chi tiết
                    </button>
                  </td>
                </tr>
              ))}
            </tbody>
          </table>

          {/* Pagination bar */}
          <div
            style={{
              display: 'flex',
              alignItems: 'center',
              justifyContent: 'space-between',
              flexWrap: 'wrap',
              gap: 12,
              padding: '12px 18px',
              borderTop: 'var(--border)',
              background: 'var(--color-muted)',
              fontSize: 'var(--fs-sm)',
            }}
          >
            <div style={{ display: 'flex', alignItems: 'center', gap: 12 }}>
              <span>
                Hiển thị <strong>{students.length}</strong> / <strong>{totalCount.toLocaleString('vi-VN')}</strong> học sinh
              </span>
              <CustomSelect
                className="select"
                value={pageSize}
                onChange={(e) => {
                  setPageSize(Number(e.target.value));
                  setPageIndex(1);
                }}
                style={{ width: 'auto', padding: '4px 8px', fontSize: 13 }}
                aria-label="Số học sinh mỗi trang"
              >
                <option value={10}>10 / trang</option>
                <option value={20}>20 / trang</option>
                <option value={50}>50 / trang</option>
              </CustomSelect>
            </div>
            <div style={{ display: 'flex', gap: 8 }}>
              <button
                type="button"
                className="btn btn--secondary btn--sm"
                disabled={pageIndex <= 1}
                onClick={() => setPageIndex((p) => Math.max(1, p - 1))}
              >
                ← Trang trước
              </button>
              <span className="badge badge--violet" style={{ alignSelf: 'center' }}>
                Trang {pageIndex} / {Math.max(1, Math.ceil(totalCount / pageSize))}
              </span>
              <button
                type="button"
                className="btn btn--secondary btn--sm"
                disabled={pageIndex >= Math.ceil(totalCount / pageSize)}
                onClick={() => setPageIndex((p) => p + 1)}
              >
                Trang sau →
              </button>
            </div>
          </div>
          </div>
        </>
      )}

      {/* Integrated Modals */}
      <CreateStudentModal
        open={createModalOpen}
        onClose={() => setCreateModalOpen(false)}
        classes={classes}
        onCreated={() => {
          loadStudents();
          loadClasses();
        }}
        onDuplicateDetected={(pending, existing) => {
          setPendingStudent(pending);
          setExistingStudent(existing);
          setDuplicateModalOpen(true);
        }}
      />

      <DuplicateResolveModal
        open={duplicateModalOpen}
        onClose={() => setDuplicateModalOpen(false)}
        pendingStudent={pendingStudent}
        existingStudent={existingStudent}
        onResolved={() => {
          loadStudents();
          loadClasses();
        }}
      />

      <ExcelImportModal
        open={importModalOpen}
        onClose={() => setImportModalOpen(false)}
        onImportCompleted={() => {
          loadStudents();
          loadClasses();
        }}
      />

      <StudentDetailModal
        open={detailModalOpen}
        onClose={() => setDetailModalOpen(false)}
        student={selectedStudent}
        onUpdated={() => {
          loadStudents();
          loadClasses();
        }}
      />
    </div>
  );
}
