import { useEffect, useState } from 'react';
import { useNavigate } from 'react-router';
import { Info, Mail, Star } from 'lucide-react';
import { studentApi } from '../../services/implementations/studentApi';
import { PhoneContact } from '../common/PhoneContact';
import { GeometricModal } from '../common/GeometricModal';
import { formatDateDDMMYYYY } from '../../utils/date';
import type { StudentGuardianItemDto, StudentProfileDto } from '../../types/student.types';

interface ParentContactListProps {
  studentId: number;
  studentName: string;
  /** Also show the student's basic details (class, date of birth, gender, special-support note) above the parents. */
  showStudentDetails?: boolean;
}

/** The guardians of a student, the primary contact first. */
function sortedGuardians(guardians: StudentGuardianItemDto[]): StudentGuardianItemDto[] {
  const primary = guardians.filter((guardian) => guardian.isPrimaryContact);
  const others = guardians.filter((guardian) => !guardian.isPrimaryContact);
  return [...primary, ...others];
}

/**
 * How to reach a student's parents: each guardian with the relationship, the phone buttons (call, copy, Zalo) and the
 * email. Lets the homeroom Teacher contact the family from the attendance sheet without opening the student record.
 */
export function ParentContactList({ studentId, studentName, showStudentDetails = false }: ParentContactListProps) {
  const [profile, setProfile] = useState<StudentProfileDto | null>(null);
  const [guardians, setGuardians] = useState<StudentGuardianItemDto[] | null>(null);
  const [failed, setFailed] = useState(false);

  useEffect(() => {
    let cancelled = false;
    setProfile(null);
    setGuardians(null);
    setFailed(false);
    studentApi
      .getStudentProfile(studentId)
      .then((response) => {
        if (cancelled) return;
        if (response.success && response.data) {
          setProfile(response.data);
          setGuardians(sortedGuardians(response.data.guardians ?? []));
        } else {
          setFailed(true);
        }
      })
      .catch(() => {
        if (!cancelled) setFailed(true);
      });
    return () => {
      cancelled = true;
    };
  }, [studentId]);

  if (failed) {
    return <p style={{ color: 'var(--text-error)', margin: 0 }}>Không tải được thông tin liên hệ phụ huynh.</p>;
  }
  if (guardians === null) {
    return <p style={{ color: 'var(--text-secondary)', margin: 0 }}>Đang tải thông tin liên hệ phụ huynh…</p>;
  }
  const studentDetails = showStudentDetails && profile ? <StudentBasics profile={profile} /> : null;
  if (guardians.length === 0) {
    return (
      <>
        {studentDetails}
        <p style={{ color: 'var(--text-secondary)', margin: 0 }}>Học sinh chưa có thông tin phụ huynh.</p>
      </>
    );
  }
  return (
    <>
    {studentDetails}
    <ul data-testid="parent-contact-list" style={{ listStyle: 'none', margin: 0, padding: 0, display: 'flex', flexDirection: 'column', gap: 12 }}>
      {guardians.map((guardian) => (
        <li
          key={guardian.guardianId}
          style={{ border: 'var(--border-subtle)', borderRadius: 'var(--radius-md)', padding: '10px 12px', minWidth: 0 }}
        >
          <div style={{ display: 'flex', flexWrap: 'wrap', alignItems: 'center', gap: 6, fontSize: 'var(--type-body)' }}>
            <strong style={{ overflowWrap: 'anywhere' }}>{guardian.fullName}</strong>
            <span style={{ color: 'var(--text-secondary)' }}>({guardian.relationshipName})</span>
            {guardian.isPrimaryContact && (
              <span className="badge badge--amber" style={{ display: 'inline-flex', alignItems: 'center', gap: 4 }}>
                <Star size={12} aria-hidden="true" /> Liên hệ chính
              </span>
            )}
          </div>
          {guardian.phoneNumber && (
            <div style={{ marginTop: 8 }}>
              <PhoneContact phone={guardian.phoneNumber} ownerLabel={`${guardian.fullName}, phụ huynh của ${studentName}`} compact />
            </div>
          )}
          {guardian.email && (
            <div style={{ marginTop: 6, display: 'flex', alignItems: 'center', gap: 6, fontSize: 'var(--type-helper)', minWidth: 0 }}>
              <Mail size={14} aria-hidden="true" />
              <a href={`mailto:${guardian.email}`} style={{ overflowWrap: 'anywhere' }}>{guardian.email}</a>
            </div>
          )}
          {!guardian.phoneNumber && !guardian.email && (
            <div style={{ marginTop: 6, color: 'var(--text-secondary)', fontSize: 'var(--type-helper)' }}>Chưa có số điện thoại hoặc email.</div>
          )}
        </li>
      ))}
    </ul>
    </>
  );
}

