import { useCallback, useEffect, useRef, useState } from 'react';
import { useLocation, useSearchParams } from 'react-router';
import toast from 'react-hot-toast';
import { ListChecks, Mail, RefreshCw, Search, UserCheck, UserPlus } from 'lucide-react';
import { accountRequestApi } from '../../services/implementations/accountRequestApi';
import { PaginationBar } from '../../components/common/PaginationBar';
import { ConfirmDialog } from '../../components/common/ConfirmDialog';
import { asApiError } from '../../utils/apiError';
import { formatViDateTime } from '../../utils/date';
import { SYSTEM_MESSAGES, MSG139_PLACEHOLDER_GUARDIAN_NAME, MSG139_PLACEHOLDER_REASON, MSG325_PLACEHOLDER_COUNT } from '../../constants/messages';
import { isEmailFormatValid } from '../../utils/validation';
import {
  PARENT_ACCOUNT_STATUS,
  type AccountRequestRowCheckDto,
  type CreateParentAccountsResultDto,
  type GuardianWithAccountDto,
  type GuardianWithoutAccountDto,
  type ParentAccountRowDto,
} from '../../types/accountRequest.types';

type Tab = 'guardians' | 'created' | 'email-change';

/** Where the guardians of a creation were selected (UC-14 step 1). */
type Source = 'Manual' | 'Import';

/** The guardians being created, after the checks of step 3 and before the confirmation of step 4. */
interface PendingCreation {
  rows: AccountRequestRowCheckDto[];
  source: Source;
  sourceReference?: string;
}

/** How long a toast about a row that was not created stays on screen, in milliseconds. */
const ROW_ERROR_TOAST_MS = 8000;

const showError = (err: unknown) => {
  const e = asApiError(err);
  toast.error(e.errors?.[0] ?? e.message);
  e.errors?.slice(1).forEach((m) => toast.error(m, { duration: ROW_ERROR_TOAST_MS }));
};

/**
 * MSG139 for one row that fails a check. The reason is a check message, which ends with a full stop; the stop is
 * left out because MSG139 goes on after the reason.
 */
function notCreatedMessage(fullName: string, reason?: string): string {
  let reasonText = reason ?? '';
  if (reasonText.endsWith('.')) {
    reasonText = reasonText.slice(0, -1);
  }
  return SYSTEM_MESSAGES.MSG139.content
    .replace(MSG139_PLACEHOLDER_GUARDIAN_NAME, fullName)
    .replace(MSG139_PLACEHOLDER_REASON, reasonText);
}

/**
 * UC-14 Create Parent Accounts (Office Staff, OVR-25): select guardians on "Phụ huynh chưa có tài khoản", check them,
 * confirm against the enrolment form (MSG325) and create the accounts, each row on its own (BR-67). "Tài khoản đã tạo"
 * follows up the accounts created (A1) and resends activation links (A2). No request and no approval.
 * "Đổi email phụ huynh" changes a Parent account's email with no review (UC-12 A2, BR-69, OVR-21): the link goes to
 * the new address, and the old address is told once it is confirmed (MSG340, OVR-63).
 */
