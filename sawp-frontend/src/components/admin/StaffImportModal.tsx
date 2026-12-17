import React, { useState } from 'react';
import { CheckCircle2, Download, FileSpreadsheet } from 'lucide-react';
import toast from 'react-hot-toast';
import { GeometricModal } from '../common/GeometricModal';
import { FileDropZone } from '../common/FileDropZone';
import { adminApi } from '../../services/implementations/adminApi';
import type { StaffImportResultDto, StaffImportRowDto } from '../../types/import.types';
import { ImportDownloads, OutcomeBadge, OutcomeFilterBar } from '../import/ImportResultParts';
import { ImportMessageGroups, type ImportRowMessages } from '../import/ImportMessageGroups';
import { CHECKING_FILE_TEXT, ImportProgress, SAVING_IMPORT_TEXT } from '../import/ImportProgress';
import { useConfirm } from '../../contexts/ConfirmContext';
import { getSystemMessage } from '../../constants/messages';
import { FILE_TOO_LARGE_TEXT, MAX_IMPORT_FILE_BYTES, isRefused, saveBlob, type OutcomeFilter } from '../../utils/importResult';
import { rowCountText } from '../../utils/textSelection';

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
// The column of the email in the import template (StaffImporter.ColEmail): a row's identifier.
const EMAIL_COLUMN = 'Email';

