import { useCallback, useEffect, useMemo, useState } from 'react';
import { attendanceApi } from '../services/implementations/attendanceApi';
import { ApiError, asApiError } from '../utils/apiError';
import type { AttendanceSession, AttendanceSheet, AttendanceStatus, AttendanceSummary } from '../types/attendance.types';

export interface DraftRow {
  status: AttendanceStatus | null;
  remarks: string;
}
export type DraftMap = Record<number, DraftRow>;

// OVR-74: the API already fills a student with a leave request with the status the request suggests (Vắng có phép when
// approved, Vắng không phép while it waits or after a rejection) and a remark naming the request.
const buildDraft = (sheet: AttendanceSheet): DraftMap => {
  const map: DraftMap = {};
  for (const e of sheet.entries) {
    const status = e.status ?? (e.leave ? e.suggestedStatus : null);
    map[e.studentId] = { status, remarks: e.remarks ?? '' };
  }
  return map;
};

// OVR-74: the statuses the Teacher has chosen but not saved are kept in the browser, per class, date and session, so that
// leaving the page (e.g. to read a leave request on a phone) or a reload does not lose them.
const STORED_DRAFT_KEY_PREFIX = 'sawp.attendanceDraft';
// A kept draft older than this is dropped: it belongs to another school day's work
const STORED_DRAFT_MAX_AGE_MS = 12 * 60 * 60 * 1000;

// A tab that was hidden at least this long is loaded again when it comes back: someone may have reviewed a leave request
// or saved the sheet meanwhile. A short switch (e.g. to copy a phone number) does not reload.
const RELOAD_AFTER_HIDDEN_MS = 10 * 1000;

interface StoredDraftRow extends DraftRow {
  /** The values the sheet had when the Teacher changed the row; the row is restored only if they are still the same. */
  baseStatus: AttendanceStatus | null;
  baseRemarks: string;
}

interface StoredDraft {
  savedAt: number;
  rows: Record<number, StoredDraftRow>;
}

const storedDraftKey = (classId: number, date: string, session: AttendanceSession) =>
  `${STORED_DRAFT_KEY_PREFIX}:${classId}:${date}:${session}`;

function readStoredDraft(key: string): StoredDraft | null {
  try {
    const text = window.localStorage.getItem(key);
    if (!text) return null;
    const stored = JSON.parse(text) as StoredDraft;
    const isTooOld = Date.now() - stored.savedAt > STORED_DRAFT_MAX_AGE_MS;
    if (isTooOld) {
      window.localStorage.removeItem(key);
      return null;
    }
    return stored;
  } catch {
    // Storage blocked (e.g. private browsing) or a broken value: work without a kept draft
    return null;
  }
}

function writeStoredDraft(key: string, rows: Record<number, StoredDraftRow>) {
  try {
    if (Object.keys(rows).length === 0) {
      window.localStorage.removeItem(key);
      return;
    }
    const stored: StoredDraft = { savedAt: Date.now(), rows };
    window.localStorage.setItem(key, JSON.stringify(stored));
  } catch {
    // Storage full or blocked: the draft stays in memory only
  }
}

function removeStoredDraft(key: string) {
  try {
    window.localStorage.removeItem(key);
  } catch {
    // Nothing to do
  }
}

/**
 * Puts the kept rows back into a freshly loaded draft. A row is restored only while the sheet still has the value it had
 * when the Teacher changed it, so a save made since (on another phone, or by Office Staff) is never overwritten.
 * Returns how many students were restored.
 */
function applyStoredDraft(sheet: AttendanceSheet, draft: DraftMap, stored: StoredDraft | null): number {
  if (!stored) return 0;
  let restored = 0;
  for (const e of sheet.entries) {
    const row = stored.rows[e.studentId];
    if (!row) continue;
    const sheetStatus = draft[e.studentId]?.status ?? null;
    const sheetRemarks = draft[e.studentId]?.remarks ?? '';
    const sheetUnchanged = row.baseStatus === sheetStatus && row.baseRemarks === sheetRemarks;
    if (!sheetUnchanged) continue;
    draft[e.studentId] = { status: row.status, remarks: row.remarks };
    restored++;
  }
  return restored;
}

