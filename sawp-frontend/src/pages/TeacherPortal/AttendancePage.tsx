import { useEffect, useState, type ReactNode } from 'react';
import { useConfirm } from '../../contexts/ConfirmContext';
import { useSearchParams } from 'react-router';
import toast from 'react-hot-toast';
import { BarChart3, CalendarCheck2, CalendarRange, CheckCheck, Clock, Eye, GraduationCap, Lock, MessageSquareText, PencilLine, RotateCcw, Save, Search, Send, Table2, TriangleAlert, Unlock, Users, XCircle } from 'lucide-react';
import './AttendancePage.css';
import { getAuthUser } from '../../services/apiClient';
import { attendanceApi } from '../../services/implementations/attendanceApi';
import { useAttendanceSheet } from '../../hooks/useAttendanceSheet';
import { useUnsavedChangesWarning } from '../../hooks/useUnsavedChangesWarning';
import { asApiError } from '../../utils/apiError';
import { formatDateDDMMYYYY, formatViDateTime, todayIso, toIsoDate, schoolNow } from '../../utils/date';
import { SYSTEM_MESSAGES } from '../../constants/messages';
import { ATTENDANCE_STATUS, LEAVE_REQUEST_STATUS } from '../../constants/attendance';
import type {
  AttendanceSession,
  AttendanceSheetEntry,
  AttendanceStatus,
  AttendanceSubmitResult,
  ClassAttendanceMatrix,
  ClassAttendanceSummary,
  LeaveIndicator,
  ReattendanceRequest,
  StudentAttendanceHistory,
  TeacherClassOption,
} from '../../types/attendance.types';
import { AttendanceSummaryBar } from '../../components/attendance/AttendanceSummaryBar';
import { AttendanceRosterTable } from '../../components/attendance/AttendanceRosterTable';
import { AttendanceStatusToggle } from '../../components/attendance/AttendanceStatusToggle';
import { ClassAttendanceMatrixTable } from '../../components/attendance/ClassAttendanceMatrixTable';
import { StudentAttendanceDetailView } from '../../components/attendance/StudentAttendanceDetailView';
import { LockedBanner } from '../../components/attendance/LockedBanner';
import { ConfirmDialog } from '../../components/common/ConfirmDialog';
import { CustomSelect } from '../../components/common/CustomSelect';
import { DateInput } from '../../components/common/DateInput';
import { GeometricModal } from '../../components/common/GeometricModal';
import { PaginationBar } from '../../components/common/PaginationBar';
import { ContactNotesModal } from '../../components/attendance/ContactNotesModal';
import { ParentContactModal } from '../../components/attendance/ParentContactList';
import { AbsenceFollowUpPanel } from '../../components/attendance/AbsenceFollowUpPanel';
import { LeaveRequestQuickView } from '../../components/attendance/LeaveRequestQuickView';

const formatDashDate = (iso: string): string => {
  const [y, m, d] = iso.slice(0, 10).split('-');
  return d && m && y ? `${d}/${m}/${y}` : iso;
};

const defaultSummaryFromIso = (): string => {
  const d = schoolNow();
  d.setDate(d.getDate() - 30);
  return toIsoDate(d);
};

/** Roles of the signed-in user, as stored at login (sessionStorage, or localStorage in older sessions). */
const currentRoles = (): string[] => {
  try {
    const json = getAuthUser();
    if (!json) return [];
    const parsed = JSON.parse(json);
    const raw = parsed?.roles ?? (parsed?.role ? [parsed.role] : []);
    return Array.isArray(raw) ? raw.map(String) : [String(raw)];
  } catch {
    return [];
  }
};

/**
 * The save state of the sheet. A sheet nobody has saved yet is "not saved", although it may already show statuses: since
 * OVR-74 a student with a leave request starts as Vắng không phép, and that is not in the records until the Teacher saves.
 */
function SaveStateBadge({ isDirty, isSaved }: { isDirty: boolean; isSaved: boolean }) {
  if (isDirty) {
    return (
      <span className="badge badge--pink" style={{ fontWeight: 700 }}>
        ● Chưa lưu thay đổi
      </span>
    );
  }
  if (!isSaved) {
    return (
      <span className="badge badge--amber" data-testid="attendance-not-saved" style={{ fontWeight: 700 }}>
        ● Chưa lưu điểm danh
      </span>
    );
  }
  return (
    <span className="badge badge--mint" style={{ fontWeight: 700 }}>
      ✓ Đã lưu khớp sổ
    </span>
  );
}

