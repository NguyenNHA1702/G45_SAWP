import React, { useRef, useState } from 'react';
import {
  CheckCircle2,
  FileSpreadsheet,
  UploadCloud,
} from 'lucide-react';
import toast from 'react-hot-toast';
import { useNavigate } from 'react-router';
import { GeometricModal } from '../common/GeometricModal';
import { studentApi } from '../../services/implementations/studentApi';
import { formatDDMMYYYY } from '../../utils/date';
import type { ImportStudentRowDto, ImportStudentsResultDto } from '../../types/student.types';
import type { ImportMessageDto, ImportMode, ImportRowOutcome } from '../../types/import.types';
import { ImportDownloads, OutcomeBadge, OutcomeFilterBar, RowMessageList } from '../import/ImportResultParts';
import { isRefused, plannedNote, saveBlob, type OutcomeFilter } from '../../utils/importResult';
import { ageWarningAcknowledgementMany } from '../../utils/ageWarnings';

interface ExcelImportModalProps {
  open: boolean;
  onClose: () => void;
  onImportCompleted: (result: ImportStudentsResultDto) => void;
}

/** UC-09 step 3: whether a new guardian record is created or an existing one reused, and account eligibility (A4). */
/** The row's outcome from the server; rows from an older server are derived from their flags. */
const outcomeOf = (r: ImportStudentRowDto): ImportRowOutcome =>
  r.outcome ?? (r.isDuplicate ? 'Duplicate' : !r.isValid ? 'Error' : r.hasAgeWarning ? 'Warning' : 'Create');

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
        <span style={{ fontSize: 'var(--type-helper)', color: 'var(--text-secondary)' }}>
          {row.guardianEmail ? 'Đã có tài khoản' : 'Chưa có email'}
        </span>
      )}
    </div>
  );
};

/** File name of the name-case review download (OVR-17 option). */
const REVIEW_FILE_NAME = 'Hoc_sinh_chuan_hoa_ho_ten.xlsx';

/** The error texts of a refused download: the server sends JSON ({ message, errors }) inside the Blob. */
async function readErrorsFromBlob(data: unknown): Promise<string[]> {
  if (!(data instanceof Blob)) {
    return [];
  }
  try {
    const parsed = JSON.parse(await data.text());
    if (Array.isArray(parsed.errors) && parsed.errors.length > 0) {
      return parsed.errors;
    }
    if (typeof parsed.message === 'string' && parsed.message.length > 0) {
      return [parsed.message];
    }
  } catch {
    // Not JSON: no detail to show
  }
  return [];
}

/**
 * How many guardian records a new-students file leads to. Rows with the same email share one record: the first of them is
 * "New" (or "Reused" when SAWP already has the record) and the later ones are "Reused".
 */
function countGuardianRecords(rows: ImportStudentRowDto[]): { created: number; reused: number } {
  let created = 0;
  const createdEmails = new Set<string>();
  for (const row of rows) {
    if (row.guardianMatch === 'New') {
      created += 1;
      createdEmails.add((row.guardianEmail ?? '').trim().toLowerCase());
    }
  }
  const reusedEmails = new Set<string>();
  for (const row of rows) {
    const email = (row.guardianEmail ?? '').trim().toLowerCase();
    if (row.guardianMatch === 'Reused' && !createdEmails.has(email)) {
      reusedEmails.add(email);
    }
  }
  return { created, reused: reusedEmails.size };
}

