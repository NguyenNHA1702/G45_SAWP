import { useCallback, useEffect, useState } from 'react';
import { useSearchParams } from 'react-router';
import toast from 'react-hot-toast';
import { ListChecks, Mail, RefreshCw, Search, UserCheck, UserPlus } from 'lucide-react';
import { accountRequestApi } from '../../services/implementations/accountRequestApi';
import { PaginationBar } from '../../components/common/PaginationBar';
import { ConfirmDialog } from '../../components/common/ConfirmDialog';
import { asApiError, stripSpecCodes } from '../../utils/apiError';
import { formatViDateTime } from '../../utils/date';
import { SYSTEM_MESSAGES } from '../../constants/messages';
import {
  EMAIL_CHANGE_STATUS,
  PARENT_ACCOUNT_STATUS,
  type AccountRequestRowCheckDto,
  type CreateParentAccountsResultDto,
  type EmailChangeRequestDto,
  type GuardianWithAccountDto,
  type GuardianWithoutAccountDto,
  type ParentAccountRowDto,
} from '../../types/accountRequest.types';

type Tab = 'guardians' | 'created' | 'email-change';

/** Where the guardians of a creation were selected (UC-67 step 1). */
type Source = 'Manual' | 'Import';

/** The guardians being created, after the checks of step 3 and before the confirmation of step 4. */
interface PendingCreation {
  rows: AccountRequestRowCheckDto[];
  source: Source;
  sourceReference?: string;
}

/** The placeholder for a number in MSG325. */
const COUNT_PLACEHOLDER = '{số lượng}';

/** The placeholders of MSG139 ("{họ tên}: {lý do} – không tạo tài khoản."). */
const NAME_PLACEHOLDER = '{họ tên}';
const REASON_PLACEHOLDER = '{lý do}';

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
  let reasonText = stripSpecCodes(reason ?? '');
  if (reasonText.endsWith('.')) {
    reasonText = reasonText.slice(0, -1);
  }
  return SYSTEM_MESSAGES.MSG139.content
    .replace(NAME_PLACEHOLDER, fullName)
    .replace(REASON_PLACEHOLDER, reasonText);
}

/**
 * UC-67 Create Parent Accounts (Office Staff, OVR-25): select guardians on "Phụ huynh chưa có tài khoản", check them,
 * confirm against the enrolment form (MSG325) and create the accounts, each row on its own (BR-67). "Tài khoản đã tạo"
 * follows up the accounts created (A1) and resends activation links (A2). No request and no approval.
 * The last tab holds the Parent email change requests (BR-69).
 */