/** One label and value of the student's basic details. */
function DetailRow({ label, value }: { label: string; value: string }) {
  return (
    <div style={{ display: 'flex', flexWrap: 'wrap', gap: 6, minWidth: 0 }}>
      <dt style={{ color: 'var(--text-secondary)', fontWeight: 600 }}>{label}:</dt>
      <dd style={{ margin: 0, color: 'var(--text-primary)', overflowWrap: 'anywhere' }}>{value}</dd>
    </div>
  );
}

/** The student's basic details, so the Teacher sees who the family is about before calling. */
function StudentBasics({ profile }: { profile: StudentProfileDto }) {
  return (
    <section data-testid="student-basics" style={{ marginBottom: 16 }}>
      <h3 style={{ margin: '0 0 8px', fontSize: 'var(--type-label)', color: 'var(--text-primary)' }}>Thông tin học sinh</h3>
      <dl style={{ margin: 0, display: 'grid', gap: 4, fontSize: 'var(--type-body)' }}>
        {profile.currentClassName && <DetailRow label="Lớp" value={profile.currentClassName} />}
        <DetailRow label="Ngày sinh" value={formatDateDDMMYYYY(profile.dateOfBirth)} />
        <DetailRow label="Giới tính" value={profile.gender} />
        {profile.isSpecialNeeds && profile.specialNeedsNotes && (
          <DetailRow label="Lưu ý hỗ trợ đặc biệt" value={profile.specialNeedsNotes} />
        )}
      </dl>
      <h3 style={{ margin: '16px 0 0', fontSize: 'var(--type-label)', color: 'var(--text-primary)' }}>Liên hệ phụ huynh</h3>
    </section>
  );
}

interface ParentContactModalProps {
  open: boolean;
  studentId: number | null;
  studentName: string;
  studentCode: string;
  onClose: () => void;
}

/**
 * A dialog with a student's basic details and the parents' contact details (opened from the student's name or avatar
 * on the attendance sheet). The info button opens the full record on the homeroom roster. It has one close button,
 * the X of the dialog.
 */
export function ParentContactModal({ open, studentId, studentName, studentCode, onClose }: ParentContactModalProps) {
  const navigate = useNavigate();
  return (
    <GeometricModal
      open={open && studentId !== null}
      onClose={onClose}
      title={`Liên hệ phụ huynh: ${studentName}`}
      badgeText={studentCode}
      badgeColor="violet"
      maxWidth="md"
    >
      {studentId !== null && (
        <>
          <div style={{ display: 'flex', justifyContent: 'flex-end', marginBottom: 8 }}>
            <button
              type="button"
              className="btn btn--outline btn--sm"
              style={{ display: 'inline-flex', alignItems: 'center', gap: 6 }}
              onClick={() => navigate('/teacher/roster', { state: { studentId } })}
            >
              <Info size={16} aria-hidden="true" /> Xem hồ sơ học sinh
            </button>
          </div>
          <ParentContactList studentId={studentId} studentName={studentName} showStudentDetails />
        </>
      )}
    </GeometricModal>
  );
}