export const StaffImportModal: React.FC<StaffImportModalProps> = ({ open, onClose, onImported }) => {
  const confirm = useConfirm();
  const [file, setFile] = useState<File | null>(null);
  const [rows, setRows] = useState<StaffImportRowDto[]>([]);
  const [filter, setFilter] = useState<OutcomeFilter>('All');
  const [enableNow, setEnableNow] = useState(false);
  // BR-77: warnings do not refuse a row, but they are acknowledged before the file is confirmed
  const [warningsAcknowledged, setWarningsAcknowledged] = useState(false);
  const [busy, setBusy] = useState(false);
  // The server is reading and checking the chosen file (busy is also true while a confirmed import is saved)
  const [checking, setChecking] = useState(false);
  const [result, setResult] = useState<StaffImportResultDto | null>(null);
  // File-level errors (wrong template header, empty sheet, unreadable file): listed on the page, not only in a toast
  const [fileErrors, setFileErrors] = useState<string[]>([]);

  const validRows = rows.filter((r) => !isRefused(r.outcome));
  const refusedRows = rows.filter((r) => isRefused(r.outcome));
  const shownRows = filter === 'All' ? rows : rows.filter((r) => r.outcome === filter);
  const rowsWithWarnings = rows.filter((r) => r.messages.some((m) => m.severity === 'Warning'));
  const hasWarnings = rowsWithWarnings.length > 0;
  // Every row of the file with its messages, for the grouped errors and warnings (the table filter does not apply)
  const rowsForGroups: ImportRowMessages[] = [];
  for (const r of rows) {
    rowsForGroups.push({ row: r.rowNumber, identifier: r.email ?? '', identifierColumn: EMAIL_COLUMN, name: r.fullName, messages: r.messages });
  }
  // A refused row's notes only say that it is not imported: they are left out of the notes
  const rowsForNotes = rowsForGroups.filter((_fileRow, index) => !isRefused(rows[index].outcome));

  const reset = () => {
    setFile(null);
    setRows([]);
    setFilter('All');
    setEnableNow(false);
    setWarningsAcknowledged(false);
    setResult(null);
    setFileErrors([]);
  };

  const handleClose = () => {
    reset();
    onClose();
  };

  const handleTemplate = async () => {
    try {
      saveBlob(await adminApi.downloadStaffImportTemplate(), 'Mau_Nhan_Su_SAWP.xlsx');
    } catch {
      toast.error('Không tải được Excel file mẫu.');
    }
  };

  // A file chosen in the picker or dropped on the box (FileDropZone resets its input, so the same file can be chosen again)
  const handleFile = async (chosen: File) => {
    if (!chosen.name.toLowerCase().endsWith('.xlsx')) {
      toast.error('Vui lòng chọn Excel file định dạng .xlsx!');
      return;
    }
    setFile(chosen);
    setResult(null);
    setRows([]);
    setWarningsAcknowledged(false);
    setFileErrors([]);
    setBusy(true);
    setChecking(true);
    try {
      const res = await adminApi.previewStaffImport(chosen);
      if (res.success && res.data) {
        setRows(res.data);
        setFilter('All');
        const refused = res.data.filter((r) => isRefused(r.outcome)).length;
        if (refused > 0) {
          toast.error(`Lỗi ở ${rowCountText(refused)}: chưa có tài khoản nào được tạo. Các lỗi được liệt kê theo column.`, { duration: 8000 });
        }
      } else {
        setRows([]);
        toast.error(res.errors?.[0] || res.message || 'Không đọc được Excel file.');
        setFileErrors(res.errors ?? []);
      }
    } catch (err) {
      setRows([]);
      toast.error(apiErrorText(err, 'Không đọc được Excel file.'));
      const errors = (err as { response?: { data?: { errors?: string[] } } })?.response?.data?.errors ?? [];
      setFileErrors(errors.length > 0 ? errors : [apiErrorText(err, 'Không đọc được Excel file.')]);
    } finally {
      setBusy(false);
      setChecking(false);
    }
  };

  // Before confirming, when rows are refused: the whole file with only its errors (a valid row has an empty
  // "Kết quả"), each error cell marked. It is the file to fix and import again: all or nothing (OVR-13), so a file of
  // the refused rows alone would leave the valid rows out of the next import.
  const handleDownloadMarkedFile = async () => {
    try {
      const marked = rows.map((r) => ({ ...r, messages: r.messages.filter((m) => m.severity === 'Error') }));
      saveBlob(await adminApi.downloadStaffInvalidRows(marked), 'Nhan_su_danh_dau_loi.xlsx');
    } catch {
      toast.error('Không tải được Excel file đã đánh dấu lỗi.');
    }
  };

  // After confirming: every row of the file with its result (created, or why not), in the template with "Kết quả"
  const handleDownloadResult = async () => {
    if (!result) return;
    try {
      saveBlob(await adminApi.downloadStaffInvalidRows(result.rows), 'Ket_qua_nhap_nhan_su.xlsx');
    } catch {
      toast.error('Không tải được Excel file kết quả.');
    }
  };

  const handleConfirm = async () => {
    // OVR-13 all or nothing: the file is confirmed only when no row is refused
    if (validRows.length === 0 || refusedRows.length > 0) {
      toast.error(
        refusedRows.length > 0
          ? `Excel file còn lỗi ở ${rowCountText(refusedRows.length)}: sửa rồi nhập lại toàn bộ Excel file.`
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
            <Download size={14} /> Tải Excel file mẫu
          </button>
        </div>
        {/* Click to choose the file, or drag it onto the box */}
        <FileDropZone
          inputLabel="Excel file nhân sự"
          accept=".xlsx"
          wrongTypeMessage="Vui lòng chọn Excel file định dạng .xlsx!"
          maxBytes={MAX_IMPORT_FILE_BYTES}
          tooLargeMessage={FILE_TOO_LARGE_TEXT}
          fileName={file?.name}
          disabled={busy}
          onFile={handleFile}
        />
        {/* While the server reads and checks the file, then while it saves the confirmed import */}
        {checking && <ImportProgress text={CHECKING_FILE_TEXT} />}
        {busy && !checking && <ImportProgress text={SAVING_IMPORT_TEXT} />}
        <p style={{ margin: 0, fontSize: 'var(--type-helper)', color: 'var(--text-secondary)' }}>
          Vai trò ghi đúng một trong: Giáo viên; Giáo vụ / Văn phòng; Nhân viên Bếp / Bán trú; Ban Giám hiệu. Tài khoản phụ huynh
          do Giáo vụ tạo từ hồ sơ người giám hộ; tài khoản Quản trị hệ thống do đơn vị vận hành SAWP tạo, ngoài giao diện SAWP.
        </p>

        {fileErrors.length > 0 && (
          <div className="banner banner--danger" role="alert" data-testid="import-file-errors" style={{ fontSize: 'var(--type-helper)' }}>
            <strong>Excel file không được đọc, chưa có dòng nào được kiểm tra:</strong>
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
        {/* OVR-13: a refused row stops the whole import, so the errors come first, with the file to fix (OVR-53) */}
        {result === null && (
          <ImportMessageGroups
            rows={rowsForGroups}
            severity="Error"
            title={<>Lỗi ở {rowCountText(refusedRows.length)} – chưa có tài khoản nào được tạo; sửa Excel file rồi nhập lại toàn bộ</>}
            onDownloadMarkedFile={handleDownloadMarkedFile}
            busy={busy}
            testId="import-errors"
            groupTestId="import-error-group"
          />
        )}

        {/* The warnings, grouped the same way; their tick box comes only once the file has no errors */}
        {result === null && (
          <ImportMessageGroups
            rows={rowsForGroups}
            severity="Warning"
            title="Cảnh báo"
            testId="import-warnings"
            groupTestId="import-warning-group"
          />
        )}

        {/* The notes of the rows that are not refused: the changes an update will save, the guardian record a row reuses */}
        {result === null && (
          <ImportMessageGroups
            rows={rowsForNotes}
            severity="Info"
            title="Thay đổi và ghi chú"
            testId="import-notes"
            groupTestId="import-note-group"
          />
        )}

        {/* After confirming: every row of the file and what was done with it */}
        {result !== null && <ImportDownloads onResult={handleDownloadResult} />}

        {rows.length > 0 && (
          <div className="data-table-wrapper" style={{ maxHeight: 300 }}>
            <table className="data-table" aria-label="Xem trước Excel file nhân sự">
              <thead>
                <tr>
                  <th>Row</th>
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

        {hasWarnings && refusedRows.length === 0 && result === null && (
          <label style={{ display: 'flex', alignItems: 'center', gap: 8, fontSize: 'var(--type-helper)', cursor: 'pointer' }}>
            <input
              type="checkbox"
              checked={warningsAcknowledged}
              onChange={(e) => setWarningsAcknowledged(e.target.checked)}
            />
            <span>
              <strong>Tôi đã đọc {rowCountText(rowsWithWarnings.length)} có cảnh báo</strong> và vẫn nhập Excel file này.
            </span>
          </label>
        )}

        {validRows.length > 0 && refusedRows.length === 0 && result === null && (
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
