import React, { useState } from 'react';
import { Link2, Pencil, Plus, Save, Search, Star, Unlink, Users, X } from 'lucide-react';
import toast from 'react-hot-toast';
import { useNavigate } from 'react-router';
import { studentApi } from '../../services/implementations/studentApi';
import { asApiError } from '../../utils/apiError';
import { SYSTEM_MESSAGES, MSG341_PLACEHOLDER_GUARDIAN_NAME, MSG341_PLACEHOLDER_STUDENT_NAME, MSG118_PLACEHOLDER_CONFIRM_QUESTION, MSG118_PLACEHOLDER_GUARDIAN_NAME, MSG118_PLACEHOLDER_STUDENT_NAME } from '../../constants/messages';
import type { GuardianRecordDto, StudentGuardianItemDto, StudentProfileDto } from '../../types/student.types';
import { CustomSelect } from '../common/CustomSelect';
import { PhoneContact } from '../common/PhoneContact';
import { guardianFieldErrors } from '../../utils/validation';
import { toastErrors } from '../../utils/errorToast';
import NameCaseHint from '../common/NameCaseHint';
import { useConfirm } from '../../contexts/ConfirmContext';
import { formatRelationship } from '../../utils/formatters';

const RELATIONSHIPS: { value: number; label: string }[] = [
  { value: 1, label: 'Bố' },
  { value: 2, label: 'Mẹ' },
  { value: 3, label: 'Người giám hộ' },
];

/**
 * The Vietnamese label of a relationship, as the relationship list above shows it. The API sends the
 * relationship's English code name, which must not reach the screen; a value the list does not offer
 * (Other) uses the shared label.
 */
function relationshipLabel(relationshipValue: number): string {
  for (const option of RELATIONSHIPS) {
    if (option.value === relationshipValue) {
      return option.label;
    }
  }
  return formatRelationship(relationshipValue);
}

interface Props {
  student: StudentProfileDto;
  /** Office Staff / Admin may add, change and remove links (UC-11); others only see the list. */
  canManage: boolean;
  onChanged: (student: StudentProfileDto) => void;
}

/**
 * UC-11 Link or Unlink Guardian to Student. Guardian records need no user account (BR-64); a new record is matched to
 * an existing one only by identity card number or the record's email, never by phone (BR-66).
 */
