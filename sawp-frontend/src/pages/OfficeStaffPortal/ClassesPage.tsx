import { useNavigate, useSearchParams } from 'react-router';
import React, { useEffect, useState } from 'react';
import toast from 'react-hot-toast';
import { classApi } from '../../services/implementations/classApi';
import { CreateSchoolYearModal } from '../../components/classes/CreateSchoolYearModal';
import { CreateClassModal } from '../../components/classes/CreateClassModal';
import { EditClassModal } from '../../components/classes/EditClassModal';
import { AssignTeacherModal } from '../../components/classes/AssignTeacherModal';
import { AssignStudentsModal } from '../../components/classes/AssignStudentsModal';
import { ClassDetailModal } from '../../components/classes/ClassDetailModal';
import { SYSTEM_MESSAGES, getSystemMessage } from '../../constants/messages';
import { ConfirmDialog } from '../../components/common/ConfirmDialog';
import { getAuthUser } from '../../services/apiClient';
import type { ClassSummaryDto, SchoolYearDto } from '../../types/class.types';
import {
  ClassCard,
  ClassesEmptyState,
  ClassesLoading,
  ClassesPageHeader,
  ClassStatsCards,
  DraftYearBanner,
  GradeFilterBar,
} from '../../components/classes/ClassesPageParts';

/** Shown when ?schoolYearId= in the address names no school year (a hand-edited or old link). */
const SCHOOL_YEAR_NOT_FOUND_TEXT = 'Không tìm thấy năm học này; đang hiển thị năm học hiện tại.';

