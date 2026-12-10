import { useCallback, useEffect, useState } from 'react';
import toast from 'react-hot-toast';
import { Search } from 'lucide-react';
import { accountRequestApi } from '../../services/implementations/accountRequestApi';
import { PaginationBar } from '../../components/common/PaginationBar';
import { asApiError, stripSpecCodes } from '../../utils/apiError';
import { formatViDateTime } from '../../utils/date';
import { PARENT_ACCOUNT_STATUS, SOURCE_LABEL, type ParentAccountRowDto } from '../../types/accountRequest.types';

const showError = (err: unknown) => {
  const e = asApiError(err);
  toast.error(e.errors?.[0] ?? e.message);
};

/**
 * Parent accounts for the System Administrator (OVR-25): a read-only list of the Parent accounts Office Staff created
 * (who, when, from which guardian record, status). There is no approval; the Administrator disables a wrong account in
 * User Account Management and reads the audit log. Office Staff also change a Parent's email with no review (OVR-21).
 */
export default function ParentAccountsAdminPage() {
  const [search, setSearch] = useState('');
  const [rows, setRows] = useState<ParentAccountRowDto[]>([]);
  const [totalCount, setTotalCount] = useState(0);
  const [pageIndex, setPageIndex] = useState(1);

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
  }, [loadRows]);

  return (
    <div className="container pop-in" style={{ display: 'flex', flexDirection: 'column', gap: 16 }}>
      <header>
        <h1 style={{ margin: '0 0 4px' }}>Tài khoản phụ huynh</h1>
        <p style={{ margin: 0, color: 'var(--text-secondary)' }}>
          Giáo vụ tạo tài khoản phụ huynh từ hồ sơ người giám hộ, sau khi đối chiếu email với phiếu nhập học, và đổi email
          đăng nhập của phụ huynh khi cần. Danh sách này chỉ để theo dõi; tài khoản sai được khóa trong Quản lý tài khoản.
        </p>
      </header>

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
    </div>
  );
}
