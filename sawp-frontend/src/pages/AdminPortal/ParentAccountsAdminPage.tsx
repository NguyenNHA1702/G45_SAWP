import { useCallback, useEffect, useState } from 'react';
import { useSearchParams } from 'react-router';
import toast from 'react-hot-toast';
import { Check, ListChecks, Mail, Search, X } from 'lucide-react';
import { accountRequestApi } from '../../services/implementations/accountRequestApi';
import { PaginationBar } from '../../components/common/PaginationBar';
import { asApiError, stripSpecCodes } from '../../utils/apiError';
import { formatViDateTime } from '../../utils/date';
import {
  EMAIL_CHANGE_STATUS,
  PARENT_ACCOUNT_STATUS,
  SOURCE_LABEL,
  type EmailChangeRequestDto,
  type ParentAccountRowDto,
} from '../../types/accountRequest.types';
import { CustomSelect } from '../../components/common/CustomSelect';

const showError = (err: unknown) => {
  const e = asApiError(err);
  toast.error(e.errors?.[0] ?? e.message);
};

/**
 * Parent accounts for the System Administrator (OVR-25): a read-only list of the Parent accounts Office Staff created
 * (who, when, from which guardian record, status). There is no approval; the Administrator disables a wrong account in
 * User Account Management and reads the audit log. The second tab holds the Parent email change requests (BR-69).
 */