export const StudentGuardiansSection: React.FC<Props> = ({ student, canManage, onChanged }) => {
  const confirm = useConfirm();
  const guardians = student.guardians ?? [];
  const navigate = useNavigate();
  const [busy, setBusy] = useState(false);
  const [adding, setAdding] = useState(false);
  const [mode, setMode] = useState<'search' | 'new'>('search');
  const [search, setSearch] = useState('');
  const [results, setResults] = useState<GuardianRecordDto[]>([]);
  const [selected, setSelected] = useState<GuardianRecordDto | null>(null);
  const [newGuardian, setNewGuardian] = useState({ fullName: '', phoneNumber: '', email: '', address: '' });
  const [relationship, setRelationship] = useState(3);
  const [isPrimary, setIsPrimary] = useState(false);

  // UC-12: Inline edit contact details of an existing Guardian record
  const [editingGuardian, setEditingGuardian] = useState<StudentGuardianItemDto | null>(null);
  const [editContact, setEditContact] = useState({
    fullName: '',
    phoneNumber: '',
    email: '',
    occupation: '',
    address: '',
  });

  const startEditContact = (g: StudentGuardianItemDto) => {
    setEditingGuardian(g);
    setEditContact({
      fullName: g.fullName || '',
      phoneNumber: g.phoneNumber || '',
      email: g.email || '',
      occupation: g.occupation || '',
      address: g.address || '',
    });
  };

  const handleSaveContact = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!editingGuardian) return;
    // Values are checked as typed (only leading/trailing spaces ignored) and every error is shown together
    // An account holder's email cannot be edited here but still counts as the guardian's contact (OVR-15)
    const errors = guardianFieldErrors({
      fullName: editContact.fullName,
      phoneNumber: editContact.phoneNumber,
      email: editingGuardian.userId ? (editingGuardian.email ?? '') : editContact.email,
      address: editContact.address,
    });
    if (errors.length > 0) {
      toastErrors(errors);
      return;
    }
    const cleanedName = editContact.fullName.trim();
    const phone = editContact.phoneNumber.trim();
    const email = editContact.email.trim();

    setBusy(true);
    try {
      const res = await studentApi.updateGuardianContact(editingGuardian.guardianId, {
        fullName: cleanedName,
        phoneNumber: phone || undefined,
        email: editingGuardian.userId ? editingGuardian.email : (email || undefined),
        occupation: editContact.occupation.trim() || undefined,
        address: editContact.address.trim() || undefined,
      });
      if (res.success) {
        toast.success('Đã cập nhật thông tin liên hệ người giám hộ!');
        const refreshed = await studentApi.getStudentProfile(student.id);
        if (refreshed.success && refreshed.data) {
          onChanged(refreshed.data);
        }
        setEditingGuardian(null);
      } else {
        toastErrors(res.errors ?? [], res.message || 'Cập nhật thất bại.');
      }
    } catch (err) {
      const apiErr = asApiError(err);
      toastErrors(apiErr.errors, apiErr.message);
    } finally {
      setBusy(false);
    }
  };

  const run = async (action: () => Promise<{ data?: StudentProfileDto | null; message?: string }>, done?: () => void) => {
    setBusy(true);
    try {
      const res = await action();
      if (res.data) onChanged(res.data);
      toast.success(res.message || SYSTEM_MESSAGES.MSG08.content);
      done?.();
    } catch (err) {
      const apiErr = asApiError(err);
      toastErrors(apiErr.errors, apiErr.message);
    } finally {
      setBusy(false);
    }
  };

  const resetForm = () => {
    setAdding(false);
    setSearch('');
    setResults([]);
    setSelected(null);
    setNewGuardian({ fullName: '', phoneNumber: '', email: '', address: '' });
    setRelationship(3);
    setIsPrimary(false);
  };

  const handleSearch = async () => {
    if (search.trim().length < 2) {
      toast.error('Nhập ít nhất 2 ký tự để tìm.');
      return;
    }
    try {
      const res = await studentApi.searchGuardianRecords(search.trim());
      setResults(res.data ?? []);
      if ((res.data ?? []).length === 0) toast('Không tìm thấy hồ sơ phù hợp.');
    } catch (err) {
      toast.error(asApiError(err).message);
    }
  };

  const handleLink = () => {
    if (mode === 'search' && !selected) {
      toast.error('Vui lòng chọn một hồ sơ người giám hộ.');
      return;
    }
    if (mode === 'new') {
      const errors = guardianFieldErrors(newGuardian);
      if (errors.length > 0) {
        toastErrors(errors);
        return;
      }
    }
    void run(
      () =>
        studentApi.linkGuardian(student.id, {
          guardianId: mode === 'search' ? selected!.id : undefined,
          newGuardian:
            mode === 'new'
              ? {
                  fullName: newGuardian.fullName.trim(),
                  phoneNumber: newGuardian.phoneNumber.trim() || undefined,
                  email: newGuardian.email.trim() || undefined,
                  address: newGuardian.address.trim(),
                  relationship,
                }
              : undefined,
          relationship,
          isPrimaryContact: isPrimary,
        }),
      resetForm,
    );
  };

  const handleMakePrimary = (g: StudentGuardianItemDto) =>
    run(() => studentApi.updateGuardianLink(student.id, g.guardianId, { relationship: g.relationship, isPrimaryContact: true }));

  const handleChangeRelationship = (g: StudentGuardianItemDto, value: number) =>
    run(() => studentApi.updateGuardianLink(student.id, g.guardianId, { relationship: value, isPrimaryContact: g.isPrimaryContact }));

  /**
   * UC-11 A2: confirm the unlink (MSG118). When the guardian has a Parent account, the confirmation also warns that the
   * account will no longer see this student (MSG341, OVR-65); Office Staff may still go on.
   */
  const handleUnlink = async (g: StudentGuardianItemDto) => {
    const confirmText = SYSTEM_MESSAGES.MSG118.content
      .replace(MSG118_PLACEHOLDER_CONFIRM_QUESTION, SYSTEM_MESSAGES.MSG45.content)
      .replace(' / ', '\n')
      .replace(MSG118_PLACEHOLDER_GUARDIAN_NAME, g.fullName)
      .replace(MSG118_PLACEHOLDER_STUDENT_NAME, student.fullName);
    let body = confirmText;
    const hasParentAccount = g.userId !== null;
    if (hasParentAccount) {
      const warning = SYSTEM_MESSAGES.MSG341.content
        .replace(MSG341_PLACEHOLDER_GUARDIAN_NAME, g.fullName)
        .replace(MSG341_PLACEHOLDER_STUDENT_NAME, student.fullName);
      body = `${confirmText}\n\n${warning}`;
    }
    const confirmed = await confirm({ title: 'Gỡ liên kết người giám hộ', body, confirmText: 'Gỡ liên kết' });
    if (!confirmed) return;
    void run(() => studentApi.unlinkGuardian(student.id, g.guardianId));
  };

  return (
    <div className="card" style={{ padding: 12 }} aria-label="Người giám hộ">
      <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', marginBottom: 8 }}>
        <div style={{ display: 'flex', alignItems: 'center', gap: 8, color: 'var(--text-secondary)', fontSize: 'var(--type-helper)', textTransform: 'uppercase', fontWeight: 700 }}>
          <Users size={14} /> Người giám hộ ({guardians.length}/1)
        </div>
        {canManage && !adding && guardians.length === 0 && (
          <button id="btn-add-guardian" type="button" className="btn btn--secondary btn--sm" onClick={() => setAdding(true)} disabled={busy}>
            <Plus size={14} /> Thêm người giám hộ
          </button>
        )}
      </div>

      {guardians.length === 0 && <div style={{ color: 'var(--text-secondary)', fontSize: 'var(--type-helper)' }}>Chưa có người giám hộ.</div>}

      <ul style={{ listStyle: 'none', margin: 0, padding: 0, display: 'flex', flexDirection: 'column', gap: 8 }}>
        {guardians.map((g) => (
          <li key={g.guardianId} className="guardian-item" style={{ border: '1px solid var(--color-border)', borderRadius: 8, padding: 8 }}>
            <div style={{ display: 'flex', justifyContent: 'space-between', gap: 8, flexWrap: 'wrap' }}>
              <div>
                <strong>{g.fullName}</strong>{' '}
                {g.isPrimaryContact && (
                  <span className="badge badge--mint">
                    <Star size={12} /> Liên hệ chính
                  </span>
                )}{' '}
                <span className="badge badge--violet">{g.userId ? 'Có tài khoản' : 'Chưa có tài khoản'}</span>
                <div style={{ fontSize: 'var(--type-helper)', color: 'var(--text-secondary)' }}>
                  {g.email || 'Chưa có email'}
                </div>
                {g.phoneNumber && (
                  <div style={{ marginTop: 4 }}>
                    <PhoneContact phone={g.phoneNumber} ownerLabel={`phụ huynh ${g.fullName}`} />
                  </div>
                )}
              </div>
              {canManage ? (
                <div style={{ display: 'flex', gap: 6, alignItems: 'center', flexWrap: 'wrap' }}>
                  <CustomSelect
                    className="select"
                    aria-label={`Quan hệ của ${g.fullName}`}
                    value={g.relationship}
                    disabled={busy}
                    onChange={(e) => handleChangeRelationship(g, Number(e.target.value))}
                  >
                    {RELATIONSHIPS.map((r) => (
                      <option key={r.value} value={r.value}>
                        {r.label}
                      </option>
                    ))}
                  </CustomSelect>
                  {!g.userId && g.email && (
                    <button
                      type="button"
                      className="btn btn--secondary btn--sm"
                      onClick={() => navigate('/office/account-requests', { state: { guardianIds: [g.guardianId], source: 'Manual' } })}
                    >
                      Tạo tài khoản phụ huynh
                    </button>
                  )}
                  <button
                    type="button"
                    className="btn btn--secondary btn--sm"
                    disabled={busy}
                    onClick={() => startEditContact(g)}
                    aria-label={`Sửa liên hệ ${g.fullName}`}
                  >
                    <Pencil size={14} /> Sửa liên hệ
                  </button>
                  {!g.isPrimaryContact && (
                    <button type="button" className="btn btn--secondary btn--sm" disabled={busy} onClick={() => handleMakePrimary(g)}>
                      <Star size={14} /> Đặt làm liên hệ chính
                    </button>
                  )}
                  <button
                    type="button"
                    className="btn btn--secondary btn--sm"
                    disabled={busy}
                    onClick={() => void handleUnlink(g)}
                    aria-label={`Gỡ liên kết ${g.fullName}`}
                  >
                    <Unlink size={14} /> Gỡ liên kết
                  </button>
                </div>
              ) : (
                <span style={{ fontSize: 'var(--type-helper)' }}>{relationshipLabel(g.relationship)}</span>
              )}
            </div>
            {canManage && editingGuardian?.guardianId === g.guardianId && (
              <form
                onSubmit={handleSaveContact}
                style={{
                  marginTop: 10,
                  paddingTop: 10,
                  borderTop: '1px dashed var(--color-border)',
                  display: 'flex',
                  flexDirection: 'column',
                  gap: 8,
                }}
              >
                <div style={{ fontSize: 'var(--type-helper)', fontWeight: 700, color: 'var(--text-link)', textTransform: 'uppercase' }}>
                  Cập nhật thông tin liên hệ
                </div>
                <div style={{ display: 'grid', gridTemplateColumns: '1fr 1fr', gap: 8 }}>
                  <div>
                    <input
                      data-dev-fill="Lê Thị Mai"
                      className="input input--sm"
                      placeholder="Họ và tên *"
                      required
                      value={editContact.fullName}
                      onChange={(e) => setEditContact({ ...editContact, fullName: e.target.value })}
                    />
                    <NameCaseHint value={editContact.fullName} onAccept={(suggestedName) => setEditContact({ ...editContact, fullName: suggestedName })} />
                  </div>
                  <input
                    className="input input--sm"
                    placeholder="Số điện thoại (10 số; SĐT hoặc Email *)"
                    maxLength={10}
                    value={editContact.phoneNumber}
                    onChange={(e) => setEditContact({ ...editContact, phoneNumber: e.target.value })}
                  />
                  <input
                    className="input input--sm"
                    type="email"
                    placeholder="Email"
                    disabled={!!g.userId}
                    title={g.userId ? 'Người giám hộ đã có tài khoản — đổi email ở mục Đổi email phụ huynh của trang Tài khoản phụ huynh.' : undefined}
                    value={editContact.email}
                    onChange={(e) => setEditContact({ ...editContact, email: e.target.value })}
                  />
                  <input
                    data-dev-fill="Kinh doanh tự do"
                    className="input input--sm"
                    placeholder="Nghề nghiệp"
                    value={editContact.occupation}
                    onChange={(e) => setEditContact({ ...editContact, occupation: e.target.value })}
                  />
                  <input
                    data-dev-fill="Số 8 ngách 21 ngõ 102 Nguyễn Trãi, phường Thượng Đình, quận Thanh Xuân, Hà Nội"
                    className="input input--sm"
                    placeholder="Địa chỉ *"
                    value={editContact.address}
                    onChange={(e) => setEditContact({ ...editContact, address: e.target.value })}
                  />
                </div>
                {g.userId && (
                  <small style={{ color: 'var(--text-secondary)', fontSize: 'var(--type-helper)' }}>
                    Người giám hộ đã có tài khoản đăng nhập nên không sửa trực tiếp Email tại đây.
                  </small>
                )}
                <div style={{ display: 'flex', justifyContent: 'flex-end', gap: 6 }}>
                  <button type="button" className="btn btn--secondary btn--sm" onClick={() => setEditingGuardian(null)} disabled={busy}>
                    <X size={13} /> Hủy
                  </button>
                  <button type="submit" className="btn btn--primary btn--sm" disabled={busy}>
                    <Save size={13} /> Lưu liên hệ
                  </button>
                </div>
              </form>
            )}
          </li>
        ))}
      </ul>

      {canManage && adding && (
        <div style={{ marginTop: 12, borderTop: '2px dashed var(--color-border)', paddingTop: 12, display: 'flex', flexDirection: 'column', gap: 10 }}>
          <div style={{ display: 'flex', gap: 8 }}>
            <button type="button" className={`btn btn--sm ${mode === 'search' ? 'btn--primary' : 'btn--secondary'}`} onClick={() => setMode('search')}>
              <Search size={14} /> Chọn hồ sơ có sẵn
            </button>
            <button type="button" className={`btn btn--sm ${mode === 'new' ? 'btn--primary' : 'btn--secondary'}`} onClick={() => setMode('new')}>
              <Plus size={14} /> Tạo hồ sơ mới
            </button>
          </div>

          {mode === 'search' ? (
            <>
              <div style={{ display: 'flex', gap: 8 }}>
                <input
                  id="guardian-search"
                  className="input"
                  placeholder="Họ tên, email hoặc SĐT"
                  value={search}
                  onChange={(e) => setSearch(e.target.value)}
                  onKeyDown={(e) => {
                    if (e.key === 'Enter') {
                      e.preventDefault();
                      void handleSearch();
                    }
                  }}
                />
                <button type="button" className="btn btn--secondary btn--sm" onClick={handleSearch}>
                  Tìm
                </button>
              </div>
              {results.map((r) => (
                <label key={r.id} style={{ display: 'flex', gap: 8, alignItems: 'center', fontSize: 'var(--type-helper)', cursor: 'pointer' }}>
                  <input type="radio" name="guardian-pick" checked={selected?.id === r.id} onChange={() => setSelected(r)} />
                  <span>
                    <strong>{r.fullName}</strong> — {[r.email, r.phoneNumber].filter(Boolean).join(' • ')}{' '}
                    ({r.linkedStudentCount} học sinh{r.hasAccount ? ', có tài khoản' : ''})
                  </span>
                </label>
              ))}
            </>
          ) : (
            <div style={{ display: 'grid', gridTemplateColumns: '1fr 1fr', gap: 8 }}>
              <div>
                <input data-dev-fill="Phạm Văn Hùng" id="new-guardian-name" className="input" placeholder="Họ tên *" value={newGuardian.fullName} onChange={(e) => setNewGuardian({ ...newGuardian, fullName: e.target.value })} />
                <NameCaseHint value={newGuardian.fullName} onAccept={(suggestedName) => setNewGuardian({ ...newGuardian, fullName: suggestedName })} />
              </div>
              <input id="new-guardian-phone" className="input" placeholder="Số điện thoại (SĐT hoặc Email *)" value={newGuardian.phoneNumber} onChange={(e) => setNewGuardian({ ...newGuardian, phoneNumber: e.target.value })} />
              <input id="new-guardian-email" className="input" type="email" placeholder="Email (cần để cấp tài khoản)" value={newGuardian.email} onChange={(e) => setNewGuardian({ ...newGuardian, email: e.target.value })} />
              <input data-dev-fill="Số 8 ngách 21 ngõ 102 Nguyễn Trãi, phường Thượng Đình, quận Thanh Xuân, Hà Nội" id="new-guardian-address" className="input" placeholder="Địa chỉ *" value={newGuardian.address} onChange={(e) => setNewGuardian({ ...newGuardian, address: e.target.value })} />
            </div>
          )}

          <div style={{ display: 'flex', gap: 12, alignItems: 'center', flexWrap: 'wrap' }}>
            <CustomSelect className="select" aria-label="Quan hệ với học sinh" value={relationship} onChange={(e) => setRelationship(Number(e.target.value))}>
              {RELATIONSHIPS.map((r) => (
                <option key={r.value} value={r.value}>
                  {r.label}
                </option>
              ))}
            </CustomSelect>
            <label style={{ display: 'flex', gap: 6, alignItems: 'center', fontSize: 'var(--type-helper)' }}>
              <input type="checkbox" checked={isPrimary} onChange={(e) => setIsPrimary(e.target.checked)} /> Liên hệ chính
            </label>
          </div>
          <div style={{ display: 'flex', justifyContent: 'flex-end', gap: 8 }}>
            <button type="button" className="btn btn--secondary btn--sm" onClick={resetForm} disabled={busy}>
              Hủy
            </button>
            <button id="btn-link-guardian" type="button" className="btn btn--primary btn--sm" onClick={handleLink} disabled={busy}>
              <Link2 size={14} /> Liên kết
            </button>
          </div>
        </div>
      )}
    </div>
  );
};