export default function AttendancePage() {
  // The app's confirmation dialog, in place of the browser's window.confirm
  const confirm = useConfirm();
  const [searchParams, setSearchParams] = useSearchParams();
  const [roles] = useState(() => currentRoles());
  const hasRole = (...targets: string[]) =>
    roles.some((r) => targets.some((t) => t.toLowerCase() === r.toLowerCase()));
  // OVR-10 (UC-24 A1, BR-62): the homeroom Teacher and Office Staff record contact notes; School Board only
  // views them; the System Administrator and Parents never see them. The API checks the role too.
  const isOfficeStaff = hasRole('OfficeStaff');
  const canRecordContactNote = isOfficeStaff || hasRole('Teacher');
  const canViewContactNotes = canRecordContactNote || hasRole('SchoolBoard');
  const isTeacherOnly = hasRole('Teacher') && !isOfficeStaff;
  const isSchoolBoardOnly = hasRole('SchoolBoard') && !hasRole('Teacher') && !isOfficeStaff;
  const [activeTab, setActiveTab] = useState<'sheet' | 'summary' | 'followup'>(() => (isSchoolBoardOnly ? 'summary' : 'sheet'));
  const [contactEntry, setContactEntry] = useState<AttendanceSheetEntry | null>(null);
  // The student whose parents' contact details are shown (opened from the name on the sheet)
  const [parentContactEntry, setParentContactEntry] = useState<AttendanceSheetEntry | null>(null);
  // OVR-74: the leave request opened from a student's badge on the sheet (a dialog, so the sheet keeps its choices)
  const [openedLeave, setOpenedLeave] = useState<LeaveIndicator | null>(null);
  const [correctEntry, setCorrectEntry] = useState<AttendanceSheetEntry | null>(null);
  const [correctStatus, setCorrectStatus] = useState<AttendanceStatus>(ATTENDANCE_STATUS.Present);
  const [correctRemarks, setCorrectRemarks] = useState('');
  const [correctReason, setCorrectReason] = useState('');
  const [correctSending, setCorrectSending] = useState(false);
  const [reattendOpen, setReattendOpen] = useState(false);
  const [reattendReason, setReattendReason] = useState('');
  const [reattendSending, setReattendSending] = useState(false);
  const [date, setDate] = useState<string>(() => searchParams.get('date') || todayIso());
  const [session, setSession] = useState<AttendanceSession>(() =>
    searchParams.get('session') === 'Afternoon' ? 'Afternoon' : 'Morning'
  );
  const [classes, setClasses] = useState<TeacherClassOption[]>([]);
  const [classId, setClassId] = useState<number | null>(() => {
    const raw = Number(searchParams.get('classId'));
    return Number.isFinite(raw) && raw > 0 ? raw : null;
  });
  const [confirmOpen, setConfirmOpen] = useState(false);
  const [result, setResult] = useState<AttendanceSubmitResult | null>(null);
  const [reattendRequests, setReattendRequests] = useState<ReattendanceRequest[]>([]);
  const [loadingRequests, setLoadingRequests] = useState(false);
  const [unlockBusy, setUnlockBusy] = useState(false);
  const [rejectingRequest, setRejectingRequest] = useState<ReattendanceRequest | null>(null);
  const [rejectNote, setRejectNote] = useState('');
  const [rejectSending, setRejectSending] = useState(false);
  const [supplementReason, setSupplementReason] = useState('');
  const [sheetPage, setSheetPage] = useState(1);
  const [sheetPageSize, setSheetPageSize] = useState(15);
  const todayStr = todayIso();

  useEffect(() => {
    setSheetPage(1);
  }, [classId, date, session]);

  useEffect(() => {
    if (searchParams.toString().length === 0) return;
    const qDate = searchParams.get('date');
    const qSession = searchParams.get('session');
    const qClassId = Number(searchParams.get('classId'));
    if (qDate && /^\d{4}-\d{2}-\d{2}$/.test(qDate)) setDate(qDate);
    if (qSession === 'Morning' || qSession === 'Afternoon') setSession(qSession);
    if (Number.isFinite(qClassId) && qClassId > 0) setClassId(qClassId);
    setSearchParams({}, { replace: true });
  }, [searchParams, setSearchParams]);

  // ATT-14: Tab Tổng hợp chuyên cần lớp (UC-24, UC-29, UC-51)
  const [summaryFrom, setSummaryFrom] = useState<string>(defaultSummaryFromIso);
  const [summaryTo, setSummaryTo] = useState<string>(todayIso);
  const [classSummary, setClassSummary] = useState<ClassAttendanceSummary | null>(null);
  const [summaryLoading, setSummaryLoading] = useState(false);
  const [summaryError, setSummaryError] = useState<string | null>(null);
  const [summaryViewMode, setSummaryViewMode] = useState<'table' | 'matrix'>('table');
  const [summarySearch, setSummarySearch] = useState('');
  const [classMatrix, setClassMatrix] = useState<ClassAttendanceMatrix | null>(null);
  const [matrixLoading, setMatrixLoading] = useState(false);
  const [matrixError, setMatrixError] = useState<string | null>(null);
  const [detailStudent, setDetailStudent] = useState<{ studentId: number; fullName: string; studentCode: string } | null>(null);
  const [detailHistory, setDetailHistory] = useState<StudentAttendanceHistory | null>(null);
  const [detailLoading, setDetailLoading] = useState(false);

  const vm = useAttendanceSheet(classId, date, session);
  const isSupplementingPastDay = date < todayStr && isOfficeStaff && !vm.sheet?.isReattendanceUnlocked;
  useUnsavedChangesWarning(vm.isDirty);

  const loadReattendanceRequests = async () => {
    if (!isOfficeStaff) return;
    setLoadingRequests(true);
    try {
      const list = await attendanceApi.getReattendanceRequests();
      setReattendRequests(list);
    } catch {
      // silent
    } finally {
      setLoadingRequests(false);
    }
  };

  useEffect(() => {
    if (isOfficeStaff) {
      void loadReattendanceRequests();
    }
  }, [isOfficeStaff]);

  // Load danh sách lớp GV được điểm danh trong ngày / buổi
  useEffect(() => {
    let cancelled = false;
    attendanceApi
      .getMyClasses(date, session)
      .then((list) => {
        if (cancelled) return;
        setClasses(list);
        setClassId((prev) => {
          if (prev !== null && list.some((c) => c.classId === prev)) return prev;
          // ATT-2: Ưu tiên chọn mặc định lớp đầu tiên có học sinh để tránh mở ra lớp rỗng
          const firstNonEmpty = list.find((c) => (c.studentCount ?? 0) > 0);
          return firstNonEmpty?.classId ?? list[0]?.classId ?? null;
        });
      })
      .catch((e: unknown) => toast.error(asApiError(e).message));
    return () => {
      cancelled = true;
    };
  }, [date, session]);

  // Load báo cáo tổng hợp chuyên cần lớp khi mở tab Tổng hợp
  useEffect(() => {
    if (activeTab !== 'summary' || classId === null) return;
    if (!summaryFrom || !summaryTo) return;
    if (summaryFrom > summaryTo) {
      setClassSummary(null);
      setSummaryError('Từ ngày phải trước hoặc bằng Đến ngày.');
      return;
    }
    let cancelled = false;
    setSummaryLoading(true);
    setSummaryError(null);
    attendanceApi
      .getClassSummary(classId, summaryFrom, summaryTo)
      .then((data) => {
        if (!cancelled) setClassSummary(data);
      })
      .catch((e: unknown) => {
        if (cancelled) return;
        const err = asApiError(e);
        setClassSummary(null);
        setSummaryError(
          err.code === 'MSG43'
            ? 'Không có dữ liệu chuyên cần trong khoảng thời gian đã chọn.'
            : err.message
        );
      })
      .finally(() => {
        if (!cancelled) setSummaryLoading(false);
      });
    return () => {
      cancelled = true;
    };
  }, [activeTab, classId, summaryFrom, summaryTo]);

  // Load ma trận điểm danh theo ngày của cả lớp khi ở chế độ Ma trận
  useEffect(() => {
    if (activeTab !== 'summary' || summaryViewMode !== 'matrix' || classId === null) return;
    if (!summaryFrom || !summaryTo) return;
    if (summaryFrom > summaryTo) {
      setClassMatrix(null);
      setMatrixError('Từ ngày phải trước hoặc bằng Đến ngày.');
      return;
    }
    const inclusiveDays = Math.round((new Date(summaryTo).getTime() - new Date(summaryFrom).getTime()) / 86400000) + 1;
    if (inclusiveDays > 31) {
      setClassMatrix(null);
      setMatrixError('Chế độ ma trận theo ngày hỗ trợ tối đa 31 ngày. Vui lòng thu hẹp khoảng thời gian.');
      return;
    }
    let cancelled = false;
    setMatrixLoading(true);
    setMatrixError(null);
    attendanceApi
      .getClassMatrix(classId, summaryFrom, summaryTo)
      .then((data) => {
        if (!cancelled) setClassMatrix(data);
      })
      .catch((e: unknown) => {
        if (cancelled) return;
        const err = asApiError(e);
        setClassMatrix(null);
        setMatrixError(
          err.code === 'MSG43'
            ? 'Không có dữ liệu chuyên cần trong khoảng thời gian đã chọn.'
            : err.message
        );
      })
      .finally(() => {
        if (!cancelled) setMatrixLoading(false);
      });
    return () => {
      cancelled = true;
    };
  }, [activeTab, summaryViewMode, classId, summaryFrom, summaryTo]);

  const openStudentDetail = async (studentId: number, fullName: string, studentCode: string) => {
    setDetailStudent({ studentId, fullName, studentCode });
    setDetailHistory(null);
    setDetailLoading(true);
    try {
      const history = await attendanceApi.getStudentHistory(studentId, summaryFrom, summaryTo);
      setDetailHistory(history);
    } catch (e: unknown) {
      toast.error(asApiError(e).message);
    } finally {
      setDetailLoading(false);
    }
  };

  /** Asks before leaving a sheet with unsaved marks (another tab, class, day or session); true when it may change. */
  const guardDirty = async (): Promise<boolean> => {
    if (!vm.isDirty) return true;
    return confirm({
      title: 'Bỏ thay đổi chưa lưu?',
      body: 'Bạn có thay đổi chưa lưu. Bỏ thay đổi?',
      confirmText: 'Bỏ thay đổi',
      cancelText: 'Ở lại',
    });
  };

  const handleSaveClick = () => {
    if (vm.summary.notMarked > 0) {
      toast.error(`Còn ${vm.summary.notMarked} học sinh chưa điểm danh.`);
      return;
    }
    if (isSupplementingPastDay) {
      const trimmed = supplementReason.trim();
      if (trimmed.length < 5 || trimmed.length > 500) {
        toast.error('Bổ sung điểm danh ngày quá khứ bắt buộc nhập lý do từ 5 đến 500 ký tự.');
        return;
      }
    }
    setConfirmOpen(true);
  };

  const handleConfirm = async () => {
    setConfirmOpen(false);
    try {
      const res = await vm.submit(isSupplementingPastDay ? supplementReason.trim() : undefined);
      toast.success(res.message || SYSTEM_MESSAGES.MSG18.content);
      setResult(res.data);
      setSupplementReason('');
      res.data?.warnings?.forEach((w) => toast(w, { icon: '⚠️', duration: 6000 }));
    } catch (e) {
      const err = asApiError(e);
      toast.error(err.message);
      err.errors?.forEach((m) => toast.error(m));
      if (err.code === 'MSG19') vm.reload(); // vừa bị khóa -> tải lại ở chế độ chỉ xem
    }
  };

  const openCorrectModal = (entry: AttendanceSheetEntry) => {
    setCorrectEntry(entry);
    setCorrectStatus(entry.status ?? ATTENDANCE_STATUS.Present);
    setCorrectRemarks(entry.remarks ?? '');
    setCorrectReason('');
  };

  const canEdit = vm.sheet?.canEdit ?? false;

  const handleUnlockClassSheet = async (
    targetClassId: number,
    targetDate: string,
    targetSession: AttendanceSession,
    classNameLabel?: string,
    requestId?: number
  ) => {
    const label = classNameLabel ? `lớp ${classNameLabel}` : 'lớp này';
    const sessionLabel = targetSession === 'Morning' ? 'Buổi sáng' : 'Buổi chiều';
    const unlockQuestion = `Mở khóa bảng điểm danh ${label} (${sessionLabel} · ${formatDateDDMMYYYY(targetDate)}) để giáo viên chỉnh sửa toàn bộ lớp?`;
    if (!(await confirm({ title: 'Mở khóa bảng điểm danh', body: unlockQuestion, confirmText: 'Mở khóa' }))) {
      return;
    }
    setUnlockBusy(true);
    try {
      const res = await attendanceApi.unlockSheet(targetClassId, {
        date: targetDate.slice(0, 10),
        session: targetSession,
        requestId,
      });
      toast.success(res.message || 'Đã mở khóa bảng điểm danh cho giáo viên.');
      await loadReattendanceRequests();
      if (classId === targetClassId && date === targetDate.slice(0, 10) && session === targetSession) {
        vm.reload();
      }
    } catch (e) {
      const err = asApiError(e);
      toast.error(err.errors?.[0] || err.message || 'Không thể mở khóa bảng điểm danh.');
    } finally {
      setUnlockBusy(false);
    }
  };

  const handleLockClassSheet = async (
    targetClassId: number,
    targetDate: string,
    targetSession: AttendanceSession
  ) => {
    if (!(await confirm({ title: 'Khóa lại bảng điểm danh', body: 'Khóa lại bảng điểm danh này (giáo viên sẽ không thể chỉnh sửa nữa)?', confirmText: 'Khóa lại' }))) {
      return;
    }
    setUnlockBusy(true);
    try {
      const res = await attendanceApi.lockSheet(targetClassId, {
        date: targetDate.slice(0, 10),
        session: targetSession,
      });
      toast.success(res.message || 'Đã khóa lại bảng điểm danh.');
      await loadReattendanceRequests();
      if (classId === targetClassId && date === targetDate.slice(0, 10) && session === targetSession) {
        vm.reload();
      }
    } catch (e) {
      const err = asApiError(e);
      toast.error(err.errors?.[0] || err.message || 'Không thể khóa lại bảng điểm danh.');
    } finally {
      setUnlockBusy(false);
    }
  };

  const handleConfirmRejectRequest = async () => {
    if (!rejectingRequest) return;
    const trimmed = rejectNote.trim();
    if (trimmed.length < 5 || trimmed.length > 500) {
      toast.error('Vui lòng nhập lý do từ chối từ 5 đến 500 ký tự.');
      return;
    }
    setRejectSending(true);
    try {
      const res = await attendanceApi.rejectReattendanceRequest(rejectingRequest.id, {
        note: trimmed,
      });
      toast.success(res.message || 'Đã từ chối yêu cầu mở khóa điểm danh.');
      setRejectingRequest(null);
      setRejectNote('');
      await loadReattendanceRequests();
      vm.reload();
    } catch (e) {
      const err = asApiError(e);
      toast.error(err.errors?.[0] || err.message || 'Không thể từ chối yêu cầu.');
    } finally {
      setRejectSending(false);
    }
  };

  return (
    <div className="container attendance-page" style={{ paddingBottom: 60 }}>
      {/* Header */}
      <header className="page-header" style={{ marginBottom: 20 }}>
        <div style={{ display: 'flex', gap: 8, alignItems: 'center', marginBottom: 8, flexWrap: 'wrap' }}>
          <span className="badge badge--violet" style={{ padding: '4px 12px', fontWeight: 700 }}>
            <GraduationCap size={14} /> Quản lý Điểm danh &amp; Chuyên cần
          </span>
        </div>
        <h1 style={{ margin: '4px 0 8px' }}>
          Điểm Danh <span className="squiggle">Hằng Ngày</span>
        </h1>
        <p style={{ color: 'var(--text-secondary)', margin: 0, fontSize: 'var(--type-helper)', lineHeight: 1.55, maxWidth: '64ch' }}>
          Điểm danh theo từng buổi học. Học sinh vắng có phép trước giờ chốt cơm sẽ tự động hủy suất ăn; nếu vắng không phép, giáo viên chủ nhiệm liên hệ phụ huynh và ghi chú lại.
        </p>

        {/* ATT-14: Chuyển đổi giữa Điểm danh theo ngày & Tổng hợp chuyên cần lớp */}
        <div style={{ display: 'flex', gap: 10, marginTop: 16, flexWrap: 'wrap' }} role="tablist" aria-label="Chế độ xem điểm danh">
          {!isSchoolBoardOnly && (
            <button
              type="button"
              role="tab"
              aria-selected={activeTab === 'sheet'}
              className={`btn ${activeTab === 'sheet' ? 'btn--primary' : 'btn--secondary'}`}
              onClick={() => setActiveTab('sheet')}
              style={{
                fontWeight: 700,
                display: 'inline-flex',
                alignItems: 'center',
                gap: 8,
              }}
            >
              <CalendarCheck2 size={16} aria-hidden="true" /> Điểm danh ngày
            </button>
          )}
          <button
            type="button"
            role="tab"
            aria-selected={activeTab === 'summary'}
            className={`btn ${activeTab === 'summary' ? 'btn--primary' : 'btn--secondary'}`}
            onClick={async () => {
              if (await guardDirty()) setActiveTab('summary');
            }}
            style={{
              fontWeight: 700,
              display: 'inline-flex',
              alignItems: 'center',
              gap: 8,
            }}
          >
            <BarChart3 size={16} aria-hidden="true" /> Thống kê chuyên cần
          </button>
          {isOfficeStaff && (
            <button
              type="button"
              role="tab"
              aria-selected={activeTab === 'followup'}
              className={`btn ${activeTab === 'followup' ? 'btn--primary' : 'btn--secondary'}`}
              onClick={async () => {
                if (await guardDirty()) setActiveTab('followup');
              }}
              style={{
                fontWeight: 700,
                display: 'inline-flex',
                alignItems: 'center',
                gap: 8,
              }}
            >
              <MessageSquareText size={16} aria-hidden="true" /> Chưa liên hệ phụ huynh
            </button>
          )}
          {isTeacherOnly &&
            activeTab === 'sheet' &&
            !canEdit &&
            !vm.sheet?.isReattendanceUnlocked &&
            !vm.sheet?.hasPendingReattendanceRequest &&
            (vm.sheet?.lockReason === 'PastDay' || vm.sheet?.lockReason === 'AlreadySubmitted') && (
            <button
              id="btn-header-request-reattendance"
              type="button"
              className="btn btn--secondary"
              disabled={classId === null}
              onClick={() => {
                setReattendReason('');
                setReattendOpen(true);
              }}
              style={{
                fontWeight: 700,
                background: 'var(--color-tertiary-soft)',
                borderColor: '#F59E0B',
                color: 'var(--text-warning)',
                display: 'inline-flex',
                alignItems: 'center',
                gap: 8,
                marginLeft: 'auto',
              }}
            >
              <RotateCcw size={16} aria-hidden="true" /> Xin mở khóa điểm danh lại
            </button>
          )}
        </div>
      </header>

      {/* OfficeStaff: Hộp thư yêu cầu mở khóa điểm danh từ Giáo viên */}
      {isOfficeStaff && (() => {
        const activeReqs = reattendRequests.filter((r) => r.status === 'Pending' || r.status === 'Unlocked');
        if (!loadingRequests && activeReqs.length === 0) return null;
        const pendingCount = activeReqs.filter((r) => r.status === 'Pending').length;
        return (
          <section
            className="card"
            aria-label="Yêu cầu mở khóa điểm danh từ Giáo viên"
            style={{
              marginBottom: 20,
              padding: '16px 20px',
              background: '#FFFBEB',
              border: '1.5px solid #F59E0B',
              boxShadow: 'var(--shadow-soft)',
              borderRadius: 'var(--radius-md)',
            }}
          >
            <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', flexWrap: 'wrap', gap: 10, marginBottom: 12 }}>
              <div style={{ display: 'flex', alignItems: 'center', gap: 8, flexWrap: 'wrap' }}>
                <Unlock size={18} color="#B45309" />
                <strong style={{ fontSize: 'var(--type-body)' }}>Yêu cầu mở khóa điểm danh từ Giáo viên</strong>
                {pendingCount > 0 && (
                  <span className="badge badge--pink" style={{ fontWeight: 700 }}>
                    {pendingCount} chờ duyệt
                  </span>
                )}
              </div>
              <button
                type="button"
                className="btn btn--secondary btn--sm"
                onClick={loadReattendanceRequests}
                disabled={loadingRequests}
              >
                <RotateCcw size={13} /> Tải lại
              </button>
            </div>

            <div style={{ display: 'flex', flexDirection: 'column', gap: 10 }}>
              {activeReqs.map((req) => {
                const reqDateIso = req.date.slice(0, 10);
                const sessionLabel = req.session === 'Morning' ? 'Buổi sáng' : 'Buổi chiều';
                const isUnlocked = req.status === 'Unlocked';
                return (
                  <div
                    key={req.id}
                    style={{
                      background: '#FFFFFF',
                      border: '1px solid var(--color-input-border)',
                      borderRadius: 'var(--radius-sm)',
                      padding: '12px 14px',
                      display: 'flex',
                      justifyContent: 'space-between',
                      alignItems: 'center',
                      flexWrap: 'wrap',
                      gap: 12,
                    }}
                  >
                    <div style={{ flex: '1 1 300px', minWidth: 0 }}>
                      <div style={{ display: 'flex', alignItems: 'center', gap: 8, flexWrap: 'wrap', marginBottom: 4 }}>
                        <span className="badge badge--violet" style={{ fontWeight: 700 }}>
                          Lớp {req.className}
                        </span>
                        <span className="badge badge--amber" style={{ fontWeight: 600 }}>
                          {sessionLabel} · {formatDateDDMMYYYY(reqDateIso)}
                        </span>
                        <span
                          className={`badge ${isUnlocked ? 'badge--mint' : 'badge--pink'}`}
                          style={{ fontWeight: 700 }}
                        >
                          {isUnlocked ? 'Đang mở khóa cho GV' : 'Chờ mở khóa'}
                        </span>
                      </div>
                      <div style={{ fontSize: 'var(--type-helper)', fontWeight: 700, color: 'var(--text-primary)' }}>
                        GV: {req.requesterName}{' '}
                        <span style={{ fontWeight: 500, color: 'var(--text-secondary)', fontSize: 'var(--type-helper)' }}>
                          ({formatViDateTime(req.createdAt)})
                        </span>
                      </div>
                      <div style={{ fontSize: 'var(--type-helper)', color: 'var(--text-primary)', marginTop: 2 }}>
                        Lý do: <strong>{req.reason}</strong>
                      </div>
                    </div>

                    <div style={{ display: 'flex', gap: 8, flexWrap: 'wrap', alignItems: 'center' }}>
                      <button
                        type="button"
                        className="btn btn--secondary btn--sm"
                        onClick={async () => {
                          if (!(await guardDirty())) return;
                          setActiveTab('sheet');
                          setDate(reqDateIso);
                          setSession(req.session);
                          setClassId(req.classId);
                        }}
                      >
                        <Eye size={14} /> Xem bảng
                      </button>

                      {isUnlocked ? (
                        <button
                          type="button"
                          className="btn btn--secondary btn--sm"
                          disabled={unlockBusy}
                          onClick={() => handleLockClassSheet(req.classId, reqDateIso, req.session)}
                        >
                          <Lock size={14} /> Khóa lại
                        </button>
                      ) : (
                        <>
                          <button
                            type="button"
                            className="btn btn--primary btn--sm"
                            disabled={unlockBusy}
                            onClick={() => handleUnlockClassSheet(req.classId, reqDateIso, req.session, req.className, req.id)}
                          >
                            <Unlock size={14} /> Mở khóa cả lớp
                          </button>
                          <button
                            type="button"
                            className="btn btn--secondary btn--sm"
                            style={{ color: 'var(--text-error)', borderColor: '#FCA5A5' }}
                            disabled={unlockBusy}
                            onClick={() => {
                              setRejectingRequest(req);
                              setRejectNote('');
                            }}
                          >
                            <XCircle size={14} /> Từ chối
                          </button>
                        </>
                      )}
                    </div>
                  </div>
                );
              })}
            </div>
          </section>
        );
      })()}

      {/* Toolbar */}
      {activeTab !== 'followup' && (
      <section
        className="card card--toolbar"
        style={{
          display: 'flex',
          flexWrap: 'wrap',
          alignItems: 'flex-end',
          gap: 16,
          padding: '16px 20px',
          background: '#FFFFFF',
          border: 'var(--border-subtle)',
          boxShadow: 'var(--shadow-soft)',
          borderRadius: 'var(--radius-md)',
          marginBottom: 20,
        }}
        aria-label="Bộ lọc"
      >
        <div className="field" style={{ minWidth: 0, flex: '1 1 220px', maxWidth: '100%' }}>
          <label id="attendance-class-label" className="label" htmlFor="attendance-class" style={{ fontSize: 'var(--type-helper)', fontWeight: 700, letterSpacing: '0.04em' }}>
            LỚP HỌC
          </label>
          <CustomSelect
            id="attendance-class"
            aria-labelledby="attendance-class-label"
            value={classId ?? ''}
            disabled={classes.length === 0}
            searchable
            searchPlaceholder="Tìm theo tên lớp, năm học..."
            onChange={async (e) => {
              const chosenClassId = Number(e.target.value);
              if (await guardDirty()) setClassId(chosenClassId);
            }}
            style={{
              borderRadius: 'var(--radius-full)',
              border: '1.5px solid var(--color-input-border)',
              fontWeight: 600,
              padding: '8px 14px',
            }}
          >
            {classes.length === 0 && <option value="">Không có lớp được phân công</option>}
            {classes.map((c) => {
              const yearPart = c.schoolYearName ? ` (${c.schoolYearName})` : '';
              const countPart = typeof c.studentCount === 'number' ? ` · ${c.studentCount} HS` : '';
              const rolePart = c.accessReason === 'Homeroom' ? ' · Chủ nhiệm' : '';
              return (
                <option key={c.classId} value={c.classId}>
                  Lớp {c.className}{yearPart}{rolePart}{countPart}
                  {activeTab === 'sheet' && c.isSubmitted ? ' ✓ (Đã lưu)' : ''}
                </option>
              );
            })}
          </CustomSelect>
        </div>

        {activeTab === 'sheet' ? (
          <>
            <div className="field" style={{ minWidth: 165 }}>
              <label className="label" htmlFor="attendance-date" style={{ fontSize: 'var(--type-helper)', fontWeight: 700, letterSpacing: '0.04em' }}>
                NGÀY ĐIỂM DANH
              </label>
              <DateInput
                id="attendance-date"
                value={date}
                max={todayIso()}
                ariaLabel="Ngày điểm danh"
                onChange={async (val) => {
                  if (val && (await guardDirty())) setDate(val);
                }}
                inputStyle={{
                  borderRadius: 'var(--radius-full)',
                  border: '1.5px solid var(--color-input-border)',
                  fontWeight: 600,
                  padding: '8px 36px 8px 16px',
                }}
              />
            </div>

            <div className="field" style={{ minWidth: 150 }}>
              <label className="label" htmlFor="attendance-session" style={{ fontSize: 'var(--type-helper)', fontWeight: 700, letterSpacing: '0.04em' }}>
                BUỔI HỌC
              </label>
              <CustomSelect
                id="attendance-session"
                className="select"
                value={session}
                onChange={async (e) => {
                  const chosenSession = e.target.value as AttendanceSession;
                  if (await guardDirty()) setSession(chosenSession);
                }}
                style={{
                  borderRadius: 'var(--radius-full)',
                  border: '1.5px solid var(--color-input-border)',
                  fontWeight: 600,
                  padding: '8px 16px',
                }}
              >
                <option value="Morning">Buổi sáng</option>
                <option value="Afternoon">Buổi chiều</option>
              </CustomSelect>
            </div>

            <div style={{ marginLeft: 'auto' }}>
              <button
                id="btn-fill-suggested"
                type="button"
                className="btn btn--secondary"
                onClick={vm.fillSuggested}
                disabled={!canEdit || vm.summary.notMarked === 0}
                title="Đánh dấu 'Có mặt' cho tất cả học sinh chưa điểm danh"
                style={{
                  fontWeight: 700,
                  padding: '9px 18px',
                  background: (!canEdit || vm.summary.notMarked === 0) ? 'var(--color-muted)' : 'var(--color-tertiary-soft)',
                  borderColor: (!canEdit || vm.summary.notMarked === 0) ? 'var(--color-border)' : '#F59E0B',
                  color: (!canEdit || vm.summary.notMarked === 0) ? 'var(--text-secondary)' : 'var(--text-warning)',
                  display: 'inline-flex',
                  alignItems: 'center',
                  gap: 8,
                  cursor: (!canEdit || vm.summary.notMarked === 0) ? 'not-allowed' : 'pointer',
                }}
              >
                <CheckCheck size={17} aria-hidden="true" />
                Điền nhanh: Có mặt
              </button>
            </div>
          </>
        ) : (
          <>
            <div className="field" style={{ minWidth: 165 }}>
              <label className="label" htmlFor="summary-from" style={{ fontSize: 'var(--type-helper)', fontWeight: 700, letterSpacing: '0.04em' }}>
                TỪ NGÀY
              </label>
              <DateInput
                id="summary-from"
                value={summaryFrom}
                max={summaryTo || todayIso()}
                ariaLabel="Từ ngày"
                onChange={(val) => val && setSummaryFrom(val)}
                inputStyle={{
                  borderRadius: 'var(--radius-full)',
                  border: '1.5px solid var(--color-input-border)',
                  fontWeight: 600,
                  padding: '8px 36px 8px 16px',
                }}
              />
            </div>

            <div className="field" style={{ minWidth: 165 }}>
              <label className="label" htmlFor="summary-to" style={{ fontSize: 'var(--type-helper)', fontWeight: 700, letterSpacing: '0.04em' }}>
                ĐẾN NGÀY
              </label>
              <DateInput
                id="summary-to"
                value={summaryTo}
                min={summaryFrom}
                max={todayIso()}
                ariaLabel="Đến ngày"
                onChange={(val) => val && setSummaryTo(val)}
                inputStyle={{
                  borderRadius: 'var(--radius-full)',
                  border: '1.5px solid var(--color-input-border)',
                  fontWeight: 600,
                  padding: '8px 36px 8px 16px',
                }}
              />
            </div>
          </>
        )}
      </section>
      )}

      {activeTab === 'followup' ? (
        <AbsenceFollowUpPanel classes={classes} defaultFrom={defaultSummaryFromIso()} defaultTo={todayStr} />
      ) : activeTab === 'summary' ? (
        <section aria-label="Báo cáo tổng hợp chuyên cần lớp">
          {/* Thanh chuyển chế độ xem: Bảng thống kê vs Ma trận theo ngày */}
          <div
            style={{
              display: 'flex',
              flexWrap: 'wrap',
              alignItems: 'center',
              justifyContent: 'space-between',
              gap: 12,
              marginBottom: 16,
            }}
          >
            <div style={{ display: 'flex', flexWrap: 'wrap', gap: 8 }}>
              <button
                type="button"
                className={`btn btn--sm ${summaryViewMode === 'table' ? 'btn--primary' : 'btn--secondary'}`}
                onClick={() => setSummaryViewMode('table')}
                style={{ fontWeight: 700 }}
              >
                <Table2 size={14} /> Bảng thống kê
              </button>
              <button
                type="button"
                className={`btn btn--sm ${summaryViewMode === 'matrix' ? 'btn--primary' : 'btn--secondary'}`}
                onClick={() => setSummaryViewMode('matrix')}
                style={{ fontWeight: 700 }}
              >
                <CalendarRange size={14} /> Ma trận theo ngày
              </button>
            </div>

            {summaryViewMode === 'table' && classSummary && (
              <div style={{ display: 'flex', flexWrap: 'wrap', alignItems: 'center', gap: 8, flex: '1 1 200px', maxWidth: 280 }}>
                <div style={{ position: 'relative', width: '100%' }}>
                  <Search
                    size={14}
                    style={{ position: 'absolute', left: 12, top: '50%', transform: 'translateY(-50%)', color: 'var(--text-secondary)' }}
                  />
                  <input
                    type="text"
                    className="input"
                    value={summarySearch}
                    onChange={(e) => setSummarySearch(e.target.value)}
                    placeholder="Tìm tên hoặc mã HS..."
                    aria-label="Tìm học sinh trong báo cáo"
                    style={{
                      paddingLeft: 34,
                      paddingRight: 12,
                      minHeight: 38,
                      borderRadius: 'var(--radius-full)',
                      border: '1.5px solid var(--color-input-border)',
                      fontSize: 'var(--type-helper)',
                      width: '100%',
                    }}
                  />
                </div>
              </div>
            )}
          </div>

          {summaryViewMode === 'matrix' ? (
            <>
              {matrixLoading && (
                <div aria-busy="true" style={{ display: 'grid', gap: 8 }}>
                  {Array.from({ length: 5 }).map((_, i) => (
                    <div key={i} className="skeleton" />
                  ))}
                </div>
              )}
              {!matrixLoading && matrixError && (
                <div className="card empty-state" style={{ border: 'var(--border-subtle)', boxShadow: 'var(--shadow-soft)', borderRadius: 'var(--radius-md)' }}>
                  <CalendarRange size={36} aria-hidden="true" />
                  <p style={{ margin: 0, fontWeight: 600 }}>{matrixError}</p>
                </div>
              )}
              {!matrixLoading && !matrixError && classMatrix && (
                <ClassAttendanceMatrixTable
                  matrix={classMatrix}
                  onSelectStudent={openStudentDetail}
                />
              )}
            </>
          ) : (
            <>
              {summaryLoading && (
                <div aria-busy="true" style={{ display: 'grid', gap: 8 }}>
                  {Array.from({ length: 5 }).map((_, i) => (
                    <div key={i} className="skeleton" />
                  ))}
                </div>
              )}

              {!summaryLoading && summaryError && (
                <div className="card empty-state" style={{ border: 'var(--border-subtle)', boxShadow: 'var(--shadow-soft)', borderRadius: 'var(--radius-md)' }}>
                  <BarChart3 size={36} aria-hidden="true" />
                  <p style={{ margin: 0, fontWeight: 600 }}>{summaryError}</p>
                </div>
              )}

              {!summaryLoading && !summaryError && classSummary && (
                <>
                  <div style={{ display: 'grid', gridTemplateColumns: 'repeat(auto-fit, minmax(160px, 1fr))', gap: 12, marginBottom: 16 }}>
                    <div className="card" style={{ padding: '14px 16px', border: 'var(--border-subtle)', boxShadow: 'var(--shadow-soft)', borderRadius: 'var(--radius-md)' }}>
                      <div style={{ fontSize: 'var(--type-helper)', fontWeight: 700, color: 'var(--text-secondary)' }}>SỐ NGÀY HỌC</div>
                      <div style={{ fontSize: 'var(--type-display)', fontWeight: 800, marginTop: 2 }}>{classSummary.schoolDays}</div>
                    </div>
                    <div className="card" style={{ padding: '14px 16px', border: '1.5px solid #6EE7B7', boxShadow: 'var(--shadow-soft)', borderRadius: 'var(--radius-md)', background: '#ECFDF5' }}>
                      <div style={{ fontSize: 'var(--type-helper)', fontWeight: 700, color: 'var(--text-success)' }}>TỈ LỆ CHUYÊN CẦN</div>
                      <div style={{ fontSize: 'var(--type-display)', fontWeight: 800, color: 'var(--text-success)', marginTop: 2 }}>{classSummary.attendanceRate}%</div>
                    </div>
                    <div className="card" style={{ padding: '14px 16px', border: 'var(--border-subtle)', boxShadow: 'var(--shadow-soft)', borderRadius: 'var(--radius-md)' }}>
                      <div style={{ fontSize: 'var(--type-helper)', fontWeight: 700, color: 'var(--text-secondary)' }}>KHOẢNG THỜI GIAN</div>
                      <div style={{ fontSize: 'var(--type-helper)', fontWeight: 700, marginTop: 6 }}>
                        {formatDashDate(classSummary.from)} – {formatDashDate(classSummary.to)}
                      </div>
                    </div>
                  </div>

                  <AttendanceSummaryBar summary={classSummary.totals} totalLabel="Tổng lượt điểm danh" />

                  <div
                    className="card desktop-only-table"
                    style={{
                      border: 'var(--border-subtle)',
                      boxShadow: 'var(--shadow-soft)',
                      borderRadius: 'var(--radius-md)',
                      background: 'var(--color-card)',
                      padding: 0,
                      overflow: 'hidden',
                    }}
                  >
                    <div className="table-scroll-cue">
                      <table className="table roster-table" style={{ width: '100%', minWidth: 780, borderCollapse: 'collapse', fontSize: 'var(--type-helper)' }}>
                        <thead>
                          <tr style={{ borderBottom: 'var(--border-subtle)', background: '#F8FAFC', whiteSpace: 'nowrap' }}>
                            <th scope="col" style={{ padding: '12px 14px', textAlign: 'center', width: 48, fontWeight: 700 }}>#</th>
                            <th scope="col" style={{ padding: '12px 16px', textAlign: 'left', minWidth: 160, fontWeight: 700 }}>Học sinh</th>
                            <th scope="col" style={{ padding: '12px 14px', textAlign: 'center', fontWeight: 700 }}>Có mặt</th>
                            <th scope="col" style={{ padding: '12px 14px', textAlign: 'center', fontWeight: 700 }}>Đi muộn</th>
                            <th scope="col" style={{ padding: '12px 14px', textAlign: 'center', fontWeight: 700 }}>Vắng có phép</th>
                            <th scope="col" style={{ padding: '12px 14px', textAlign: 'center', fontWeight: 700 }}>Vắng K.phép</th>
                            <th scope="col" style={{ padding: '12px 14px', textAlign: 'center', fontWeight: 700 }}>Chưa ĐD</th>
                            <th scope="col" style={{ padding: '12px 14px', textAlign: 'center', fontWeight: 700 }}>Tỉ lệ</th>
                            <th scope="col" style={{ padding: '12px 14px', textAlign: 'center', fontWeight: 700 }}>Chi tiết</th>
                          </tr>
                        </thead>
                        <tbody>
                          {classSummary.students
                            .filter((st) => {
                              const q = summarySearch.trim().toLowerCase();
                              if (!q) return true;
                              return st.fullName.toLowerCase().includes(q) || st.studentCode.toLowerCase().includes(q);
                            })
                            .map((st, idx) => {
                              const total = st.present + st.late + st.excusedAbsence + st.unexcusedAbsence;
                              const rateDisplay =
                                total > 0 ? `${Math.round(((st.present + st.late) * 10000) / total) / 100}%` : '—';
                              return (
                                <tr key={st.studentId}>
                                  <td style={{ padding: '10px 14px', textAlign: 'center', fontWeight: 600 }}>{idx + 1}</td>
                                  <td style={{ padding: '10px 16px' }}>
                                    <strong style={{ display: 'block' }}>{st.fullName}</strong>
                                    <span style={{ fontSize: 'var(--type-helper)', color: 'var(--text-secondary)', fontWeight: 600 }}>{st.studentCode}</span>
                                  </td>
                                  <td style={{ padding: '10px 14px', textAlign: 'center', fontWeight: 700, color: 'var(--text-success)' }}>{st.present}</td>
                                  <td style={{ padding: '10px 14px', textAlign: 'center', fontWeight: 700, color: 'var(--text-warning)' }}>{st.late}</td>
                                  <td style={{ padding: '10px 14px', textAlign: 'center', fontWeight: 700, color: 'var(--text-link)' }}>{st.excusedAbsence}</td>
                                  <td style={{ padding: '10px 14px', textAlign: 'center', fontWeight: 700, color: 'var(--text-on-fill)' }}>{st.unexcusedAbsence}</td>
                                  <td style={{ padding: '10px 14px', textAlign: 'center', fontWeight: 600, color: 'var(--text-secondary)' }}>{st.notMarked ?? 0}</td>
                                  <td style={{ padding: '10px 14px', textAlign: 'center', fontWeight: 800 }}>{rateDisplay}</td>
                                  <td style={{ padding: '10px 14px', textAlign: 'center' }}>
                                    <button
                                      type="button"
                                      className="btn btn--secondary btn--sm"
                                      onClick={() => openStudentDetail(st.studentId, st.fullName, st.studentCode)}
                                      style={{ fontWeight: 600 }}
                                    >
                                      <Eye size={13} /> Xem
                                    </button>
                                  </td>
                                </tr>
                              );
                            })}
                        </tbody>
                      </table>
                    </div>
                  </div>

                  {/* Mobile Summary Cards (<= 768px) */}
                  <div className="mobile-only-cards">
                    {classSummary.students
                      .filter((st) => {
                        const q = summarySearch.trim().toLowerCase();
                        if (!q) return true;
                        return st.fullName.toLowerCase().includes(q) || st.studentCode.toLowerCase().includes(q);
                      })
                      .map((st) => {
                        const total = st.present + st.late + st.excusedAbsence + st.unexcusedAbsence;
                        const rateDisplay =
                          total > 0 ? `${Math.round(((st.present + st.late) * 10000) / total) / 100}%` : '—';
                        return (
                          <div
                            key={`mob-sum-${st.studentId}`}
                            className="card"
                            style={{
                              padding: '12px 14px',
                              border: 'var(--border-subtle)',
                              boxShadow: 'var(--shadow-soft)',
                              borderRadius: 'var(--radius-md)',
                              display: 'flex',
                              flexDirection: 'column',
                              gap: 10,
                            }}
                          >
                            <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'flex-start', gap: 8 }}>
                              <div>
                                <strong style={{ fontSize: 'var(--type-helper)', display: 'block' }}>{st.fullName}</strong>
                                <span style={{ fontSize: 'var(--type-helper)', color: 'var(--text-secondary)', fontWeight: 600 }}>{st.studentCode}</span>
                              </div>
                              <span className="badge badge--mint" style={{ fontWeight: 800 }}>
                                {rateDisplay}
                              </span>
                            </div>

                            <div style={{ display: 'grid', gridTemplateColumns: 'repeat(4, minmax(0, 1fr))', gap: 6, textAlign: 'center', fontSize: 'var(--type-helper)' }}>
                              <div style={{ background: '#D1FAE5', color: 'var(--text-success)', borderRadius: 8, padding: '6px 4px', fontWeight: 700 }}>
                                <div style={{ fontSize: 'var(--type-body)', fontWeight: 800 }}>{st.present}</div>
                                <div>Có mặt</div>
                              </div>
                              <div style={{ background: '#FEF3C7', color: 'var(--text-warning)', borderRadius: 8, padding: '6px 4px', fontWeight: 700 }}>
                                <div style={{ fontSize: 'var(--type-body)', fontWeight: 800 }}>{st.late}</div>
                                <div>Muộn</div>
                              </div>
                              <div style={{ background: '#EDE9FE', color: 'var(--text-link)', borderRadius: 8, padding: '6px 4px', fontWeight: 700 }}>
                                <div style={{ fontSize: 'var(--type-body)', fontWeight: 800 }}>{st.excusedAbsence}</div>
                                <div>Có phép</div>
                              </div>
                              <div style={{ background: '#FCE7F3', color: 'var(--text-on-fill)', borderRadius: 8, padding: '6px 4px', fontWeight: 700 }}>
                                <div style={{ fontSize: 'var(--type-body)', fontWeight: 800 }}>{st.unexcusedAbsence}</div>
                                <div>K.phép</div>
                              </div>
                            </div>

                            <button
                              type="button"
                              className="btn btn--secondary btn--sm"
                              onClick={() => openStudentDetail(st.studentId, st.fullName, st.studentCode)}
                              style={{ width: '100%' }}
                            >
                              <Eye size={14} /> Xem chi tiết chuyên cần
                            </button>
                          </div>
                        );
                      })}
                  </div>
                </>
              )}
            </>
          )}
        </section>
      ) : (
        <>
          <LockedBanner reason={vm.sheet?.lockReason ?? null} />

          {/* Trạng thái mở khóa cả lớp / yêu cầu mở khóa */}
          {vm.sheet?.isReattendanceUnlocked && (
            <div
              className="banner"
              role="status"
              style={{
                display: 'flex',
                alignItems: 'center',
                justifyContent: 'space-between',
                flexWrap: 'wrap',
                gap: 12,
                padding: '12px 18px',
                background: '#ECFDF5',
                border: '1.5px solid #10B981',
                boxShadow: 'var(--shadow-soft)',
                borderRadius: 'var(--radius-md)',
                marginBottom: 20,
                fontSize: 'var(--type-helper)',
                fontWeight: 600,
                color: 'var(--text-success)',
              }}
            >
              <div style={{ display: 'flex', alignItems: 'center', gap: 10 }}>
                <Unlock size={18} color="#059669" />
                <div>
                  {isTeacherOnly ? (
                    <>
                      <strong>Bảng điểm danh đã được Giáo vụ mở khóa.</strong> Bạn có thể chỉnh sửa trạng thái/ghi chú của toàn bộ học sinh rồi bấm <strong>Lưu điểm danh</strong> (sau khi lưu bảng sẽ tự khóa lại).
                    </>
                  ) : (
                    <>
                      <strong>Bảng điểm danh đang mở khóa cho Giáo viên</strong>
                      {vm.sheet.unlockedByName ? ` (mở bởi ${vm.sheet.unlockedByName})` : ''}. Giáo viên có thể tự chỉnh sửa toàn bộ lớp.
                    </>
                  )}
                </div>
              </div>
              {isOfficeStaff && classId !== null && (
                <button
                  type="button"
                  className="btn btn--secondary btn--sm"
                  disabled={unlockBusy}
                  onClick={() => handleLockClassSheet(classId, date, session)}
                >
                  <Lock size={14} /> Khóa lại
                </button>
              )}
            </div>
          )}

          {!vm.sheet?.isReattendanceUnlocked && (vm.sheet?.lockReason === 'PastDay' || vm.sheet?.lockReason === 'AlreadySubmitted') && (
            <div
              className="banner pop-in"
              style={{
                display: 'flex',
                alignItems: 'center',
                justifyContent: 'space-between',
                flexWrap: 'wrap',
                gap: 12,
                padding: '12px 18px',
                background: '#FFFBEB',
                border: '2px solid var(--color-fg)',
                boxShadow: '3px 3px 0 0 var(--color-fg)',
                borderRadius: 'var(--radius-md)',
                marginBottom: 20,
                fontSize: 'var(--type-helper)',
              }}
            >
              {isTeacherOnly ? (
                vm.sheet.hasPendingReattendanceRequest ? (
                  <div style={{ fontWeight: 600, color: 'var(--text-warning)' }}>
                    ⏳ Đã gửi yêu cầu mở khóa điểm danh lại tới Phòng Giáo vụ
                    {vm.sheet.pendingReattendanceReason ? ` (Lý do: "${vm.sheet.pendingReattendanceReason}")` : ''}. Đang chờ Giáo vụ mở khóa.
                  </div>
                ) : (
                  <>
                    <span style={{ fontWeight: 600, color: 'var(--text-warning)' }}>
                      Cần chỉnh sửa lại bảng điểm danh đã nộp? Gửi yêu cầu để Phòng Giáo vụ mở khóa cả lớp cho bạn.
                    </span>
                    <button
                      type="button"
                      className="btn btn--primary btn--sm"
                      disabled={classId === null}
                      onClick={() => {
                        setReattendReason('');
                        setReattendOpen(true);
                      }}
                    >
                      <RotateCcw size={14} /> Yêu cầu mở khóa điểm danh lại
                    </button>
                  </>
                )
              ) : isOfficeStaff && classId !== null ? (
                <>
                  <span style={{ fontWeight: 600, color: 'var(--text-warning)' }}>
                    {vm.sheet.hasPendingReattendanceRequest
                      ? `Giáo viên đang yêu cầu mở khóa bảng điểm danh này (${vm.sheet.pendingReattendanceReason || ''}).`
                      : 'Thay vì sửa từng học sinh (nút Sửa bên dưới), Giáo vụ có thể mở khóa cả lớp để Giáo viên tự chỉnh sửa lại.'}
                  </span>
                  <button
                    type="button"
                    className="btn btn--primary btn--sm"
                    disabled={unlockBusy}
                    onClick={() => handleUnlockClassSheet(classId, date, session, vm.sheet?.className)}
                  >
                    <Unlock size={14} /> Mở khóa cả lớp cho GV chỉnh
                  </button>
                </>
              ) : null}
            </div>
          )}

          {vm.sheet?.submittedAt && (
            <div
              className="banner pop-in"
              style={{
                display: 'flex',
                alignItems: 'center',
                gap: 12,
                padding: '14px 20px',
                background: vm.summary.notMarked > 0 ? '#FEF3C7' : '#EDE9FE',
                border: '2px solid var(--color-fg)',
                boxShadow: '3px 3px 0 0 var(--color-fg)',
                borderRadius: 'var(--radius-md)',
                marginBottom: 20,
                fontSize: 'var(--type-helper)',
                fontWeight: 600,
              }}
              role="status"
            >
              <Clock size={18} color={vm.summary.notMarked > 0 ? '#B45309' : 'var(--color-accent)'} />
              <div>
                {vm.summary.notMarked > 0 ? (
                  <>
                    Chưa hoàn tất điểm danh (đã ghi nhận một phần lúc <strong>{formatViDateTime(vm.sheet.submittedAt)}</strong>
                    {vm.sheet.submittedByName ? ` bởi ${vm.sheet.submittedByName}` : ''}) ·{' '}
                    <span style={{ color: 'var(--text-warning)', fontWeight: 700 }}>
                      Còn {vm.summary.notMarked} học sinh chưa điểm danh.
                    </span>
                  </>
                ) : (
                  <>
                    Đã điểm danh lúc <strong>{formatViDateTime(vm.sheet.submittedAt)}</strong>
                    {vm.sheet.submittedByName ? ` bởi ${vm.sheet.submittedByName}` : ''}.
                  </>
                )}
              </div>
            </div>
          )}

          <AttendanceSummaryBar summary={vm.summary} />

          {vm.loading && (
            <div aria-busy="true" style={{ display: 'grid', gap: 8 }}>
              {Array.from({ length: 6 }).map((_, i) => (
                <div key={i} className="skeleton" />
              ))}
            </div>
          )}

          {!vm.loading && vm.error && (
            <div className="card empty-state" style={{ border: 'var(--border-subtle)', boxShadow: 'var(--shadow-soft)', borderRadius: 'var(--radius-md)' }}>
              <TriangleAlert size={40} aria-hidden="true" />
              <p>{vm.error.code === 'MSG43' ? SYSTEM_MESSAGES.MSG43.content : vm.error.message}</p>
              <button type="button" className="btn btn--secondary" onClick={vm.reload}>
                Thử lại
              </button>
            </div>
          )}

          {!vm.loading && !vm.error && vm.sheet && vm.sheet.entries.length === 0 && (
            <div className="card empty-state" style={{ border: 'var(--border-subtle)', boxShadow: 'var(--shadow-soft)', borderRadius: 'var(--radius-md)' }}>
              <Users size={38} aria-hidden="true" />
              <p style={{ margin: 0, fontWeight: 700 }}>
                Lớp {vm.sheet.className} chưa có học sinh vào ngày {formatDashDate(date)}.
              </p>
              <p style={{ margin: 0, fontSize: 'var(--type-helper)', color: 'var(--text-secondary)' }}>
                Hãy chọn lớp khác hoặc kiểm tra lại danh sách xếp lớp của Phòng Giáo vụ.
              </p>
            </div>
          )}

          {!vm.loading && !vm.error && vm.sheet && vm.sheet.entries.length > 0 && vm.restoredCount > 0 && vm.isDirty && (
            <div className="banner banner--info" data-testid="attendance-draft-restored" role="status" style={{ fontSize: 'var(--type-helper)' }}>
              Đã khôi phục điểm danh chưa lưu của {vm.restoredCount} học sinh. Kiểm tra lại rồi bấm Lưu.
            </div>
          )}

          {!vm.loading && !vm.error && vm.sheet && vm.sheet.entries.length > 0 && (
            <>
              <AttendanceRosterTable
                entries={vm.sheet.entries.slice((sheetPage - 1) * sheetPageSize, sheetPage * sheetPageSize)}
                draft={vm.draft}
                disabled={!canEdit || vm.saving}
                onStatusChange={vm.setStatus}
                onRemarksChange={vm.setRemarks}
                onCorrect={isOfficeStaff && !canEdit ? openCorrectModal : undefined}
                onOpenContactNotes={canViewContactNotes ? setContactEntry : undefined}
                contactNotesDisabled={vm.saving || vm.isDirty}
                rowOffset={(sheetPage - 1) * sheetPageSize}
                onOpenLeave={setOpenedLeave}
                onOpenParentContact={canRecordContactNote ? setParentContactEntry : undefined}
              />
              <PaginationBar
                pageIndex={sheetPage}
                pageSize={sheetPageSize}
                totalCount={vm.sheet.entries.length}
                onPageChange={setSheetPage}
                onPageSizeChange={(size) => {
                  setSheetPageSize(size);
                  setSheetPage(1);
                }}
                pageSizeOptions={[10, 15, 25, 50]}
                itemLabel="học sinh"
              />
            </>
          )}

          {canEdit && isSupplementingPastDay && vm.sheet && vm.sheet.entries.length > 0 && (
            <div
              className="card"
              style={{
                padding: '14px 18px',
                border: '1.5px solid #F59E0B',
                boxShadow: 'var(--shadow-soft)',
                borderRadius: 'var(--radius-md)',
                background: '#FFFBEB',
                marginTop: 16,
              }}
            >
              <label htmlFor="supplement-reason" className="label" style={{ display: 'block', marginBottom: 6, fontWeight: 700 }}>
                Lý do bổ sung điểm danh ngày quá khứ * (5–500 ký tự)
              </label>
              <input
                id="supplement-reason"
                className="input"
                type="text"
                maxLength={500}
                value={supplementReason}
                onChange={(e) => setSupplementReason(e.target.value)}
                placeholder="Ví dụ: Giáo viên nghỉ ốm đột xuất, Phòng Giáo vụ bổ sung điểm danh..."
                style={{ width: '100%' }}
              />
            </div>
          )}

          {canEdit && vm.sheet && vm.sheet.entries.length > 0 && (
            <footer
              className="sticky-footer"
              style={{
                position: 'sticky',
                bottom: 20,
                zIndex: 10,
                display: 'flex',
                alignItems: 'center',
                justifyContent: 'space-between',
                gap: 16,
                padding: '12px 20px',
                background: '#FFFFFF',
                border: '1.5px solid var(--color-input-border)',
                boxShadow: '0 6px 20px rgb(30 41 59 / 0.1)',
                borderRadius: 'var(--radius-full)',
                marginTop: 24,
              }}
            >
              <div style={{ display: 'flex', alignItems: 'center', gap: 10 }}>
                <SaveStateBadge isDirty={vm.isDirty} isSaved={Boolean(vm.sheet?.submittedAt)} />
                <span style={{ fontWeight: 600, fontSize: 'var(--type-helper)', color: 'var(--text-primary)' }}>
                  {session === 'Morning' ? 'Buổi sáng' : 'Buổi chiều'} · {formatDashDate(date)}
                </span>
              </div>

              <div style={{ display: 'flex', gap: 10 }}>
                <button
                  id="btn-reset"
                  type="button"
                  className="btn btn--secondary"
                  onClick={vm.reset}
                  disabled={!vm.isDirty || vm.saving}
                  style={{
                    fontWeight: 600,
                    padding: '8px 16px',
                  }}
                >
                  <RotateCcw size={15} aria-hidden="true" /> Hoàn tác
                </button>
                <button
                  id="btn-save-attendance"
                  type="button"
                  className="btn btn--primary"
                  onClick={handleSaveClick}
                  disabled={vm.saving || (!vm.isDirty && !!vm.sheet.submittedAt)}
                  style={{
                    fontWeight: 700,
                    padding: '8px 22px',
                    display: 'inline-flex',
                    alignItems: 'center',
                    gap: 8,
                  }}
                >
                  <Save size={15} aria-hidden="true" />
                  {vm.saving ? 'Đang lưu…' : 'Lưu điểm danh'}
                </button>
              </div>
            </footer>
          )}

          {result && (
            <section
              className="card"
              style={{
                marginTop: 24,
                padding: '18px 22px',
                background: '#ECFDF5',
                border: '1.5px solid #10B981',
                boxShadow: 'var(--shadow-soft)',
                borderRadius: 'var(--radius-md)',
              }}
              aria-label="Kết quả lưu"
            >
              <h3 style={{ margin: '0 0 12px', fontFamily: 'var(--font-heading)', display: 'flex', alignItems: 'center', gap: 8 }}>
                <CheckCheck size={20} color="#059669" />
                Kết quả lưu điểm danh gần nhất
              </h3>
              <ul style={{ margin: 0, paddingLeft: 20, display: 'flex', flexDirection: 'column', gap: 6, fontSize: 'var(--type-helper)' }}>
                <li>
                  Đã trừ <strong>{result.lunchDeductedCount}</strong> suất ăn do vắng có phép
                </li>
                <li>
                  Khôi phục <strong>{result.lunchRestoredCount}</strong> suất ăn
                </li>
                {result.lunchRestoreSkippedCount > 0 && (
                  <li style={{ color: 'var(--text-warning)' }}>
                    Không khôi phục được <strong>{result.lunchRestoreSkippedCount}</strong> suất (nhà bếp đã chốt)
                  </li>
                )}
              </ul>
              {result.warnings && result.warnings.length > 0 && (
                <div
                  style={{
                    marginTop: 12,
                    padding: '10px 14px',
                    borderRadius: 'var(--radius-md)',
                    background: '#FEF3C7',
                    border: '1.5px solid #D97706',
                    color: 'var(--text-warning)',
                    fontSize: 'var(--type-helper)',
                    fontWeight: 600,
                  }}
                  role="alert"
                >
                  <div style={{ fontWeight: 800, marginBottom: 4 }}>Cảnh báo đồng bộ suất ăn:</div>
                  <ul style={{ margin: 0, paddingLeft: 18 }}>
                    {result.warnings.map((w, idx) => (
                      <li key={idx}>{w}</li>
                    ))}
                  </ul>
                </div>
              )}
            </section>
          )}
        </>
      )}

      <ConfirmDialog
        open={confirmOpen}
        title="Xác nhận lưu điểm danh"
        confirmText="Lưu"
        busy={vm.saving}
        onConfirm={handleConfirm}
        onCancel={() => setConfirmOpen(false)}
      >
        <p>{SYSTEM_MESSAGES.MSG45.content}</p>
        <SaveLunchImpact impact={vm.impact} />
      </ConfirmDialog>

      <GeometricModal
        open={Boolean(rejectingRequest)}
        onClose={() => !rejectSending && setRejectingRequest(null)}
        title="Từ chối yêu cầu mở khóa điểm danh"
        subtitle={
          rejectingRequest
            ? `Lớp ${rejectingRequest.className} • ${rejectingRequest.session === 'Morning' ? 'Buổi sáng' : 'Buổi chiều'} ${formatDateDDMMYYYY(rejectingRequest.date)}`
            : ''
        }
        badgeText="Phòng Giáo vụ"
        badgeColor="pink"
        icon={<XCircle size={20} color="var(--color-fg)" />}
        iconBg="#FFE4E6"
        maxWidth="sm"
      >
        <div style={{ display: 'flex', flexDirection: 'column', gap: 14 }}>
          <div className="field">
            <label htmlFor="reject-reattend-note" className="label">
              Lý do từ chối <span style={{ color: 'var(--text-error)' }}>*</span>
            </label>
            <textarea
              data-dev-fill="Danh sách điểm danh bổ sung chưa khớp với sổ theo dõi của lớp, đề nghị cô kiểm tra lại"
              id="reject-reattend-note"
              className="input"
              rows={3}
              required
              minLength={5}
              maxLength={500}
              value={rejectNote}
              onChange={(e) => setRejectNote(e.target.value)}
              placeholder="Nhập lý do từ chối (từ 5 đến 500 ký tự) để gửi lại cho giáo viên..."
            />
          </div>
          <div style={{ display: 'flex', justifyContent: 'flex-end', gap: 10 }}>
            <button
              type="button"
              className="btn btn--secondary"
              onClick={() => setRejectingRequest(null)}
              disabled={rejectSending}
            >
              Hủy
            </button>
            <button
              type="button"
              className="btn btn--primary"
              onClick={handleConfirmRejectRequest}
              disabled={rejectSending}
            >
              {rejectSending ? 'Đang xử lý...' : 'Xác nhận từ chối'}
            </button>
          </div>
        </div>
      </GeometricModal>

      <LeaveRequestQuickView
        leave={openedLeave}
        onClose={() => setOpenedLeave(null)}
        canHandle={hasRole('Teacher') || hasRole('SchoolBoard')}
      />

      <ParentContactModal
        open={parentContactEntry !== null}
        studentId={parentContactEntry?.studentId ?? null}
        studentName={parentContactEntry?.fullName ?? ''}
        studentCode={parentContactEntry?.studentCode ?? ''}
        onClose={() => setParentContactEntry(null)}
      />

      <ContactNotesModal
        open={contactEntry !== null}
        recordId={contactEntry?.recordId ?? null}
        studentId={contactEntry?.studentId ?? null}
        studentName={contactEntry?.fullName ?? ''}
        absenceLabel={`${session === 'Morning' ? 'Buổi sáng' : 'Buổi chiều'} · ${formatDashDate(date)}`}
        canRecord={canRecordContactNote && contactEntry?.status === 'UnexcusedAbsence'}
        onClose={() => setContactEntry(null)}
        onChanged={vm.reload}
      />

      <GeometricModal
        open={detailStudent !== null}
        onClose={() => {
          setDetailStudent(null);
          setDetailHistory(null);
        }}
        title="Chi Tiết Chuyên Cần Học Sinh"
        subtitle={
          detailStudent
            ? `${detailStudent.fullName} (${detailStudent.studentCode}) • ${formatDashDate(summaryFrom)} – ${formatDashDate(summaryTo)}`
            : ''
        }
        badgeText="Cá nhân"
        badgeColor="mint"
        icon={<CalendarCheck2 size={20} color="var(--color-fg)" />}
        iconBg="var(--status-present)"
        maxWidth="lg"
      >
        {detailLoading ? (
          <div aria-busy="true" style={{ display: 'grid', gap: 8, padding: '16px 0' }}>
            {Array.from({ length: 4 }).map((_, i) => (
              <div key={i} className="skeleton" />
            ))}
          </div>
        ) : detailHistory ? (
          <StudentAttendanceDetailView data={detailHistory} />
        ) : (
          <div className="empty-state" style={{ padding: 24 }}>
            {SYSTEM_MESSAGES.MSG43.content}
          </div>
        )}
      </GeometricModal>

      <GeometricModal
        open={reattendOpen}
        onClose={() => !reattendSending && setReattendOpen(false)}
        title="Yêu cầu Giáo vụ điểm danh lại"
        subtitle={`Gửi yêu cầu tới Phòng Giáo vụ để hỗ trợ điểm danh / điều chỉnh lại (${session === 'Morning' ? 'Buổi sáng' : 'Buổi chiều'} · ${formatDashDate(date)})`}
        badgeText="Gửi Phòng Giáo vụ"
        badgeColor="violet"
        icon={<RotateCcw size={20} color="var(--color-fg)" />}
        iconBg="var(--color-tertiary)"
      >
        <div style={{ display: 'flex', flexDirection: 'column', gap: 14 }}>
          <div className="field">
            <label className="label" htmlFor="reattend-reason">
              Lý do yêu cầu điểm danh lại *
            </label>
            <textarea
              id="reattend-reason"
              className="input"
              rows={3}
              maxLength={300}
              placeholder="VD: Đã quá giờ khóa sổ hoặc cần điều chỉnh lại trạng thái vắng của học sinh..."
              value={reattendReason}
              onChange={(e) => setReattendReason(e.target.value)}
            />
          </div>
          <div style={{ display: 'flex', justifyContent: 'flex-end', gap: 10 }}>
            <button
              type="button"
              className="btn btn--secondary"
              onClick={() => setReattendOpen(false)}
              disabled={reattendSending}
            >
              Hủy
            </button>
            <button
              type="button"
              className="btn btn--primary"
              disabled={reattendSending || classId === null}
              onClick={async () => {
                if (classId === null) return;
                if (reattendReason.trim().length < 5) {
                  toast.error('Vui lòng nhập lý do yêu cầu điểm danh lại (tối thiểu 5 ký tự).');
                  return;
                }
                setReattendSending(true);
                try {
                  const res = await attendanceApi.requestReattendance(classId, {
                    date,
                    session,
                    reason: reattendReason.trim(),
                  });
                  toast.success(res.message || 'Đã gửi yêu cầu mở khóa điểm danh lại tới Phòng Giáo vụ.');
                  setReattendOpen(false);
                  vm.reload();
                } catch (err) {
                  toast.error(asApiError(err).message || 'Không thể gửi yêu cầu điểm danh lại.');
                } finally {
                  setReattendSending(false);
                }
              }}
            >
              <Send size={15} /> {reattendSending ? 'Đang gửi...' : 'Gửi yêu cầu'}
            </button>
          </div>
        </div>
      </GeometricModal>

      <GeometricModal
        open={correctEntry !== null}
        onClose={() => !correctSending && setCorrectEntry(null)}
        title="Điều Chỉnh Bản Ghi Điểm Danh"
        subtitle={
          correctEntry
            ? `${correctEntry.fullName} (${correctEntry.studentCode}) • ${session === 'Morning' ? 'Buổi sáng' : 'Buổi chiều'} ${formatDashDate(date)}`
            : ''
        }
        badgeText="Phòng Giáo vụ"
        badgeColor="mint"
        icon={<PencilLine size={20} color="var(--color-fg)" />}
        iconBg="var(--status-present)"
        maxWidth="sm"
      >
        <div style={{ display: 'flex', flexDirection: 'column', gap: 14 }}>
          <div className="field">
            <span className="label" style={{ display: 'block', marginBottom: 6 }}>
              Trạng thái điểm danh mới <span style={{ color: 'var(--text-error)' }}>*</span>
            </span>
            <AttendanceStatusToggle
              label={`Điều chỉnh trạng thái của ${correctEntry?.fullName ?? ''}`}
              value={correctStatus}
              excusedAllowed={correctEntry?.leave?.status === LEAVE_REQUEST_STATUS.Approved}
              disabled={correctSending}
              onChange={setCorrectStatus}
            />
          </div>
          <div className="field">
            <label htmlFor="correct-remarks" className="label">
              Ghi chú học sinh (tối đa 500 ký tự)
            </label>
            <input
              data-dev-fill="Phụ huynh đã gọi điện báo con đến muộn"
              id="correct-remarks"
              className="input"
              type="text"
              maxLength={500}
              value={correctRemarks}
              onChange={(e) => setCorrectRemarks(e.target.value)}
              placeholder="Nhập ghi chú kèm theo (nếu có)..."
            />
          </div>
          <div className="field">
            <label htmlFor="correct-reason" className="label">
              Lý do điều chỉnh <span style={{ color: 'var(--text-error)' }}>*</span>
            </label>
            <textarea
              data-dev-fill="Phụ huynh nộp giấy khám bệnh sau giờ khóa sổ, chuyển sang vắng có phép"
              id="correct-reason"
              className="input"
              rows={3}
              required
              minLength={5}
              maxLength={500}
              value={correctReason}
              onChange={(e) => setCorrectReason(e.target.value)}
              placeholder="Nhập lý do điều chỉnh (từ 5 đến 500 ký tự) để lưu lịch sử kiểm toán..."
            />
          </div>
          <div style={{ display: 'flex', justifyContent: 'flex-end', gap: 10 }}>
            <button
              type="button"
              className="btn btn--secondary"
              onClick={() => setCorrectEntry(null)}
              disabled={correctSending}
            >
              Hủy
            </button>
            <button
              type="button"
              className="btn btn--primary"
              disabled={correctSending || correctEntry?.recordId == null}
              onClick={async () => {
                if (correctEntry?.recordId == null) return;
                const reason = correctReason.trim();
                if (reason.length < 5 || reason.length > 500) {
                  toast.error('Vui lòng nhập lý do điều chỉnh từ 5 đến 500 ký tự.');
                  return;
                }
                setCorrectSending(true);
                try {
                  const res = await attendanceApi.correctRecord(correctEntry.recordId, {
                    status: correctStatus,
                    remarks: correctRemarks.trim() || null,
                    correctionReason: reason,
                  });
                  toast.success(res.message || 'Đã điều chỉnh bản ghi điểm danh thành công.');
                  setCorrectEntry(null);
                  vm.reload();
                } catch (err) {
                  toast.error(asApiError(err).message || 'Không thể điều chỉnh bản ghi điểm danh.');
                } finally {
                  setCorrectSending(false);
                }
              }}
            >
              <Save size={15} /> {correctSending ? 'Đang lưu...' : 'Lưu điều chỉnh'}
            </button>
          </div>
        </div>
      </GeometricModal>
    </div>
  );
}

