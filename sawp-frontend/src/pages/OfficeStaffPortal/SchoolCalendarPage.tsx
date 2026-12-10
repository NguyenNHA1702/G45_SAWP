import { useCallback, useEffect, useState } from 'react';
import { CalendarDays, Save } from 'lucide-react';
import toast from 'react-hot-toast';
import { adminApi } from '../../services/implementations/adminApi';
import { classApi } from '../../services/implementations/classApi';
import { asApiError } from '../../utils/apiError';
import type { SchoolCalendarDayDto } from '../../types/admin.types';
import type { SchoolYearDto } from '../../types/class.types';
import { getSystemMessage } from '../../constants/messages';
import { DateInput } from '../../components/common/DateInput';
import { CustomSelect } from '../../components/common/CustomSelect';
import { formatDateDDMMYYYY, todayIso } from '../../utils/date';

/** The most days one save may change. */
const MAX_DAYS_PER_SAVE = 90;

/** Milliseconds in one day, to count the days of a range. */
const MS_PER_DAY = 86_400_000;

/** The number of days from start to end, both included; 0 when a date is missing or the range is reversed. */
function countRangeDays(startDate: string, endDate: string): number {
  const start = new Date(`${startDate}T00:00:00Z`);
  const end = new Date(`${endDate}T00:00:00Z`);
  if (Number.isNaN(start.getTime()) || Number.isNaN(end.getTime()) || end < start) {
    return 0;
  }
  return Math.round((end.getTime() - start.getTime()) / MS_PER_DAY) + 1;
}

/**
 * UC-20 School calendar (Office Staff, OVR-19): the school days, holidays and make-up school days of a school year.
 * The System Administrator runs no school operations, so this page left System Configuration.
 */
