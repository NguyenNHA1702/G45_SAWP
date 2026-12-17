import React, { useEffect, useState } from 'react';
import { CheckCircle2, Download, FileSpreadsheet, Upload } from 'lucide-react';
import { CHECKING_FILE_TEXT, ImportProgress, SAVING_IMPORT_TEXT } from '../import/ImportProgress';
import toast from 'react-hot-toast';
import { GeometricModal } from '../common/GeometricModal';
import { FileDropZone } from '../common/FileDropZone';
import { classApi } from '../../services/implementations/classApi';
import { SYSTEM_MESSAGES, getSystemMessage } from '../../constants/messages';
import type { SchoolYearDto } from '../../types/class.types';
import type {
  ClassImportPreviewDto,
  ClassImportResultDto,
  ClassImportClassRowDto,
  ClassImportRowsDto,
  ClassImportStudentRowDto,
  ImportInvalidRowDto,
} from '../../types/classImport.types';
import type { ImportMessageDto } from '../../types/import.types';
import { ClassImportWarnings } from './ClassImportWarnings';
import { ClassImportErrors, type ClassImportRefusedRow } from './ClassImportErrors';
import { FILE_TOO_LARGE_TEXT, MAX_IMPORT_FILE_BYTES, saveBlob } from '../../utils/importResult';
import { rowCountText } from '../../utils/textSelection';

interface ImportClassAssignmentsModalProps {
  open: boolean;
  onClose: () => void;
  schoolYear: SchoolYearDto | null;
  onImported: () => void;
}

type Step = 'select' | 'preview' | 'result';

/** SRS message of the response code (MSG41, MSG49, MSG62), then the details; the API puts the first detail in `message`. */
const errorOf = (err: any, fallback: string): string => {
  const data = err?.response?.data ?? err;
  const srs = (data?.code && getSystemMessage(data.code)?.content) || (data?.errors?.length ? fallback : data?.message) || fallback;
  return [srs, ...(data?.errors ?? [])].join(' ');
};

// The template's sheet names: Vietnamese words in ASCII letters, as the API reads them (OVR-73)
const CLASSES_SHEET = 'Lop';
const STUDENTS_SHEET = 'HocSinh';
// The column headers that identify a row, as the API names them in each error (ClassImporter)
const CLASS_NAME_COLUMN = 'Class name';
const STUDENT_CODE_COLUMN = 'Student code';

const cellStyle: React.CSSProperties = { padding: '6px 10px', borderBottom: '1px solid #E2E8F0', textAlign: 'left', verticalAlign: 'top' };
const headStyle: React.CSSProperties = { ...cellStyle, fontWeight: 800, background: '#F8FAFC', fontSize: 'var(--type-helper)', textTransform: 'uppercase' };