interface SaveLunchImpactProps {
  impact: {
    newlyExcused: number;
    lunchToCancel: number;
    cancelledByLeave: number;
    lunchToRestore: number;
    attendingDespiteLeave: number;
  };
}

/**
 * The lunch lines of the save confirmation. A meal of a student absent under a leave request was cancelled when the
 * Parent sent the request, so the save does not cancel it again; a new excused absence cancels the day's lunch only
 * before the lunch cutoff (after it the server keeps the meal and says so in the result).
 */
function SaveLunchImpact({ impact }: SaveLunchImpactProps) {
  const lines: ReactNode[] = [];
  if (impact.cancelledByLeave > 0) {
    lines.push(
      <li key="leave">
        <strong>{impact.cancelledByLeave}</strong> học sinh nghỉ theo đơn xin nghỉ: suất ăn đã được hủy khi phụ huynh gửi đơn.
      </li>,
    );
  }
  if (impact.lunchToCancel > 0) {
    lines.push(
      <li key="cancel">
        Hủy suất ăn hôm nay của <strong>{impact.lunchToCancel}</strong> học sinh vắng có phép mới (chỉ khi còn trước giờ
        chốt suất ăn; sau giờ chốt, suất ăn vẫn giữ).
      </li>,
    );
  }
  if (impact.lunchToRestore > 0) {
    lines.push(
      <li key="restore">
        Trả lại suất ăn của <strong>{impact.lunchToRestore}</strong> học sinh không còn vắng có phép (khi còn trước giờ
        chốt suất ăn).
      </li>,
    );
  }
  if (impact.attendingDespiteLeave > 0) {
    lines.push(
      <li key="leave-attending">
        <strong>{impact.attendingDespiteLeave}</strong> học sinh có đơn xin nghỉ nhưng đi học: suất ăn đã hủy theo đơn không
        tự được trả lại.
      </li>,
    );
  }
  if (lines.length === 0) {
    return <p>Lần lưu này không thay đổi suất ăn nào.</p>;
  }
  return (
    <div>
      <div style={{ fontWeight: 700 }}>Suất ăn bán trú:</div>
      <ul style={{ margin: '4px 0 0', paddingLeft: 20 }}>{lines}</ul>
    </div>
  );
}
