import React, { useRef, useState } from 'react';
import {
  CheckCircle2,
  Download,
  FileSpreadsheet,
  UploadCloud,
} from 'lucide-react';
import toast from 'react-hot-toast';
import { useNavigate } from 'react-router';
import { GeometricModal } from '../common/GeometricModal';
import { studentApi } from '../../services/implementations/studentApi';
import { formatDDMMYYYY } from '../../utils/date';
import type { ImportStudentRowDto, ImportStudentsResultDto } from '../../types/student.types';
import type { ImportMessageDto, ImportRowOutcome } from '../../types/import.types';
import { LeftOutRowsNotice, OutcomeBadge, OutcomeFilterBar, RowMessageList } from '../import/ImportResultParts';
import { useConfirm } from '../../contexts/ConfirmContext';
import { isRefused, saveBlob, type OutcomeFilter } from '../../utils/importResult';

interface ExcelImportModalProps {
  open: boolean;
  onClose: () => void;
  onImportCompleted: (result: ImportStudentsResultDto) => void;
}

/** UC-09 step 3: whether a new guardian record is created or an existing one reused, and account eligibility (A4). */
/** The row's outcome from the server; rows from an older server are derived from their flags. */
const outcomeOf = (r: ImportStudentRowDto): ImportRowOutcome =>
  r.outcome ?? (r.isDuplicate ? 'Duplicate' : !r.isValid ? 'Error' : r.allowAgeException ? 'Warning' : 'Create');

/** The row's messages; rows from an older server only have error texts. */
const messagesOf = (r: ImportStudentRowDto): ImportMessageDto[] =>
  r.messages && r.messages.length > 0
    ? r.messages
    : (r.errors && r.errors.length > 0 ? r.errors : r.errorMessage ? [r.errorMessage] : []).map((text) => ({ severity: 'Error', text }));

const GuardianMatchBadge: React.FC<{ row: ImportStudentRowDto }> = ({ row }) => {
  if (!row.guardianName || !row.guardianMatch || row.guardianMatch === 'None') return <>-</>;
  if (row.guardianMatch === 'Conflict') {
    return (
      <span className="badge badge--pink" title={row.guardianMatchNote}>
        Xung đột hồ sơ
      </span>
    );
  }
  return (
    <div style={{ display: 'flex', flexDirection: 'column', gap: 4, alignItems: 'flex-start' }}>
      <span className="badge badge--violet" title={row.guardianMatchNote}>
        {row.guardianMatch === 'Reused' ? 'Dùng hồ sơ có sẵn' : 'Tạo hồ sơ mới'}
      </span>
      {!row.guardianEligibleForAccount && (
        <span style={{ fontSize: 'var(--fs-xs)', color: 'var(--color-muted-fg)' }}>
          {row.guardianEmail ? 'Đã có tài khoản' : 'Chưa có email'}
        </span>
      )}
    </div>
  );
};

