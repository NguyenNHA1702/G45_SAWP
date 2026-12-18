import { useEffect, useMemo, useState } from 'react';
import { useSearchParams } from 'react-router';
import {
  Calendar,
  Check,
  CheckCircle2,
  Clock,
  GraduationCap,
  Info,
  PlusCircle,
  RefreshCw,
  ShieldAlert,
  Soup,
  Sparkles,
  Trash2,
  Users,
  UtensilsCrossed,
  XCircle,
} from 'lucide-react';
import toast from 'react-hot-toast';
import { lunchApi } from '../../services/implementations/lunchApi';
import { useParentChild } from '../../contexts/ParentChildContext';
import { GeometricModal } from '../../components/common/GeometricModal';
import { LUNCH_CUTOFF_LABEL, formatDateDDMMYYYY, formatWeekdayDateDDMMYYYY } from '../../constants/lunch';
import { SYSTEM_MESSAGES, getSystemMessage } from '../../constants/messages';
import type { StudentLunchDay, StudentLunchSchedule } from '../../types/lunch.types';
import { CustomSelect } from '../../components/common/CustomSelect';
import { schoolNow } from '../../utils/date';

const SOURCE_LABELS: Record<string, string> = {
  Parent: 'Phụ huynh hủy trực tiếp',
  Leave: `Tự hủy từ Đơn xin nghỉ trước ${LUNCH_CUTOFF_LABEL}`,
  Attendance: 'Giảm trừ từ Điểm danh vắng phép',
  Staff: 'Nhân viên bán trú điều chỉnh',
  '1': 'Phụ huynh hủy trực tiếp',
  '2': `Tự hủy từ Đơn xin nghỉ trước ${LUNCH_CUTOFF_LABEL}`,
  '3': 'Giảm trừ từ Điểm danh vắng phép',
  '4': 'Nhân viên bán trú điều chỉnh',
};

function toDateKey(isoOrDate: string): string {
  return isoOrDate.slice(0, 10);
}

function cleanText(text?: string | null): string {
  if (!text) return '';
  return text
    .replace(/Thá»±c Ä‘Æ¡n/g, 'Thực đơn')
    .replace(/CÆ¡m sÆ°á»\s*n/g, 'Cơm sườn')
    .replace(/Trá»©ng/g, 'Trứng')
    .replace(/cuá»™n/g, 'cuộn')
    .replace(/ngÅ© sáº¯c/g, 'ngũ sắc')
    .replace(/bÃ\s*sÆ°á»\s*n/g, 'bí sườn')
    .replace(/Chuá»‘i tiÃªu/g, 'Chuối tiêu');
}