// Import workflow: planned redesign, see docs/import-workflow-redesign.md. Do not change the import flow, its
// validation messages or its result model unless the team agreed on the task; keep the rules listed there.
/** UC-21 Import Class Assignments: select the file, preview (the file replaces the Draft, A2), confirm, totals. */
export const ImportClassAssignmentsModal: React.FC<ImportClassAssignmentsModalProps> = ({
  open,
  onClose,
  schoolYear,
  onImported,
}) => {
  const [step, setStep] = useState<Step>('select');
  const [file, setFile] = useState<File | null>(null);
  // UC-21 step 4 (OVR-23, OVR-53): Office Staff ticked that they checked every warning of the preview (students' ages,
  // classes over capacity, classes without students)
  const [warningsAcknowledged, setWarningsAcknowledged] = useState(false);
  const [preview, setPreview] = useState<ClassImportPreviewDto | null>(null);
  const [result, setResult] = useState<ClassImportResultDto | null>(null);
  const [busy, setBusy] = useState(false);
  // The server is saving the confirmed import (busy is also true while a file is checked or downloaded)
  const [saving, setSaving] = useState(false);

  useEffect(() => {
    if (open) {
      setStep('select');
      setFile(null);
      setWarningsAcknowledged(false);
      setPreview(null);
      setResult(null);
    }
  }, [open]);

  if (!schoolYear) return null;

  const rowsOf = (p: ClassImportPreviewDto): ClassImportRowsDto => ({
    warningsAcknowledged,
    classes: p.classes,
    students: p.students,
  });

  const handleDownloadTemplate = async () => {
    try {
      const blob = await classApi.downloadClassImportTemplate();
      const url = window.URL.createObjectURL(blob);
      const a = document.createElement('a');
      a.href = url;
      a.download = 'Mau_Xep_Lop_SAWP.xlsx';
      document.body.appendChild(a);
      a.click();
      a.remove();
      window.URL.revokeObjectURL(url);
    } catch {
      toast.error('Lỗi khi tải Excel file mẫu.');
    }
  };

  const handlePreview = async () => {
    if (!file) {
      toast.error('Vui lòng chọn Excel file (.xlsx).');
      return;
    }
    setBusy(true);
    try {
      const res = await classApi.previewClassImport(schoolYear.id, file);
      if (res.success && res.data) {
        setPreview(res.data);
        setWarningsAcknowledged(false);
        setStep('preview');
      } else {
        toast.error(errorOf(res, SYSTEM_MESSAGES.MSG41.content));
      }
    } catch (err: any) {
      toast.error(errorOf(err, SYSTEM_MESSAGES.MSG41.content));
    } finally {
      setBusy(false);
    }
  };

  const handleConfirm = async () => {
    if (!preview) return;
    setBusy(true);
    setSaving(true);
    try {
      const res = await classApi.confirmClassImport(schoolYear.id, rowsOf(preview));
      if (res.success && res.data) {
        setResult(res.data);
        setStep('result');
        toast.success(SYSTEM_MESSAGES.MSG48.content);
        onImported();
      } else {
        toast.error(errorOf(res, SYSTEM_MESSAGES.MSG49.content));
      }
    } catch (err: any) {
      toast.error(errorOf(err, SYSTEM_MESSAGES.MSG49.content));
    } finally {
      setBusy(false);
      setSaving(false);
    }
  };

  // Files in the template's layout (both sheets) with a "Kết quả" column. Each error names its column (OVR-53), so the
  // file marks that cell. The class import has one mode: every import replaces the whole Draft and nothing is imported
  // while a row is refused (OVR-13, OVR-56). So before confirming there is one file, the whole file with its errors
  // marked, to fix and import again; a file of the refused rows alone would replace the Draft with only those rows.
  const errorMessagesOf = (r: ClassImportClassRowDto | ClassImportStudentRowDto): ImportMessageDto[] => {
    const messages: ImportMessageDto[] = [];
    if (r.messages && r.messages.length > 0) {
      for (const message of r.messages) {
        messages.push({ ...message, text: message.text });
      }
      return messages;
    }
    // Rows checked by an older API carry only the texts
    for (const text of r.errors ?? []) {
      messages.push({ severity: 'Error', text: text });
    }
    return messages;
  };
  const fileRow = (
    r: ClassImportClassRowDto | ClassImportStudentRowDto,
    values: string[],
    note?: ImportMessageDto,
  ): ImportInvalidRowDto => ({
    rowNumber: r.rowNumber,
    values,
    messages: [...errorMessagesOf(r), ...(note ? [note] : [])],
  });
  const classValues = (r: ClassImportClassRowDto) => [r.className, r.grade, r.homeroomTeacherCode ?? ''];
  const studentValues = (r: ClassImportStudentRowDto) => [r.studentCode, r.fullName ?? '', r.className];
  const info = (text: string): ImportMessageDto => ({ severity: 'Info', text });

  // 'marked': before confirming, every row of the file with only its errors (a valid row has an empty "Kết quả").
  // 'result': after confirming, every row with what was done.
  const download = async (kind: 'marked' | 'result') => {
    const classes = kind === 'result' ? result?.classes ?? [] : preview?.classes ?? [];
    const students = kind === 'result' ? result?.students ?? [] : preview?.students ?? [];
    const noteOf = (r: { isValid: boolean }): ImportMessageDto | undefined => {
      if (kind === 'marked') {
        return undefined;
      }
      return info(r.isValid ? 'Đã nhập dòng này.' : 'Không nhập dòng này.');
    };
    setBusy(true);
    try {
      const blob = await classApi.downloadClassImportResultFile({
        classes: classes.map((r) => fileRow(r, classValues(r), noteOf(r))),
        students: students.map((r) => fileRow(r, studentValues(r), noteOf(r))),
      });
      saveBlob(blob, kind === 'marked' ? 'Xep_lop_danh_dau_loi.xlsx' : 'Ket_qua_xep_lop.xlsx');
    } catch {
      toast.error('Không tải được Excel file.');
    } finally {
      setBusy(false);
    }
  };

  const invalidRows: ClassImportRefusedRow[] = preview
    ? [
        ...preview.classes.filter((r) => !r.isValid).map((r) => ({
          sheet: CLASSES_SHEET,
          row: r.rowNumber,
          identifier: r.className,
          identifierColumn: CLASS_NAME_COLUMN,
          errors: r.errors,
          messages: r.messages,
        })),
        ...preview.students.filter((r) => !r.isValid).map((r) => ({
          sheet: STUDENTS_SHEET,
          row: r.rowNumber,
          identifier: r.studentCode,
          identifierColumn: STUDENT_CODE_COLUMN,
          name: r.fullName,
          errors: r.errors,
          messages: r.messages,
        })),
      ]
    : [];
  const validRows = preview ? preview.validClassRows + preview.validStudentRows : 0;
  // UC-21 step 4: every warning of the preview (ages, capacity, classes without students) is acknowledged before confirming
  const warningCount = preview?.warnings.length ?? 0;
  const diff = preview?.diff;

  return (
    <GeometricModal
      open={open}
      onClose={() => !busy && onClose()}
      title="Nhập xếp lớp từ Excel file"
      subtitle={`Năm học ${schoolYear.yearName} (Bản nháp)`}
      badgeText="Nhập từ Excel"
      icon={<FileSpreadsheet size={22} />}
      maxWidth="xl"
    >
      {step === 'select' && (
        <div style={{ display: 'flex', flexDirection: 'column', gap: 14 }}>
          <p style={{ margin: 0, fontSize: 'var(--type-helper)' }}>
            Chọn Excel file (.xlsx) theo mẫu gồm 2 trang tính: <strong>{CLASSES_SHEET}</strong> (lớp và mã giáo viên chủ nhiệm) và{' '}
            <strong>{STUDENTS_SHEET}</strong> (mã học sinh và lớp được xếp). Việc xếp lớp do nhà trường quyết định; SAWP chỉ ghi nhận
            kết quả vào năm học Bản nháp để rà soát từng lớp trước khi kích hoạt. Mỗi lần nhập, Excel file thay thế toàn bộ lớp và
            xếp lớp của năm học Bản nháp.
          </p>
          <div>
            <button type="button" className="btn btn--secondary btn--sm" onClick={handleDownloadTemplate}>
              <Download size={14} /> Tải Excel file mẫu
            </button>
          </div>
          <div style={{ display: 'flex', flexDirection: 'column', gap: 6 }}>
            <span style={{ fontWeight: 700, fontSize: 'var(--type-helper)' }}>Excel file dữ liệu xếp lớp</span>
            <FileDropZone
              inputLabel="Excel file dữ liệu xếp lớp"
              accept=".xlsx"
              wrongTypeMessage="Vui lòng chọn Excel file (.xlsx)."
              maxBytes={MAX_IMPORT_FILE_BYTES}
              tooLargeMessage={FILE_TOO_LARGE_TEXT}
              fileName={file?.name}
              disabled={busy}
              onFile={setFile}
            />
          </div>
          {/* While the server reads and checks the file */}
          {busy && <ImportProgress text={CHECKING_FILE_TEXT} />}
          <div style={{ display: 'flex', justifyContent: 'flex-end', gap: 10 }}>
            <button type="button" className="btn btn--secondary" onClick={onClose} disabled={busy}>
              Hủy
            </button>
            <button type="button" className="btn btn--primary" onClick={handlePreview} disabled={busy || !file}>
              <Upload size={16} /> {busy ? 'Đang kiểm tra...' : 'Kiểm tra Excel file'}
            </button>
          </div>
        </div>
      )}

      {step === 'preview' && preview && (
        <div style={{ display: 'flex', flexDirection: 'column', gap: 16 }} data-testid="class-import-preview">
          {preview.isReimport && (
            <div className="banner banner--warning" data-testid="class-import-replaces" style={{ fontSize: 'var(--type-helper)' }}>
              {/* One span: .banner is a flex row, so loose text around <strong> would become three columns */}
              <span>
                Năm học đã có dữ liệu xếp lớp. Excel file sẽ <strong>thay thế</strong> toàn bộ lớp và xếp lớp của bản nháp: lớp không
                có trong Excel file bị xóa, học sinh không có trong Excel file không còn được xếp lớp, lớp không có mã giáo viên sẽ chưa có
                giáo viên chủ nhiệm. Kiểm tra các khác biệt dưới đây trước khi xác nhận.
              </span>
            </div>
          )}

          <div style={{ display: 'grid', gridTemplateColumns: 'repeat(auto-fit, minmax(220px, 1fr))', gap: 10, fontSize: 'var(--type-helper)' }}>
            <div className="card" style={{ padding: 10 }}>
              Sheet <span className="import-key">{CLASSES_SHEET}</span>: {rowCountText(preview.validClassRows)} hợp lệ, {rowCountText(preview.invalidClassRows)} lỗi
            </div>
            <div className="card" style={{ padding: 10 }}>
              Sheet <span className="import-key">{STUDENTS_SHEET}</span>: {rowCountText(preview.validStudentRows)} hợp lệ, {rowCountText(preview.invalidStudentRows)} lỗi
            </div>
          </div>

          {/* OVR-13: a refused row stops the whole import, so the errors come first, with the file to fix */}
          <ClassImportErrors refusedRows={invalidRows} busy={busy} onDownloadMarkedFile={() => download('marked')} />

          {preview.isReimport && diff && (
            <div data-testid="class-import-diff" style={{ fontSize: 'var(--type-helper)' }}>
              <h4 style={{ margin: '0 0 6px' }}>Khác biệt so với bản nháp hiện tại</h4>
              <ul style={{ margin: 0, paddingLeft: 18 }}>
                <li>Lớp thêm mới: {diff.classesAdded.length ? diff.classesAdded.join(', ') : 'không có'}</li>
                <li>Lớp bị xóa: {diff.classesRemoved.length ? diff.classesRemoved.join(', ') : 'không có'}</li>
                <li>
                  Học sinh thêm vào lớp: {diff.studentsAdded.length}
                  {diff.studentsAdded.length > 0 && ` (${diff.studentsAdded.map((s) => `${s.studentCode} → ${s.toClass}`).join(', ')})`}
                </li>
                <li>
                  Học sinh chuyển lớp: {diff.studentsMoved.length}
                  {diff.studentsMoved.length > 0 && ` (${diff.studentsMoved.map((s) => `${s.studentCode}: ${s.fromClass} → ${s.toClass}`).join(', ')})`}
                </li>
                <li>
                  Học sinh bị gỡ khỏi lớp: {diff.studentsRemoved.length}
                  {diff.studentsRemoved.length > 0 && ` (${diff.studentsRemoved.map((s) => `${s.studentCode} (${s.fromClass})`).join(', ')})`}
                </li>
                <li>
                  Thay đổi giáo viên chủ nhiệm: {diff.teacherChanges.length}
                  {diff.teacherChanges.length > 0 &&
                    ` (${diff.teacherChanges.map((t) => `${t.className}: ${t.fromTeacher ?? 'chưa có'} → ${t.toTeacher ?? 'chưa có'}`).join(', ')})`}
                </li>
              </ul>
            </div>
          )}

          <ClassImportWarnings
            warnings={preview.warnings}
            classWarnings={preview.classWarnings}
            ageWarnings={preview.ageWarnings}
            keyValues={[CLASSES_SHEET, STUDENTS_SHEET, ...preview.classSummaries.map((c) => c.className)]}
          />

          <div>
            <h4 style={{ margin: '0 0 6px' }}>Danh sách lớp sau khi nhập</h4>
            <div style={{ overflowX: 'auto' }}>
              <table style={{ width: '100%', borderCollapse: 'collapse', fontSize: 'var(--type-helper)' }} data-testid="class-import-classes">
                <thead>
                  <tr>
                    <th style={headStyle}>Lớp</th>
                    <th style={headStyle}>Khối</th>
                    <th style={headStyle}>Sĩ số / Tối đa</th>
                    <th style={headStyle}>GV chủ nhiệm</th>
                    <th style={headStyle}>Trạng thái</th>
                  </tr>
                </thead>
                <tbody>
                  {preview.classSummaries.map((c) => (
                    <tr key={c.className}>
                      <td style={cellStyle}><strong>{c.className}</strong></td>
                      <td style={cellStyle}>{c.grade}</td>
                      <td style={cellStyle}>{c.isRemoved ? '—' : `${c.studentCount} / ${c.capacity}`}</td>
                      <td style={cellStyle}>
                        {c.homeroomTeacherName ? `${c.homeroomTeacherName} (${c.homeroomTeacherCode})` : 'Chưa phân công'}
                      </td>
                      <td style={cellStyle}>
                        {c.isRemoved
                          ? 'Sẽ bị xóa'
                          : c.isNew
                          ? 'Lớp mới'
                          : c.isChanged
                          ? 'Có thay đổi – cần rà soát lại'
                          : 'Không thay đổi'}
                      </td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
          </div>

          {/* The warnings are acknowledged only on a file without errors: the errors are fixed first */}
          {warningCount > 0 && invalidRows.length === 0 && (
            <label
              className="banner banner--warning"
              style={{ display: 'flex', alignItems: 'center', gap: 10, cursor: 'pointer', fontSize: 'var(--type-helper)' }}
            >
              <input
                type="checkbox"
                data-testid="class-import-warnings-acknowledged"
                checked={warningsAcknowledged}
                onChange={(e) => setWarningsAcknowledged(e.target.checked)}
              />
              <span>{`Tôi đã kiểm tra ${warningCount} cảnh báo ở trên với hồ sơ của trường.`}</span>
            </label>
          )}

          {/* While the server saves the confirmed import */}
          {saving && <ImportProgress text={SAVING_IMPORT_TEXT} />}

          <div style={{ display: 'flex', justifyContent: 'flex-end', gap: 10, flexWrap: 'wrap' }}>
            <button type="button" className="btn btn--secondary" onClick={onClose} disabled={busy}>
              Hủy
            </button>
            <button type="button" className="btn btn--secondary" onClick={() => setStep('select')} disabled={busy}>
              Chọn Excel file khác
            </button>
            <button
              type="button"
              className="btn btn--primary"
              onClick={handleConfirm}
              disabled={busy || validRows === 0 || invalidRows.length > 0 || (warningCount > 0 && !warningsAcknowledged)}
            >
              <CheckCircle2 size={16} /> {busy ? 'Đang nhập...' : `Xác nhận nhập ${rowCountText(validRows)}`}
            </button>
          </div>
        </div>
      )}

      {step === 'result' && result && (
        <div style={{ display: 'flex', flexDirection: 'column', gap: 12, fontSize: 'var(--type-helper)' }} data-testid="class-import-result">
          <p style={{ margin: 0, fontWeight: 700 }}>{SYSTEM_MESSAGES.MSG48.content}</p>
          <ul style={{ margin: 0, paddingLeft: 18 }}>
            <li>Lớp tạo mới: {result.classesCreated}</li>
            {result.classesRemoved > 0 && <li>Lớp bị xóa: {result.classesRemoved}</li>}
            <li>Học sinh được xếp lớp: {result.studentsAdded}</li>
            <li>Học sinh chuyển lớp: {result.studentsMoved}</li>
            {result.studentsRemoved > 0 && <li>Học sinh bị gỡ khỏi lớp: {result.studentsRemoved}</li>}
            <li>Thay đổi giáo viên chủ nhiệm: {result.teacherChanges}</li>
            <li>Lớp cần rà soát: {result.classesToReview}</li>
            <li>Dòng bị bỏ qua: {result.skippedRows}</li>
          </ul>
          {result.errors.length > 0 && (
            <div style={{ border: '2px solid #FECACA', background: '#FEF2F2', borderRadius: 12, padding: '10px 14px' }}>
              <div style={{ fontWeight: 800, marginBottom: 4 }}>{SYSTEM_MESSAGES.MSG49.content}</div>
              <ul style={{ margin: 0, paddingLeft: 18 }}>
                {result.errors.map((e) => (
                  <li key={e}>{e}</li>
                ))}
              </ul>
            </div>
          )}
          {(result.classes?.length ?? 0) + (result.students?.length ?? 0) > 0 && (
            <div>
              <button type="button" className="btn btn--secondary btn--sm" onClick={() => download('result')} disabled={busy}>
                <Download size={14} aria-hidden="true" /> Tải kết quả nhập (.xlsx)
              </button>
            </div>
          )}
          <div style={{ display: 'flex', justifyContent: 'flex-end' }}>
            <button type="button" className="btn btn--primary" onClick={onClose}>
              Đóng
            </button>
          </div>
        </div>
      )}
    </GeometricModal>
  );
};