export function useAttendanceSheet(classId: number | null, date: string, session: AttendanceSession) {
  const [sheet, setSheet] = useState<AttendanceSheet | null>(null);
  const [draft, setDraft] = useState<DraftMap>({});
  const [loading, setLoading] = useState(false);
  const [saving, setSaving] = useState(false);
  const [error, setError] = useState<ApiError | null>(null);
  const [reloadKey, setReloadKey] = useState(0);
  // The values each row had when the sheet was loaded, to know which rows the Teacher changed
  const [baseDraft, setBaseDraft] = useState<DraftMap>({});
  // How many students got back a status that was chosen but not saved (OVR-74), for a notice above the sheet
  const [restoredCount, setRestoredCount] = useState(0);
  // The storage key of the sheet that is loaded now. Changing class, date or session keeps the old sheet in state until
  // the new one arrives, so the draft is written under the key of the sheet it belongs to, not the newly chosen one.
  const [loadedKey, setLoadedKey] = useState<string | null>(null);

  // 1. Load bảng điểm danh mỗi khi đổi lớp / ngày / buổi / reload
  useEffect(() => {
    if (classId === null) {
      setSheet(null);
      setDraft({});
      setBaseDraft({});
      setLoadedKey(null);
      return;
    }
    let cancelled = false;
    setLoading(true);
    setError(null);
    attendanceApi
      .getSheet(classId, date, session)
      .then((s) => {
        if (cancelled) return;
        const key = storedDraftKey(classId, date, session);
        const loadedDraft = buildDraft(s);
        const restoredDraft = { ...loadedDraft };
        const restored = applyStoredDraft(s, restoredDraft, readStoredDraft(key));
        setLoadedKey(key);
        setSheet(s);
        setBaseDraft(loadedDraft);
        setDraft(restoredDraft);
        setRestoredCount(restored);
      })
      .catch((e: unknown) => {
        if (cancelled) return;
        setSheet(null);
        setError(asApiError(e));
      })
      .finally(() => {
        if (!cancelled) setLoading(false);
      });
    return () => {
      cancelled = true;
    };
  }, [classId, date, session, reloadKey]);

  // 1a. OVR-74: load the sheet again when the Teacher comes back to it. Going back inside the app mounts the page again
  // (a new load); a page the browser restores from its back/forward cache, or a phone tab brought back after a while,
  // keeps its old state, so it reloads here. The kept draft is put back by the load (applyStoredDraft).
  useEffect(() => {
    let hiddenSince: number | null = null;
    const onVisibilityChange = () => {
      if (document.visibilityState === 'hidden') {
        hiddenSince = Date.now();
        return;
      }
      const wasHiddenLongEnough = hiddenSince !== null && Date.now() - hiddenSince >= RELOAD_AFTER_HIDDEN_MS;
      hiddenSince = null;
      if (wasHiddenLongEnough) setReloadKey((k) => k + 1);
    };
    const onPageShow = (event: PageTransitionEvent) => {
      if (event.persisted) setReloadKey((k) => k + 1);
    };
    document.addEventListener('visibilitychange', onVisibilityChange);
    window.addEventListener('pageshow', onPageShow);
    return () => {
      document.removeEventListener('visibilitychange', onVisibilityChange);
      window.removeEventListener('pageshow', onPageShow);
    };
  }, []);

  // 1b. OVR-74: keep the changed rows in the browser while they are not saved
  useEffect(() => {
    if (loadedKey === null || !sheet) return;
    const rows: Record<number, StoredDraftRow> = {};
    for (const e of sheet.entries) {
      const current = draft[e.studentId];
      const base = baseDraft[e.studentId];
      if (!current || !base) continue;
      const changed = current.status !== base.status || current.remarks !== base.remarks;
      if (changed) {
        rows[e.studentId] = { ...current, baseStatus: base.status, baseRemarks: base.remarks };
      }
    }
    writeStoredDraft(loadedKey, rows);
  }, [loadedKey, sheet, draft, baseDraft]);

  // 2. Thao tác sửa draft
  const setStatus = useCallback((studentId: number, status: AttendanceStatus) => {
    const entry = sheet?.entries.find((e) => e.studentId === studentId);
    const hasApprovedLeave = entry?.leave?.status === 'Approved';
    setDraft((prev) => {
      const current = prev[studentId];
      let nextRemarks = current?.remarks ?? '';
      if (status === 'ExcusedAbsence' && !hasApprovedLeave && !nextRemarks.trim()) {
        nextRemarks = 'Xin phép ngoài hệ thống';
      } else if (status !== 'ExcusedAbsence' && nextRemarks.trim() === 'Xin phép ngoài hệ thống') {
        nextRemarks = '';
      }
      return { ...prev, [studentId]: { ...current, status, remarks: nextRemarks } };
    });
  }, [sheet]);

  const setRemarks = useCallback((studentId: number, remarks: string) => {
    setDraft((prev) => ({ ...prev, [studentId]: { ...prev[studentId], remarks } }));
  }, []);

  /** Điền nhanh: HS chưa chọn -> trạng thái gợi ý (Có mặt, hoặc Vắng có phép nếu có đơn đã duyệt) */
  const fillSuggested = useCallback(() => {
    if (!sheet) return;
    setDraft((prev) => {
      const next = { ...prev };
      for (const e of sheet.entries) {
        if (next[e.studentId]?.status == null) next[e.studentId] = { ...next[e.studentId], status: e.suggestedStatus };
      }
      return next;
    });
  }, [sheet]);

  const reset = useCallback(() => {
    if (sheet) setDraft(buildDraft(sheet));
    setRestoredCount(0);
  }, [sheet]);

  // 3. Giá trị dẫn xuất
  const summary = useMemo<AttendanceSummary>(() => {
    const s: AttendanceSummary = { total: 0, present: 0, late: 0, excusedAbsence: 0, unexcusedAbsence: 0, notMarked: 0 };
    for (const row of Object.values(draft)) {
      s.total++;
      switch (row.status) {
        case 'Present': s.present++; break;
        case 'Late': s.late++; break;
        case 'ExcusedAbsence': s.excusedAbsence++; break;
        case 'UnexcusedAbsence': s.unexcusedAbsence++; break;
        default: s.notMarked++;
      }
    }
    return s;
  }, [draft]);

  const isDirty = useMemo(
    () =>
      !!sheet &&
      sheet.entries.some((e) => {
        const d = draft[e.studentId];
        return !!d && (d.status !== e.status || d.remarks !== (e.remarks ?? ''));
      }),
    [sheet, draft],
  );

  /**
   * What this save does to the lunches, for the confirmation dialog (ATT-10: only a new excused absence in the morning
   * cancels the day's lunch, and only before the lunch cutoff; the server says afterwards what it did).
   *  - newlyExcused: students marked excused absent by this save;
   *  - lunchToCancel: of those, the ones whose lunch is still active (the save cancels it before the cutoff);
   *  - cancelledByLeave: students absent under a leave request whose lunch was already cancelled when the Parent sent it;
   *  - lunchToRestore: students changed from excused absent to present or late whose lunch this sheet cancelled earlier
   *    (the save gives it back);
   *  - attendingDespiteLeave: students changed to present or late whose lunch was cancelled by their leave request (the
   *    save does not give it back; the server warns about each one).
   * The counts follow the server's save (AttendanceService.RecordDailyAttendanceAsync, "LunchAdjust"): lunches change
   * only for the morning session and only for students whose status this save changes.
   */
  const impact = useMemo(() => {
    let newlyExcused = 0;
    let lunchToCancel = 0;
    let cancelledByLeave = 0;
    let lunchToRestore = 0;
    let attendingDespiteLeave = 0;
    if (sheet) {
      for (const entry of sheet.entries) {
        const newStatus = draft[entry.studentId]?.status;
        const becomesExcused = newStatus === 'ExcusedAbsence' && entry.status !== 'ExcusedAbsence';
        const changed = newStatus !== undefined && newStatus !== entry.status;
        const becomesAttending = changed && (newStatus === 'Present' || newStatus === 'Late');
        const leavesExcused = entry.status === 'ExcusedAbsence' && becomesAttending;
        if (newStatus === 'ExcusedAbsence' && entry.lunchCancelledBy === 'Leave') {
          cancelledByLeave++;
        }
        if (becomesExcused) {
          newlyExcused++;
          if (session === 'Morning' && entry.hasLunch) lunchToCancel++;
        }
        if (leavesExcused && session === 'Morning' && entry.lunchCancelledBy === 'Attendance') {
          lunchToRestore++;
        }
        if (becomesAttending && session === 'Morning' && entry.lunchCancelledBy === 'Leave') {
          attendingDespiteLeave++;
        }
      }
    }
    return { newlyExcused, lunchToCancel, cancelledByLeave, lunchToRestore, attendingDespiteLeave };
  }, [sheet, draft, session]);

  // 4. Submit
  const submit = useCallback(async (correctionReason?: string) => {
    if (!sheet || classId === null) throw new ApiError('Chưa chọn lớp.', 'MSG01');
    const entries = sheet.entries.map((e) => {
      const d = draft[e.studentId];
      if (!d?.status) throw new ApiError(`Học sinh ${e.fullName} chưa được điểm danh.`, 'MSG01');
      return { studentId: e.studentId, status: d.status, remarks: d.remarks.trim() || null };
    });
    setSaving(true);
    try {
      const res = await attendanceApi.submitSheet(classId, {
        date,
        session,
        entries,
        correctionReason: correctionReason?.trim() || null,
      });
      // Saved: the kept draft is no longer needed
      removeStoredDraft(storedDraftKey(classId, date, session));
      setRestoredCount(0);
      setReloadKey((k) => k + 1);
      return res;
    } finally {
      setSaving(false);
    }
  }, [sheet, classId, date, session, draft]);

  const reload = useCallback(() => setReloadKey((k) => k + 1), []);

  return { sheet, draft, loading, saving, error, summary, isDirty, impact, restoredCount, setStatus, setRemarks, fillSuggested, reset, submit, reload };
}
