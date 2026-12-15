import React, { useEffect, useState } from 'react';
import { AlertTriangle, CheckCircle2, Download, FileSpreadsheet, Upload } from 'lucide-react';
import toast from 'react-hot-toast';
import { GeometricModal } from '../common/GeometricModal';
import { classApi } from '../../services/implementations/classApi';
import { SYSTEM_MESSAGES, getSystemMessage } from '../../constants/messages';
import { stripSpecCodes } from '../../utils/apiError';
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
import { ImportDownloads } from '../import/ImportResultParts';
import { plannedNote, saveBlob } from '../../utils/importResult';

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
      toast.error('Lỗi khi tải tệp mẫu.');
    }
  };

  const handlePreview = async () => {
    if (!file) {
      toast.error('Vui lòng chọn tệp Excel (.xlsx).');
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
    }
  };

  // Result files (the same three as the student and staff imports): both sheets in the template's layout with a
  // "Kết quả" column. Each error names its column (OVR-53), so the file marks that cell.
  const errorMessagesOf = (r: ClassImportClassRowDto | ClassImportStudentRowDto): ImportMessageDto[] => {
    const messages: ImportMessageDto[] = [];
    if (r.messages && r.messages.length > 0) {
      for (const message of r.messages) {
        messages.push({ ...message, text: stripSpecCodes(message.text) });
      }
      return messages;
    }
    // Rows checked by an older API carry only the texts
    for (const text of r.errors) {
      messages.push({ severity: 'Error', text: stripSpecCodes(text) });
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

  const download = async (kind: 'check' | 'refused' | 'result') => {
    const classes = kind === 'result' ? result?.classes ?? [] : preview?.classes ?? [];
    const students = kind === 'result' ? result?.students ?? [] : preview?.students ?? [];
    const keep = <T extends { isValid: boolean }>(rows: T[]) => (kind === 'refused' ? rows.filter((r) => !r.isValid) : rows);
    const noteOf = (r: { isValid: boolean }, hasAgeWarning = false) =>
      kind === 'refused'
        ? undefined
        : kind === 'result'
          ? info(r.isValid ? 'Đã nhập dòng này.' : 'Không nhập dòng này.')
          : hasAgeWarning && r.isValid && !warningsAcknowledged
            ? info('Kiểm tra: chỉ nhập khi đã đánh dấu kiểm tra các cảnh báo.')
            : plannedNote(r.isValid ? 'Create' : 'Error', undefined, invalidRows.length > 0);
    setBusy(true);
    try {
      const blob = await classApi.downloadClassImportResultFile({
        classes: keep(classes).map((r) => fileRow(r, classValues(r), noteOf(r))),
        students: keep(students).map((r) => fileRow(r, studentValues(r), noteOf(r, r.hasAgeWarning))),
      });
      saveBlob(blob, kind === 'check' ? 'Kiem_tra_xep_lop.xlsx' : kind === 'refused' ? 'Xep_lop_dong_loi.xlsx' : 'Ket_qua_xep_lop.xlsx');
    } catch {
      toast.error('Không tải được tệp.');
    } finally {
      setBusy(false);
    }
  };

  const invalidRows = preview
    ? [
        ...preview.classes.filter((r) => !r.isValid).map((r) => ({
          sheet: CLASSES_SHEET,
          row: r.rowNumber,
          content: [r.className, r.grade, r.homeroomTeacherCode].filter(Boolean).join(' | '),
          errors: r.errors,
        })),
        ...preview.students.filter((r) => !r.isValid).map((r) => ({
          sheet: STUDENTS_SHEET,
          row: r.rowNumber,
          content: [r.studentCode, r.fullName, r.className].filter(Boolean).join(' | '),
          errors: r.errors,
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
      title="Nhập xếp lớp từ tệp"
      subtitle={`Năm học ${schoolYear.yearName} (Bản nháp)`}
      badgeText="Nhập từ Excel"
      icon={<FileSpreadsheet size={22} />}
      maxWidth="xl"
    >
      {step === 'select' && (
        <div style={{ display: 'flex', flexDirection: 'column', gap: 14 }}>
          <p style={{ margin: 0, fontSize: 'var(--type-helper)' }}>
            Chọn tệp Excel (.xlsx) theo mẫu gồm 2 trang tính: <strong>{CLASSES_SHEET}</strong> (lớp và mã giáo viên chủ nhiệm) và{' '}
            <strong>{STUDENTS_SHEET}</strong> (mã học sinh và lớp được xếp). Việc xếp lớp do nhà trường quyết định; SAWP chỉ ghi nhận
            kết quả vào năm học Bản nháp để rà soát từng lớp trước khi kích hoạt. Mỗi lần nhập, tệp thay thế toàn bộ lớp và
            xếp lớp của năm học Bản nháp.
          </p>
          <div>
            <button type="button" className="btn btn--secondary btn--sm" onClick={handleDownloadTemplate}>
              <Download size={14} /> Tải tệp mẫu
            </button>
          </div>
          <label style={{ display: 'flex', flexDirection: 'column', gap: 6, fontWeight: 700, fontSize: 'var(--type-helper)' }}>
            Tệp dữ liệu xếp lớp
            <input
              type="file"
              accept=".xlsx"
              aria-label="Tệp dữ liệu xếp lớp"
              onChange={(e) => setFile(e.target.files?.[0] ?? null)}
            />
          </label>
          <div style={{ display: 'flex', justifyContent: 'flex-end', gap: 10 }}>
            <button type="button" className="btn btn--secondary" onClick={onClose} disabled={busy}>
              Hủy
            </button>
            <button type="button" className="btn btn--primary" onClick={handlePreview} disabled={busy || !file}>
              <Upload size={16} /> {busy ? 'Đang kiểm tra...' : 'Kiểm tra tệp'}
            </button>
          </div>
        </div>
      )}

      {step === 'preview' && preview && (
        <div style={{ display: 'flex', flexDirection: 'column', gap: 16 }} data-testid="class-import-preview">
          {preview.isReimport && (
            <div className="banner banner--warning" data-testid="class-import-replaces" style={{ fontSize: 'var(--type-helper)' }}>
              Năm học đã có dữ liệu xếp lớp. Tệp sẽ <strong>thay thế</strong> toàn bộ lớp và xếp lớp của bản nháp: lớp không có
              trong tệp bị xóa, học sinh không có trong tệp không còn được xếp lớp, lớp không có mã giáo viên sẽ chưa có giáo
              viên chủ nhiệm. Kiểm tra các khác biệt dưới đây trước khi xác nhận.
            </div>
          )}

          <div style={{ display: 'grid', gridTemplateColumns: 'repeat(auto-fit, minmax(220px, 1fr))', gap: 10, fontSize: 'var(--type-helper)' }}>
            <div className="card" style={{ padding: 10 }}>
              Trang <strong>{CLASSES_SHEET}</strong>: {preview.validClassRows} dòng hợp lệ, {preview.invalidClassRows} dòng lỗi
            </div>
            <div className="card" style={{ padding: 10 }}>
              Trang <strong>{STUDENTS_SHEET}</strong>: {preview.validStudentRows} dòng hợp lệ, {preview.invalidStudentRows} dòng lỗi
            </div>
          </div>

          <ImportDownloads
            confirmed={false}
            refusedCount={preview.invalidClassRows + preview.invalidStudentRows}
            busy={busy}
            onCheck={() => download('check')}
            onRefused={() => download('refused')}
            onResult={() => download('result')}
          />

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

          {preview.warnings.length > 0 && (
            <div data-testid="class-import-warnings" style={{ border: '2px solid #FCD34D', background: '#FFFBEB', borderRadius: 12, padding: '10px 14px', fontSize: 'var(--type-helper)' }}>
              <div style={{ fontWeight: 800, display: 'flex', gap: 6, alignItems: 'center', marginBottom: 4 }}>
                <AlertTriangle size={16} /> Cảnh báo
              </div>
              <ul style={{ margin: 0, paddingLeft: 18 }}>
                {preview.warnings.map((w) => (
                  <li key={w}>{stripSpecCodes(w)}</li>
                ))}
              </ul>
            </div>
          )}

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

          {invalidRows.length > 0 && (
            <div>
              <h4 style={{ margin: '0 0 6px' }}>Dòng lỗi – chưa dòng nào được nhập; sửa tệp rồi nhập lại toàn bộ</h4>
              <div style={{ overflowX: 'auto' }}>
                <table style={{ width: '100%', borderCollapse: 'collapse', fontSize: 'var(--type-helper)' }} data-testid="class-import-errors">
                  <thead>
                    <tr>
                      <th style={headStyle}>Trang</th>
                      <th style={headStyle}>Dòng</th>
                      <th style={headStyle}>Dữ liệu</th>
                      <th style={headStyle}>Lý do</th>
                    </tr>
                  </thead>
                  <tbody>
                    {invalidRows.map((r) => (
                      <tr key={`${r.sheet}-${r.row}`}>
                        <td style={cellStyle}>{r.sheet}</td>
                        <td style={cellStyle}>{r.row}</td>
                        <td style={cellStyle}>{r.content}</td>
                        <td style={{ ...cellStyle, color: 'var(--text-error)' }}>{r.errors.map((e) => stripSpecCodes(e)).join(' ')}</td>
                      </tr>
                    ))}
                  </tbody>
                </table>
              </div>
            </div>
          )}

          {warningCount > 0 && (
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

          <div style={{ display: 'flex', justifyContent: 'flex-end', gap: 10, flexWrap: 'wrap' }}>
            <button type="button" className="btn btn--secondary" onClick={onClose} disabled={busy}>
              Hủy
            </button>
            <button type="button" className="btn btn--secondary" onClick={() => setStep('select')} disabled={busy}>
              Chọn tệp khác
            </button>
            <button
              type="button"
              className="btn btn--primary"
              onClick={handleConfirm}
              disabled={busy || validRows === 0 || invalidRows.length > 0 || (warningCount > 0 && !warningsAcknowledged)}
            >
              <CheckCircle2 size={16} /> {busy ? 'Đang nhập...' : `Xác nhận nhập ${validRows} dòng`}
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
                  <li key={e}>{stripSpecCodes(e)}</li>
                ))}
              </ul>
            </div>
          )}
          {(result.classes?.length ?? 0) + (result.students?.length ?? 0) > 0 && (
            <ImportDownloads
              confirmed
              refusedCount={0}
              busy={busy}
              onCheck={() => download('check')}
              onRefused={() => download('refused')}
              onResult={() => download('result')}
            />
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
