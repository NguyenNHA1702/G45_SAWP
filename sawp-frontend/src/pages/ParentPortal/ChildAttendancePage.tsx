import { useEffect, useState } from 'react';
import { useSearchParams } from 'react-router';
import toast from 'react-hot-toast';
import { attendanceApi } from '../../services/implementations/attendanceApi';
import { asApiError } from '../../utils/apiError';
import { monthRange, schoolNow, toIsoDate } from '../../utils/date';
import type { StudentAttendanceHistory } from '../../types/attendance.types';
import { useParentChild } from '../../contexts/ParentChildContext';
import { StudentAttendanceDetailView } from '../../components/attendance/StudentAttendanceDetailView';
import { PhoneContact } from '../../components/common/PhoneContact';

export default function ChildAttendancePage() {
  const { activeChild, activeChildId } = useParentChild();
  const [params, setParams] = useSearchParams();
  const queryStudentId = Number(params.get('studentId'));
  const studentId = activeChildId || queryStudentId || 1;
  const month = params.get('month') ?? toIsoDate(schoolNow()).slice(0, 7);
  const [data, setData] = useState<StudentAttendanceHistory | null>(null);

  // Đồng bộ studentId vào URL nếu đổi con trên Header
  useEffect(() => {
    if (activeChildId && activeChildId !== queryStudentId) {
      setParams({ studentId: String(activeChildId), month });
    }
  }, [activeChildId, month, queryStudentId, setParams]);

  useEffect(() => {
    if (!studentId) return;
    const [y, m] = month.split('-').map(Number);
    const { from, to } = monthRange(y, m);
    attendanceApi
      .getStudentHistory(studentId, from, to)
      .then(setData)
      .catch((e: unknown) => toast.error(asApiError(e).message));
  }, [studentId, month]);

  return (
    <div className="container">
      <div className="page-header" style={{ marginBottom: 20 }}>
        <h1>Chuyên cần của con</h1>
        {data && (
          <p style={{ color: 'var(--text-secondary)', marginTop: 4, fontSize: 'var(--type-body)' }}>
            Học sinh: <strong style={{ color: 'var(--text-primary)' }}>{data.fullName}</strong> — Lớp: <strong style={{ color: 'var(--text-primary)' }}>{data.className}</strong>
            {activeChild?.homeroomTeacherName && (
              <>
                {' '}— GVCN: <strong style={{ color: 'var(--text-primary)' }}>{activeChild.homeroomTeacherName}</strong>
                {activeChild.homeroomTeacherPhone && (
                  <span style={{ marginLeft: 8 }}>
                    <PhoneContact
                      phone={activeChild.homeroomTeacherPhone}
                      ownerLabel={`giáo viên chủ nhiệm ${activeChild.homeroomTeacherName}`}
                      compact
                    />
                  </span>
                )}
              </>
            )}
          </p>
        )}
      </div>

      <div className="toolbar" style={{ marginBottom: 20 }}>
        <div className="field">
          <label className="label" htmlFor="month">
            Chọn Tháng
          </label>
          <input
            id="month"
            type="month"
            className="input"
            value={month}
            onChange={(e) => setParams({ studentId: String(studentId ?? ''), month: e.target.value })}
          />
        </div>
      </div>

      {data && (
        <StudentAttendanceDetailView
          data={data}
          month={month}
          teacherName={activeChild?.homeroomTeacherName}
          teacherPhone={activeChild?.homeroomTeacherPhone}
        />
      )}
    </div>
  );
}