export default function SchoolCalendarPage() {
  const [month, setMonth] = useState<string>(() => todayIso().slice(0, 7));
  const [schoolYears, setSchoolYears] = useState<SchoolYearDto[]>([]);
  const [selectedSchoolYearId, setSelectedSchoolYearId] = useState<number | undefined>(undefined);
  const [calendarDays, setCalendarDays] = useState<SchoolCalendarDayDto[]>([]);
  const [startDate, setStartDate] = useState<string>(() => todayIso());
  const [endDate, setEndDate] = useState<string>(() => todayIso());
  const [isSchoolDay, setIsSchoolDay] = useState<boolean>(true);
  const [note, setNote] = useState<string>('');
  const [saving, setSaving] = useState(false);
  const [loading, setLoading] = useState(false);

  // The active school year is selected first
  useEffect(() => {
    let cancelled = false;
    classApi
      .getSchoolYears()
      .then((res) => {
        if (cancelled || !res.success || !res.data) return;
        setSchoolYears(res.data);
        let activeYear = res.data.find((y) => y.isActive);
        if (!activeYear) {
          activeYear = res.data[0];
        }
        if (activeYear) {
          const activeYearId = activeYear.id;
          setSelectedSchoolYearId((previous) => previous ?? activeYearId);
        }
      })
      .catch(() => {
        // Without a school year the API uses the active one
      });
    return () => {
      cancelled = true;
    };
  }, []);

  const loadDays = useCallback(async () => {
    setLoading(true);
    try {
      const res = await adminApi.getCalendarDays(month, selectedSchoolYearId);
      if (res.success && res.data) {
        setCalendarDays(res.data);
      }
    } catch {
      toast.error(getSystemMessage('MSG50')?.content || 'Không thể tải dữ liệu lịch năm học.');
    } finally {
      setLoading(false);
    }
  }, [month, selectedSchoolYearId]);

  useEffect(() => {
    void loadDays();
  }, [loadDays]);

  const handleSave = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!startDate || !endDate) {
      toast.error('Vui lòng chọn đầy đủ Từ ngày và Đến ngày.');
      return;
    }
    if (endDate < startDate) {
      toast.error('Đến ngày phải lớn hơn hoặc bằng Từ ngày.');
      return;
    }
    const totalDays = countRangeDays(startDate, endDate);
    if (totalDays > MAX_DAYS_PER_SAVE) {
      toast.error(`Chỉ hỗ trợ cập nhật tối đa ${MAX_DAYS_PER_SAVE} ngày mỗi lần.`);
      return;
    }

    setSaving(true);
    try {
      const res = await adminApi.upsertCalendarRange({
        schoolYearId: selectedSchoolYearId,
        startDate,
        endDate,
        isSchoolDay,
        note: note || undefined,
      });
      if (res.success) {
        if (totalDays === 1) {
          toast.success(getSystemMessage('MSG44')?.content || 'Đã lưu cấu hình.');
        } else {
          toast.success(`Đã cập nhật lịch cho ${totalDays} ngày.`);
        }
        void loadDays();
      } else {
        toast.error(res.errors?.[0] || res.message || 'Lỗi khi lưu lịch ngày học.');
      }
    } catch (err) {
      const apiErr = asApiError(err);
      toast.error(apiErr.errors?.[0] || apiErr.message || 'Lỗi khi lưu lịch ngày học.');
    } finally {
      setSaving(false);
    }
  };

  /** A click on a row fills the form with that day, to change it. */
  const editDay = (day: SchoolCalendarDayDto) => {
    const dateOnly = day.date.slice(0, 10);
    setStartDate(dateOnly);
    setEndDate(dateOnly);
    setIsSchoolDay(day.isSchoolDay);
    setNote(day.note || '');
  };

  return (
    <div style={{ display: 'flex', flexDirection: 'column', gap: 20 }}>
      <div className="card" style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', flexWrap: 'wrap', gap: 12 }}>
        <div style={{ minWidth: 0, flex: '1 1 320px' }}>
          <span className="badge badge--amber" style={{ marginBottom: 8 }}>
            <CalendarDays size={13} /> Lịch năm học
          </span>
          <h1 style={{ margin: '4px 0 4px' }}>Lịch năm học &amp; Học bù</h1>
          <p style={{ margin: 0, color: 'var(--text-secondary)', fontSize: 'var(--type-helper)' }}>
            Thiết lập ngày học, ngày nghỉ lễ và ngày học bù của năm học.
          </p>
        </div>
        <div style={{ display: 'flex', gap: 8, alignItems: 'center', flexShrink: 0 }}>
          <label htmlFor="school-calendar-month" style={{ fontSize: 'var(--type-label)', fontWeight: 700, whiteSpace: 'nowrap', color: 'var(--text-primary)' }}>Tháng:</label>
          <input id="school-calendar-month" type="month" className="input" style={{ minWidth: 160 }} value={month} onChange={(e) => setMonth(e.target.value)} />
        </div>
      </div>

      <div className="responsive-split">
        <form onSubmit={handleSave} className="card" style={{ display: 'flex', flexDirection: 'column', gap: 12 }}>
          <h3 style={{ margin: 0 }}>Cập nhật lịch ngày học / nghỉ</h3>
          {schoolYears.length > 0 && (
            <label style={{ fontSize: 'var(--type-helper)', fontWeight: 700 }}>
              Năm học
              <CustomSelect
                className="input"
                style={{ width: '100%', marginTop: 4 }}
                value={selectedSchoolYearId ?? ''}
                onChange={(e) => setSelectedSchoolYearId(e.target.value ? Number(e.target.value) : undefined)}
              >
                {schoolYears.map((year) => (
                  <option key={year.id} value={year.id}>
                    {year.yearName}
                    {year.isActive ? ' (Đang hoạt động)' : ''}
                  </option>
                ))}
              </CustomSelect>
            </label>
          )}
          <div style={{ display: 'grid', gridTemplateColumns: 'repeat(auto-fit, minmax(140px, 1fr))', gap: 10 }}>
            <label style={{ fontSize: 'var(--type-helper)', fontWeight: 700 }}>
              Từ ngày
              <DateInput
                style={{ width: '100%', marginTop: 4 }}
                value={startDate}
                ariaLabel="Từ ngày"
                onChange={(value) => {
                  setStartDate(value);
                  if (endDate < value) {
                    setEndDate(value);
                  }
                }}
              />
            </label>
            <label style={{ fontSize: 'var(--type-helper)', fontWeight: 700 }}>
              Đến ngày
              <DateInput style={{ width: '100%', marginTop: 4 }} min={startDate} value={endDate} ariaLabel="Đến ngày" onChange={setEndDate} />
            </label>
          </div>
          {startDate && endDate && endDate >= startDate && (
            <div style={{ fontSize: 'var(--type-helper)', color: 'var(--text-secondary)', fontWeight: 600 }}>
              Áp dụng cho {countRangeDays(startDate, endDate)} ngày
            </div>
          )}
          <label style={{ display: 'flex', alignItems: 'center', gap: 8, fontSize: 'var(--type-helper)', fontWeight: 700, cursor: 'pointer' }}>
            <input type="checkbox" checked={isSchoolDay} onChange={(e) => setIsSchoolDay(e.target.checked)} />
            Là ngày học chính thức (bỏ tích = ngày nghỉ)
          </label>
          <label style={{ fontSize: 'var(--type-helper)', fontWeight: 700 }}>
            Ghi chú
            <input className="input" style={{ width: '100%', marginTop: 4 }} placeholder="VD: Nghỉ lễ Quốc khánh..." value={note} onChange={(e) => setNote(e.target.value)} />
          </label>
          <button type="submit" className="btn btn--primary btn--sm" disabled={saving}>
            <Save size={15} /> {saving ? 'Đang lưu...' : 'Lưu lịch'}
          </button>
        </form>

        <div className="card table-scroll-cue" style={{ padding: 0 }}>
          {loading ? (
            <div style={{ padding: 30, textAlign: 'center' }}>Đang tải lịch năm học...</div>
          ) : calendarDays.length === 0 ? (
            <div style={{ padding: 30, textAlign: 'center', fontWeight: 700 }}>
              {getSystemMessage('MSG43')?.content || 'Không có dữ liệu phù hợp để hiển thị.'}
            </div>
          ) : (
            <table className="roster-table" style={{ width: '100%', minWidth: 460, borderCollapse: 'collapse', fontSize: 'var(--type-helper)' }}>
              <thead>
                <tr style={{ background: 'var(--color-muted)', borderBottom: 'var(--border-subtle)' }}>
                  <th style={{ padding: '10px 14px', textAlign: 'left', fontWeight: 800 }}>Ngày</th>
                  <th style={{ padding: '10px 14px', textAlign: 'center', fontWeight: 800 }}>Trạng thái</th>
                  <th style={{ padding: '10px 14px', textAlign: 'left', fontWeight: 800 }}>Ghi chú</th>
                </tr>
              </thead>
              <tbody>
                {calendarDays.map((day) => (
                  <tr key={day.id} style={{ borderBottom: '1px solid var(--color-border)', cursor: 'pointer' }} onClick={() => editDay(day)}>
                    <td style={{ padding: '10px 14px', fontWeight: 700 }}>{formatDateDDMMYYYY(day.date)}</td>
                    <td style={{ padding: '10px 14px', textAlign: 'center' }}>
                      <span className={day.isSchoolDay ? 'badge badge--mint' : 'badge badge--pink'}>
                        {day.isSchoolDay ? 'Ngày học' : 'Ngày nghỉ'}
                      </span>
                    </td>
                    <td style={{ padding: '10px 14px' }}>{day.note || '—'}</td>
                  </tr>
                ))}
              </tbody>
            </table>
          )}
        </div>
      </div>
    </div>
  );
}
