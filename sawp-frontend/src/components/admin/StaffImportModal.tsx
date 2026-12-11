import React, { useRef, useState } from 'react';
import { CheckCircle2, Download, FileSpreadsheet, UploadCloud } from 'lucide-react';
import toast from 'react-hot-toast';
import { GeometricModal } from '../common/GeometricModal';
import { adminApi } from '../../services/implementations/adminApi';
import type { StaffImportResultDto, StaffImportRowDto } from '../../types/import.types';
import { ImportDownloads, OutcomeBadge, OutcomeFilterBar, RowMessageList } from '../import/ImportResultParts';
import { useConfirm } from '../../contexts/ConfirmContext';
import { getSystemMessage } from '../../constants/messages';
import { isRefused, plannedNote, saveBlob, type OutcomeFilter } from '../../utils/importResult';

interface StaffImportModalProps {
  open: boolean;
  onClose: () => void;
  onImported: () => void;
}

const apiErrorText = (err: unknown, fallback: string) => {
  const data = (err as { response?: { data?: { message?: string; errors?: string[] } } })?.response?.data;
  return data?.errors?.[0] || data?.message || fallback;
};

// Import workflow: planned redesign, see docs/import-workflow-redesign.md. Do not change the import flow, its
// validation messages or its result model unless the team agreed on the task; keep the rules listed there.
/**
 * Staff account import (design C): download the template, preview every row with its result, download the refused
 * rows to fix, then confirm. Accounts are created Disabled (OVR-07) unless "Bật tài khoản ngay" is ticked.
 */