export default function AccountRequestsPage() {
  const [params, setParams] = useSearchParams();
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

  // Email change request tab (BR-69, UC-11)
  const [ecSearch, setEcSearch] = useState('');
  const [ecGuardians, setEcGuardians] = useState<GuardianWithAccountDto[]>([]);
  const [ecGuardiansTotal, setEcGuardiansTotal] = useState(0);
  const [ecGuardiansPage, setEcGuardiansPage] = useState(1);
  const [ecRequests, setEcRequests] = useState<EmailChangeRequestDto[]>([]);
  const [ecReqTotal, setEcReqTotal] = useState(0);
  const [ecReqPage, setEcReqPage] = useState(1);
  const [ecTarget, setEcTarget] = useState<GuardianWithAccountDto | null>(null);
  const [ecNewEmail, setEcNewEmail] = useState('');
  const [ecReason, setEcReason] = useState('');

  const loadEmailChangeData = useCallback(async (q?: string, gPage = 1, rPage = 1) => {
    try {
      const [gRes, rRes] = await Promise.all([
        accountRequestApi.guardiansWithAccountPaged(q, gPage, 15),
        accountRequestApi.myEmailChangePaged(rPage, 15),
      ]);
      if (gRes.data) {
        setEcGuardians(gRes.data.items);
        setEcGuardiansTotal(gRes.data.totalCount);
      }
      if (rRes.data) {
        setEcRequests(rRes.data.items);
        setEcReqTotal(rRes.data.totalCount);
      }
    } catch (err) {
      showError(err);
    }
  }, []);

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

  // Entry points (step 1): ?guardianIds=1,2&source=Import&ref=… from the import result or a student's guardians,
  // ?tab=created or ?tab=email-change from a link
  useEffect(() => {
    const ids = (params.get('guardianIds') ?? '').split(',').map(Number).filter((n) => n > 0);
    const tabParam = params.get('tab');
    if (ids.length > 0) {
      const source: Source = params.get('source') === 'Import' ? 'Import' : 'Manual';
      void loadGuardians();
      void prepare(ids, source, params.get('ref') ?? undefined);
    } else if (tabParam === 'created') {
      setTab('created');
      void loadCreated();
    } else if (tabParam === 'email-change') {
      setTab('email-change');
      void loadEmailChangeData();
    } else {
      void loadGuardians();
    }
  }, [params, prepare, loadGuardians, loadCreated, loadEmailChangeData]);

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

  /** A2: resend the activation link, to a corrected email if Office Staff change it (UC-11 A1). */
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
          onClick={() => { setTab('email-change'); void loadEmailChangeData(ecSearch, 1, 1); }}>
          <Mail size={15} /> Yêu cầu đổi email Phụ huynh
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
          <p style={{ margin: 0 }}>{SYSTEM_MESSAGES.MSG325.content.replace(COUNT_PLACEHOLDER, String(passingCount))}</p>
          <ul aria-label="Người giám hộ sẽ được tạo tài khoản" style={{ margin: 0, paddingLeft: 20 }}>
            {pending?.rows.filter((r) => r.passed).map((r) => (
              <li key={r.guardianId} style={{ wordBreak: 'break-word' }}>{r.fullName} – {r.email}</li>
            ))}
          </ul>
          {failingRows.length > 0 && (
            <div aria-label="Người giám hộ không được tạo tài khoản" style={{ color: 'var(--text-warning)', fontSize: 'var(--type-helper)' }}>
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
                    <td>{stripSpecCodes(row.reason ?? '')}</td>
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
                          title={stripSpecCodes(g.checkMessage)}
                          style={{
                            display: '-webkit-box', WebkitLineClamp: 2, WebkitBoxOrient: 'vertical', overflow: 'hidden',
                            maxWidth: 260, fontSize: 'var(--type-helper)', color: 'var(--text-warning)', lineHeight: 1.4,
                          }}
                        >
                          {stripSpecCodes(g.checkMessage)}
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
                    <div style={{ fontSize: 'var(--type-helper)', color: 'var(--text-warning)' }}><strong>Kiểm tra:</strong> {stripSpecCodes(g.checkMessage)}</div>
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
                      <td>{stripSpecCodes(row.reason ?? '')}</td>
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
        <div style={{ display: 'flex', flexDirection: 'column', gap: 16 }}>
          <section className="card" style={{ display: 'flex', flexDirection: 'column', gap: 12 }}>
            <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', flexWrap: 'wrap', gap: 8 }}>
              <h2 style={{ margin: 0, fontSize: 'var(--type-heading-2)' }}>Phụ huynh đã có tài khoản</h2>
              <form
                style={{ display: 'flex', gap: 8 }}
                onSubmit={(e) => {
                  e.preventDefault();
                  setEcGuardiansPage(1);
                  void loadEmailChangeData(ecSearch, 1, ecReqPage);
                }}
              >
                <div style={{ position: 'relative' }}>
                  <Search size={14} style={{ position: 'absolute', left: 10, top: '50%', transform: 'translateY(-50%)', color: 'var(--text-secondary)' }} />
                  <input
                    className="input"
                    style={{ paddingLeft: 30, minWidth: 240 }}
                    placeholder="Tìm phụ huynh, email, học sinh..."
                    value={ecSearch}
                    onChange={(e) => setEcSearch(e.target.value)}
                  />
                </div>
                <button type="submit" className="btn btn--secondary btn--sm">Tìm</button>
              </form>
            </div>

            {ecTarget && (
              <form
                className="card"
                style={{ background: '#FFFBEB', border: '2px solid var(--color-fg)', display: 'flex', flexDirection: 'column', gap: 10 }}
                onSubmit={async (e) => {
                  e.preventDefault();
                  if (!ecNewEmail.trim() || ecReason.trim().length < 5) {
                    toast.error('Vui lòng nhập email mới hợp lệ và lý do từ 5 ký tự trở lên.');
                    return;
                  }
                  setBusy(true);
                  try {
                    const res = await accountRequestApi.createEmailChange({
                      guardianId: ecTarget.guardianId,
                      newEmail: ecNewEmail.trim(),
                      reason: ecReason.trim(),
                    });
                    toast.success(res.message || 'Đã gửi yêu cầu đổi email tới Quản trị viên.');
                    setEcTarget(null);
                    setEcNewEmail('');
                    setEcReason('');
                    void loadEmailChangeData(ecSearch, ecGuardiansPage, 1);
                  } catch (err) {
                    showError(err);
                  } finally {
                    setBusy(false);
                  }
                }}
              >
                <strong>Đề xuất đổi email cho: {ecTarget.fullName} (Hiện tại: {ecTarget.currentEmail})</strong>
                <div style={{ display: 'flex', gap: 10, flexWrap: 'wrap' }}>
                  <input
                    type="email"
                    className="input"
                    style={{ flex: '1 1 220px' }}
                    placeholder="Địa chỉ email mới *"
                    value={ecNewEmail}
                    onChange={(e) => setEcNewEmail(e.target.value)}
                  />
                  <input
                    type="text"
                    className="input"
                    style={{ flex: '2 1 280px' }}
                    placeholder="Lý do đổi email (vd: Phụ huynh mất quyền truy cập email cũ) *"
                    value={ecReason}
                    onChange={(e) => setEcReason(e.target.value)}
                  />
                </div>
                <div style={{ display: 'flex', gap: 8, justifyContent: 'flex-end' }}>
                  <button type="button" className="btn btn--secondary btn--sm" onClick={() => setEcTarget(null)}>Hủy</button>
                  <button type="submit" className="btn btn--primary btn--sm" disabled={busy}>Gửi Admin duyệt</button>
                </div>
              </form>
            )}

            <div className="data-table-wrapper">
              <table className="data-table">
                <thead>
                  <tr><th>Phụ huynh</th><th>Email hiện tại</th><th>Học sinh</th><th>Trạng thái TK</th><th /></tr>
                </thead>
                <tbody>
                  {ecGuardians.map((g) => (
                    <tr key={g.guardianId}>
                      <td><strong>{g.fullName}</strong></td>
                      <td>{g.currentEmail}</td>
                      <td>{g.students.join(', ')}</td>
                      <td>{g.accountStatus}</td>
                      <td>
                        <button
                          type="button"
                          className="btn btn--secondary btn--sm"
                          disabled={g.hasPendingEmailChange}
                          onClick={() => {
                            setEcTarget(g);
                            setEcNewEmail('');
                            setEcReason('');
                          }}
                        >
                          <Mail size={14} /> {g.hasPendingEmailChange ? 'Đang chờ duyệt' : 'Đề xuất đổi email'}
                        </button>
                      </td>
                    </tr>
                  ))}
                  {ecGuardians.length === 0 && <tr><td colSpan={5}>Không có phụ huynh đã cấp tài khoản phù hợp.</td></tr>}
                </tbody>
              </table>
            </div>
            <PaginationBar
              pageIndex={ecGuardiansPage}
              pageSize={15}
              totalCount={ecGuardiansTotal}
              onPageChange={(p) => {
                setEcGuardiansPage(p);
                void loadEmailChangeData(ecSearch, p, ecReqPage);
              }}
              itemLabel="phụ huynh"
            />
          </section>

          <section className="card" style={{ display: 'flex', flexDirection: 'column', gap: 12 }}>
            <h2 style={{ margin: 0, fontSize: 'var(--type-heading-2)' }}>Yêu cầu đổi email tôi đã gửi</h2>
            <div className="data-table-wrapper">
              <table className="data-table">
                <thead>
                  <tr><th>Phụ huynh</th><th>Email cũ → Email mới</th><th>Lý do</th><th>Trạng thái</th><th /></tr>
                </thead>
                <tbody>
                  {ecRequests.map((r) => (
                    <tr key={r.id}>
                      <td><strong>{r.targetFullName}</strong></td>
                      <td>{r.oldEmail} → <strong>{r.newEmail}</strong></td>
                      <td>{r.reason}</td>
                      <td>
                        <span className={EMAIL_CHANGE_STATUS[r.status].badge}>{EMAIL_CHANGE_STATUS[r.status].label}</span>
                        {r.reviewNote && <div style={{ fontSize: 'var(--type-helper)', marginTop: 2 }}>{r.reviewNote}</div>}
                      </td>
                      <td>
                        {(r.status === 'Approved' || r.status === 'EmailFailed') && (
                          <button
                            type="button"
                            className="btn btn--secondary btn--sm"
                            onClick={async () => {
                              try {
                                const res = await accountRequestApi.resendEmailChangeLink(r.id);
                                toast.success(res.message || 'Đã gửi lại liên kết xác nhận.');
                              } catch (err) {
                                showError(err);
                              }
                            }}
                          >
                            <RefreshCw size={14} /> Gửi lại link
                          </button>
                        )}
                      </td>
                    </tr>
                  ))}
                  {ecRequests.length === 0 && <tr><td colSpan={5}>Chưa có yêu cầu đổi email nào.</td></tr>}
                </tbody>
              </table>
            </div>
            <PaginationBar
              pageIndex={ecReqPage}
              pageSize={15}
              totalCount={ecReqTotal}
              onPageChange={(p) => {
                setEcReqPage(p);
                void loadEmailChangeData(ecSearch, ecGuardiansPage, p);
              }}
              itemLabel="yêu cầu"
            />
          </section>
        </div>
      )}
    </div>
  );
}