// Import workflow: planned redesign, see docs/import-workflow-redesign.md. Do not change the import flow, its
// validation messages or its result model unless the team agreed on the task; keep the rules listed there.
export const ExcelImportModal: React.FC<ExcelImportModalProps> = ({
  open,
  onClose,
  onImportCompleted,
}) => {
  const fileInputRef = useRef<HTMLInputElement>(null);
  const navigate = useNavigate();
  const confirm = useConfirm();
  const [selectedFile, setSelectedFile] = useState<File | null>(null);
  const [parsedRows, setParsedRows] = useState<ImportStudentRowDto[]>([]);
  const [parsing, setParsing] = useState(false);
  const [confirming, setConfirming] = useState(false);
  const [allowOverAgeException, setAllowOverAgeException] = useState(false);
  const [importResult, setImportResult] = useState<ImportStudentsResultDto | null>(null);
  const [filter, setFilter] = useState<OutcomeFilter>('All');
  const [downloading, setDownloading] = useState(false);
  // File-level errors (wrong template header, empty sheet, unreadable file): listed on the page, not only in a toast
  const [fileErrors, setFileErrors] = useState<string[]>([]);

  const handleFileChange = async (e: React.ChangeEvent<HTMLInputElement>) => {
    const file = e.target.files?.[0];
    // Reset the input so that choosing the same file again (after fixing it in Excel) parses it again
    e.target.value = '';
    if (!file) return;

    // A new file replaces the previous preview and result: nothing of the old file stays on the page
    setParsedRows([]);
    setImportResult(null);
    setFilter('All');
    setFileErrors([]);

    if (!file.name.toLowerCase().endsWith('.xlsx')) {
      toast.error('Vui lòng chọn tệp Excel định dạng .xlsx!');
      return;
    }

    if (file.size > 5 * 1024 * 1024) {
      toast.error('Dung lượng tệp Excel không được vượt quá 5MB!');
      return;
    }

    setSelectedFile(file);
    setParsing(true);
    try {
      const res = await studentApi.parseExcel(file);
      if (res.success && res.data) {
        setParsedRows(res.data);
        setFilter('All');
        toast.success(`Đã phân tích ${res.data.length} dòng dữ liệu từ Excel!`);
        const withErrors = res.data.filter((r) => !r.isValid || r.isDuplicate).length;
        if (withErrors > 0) {
          toast.error(`${withErrors} dòng có lỗi và sẽ không được nhập. Lỗi cần sửa được liệt kê dưới bảng.`, { duration: 8000 });
        }
      } else {
        toast.error(res.message || 'Lỗi khi đọc file Excel.');
        setFileErrors(res.errors ?? []);
      }
    } catch (err: any) {
      const errors: string[] = err.response?.data?.errors ?? [];
      const msg = errors[0] || err.response?.data?.message || 'Không thể xử lý tệp Excel này.';
      toast.error(msg);
      setFileErrors(errors.length > 0 ? errors : [msg]);
    } finally {
      setParsing(false);
    }
  };

  // Start clean next time the modal opens
  const handleClose = () => {
    setSelectedFile(null);
    setParsedRows([]);
    setAllowOverAgeException(false);
    setImportResult(null);
    setFileErrors([]);
    if (fileInputRef.current) fileInputRef.current.value = '';
    onClose();
  };

  const overAgeRows = parsedRows.filter((r) => r.isValid && !r.isDuplicate && r.allowAgeException);
  const hasOverAgeRows = overAgeRows.length > 0;
  const validRows = parsedRows.filter(
    (r) => r.isValid && !r.isDuplicate && (!r.allowAgeException || allowOverAgeException),
  );
  const rowsWithErrors = parsedRows.filter((r) => isRefused(outcomeOf(r)));
  const shownRows = filter === 'All' ? parsedRows : parsedRows.filter((r) => outcomeOf(r) === filter);
  // Rows with something to say (errors and warnings), listed under the table with every message
  const rowsWithMessages = shownRows.filter((r) => messagesOf(r).length > 0);

  // Design B: the refused rows in the import template with a "Kết quả" column, to fix and import again
  const handleDownloadInvalidRows = async () => {
    setDownloading(true);
    try {
      const blob = await studentApi.downloadInvalidRows(rowsWithErrors);
      saveBlob(blob, 'Hoc_sinh_dong_loi.xlsx');
    } catch {
      toast.error('Không tải được tệp các dòng lỗi.');
    } finally {
      setDownloading(false);
    }
  };

  const handleConfirmImport = async () => {
    if (validRows.length === 0) {
      toast.error(
        hasOverAgeRows && !allowOverAgeException
          ? 'Vui lòng đánh dấu xác nhận ngoại lệ quá 15 tuổi để nhập học sinh này!'
          : 'Không có bản ghi hợp lệ nào để nhập!',
      );
      return;
    }
    // Rows with errors are never imported silently: the user confirms leaving them out
    if (
      rowsWithErrors.length > 0 &&
      !(await confirm({
        title: 'Bỏ qua các dòng có lỗi?',
        body: (
          <LeftOutRowsNotice
            count={rowsWithErrors.length}
            importCount={validRows.length}
          />
        ),
        confirmText: `Chỉ nhập ${validRows.length} dòng hợp lệ`,
      }))
    ) {
      return;
    }

    setConfirming(true);
    try {
      const res = await studentApi.confirmImport({ validRows, allowAgeException: allowOverAgeException });
      if (res.success && res.data) {
        toast.success(res.message || `Nhập thành công ${res.data.successCount} học sinh mới vào hệ thống!`);
        // UC-09 step 6: show the totals and the error list before closing
        setImportResult(res.data);
        onImportCompleted(res.data);
      } else {
        toast.error(res.message || 'Lỗi khi nhập dữ liệu.');
      }
    } catch (err: any) {
      const msg =
        err.response?.data?.errors?.[0] ||
        err.response?.data?.message ||
        'Lỗi khi xác nhận nhập dữ liệu.';
      toast.error(msg);
    } finally {
      setConfirming(false);
    }
  };

  return (
    <GeometricModal
      open={open}
      onClose={handleClose}
      title="Nhập danh sách học sinh từ Excel"
      badgeText="Nhập liệu hàng loạt"
      badgeColor="amber"
      icon={<FileSpreadsheet size={24} color="#1E293B" strokeWidth={2.5} />}
      iconBg="var(--color-tertiary)"
      maxWidth="xl"
    >
      <div style={{ display: 'flex', flexDirection: 'column', gap: 18 }}>
        {/* Upload Drop Zone */}
        <div
          className="card"
          style={{
            borderStyle: 'dashed',
            display: 'flex',
            flexDirection: 'column',
            alignItems: 'center',
            justifyContent: 'center',
            padding: '24px 16px',
            cursor: 'pointer',
            backgroundColor: selectedFile ? '#fffdf5' : 'var(--color-card)',
          }}
          onClick={() => fileInputRef.current?.click()}
        >
          <input
            type="file"
            ref={fileInputRef}
            style={{ display: 'none' }}
            accept=".xlsx"
            onChange={handleFileChange}
          />
          <UploadCloud size={40} color="var(--color-accent)" style={{ marginBottom: 8 }} />
          <div style={{ fontWeight: 700, fontSize: 'var(--fs-base)' }}>
            {selectedFile ? selectedFile.name : 'Bấm vào đây để chọn tệp Excel (.xlsx)'}
          </div>
          <p style={{ fontSize: 'var(--fs-xs)', color: 'var(--color-muted-fg)', margin: '4px 0 0' }}>
            Hệ thống sẽ tự động quét trùng mã định danh học sinh và kiểm tra tính hợp lệ của từng dòng.
          </p>
          <p style={{ fontSize: 'var(--fs-xs)', color: 'var(--color-muted-fg)', margin: '4px 0 0' }}>
            Lưu ý: File Excel chỉ nhập hồ sơ Học sinh và Phụ huynh. Học sinh mới sau khi nhập sẽ ở trạng thái{' '}
            <strong>Chưa xếp lớp</strong>; việc xếp lớp được thực hiện tại mục <strong>Lớp học &amp; Xếp lớp</strong>.
          </p>
        </div>

        {/* File-level errors: the file was refused before any row was read */}
        {fileErrors.length > 0 && (
          <div className="banner banner--danger" role="alert" data-testid="import-file-errors" style={{ fontSize: 'var(--fs-sm)' }}>
            <strong>Tệp không được đọc, chưa có dòng nào được kiểm tra:</strong>
            <ul style={{ margin: '4px 0 0', paddingLeft: 18 }}>
              {fileErrors.map((e, i) => (
                <li key={i}>{e}</li>
              ))}
            </ul>
          </div>
        )}

        {/* One counter per outcome; each counter filters the table (design A) */}
        {parsedRows.length > 0 && (
          <div style={{ display: 'flex', gap: 12, flexWrap: 'wrap', alignItems: 'center' }}>
            <span className="badge badge--mint">
              <CheckCircle2 size={14} /> Hợp lệ sẵn sàng nhập: <strong>{validRows.length}</strong>
            </span>
            <OutcomeFilterBar outcomes={parsedRows.map(outcomeOf)} value={filter} onChange={setFilter} />
          </div>
        )}

        {/* Rows with errors: say plainly that they are not imported and why (every error of every row is listed) */}
        {rowsWithErrors.length > 0 && importResult === null && (
          <div className="banner banner--warning" role="alert" style={{ display: 'flex', flexDirection: 'column', gap: 6, fontSize: 'var(--fs-sm)' }}>
            <span>
              <strong>{rowsWithErrors.length} dòng có lỗi sẽ không được nhập.</strong> Tải các dòng lỗi về, sửa các ô được tô màu
              theo cột "Kết quả" rồi nhập lại tệp đó, hoặc chỉ nhập {validRows.length} dòng hợp lệ.
            </span>
            <div>
              <button
                type="button"
                className="btn btn--secondary btn--sm"
                onClick={handleDownloadInvalidRows}
                disabled={downloading}
              >
                <Download size={14} /> {downloading ? 'Đang tạo tệp...' : 'Tải các dòng lỗi (.xlsx)'}
              </button>
            </div>
          </div>
        )}

        {/* Parsed Preview Table (compact rows, color-coded by status) */}
        {parsedRows.length > 0 && (
          <div className="data-table-wrapper" style={{ maxHeight: 300 }}>
            <table className="data-table">
              <thead>
                <tr>
                  <th>Dòng</th>
                  <th>Mã HS</th>
                  <th>Trạng thái</th>
                  <th>Họ và tên</th>
                  <th>Ngày sinh</th>
                  <th>Giới tính</th>
                  <th>Địa chỉ thường trú</th>
                  <th>Lớp học</th>
                  <th>Phụ huynh</th>
                  <th>Hồ sơ phụ huynh</th>
                </tr>
              </thead>
              <tbody>
                {shownRows.map((r) => {
                  const isUnconfirmedOverAge = r.isValid && !r.isDuplicate && r.allowAgeException && !allowOverAgeException;
                  const rowClass = r.isDuplicate
                    ? 'import-row--duplicate'
                    : !r.isValid
                    ? 'import-row--invalid'
                    : isUnconfirmedOverAge
                    ? 'import-row--overage'
                    : undefined;
                  return (
                    <tr key={r.rowNumber} className={rowClass}>
                      <td>{r.rowNumber}</td>
                      <td style={{ fontWeight: 700 }}>{r.studentCode}</td>
                      <td>
                        <OutcomeBadge outcome={outcomeOf(r)} />
                        {r.allowAgeException && !isRefused(outcomeOf(r)) && (
                          <div style={{ fontSize: 'var(--fs-xs)', color: 'var(--color-muted-fg)' }}>
                            {allowOverAgeException ? 'Quá tuổi – đã xác nhận' : 'Quá tuổi – chờ xác nhận'}
                          </div>
                        )}
                      </td>
                      <td>{r.fullName}</td>
                      <td>{formatDDMMYYYY(r.dateOfBirth)}</td>
                      <td>{r.gender}</td>
                      <td>{r.residentialArea || '-'}</td>
                      <td>
                        {r.className ? (
                          <span className="badge badge--mint">Lớp {r.className}</span>
                        ) : (
                          <span className="badge badge--muted">Chưa xếp lớp</span>
                        )}
                      </td>
                      <td>
                        {r.guardianName ? (
                          <>
                            {r.guardianName}
                            {r.guardianPhone ? ` (${r.guardianPhone})` : ''}
                            {r.guardianEmail && (
                              <div style={{ fontSize: 'var(--fs-xs)', color: 'var(--color-muted-fg)' }}>{r.guardianEmail}</div>
                            )}
                          </>
                        ) : (
                          '-'
                        )}
                      </td>
                      <td>
                        <GuardianMatchBadge row={r} />
                      </td>
                    </tr>
                  );
                })}
              </tbody>
            </table>
          </div>
        )}

        {/* Every error and warning of the shown rows, under the table so rows stay compact (design A) */}
        {rowsWithMessages.length > 0 && importResult === null && (
          <div
            className="card"
            style={{
              padding: '10px 14px',
              backgroundColor: '#FFFBEB',
              borderColor: '#F59E0B',
              maxHeight: 180,
              overflowY: 'auto',
              display: 'flex',
              flexDirection: 'column',
              gap: 4,
            }}
          >
            <strong style={{ fontSize: 'var(--fs-sm)', color: '#92400E' }}>
              Chi tiết lỗi &amp; cảnh báo theo dòng ({rowsWithMessages.length} dòng):
            </strong>
            <ul style={{ margin: 0, paddingLeft: 18, fontSize: 'var(--fs-xs)', color: '#78350F', display: 'flex', flexDirection: 'column', gap: 3 }}>
              {rowsWithMessages.map((r) => (
                <li key={r.rowNumber} className="import-row-errors">
                  <strong>Dòng {r.rowNumber}{r.studentCode ? ` (${r.studentCode})` : ''}:</strong>
                  <RowMessageList messages={messagesOf(r)} />
                </li>
              ))}
            </ul>
          </div>
        )}

        {hasOverAgeRows && importResult === null && (
          <label
            className="banner banner--warning"
            style={{ display: 'flex', alignItems: 'center', gap: 10, cursor: 'pointer', fontSize: 'var(--fs-sm)' }}
          >
            <input
              type="checkbox"
              checked={allowOverAgeException}
              onChange={(e) => setAllowOverAgeException(e.target.checked)}
            />
            <span>
              Danh sách có học sinh <strong>quá 15 tuổi</strong> (vượt trần tiểu học). Tôi xác nhận nhập theo diện ngoại lệ quá tuổi và đồng ý ghi nhật ký hệ thống.
            </span>
          </label>
        )}

        {importResult && (
          <div className="card" role="status" style={{ display: 'flex', flexDirection: 'column', gap: 8 }}>
            <strong>Kết quả nhập dữ liệu</strong>
            <div style={{ display: 'flex', gap: 8, flexWrap: 'wrap' }}>
              <span className="badge badge--mint">Học sinh đã nhập: {importResult.successCount}</span>
              {importResult.skippedCount > 0 && <span className="badge badge--amber">Bỏ qua: {importResult.skippedCount}</span>}
              <span className="badge badge--violet">Hồ sơ phụ huynh mới: {importResult.guardiansCreated}</span>
              <span className="badge badge--violet">Dùng hồ sơ có sẵn: {importResult.guardiansReused}</span>
              {importResult.guardiansWithoutEmail > 0 && (
                <span className="badge badge--pink">Chưa có email (chưa đủ điều kiện cấp tài khoản): {importResult.guardiansWithoutEmail}</span>
              )}
            </div>
            <p style={{ margin: 0, fontSize: 'var(--fs-sm)' }}>
              Không tạo tài khoản người dùng nào. {importResult.guardiansEligibleForAccountIds.length} phụ huynh có email và chưa có
              tài khoản, có thể được yêu cầu cấp tài khoản.
            </p>
            {importResult.guardiansEligibleForAccountIds.length > 0 && (
              <div>
                {/* UC-09 A5: open an account request pre-filled with these guardians, linked to this import */}
                <button
                  id="btn-request-accounts"
                  type="button"
                  className="btn btn--primary btn--sm"
                  onClick={() => {
                    const ids = importResult.guardiansEligibleForAccountIds.join(',');
                    const ref = encodeURIComponent(selectedFile?.name ?? 'import');
                    handleClose();
                    navigate(`/office/account-requests?guardianIds=${ids}&source=Import&ref=${ref}`);
                  }}
                >
                  Yêu cầu cấp tài khoản
                </button>
              </div>
            )}
            {importResult.errors && importResult.errors.length > 0 && (
              <ul style={{ margin: 0, paddingLeft: 18, fontSize: 'var(--fs-sm)', color: '#B45309' }}>
                {importResult.errors.map((e, i) => (
                  <li key={i}>{e}</li>
                ))}
              </ul>
            )}
          </div>
        )}

        {/* Action Buttons */}
        <div style={{ display: 'flex', justifyContent: 'flex-end', gap: 10, marginTop: 8 }}>
          <button type="button" className="btn btn--secondary" onClick={handleClose} disabled={confirming}>
            Đóng
          </button>
          <button
            type="button"
            className="btn btn--primary"
            onClick={handleConfirmImport}
            disabled={validRows.length === 0 || confirming || parsing || importResult !== null}
          >
            {confirming ? 'Đang nhập...' : `Xác nhận nhập ${validRows.length} học sinh hợp lệ`}
          </button>
        </div>
      </div>
    </GeometricModal>
  );
};