export const StaffImportModal: React.FC<StaffImportModalProps> = ({ open, onClose, onImported }) => {
  const fileInputRef = useRef<HTMLInputElement>(null);
  const confirm = useConfirm();
  const [file, setFile] = useState<File | null>(null);
  const [rows, setRows] = useState<StaffImportRowDto[]>([]);
  const [filter, setFilter] = useState<OutcomeFilter>('All');
  const [enableNow, setEnableNow] = useState(false);
  // BR-77: warnings do not refuse a row, but they are acknowledged before the file is confirmed
  const [warningsAcknowledged, setWarningsAcknowledged] = useState(false);
  const [busy, setBusy] = useState(false);
  const [result, setResult] = useState<StaffImportResultDto | null>(null);
  // File-level errors (wrong template header, empty sheet, unreadable file): listed on the page, not only in a toast
  const [fileErrors, setFileErrors] = useState<string[]>([]);

  const validRows = rows.filter((r) => !isRefused(r.outcome));
  const refusedRows = rows.filter((r) => isRefused(r.outcome));
  const shownRows = filter === 'All' ? rows : rows.filter((r) => r.outcome === filter);
  const rowsWithMessages = shownRows.filter((r) => r.messages.length > 0);
  const rowsWithWarnings = rows.filter((r) => r.messages.some((m) => m.severity === 'Warning'));
  const hasWarnings = rowsWithWarnings.length > 0;
  // The list under the table holds errors, warnings or both: its heading says which
  let messagesHeading = 'Cảnh báo theo dòng';
  if (refusedRows.length > 0 && hasWarnings) {
    messagesHeading = 'Lỗi và cảnh báo theo dòng';
  } else if (refusedRows.length > 0) {
    messagesHeading = 'Chi tiết lỗi theo dòng';
  }

  const reset = () => {
    setFile(null);
    setRows([]);
    setFilter('All');
    setEnableNow(false);
    setWarningsAcknowledged(false);
    setResult(null);
    setFileErrors([]);
    if (fileInputRef.current) fileInputRef.current.value = '';
  };

  const handleClose = () => {
    reset();
    onClose();
  };

  const handleTemplate = async () => {
    try {
      saveBlob(await adminApi.downloadStaffImportTemplate(), 'Mau_Nhan_Su_SAWP.xlsx');
    } catch {
      toast.error('Không tải được tệp mẫu.');
    }
  };

  const handleFile = async (e: React.ChangeEvent<HTMLInputElement>) => {
    const chosen = e.target.files?.[0];
    // Reset the input so that choosing the same file again (after fixing it in Excel) previews it again
    e.target.value = '';
    if (!chosen) return;
    if (!chosen.name.toLowerCase().endsWith('.xlsx')) {
      toast.error('Vui lòng chọn tệp Excel định dạng .xlsx!');
      return;
    }
    setFile(chosen);
    setResult(null);
    setRows([]);
    setWarningsAcknowledged(false);
    setFileErrors([]);
    setBusy(true);
    try {
      const res = await adminApi.previewStaffImport(chosen);
      if (res.success && res.data) {
        setRows(res.data);
        setFilter('All');
        const refused = res.data.filter((r) => isRefused(r.outcome)).length;
        if (refused > 0) {
          toast.error(`${refused} dòng có lỗi và sẽ không được nhập. Lỗi cần sửa được liệt kê dưới bảng.`, { duration: 8000 });
        }
      } else {
        setRows([]);
        toast.error(res.errors?.[0] || res.message || 'Không đọc được tệp Excel.');
        setFileErrors(res.errors ?? []);
      }
    } catch (err) {
      setRows([]);
      toast.error(apiErrorText(err, 'Không đọc được tệp Excel.'));
      const errors = (err as { response?: { data?: { errors?: string[] } } })?.response?.data?.errors ?? [];
      setFileErrors(errors.length > 0 ? errors : [apiErrorText(err, 'Không đọc được tệp Excel.')]);
    } finally {
      setBusy(false);
    }
  };

  // Before confirming: every row with its check result, to review the whole file in Excel before anything is saved
  const handleDownloadCheckResult = async () => {
    try {
      const checked = rows.map((r) => ({ ...r, messages: [...r.messages, plannedNote(r.outcome, 'tạo tài khoản', refusedRows.length > 0)] }));
      saveBlob(await adminApi.downloadStaffInvalidRows(checked), 'Kiem_tra_nhan_su.xlsx');
    } catch {
      toast.error('Không tải được tệp kết quả kiểm tra.');
    }
  };

  const handleDownloadInvalid = async () => {
    try {
      saveBlob(await adminApi.downloadStaffInvalidRows(refusedRows), 'Nhan_su_dong_loi.xlsx');
    } catch {
      toast.error('Không tải được tệp các dòng lỗi.');
    }
  };

  // After confirming: every row of the file with its result (created, or why not), in the template with "Kết quả"
  const handleDownloadResult = async () => {
    if (!result) return;
    try {
      saveBlob(await adminApi.downloadStaffInvalidRows(result.rows), 'Ket_qua_nhap_nhan_su.xlsx');
    } catch {
      toast.error('Không tải được tệp kết quả.');
    }
  };

  const handleConfirm = async () => {
    // OVR-13 all or nothing: the file is confirmed only when no row is refused
    if (validRows.length === 0 || refusedRows.length > 0) {
      toast.error(
        refusedRows.length > 0
          ? `Tệp còn ${refusedRows.length} dòng lỗi: sửa rồi nhập lại toàn bộ tệp.`
          : 'Không có dòng hợp lệ nào để nhập!',
      );
      return;
    }
    if (hasWarnings && !warningsAcknowledged) {
      toast.error('Vui lòng đọc các cảnh báo và đánh dấu đã đọc trước khi nhập.');
      return;
    }
    // MSG65 (as for one account): enabling the accounts at once gives their roles access now, so the roles are named
    if (enableNow) {
      const roles = [...new Set(validRows.map((r) => r.role))].join(', ');
      const ok = await confirm({
        title: 'Bật tài khoản ngay',
        body: (getSystemMessage('MSG65')?.content || 'Bạn sắp kích hoạt tài khoản với vai trò "{vai trò}". Vui lòng xác nhận.')
          .replace('{vai trò}', roles) + `\n(${validRows.length} tài khoản)`,
      });
      if (!ok) return;
    }
    setBusy(true);
    try {
      const res = await adminApi.confirmStaffImport({ rows, enableNow, warningsAcknowledged });
      if (res.success && res.data) {
        setResult(res.data);
        setRows(res.data.rows);
        toast.success(`Đã tạo ${res.data.createdCount} tài khoản nhân sự.`);
        if (res.errors?.length) toast.error(res.errors[0], { duration: 8000 });
        onImported();
      } else {
        toast.error(res.errors?.[0] || res.message || 'Nhập dữ liệu thất bại.');
      }
    } catch (err) {
      toast.error(apiErrorText(err, 'Nhập dữ liệu thất bại.'));
      // All or nothing: the server refused the file (rows changed since the preview); show every row's reason
      const refused = (err as { response?: { data?: { data?: StaffImportResultDto } } })?.response?.data?.data;
      if (refused?.rows) setRows(refused.rows);
    } finally {
      setBusy(false);
    }
  };

  return (
    <GeometricModal
      open={open}
      onClose={handleClose}
      title="Nhập tài khoản nhân sự từ Excel"
      badgeText="Nhập liệu hàng loạt"
      badgeColor="amber"
      icon={<FileSpreadsheet size={24} color="#1E293B" strokeWidth={2.5} />}
      iconBg="var(--color-tertiary)"
      maxWidth="xl"
    >
      <div style={{ display: 'flex', flexDirection: 'column', gap: 16 }}>
        <div style={{ display: 'flex', gap: 10, flexWrap: 'wrap', alignItems: 'center' }}>
          <button type="button" className="btn btn--secondary btn--sm" onClick={handleTemplate}>
            <Download size={14} /> Tải tệp mẫu
          </button>
          <button type="button" className="btn btn--primary btn--sm" onClick={() => fileInputRef.current?.click()} disabled={busy}>
            <UploadCloud size={14} /> {file ? `Chọn tệp khác (${file.name})` : 'Chọn tệp Excel (.xlsx)'}
          </button>
          <input ref={fileInputRef} type="file" accept=".xlsx" hidden onChange={handleFile} aria-label="Tệp nhân sự" />
        </div>
        <p style={{ margin: 0, fontSize: 'var(--type-helper)', color: 'var(--text-secondary)' }}>
          Vai trò ghi đúng một trong: Giáo viên; Giáo vụ / Văn phòng; Nhân viên Bếp / Bán trú; Ban Giám hiệu. Tài khoản phụ huynh
          do Giáo vụ tạo từ hồ sơ người giám hộ; tài khoản Quản trị hệ thống do đơn vị vận hành SAWP tạo, ngoài giao diện SAWP.
        </p>

        {fileErrors.length > 0 && (
          <div className="banner banner--danger" role="alert" data-testid="import-file-errors" style={{ fontSize: 'var(--type-helper)' }}>
            <strong>Tệp không được đọc, chưa có dòng nào được kiểm tra:</strong>
            <ul style={{ margin: '4px 0 0', paddingLeft: 18 }}>
              {fileErrors.map((e, i) => (
                <li key={i}>{e}</li>
              ))}
            </ul>
          </div>
        )}

        {rows.length > 0 && (
          <div style={{ display: 'flex', gap: 12, flexWrap: 'wrap', alignItems: 'center' }}>
            <span className="badge badge--mint">
              <CheckCircle2 size={14} /> Sẽ tạo: <strong>{result || refusedRows.length > 0 ? 0 : validRows.length}</strong>
            </span>
            <OutcomeFilterBar outcomes={rows.map((r) => r.outcome)} value={filter} onChange={setFilter} />
          </div>
        )}
        {rows.length > 0 && (
          <ImportDownloads
            confirmed={result !== null}
            refusedCount={refusedRows.length}
            onCheck={handleDownloadCheckResult}
            onRefused={handleDownloadInvalid}
            onResult={handleDownloadResult}
          />
        )}

        {refusedRows.length > 0 && result === null && (
          <div className="banner banner--warning" role="alert" style={{ display: 'flex', flexDirection: 'column', gap: 6, fontSize: 'var(--type-helper)' }}>
            <span>
              <strong>Tệp có {refusedRows.length} dòng lỗi: chưa tài khoản nào được tạo.</strong> Tải các dòng lỗi về, sửa các ô được
              tô màu theo cột "Kết quả" rồi nhập lại toàn bộ tệp.
            </span>
          </div>
        )}

        {rows.length > 0 && (
          <div className="data-table-wrapper" style={{ maxHeight: 300 }}>
            <table className="data-table" aria-label="Xem trước tệp nhân sự">
              <thead>
                <tr>
                  <th>Dòng</th>
                  <th>Kết quả</th>
                  <th>Họ và tên</th>
                  <th>Email</th>
                  <th>Vai trò</th>
                  <th>Mã nhân viên</th>
                </tr>
              </thead>
              <tbody>
                {shownRows.map((r) => (
                  <tr key={r.rowNumber}>
                    <td>{r.rowNumber}</td>
                    <td>
                      <OutcomeBadge outcome={r.outcome} />
                    </td>
                    <td>{r.fullName}</td>
                    <td>{r.email}</td>
                    <td>{r.role}</td>
                    <td>{r.staffCode || '-'}</td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        )}

        {rowsWithMessages.length > 0 && (
          <div
            className="banner banner--warning"
            data-testid="staff-import-messages"
            style={{ display: 'block', padding: '10px 14px', maxHeight: 180, overflowY: 'auto' }}
          >
            <strong style={{ fontSize: 'var(--type-helper)', color: 'var(--text-warning)' }}>
              {messagesHeading} ({rowsWithMessages.length} dòng):
            </strong>
            <ul style={{ margin: 0, paddingLeft: 18, fontSize: 'var(--type-helper)', color: 'var(--text-warning)' }}>
              {rowsWithMessages.map((r) => (
                <li key={r.rowNumber} className="import-row-errors">
                  <strong>
                    Dòng {r.rowNumber}
                    {r.email ? ` (${r.email})` : ''}:
                  </strong>
                  <RowMessageList messages={r.messages} />
                </li>
              ))}
            </ul>
          </div>
        )}

        {hasWarnings && refusedRows.length === 0 && result === null && (
          <label style={{ display: 'flex', alignItems: 'center', gap: 8, fontSize: 'var(--type-helper)', cursor: 'pointer' }}>
            <input
              type="checkbox"
              checked={warningsAcknowledged}
              onChange={(e) => setWarningsAcknowledged(e.target.checked)}
            />
            <span>
              <strong>Tôi đã đọc {rowsWithWarnings.length} dòng có cảnh báo</strong> và vẫn nhập tệp này.
            </span>
          </label>
        )}

        {validRows.length > 0 && result === null && (
          <label style={{ display: 'flex', alignItems: 'center', gap: 8, fontSize: 'var(--type-helper)', cursor: 'pointer' }}>
            <input type="checkbox" checked={enableNow} onChange={(e) => setEnableNow(e.target.checked)} />
            <span>
              <strong>Bật tài khoản ngay</strong> và gửi email kích hoạt. Không chọn: tài khoản ở trạng thái <em>Đã khóa</em> cho tới khi
              Quản trị hệ thống bật từng tài khoản.
            </span>
          </label>
        )}

        {result && (
          <div className="card" role="status" style={{ display: 'flex', flexDirection: 'column', gap: 8 }}>
            <strong>Kết quả nhập dữ liệu</strong>
            <div style={{ display: 'flex', gap: 8, flexWrap: 'wrap' }}>
              <span className="badge badge--mint">Tài khoản đã tạo: {result.createdCount}</span>
              {result.skippedCount > 0 && <span className="badge badge--amber">Không nhập: {result.skippedCount}</span>}
            </div>
            <p style={{ margin: 0, fontSize: 'var(--type-helper)' }}>
              {result.enableNow
                ? 'Các tài khoản mới đang chờ kích hoạt; email kích hoạt đã được gửi.'
                : 'Các tài khoản mới đang ở trạng thái Đã khóa; bật từng tài khoản trong danh sách để gửi email kích hoạt.'}
            </p>
            {result.activationLinksNotSent.length > 0 && (
              <p style={{ margin: 0, fontSize: 'var(--type-helper)', color: 'var(--text-warning)' }}>
                Chưa gửi được email kích hoạt: {result.activationLinksNotSent.join(', ')}
              </p>
            )}
          </div>
        )}

        <div style={{ display: 'flex', justifyContent: 'flex-end', gap: 10 }}>
          <button type="button" className="btn btn--secondary" onClick={handleClose} disabled={busy}>
            Đóng
          </button>
          <button
            type="button"
            className="btn btn--primary"
            onClick={handleConfirm}
            disabled={
              busy || validRows.length === 0 || refusedRows.length > 0 || (hasWarnings && !warningsAcknowledged) || result !== null
            }
          >
            {busy ? 'Đang xử lý...' : `Xác nhận nhập ${rows.length} tài khoản`}
          </button>
        </div>
      </div>
    </GeometricModal>
  );
};