export default function ParentLunchPage() {
  const { children, activeChildId, selectChild } = useParentChild();
  const [params, setParams] = useSearchParams();

  const queryStudentId = Number(params.get('studentId'));
  const queryMonth = params.get('month');
  const studentId = (queryStudentId && children.some((c) => c.studentId === queryStudentId) ? queryStudentId : activeChildId) || (children[0]?.studentId ?? 1);

  const [month, setMonth] = useState<string>(() => {
    const fromParam = params.get('month');
    if (fromParam && /^\d{4}-\d{2}$/.test(fromParam)) return fromParam;
    const now = schoolNow();
    return `${now.getFullYear()}-${String(now.getMonth() + 1).padStart(2, '0')}`;
  });

  const [schedule, setSchedule] = useState<StudentLunchSchedule | null>(null);
  const [loading, setLoading] = useState<boolean>(true);
  const [selectedDates, setSelectedDates] = useState<string[]>([]);

  // UC-30 register modal: one standard lunch for the selected days (OVR-14), no meal type or diet note
  const [showRegisterModal, setShowRegisterModal] = useState<boolean>(false);
  const [submittingRegister, setSubmittingRegister] = useState<boolean>(false);

  // UC-31 cancel modal
  const [cancelTargetDay, setCancelTargetDay] = useState<StudentLunchDay | null>(null);
  const [cancelReason, setCancelReason] = useState<string>('');
  const [submittingCancel, setSubmittingCancel] = useState<boolean>(false);

  // Day detail / menu modal
  const [detailDay, setDetailDay] = useState<StudentLunchDay | null>(null);

  useEffect(() => {
    if (queryStudentId && queryStudentId !== activeChildId && children.some((c) => c.studentId === queryStudentId)) {
      selectChild(queryStudentId);
    } else if (activeChildId && !queryStudentId) {
      setParams({ studentId: String(activeChildId), month });
    }
  }, [activeChildId, children, month, queryStudentId, selectChild, setParams]);

  useEffect(() => {
    if (queryMonth && /^\d{4}-\d{2}$/.test(queryMonth) && queryMonth !== month) {
      setMonth(queryMonth);
    }
  }, [queryMonth, month]);

  const fetchSchedule = async () => {
    if (!studentId) return;
    try {
      setLoading(true);
      const data = await lunchApi.getStudentSchedule(studentId, month);
      setSchedule(data);
      // Giữ lại những ngày đang chọn nếu vẫn còn hợp lệ để đăng ký (BD-02: loại bỏ ngày đang có đơn nghỉ đã duyệt)
      setSelectedDates((prev) =>
        prev.filter((dKey) => {
          const found = data.days.find((x) => toDateKey(x.date) === dKey);
          return found && found.isServing && !found.isCutoffPassed && !found.isRegistered && !found.hasApprovedLeave;
        })
      );
    } catch (err: unknown) {
      const apiErr = (err as { response?: { data?: { code?: string; message?: string; errors?: string[] } } })?.response?.data;
      const sysMsg = apiErr?.code ? getSystemMessage(apiErr.code) : undefined;
      toast.error(apiErr?.errors?.[0] || sysMsg?.content || apiErr?.message || 'Không thể tải lịch bán trú của học sinh.');
    } finally {
      setLoading(false);
    }
  };

  useEffect(() => {
    fetchSchedule();
  }, [studentId, month]);

  const openSelectableDates = useMemo(() => {
    if (!schedule) return [];
    return schedule.days
      .filter((d) => d.isServing && !d.isCutoffPassed && !d.isRegistered && !d.hasApprovedLeave)
      .map((d) => toDateKey(d.date));
  }, [schedule]);

  // Opens the register modal, optionally with a given set of days selected
  const openRegisterModal = (overrideDates?: string[]) => {
    if (overrideDates) {
      setSelectedDates(overrideDates);
    }
    setShowRegisterModal(true);
  };

  // Tự động mở form đăng ký cả tháng khi phụ huynh bấm từ thông báo trong Sổ liên lạc điện tử (?openRegister=1)
  useEffect(() => {
    if (params.get('openRegister') !== '1' || loading || !schedule || schedule.month !== month) return;
    const nextParams = new URLSearchParams(params);
    nextParams.delete('openRegister');
    setParams(nextParams, { replace: true });
    if (openSelectableDates.length > 0) {
      openRegisterModal(openSelectableDates);
    }
  }, [loading, schedule, month, openSelectableDates, params]);

  const toggleSelectDate = (day: StudentLunchDay) => {
    const key = toDateKey(day.date);

    if (!day.isServing) {
      toast.error(SYSTEM_MESSAGES.MSG28.content);
      return;
    }

    if (day.isRegistered) {
      setDetailDay(day);
      return;
    }

    if (day.hasApprovedLeave) {
      toast.error('Ngày này học sinh đang có đơn xin nghỉ đã được phê duyệt. Vui lòng thu hồi đơn xin nghỉ trước khi đăng ký lại suất ăn.');
      return;
    }

    if (day.isCutoffPassed) {
      toast.error(SYSTEM_MESSAGES.MSG27.content);
      return;
    }

    setSelectedDates((prev) =>
      prev.includes(key) ? prev.filter((x) => x !== key) : [...prev, key].sort()
    );
  };

  const handleSelectAllOpen = () => {
    if (openSelectableDates.length === 0) {
      toast.error('Không còn ngày phục vụ nào đang mở để đăng ký thêm trong tháng này.');
      return;
    }
    setSelectedDates(openSelectableDates);
  };

  const handleClearSelection = () => {
    setSelectedDates([]);
  };

  const handleConfirmRegister = async () => {
    if (!studentId || selectedDates.length === 0) {
      toast.error(SYSTEM_MESSAGES.MSG01.content);
      return;
    }

    try {
      setSubmittingRegister(true);
      const res = await lunchApi.registerBatch({
        studentId,
        dates: selectedDates,
      });

      const msg = (res.code && getSystemMessage(res.code)?.content) || res.message || SYSTEM_MESSAGES.MSG25.content;
      toast.success(`${msg} (${res.data.registeredCount} ngày)`);
      setShowRegisterModal(false);
      setSelectedDates([]);
      await fetchSchedule();
    } catch (err: unknown) {
      const apiErr = (err as { response?: { data?: { code?: string; message?: string; errors?: string[] } } })?.response?.data;
      const sysMsg = apiErr?.code ? getSystemMessage(apiErr.code) : undefined;
      const detail = apiErr?.errors?.[0];
      toast.error(detail || sysMsg?.content || apiErr?.message || SYSTEM_MESSAGES.MSG09.content);
    } finally {
      setSubmittingRegister(false);
    }
  };

  const handleConfirmCancel = async () => {
    if (!studentId || !cancelTargetDay) return;

    try {
      setSubmittingCancel(true);
      const res = await lunchApi.cancelRegistration({
        studentId,
        date: toDateKey(cancelTargetDay.date),
        reason: cancelReason.trim() || undefined,
      });

      const msg = (res.code && getSystemMessage(res.code)?.content) || res.message || SYSTEM_MESSAGES.MSG26.content;
      toast.success(msg);
      setCancelTargetDay(null);
      setCancelReason('');
      await fetchSchedule();
    } catch (err: unknown) {
      const apiErr = (err as { response?: { data?: { code?: string; message?: string; errors?: string[] } } })?.response?.data;
      const sysMsg = apiErr?.code ? getSystemMessage(apiErr.code) : undefined;
      toast.error(apiErr?.errors?.[0] || sysMsg?.content || apiErr?.message || SYSTEM_MESSAGES.MSG27.content);
    } finally {
      setSubmittingCancel(false);
    }
  };

  const [y, m] = month.split('-').map(Number);
  const firstDayOffset = (new Date(y, m - 1, 1).getDay() + 6) % 7; // Thứ 2 = 0 ... CN = 6

  const todayCutoffLabel = useMemo(() => {
    const now = schoolNow();
    const todayKey = `${now.getFullYear()}-${String(now.getMonth() + 1).padStart(2, '0')}-${String(now.getDate()).padStart(2, '0')}`;
    const todayDay = schedule?.days.find((d) => toDateKey(d.date) === todayKey);
    return todayDay?.cutoffTime ? todayDay.cutoffTime.replace(':', 'h') : LUNCH_CUTOFF_LABEL;
  }, [schedule]);

  const registeredOrCancelledDays = useMemo(() => {
    if (!schedule) return [];
    return schedule.days.filter((d) => d.isRegistered || d.cancellationSource != null);
  }, [schedule]);

  return (
    <div className="container pop-in" style={{ paddingBottom: 80 }}>
      {/* Memphis Decorative Shapes */}
      <span className="decor decor--circle" style={{ top: -20, right: 30 }} aria-hidden="true" />
      <span className="decor decor--triangle" style={{ bottom: 40, left: 10 }} aria-hidden="true" />

      {/* Page Header */}
      <header className="page-header" style={{ marginBottom: 24 }}>
        <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'flex-start', flexWrap: 'wrap', gap: 16 }}>
          <div>
            <div style={{ display: 'flex', gap: 8, alignItems: 'center', marginBottom: 8, flexWrap: 'wrap' }}>
              <span
                className="badge badge--mint"
                style={{
                  border: '2px solid var(--color-fg)',
                  padding: '5px 14px',
                  fontWeight: 800,
                  borderRadius: 'var(--radius-full)',
                }}
              >
                <Sparkles size={14} /> Cổng Phụ Huynh Bán Trú
              </span>
            </div>
            <h1 style={{ margin: '4px 0 8px' }}>
              Lịch & Đăng Ký <span className="squiggle">Bán Trú Của Con</span>
            </h1>
            <p style={{ color: 'var(--text-secondary)', margin: 0, fontSize: 'var(--type-body)' }}>
              Chọn một hoặc nhiều ngày mở phục vụ để đăng ký suất ăn, xem thực đơn hoặc hủy trước giờ chốt.
            </p>
          </div>

          {/* Controls: Capsule Child selector + Month picker + Refresh Button */}
          <div style={{ display: 'flex', alignItems: 'center', gap: 10, flexWrap: 'wrap' }}>
            {children.length > 1 && (
              <div
                style={{
                  display: 'inline-flex',
                  alignItems: 'center',
                  gap: 8,
                  background: '#FFFFFF',
                  border: '2px solid var(--color-fg)',
                  borderRadius: 'var(--radius-full)',
                  boxShadow: '3px 3px 0 0 var(--color-fg)',
                  padding: '6px 14px 6px 16px',
                  height: 42,
                  boxSizing: 'border-box',
                }}
              >
                <Users size={16} color="var(--color-accent)" style={{ flexShrink: 0 }} />
                <CustomSelect
                  id="parent-lunch-child"
                  aria-label="Chọn học sinh"
                  value={studentId}
                  onChange={(e) => {
                    const nextId = Number(e.target.value);
                    selectChild(nextId);
                    setParams({ studentId: String(nextId), month });
                  }}
                  style={{
                    border: 'none',
                    background: 'transparent',
                    fontWeight: 800,
                    fontSize: 'var(--type-helper)',
                    color: 'var(--text-primary)',
                    outline: 'none',
                    cursor: 'pointer',
                    fontFamily: 'inherit',
                    padding: 0,
                  }}
                >
                  {children.map((c) => (
                    <option key={c.studentId} value={c.studentId}>
                      {c.fullName} ({c.studentCode})
                    </option>
                  ))}
                </CustomSelect>
              </div>
            )}

            <div
              style={{
                display: 'inline-flex',
                alignItems: 'center',
                gap: 8,
                background: '#FFFFFF',
                border: '2px solid var(--color-fg)',
                borderRadius: 'var(--radius-full)',
                boxShadow: '3px 3px 0 0 var(--color-fg)',
                padding: '6px 14px 6px 16px',
                height: 42,
                boxSizing: 'border-box',
              }}
            >
              <Calendar size={16} color="var(--color-accent)" style={{ flexShrink: 0 }} />
              <input
                id="parent-lunch-month"
                aria-label="Chọn tháng"
                type="month"
                min={`${schoolNow().getFullYear() - 1}-01`}
                max={`${schoolNow().getFullYear() + 1}-12`}
                value={month}
                onChange={(e) => {
                  const next = e.target.value;
                  if (!next) return;
                  const [yrStr] = next.split('-');
                  const yr = Number(yrStr);
                  const curYr = schoolNow().getFullYear();
                  if (!Number.isFinite(yr) || yr < curYr - 1 || yr > curYr + 1) {
                    toast.error(`Chỉ có thể xem lịch bán trú trong khoảng năm ${curYr - 1} - ${curYr + 1}.`);
                    return;
                  }
                  setMonth(next);
                  setParams({ studentId: String(studentId), month: next });
                }}
                style={{
                  border: 'none',
                  background: 'transparent',
                  fontWeight: 800,
                  fontSize: 'var(--type-helper)',
                  color: 'var(--text-primary)',
                  outline: 'none',
                  cursor: 'pointer',
                  fontFamily: 'inherit',
                  padding: 0,
                }}
              />
            </div>

            <button
              type="button"
              className="btn"
              onClick={fetchSchedule}
              disabled={loading}
              title="Làm mới lịch bán trú"
              style={{
                display: 'inline-flex',
                alignItems: 'center',
                gap: 8,
                borderRadius: 'var(--radius-full)',
                border: '2px solid var(--color-fg)',
                boxShadow: '3px 3px 0 0 var(--color-fg)',
                background: '#FFFFFF',
                color: 'var(--text-primary)',
                fontWeight: 800,
                fontSize: 'var(--type-helper)',
                padding: '0 18px',
                height: 42,
                boxSizing: 'border-box',
                cursor: loading ? 'not-allowed' : 'pointer',
              }}
            >
              <RefreshCw size={15} className={loading ? 'spin' : ''} />
              Làm mới
            </button>
          </div>
        </div>
      </header>

      {/* Banner Quy tắc Địa phương Tân Lập A */}
      <div
        className="card"
        style={{
          marginBottom: 28,
          padding: '18px 24px',
          background: '#FFFDF5',
          border: '2px solid var(--color-fg)',
          borderRadius: 'var(--radius-lg)',
          boxShadow: '4px 4px 0 0 var(--color-fg)',
          display: 'flex',
          alignItems: 'center',
          justifyContent: 'space-between',
          flexWrap: 'wrap',
          gap: 16,
        }}
      >
        <div style={{ display: 'flex', alignItems: 'center', gap: 14 }}>
          <div
            style={{
              width: 44,
              height: 44,
              borderRadius: '50%',
              background: 'var(--color-tertiary)',
              border: '2px solid var(--color-fg)',
              boxShadow: '2px 2px 0 0 var(--color-fg)',
              display: 'grid',
              placeItems: 'center',
              flexShrink: 0,
            }}
          >
            <Clock size={20} color="var(--color-fg)" />
          </div>
          {/* minWidth 0: the text column may shrink below its content on a narrow phone (flex children do not by default) */}
          <div style={{ minWidth: 0 }}>
            <div style={{ display: 'flex', alignItems: 'center', gap: 8, flexWrap: 'wrap' }}>
              <strong style={{ fontSize: 'var(--type-heading-2)', fontFamily: 'var(--font-heading)' }}>
                Quy định đăng ký &amp; hủy suất ăn bán trú
              </strong>
              <span
                className="badge badge--amber"
                style={{
                  border: '1.5px solid var(--color-fg)',
                  fontWeight: 800,
                  padding: '3px 10px',
                  // A long badge wraps on a narrow phone instead of running off the screen
                  whiteSpace: 'normal',
                }}
              >
                Hạn cuối thay đổi trong ngày: {todayCutoffLabel}
              </span>
              <span
                className={`badge ${schedule?.isInMonthlyRegistrationWindow ? 'badge--mint' : 'badge--violet'}`}
                style={{
                  border: '1.5px solid var(--color-fg)',
                  fontWeight: 800,
                  padding: '3px 10px',
                  // A long badge wraps on a narrow phone instead of running off the screen
                  whiteSpace: 'normal',
                }}
              >
                Kỳ ĐK tháng: {schedule?.monthlyWindowStartDay ?? 25}–{schedule?.monthlyWindowEndDay ?? 28} cuối tháng
                {schedule?.isInMonthlyRegistrationWindow ? ' • Đang mở kỳ' : ''}
              </span>
            </div>
            <p style={{ margin: '4px 0 0', fontSize: 'var(--type-helper)', color: 'var(--text-secondary)' }}>
              • Phụ huynh có thể đăng ký hoặc hủy suất ăn trước mốc <strong>{LUNCH_CUTOFF_LABEL}</strong> của ngày phục vụ.<br />
              • Gửi đơn xin nghỉ học trước giờ chốt (không chọn &ldquo;Vẫn giữ suất ăn&rdquo;) sẽ tự động hủy suất ăn ngày đó, không cần chờ duyệt.
            </p>
          </div>
        </div>

        <div style={{ display: 'flex', gap: 10, flexWrap: 'wrap' }}>
          <button
            type="button"
            className="btn"
            onClick={handleSelectAllOpen}
            disabled={openSelectableDates.length === 0}
            style={{
              borderRadius: 'var(--radius-full)',
              border: '2px solid var(--color-fg)',
              boxShadow: '2.5px 2.5px 0 0 var(--color-fg)',
              background: '#FFFFFF',
              color: 'var(--text-primary)',
              fontWeight: 800,
              fontSize: 'var(--type-helper)',
              padding: '8px 18px',
              display: 'inline-flex',
              alignItems: 'center',
              gap: 8,
              cursor: openSelectableDates.length === 0 ? 'not-allowed' : 'pointer',
            }}
          >
            <Check size={15} /> Chọn tất cả ngày còn mở ({openSelectableDates.length})
          </button>
          {selectedDates.length > 0 && (
            <button
              type="button"
              className="btn"
              onClick={() => openRegisterModal()}
              style={{
                borderRadius: 'var(--radius-full)',
                border: '2px solid var(--color-fg)',
                boxShadow: '3px 3px 0 0 var(--color-fg)',
                background: 'var(--color-accent)',
                color: 'var(--text-inverse)',
                fontWeight: 800,
                fontSize: 'var(--type-helper)',
                padding: '8px 20px',
                display: 'inline-flex',
                alignItems: 'center',
                gap: 8,
                cursor: 'pointer',
              }}
            >
              <PlusCircle size={15} /> Đăng ký ngay ({selectedDates.length} ngày)
            </button>
          )}
        </div>
      </div>

      {/* 4 Sticker KPI Summary Cards */}
      {schedule && (
        <div
          style={{
            display: 'grid',
            gridTemplateColumns: 'repeat(auto-fit, minmax(min(100%, 220px), 1fr))',
            gap: 20,
            marginBottom: 28,
            paddingTop: 12,
          }}
        >
          <div
            className="card"
            style={{
              position: 'relative',
              paddingTop: 28,
              background: '#FFFFFF',
              border: '2px solid var(--color-fg)',
              borderRadius: 'var(--radius-lg)',
              boxShadow: '4px 4px 0 0 var(--color-fg)',
            }}
          >
            <div
              style={{
                position: 'absolute',
                top: -18,
                left: 18,
                width: 38,
                height: 38,
                borderRadius: '50%',
                background: 'var(--color-tertiary)',
                border: '2px solid var(--color-fg)',
                boxShadow: '2px 2px 0 0 var(--color-fg)',
                display: 'grid',
                placeItems: 'center',
              }}
            >
              <GraduationCap size={18} color="var(--color-fg)" />
            </div>
            <div className="label" style={{ fontWeight: 800 }}>HỌC SINH ĐANG XEM</div>
            <div style={{ fontSize: 'var(--type-display)', fontWeight: 900, fontFamily: 'var(--font-heading)', marginTop: 4 }}>
              {schedule.studentName}
            </div>
            <p style={{ margin: '6px 0 0', fontSize: 'var(--type-helper)', color: 'var(--text-secondary)' }}>
              Mã HS: <strong>{schedule.studentCode}</strong> — Lớp: <strong>{schedule.className}</strong>
            </p>
            {/* One standard lunch for everyone (OVR-14): SAWP keeps no diet or allergy data for lunch. */}
            <p
              style={{
                margin: '10px 0 0',
                paddingTop: 8,
                borderTop: '1px dashed var(--color-border)',
                fontSize: 'var(--type-helper)',
                color: 'var(--text-secondary)',
                lineHeight: 1.5,
              }}
            >
              Nhà trường phục vụ một suất ăn chung cho tất cả học sinh. Nếu con bị dị ứng hoặc có nhu cầu đặc biệt, vui
              lòng báo giáo viên chủ nhiệm hoặc văn phòng nhà trường.
            </p>
          </div>

          <div
            className="card"
            style={{
              position: 'relative',
              paddingTop: 28,
              background: '#FFFFFF',
              border: '2px solid var(--color-fg)',
              borderRadius: 'var(--radius-lg)',
              boxShadow: '4px 4px 0 0 var(--color-fg)',
            }}
          >
            <div
              style={{
                position: 'absolute',
                top: -18,
                left: 18,
                width: 38,
                height: 38,
                borderRadius: '50%',
                background: 'var(--color-accent)',
                border: '2px solid var(--color-fg)',
                boxShadow: '2px 2px 0 0 var(--color-fg)',
                display: 'grid',
                placeItems: 'center',
              }}
            >
              <UtensilsCrossed size={18} color="#FFFFFF" />
            </div>
            <div className="label" style={{ fontWeight: 800 }}>NGÀY NHÀ TRƯỜNG PHỤC VỤ</div>
            <div style={{ fontSize: 'var(--type-display)', fontWeight: 900, fontFamily: 'var(--font-heading)' }}>
              {schedule.totalServingDays}{' '}
              <span style={{ fontSize: 'var(--type-helper)', fontWeight: 600, color: 'var(--text-secondary)' }}>ngày</span>
            </div>
            <p style={{ margin: '6px 0 0', fontSize: 'var(--type-helper)', color: 'var(--text-secondary)' }}>
              Còn <strong>{openSelectableDates.length}</strong> ngày đang mở đăng ký
            </p>
          </div>

          <div
            className="card"
            style={{
              position: 'relative',
              paddingTop: 28,
              background: '#ECFDF5',
              border: '2px solid var(--color-fg)',
              borderRadius: 'var(--radius-lg)',
              boxShadow: '4px 4px 0 0 var(--color-fg)',
            }}
          >
            <div
              style={{
                position: 'absolute',
                top: -18,
                left: 18,
                width: 38,
                height: 38,
                borderRadius: '50%',
                background: 'var(--color-quaternary)',
                border: '2px solid var(--color-fg)',
                boxShadow: '2px 2px 0 0 var(--color-fg)',
                display: 'grid',
                placeItems: 'center',
              }}
            >
              <Soup size={18} color="var(--color-fg)" />
            </div>
            <div className="label" style={{ color: 'var(--text-success)', fontWeight: 800 }}>ĐÃ ĐĂNG KÝ CÒN HIỆU LỰC</div>
            <div style={{ fontSize: 'var(--type-display)', fontWeight: 900, color: 'var(--text-success)', fontFamily: 'var(--font-heading)' }}>
              {schedule.totalRegisteredDays}{' '}
              <span style={{ fontSize: 'var(--type-helper)', fontWeight: 700, color: 'var(--text-success)' }}>suất ăn</span>
            </div>
            <p style={{ margin: '6px 0 0', fontSize: 'var(--type-helper)', color: 'var(--text-success)', fontWeight: 600 }}>
              Tổng số ngày ăn bán trú trong tháng
            </p>
          </div>

          <div
            className="card"
            style={{
              position: 'relative',
              paddingTop: 28,
              background: '#FFF1F2',
              border: '2px solid var(--color-fg)',
              borderRadius: 'var(--radius-lg)',
              boxShadow: '4px 4px 0 0 var(--color-fg)',
            }}
          >
            <div
              style={{
                position: 'absolute',
                top: -18,
                left: 18,
                width: 38,
                height: 38,
                borderRadius: '50%',
                background: 'var(--color-secondary)',
                border: '2px solid var(--color-fg)',
                boxShadow: '2px 2px 0 0 var(--color-fg)',
                display: 'grid',
                placeItems: 'center',
              }}
            >
              <XCircle size={18} color="#FFFFFF" />
            </div>
            <div className="label" style={{ color: 'var(--text-error)', fontWeight: 800 }}>SUẤT ĐÃ HỦY TRONG THÁNG</div>
            <div style={{ fontSize: 'var(--type-display)', fontWeight: 900, color: 'var(--text-error)', fontFamily: 'var(--font-heading)' }}>
              {schedule.totalCancelledDays}{' '}
              <span style={{ fontSize: 'var(--type-helper)', fontWeight: 600, color: 'var(--text-secondary)' }}>ngày</span>
            </div>
            <p style={{ margin: '6px 0 0', fontSize: 'var(--type-helper)', color: 'var(--text-secondary)' }}>
              Gồm PH hủy trực tiếp & tự hủy từ đơn nghỉ
            </p>
          </div>
        </div>
      )}

      {/* Selection Bar when dates are picked */}
      {selectedDates.length > 0 && (
        <div
          className="card pop-in"
          style={{
            marginBottom: 24,
            padding: '16px 24px',
            background: '#FAF5FF',
            border: '2px solid var(--color-accent)',
            borderRadius: 'var(--radius-lg)',
            boxShadow: '4px 4px 0 0 var(--color-fg)',
            display: 'flex',
            alignItems: 'center',
            justifyContent: 'space-between',
            flexWrap: 'wrap',
            gap: 16,
          }}
        >
          <div style={{ display: 'flex', alignItems: 'center', gap: 12, flexWrap: 'wrap' }}>
            <span
              className="badge badge--violet"
              style={{
                border: '1.5px solid var(--color-fg)',
                fontWeight: 800,
                padding: '4px 12px',
                fontSize: 'var(--type-helper)',
              }}
            >
              Đang chọn {selectedDates.length} ngày
            </span>
            <span style={{ fontSize: 'var(--type-helper)', fontWeight: 700, color: 'var(--text-primary)' }}>
              {selectedDates
                .slice(0, 6)
                .map((d) => formatDateDDMMYYYY(d))
                .join(', ')}
              {selectedDates.length > 6 ? ` (+${selectedDates.length - 6} ngày khác)` : ''}
            </span>
          </div>

          <div style={{ display: 'flex', gap: 10 }}>
            <button
              type="button"
              className="btn"
              onClick={handleClearSelection}
              style={{
                borderRadius: 'var(--radius-full)',
                border: '2px solid var(--color-fg)',
                boxShadow: '2px 2px 0 0 var(--color-fg)',
                fontWeight: 700,
                fontSize: 'var(--type-helper)',
                padding: '8px 18px',
                background: '#FFFFFF',
                color: 'var(--text-primary)',
                cursor: 'pointer',
              }}
            >
              Bỏ chọn
            </button>
            <button
              type="button"
              className="btn"
              onClick={() => openRegisterModal()}
              style={{
                borderRadius: 'var(--radius-full)',
                border: '2px solid var(--color-fg)',
                boxShadow: '3px 3px 0 0 var(--color-fg)',
                fontWeight: 800,
                fontSize: 'var(--type-helper)',
                padding: '8px 22px',
                background: 'var(--color-accent)',
                color: 'var(--text-inverse)',
                display: 'inline-flex',
                alignItems: 'center',
                gap: 8,
                cursor: 'pointer',
              }}
            >
              <CheckCircle2 size={16} /> Xác nhận đăng ký ({selectedDates.length} ngày)
            </button>
          </div>
        </div>
      )}

      {/* Calendar Grid (UC-30, UC-31, UC-32) - Refactored for clean scannability */}
      <div
        className="card"
        style={{
          marginBottom: 28,
          border: '2px solid var(--color-fg)',
          boxShadow: '4px 4px 0 0 var(--color-fg)',
          borderRadius: 'var(--radius-lg)',
          background: '#FFFFFF',
          padding: '24px',
        }}
      >
        <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', flexWrap: 'wrap', gap: 12, marginBottom: 20 }}>
          <h3 style={{ margin: 0, fontFamily: 'var(--font-heading)', fontSize: 'var(--type-display)', display: 'flex', alignItems: 'center', gap: 8 }}>
            <Calendar size={22} color="var(--color-accent)" />
            Lịch Phục Vụ Bán Trú Tháng {month}
          </h3>

          {/* Legend with crisp Neo-Brutalist borders */}
          <div style={{ display: 'flex', gap: 8, flexWrap: 'wrap', fontSize: 'var(--type-helper)' }}>
            <span className="badge badge--mint" style={{ border: '1.5px solid var(--color-fg)', fontWeight: 800 }}>
              ✓ Đã đăng ký
            </span>
            <span className="badge badge--violet" style={{ border: '1.5px solid var(--color-fg)', fontWeight: 800 }}>
              Đang chọn
            </span>
            <span
              className="badge"
              style={{
                border: '1.5px solid var(--color-fg)',
                background: '#FAF5FF',
                color: 'var(--text-link)',
                fontWeight: 800,
              }}
            >
              + Còn mở
            </span>
            <span className="badge badge--pink" style={{ border: '1.5px solid var(--color-fg)', fontWeight: 800 }}>
              Đã hủy
            </span>
            <span className="badge badge--amber" style={{ border: '1.5px solid var(--color-fg)', fontWeight: 800 }}>
              Nghỉ học (đã duyệt)
            </span>
            <span className="badge badge--muted" style={{ border: '1.5px solid var(--color-fg)', fontWeight: 700 }}>
              Nghỉ / Đã chốt {LUNCH_CUTOFF_LABEL}
            </span>
          </div>
        </div>

        {/* Desktop/Tablet Calendar Grid */}
        <div className="calendar-desktop-only">
          <div className="calendar-mobile-scroll">
            <div className="calendar-mobile-scroll__inner">
        {/* Day of Week Headers */}
        <div style={{ display: 'grid', gridTemplateColumns: 'repeat(7, minmax(0, 1fr))', gap: 10, marginBottom: 10 }}>
          {['Thứ 2', 'Thứ 3', 'Thứ 4', 'Thứ 5', 'Thứ 6', 'Thứ 7', 'CN'].map((dow, i) => (
            <div
              key={dow}
              style={{
                textAlign: 'center',
                fontWeight: 800,
                padding: '10px 4px',
                background: i >= 5 ? '#F1F5F9' : '#FFFDF5',
                borderRadius: 'var(--radius-sm)',
                border: '1.5px solid var(--color-fg)',
                boxShadow: '2px 2px 0 0 var(--color-fg)',
                fontSize: 'var(--type-helper)',
                color: i >= 5 ? 'var(--text-secondary)' : 'var(--text-primary)',
              }}
            >
              {dow}
            </div>
          ))}
        </div>

        {/* Calendar Cells Grid */}
        <div style={{ display: 'grid', gridTemplateColumns: 'repeat(7, minmax(0, 1fr))', gap: 10 }}>
          {Array.from({ length: firstDayOffset }).map((_, idx) => (
            <div key={`empty-${idx}`} />
          ))}

          {schedule?.days.map((day) => {
            const dKey = toDateKey(day.date);
            const dayNum = Number(dKey.slice(8, 10));
            const isSelected = selectedDates.includes(dKey);
            const isCancelled = !day.isRegistered && day.cancellationSource != null;
            const isBlockedByLeave = Boolean(day.hasApprovedLeave) && !day.isRegistered;
            const canSelectToRegister = day.isServing && !day.isCutoffPassed && !day.isRegistered && !isBlockedByLeave;
            const canCancel = day.isRegistered && !day.isCutoffPassed;
            const cleanedRemarks = cleanText(day.serviceRemarks);

            let bg = '#FFFFFF';
            let borderColor = 'var(--color-fg)';
            let shadow = '2px 2px 0 0 var(--color-fg)';

            if (!day.isServing) {
              bg = '#F8FAFC';
              borderColor = '#CBD5E1';
              shadow = 'none';
            } else if (isSelected) {
              bg = '#EDE9FE';
              borderColor = 'var(--color-fg)';
              shadow = '4px 4px 0 0 var(--color-accent)';
            } else if (day.isRegistered) {
              bg = '#ECFDF5';
              borderColor = 'var(--color-fg)';
              shadow = '3px 3px 0 0 #10B981';
            } else if (isCancelled) {
              bg = '#FFF1F2';
              borderColor = 'var(--color-secondary)';
              shadow = '2px 2px 0 0 var(--color-secondary)';
            } else if (isBlockedByLeave) {
              bg = '#FFFBEB';
              borderColor = '#D97706';
              shadow = '2px 2px 0 0 #D97706';
            } else if (day.isCutoffPassed) {
              bg = '#F8FAFC';
              borderColor = '#CBD5E1';
              shadow = 'none';
            } else {
              // Open for registration
              bg = '#FFFFFF';
              borderColor = 'var(--color-fg)';
              shadow = '2px 2px 0 0 var(--color-fg)';
            }

            return (
              <div
                key={dKey}
                onClick={() => toggleSelectDate(day)}
                style={{
                  minHeight: 112,
                  padding: '9px 10px',
                  borderRadius: 'var(--radius-md)',
                  border: `2px solid ${borderColor}`,
                  background: bg,
                  boxShadow: shadow,
                  cursor: canSelectToRegister ? 'pointer' : 'default',
                  display: 'flex',
                  flexDirection: 'column',
                  justifyContent: 'space-between',
                  transition: 'all 0.15s ease',
                  position: 'relative',
                }}
              >
                {/* Top row: Date number + Makeup badge + Cutoff badge */}
                <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', gap: 4 }}>
                  <div style={{ display: 'inline-flex', alignItems: 'center', gap: 5 }}>
                    <span
                      style={{
                        fontWeight: 900,
                        fontSize: 'var(--type-body)',
                        fontFamily: 'var(--font-heading)',
                        color: !day.isServing ? 'var(--text-secondary)' : 'var(--text-primary)',
                      }}
                    >
                      {dayNum}
                    </span>
                    {day.isMakeupSchoolDay && (
                      <span
                        style={{
                          fontSize: 'var(--type-min)',
                          fontWeight: 800,
                          padding: '1px 5px',
                          borderRadius: 'var(--radius-full)',
                          background: '#EDE9FE',
                          border: '1px solid #7C3AED',
                          color: 'var(--text-link)',
                        }}
                        title="Ngày học bù theo lịch nhà trường"
                      >
                        Học bù
                      </span>
                    )}
                  </div>

                  {day.isServing && (
                    <span
                      style={{
                        fontSize: 'var(--type-min)',
                        fontWeight: 700,
                        color: day.isCutoffPassed ? 'var(--text-secondary)' : 'var(--text-warning)',
                        background: day.isCutoffPassed ? 'transparent' : '#FEF3C7',
                        padding: day.isCutoffPassed ? '0' : '1px 6px',
                        borderRadius: 'var(--radius-full)',
                      }}
                    >
                      {day.cutoffTime}
                    </span>
                  )}
                </div>

                {/* Middle: Clean Status Badge */}
                <div style={{ margin: '4px 0' }}>
                  {!day.isServing ? (
                    <span style={{ fontSize: 'var(--type-min)', color: 'var(--text-secondary)', fontStyle: 'italic' }}>
                      Nghỉ
                    </span>
                  ) : isSelected ? (
                    <span
                      className="badge badge--violet"
                      style={{
                        fontSize: 'var(--type-min)',
                        border: '1.5px solid var(--color-fg)',
                        fontWeight: 800,
                        padding: '2px 8px',
                      }}
                    >
                      <Check size={11} /> Đã chọn
                    </span>
                  ) : day.isRegistered ? (
                    <span
                      className="badge badge--mint"
                      style={{
                        fontSize: 'var(--type-min)',
                        border: '1.5px solid var(--color-fg)',
                        fontWeight: 800,
                        padding: '2px 7px',
                      }}
                    >
                      ✓ Đã đăng ký
                    </span>
                  ) : isCancelled ? (
                    <span
                      className="badge badge--pink"
                      style={{
                        fontSize: 'var(--type-min)',
                        border: '1.5px solid var(--color-fg)',
                        fontWeight: 800,
                        padding: '2px 8px',
                      }}
                    >
                      {day.cancellationSource === 'Leave' || day.cancellationSource === 2
                        ? 'Đã hủy (Đơn nghỉ)'
                        : 'Đã hủy'}
                    </span>
                  ) : isBlockedByLeave ? (
                    <span
                      className="badge badge--amber"
                      style={{
                        fontSize: 'var(--type-min)',
                        border: '1.5px solid var(--color-fg)',
                        fontWeight: 800,
                        padding: '2px 8px',
                      }}
                    >
                      Nghỉ học (đã duyệt)
                    </span>
                  ) : day.isCutoffPassed ? (
                    <span
                      className="badge badge--muted"
                      style={{
                        fontSize: 'var(--type-min)',
                        fontWeight: 700,
                        padding: '2px 8px',
                      }}
                    >
                      Đã khóa
                    </span>
                  ) : (
                    <div
                      style={{
                        display: 'inline-flex',
                        alignItems: 'center',
                        gap: 4,
                        border: '1.5px dashed var(--color-accent)',
                        borderRadius: 'var(--radius-full)',
                        padding: '2px 8px',
                        fontSize: 'var(--type-min)',
                        fontWeight: 800,
                        color: 'var(--text-link)',
                        background: '#FAF5FF',
                      }}
                    >
                      + Đăng ký
                    </div>
                  )}

                  {/* Menu preview (single concise line with tooltip) */}
                  {day.isServing && cleanedRemarks && (
                    <div
                      style={{
                        margin: '4px 0 0',
                        fontSize: 'var(--type-min)',
                        color: 'var(--text-secondary)',
                        whiteSpace: 'nowrap',
                        overflow: 'hidden',
                        textOverflow: 'ellipsis',
                        lineHeight: 1.2,
                      }}
                      title={cleanedRemarks}
                    >
                      🍴 {cleanedRemarks.replace(/^Thực đơn:\s*/i, '').replace(/^Thực đơn Tân Lập A:\s*/i, '')}
                    </div>
                  )}
                </div>

                {/* Bottom row: Info link & Cancel pill */}
                <div
                  style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', gap: 4 }}
                  onClick={(e) => e.stopPropagation()}
                >
                  {day.isServing && (
                    <button
                      type="button"
                      onClick={() => setDetailDay(day)}
                      style={{
                        background: 'transparent',
                        border: 'none',
                        padding: 0,
                        fontSize: 'var(--type-min)',
                        color: 'var(--text-link)',
                        fontWeight: 800,
                        cursor: 'pointer',
                        display: 'inline-flex',
                        alignItems: 'center',
                        gap: 2,
                      }}
                      title="Xem thực đơn chi tiết"
                    >
                      <Info size={11} /> Chi tiết
                    </button>
                  )}

                  {canCancel && (
                    <div style={{ display: 'inline-flex', gap: 4 }}>
                      <button
                        type="button"
                        onClick={() => {
                          setCancelTargetDay(day);
                          setCancelReason('');
                        }}
                        style={{
                          background: '#FFE4E6',
                          border: '1.5px solid #F43F5E',
                          borderRadius: 'var(--radius-full)',
                          boxShadow: '1px 1px 0 0 var(--color-fg)',
                          padding: '2px 7px',
                          fontSize: 'var(--type-min)',
                          fontWeight: 800,
                          color: 'var(--text-error)',
                          cursor: 'pointer',
                        }}
                      >
                        Hủy
                      </button>
                    </div>
                  )}
                </div>
              </div>
            );
          })}
        </div>
          </div>
          </div>
        </div>

        {/* Mobile Day Card List (<= 640px) */}
        <div className="calendar-mobile-only">
          {schedule?.days.map((day) => {
            const dKey = toDateKey(day.date);
            const dayNum = Number(dKey.slice(8, 10));
            const monthNum = Number(dKey.slice(5, 7));
            const dowNames = ['CN', 'Thứ 2', 'Thứ 3', 'Thứ 4', 'Thứ 5', 'Thứ 6', 'Thứ 7'];
            const dowLabel = dowNames[new Date(`${dKey}T00:00:00`).getDay()] ?? '';
            const dateLabel = `${dowLabel}, ${String(dayNum).padStart(2, '0')}/${String(monthNum).padStart(2, '0')}`;

            const isSelected = selectedDates.includes(dKey);
            const isCancelled = !day.isRegistered && day.cancellationSource != null;
            const isBlockedByLeave = Boolean(day.hasApprovedLeave) && !day.isRegistered;
            const canSelectToRegister = day.isServing && !day.isCutoffPassed && !day.isRegistered && !isBlockedByLeave;
            const canCancel = day.isRegistered && !day.isCutoffPassed;
            const cleanedRemarks = cleanText(day.serviceRemarks);
            const menuSummary = cleanedRemarks
              .replace(/^Thực đơn:\s*/i, '')
              .replace(/^Thực đơn Tân Lập A:\s*/i, '');

            if (!day.isServing) {
              return (
                <div
                  key={`m-${dKey}`}
                  style={{
                    display: 'flex',
                    justifyContent: 'space-between',
                    alignItems: 'center',
                    gap: 8,
                    padding: '8px 12px',
                    borderRadius: 'var(--radius-sm)',
                    border: '1.5px solid #CBD5E1',
                    background: '#F8FAFC',
                  }}
                >
                  <span style={{ fontWeight: 700, fontSize: 'var(--type-helper)', color: 'var(--text-secondary)' }}>
                    {dateLabel}
                  </span>
                  <span style={{ fontSize: 'var(--type-helper)', color: 'var(--text-secondary)', fontStyle: 'italic' }}>
                    Nghỉ
                  </span>
                </div>
              );
            }

            let bg = '#FFFFFF';
            let borderColor = 'var(--color-fg)';
            let shadow = '2px 2px 0 0 var(--color-fg)';

            if (isSelected) {
              bg = '#EDE9FE';
              shadow = '3px 3px 0 0 var(--color-accent)';
            } else if (day.isRegistered) {
              bg = '#ECFDF5';
              shadow = '3px 3px 0 0 #10B981';
            } else if (isCancelled) {
              bg = '#FFF1F2';
              borderColor = 'var(--color-secondary)';
              shadow = '2px 2px 0 0 var(--color-secondary)';
            } else if (isBlockedByLeave) {
              bg = '#FFFBEB';
              borderColor = '#D97706';
              shadow = '2px 2px 0 0 #D97706';
            } else if (day.isCutoffPassed) {
              bg = '#F8FAFC';
              borderColor = '#CBD5E1';
              shadow = 'none';
            }

            return (
              <div
                key={`m-${dKey}`}
                onClick={() => toggleSelectDate(day)}
                style={{
                  padding: '12px 14px',
                  borderRadius: 'var(--radius-md)',
                  border: `2px solid ${borderColor}`,
                  background: bg,
                  boxShadow: shadow,
                  cursor: canSelectToRegister ? 'pointer' : 'default',
                  display: 'flex',
                  flexDirection: 'column',
                  gap: 8,
                }}
              >
                {/* Top Row: Date + Makeup + Cutoff + Status */}
                <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', flexWrap: 'wrap', gap: 6 }}>
                  <div style={{ display: 'inline-flex', alignItems: 'center', gap: 6, flexWrap: 'wrap' }}>
                    <span
                      style={{
                        fontWeight: 900,
                        fontSize: 'var(--type-body)',
                        fontFamily: 'var(--font-heading)',
                        color: 'var(--text-primary)',
                      }}
                    >
                      {dateLabel}
                    </span>
                    {day.isMakeupSchoolDay && (
                      <span
                        className="badge badge--violet"
                        style={{
                          fontSize: 'var(--type-min)',
                          fontWeight: 800,
                          padding: '1px 7px',
                          border: '1px solid #7C3AED',
                        }}
                      >
                        Học bù
                      </span>
                    )}
                    <span
                      style={{
                        fontSize: 'var(--type-min)',
                        fontWeight: 700,
                        color: day.isCutoffPassed ? 'var(--text-secondary)' : 'var(--text-warning)',
                        background: day.isCutoffPassed ? '#E2E8F0' : '#FEF3C7',
                        padding: '2px 7px',
                        borderRadius: 'var(--radius-full)',
                      }}
                    >
                      {day.cutoffTime}
                    </span>
                  </div>

                  <div>
                    {isSelected ? (
                      <span className="badge badge--violet" style={{ border: '1.5px solid var(--color-fg)', fontWeight: 800 }}>
                        <Check size={13} /> Đã chọn
                      </span>
                    ) : day.isRegistered ? (
                      <span className="badge badge--mint" style={{ border: '1.5px solid var(--color-fg)', fontWeight: 800 }}>
                        ✓ Đã đăng ký
                      </span>
                    ) : isCancelled ? (
                      <span className="badge badge--pink" style={{ border: '1.5px solid var(--color-fg)', fontWeight: 800 }}>
                        {day.cancellationSource === 'Leave' || day.cancellationSource === 2 ? 'Đã hủy (Đơn nghỉ)' : 'Đã hủy'}
                      </span>
                    ) : isBlockedByLeave ? (
                      <span className="badge badge--amber" style={{ border: '1.5px solid var(--color-fg)', fontWeight: 800 }}>
                        Nghỉ học (đã duyệt)
                      </span>
                    ) : day.isCutoffPassed ? (
                      <span className="badge badge--muted" style={{ fontWeight: 700 }}>
                        Đã khóa
                      </span>
                    ) : (
                      <span
                        className="badge"
                        style={{
                          border: '1.5px dashed var(--color-accent)',
                          color: 'var(--text-link)',
                          background: '#FAF5FF',
                          fontWeight: 800,
                        }}
                      >
                        + Đăng ký
                      </span>
                    )}
                  </div>
                </div>

                {/* Menu Preview */}
                {menuSummary && (
                  <div
                    style={{
                      fontSize: 'var(--type-helper)',
                      color: 'var(--text-secondary)',
                      lineHeight: 1.4,
                      overflowWrap: 'anywhere',
                    }}
                  >
                    🍴 {menuSummary}
                  </div>
                )}

                {/* Bottom Actions */}
                <div
                  style={{
                    display: 'flex',
                    justifyContent: 'space-between',
                    alignItems: 'center',
                    gap: 8,
                    paddingTop: 6,
                    borderTop: '1px dashed #CBD5E1',
                  }}
                  onClick={(e) => e.stopPropagation()}
                >
                  <button
                    type="button"
                    onClick={() => setDetailDay(day)}
                    style={{
                      background: '#F5F3FF',
                      border: '1.5px solid var(--color-accent)',
                      borderRadius: 'var(--radius-full)',
                      padding: '4px 12px',
                      minHeight: 32,
                      fontSize: 'var(--type-helper)',
                      color: 'var(--text-link)',
                      fontWeight: 800,
                      cursor: 'pointer',
                      display: 'inline-flex',
                      alignItems: 'center',
                      gap: 4,
                    }}
                  >
                    <Info size={14} /> Chi tiết
                  </button>

                  {canCancel && (
                    <button
                      type="button"
                      onClick={() => {
                        setCancelTargetDay(day);
                        setCancelReason('');
                      }}
                      style={{
                        background: '#FFE4E6',
                        border: '1.5px solid #F43F5E',
                        borderRadius: 'var(--radius-full)',
                        boxShadow: '1px 1px 0 0 var(--color-fg)',
                        padding: '4px 14px',
                        minHeight: 32,
                        fontSize: 'var(--type-helper)',
                        fontWeight: 800,
                        color: 'var(--text-error)',
                        cursor: 'pointer',
                      }}
                    >
                      Hủy suất
                    </button>
                  )}
                </div>
              </div>
            );
          })}
        </div>
      </div>

      {/* Detailed Registration & Cancellation History Table */}
      <div
        className="card"
        style={{
          border: '2px solid var(--color-fg)',
          boxShadow: '4px 4px 0 0 var(--color-fg)',
          borderRadius: 'var(--radius-lg)',
          background: '#FFFFFF',
          padding: '24px',
        }}
      >
        <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', marginBottom: 20 }}>
          <h3 style={{ margin: 0, fontFamily: 'var(--font-heading)', fontSize: 'var(--type-heading-2)', display: 'flex', alignItems: 'center', gap: 8 }}>
            <Soup size={20} color="var(--color-accent)" />
            Danh sách các ngày Đã đăng ký & Biến động trong tháng ({registeredOrCancelledDays.length} ngày)
          </h3>
        </div>

        {registeredOrCancelledDays.length === 0 ? (
          <div style={{ textAlign: 'center', padding: '36px 16px', color: 'var(--text-secondary)', background: '#FFFDF5', borderRadius: 'var(--radius-md)', border: '1.5px dashed var(--color-fg)' }}>
            Chưa có bản ghi đăng ký bán trú nào trong tháng {month}. Phụ huynh hãy tích chọn các ngày còn mở trên lịch để đăng ký cho con.
          </div>
        ) : (
          <>
            <div className="desktop-table-wrap" style={{ overflowX: 'auto' }}>
            <table style={{ width: '100%', borderCollapse: 'collapse', fontSize: 'var(--type-helper)' }}>
              <thead>
                <tr style={{ borderBottom: '2px solid var(--color-fg)', background: '#FFFDF5' }}>
                  <th style={{ padding: '12px 14px', textAlign: 'left', fontWeight: 800 }}>Ngày phục vụ</th>
                  <th style={{ padding: '12px 14px', textAlign: 'left', fontWeight: 800 }}>Thực đơn / Ghi chú ngày</th>
                  <th style={{ padding: '12px 14px', textAlign: 'center', fontWeight: 800 }}>Hạn chốt</th>
                  <th style={{ padding: '12px 14px', textAlign: 'center', fontWeight: 800 }}>Trạng thái</th>
                  <th style={{ padding: '12px 14px', textAlign: 'right', fontWeight: 800 }}>Thao tác</th>
                </tr>
              </thead>
              <tbody>
                {registeredOrCancelledDays.map((day) => {
                  const dKey = toDateKey(day.date);
                  const canCancel = day.isRegistered && !day.isCutoffPassed;
                  const cleanedRemarks = cleanText(day.serviceRemarks);
                  // The day's one menu (OVR-14); the service remark when no dish is set
                  let effectiveMenuText = cleanedRemarks || 'Thực đơn tiêu chuẩn nhà bếp';
                  if (day.dishes && day.dishes.length > 0) {
                    effectiveMenuText = day.dishes.map((dish) => dish.name).join(', ');
                  }

                  return (
                    <tr key={dKey} style={{ borderBottom: '1px solid var(--color-border)' }}>
                      <td style={{ padding: '14px', fontWeight: 800 }}>
                        {formatWeekdayDateDDMMYYYY(day.date)}
                      </td>
                      <td style={{ padding: '14px', color: 'var(--text-primary)', maxWidth: 360 }}>
                        <div style={{ fontWeight: 600 }}>{effectiveMenuText}</div>
                        {day.cancellationReason && (
                          <div style={{ fontSize: 'var(--type-helper)', color: 'var(--text-error)', marginTop: 4, fontWeight: 700 }}>
                            Lý do hủy: {day.cancellationReason}
                          </div>
                        )}
                      </td>
                      <td style={{ padding: '14px', textAlign: 'center', fontWeight: 700 }}>
                        {day.cutoffTime}
                      </td>
                      <td style={{ padding: '14px', textAlign: 'center' }}>
                        {day.isRegistered ? (
                          <span
                            className="badge badge--mint"
                            style={{
                              border: '1.5px solid var(--color-fg)',
                              fontWeight: 800,
                              padding: '3px 10px',
                            }}
                          >
                            ✓ Còn hiệu lực
                          </span>
                        ) : (
                          <span
                            className="badge badge--pink"
                            style={{
                              border: '1.5px solid var(--color-fg)',
                              fontWeight: 800,
                              padding: '3px 10px',
                              // A long source ("Phụ huynh hủy trực tiếp") wraps on a narrow phone instead of passing its edge
                              whiteSpace: 'normal',
                              maxWidth: '100%',
                            }}
                          >
                            {SOURCE_LABELS[String(day.cancellationSource)] ?? 'Đã hủy'}
                          </span>
                        )}
                      </td>
                      <td style={{ padding: '14px', textAlign: 'right' }}>
                        {canCancel ? (
                          <div style={{ display: 'inline-flex', gap: 8, justifyContent: 'flex-end' }}>
                            <button
                              type="button"
                              className="btn btn--sm"
                              onClick={() => {
                                setCancelTargetDay(day);
                                setCancelReason('');
                              }}
                              style={{
                                borderRadius: 'var(--radius-full)',
                                border: '1.5px solid #F43F5E',
                                boxShadow: '2px 2px 0 0 var(--color-fg)',
                                background: '#FFE4E6',
                                color: 'var(--text-error)',
                                fontWeight: 800,
                                fontSize: 'var(--type-helper)',
                                padding: '6px 14px',
                                cursor: 'pointer',
                                display: 'inline-flex',
                                alignItems: 'center',
                                gap: 6,
                              }}
                            >
                              <Trash2 size={13} /> Hủy đăng ký
                            </button>
                          </div>
                        ) : day.isRegistered ? (
                          <span style={{ fontSize: 'var(--type-helper)', color: 'var(--text-secondary)', fontWeight: 600 }}>
                            Đã qua hạn {day.cutoffTime}
                          </span>
                        ) : !day.isCutoffPassed && day.isServing && !day.hasApprovedLeave ? (
                          <button
                            type="button"
                            className="btn btn--primary btn--sm"
                            onClick={() => openRegisterModal([dKey])}
                            style={{
                              borderRadius: 'var(--radius-full)',
                              border: '1.5px solid var(--color-fg)',
                              boxShadow: '2px 2px 0 0 var(--color-fg)',
                              fontWeight: 800,
                              padding: '6px 14px',
                              cursor: 'pointer',
                            }}
                          >
                            Đăng ký lại
                          </button>
                        ) : day.hasApprovedLeave ? (
                          <span style={{ fontSize: 'var(--type-helper)', color: 'var(--text-warning)', fontWeight: 700 }}>
                            Đang có đơn nghỉ đã duyệt
                          </span>
                        ) : (
                          <span style={{ fontSize: 'var(--type-helper)', color: 'var(--text-secondary)' }}>—</span>
                        )}
                      </td>
                    </tr>
                  );
                })}
              </tbody>
            </table>
          </div>

          <div className="mobile-card-list">
            {registeredOrCancelledDays.map((day) => {
              const dKey = toDateKey(day.date);
              const canCancel = day.isRegistered && !day.isCutoffPassed;
              const cleanedRemarks = cleanText(day.serviceRemarks);

              return (
                <div key={`m-${dKey}`} className="mobile-item-card">
                  <div className="mobile-item-card__head">
                    <div>
                      <strong style={{ fontSize: 'var(--type-helper)', color: 'var(--text-primary)' }}>
                        {formatWeekdayDateDDMMYYYY(day.date)}
                      </strong>
                      <div className="mobile-item-card__meta" style={{ marginTop: 4 }}>
                        <span>Hạn chốt: <strong>{day.cutoffTime}</strong></span>
                      </div>
                    </div>
                    {day.isRegistered ? (
                      <span className="badge badge--mint" style={{ border: '1.5px solid var(--color-fg)', fontWeight: 800 }}>
                        ✓ Còn hiệu lực
                      </span>
                    ) : (
                      <span
                        className="badge badge--pink"
                        style={{ border: '1.5px solid var(--color-fg)', fontWeight: 800, whiteSpace: 'normal', maxWidth: '100%' }}
                      >
                        {SOURCE_LABELS[String(day.cancellationSource)] ?? 'Đã hủy'}
                      </span>
                    )}
                  </div>

                  <div style={{ fontSize: 'var(--type-helper)', color: 'var(--text-primary)' }}>
                    <div>{cleanedRemarks || 'Thực đơn tiêu chuẩn nhà bếp'}</div>
                    {day.cancellationReason && (
                      <div style={{ color: 'var(--text-error)', marginTop: 4, fontWeight: 700 }}>
                        Lý do hủy: {day.cancellationReason}
                      </div>
                    )}
                  </div>

                  <div className="mobile-item-card__foot">
                    {canCancel ? (
                      <div style={{ display: 'flex', gap: 8, flexDirection: 'column', width: '100%' }}>
                        <button
                          type="button"
                          className="btn btn--sm"
                          onClick={() => {
                            setCancelTargetDay(day);
                            setCancelReason('');
                          }}
                          style={{
                            width: '100%',
                            border: '1.5px solid #F43F5E',
                            boxShadow: '2px 2px 0 0 var(--color-fg)',
                            background: '#FFE4E6',
                            color: 'var(--text-error)',
                            fontWeight: 800,
                            fontSize: 'var(--type-helper)',
                          }}
                        >
                          <Trash2 size={13} /> Hủy đăng ký
                        </button>
                      </div>
                    ) : day.isRegistered ? (
                      <span style={{ fontSize: 'var(--type-helper)', color: 'var(--text-secondary)', fontWeight: 600 }}>
                        Đã qua hạn {day.cutoffTime}
                      </span>
                    ) : !day.isCutoffPassed && day.isServing && !day.hasApprovedLeave ? (
                      <button
                        type="button"
                        className="btn btn--primary btn--sm btn--full"
                        onClick={() => openRegisterModal([dKey])}
                      >
                        Đăng ký lại
                      </button>
                    ) : day.hasApprovedLeave ? (
                      <span style={{ fontSize: 'var(--type-helper)', color: 'var(--text-warning)', fontWeight: 700 }}>
                        Đang có đơn nghỉ đã duyệt
                      </span>
                    ) : (
                      <span style={{ fontSize: 'var(--type-helper)', color: 'var(--text-secondary)' }}>—</span>
                    )}
                  </div>
                </div>
              );
            })}
          </div>
          </>
        )}
      </div>

      {/* MODAL UC-30: Xác nhận Đăng ký suất ăn bán trú */}
      <GeometricModal
        open={showRegisterModal}
        onClose={() => setShowRegisterModal(false)}
        title="Xác nhận Đăng ký Bán trú"
        badgeText="Đăng ký suất ăn"
        badgeColor="mint"
        icon={<UtensilsCrossed size={22} color="var(--color-fg)" />}
        iconBg="var(--color-quaternary)"
        maxWidth="md"
      >
        <div>
          <p style={{ marginTop: 0, fontSize: 'var(--type-body)', color: 'var(--text-secondary)' }}>
            {SYSTEM_MESSAGES.MSG45.content} Đăng ký suất ăn bán trú cho <strong>{selectedDates.length} ngày đã chọn</strong> của học sinh{' '}
            <strong>{schedule?.studentName}</strong>:
          </p>

          <div
            className="card"
            style={{
              background: '#FFFDF5',
              border: '2px solid var(--color-fg)',
              boxShadow: '2px 2px 0 0 var(--color-fg)',
              borderRadius: 'var(--radius-md)',
              padding: '12px 14px',
              marginBottom: 16,
              maxHeight: 130,
              overflowY: 'auto',
              display: 'flex',
              flexWrap: 'wrap',
              gap: 8,
            }}
          >
            {selectedDates.map((d) => (
              <span
                key={d}
                className="badge badge--violet"
                style={{
                  border: '1.5px solid var(--color-fg)',
                  fontWeight: 800,
                }}
              >
                {formatDateDDMMYYYY(d)}
              </span>
            ))}
          </div>

          <div
            style={{
              marginBottom: 18,
              padding: '10px 14px',
              borderRadius: 'var(--radius-md)',
              border: '1.5px solid var(--color-fg)',
              background: '#ECFDF5',
              fontSize: 'var(--type-helper)',
              lineHeight: 1.5,
              color: 'var(--text-primary)',
            }}
          >
            <strong>Lưu ý mốc thay đổi suất ăn:</strong> Mốc <strong>{LUNCH_CUTOFF_LABEL}</strong> là hạn cuối để hủy suất ăn
            ngày hôm đó. Nhà trường phục vụ một suất ăn chung cho tất cả học sinh: nếu con không ăn được thực đơn của ngày,
            vui lòng hủy suất trước giờ chốt hoặc chuẩn bị suất ăn mang từ nhà, và báo giáo viên chủ nhiệm hoặc văn phòng
            nhà trường nếu con bị dị ứng.
          </div>

          <div style={{ display: 'flex', justifyContent: 'flex-end', gap: 10 }}>
            <button
              type="button"
              className="btn btn--secondary"
              onClick={() => setShowRegisterModal(false)}
              disabled={submittingRegister}
              style={{
                borderRadius: 'var(--radius-full)',
                border: '2px solid var(--color-fg)',
                boxShadow: '2px 2px 0 0 var(--color-fg)',
                fontWeight: 700,
                padding: '10px 20px',
              }}
            >
              Đóng
            </button>
            <button
              type="button"
              className="btn btn--primary"
              onClick={handleConfirmRegister}
              disabled={submittingRegister}
              style={{
                borderRadius: 'var(--radius-full)',
                border: '2px solid var(--color-fg)',
                boxShadow: '4px 4px 0 0 var(--color-fg)',
                fontWeight: 800,
                padding: '10px 24px',
                background: 'var(--color-accent)',
                color: 'var(--text-inverse)',
                display: 'inline-flex',
                alignItems: 'center',
                gap: 8,
              }}
            >
              <CheckCircle2 size={16} />
              {submittingRegister ? 'Đang xử lý...' : `Xác nhận đăng ký (${selectedDates.length} ngày)`}
            </button>
          </div>
        </div>
      </GeometricModal>

      {/* MODAL UC-31: Xác nhận Hủy suất ăn trực tiếp */}
      <GeometricModal
        open={Boolean(cancelTargetDay)}
        onClose={() => setCancelTargetDay(null)}
        title="Hủy đăng ký suất ăn bán trú"
        badgeText={`Trước giờ chốt ${cancelTargetDay?.cutoffTime ?? LUNCH_CUTOFF_LABEL}`}
        badgeColor="pink"
        icon={<ShieldAlert size={22} color="#FFFFFF" />}
        iconBg="var(--color-secondary)"
        maxWidth="md"
      >
        {cancelTargetDay && (
          <div>
            <p style={{ marginTop: 0, fontSize: 'var(--type-helper)', color: 'var(--text-primary)' }}>
              {SYSTEM_MESSAGES.MSG45.content} Bạn đang yêu cầu hủy suất ăn ngày{' '}
              <strong>{formatDateDDMMYYYY(cancelTargetDay.date)}</strong> của bé{' '}
              <strong>{schedule?.studentName}</strong>.
            </p>

            <div className="field" style={{ marginBottom: 20 }}>
              <label className="label" htmlFor="cancel-lunch-reason" style={{ fontWeight: 800, letterSpacing: '0.04em' }}>
                LÝ DO HỦY SUẤT ĂN (TÙY CHỌN, TỐI ĐA 300 KÝ TỰ)
              </label>
              <input
                id="cancel-lunch-reason"
                type="text"
                className="input"
                maxLength={300}
                placeholder="VD: Gia đình đón bé về ăn trưa tại nhà..."
                value={cancelReason}
                onChange={(e) => setCancelReason(e.target.value)}
                style={{
                  borderRadius: 'var(--radius-full)',
                  border: '2px solid var(--color-fg)',
                  fontWeight: 700,
                  padding: '8px 16px',
                }}
              />
            </div>

            <div style={{ display: 'flex', justifyContent: 'flex-end', gap: 10 }}>
              <button
                type="button"
                className="btn btn--secondary"
                onClick={() => setCancelTargetDay(null)}
                disabled={submittingCancel}
                style={{
                  borderRadius: 'var(--radius-full)',
                  border: '2px solid var(--color-fg)',
                  boxShadow: '2px 2px 0 0 var(--color-fg)',
                  fontWeight: 700,
                  padding: '10px 20px',
                }}
              >
                Giữ lại suất ăn
              </button>
              <button
                type="button"
                className="btn btn--primary"
                style={{
                  borderRadius: 'var(--radius-full)',
                  border: '2px solid var(--color-fg)',
                  boxShadow: '4px 4px 0 0 var(--color-fg)',
                  fontWeight: 800,
                  padding: '10px 24px',
                  background: '#E11D48',
                  color: 'var(--text-inverse)',
                  display: 'inline-flex',
                  alignItems: 'center',
                  gap: 8,
                }}
                onClick={handleConfirmCancel}
                disabled={submittingCancel}
              >
                <Trash2 size={16} />
                {submittingCancel ? 'Đang hủy...' : 'Xác nhận hủy suất ăn'}
              </button>
            </div>
          </div>
        )}
      </GeometricModal>

      {/* MODAL Chi tiết Ngày phục vụ & Thực đơn */}
      <GeometricModal
        open={Boolean(detailDay)}
        onClose={() => setDetailDay(null)}
        title={`Thông tin Bán trú ngày ${detailDay ? formatDateDDMMYYYY(detailDay.date) : ''}`}
        badgeText="Chi tiết ngày phục vụ"
        badgeColor="amber"
        icon={<Soup size={22} color="var(--color-fg)" />}
        iconBg="var(--color-tertiary)"
        maxWidth="sm"
      >
        {detailDay && (
          <div>
            <div
              className="card"
              style={{
                background: '#FFFDF5',
                border: '2px solid var(--color-fg)',
                boxShadow: '3px 3px 0 0 var(--color-fg)',
                borderRadius: 'var(--radius-md)',
                padding: '16px 18px',
                marginBottom: 16,
              }}
            >
              <div style={{ marginBottom: 10, display: 'flex', justifyContent: 'space-between', alignItems: 'center' }}>
                <span className="label" style={{ fontWeight: 800 }}>Trạng thái phục vụ:</span>{' '}
                <span
                  className={detailDay.isServing ? 'badge badge--mint' : 'badge badge--pink'}
                  style={{ border: '1.5px solid var(--color-fg)', fontWeight: 800 }}
                >
                  {detailDay.isServing ? 'Có phục vụ bán trú' : 'Không phục vụ'}
                </span>
              </div>
              <div style={{ marginBottom: 10, display: 'flex', justifyContent: 'space-between', alignItems: 'center' }}>
                <span className="label" style={{ fontWeight: 800 }}>Hạn chốt ngày:</span>{' '}
                <strong style={{ color: 'var(--text-warning)' }}>{detailDay.cutoffTime} sáng</strong>
              </div>
              <div style={{ borderTop: '1px solid var(--color-border)', paddingTop: 10, marginTop: 10 }}>
                <span className="label" style={{ fontWeight: 800, marginBottom: 6, display: 'block' }}>Thực đơn dinh dưỡng:</span>
                {detailDay.dishes && detailDay.dishes.length > 0 ? (
                  <p style={{ margin: '4px 0 0', fontSize: 'var(--type-body)', color: 'var(--text-primary)', lineHeight: 1.5 }}>
                    {detailDay.dishes.map((dish) => dish.name).join(', ')}
                  </p>
                ) : (
                  <p style={{ margin: '4px 0 0', fontWeight: 700, fontSize: 'var(--type-body)', color: 'var(--text-primary)', lineHeight: 1.5 }}>
                    🍴 {cleanText(detailDay.serviceRemarks) || 'Thực đơn tiêu chuẩn theo tuần của nhà bếp.'}
                  </p>
                )}
              </div>
            </div>

            <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', gap: 10 }}>
              {detailDay.isRegistered && !detailDay.isCutoffPassed ? (
                <button
                  type="button"
                  className="btn"
                  onClick={() => {
                    const target = detailDay;
                    setDetailDay(null);
                    setCancelTargetDay(target);
                    setCancelReason('');
                  }}
                  style={{
                    borderRadius: 'var(--radius-full)',
                    border: '2px solid #E11D48',
                    background: '#FFF1F2',
                    color: 'var(--text-error)',
                    fontWeight: 800,
                    padding: '8px 16px',
                    display: 'inline-flex',
                    alignItems: 'center',
                    gap: 6,
                    cursor: 'pointer',
                  }}
                >
                  <Trash2 size={14} /> Hủy suất ăn
                </button>
              ) : (
                <span />
              )}
              <button
                type="button"
                className="btn btn--secondary"
                onClick={() => setDetailDay(null)}
                style={{
                  borderRadius: 'var(--radius-full)',
                  border: '2px solid var(--color-fg)',
                  boxShadow: '2px 2px 0 0 var(--color-fg)',
                  fontWeight: 700,
                  padding: '8px 20px',
                }}
              >
                Đóng
              </button>
            </div>
          </div>
        )}
      </GeometricModal>
    </div>
  );
}