export default function ParentAccountsAdminPage() {
  const [params] = useSearchParams();
  const [tab, setTab] = useState<'accounts' | 'email-change'>(() =>
    params.get('tab') === 'email-change' ? 'email-change' : 'accounts'
  );
  const [busy, setBusy] = useState(false);

  const [search, setSearch] = useState('');
  const [rows, setRows] = useState<ParentAccountRowDto[]>([]);
  const [totalCount, setTotalCount] = useState(0);
  const [pageIndex, setPageIndex] = useState(1);

  const [emailStatus, setEmailStatus] = useState('');
  const [emailReqs, setEmailReqs] = useState<EmailChangeRequestDto[]>([]);
  const [emailTotal, setEmailTotal] = useState(0);
  const [emailPage, setEmailPage] = useState(1);

  const loadEmailReqs = useCallback(async (s?: string, page = 1) => {
    try {
      const res = await accountRequestApi.reviewEmailChangePaged(s || undefined, undefined, page, 15);
      if (res.data) {
        setEmailReqs(res.data.items);
        setEmailTotal(res.data.totalCount);
      }
    } catch (err) {
      showError(err);
    }
  }, []);

  const loadRows = useCallback(async (q?: string, page = 1) => {
    try {
      const res = await accountRequestApi.createdPaged(q, page, 20);
      if (res.data) {
        setRows(res.data.items);
        setTotalCount(res.data.totalCount);
      }
    } catch (err) {
      showError(err);
    }
  }, []);

  useEffect(() => {
    void loadRows();
    void loadEmailReqs();
  }, [loadRows, loadEmailReqs]);

  return (
    <div className="container pop-in" style={{ display: 'flex', flexDirection: 'column', gap: 16 }}>
      <header>
        <h1 style={{ margin: '0 0 4px' }}>Tài khoản phụ huynh</h1>
        <p style={{ margin: 0, color: 'var(--text-secondary)' }}>
          Giáo vụ tạo tài khoản phụ huynh từ hồ sơ người giám hộ, sau khi đối chiếu email với phiếu nhập học. Danh sách
          này chỉ để theo dõi; tài khoản sai được khóa trong Quản lý tài khoản.
        </p>
      </header>

      <div style={{ display: 'flex', gap: 8, flexWrap: 'wrap' }} role="tablist">
        <button
          role="tab"
          aria-selected={tab === 'accounts'}
          className={`btn btn--sm ${tab === 'accounts' ? 'btn--primary' : 'btn--secondary'}`}
          onClick={() => setTab('accounts')}
        >
          <ListChecks size={14} /> Tài khoản Giáo vụ đã tạo
        </button>
        <button
          role="tab"
          aria-selected={tab === 'email-change'}
          className={`btn btn--sm ${tab === 'email-change' ? 'btn--primary' : 'btn--secondary'}`}
          onClick={() => {
            setTab('email-change');
            void loadEmailReqs(emailStatus, emailPage);
          }}
        >
          <Mail size={14} /> Yêu cầu đổi email Phụ huynh
        </button>
      </div>

      {tab === 'accounts' && (
        <section className="card" aria-label="Tài khoản Giáo vụ đã tạo" style={{ display: 'flex', flexDirection: 'column', gap: 12 }}>
          <form
            style={{ display: 'flex', gap: 8, flexWrap: 'wrap' }}
            onSubmit={(e) => {
              e.preventDefault();
              setPageIndex(1);
              void loadRows(search, 1);
            }}
          >
            <input className="input" style={{ flex: '1 1 240px' }} placeholder="Tìm theo người giám hộ, email hoặc người tạo"
              aria-label="Tìm tài khoản đã tạo" value={search} onChange={(e) => setSearch(e.target.value)} />
            <button type="submit" className="btn btn--secondary btn--sm"><Search size={15} /> Tìm</button>
          </form>
          <div className="data-table-wrapper">
            <table className="data-table">
              <thead>
                <tr><th>Ngày tạo</th><th>Người tạo</th><th>Nguồn</th><th>Người giám hộ</th><th>Email</th><th>Học sinh</th><th>Trạng thái</th><th>Lý do</th></tr>
              </thead>
              <tbody>
                {rows.map((row) => (
                  <tr key={row.itemId}>
                    <td>{formatViDateTime(row.createdAt)}</td>
                    <td>{row.createdByName}</td>
                    <td>{SOURCE_LABEL[row.source]}</td>
                    <td>{row.guardianName}</td>
                    <td style={{ wordBreak: 'break-all' }}>{row.currentEmail || row.email || '-'}</td>
                    <td>{row.students.join(', ')}</td>
                    <td><span className={PARENT_ACCOUNT_STATUS[row.status].badge}>{PARENT_ACCOUNT_STATUS[row.status].label}</span></td>
                    <td>{stripSpecCodes(row.reason ?? '')}</td>
                  </tr>
                ))}
                {rows.length === 0 && <tr><td colSpan={8}>Chưa có tài khoản phụ huynh nào được tạo.</td></tr>}
              </tbody>
            </table>
          </div>
          <PaginationBar
            pageIndex={pageIndex}
            pageSize={20}
            totalCount={totalCount}
            onPageChange={(p) => {
              setPageIndex(p);
              void loadRows(search, p);
            }}
            itemLabel="tài khoản"
          />
        </section>
      )}

      {tab === 'email-change' && (
        <section className="card" aria-label="Danh sách yêu cầu đổi email phụ huynh" style={{ display: 'flex', flexDirection: 'column', gap: 12 }}>
          <div>
            <CustomSelect
              className="select"
              aria-label="Lọc trạng thái đổi email"
              value={emailStatus}
              onChange={(e) => {
                setEmailStatus(e.target.value);
                setEmailPage(1);
                void loadEmailReqs(e.target.value, 1);
              }}
            >
              <option value="">Tất cả trạng thái</option>
              {(Object.keys(EMAIL_CHANGE_STATUS) as EmailChangeRequestDto['status'][]).map((s) => (
                <option key={s} value={s}>{EMAIL_CHANGE_STATUS[s].label}</option>
              ))}
            </CustomSelect>
          </div>
          <div className="data-table-wrapper desktop-table-wrap">
            <table className="data-table">
              <thead>
                <tr>
                  <th>Phụ huynh</th>
                  <th>Email cũ</th>
                  <th>Email mới</th>
                  <th>Lý do / Người gửi</th>
                  <th>Trạng thái</th>
                  <th>Thao tác</th>
                </tr>
              </thead>
              <tbody>
                {emailReqs.map((r) => (
                  <tr key={r.id}>
                    <td><strong>{r.targetFullName}</strong></td>
                    <td>{r.oldEmail}</td>
                    <td><strong>{r.newEmail}</strong></td>
                    <td>
                      <div>{r.reason}</div>
                      <div style={{ fontSize: 'var(--type-helper)', color: 'var(--text-secondary)' }}>Gửi bởi {r.requestedByName}</div>
                    </td>
                    <td>
                      <span className={EMAIL_CHANGE_STATUS[r.status].badge}>{EMAIL_CHANGE_STATUS[r.status].label}</span>
                      {r.reviewNote && <div style={{ fontSize: 'var(--type-helper)', marginTop: 2 }}>{r.reviewNote}</div>}
                    </td>
                    <td>
                      {r.status === 'Pending' && (
                        <div style={{ display: 'flex', gap: 6, flexWrap: 'wrap' }}>
                          <button
                            type="button"
                            className="btn btn--primary btn--sm"
                            disabled={busy}
                            onClick={async () => {
                              setBusy(true);
                              try {
                                const res = await accountRequestApi.decideEmailChange(r.id, { approve: true });
                                toast.success(res.message || 'Đã duyệt và gửi link xác nhận.');
                                void loadEmailReqs(emailStatus, emailPage);
                              } catch (err) {
                                showError(err);
                              } finally {
                                setBusy(false);
                              }
                            }}
                          >
                            <Check size={14} /> Duyệt & Gửi link
                          </button>
                          <button
                            type="button"
                            className="btn btn--secondary btn--sm"
                            disabled={busy}
                            onClick={async () => {
                              const rejectReason = window.prompt('Nhập lý do từ chối yêu cầu đổi email:');
                              if (!rejectReason?.trim()) return;
                              setBusy(true);
                              try {
                                const res = await accountRequestApi.decideEmailChange(r.id, { approve: false, rejectReason: rejectReason.trim() });
                                toast.success(res.message || 'Đã từ chối yêu cầu.');
                                void loadEmailReqs(emailStatus, emailPage);
                              } catch (err) {
                                showError(err);
                              } finally {
                                setBusy(false);
                              }
                            }}
                          >
                            <X size={14} /> Từ chối
                          </button>
                        </div>
                      )}
                      {(r.status === 'Approved' || r.status === 'EmailFailed') && (
                        <button
                          type="button"
                          className="btn btn--secondary btn--sm"
                          disabled={busy}
                          onClick={async () => {
                            try {
                              const res = await accountRequestApi.resendEmailChangeLink(r.id);
                              toast.success(res.message || 'Đã gửi lại liên kết xác nhận.');
                            } catch (err) {
                              showError(err);
                            }
                          }}
                        >
                          <Mail size={14} /> Gửi lại link
                        </button>
                      )}
                    </td>
                  </tr>
                ))}
                {emailReqs.length === 0 && <tr><td colSpan={6}>Không có yêu cầu đổi email nào.</td></tr>}
              </tbody>
            </table>
          </div>
          <div className="mobile-card-list">
            {emailReqs.map((r) => (
              <div key={r.id} className="mobile-item-card">
                <div className="mobile-item-card__head">
                  <strong style={{ fontSize: 'var(--type-body)' }}>{r.targetFullName}</strong>
                  <span className={EMAIL_CHANGE_STATUS[r.status].badge} style={{ flexShrink: 0 }}>{EMAIL_CHANGE_STATUS[r.status].label}</span>
                </div>
                <div style={{ fontSize: 'var(--type-helper)', display: 'flex', flexDirection: 'column', gap: 4 }}>
                  <div style={{ wordBreak: 'break-all' }}><strong>Email cũ:</strong> {r.oldEmail}</div>
                  <div style={{ wordBreak: 'break-all' }}><strong>Email mới:</strong> {r.newEmail}</div>
                  <div><strong>Lý do:</strong> {r.reason}</div>
                  <div style={{ fontSize: 'var(--type-helper)', color: 'var(--text-secondary)' }}>Gửi bởi {r.requestedByName}</div>
                  {r.reviewNote && <div style={{ fontSize: 'var(--type-helper)' }}>Ghi chú: {r.reviewNote}</div>}
                </div>
                {(r.status === 'Pending' || r.status === 'Approved' || r.status === 'EmailFailed') && (
                  <div className="mobile-item-card__foot" style={{ justifyContent: 'flex-start' }}>
                    {r.status === 'Pending' && (
                      <>
                        <button
                          type="button"
                          className="btn btn--primary btn--sm"
                          disabled={busy}
                          onClick={async () => {
                            setBusy(true);
                            try {
                              const res = await accountRequestApi.decideEmailChange(r.id, { approve: true });
                              toast.success(res.message || 'Đã duyệt và gửi link xác nhận.');
                              void loadEmailReqs(emailStatus, emailPage);
                            } catch (err) {
                              showError(err);
                            } finally {
                              setBusy(false);
                            }
                          }}
                        >
                          <Check size={14} /> Duyệt & Gửi link
                        </button>
                        <button
                          type="button"
                          className="btn btn--secondary btn--sm"
                          disabled={busy}
                          onClick={async () => {
                            const rejectReason = window.prompt('Nhập lý do từ chối yêu cầu đổi email:');
                            if (!rejectReason?.trim()) return;
                            setBusy(true);
                            try {
                              const res = await accountRequestApi.decideEmailChange(r.id, { approve: false, rejectReason: rejectReason.trim() });
                              toast.success(res.message || 'Đã từ chối yêu cầu.');
                              void loadEmailReqs(emailStatus, emailPage);
                            } catch (err) {
                              showError(err);
                            } finally {
                              setBusy(false);
                            }
                          }}
                        >
                          <X size={14} /> Từ chối
                        </button>
                      </>
                    )}
                    {(r.status === 'Approved' || r.status === 'EmailFailed') && (
                      <button
                        type="button"
                        className="btn btn--secondary btn--sm"
                        disabled={busy}
                        onClick={async () => {
                          try {
                            const res = await accountRequestApi.resendEmailChangeLink(r.id);
                            toast.success(res.message || 'Đã gửi lại liên kết xác nhận.');
                          } catch (err) {
                            showError(err);
                          }
                        }}
                      >
                        <Mail size={14} /> Gửi lại link
                      </button>
                    )}
                  </div>
                )}
              </div>
            ))}
            {emailReqs.length === 0 && (
              <div className="mobile-item-card" style={{ textAlign: 'center', color: 'var(--text-secondary)' }}>
                Không có yêu cầu đổi email nào.
              </div>
            )}
          </div>
          <PaginationBar
            pageIndex={emailPage}
            pageSize={15}
            totalCount={emailTotal}
            onPageChange={(p) => {
              setEmailPage(p);
              void loadEmailReqs(emailStatus, p);
            }}
            itemLabel="yêu cầu"
          />
        </section>
      )}
    </div>
  );
}
