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
  const { children, activeChild, activeChildId, selectChild } = useParentChild();
  const [params, setParams] = useSearchParams();
  const defaultMonth = toIsoDate(schoolNow()).slice(0, 7);
  const [month, setMonth] = useState<string>(() => {
    const qMonth = params.get('month');
    return qMonth && /^\d{4}-(0[1-9]|1[0-2])$/.test(qMonth) ? qMonth : defaultMonth;
  });
  const studentId = activeChildId || children[0]?.studentId || 1;
  const [data, setData] = useState<StudentAttendanceHistory | null>(null);

  // Read any legacy notification query params once, then keep the URL clean
  useEffect(() => {
    if (params.toString().length === 0) return;
    const qStudentId = Number(params.get('studentId'));
    const qMonth = params.get('month');
    if (qMonth && /^\d{4}-(0[1-9]|1[0-2])$/.test(qMonth) && qMonth !== month) {
      setMonth(qMonth);
    }
    if (qStudentId > 0 && children.some((c) => c.studentId === qStudentId) && qStudentId !== activeChildId) {
      selectChild(qStudentId);
    }
    setParams({}, { replace: true });
  }, [activeChildId, children, month, params, selectChild, setParams]);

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
            onChange={(e) => {
              const next = e.target.value;
              if (next && /^\d{4}-(0[1-9]|1[0-2])$/.test(next)) setMonth(next);
            }}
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