// Import workflow: planned redesign, see docs/import-workflow-redesign.md. Do not change the import flow, its
// validation messages or its result model unless the team agreed on the task; keep the rules listed there.
export const ExcelImportModal: React.FC<ExcelImportModalProps> = ({
  open,
  onClose,
  onImportCompleted,
}) => {
  const fileInputRef = useRef<HTMLInputElement>(null);
  const navigate = useNavigate();
  const [selectedFile, setSelectedFile] = useState<File | null>(null);
  const [parsedRows, setParsedRows] = useState<ImportStudentRowDto[]>([]);
  const [parsing, setParsing] = useState(false);
  const [confirming, setConfirming] = useState(false);
  // OVR-23 (BR-79): Office Staff ticked that they checked every age warning of the file against the school's records
  const [ageWarningsAcknowledged, setAgeWarningsAcknowledged] = useState(false);
  // UC-09 A6: Office Staff ticked that they checked every warning about a changed record (MSG336, MSG337)
  const [recordWarningsAcknowledged, setRecordWarningsAcknowledged] = useState(false);
  const [importResult, setImportResult] = useState<ImportStudentsResultDto | null>(null);
  const [filter, setFilter] = useState<OutcomeFilter>('All');
  const [downloading, setDownloading] = useState(false);
  // File-level errors (wrong template header, empty sheet, unreadable file): listed on the page, not only in a toast
  const [fileErrors, setFileErrors] = useState<string[]>([]);
  // OVR-13: the mode is picked before uploading, with no default (new only or update only)
  const [mode, setMode] = useState<ImportMode | null>(null);
  // The confirm refused by the server (all or nothing): nothing was saved; the reasons are listed
  const [confirmErrors, setConfirmErrors] = useState<string[]>([]);
  // OVR-17 option: re-case the names in the file and download it for review instead of checking it here
  const [normaliseNames, setNormaliseNames] = useState(false);
  // Name of the review file just downloaded, to show the next steps
  const [reviewFileName, setReviewFileName] = useState<string | null>(null);

  // The review file is downloaded instead of the preview: the user checks the blue cells, fixes the other errors and
  // imports the downloaded file again with the option turned off
  const downloadNameCaseReview = async (file: File, chosenMode: ImportMode) => {
    setParsing(true);
    try {
      const blob = await studentApi.downloadNameCaseReview(file, chosenMode);
      saveBlob(blob, REVIEW_FILE_NAME);
      setReviewFileName(REVIEW_FILE_NAME);
      toast.success('Đã tải tệp đã chuẩn hóa viết hoa họ tên. Vui lòng kiểm tra tệp trước khi nhập.');
    } catch (err: any) {
      // The answer of a file download is a Blob, also when the server refuses the file: read its JSON text
      const errors = await readErrorsFromBlob(err.response?.data);
      const message = errors.length > 0 ? errors[0] : 'Không thể xử lý tệp Excel này.';
      toast.error(message);
      if (errors.length > 0) {
        setFileErrors(errors);
      } else {
        setFileErrors([message]);
      }
    } finally {
      setParsing(false);
    }
  };

  const handleFileChange = async (e: React.ChangeEvent<HTMLInputElement>) => {
    const file = e.target.files?.[0];
    // Reset the input so that choosing the same file again (after fixing it in Excel) parses it again
    e.target.value = '';
    if (!file) return;

    // A new file replaces the previous preview and result: nothing of the old file stays on the page
    setParsedRows([]);
    setAgeWarningsAcknowledged(false);
    setRecordWarningsAcknowledged(false);
    setImportResult(null);
    setFilter('All');
    setFileErrors([]);
    setConfirmErrors([]);
    if (!mode) {
      toast.error('Vui lòng chọn chế độ nhập: Chỉ thêm mới hoặc Chỉ cập nhật.');
      return;
    }

    if (!file.name.toLowerCase().endsWith('.xlsx')) {
      toast.error('Vui lòng chọn tệp Excel định dạng .xlsx!');
      return;
    }

    if (file.size > 5 * 1024 * 1024) {
      toast.error('Dung lượng tệp Excel không được vượt quá 5MB!');
      return;
    }

    setSelectedFile(file);
    setReviewFileName(null);
    if (normaliseNames) {
      await downloadNameCaseReview(file, mode);
      return;
    }
    setParsing(true);
    try {
      const res = await studentApi.parseExcel(file, mode);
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
    setAgeWarningsAcknowledged(false);
    setRecordWarningsAcknowledged(false);
    setImportResult(null);
    setFileErrors([]);
    setConfirmErrors([]);
    setMode(null);
    setNormaliseNames(false);
    setReviewFileName(null);
    if (fileInputRef.current) fileInputRef.current.value = '';
    onClose();
  };

  const ageWarningRows = parsedRows.filter((r) => r.isValid && !r.isDuplicate && r.hasAgeWarning);
  const hasAgeWarningRows = ageWarningRows.length > 0;
  const rowsWithErrors = parsedRows.filter((r) => isRefused(outcomeOf(r)));
  // UC-09 A6: MSG336 and MSG337 are acknowledged separately from the age warnings; counted per warning
  const recordWarningCount = parsedRows
    .filter((r) => r.hasRecordWarning)
    .flatMap((r) => messagesOf(r))
    .filter((m) => m.code === 'MSG336' || m.code === 'MSG337').length;
  const hasUnacknowledgedRecordWarning = recordWarningCount > 0 && !recordWarningsAcknowledged;
  // OVR-13 all or nothing: the whole file is sent; it can be confirmed only when no row is refused and the age
  // warnings are acknowledged (OVR-23, BR-79)
  const canConfirm =
    parsedRows.length > 0 &&
    rowsWithErrors.length === 0 &&
    (!hasAgeWarningRows || ageWarningsAcknowledged) &&
    !hasUnacknowledgedRecordWarning;
  const changedRows = parsedRows.filter((r) => outcomeOf(r) !== 'NoChange' && !isRefused(outcomeOf(r)));
  const guardianRecords = countGuardianRecords(parsedRows);
  const shownRows = filter === 'All' ? parsedRows : parsedRows.filter((r) => outcomeOf(r) === filter);
  // Rows with something to say (errors and warnings), listed under the table with every message
  const rowsWithMessages = shownRows.filter((r) => messagesOf(r).length > 0);

  // After confirming: every row of the file with what was done with it, in the import template with a "Kết quả"
  // column. Rows refused at the preview keep their preview messages; rows sent to the confirm step get its result.
  const buildResultRows = (result: ImportStudentsResultDto): ImportStudentRowDto[] => {
    const done = new Map((result.rowResults ?? []).map((x) => [x.rowNumber, x]));
    return parsedRows.map((r) => {
      const confirmed = done.get(r.rowNumber);
      const preview = messagesOf(r);
      if (confirmed) {
        const kept = confirmed.imported ? preview.filter((m) => m.severity === 'Warning') : [];
        return { ...r, messages: [...kept, ...confirmed.messages] };
      }
      let reason = 'Không nhập dòng này.';
      if (r.isValid && !r.isDuplicate && r.hasAgeWarning) {
        reason = 'Không nhập dòng này: chưa đánh dấu đã kiểm tra cảnh báo độ tuổi.';
      }
      return { ...r, messages: [...preview, { severity: 'Info', text: reason }] };
    });
  };

  const handleDownloadResult = async () => {
    if (!importResult) return;
    setDownloading(true);
    try {
      saveBlob(await studentApi.downloadInvalidRows(buildResultRows(importResult)), 'Ket_qua_nhap_hoc_sinh.xlsx');
    } catch {
      toast.error('Không tải được tệp kết quả.');
    } finally {
      setDownloading(false);
    }
  };

  // Before confirming: every row of the file with its check result (errors, warnings, and what the import will do),
  // so the whole file can be reviewed in Excel before anything is saved
  const handleDownloadCheckResult = async () => {
    setDownloading(true);
    try {
      const rows = parsedRows.map((r) => {
        const outcome = outcomeOf(r);
        const unacknowledgedAgeWarning = r.isValid && !r.isDuplicate && r.hasAgeWarning && !ageWarningsAcknowledged;
        const detail = r.guardianMatch === 'Reused' ? 'dùng hồ sơ phụ huynh có sẵn' : r.guardianMatch === 'New' ? 'tạo hồ sơ phụ huynh mới' : undefined;
        let note = plannedNote(outcome, detail, rowsWithErrors.length > 0);
        if (unacknowledgedAgeWarning) {
          note = { severity: 'Info', text: 'Kiểm tra: chỉ nhập khi đã đánh dấu kiểm tra cảnh báo độ tuổi.' };
        } else if (r.hasRecordWarning && !recordWarningsAcknowledged) {
          note = { severity: 'Info', text: 'Kiểm tra: chỉ cập nhật khi đã đánh dấu kiểm tra cảnh báo về hồ sơ.' };
        }
        return { ...r, messages: [...messagesOf(r), note] };
      });
      saveBlob(await studentApi.downloadInvalidRows(rows), 'Kiem_tra_hoc_sinh.xlsx');
    } catch {
      toast.error('Không tải được tệp kết quả kiểm tra.');
    } finally {
      setDownloading(false);
    }
  };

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
    if (!canConfirm || !mode) {
      let reason = 'Vui lòng đánh dấu đã kiểm tra cảnh báo độ tuổi trước khi nhập.';
      if (rowsWithErrors.length > 0) {
        reason = `Tệp còn ${rowsWithErrors.length} dòng lỗi: sửa rồi nhập lại toàn bộ tệp.`;
      } else if (hasUnacknowledgedRecordWarning) {
        reason = 'Vui lòng đánh dấu đã kiểm tra cảnh báo về hồ sơ trước khi nhập.';
      }
      toast.error(reason);
      return;
    }

    setConfirming(true);
    try {
      setConfirmErrors([]);
      const res = await studentApi.confirmImport({
        validRows: parsedRows,
        ageWarningsAcknowledged,
        recordWarningsAcknowledged,
        mode,
      });
      if (res.success && res.data) {
        toast.success(res.message || `Nhập thành công ${res.data.successCount} học sinh mới vào hệ thống!`);
        // UC-09 step 6: show the totals and the error list before closing
        setImportResult(res.data);
        onImportCompleted(res.data);
      } else {
        toast.error(res.message || 'Lỗi khi nhập dữ liệu.');
      }
    } catch (err: any) {
      const data = err.response?.data;
      const msg = data?.message || data?.errors?.[0] || 'Lỗi khi xác nhận nhập dữ liệu.';
      toast.error(msg);
      // All or nothing: the server refused the file (e.g. data changed since the preview); nothing was saved
      setConfirmErrors(data?.errors?.length ? data.errors : [msg]);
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
        {/* OVR-13: the mode, picked before the file; changing it clears the preview */}
        <fieldset
          style={{ border: '2px solid #E2E8F0', borderRadius: 12, padding: '10px 14px', margin: 0 }}
          disabled={parsing || confirming || importResult !== null}
        >
          <legend style={{ fontWeight: 800, fontSize: 'var(--type-helper)' }}>Chế độ nhập (chọn trước khi chọn tệp)</legend>
          {([
            ['New', 'Chỉ thêm mới', 'tạo học sinh mới; mã học sinh đã có trong hệ thống là lỗi.'],
            ['Update', 'Chỉ cập nhật', 'sửa học sinh đã có theo mã và người giám hộ chính của học sinh; ô để trống giữ nguyên, mã chưa có là lỗi.'],
          ] as const).map(([value, label, hint]) => (
            <label key={value} style={{ display: 'flex', gap: 8, fontSize: 'var(--type-helper)', marginTop: 4 }}>
              <input
                type="radio"
                name="student-import-mode"
                checked={mode === value}
                onChange={() => {
                  setMode(value);
                  setSelectedFile(null);
                  setParsedRows([]);
                  setAgeWarningsAcknowledged(false);
                  setRecordWarningsAcknowledged(false);
                  setFileErrors([]);
                  setConfirmErrors([]);
                }}
              />
              <span>
                <strong>{label}</strong> – {hint}
              </span>
            </label>
          ))}
          <p style={{ margin: '6px 0 0', fontSize: 'var(--type-helper)', color: 'var(--text-secondary)' }}>
            Nhập theo nguyên tắc tất cả hoặc không: nếu còn dòng lỗi, không dòng nào được lưu – sửa tệp rồi nhập lại toàn bộ.
          </p>
        </fieldset>

        {/* OVR-17 option: SAWP re-cases the names and returns the file for review; nothing is saved at this step */}
        <div>
          <label
            htmlFor="student-import-normalise-names"
            style={{ display: 'flex', gap: 8, alignItems: 'flex-start', fontSize: 'var(--type-label)', fontWeight: 700, color: 'var(--text-primary)' }}
          >
            <input
              id="student-import-normalise-names"
              type="checkbox"
              checked={normaliseNames}
              disabled={parsing || confirming || importResult !== null}
              onChange={(e) => {
                setNormaliseNames(e.target.checked);
                setSelectedFile(null);
                setParsedRows([]);
                setFileErrors([]);
                setConfirmErrors([]);
                setReviewFileName(null);
              }}
            />
            <span>Tự động chuẩn hóa viết hoa họ tên (học sinh và phụ huynh)</span>
          </label>
          <p style={{ margin: '4px 0 0 26px', fontSize: 'var(--type-helper)', color: 'var(--text-secondary)' }}>
            Hệ thống viết hoa chữ cái đầu mỗi từ của họ tên chỉ sai cách viết hoa, rồi trả lại tệp để bạn kiểm tra. Chưa có dữ
            liệu nào được lưu ở bước này.
          </p>
        </div>

        {reviewFileName && (
          <div className="banner" role="status" data-testid="name-case-review-steps" style={{ fontSize: 'var(--type-helper)', color: 'var(--text-primary)' }}>
            <strong>Đã tải tệp {reviewFileName}. Các bước tiếp theo:</strong>
            <ol style={{ margin: '4px 0 0', paddingLeft: 18 }}>
              <li>Mở tệp: các ô họ tên tô màu xanh dương là ô hệ thống đã chuẩn hóa viết hoa; cột "Kết quả" ghi giá trị cũ và giá trị mới.</li>
              <li>Kiểm tra lại các họ tên đó và sửa các lỗi khác (ô tô màu đỏ) nếu có.</li>
              <li>Bỏ chọn "Tự động chuẩn hóa viết hoa họ tên", rồi chọn lại tệp đã sửa để kiểm tra và nhập.</li>
            </ol>
          </div>
        )}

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
          onClick={() => {
            if (!mode) {
              toast.error('Vui lòng chọn chế độ nhập: Chỉ thêm mới hoặc Chỉ cập nhật.');
              return;
            }
            fileInputRef.current?.click();
          }}
        >
          <input
            type="file"
            ref={fileInputRef}
            style={{ display: 'none' }}
            accept=".xlsx"
            onChange={handleFileChange}
          />
          <UploadCloud size={40} color="var(--color-accent)" style={{ marginBottom: 8 }} />
          <div style={{ fontWeight: 700, fontSize: 'var(--type-body)' }}>
            {selectedFile ? selectedFile.name : 'Bấm vào đây để chọn tệp Excel (.xlsx)'}
          </div>
          <p style={{ fontSize: 'var(--type-helper)', color: 'var(--text-secondary)', margin: '4px 0 0' }}>
            Hệ thống sẽ tự động quét trùng mã định danh học sinh và kiểm tra tính hợp lệ của từng dòng.
          </p>
          <p style={{ fontSize: 'var(--type-helper)', color: 'var(--text-secondary)', margin: '4px 0 0' }}>
            Lưu ý: File Excel chỉ nhập hồ sơ Học sinh và Phụ huynh. Học sinh mới sau khi nhập sẽ ở trạng thái{' '}
            <strong>Chưa xếp lớp</strong>; việc xếp lớp được thực hiện tại mục <strong>Lớp học &amp; Xếp lớp</strong>.
          </p>
        </div>

        {/* File-level errors: the file was refused before any row was read */}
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

        {confirmErrors.length > 0 && (
          <div className="banner banner--danger" role="alert" data-testid="import-confirm-errors" style={{ fontSize: 'var(--type-helper)' }}>
            <strong>Không có dòng nào được lưu:</strong>
            <ul style={{ margin: '4px 0 0', paddingLeft: 18 }}>
              {confirmErrors.map((e, i) => (
                <li key={i}>{e}</li>
              ))}
            </ul>
          </div>
        )}

        {/* One counter per outcome; each counter filters the table (design A) */}
        {parsedRows.length > 0 && (
          <div style={{ display: 'flex', gap: 12, flexWrap: 'wrap', alignItems: 'center' }}>
            <span className="badge badge--mint">
              <CheckCircle2 size={14} /> {mode === 'Update' ? 'Sẽ cập nhật' : 'Sẽ nhập'}:{' '}
              <strong>{rowsWithErrors.length > 0 ? 0 : changedRows.length}</strong>
            </span>
            <OutcomeFilterBar outcomes={parsedRows.map(outcomeOf)} value={filter} onChange={setFilter} />
          </div>
        )}
        {/* A new-students file: what it does to the guardian records; a refused file creates none */}
        {mode === 'New' && parsedRows.length > 0 && rowsWithErrors.length === 0 && importResult === null && (
          <p data-testid="import-guardian-summary" style={{ margin: 0, fontSize: 'var(--type-helper)', color: 'var(--text-primary)' }}>
            Hồ sơ phụ huynh: sẽ tạo <strong>{guardianRecords.created}</strong> hồ sơ mới cho {parsedRows.length} học sinh, dùng
            lại <strong>{guardianRecords.reused}</strong> hồ sơ có sẵn.
          </p>
        )}
        {parsedRows.length > 0 && (
          <ImportDownloads
            confirmed={importResult !== null}
            refusedCount={rowsWithErrors.length}
            busy={downloading}
            onCheck={handleDownloadCheckResult}
            onRefused={handleDownloadInvalidRows}
            onResult={handleDownloadResult}
          />
        )}

        {/* Rows with errors: say plainly that they are not imported and why (every error of every row is listed) */}
        {rowsWithErrors.length > 0 && importResult === null && (
          <div className="banner banner--warning" role="alert" style={{ display: 'flex', flexDirection: 'column', gap: 6, fontSize: 'var(--type-helper)' }}>
            <span>
              <strong>Tệp có {rowsWithErrors.length} dòng lỗi: chưa dòng nào được nhập.</strong> Tải các dòng lỗi về, sửa các ô
              được tô màu theo cột "Kết quả" rồi nhập lại toàn bộ tệp.
            </span>
          </div>
        )}

        {/* Parsed Preview Table (compact rows, color-coded by status) */}
        {parsedRows.length > 0 && (
          <div
            className="data-table-wrapper"
            style={{ maxHeight: 300 }}
            tabIndex={0}
            role="region"
            aria-label="Bảng xem trước dữ liệu nhập"
          >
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
                  const isUnacknowledgedAgeWarning = r.isValid && !r.isDuplicate && r.hasAgeWarning && !ageWarningsAcknowledged;
                  const rowClass = r.isDuplicate
                    ? 'import-row--duplicate'
                    : !r.isValid
                    ? 'import-row--invalid'
                    : isUnacknowledgedAgeWarning
                    ? 'import-row--age-warning'
                    : undefined;
                  return (
                    <tr key={r.rowNumber} className={rowClass}>
                      <td>{r.rowNumber}</td>
                      <td style={{ fontWeight: 700 }}>{r.studentCode}</td>
                      <td>
                        <OutcomeBadge outcome={outcomeOf(r)} />
                        {r.hasAgeWarning && !isRefused(outcomeOf(r)) && (
                          <div style={{ fontSize: 'var(--type-helper)', color: 'var(--text-secondary)' }}>
                            {ageWarningsAcknowledged ? 'Cảnh báo độ tuổi – đã kiểm tra' : 'Cảnh báo độ tuổi – chờ kiểm tra'}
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
                              <div style={{ fontSize: 'var(--type-helper)', color: 'var(--text-secondary)' }}>{r.guardianEmail}</div>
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
            tabIndex={0}
            role="region"
            aria-label="Chi tiết lỗi và cảnh báo theo dòng"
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
            <strong style={{ fontSize: 'var(--type-helper)', color: 'var(--text-warning)' }}>
              Chi tiết lỗi &amp; cảnh báo theo dòng ({rowsWithMessages.length} dòng):
            </strong>
            <ul style={{ margin: 0, paddingLeft: 18, fontSize: 'var(--type-helper)', color: 'var(--text-warning)', display: 'flex', flexDirection: 'column', gap: 3 }}>
              {rowsWithMessages.map((r) => (
                <li key={r.rowNumber} className="import-row-errors">
                  <strong>Dòng {r.rowNumber}{r.studentCode ? ` (${r.studentCode})` : ''}:</strong>
                  <RowMessageList messages={messagesOf(r)} />
                </li>
              ))}
            </ul>
          </div>
        )}

        {hasAgeWarningRows && importResult === null && (
          <label
            className="banner banner--warning"
            style={{ display: 'flex', alignItems: 'center', gap: 10, cursor: 'pointer', fontSize: 'var(--type-helper)' }}
          >
            <input
              type="checkbox"
              data-testid="import-age-warnings-acknowledged"
              checked={ageWarningsAcknowledged}
              onChange={(e) => setAgeWarningsAcknowledged(e.target.checked)}
            />
            <span>
              {ageWarningAcknowledgementMany(ageWarningRows.length)}
            </span>
          </label>
        )}

        {recordWarningCount > 0 && importResult === null && (
          <label
            className="banner banner--warning"
            style={{ display: 'flex', alignItems: 'center', gap: 10, cursor: 'pointer', fontSize: 'var(--type-helper)' }}
          >
            <input
              type="checkbox"
              data-testid="import-record-warnings-acknowledged"
              checked={recordWarningsAcknowledged}
              onChange={(e) => setRecordWarningsAcknowledged(e.target.checked)}
            />
            <span>Tôi đã kiểm tra {recordWarningCount} cảnh báo về hồ sơ sẽ được sửa.</span>
          </label>
        )}

        {importResult && (
          <div className="card" role="status" style={{ display: 'flex', flexDirection: 'column', gap: 8 }}>
            <strong>Kết quả nhập dữ liệu</strong>
            <div style={{ display: 'flex', gap: 8, flexWrap: 'wrap' }}>
              {mode === 'Update' ? (
                <>
                  <span className="badge badge--mint">Học sinh đã cập nhật: {importResult.successCount}</span>
                  <span className="badge badge--violet">Hồ sơ phụ huynh đã cập nhật: {importResult.guardiansUpdated ?? 0}</span>
                  <span className="badge badge--muted">Không thay đổi: {importResult.unchangedCount ?? 0}</span>
                </>
              ) : (
                <>
                  <span className="badge badge--mint">Học sinh đã nhập: {importResult.successCount}</span>
                  <span className="badge badge--violet">Hồ sơ phụ huynh mới: {importResult.guardiansCreated}</span>
                  <span className="badge badge--violet">Dùng hồ sơ có sẵn: {importResult.guardiansReused}</span>
                  {importResult.guardiansWithoutEmail > 0 && (
                    <span className="badge badge--pink">Chưa có email (chưa đủ điều kiện cấp tài khoản): {importResult.guardiansWithoutEmail}</span>
                  )}
                </>
              )}
            </div>
            {mode !== 'Update' && (
            <p style={{ margin: 0, fontSize: 'var(--type-helper)' }}>
              Không tạo tài khoản người dùng nào. {importResult.guardiansEligibleForAccountIds.length} phụ huynh có email và chưa có
              tài khoản, Giáo vụ có thể tạo tài khoản phụ huynh cho họ.
            </p>
            )}
            {importResult.guardiansEligibleForAccountIds.length > 0 && (
              <div>
                {/* UC-09 A4: open Create Parent Accounts (UC-67) with these guardians, linked to this import */}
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
                  Tạo tài khoản phụ huynh
                </button>
              </div>
            )}
            {importResult.errors && importResult.errors.length > 0 && (
              <ul style={{ margin: 0, paddingLeft: 18, fontSize: 'var(--type-helper)', color: 'var(--text-warning)' }}>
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
            disabled={!canConfirm || confirming || parsing || importResult !== null}
          >
            {confirming
              ? 'Đang nhập...'
              : mode === 'Update'
                ? `Xác nhận cập nhật ${changedRows.length} học sinh`
                : `Xác nhận nhập ${parsedRows.length} học sinh`}
          </button>
        </div>
      </div>
    </GeometricModal>
  );
};
