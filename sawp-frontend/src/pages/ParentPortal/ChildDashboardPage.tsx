import { useEffect, useState } from 'react';
import { Link, useNavigate } from 'react-router';
import {
  CalendarCheck2,
  Clock,
  FileText,
  GraduationCap,
  HeartHandshake,
  RefreshCw,
  Sparkles,
  UtensilsCrossed,
} from 'lucide-react';
import toast from 'react-hot-toast';
import { guardianApi } from '../../services/implementations/guardianApi';
import { StudentDetailModal } from '../../components/students/StudentDetailModal';
import { PhoneContact } from '../../components/common/PhoneContact';
import { SYSTEM_MESSAGES, getSystemMessage } from '../../constants/messages';
import { asApiError } from '../../utils/apiError';
import { formatRelationship } from '../../utils/formatters';
import { formatDDMMYYYY } from '../../utils/date';
import { useParentChild } from '../../contexts/ParentChildContext';
import type { LinkedChildSummaryDto } from '../../types/guardian.types';

export default function ChildDashboardPage() {
  const navigate = useNavigate();
  const { selectChild } = useParentChild();
  const [children, setChildren] = useState<LinkedChildSummaryDto[]>([]);
  const [loading, setLoading] = useState(false);
  const [historyStudentId, setHistoryStudentId] = useState<number | null>(null);

  useEffect(() => {
    loadMyChildren();
  }, []);

  const loadMyChildren = async () => {
    setLoading(true);
    try {
      const res = await guardianApi.getMyChildren();
      if (res.success && res.data) {
        setChildren(res.data);
      } else {
        toast.error((res.code && getSystemMessage(res.code)?.content) || res.message || SYSTEM_MESSAGES.MSG50.content);
      }
    } catch (err) {
      toast.error(asApiError(err).message);
    } finally {
      setLoading(false);
    }
  };

  return (
    <div className="container pop-in">
      {/* Decorative Memphis shapes */}
      <span className="decor decor--circle" style={{ top: -20, right: 30 }} aria-hidden="true" />
      <span className="decor decor--triangle" style={{ bottom: 30, left: 10 }} aria-hidden="true" />

      {/* Page Header */}
      <header className="page-header" style={{ marginBottom: 24 }}>
        <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'flex-start', flexWrap: 'wrap', gap: 16 }}>
          <div>
            <span className="badge badge--pink" style={{ marginBottom: 8 }}>
              <Sparkles size={14} /> Cổng Phụ Huynh
            </span>
            <h1 style={{ margin: '4px 0 8px' }}>
              Thông tin <span className="squiggle">các con</span>
            </h1>
            <p style={{ color: 'var(--text-secondary)', margin: 0 }}>
              Theo dõi kết quả xếp lớp, thông tin giáo viên chủ nhiệm và chuyên cần bán trú của con bạn.
            </p>
          </div>
        </div>
      </header>

      {/* List of Linked Children */}
      {loading ? (
        <div className="card" style={{ textAlign: 'center', padding: 48 }}>
          <RefreshCw size={32} className="spin" color="var(--color-accent)" style={{ margin: '0 auto 12px' }} />
          <div style={{ fontWeight: 700 }}>Đang tải thông tin...</div>
        </div>
      ) : children.length === 0 ? (
        <div className="card empty-state" style={{ textAlign: 'center', padding: 48 }}>
          <HeartHandshake size={48} color="var(--color-muted-fg)" style={{ margin: '0 auto 12px' }} />
          <h3>Bạn chưa liên kết với hồ sơ học sinh nào</h3>
          <p style={{ color: 'var(--text-secondary)', maxWidth: 460, margin: '0 auto' }}>
            Chưa có học sinh nào được liên kết với tài khoản này. Vui lòng liên hệ Phòng Giáo vụ của nhà trường để được liên kết hồ sơ của con.
          </p>
        </div>
      ) : (
        <div
          style={{
            display: 'grid',
            gridTemplateColumns: 'repeat(auto-fill, minmax(min(100%, 360px), 1fr))',
            gap: 24,
          }}
        >
          {children.map((child) => (
            <div
              key={child.studentId}
              className="card card--featured card--hover"
              style={{
                display: 'flex',
                flexDirection: 'column',
                gap: 16,
                position: 'relative',
              }}
            >
              {/* Header: Avatar, Name, Code */}
              <div style={{ display: 'flex', alignItems: 'center', gap: 14 }}>
                <div
                  style={{
                    width: 56,
                    height: 56,
                    borderRadius: '50%',
                    background: 'var(--color-secondary)',
                    color: 'var(--text-inverse)',
                    border: 'var(--border)',
                    boxShadow: 'var(--shadow-pop-active)',
                    display: 'grid',
                    placeItems: 'center',
                    fontFamily: 'var(--font-heading)',
                    fontSize: 'var(--type-display)',
                    fontWeight: 800,
                  }}
                >
                  {child.fullName.charAt(0)}
                </div>
                <div style={{ flex: 1 }}>
                  <div style={{ display: 'flex', alignItems: 'center', gap: 8 }}>
                    <h3 style={{ margin: 0 }}>{child.fullName}</h3>
                    <span className="badge badge--pink badge--sm">{formatRelationship(child.relationshipName)}</span>
                  </div>
                  <div style={{ fontSize: 'var(--type-helper)', color: 'var(--text-secondary)', marginTop: 2 }}>
                    Mã định danh: <strong>{child.studentCode}</strong> • Ngày sinh:{' '}
                    {formatDDMMYYYY(child.dateOfBirth)}
                  </div>
                </div>
              </div>

              {/* Current class box */}
              <div
                style={{
                  background: 'var(--color-bg)',
                  padding: '14px 16px',
                  borderRadius: 'var(--radius-md)',
                  border: '1px solid var(--color-border)',
                }}
              >
                {child.currentClassName ? (
                  <div>
                    <div style={{ display: 'flex', justifyContent: 'flex-end', alignItems: 'center', marginBottom: 8 }}>
                      <span className="badge badge--violet">Khối {child.grade}</span>
                    </div>
                    <div style={{ display: 'flex', alignItems: 'center', gap: 10, marginTop: 6 }}>
                      <GraduationCap size={24} color="var(--color-accent)" />
                      <div>
                        <div style={{ fontSize: 'var(--type-helper)', textTransform: 'uppercase', color: 'var(--text-secondary)', fontWeight: 700 }}>
                          Lớp học chính thức
                        </div>
                        <div style={{ fontSize: 'var(--type-display)', fontWeight: 800, fontFamily: 'var(--font-heading)', color: 'var(--text-link)' }}>
                          Lớp {child.currentClassName}
                        </div>
                        {child.homeroomTeacherName && (
                          <div style={{ fontSize: 'var(--type-helper)', color: 'var(--text-primary)', marginTop: 4, fontWeight: 600 }}>
                            GVCN: <strong>{child.homeroomTeacherName}</strong>
                            {child.homeroomTeacherPhone && (
                              <div style={{ marginTop: 4 }}>
                                <PhoneContact
                                  phone={child.homeroomTeacherPhone}
                                  ownerLabel={`giáo viên chủ nhiệm ${child.homeroomTeacherName}`}
                                  compact
                                />
                              </div>
                            )}
                          </div>
                        )}
                      </div>
                    </div>
                  </div>
                ) : (
                  <div>
                    <div style={{ display: 'flex', alignItems: 'center', gap: 6, color: 'var(--text-warning)', fontWeight: 700, fontSize: 'var(--type-helper)' }}>
                      <Clock size={16} /> Chưa có lớp trong năm học hiện tại
                    </div>
                    <p style={{ margin: '6px 0 0', fontSize: 'var(--type-helper)', color: 'var(--text-secondary)' }}>
                      Lớp của học sinh sẽ hiển thị tại đây khi nhà trường kích hoạt năm học có kết quả xếp lớp.
                    </p>
                  </div>
                )}
              </div>

              {/* Quick Action Shortcuts */}
              <div style={{ display: 'grid', gridTemplateColumns: 'repeat(auto-fit, minmax(120px, 1fr))', gap: 10, marginTop: 'auto' }}>
                <Link
                  to="/parent/attendance"
                  className="btn btn--secondary btn--sm"
                  style={{ textDecoration: 'none' }}
                >
                  <CalendarCheck2 size={15} /> Xem chuyên cần
                </Link>
                <button
                  type="button"
                  className="btn btn--secondary btn--sm"
                  onClick={() => {
                    selectChild(child.studentId);
                    navigate('/parent/lunch', { state: { studentId: child.studentId } });
                  }}
                >
                  <UtensilsCrossed size={15} /> Suất ăn bán trú
                </button>
                <button
                  type="button"
                  className="btn btn--secondary btn--sm"
                  onClick={() => setHistoryStudentId(child.studentId)}
                >
                  <FileText size={15} /> Hồ sơ & Lịch sử
                </button>
              </div>
            </div>
          ))}
        </div>
      )}

      <StudentDetailModal
        open={historyStudentId !== null}
        onClose={() => setHistoryStudentId(null)}
        studentId={historyStudentId}
        homeroomTeacherPhone={children.find((c) => c.studentId === historyStudentId)?.homeroomTeacherPhone}
      />
    </div>
  );
}