export default function ClassesPage() {
  const navigate = useNavigate();
  const [searchParams, setSearchParams] = useSearchParams();
  const [classes, setClasses] = useState<ClassSummaryDto[]>([]);
  const [schoolYears, setSchoolYears] = useState<SchoolYearDto[]>([]);
  const [selectedYearId, setSelectedYearId] = useState<number | undefined>(undefined);
  const [activeSchoolYear, setActiveSchoolYear] = useState<SchoolYearDto | null>(null);
  const [selectedGrade, setSelectedGrade] = useState<number | undefined>(undefined);
  const [loading, setLoading] = useState(false);

  // Modals state for Classes & School Year
  const [createYearModalOpen, setCreateYearModalOpen] = useState(false);
  const [createClassModalOpen, setCreateClassModalOpen] = useState(false);
  const [editClassModalOpen, setEditClassModalOpen] = useState(false);
  const [teacherModalOpen, setTeacherModalOpen] = useState(false);
  const [studentsModalOpen, setStudentsModalOpen] = useState(false);
  const [detailModalOpen, setDetailModalOpen] = useState(false);
  const [selectedClass, setSelectedClass] = useState<ClassSummaryDto | null>(null);
  const [confirmDeleteClass, setConfirmDeleteClass] = useState<ClassSummaryDto | null>(null);
  const [deletingClass, setDeletingClass] = useState(false);
  const [confirmDeleteYear, setConfirmDeleteYear] = useState(false);
  const [deletingYear, setDeletingYear] = useState(false);

  // Draft school year (UC-15, UC-16 A2, UC-21, BR-72)
  const [confirmActivateYear, setConfirmActivateYear] = useState(false);
  const [activatingYear, setActivatingYear] = useState(false);
  const [reviewingClassId, setReviewingClassId] = useState<number | null>(null);

  // User roles (robust against session/localStorage format, case-insensitivity, single role vs roles array)
  const getUserRoles = (): string[] => {
    const raw = getAuthUser();
    if (!raw) return [];
    try {
      const parsed = JSON.parse(raw);
      const roles = parsed?.roles ?? (parsed?.role ? [parsed.role] : []);
      return Array.isArray(roles) ? roles : [String(roles)];
    } catch {
      return [];
    }
  };

  const userRoles = getUserRoles();
  const canManage = userRoles.some(
    (r) => typeof r === 'string' && r.toLowerCase() === 'officestaff'
  );

  useEffect(() => {
    // Coming back from the class import page (/classes?schoolYearId=…) shows the year that was imported.
    // Any value in the address is passed on, so one that names no school year (120, abc, 0) is reported.
    // An empty ?schoolYearId= names nothing and opens the current year without a notice.
    const yearFromAddress = (searchParams.get('schoolYearId') ?? '').trim();
    loadSchoolYears(yearFromAddress === '' ? undefined : yearFromAddress);
  }, []);

  useEffect(() => {
    if (selectedYearId === undefined && schoolYears.length === 0) return;
    loadClasses();
  }, [selectedYearId, selectedGrade]);

  // The shown school year is part of the address (/classes?schoolYearId=…), so a reload, a shared link or the way
  // back from another page opens the same year
  useEffect(() => {
    if (selectedYearId === undefined) return;
    if (searchParams.get('schoolYearId') === String(selectedYearId)) return;
    const next = new URLSearchParams(searchParams);
    next.set('schoolYearId', String(selectedYearId));
    setSearchParams(next, { replace: true });
  }, [selectedYearId, searchParams, setSearchParams]);

  /**
   * Loads the school years and shows one: the year named by `requestedYearId` (the value of ?schoolYearId=), else the
   * active year, else the newest. A requested value that names no school year is told to the user; the address then
   * shows the id of the year on screen.
   */
  const loadSchoolYears = async (requestedYearId?: string) => {
    try {
      const allRes = await classApi.getSchoolYears();

      if (allRes.success && allRes.data && allRes.data.length > 0) {
        // Sanitize names by stripping HTML and sort descending by start date
        const sanitizedYears = allRes.data
          .map((y) => ({
            ...y,
            yearName: y.yearName ? y.yearName.replace(/<[^>]*>?/gm, '').trim() : '',
          }))
          .sort((a, b) => new Date(b.startDate).getTime() - new Date(a.startDate).getTime());

        setSchoolYears(sanitizedYears);
        let requestedYear: SchoolYearDto | undefined;
        if (requestedYearId !== undefined) {
          requestedYear = sanitizedYears.find((y) => String(y.id) === requestedYearId.trim());
          if (!requestedYear) {
            toast.error(SCHOOL_YEAR_NOT_FOUND_TEXT);
          }
        }
        const activeYear = requestedYear ?? sanitizedYears.find((y) => y.isActive) ?? sanitizedYears[0];
        setActiveSchoolYear(activeYear);
        setSelectedYearId(activeYear.id);
      } else {
        loadClasses();
      }
    } catch {
      loadClasses();
    }
  };

  const loadClasses = async (targetYearId?: number, targetGrade?: number) => {
    setLoading(true);
    try {
      const yearToUse = targetYearId !== undefined ? targetYearId : selectedYearId;
      const gradeToUse = targetGrade !== undefined ? targetGrade : selectedGrade;
      const res = await classApi.getClasses(yearToUse, gradeToUse);
      if (res.success && res.data) {
        setClasses(res.data);
      }
    } catch {
      toast.error('Lỗi khi tải danh sách lớp học.');
    } finally {
      setLoading(false);
    }
  };

  const handleDeleteClass = (c: ClassSummaryDto) => {
    const enrolled = c.enrolledCount ?? c.enrolledStudentsCount ?? 0;
    if (enrolled > 0) {
      toast.error(`Không thể xóa lớp học vì lớp đang có ${enrolled} học sinh. Chỉ có thể xóa lớp học khi sĩ số bằng 0.`);
      return;
    }

    if (c.homeroomTeacherStaffId || c.homeroomTeacherUserId || c.homeroomTeacherName) {
      toast.error(`Lớp ${c.className} đang có Giáo viên chủ nhiệm phân công. Vui lòng gỡ GVCN trước khi xóa lớp.`);
      return;
    }

    setConfirmDeleteClass(c);
  };

  const executeDeleteClass = async () => {
    if (!confirmDeleteClass) return;
    setDeletingClass(true);
    try {
      const res = await classApi.deleteClass(confirmDeleteClass.id);
      if (res.success) {
        toast.success(`Đã xóa lớp ${confirmDeleteClass.className} thành công!`);
        setConfirmDeleteClass(null);
        loadClasses();
      } else {
        const errorMsg = res.errors?.[0] || res.message || 'Xóa lớp học thất bại.';
        toast.error(errorMsg);
      }
    } catch (err: any) {
      const msg = err.response?.data?.errors?.[0] || err.response?.data?.message || 'Có lỗi xảy ra khi xóa lớp học.';
      toast.error(msg);
    } finally {
      setDeletingClass(false);
    }
  };

  const handleDeleteSchoolYear = () => {
    if (!selectedYearId || !activeSchoolYear) return;
    // UC-15 A2: only a Draft school year can be discarded, with its classes and class assignments
    if (activeSchoolYear.status !== 'Draft') {
      toast.error('Chỉ có thể xóa năm học ở trạng thái Bản nháp.');
      return;
    }
    setConfirmDeleteYear(true);
  };

  const executeDeleteSchoolYear = async () => {
    if (!selectedYearId || !activeSchoolYear) return;
    setDeletingYear(true);
    try {
      const res = await classApi.deleteSchoolYear(selectedYearId, true);
      if (res.success) {
        toast.success(`Đã xóa năm học "${activeSchoolYear.yearName}" thành công!`);
        setConfirmDeleteYear(false);
        await loadSchoolYears();
      } else {
        toast.error(res.errors?.[0] || res.message || 'Không thể xóa năm học.');
      }
    } catch (err: any) {
      toast.error(err.response?.data?.errors?.[0] || err.response?.data?.message || 'Lỗi khi xóa năm học.');
    } finally {
      setDeletingYear(false);
    }
  };

  const isDraftYear = activeSchoolYear?.status === 'Draft';
  const isArchivedYear = activeSchoolYear?.status === 'Archived';

  const handleMarkReviewed = async (c: ClassSummaryDto) => {
    setReviewingClassId(c.id);
    try {
      const res = await classApi.markClassReviewed(c.id);
      if (res.success) {
        toast.success(`Đã đánh dấu Lớp ${c.className} là Đã rà soát.`);
        loadClasses();
      } else {
        toast.error(res.errors?.[0] || res.message || 'Không thể đánh dấu rà soát.');
      }
    } catch (err: any) {
      toast.error(err.response?.data?.errors?.[0] || err.response?.data?.message || 'Không thể đánh dấu rà soát.');
    } finally {
      setReviewingClassId(null);
    }
  };

  const executeActivateYear = async () => {
    if (!activeSchoolYear) return;
    setActivatingYear(true);
    try {
      const res = await classApi.activateSchoolYear(activeSchoolYear.id);
      if (res.success) {
        toast.success(`Đã kích hoạt năm học ${activeSchoolYear.yearName}.`);
        setConfirmActivateYear(false);
        await loadSchoolYears(String(activeSchoolYear.id));
        loadClasses(activeSchoolYear.id);
      } else {
        toast.error([SYSTEM_MESSAGES.MSG63.content, ...(res.errors ?? [])].join(' '));
      }
    } catch (err: any) {
      // MSG63 (UC-15 E2) with the reason, e.g. the classes that are not reviewed yet
      const data = err.response?.data;
      const srs = data?.code ? getSystemMessage(data.code)?.content : undefined;
      toast.error([srs ?? data?.message ?? SYSTEM_MESSAGES.MSG63.content, ...(srs ? data?.errors ?? [] : [])].join(' '));
      setConfirmActivateYear(false);
    } finally {
      setActivatingYear(false);
    }
  };

  // KPI metrics
  const reviewedClassesCount = classes.filter((c) => c.isReviewed).length;
  const goToClassImport = () => navigate(`/classes/import?schoolYearId=${activeSchoolYear?.id ?? ''}`);

  /** Opens one of the class dialogs for a class. */
  const openForClass = (schoolClass: ClassSummaryDto, open: (value: boolean) => void) => {
    setSelectedClass(schoolClass);
    open(true);
  };

  let classList: React.ReactNode;
  if (loading) {
    classList = <ClassesLoading />;
  } else if (classes.length === 0) {
    classList = (
      <ClassesEmptyState
        canImport={canManage && isDraftYear}
        canCreateClass={canManage && !isArchivedYear}
        onImport={goToClassImport}
        onCreateClass={() => setCreateClassModalOpen(true)}
      />
    );
  } else {
    classList = (
      <div style={{ display: 'grid', gridTemplateColumns: 'repeat(auto-fill, minmax(290px, 1fr))', gap: 20 }}>
        {classes.map((c) => (
          <ClassCard
            key={c.id}
            schoolClass={c}
            canManage={canManage}
            isDraftYear={isDraftYear}
            savingReview={reviewingClassId === c.id}
            onEdit={() => openForClass(c, setEditClassModalOpen)}
            onDelete={() => handleDeleteClass(c)}
            onAssignTeacher={() => openForClass(c, setTeacherModalOpen)}
            onAddStudents={() => openForClass(c, setStudentsModalOpen)}
            onOpenDetail={() => openForClass(c, setDetailModalOpen)}
            onMarkReviewed={() => handleMarkReviewed(c)}
          />
        ))}
      </div>
    );
  }

  return (
    <div className="container pop-in">
      {/* Decorative Memphis elements */}
      <span className="decor decor--circle" style={{ top: -20, right: 30 }} aria-hidden="true" />
      <span className="decor decor--square" style={{ bottom: 20, left: 10 }} aria-hidden="true" />

      <ClassesPageHeader
        schoolYears={schoolYears}
        selectedYearId={selectedYearId}
        activeSchoolYear={activeSchoolYear}
        isDraftYear={isDraftYear}
        isArchivedYear={isArchivedYear}
        canManage={canManage}
        onSelectYear={(yearId) => {
          setSelectedYearId(yearId);
          const matched = schoolYears.find((y) => y.id === yearId);
          if (matched) setActiveSchoolYear(matched);
        }}
        onCreateYear={() => setCreateYearModalOpen(true)}
        onDeleteYear={handleDeleteSchoolYear}
        onActivateYear={() => setConfirmActivateYear(true)}
        onImport={goToClassImport}
        onCreateClass={() => setCreateClassModalOpen(true)}
      />

      {isDraftYear && (
        <DraftYearBanner
          yearName={activeSchoolYear?.yearName}
          reviewedClassesCount={reviewedClassesCount}
          totalClasses={classes.length}
        />
      )}
      <ClassStatsCards classes={classes} isDraftYear={isDraftYear} />
      <GradeFilterBar
        selectedGrade={selectedGrade}
        loading={loading}
        onSelectGrade={setSelectedGrade}
        onReload={() => loadClasses()}
      />
      {classList}

      {/* Integrated Modals */}
      <CreateSchoolYearModal
        open={createYearModalOpen}
        onClose={() => setCreateYearModalOpen(false)}
        existingYears={schoolYears}
        onYearCreated={(newYear) => {
          // Reload the list with the new year selected (without the id the list would select the active year again)
          setSelectedYearId(newYear.id);
          setActiveSchoolYear(newYear);
          void loadSchoolYears(String(newYear.id));
        }}
      />

      <CreateClassModal
        open={createClassModalOpen}
        onClose={() => setCreateClassModalOpen(false)}
        activeSchoolYear={activeSchoolYear}
        initialGrade={selectedGrade || 1}
        onClassCreated={(_newClass, grade) => {
          setSelectedGrade(grade);
          loadClasses(selectedYearId, grade);
        }}
      />

      <EditClassModal
        open={editClassModalOpen}
        onClose={() => setEditClassModalOpen(false)}
        targetClass={selectedClass}
        onUpdated={() => loadClasses(selectedYearId, selectedGrade)}
      />

      <AssignTeacherModal
        open={teacherModalOpen}
        onClose={() => setTeacherModalOpen(false)}
        targetClass={selectedClass}
        onAssigned={() => loadClasses()}
      />

      <AssignStudentsModal
        open={studentsModalOpen}
        onClose={() => setStudentsModalOpen(false)}
        targetClass={selectedClass}
        onAssigned={() => loadClasses()}
      />

      <ClassDetailModal
        open={detailModalOpen}
        onClose={() => setDetailModalOpen(false)}
        targetClass={selectedClass}
        onOpenAssignTeacher={(c) => {
          setSelectedClass(c);
          setTeacherModalOpen(true);
        }}
        onOpenAssignStudents={(c) => {
          setSelectedClass(c);
          setStudentsModalOpen(true);
        }}
        onRosterUpdated={() => loadClasses()}
      />

      <ConfirmDialog
        open={!!confirmDeleteClass}
        title={`Xác nhận xóa Lớp ${confirmDeleteClass?.className ?? ''}`}
        confirmText={deletingClass ? 'Đang xóa...' : 'Xác nhận xóa'}
        cancelText="Hủy"
        busy={deletingClass}
        onConfirm={executeDeleteClass}
        onCancel={() => !deletingClass && setConfirmDeleteClass(null)}
      >
        <p style={{ margin: 0 }}>
          Bạn có chắc chắn muốn xóa <strong>Lớp {confirmDeleteClass?.className}</strong> (Khối {confirmDeleteClass?.grade}) khỏi danh sách năm học? Thao tác này không thể hoàn tác.
        </p>
      </ConfirmDialog>


      <ConfirmDialog
        open={confirmActivateYear}
        title={`Kích hoạt năm học "${activeSchoolYear?.yearName ?? ''}"`}
        confirmText={activatingYear ? 'Đang kích hoạt...' : 'Kích hoạt'}
        cancelText="Hủy"
        busy={activatingYear}
        onConfirm={executeActivateYear}
        onCancel={() => !activatingYear && setConfirmActivateYear(false)}
      >
        <p style={{ margin: 0 }}>
          Khi kích hoạt, lớp được xếp trong năm học <strong>{activeSchoolYear?.yearName}</strong> trở thành lớp hiện tại của từng học
          sinh, giáo viên chủ nhiệm nhận thông báo và năm học hiện tại chuyển sang trạng thái lưu trữ.
        </p>
      </ConfirmDialog>

      <ConfirmDialog
        open={confirmDeleteYear}
        title={`Xác nhận xóa năm học "${activeSchoolYear?.yearName ?? ''}"`}
        confirmText={deletingYear ? 'Đang xóa...' : 'Xác nhận xóa'}
        cancelText="Hủy"
        busy={deletingYear}
        onConfirm={executeDeleteSchoolYear}
        onCancel={() => !deletingYear && setConfirmDeleteYear(false)}
      >
        <p style={{ margin: 0 }}>
          {classes.length > 0 ? (
            <>
              <strong style={{ color: 'var(--text-error)' }}>Cảnh báo: Năm học {activeSchoolYear?.yearName} hiện đang có {classes.length} lớp học!</strong>{' '}
              Xóa năm học sẽ xóa toàn bộ {classes.length} lớp học nháp và dữ liệu xếp lớp nháp bên trong. Thao tác này không thể hoàn tác.
            </>
          ) : (
            <>
              Bạn có chắc chắn muốn xóa năm học <strong>{activeSchoolYear?.yearName}</strong>? Thao tác này không thể hoàn tác.
            </>
          )}
        </p>
      </ConfirmDialog>
    </div>
  );
}