export default function AccountRequestsPage() {
  const [params, setParams] = useSearchParams();
  const location = useLocation();
  const consumedEntryRef = useRef(false);
  const [tab, setTab] = useState<Tab>('guardians');
  const [busy, setBusy] = useState(false);

  // Guardians without an account (steps 1-3)
  const [search, setSearch] = useState('');
  const [guardians, setGuardians] = useState<GuardianWithoutAccountDto[]>([]);
  const [guardiansTotal, setGuardiansTotal] = useState(0);
  const [guardiansPage, setGuardiansPage] = useState(1);
  const [selected, setSelected] = useState<number[]>([]);

  // Confirmation (step 4) and result (step 6)
  const [pending, setPending] = useState<PendingCreation | null>(null);
  const [lastResult, setLastResult] = useState<CreateParentAccountsResultDto | null>(null);

  // Created accounts (A1, A2)
  const [createdSearch, setCreatedSearch] = useState('');
  const [createdRows, setCreatedRows] = useState<ParentAccountRowDto[]>([]);
  const [createdTotal, setCreatedTotal] = useState(0);
  const [createdPage, setCreatedPage] = useState(1);

  // Email change tab (UC-12 A2, BR-69, OVR-21): Office Staff change the email; there is no review
  const [ecSearch, setEcSearch] = useState('');
  const [ecGuardians, setEcGuardians] = useState<GuardianWithAccountDto[]>([]);
  const [ecGuardiansTotal, setEcGuardiansTotal] = useState(0);
  const [ecGuardiansPage, setEcGuardiansPage] = useState(1);
  const [ecTarget, setEcTarget] = useState<GuardianWithAccountDto | null>(null);
  const [ecNewEmail, setEcNewEmail] = useState('');
  const [ecError, setEcError] = useState('');

  const loadEmailChangeData = useCallback(async (q?: string, page = 1) => {
    try {
      const res = await accountRequestApi.guardiansWithAccountPaged(q, page, 15);
      if (res.data) {
        setEcGuardians(res.data.items);
        setEcGuardiansTotal(res.data.totalCount);
      }
    } catch (err) {
      showError(err);
    }
  }, []);

  /** Sends the confirmation link to the new address (BR-69); the old address is told once it is confirmed (MSG340). */
  const changeEmail = async (target: GuardianWithAccountDto, newEmail: string) => {
    const typed = newEmail.trim();
    if (!isEmailFormatValid(typed)) {
      setEcError(SYSTEM_MESSAGES.MSG134.content);
      return;
    }
    setEcError('');
    setBusy(true);
    try {
      const res = await accountRequestApi.changeParentEmail({ guardianId: target.guardianId, newEmail: typed });
      toast.success(res.message);
      setEcTarget(null);
      setEcNewEmail('');
      void loadEmailChangeData(ecSearch, ecGuardiansPage);
    } catch (err) {
      const e = asApiError(err);
      setEcError(e.errors?.[0] ?? e.message);
    } finally {
      setBusy(false);
    }
  };

  const loadGuardians = useCallback(async (q?: string, page = 1) => {
    try {
      const res = await accountRequestApi.guardiansWithoutAccountPaged(q, page, 25);
      if (res.data) {
        setGuardians(res.data.items);
        setGuardiansTotal(res.data.totalCount);
      }
    } catch (err) {
      showError(err);
    }
  }, []);

  const loadCreated = useCallback(async (q?: string, page = 1) => {
    try {
      const res = await accountRequestApi.createdPaged(q, page, 20);
      if (res.data) {
        setCreatedRows(res.data.items);
        setCreatedTotal(res.data.totalCount);
      }
    } catch (err) {
      showError(err);
    }
  }, []);

  /** Step 3: check the selected guardians, then ask for the confirmation of step 4. */
  const prepare = useCallback(async (ids: number[], source: Source, sourceReference?: string) => {
    if (ids.length === 0) {
      toast.error(SYSTEM_MESSAGES.MSG131.content);
      return;
    }
    setBusy(true);
    try {
      const rows = (await accountRequestApi.checkRows(ids)).data ?? [];
      const passing = rows.filter((r) => r.passed);
      if (passing.length === 0) {
        // E1: no row can be created; say why for each row
        rows.forEach((r) => toast.error(notCreatedMessage(r.fullName, r.message), { duration: ROW_ERROR_TOAST_MS }));
        return;
      }
      setPending({ rows, source, sourceReference });
    } catch (err) {
      showError(err);
    } finally {
      setBusy(false);
    }
  }, []);

  // Entry points (step 1): from location.state or legacy ?guardianIds=… / ?tab=… links; keeps the URL clean
  useEffect(() => {
    if (consumedEntryRef.current && params.toString().length === 0) return;
    consumedEntryRef.current = true;

    const navState = (location.state as { guardianIds?: number[]; source?: string; ref?: string; tab?: string } | null) ?? null;
    const stateIds = Array.isArray(navState?.guardianIds)
      ? navState.guardianIds.map(Number).filter((n) => n > 0)
      : [];
    const queryIds = (params.get('guardianIds') ?? '').split(',').map(Number).filter((n) => n > 0);
    const ids = stateIds.length > 0 ? stateIds : queryIds;
    const sourceRaw = navState?.source ?? params.get('source');
    const refRaw = navState?.ref ?? params.get('ref') ?? undefined;
    const tabParam = navState?.tab ?? params.get('tab');

    if (ids.length > 0) {
      const source: Source = sourceRaw === 'Import' ? 'Import' : 'Manual';
      void loadGuardians();
      void prepare(ids, source, refRaw);
    } else if (tabParam === 'created') {
      setTab('created');
      void loadCreated();
    } else if (tabParam === 'email-change') {
      setTab('email-change');
      void loadEmailChangeData();
    } else {
      void loadGuardians();
    }

    if (params.toString().length > 0) {
      setParams({}, { replace: true });
    }
  }, [location.state, params, setParams, prepare, loadGuardians, loadCreated, loadEmailChangeData]);

  /** Steps 4-6: Office Staff confirmed; create the accounts and show the result of every row. */
  const create = async () => {
    if (!pending) return;
    const guardianIds = pending.rows.filter((r) => r.passed).map((r) => r.guardianId);
    setBusy(true);
    try {
      const res = await accountRequestApi.createAccounts({
        guardianIds,
        source: pending.source,
        sourceReference: pending.sourceReference,
      });
      toast.success(res.message || SYSTEM_MESSAGES.MSG60.content);
      res.data?.rows.forEach((row) => {
        if (row.status === 'NotCreated') {
          toast.error(notCreatedMessage(row.guardianName, row.reason), { duration: ROW_ERROR_TOAST_MS });
        }
        if (row.status === 'EmailFailed') {
          toast.error(`${row.guardianName}: ${SYSTEM_MESSAGES.MSG292.content}`, { duration: ROW_ERROR_TOAST_MS });
        }
      });
      setLastResult(res.data ?? null);
      setPending(null);
      setSelected([]);
      setParams({});
      void loadGuardians(search, guardiansPage);
    } catch (err) {
      showError(err);
      setPending(null);
    } finally {
      setBusy(false);
    }
  };

  /** A2: resend the activation link, to a corrected email if Office Staff change it (UC-12 A1). */
  const resend = async (row: ParentAccountRowDto) => {
    const email = window.prompt('Email nhận liên kết kích hoạt (sửa nếu sai):', row.currentEmail ?? row.email ?? '');
    if (email === null) return;
    try {
      const res = await accountRequestApi.resendActivation(row.itemId, email.trim() || undefined);
      toast.success(res.message || SYSTEM_MESSAGES.MSG08.content);
      void loadCreated(createdSearch, createdPage);
    } catch (err) {
      showError(err);
    }
  };

  const passingCount = pending ? pending.rows.filter((r) => r.passed).length : 0;
  const failingRows = pending ? pending.rows.filter((r) => !r.passed) : [];

  return (
    <div className="container pop-in" style={{ display: 'flex', flexDirection: 'column', gap: 16 }}>
      <header>
        <h1 style={{ margin: '0 0 4px' }}>Tài khoản phụ huynh</h1>
        <p style={{ margin: 0, color: 'var(--text-secondary)' }}>
          Tạo tài khoản phụ huynh từ hồ sơ người giám hộ có email. Hãy đối chiếu email với phiếu nhập học trước khi tạo;
          phụ huynh kích hoạt tài khoản qua liên kết gửi tới email.
        </p>
      </header>

      <div style={{ display: 'flex', gap: 8, flexWrap: 'wrap' }} role="tablist">
        <button role="tab" aria-selected={tab === 'guardians'} className={`btn btn--sm ${tab === 'guardians' ? 'btn--primary' : 'btn--secondary'}`}
          onClick={() => { setTab('guardians'); void loadGuardians(search); }}>
          <UserCheck size={15} /> Phụ huynh chưa có tài khoản
        </button>
        <button role="tab" aria-selected={tab === 'created'} className={`btn btn--sm ${tab === 'created' ? 'btn--primary' : 'btn--secondary'}`}
          onClick={() => { setTab('created'); void loadCreated(createdSearch, 1); setCreatedPage(1); }}>
          <ListChecks size={15} /> Tài khoản đã tạo
        </button>
        <button role="tab" aria-selected={tab === 'email-change'} className={`btn btn--sm ${tab === 'email-change' ? 'btn--primary' : 'btn--secondary'}`}
          onClick={() => { setTab('email-change'); void loadEmailChangeData(ecSearch, 1); }}>
          <Mail size={15} /> Đổi email phụ huynh
        </button>
      </div>

      <ConfirmDialog
        open={pending !== null}
        title="Tạo tài khoản phụ huynh"
        confirmText="Tạo tài khoản"
        busy={busy}
        onConfirm={() => void create()}
        onCancel={() => setPending(null)}
      >
        <div style={{ display: 'flex', flexDirection: 'column', gap: 10 }}>
          <p style={{ margin: 0 }}>{SYSTEM_MESSAGES.MSG325.content.replace(MSG325_PLACEHOLDER_COUNT, String(passingCount))}</p>
          {/* The list keeps its own scroll box, so the question above and the buttons below stay in view however many
              guardians are chosen; it can be scrolled with the keyboard too */}
          <ul
            aria-label="Người giám hộ sẽ được tạo tài khoản"
            tabIndex={0}
            style={{
              margin: 0,
              padding: '6px 10px 6px 28px',
              maxHeight: 'min(40dvh, 320px)',
              overflowY: 'auto',
              border: 'var(--border-subtle)',
              borderRadius: 'var(--radius-md)',
            }}
          >
            {pending?.rows.filter((r) => r.passed).map((r) => (
              <li key={r.guardianId} style={{ wordBreak: 'break-word' }}>{r.fullName} – {r.email}</li>
            ))}
          </ul>
          {failingRows.length > 0 && (
            <div
              aria-label="Người giám hộ không được tạo tài khoản"
              tabIndex={0}
              style={{ color: 'var(--text-warning)', fontSize: 'var(--type-helper)', maxHeight: 'min(20dvh, 160px)', overflowY: 'auto' }}
            >
              {failingRows.map((r) => (
                <div key={r.guardianId}>{notCreatedMessage(r.fullName, r.message)}</div>
              ))}
            </div>
          )}
        </div>
      </ConfirmDialog>

      {tab === 'guardians' && lastResult && (
        <section className="card" aria-label="Kết quả tạo tài khoản" style={{ display: 'flex', flexDirection: 'column', gap: 10 }}>
          <div style={{ display: 'flex', justifyContent: 'space-between', gap: 8, flexWrap: 'wrap', alignItems: 'center' }}>
            <h2 style={{ margin: 0, fontSize: 'var(--type-heading-2)' }}>Kết quả tạo tài khoản</h2>
            <span style={{ fontSize: 'var(--type-helper)', color: 'var(--text-secondary)' }}>
              {lastResult.created} đã tạo, {lastResult.emailFailed} lỗi gửi email, {lastResult.notCreated} không tạo
            </span>
          </div>
          <div className="data-table-wrapper">
            <table className="data-table">
              <thead><tr><th>Người giám hộ</th><th>Email</th><th>Kết quả</th><th>Lý do</th></tr></thead>
              <tbody>
                {lastResult.rows.map((row) => (
                  <tr key={row.itemId}>
                    <td>{row.guardianName}</td>
                    <td style={{ wordBreak: 'break-all' }}>{row.email || '-'}</td>
                    <td><span className={PARENT_ACCOUNT_STATUS[row.status].badge}>{PARENT_ACCOUNT_STATUS[row.status].label}</span></td>
                    <td>{row.reason ?? ''}</td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
          <div style={{ display: 'flex', justifyContent: 'flex-end', gap: 8, flexWrap: 'wrap' }}>
            <button className="btn btn--secondary btn--sm" onClick={() => setLastResult(null)}>Đóng</button>
            <button className="btn btn--primary btn--sm" onClick={() => { setTab('created'); void loadCreated(createdSearch, 1); }}>
              Xem tài khoản đã tạo
            </button>
          </div>
        </section>
      )}

      {tab === 'guardians' && (
        <section className="card" aria-label="Phụ huynh chưa có tài khoản">
          <div style={{ display: 'flex', gap: 8, marginBottom: 12 }}>
            <input className="input" placeholder="Tìm theo tên, email, mã hoặc tên học sinh" value={search}
              onChange={(e) => setSearch(e.target.value)} onKeyDown={(e) => {
                if (e.key === 'Enter') {
                  setGuardiansPage(1);
                  void loadGuardians(search, 1);
                }
              }} />
            <button className="btn btn--secondary btn--sm" onClick={() => {
              setGuardiansPage(1);
              void loadGuardians(search, 1);
            }}><Search size={15} /> Tìm</button>
            <button id="btn-create-accounts" className="btn btn--primary btn--sm" disabled={selected.length === 0 || busy}
              onClick={() => prepare(selected, 'Manual')}>
              <UserPlus size={15} /> Tạo tài khoản ({selected.length})
            </button>
          </div>
          <div className="data-table-wrapper desktop-table-wrap">
            <table className="data-table">
              <thead><tr><th /><th>Người giám hộ</th><th>Email</th><th>Học sinh</th><th>Kiểm tra</th></tr></thead>
              <tbody>
                {guardians.map((g) => (
                  <tr key={g.guardianId}>
                    <td>
                      <input type="checkbox" aria-label={`Chọn ${g.fullName}`} disabled={!g.canCreate} checked={selected.includes(g.guardianId)}
                        onChange={(e) => setSelected(e.target.checked ? [...selected, g.guardianId] : selected.filter((x) => x !== g.guardianId))} />
                    </td>
                    <td>{g.fullName}</td>
                    <td style={{ wordBreak: 'break-all' }}>{g.email || '-'}</td>
                    <td>{g.students.join(', ')}</td>
                    <td>
                      {g.canCreate ? (
                        <span className="badge badge--mint">Đủ điều kiện</span>
                      ) : (
                        // Long check messages are clamped to two lines here; the full text is in the tooltip
                        // and in the mobile card below.
                        <span
                          title={g.checkMessage}
                          style={{
                            display: '-webkit-box', WebkitLineClamp: 2, WebkitBoxOrient: 'vertical', overflow: 'hidden',
                            maxWidth: 260, fontSize: 'var(--type-helper)', color: 'var(--text-warning)', lineHeight: 1.4,
                          }}
                        >
                          {g.checkMessage}
                        </span>
                      )}
                    </td>
                  </tr>
                ))}
                {guardians.length === 0 && <tr><td colSpan={5}>Không có hồ sơ người giám hộ nào chưa có tài khoản.</td></tr>}
              </tbody>
            </table>
          </div>
          <div className="mobile-card-list">
            {guardians.map((g) => (
              <div key={g.guardianId} className="mobile-item-card">
                <div className="mobile-item-card__head">
                  <label style={{ display: 'flex', alignItems: 'center', gap: 10, cursor: g.canCreate ? 'pointer' : 'default', minWidth: 0 }}>
                    <input
                      type="checkbox"
                      aria-label={`Chọn ${g.fullName}`}
                      disabled={!g.canCreate}
                      checked={selected.includes(g.guardianId)}
                      onChange={(e) => setSelected(e.target.checked ? [...selected, g.guardianId] : selected.filter((x) => x !== g.guardianId))}
                      style={{ flexShrink: 0 }}
                    />
                    <strong style={{ fontSize: 'var(--type-body)', wordBreak: 'break-word' }}>{g.fullName}</strong>
                  </label>
                  {g.canCreate && <span className="badge badge--mint" style={{ flexShrink: 0 }}>Đủ điều kiện</span>}
                </div>
                <div style={{ fontSize: 'var(--type-helper)', display: 'flex', flexDirection: 'column', gap: 4 }}>
                  <div style={{ wordBreak: 'break-all' }}><strong>Email:</strong> {g.email || '—'}</div>
                  <div><strong>Học sinh:</strong> {g.students.join(', ') || '—'}</div>
                  {!g.canCreate && g.checkMessage && (
                    <div style={{ fontSize: 'var(--type-helper)', color: 'var(--text-warning)' }}><strong>Kiểm tra:</strong> {g.checkMessage}</div>
                  )}
                </div>
              </div>
            ))}
            {guardians.length === 0 && (
              <div className="mobile-item-card" style={{ textAlign: 'center', color: 'var(--text-secondary)' }}>
                Không có hồ sơ người giám hộ nào chưa có tài khoản.
              </div>
            )}
          </div>
          <PaginationBar
            pageIndex={guardiansPage}
            pageSize={25}
            totalCount={guardiansTotal}
            onPageChange={(p) => {
              setGuardiansPage(p);
              void loadGuardians(search, p);
            }}
            itemLabel="phụ huynh"
          />
        </section>
      )}

      {tab === 'created' && (
        <section className="card" aria-label="Tài khoản đã tạo" style={{ display: 'flex', flexDirection: 'column', gap: 12 }}>
          <form
            style={{ display: 'flex', gap: 8, flexWrap: 'wrap' }}
            onSubmit={(e) => {
              e.preventDefault();
              setCreatedPage(1);
              void loadCreated(createdSearch, 1);
            }}
          >
            <input className="input" style={{ flex: '1 1 240px' }} placeholder="Tìm theo tên người giám hộ hoặc email"
              aria-label="Tìm tài khoản đã tạo" value={createdSearch} onChange={(e) => setCreatedSearch(e.target.value)} />
            <button type="submit" className="btn btn--secondary btn--sm"><Search size={15} /> Tìm</button>
          </form>
          <div className="data-table-wrapper">
            <table className="data-table">
              <thead><tr><th>Ngày tạo</th><th>Người giám hộ</th><th>Email</th><th>Học sinh</th><th>Trạng thái</th><th>Lý do</th><th /></tr></thead>
              <tbody>
                {createdRows.map((row) => {
                  const canResend = row.status === 'AccountCreated' || row.status === 'EmailFailed';
                  return (
                    <tr key={row.itemId}>
                      <td>{formatViDateTime(row.createdAt)}</td>
                      <td>{row.guardianName}</td>
                      <td style={{ wordBreak: 'break-all' }}>{row.currentEmail || row.email || '-'}</td>
                      <td>{row.students.join(', ')}</td>
                      <td><span className={PARENT_ACCOUNT_STATUS[row.status].badge}>{PARENT_ACCOUNT_STATUS[row.status].label}</span></td>
                      <td>{row.reason ?? ''}</td>
                      <td>
                        {canResend && (
                          <button className="btn btn--secondary btn--sm" onClick={() => resend(row)}>
                            <RefreshCw size={14} /> Gửi lại liên kết kích hoạt
                          </button>
                        )}
                      </td>
                    </tr>
                  );
                })}
                {createdRows.length === 0 && <tr><td colSpan={7}>Chưa có tài khoản nào được tạo.</td></tr>}
              </tbody>
            </table>
          </div>
          <PaginationBar
            pageIndex={createdPage}
            pageSize={20}
            totalCount={createdTotal}
            onPageChange={(p) => {
              setCreatedPage(p);
              void loadCreated(createdSearch, p);
            }}
            itemLabel="tài khoản"
          />
        </section>
      )}

      {tab === 'email-change' && (
        <section className="card" aria-label="Đổi email phụ huynh" style={{ display: 'flex', flexDirection: 'column', gap: 12 }}>
          <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', flexWrap: 'wrap', gap: 8 }}>
            <h2 style={{ margin: 0, fontSize: 'var(--type-heading-2)' }}>Phụ huynh đã có tài khoản</h2>
            <form
              style={{ display: 'flex', gap: 8, flexWrap: 'wrap' }}
              onSubmit={(e) => {
                e.preventDefault();
                setEcGuardiansPage(1);
                void loadEmailChangeData(ecSearch, 1);
              }}
            >
              <input
                className="input"
                style={{ flex: '1 1 240px' }}
                placeholder="Tìm phụ huynh, email, học sinh..."
                aria-label="Tìm phụ huynh đã có tài khoản"
                value={ecSearch}
                onChange={(e) => setEcSearch(e.target.value)}
              />
              <button type="submit" className="btn btn--secondary btn--sm"><Search size={15} /> Tìm</button>
            </form>
          </div>
          <p style={{ margin: 0, fontSize: 'var(--type-helper)', color: 'var(--text-secondary)' }}>
            Chỉ đổi email sau khi đã xác nhận danh tính phụ huynh. Liên kết xác nhận được gửi tới email mới; email cũ vẫn dùng
            được cho tới khi phụ huynh xác nhận, sau đó email cũ nhận thông báo về thay đổi.
          </p>

          {ecTarget && (
            <form
              aria-label="Đổi email đăng nhập"
              className="card"
              style={{ display: 'flex', flexDirection: 'column', gap: 10 }}
              onSubmit={(e) => {
                e.preventDefault();
                void changeEmail(ecTarget, ecNewEmail);
              }}
            >
              <strong style={{ wordBreak: 'break-word' }}>
                Đổi email đăng nhập của {ecTarget.fullName} (hiện tại: {ecTarget.currentEmail})
              </strong>
              <div className="field">
                <label className="label" htmlFor="parent-new-email">Email mới</label>
                <input
                  id="parent-new-email"
                  type="email"
                  className="input"
                  value={ecNewEmail}
                  aria-invalid={ecError !== ''}
                  aria-describedby={ecError ? 'parent-new-email-error' : undefined}
                  onChange={(e) => setEcNewEmail(e.target.value)}
                />
                {ecError && <span id="parent-new-email-error" role="alert" style={{ color: 'var(--text-error)', fontSize: 'var(--type-helper)' }}>{ecError}</span>}
              </div>
              <div style={{ display: 'flex', gap: 8, justifyContent: 'flex-end', flexWrap: 'wrap' }}>
                <button type="button" className="btn btn--secondary btn--sm" onClick={() => { setEcTarget(null); setEcError(''); }}>Hủy</button>
                <button id="btn-send-email-change" type="submit" className="btn btn--primary btn--sm" disabled={busy}>
                  <Mail size={14} /> Gửi liên kết xác nhận
                </button>
              </div>
            </form>
          )}

          <div className="data-table-wrapper">
            <table className="data-table">
              <thead>
                <tr><th>Phụ huynh</th><th>Email hiện tại</th><th>Học sinh</th><th>Đổi email đang chờ xác nhận</th><th /></tr>
              </thead>
              <tbody>
                {ecGuardians.map((g) => (
                  <tr key={g.guardianId}>
                    <td><strong>{g.fullName}</strong></td>
                    <td style={{ wordBreak: 'break-all' }}>{g.currentEmail}</td>
                    <td>{g.students.join(', ')}</td>
                    <td style={{ wordBreak: 'break-all' }}>{g.pendingNewEmail ?? '-'}</td>
                    <td>
                      <div style={{ display: 'flex', gap: 6, flexWrap: 'wrap' }}>
                        <button
                          type="button"
                          className="btn btn--secondary btn--sm"
                          onClick={() => {
                            setEcTarget(g);
                            setEcNewEmail('');
                            setEcError('');
                          }}
                        >
                          <Mail size={14} /> Đổi email
                        </button>
                        {g.pendingNewEmail && (
                          <button
                            type="button"
                            className="btn btn--secondary btn--sm"
                            disabled={busy}
                            onClick={() => void changeEmail(g, g.pendingNewEmail ?? '')}
                          >
                            <RefreshCw size={14} /> Gửi lại liên kết
                          </button>
                        )}
                      </div>
                    </td>
                  </tr>
                ))}
                {ecGuardians.length === 0 && <tr><td colSpan={5}>Không có phụ huynh đã có tài khoản phù hợp.</td></tr>}
              </tbody>
            </table>
          </div>
          <PaginationBar
            pageIndex={ecGuardiansPage}
            pageSize={15}
            totalCount={ecGuardiansTotal}
            onPageChange={(p) => {
              setEcGuardiansPage(p);
              void loadEmailChangeData(ecSearch, p);
            }}
            itemLabel="phụ huynh"
          />
        </section>
      )}
    </div>
  );
}
