const pad = (n: number) => String(n).padStart(2, '0');

const MILLISECONDS_PER_MINUTE = 60_000;

/** How long to wait for the server's time before going on with the device's clock. */
const SERVER_TIME_TIMEOUT_MS = 800;

/** Server time minus device time, in milliseconds. 0 until the first answer of /api/clock. */
let serverOffsetMs = 0;

/** The school time zone as minutes ahead of UTC. Vietnam (UTC+7) until the server says otherwise. */
let schoolUtcOffsetMinutes = 7 * 60;

/** The current instant by the server's clock. Use it for timestamps sent to the server. */
export const serverNow = (): Date => new Date(Date.now() + serverOffsetMs);

/**
 * The same instant as a Date whose local parts (getFullYear, getHours, ...) show the school's wall-clock time, whatever
 * time zone the device is in. Use it for calendar work only, never as a timestamp (no toISOString on it).
 */
export const toSchoolWallTime = (instant: Date): Date => {
  const minutesToShift = schoolUtcOffsetMinutes + instant.getTimezoneOffset();
  return new Date(instant.getTime() + minutesToShift * MILLISECONDS_PER_MINUTE);
};

/** School wall-clock time now: "today", the current week, date limits. */
export const schoolNow = (): Date => toSchoolWallTime(serverNow());

/** The instant of a school wall-clock time typed by the user, e.g. "2026-12-14T09:00" from a datetime-local input. */
export const schoolInputToInstant = (value: string): Date => {
  const sameFieldsInUtc = new Date(`${value}Z`);
  return new Date(sameFieldsInUtc.getTime() - schoolUtcOffsetMinutes * MILLISECONDS_PER_MINUTE);
};

/** Reads the server's time from /api/clock. On any failure the last known difference is kept. */
export const syncServerClock = async (): Promise<void> => {
  try {
    const base = (import.meta.env.VITE_API_BASE_URL as string | undefined) || '/api';
    const url = `${base.replace(/\/$/, '')}/clock`;
    const controller = new AbortController();
    const timer = setTimeout(() => controller.abort(), SERVER_TIME_TIMEOUT_MS);
    const sentAt = Date.now();
    const response = await fetch(url, { signal: controller.signal, cache: 'no-store' });
    clearTimeout(timer);
    if (!response.ok) return;
    const data = (await response.json()) as { utcNow?: string; utcOffsetMinutes?: number };
    if (!data.utcNow || typeof data.utcOffsetMinutes !== 'number') return;
    const serverTime = new Date(data.utcNow).getTime();
    if (Number.isNaN(serverTime)) return;
    // The server read its clock about half-way between sending the request and receiving the answer
    const deviceTime = (sentAt + Date.now()) / 2;
    serverOffsetMs = serverTime - deviceTime;
    schoolUtcOffsetMinutes = data.utcOffsetMinutes;
  } catch {
    // Offline or the server is down: keep the last known difference
  }
};

/** Keeps the difference up to date: the device clock can be changed while the page is open. */
export const startServerClockSync = (intervalMs: number): void => {
  setInterval(() => void syncServerClock(), intervalMs);
};

/** Date -> "yyyy-MM-dd" theo giờ máy (không dùng toISOString vì bị lệch UTC) */
export const toIsoDate = (d: Date): string =>
  `${d.getFullYear()}-${pad(d.getMonth() + 1)}-${pad(d.getDate())}`;

export const todayIso = (): string => toIsoDate(schoolNow());

export const toLocalDateIso = (dateInput: string | Date | null | undefined): string => {
  if (!dateInput) return '';
  if (typeof dateInput === 'string') {
    const trimmed = dateInput.trim();
    if (/^\d{4}-\d{2}-\d{2}$/.test(trimmed) || /^\d{4}-\d{2}-\d{2}T00:00:00(?:\.0+)?$/.test(trimmed)) {
      return trimmed.slice(0, 10);
    }
  }
  const d = typeof dateInput === 'string' ? toSchoolWallTime(new Date(dateInput)) : dateInput;
  return isNaN(d.getTime()) ? '' : toIsoDate(d);
};

/** "2026-10-19" -> "19/10/2026" */
export const formatViDate = (iso: string): string => {
  const [y, m, d] = iso.slice(0, 10).split('-');
  return `${d}/${m}/${y}`;
};

/** "2026-10-19" -> "19-10-2026" */
export const formatDateDDMMYYYY = (dateInput: string | Date | null | undefined): string => {
  if (!dateInput) return '';
  if (typeof dateInput === 'string') {
    const trimmed = dateInput.trim();
    if (/^\d{4}-\d{2}-\d{2}/.test(trimmed)) {
      const [y, m, d] = trimmed.slice(0, 10).split('-');
      return `${d}-${m}-${y}`;
    }
    const ddmmyyyy = trimmed.match(/^(\d{2})[-/](\d{2})[-/](\d{4})$/);
    if (ddmmyyyy) {
      return `${ddmmyyyy[1]}-${ddmmyyyy[2]}-${ddmmyyyy[3]}`;
    }
  }
  const d = typeof dateInput === 'string' ? toSchoolWallTime(new Date(ensureUtcSuffix(dateInput))) : dateInput;
  if (Number.isNaN(d.getTime())) return String(dateInput);
  return `${pad(d.getDate())}-${pad(d.getMonth() + 1)}-${d.getFullYear()}`;
};

/** "28-11-2026" (hoặc "28/11/2026") -> "2026-11-28", trả về null nếu không hợp lệ */
export const parseDDMMYYYYToIso = (input: string): string | null => {
  const match = input.trim().match(/^(\d{1,2})[-/](\d{1,2})[-/](\d{4})$/);
  if (!match) return null;
  const day = Number(match[1]);
  const month = Number(match[2]);
  const year = Number(match[3]);
  if (year < 1900 || year > 2100 || month < 1 || month > 12 || day < 1 || day > 31) {
    return null;
  }
  const check = new Date(Date.UTC(year, month - 1, day));
  if (
    check.getUTCFullYear() !== year ||
    check.getUTCMonth() !== month - 1 ||
    check.getUTCDate() !== day
  ) {
    return null;
  }
  return `${year}-${pad(month)}-${pad(day)}`;
};

export const ensureUtcSuffix = (iso: string): string => {
  const trimmed = iso.trim();
  if (/^\d{4}-\d{2}-\d{2}T\d{2}:\d{2}/.test(trimmed) && !/[Zz]|[+-]\d{2}:?\d{2}$/.test(trimmed)) {
    return `${trimmed}Z`;
  }
  return trimmed;
};

export const formatViDateTime = (iso: string): string =>
  new Date(ensureUtcSuffix(iso)).toLocaleString('vi-VN', {
    timeZone: 'Asia/Ho_Chi_Minh',
    dateStyle: 'short',
    timeStyle: 'short',
  });

/** Hiển thị đầy đủ HH:mm:ss DD/MM/YYYY theo múi giờ Việt Nam (UTC+7) */
export const formatViFullDateTime = (iso: string): string => {
  if (!iso) return '';
  const d = new Date(ensureUtcSuffix(iso));
  if (Number.isNaN(d.getTime())) return iso;
  return d.toLocaleString('vi-VN', {
    timeZone: 'Asia/Ho_Chi_Minh',
  });
};

/** Hiển thị HH:mm theo múi giờ Việt Nam (UTC+7) */
export const formatViTime = (iso: string): string => {
  if (!iso) return '';
  const d = new Date(ensureUtcSuffix(iso));
  if (Number.isNaN(d.getTime())) return iso;
  return d.toLocaleTimeString('vi-VN', {
    timeZone: 'Asia/Ho_Chi_Minh',
    hour: '2-digit',
    minute: '2-digit',
    hour12: false,
  });
};

/** Tính ngày Thứ Hai của tuần kế tiếp (dạng YYYY-MM-DD theo giờ máy) */
export const getNextMondayIso = (baseDate: Date = schoolNow()): string => {
  const d = new Date(baseDate);
  const day = d.getDay(); // 0 is Sunday, 1 is Monday, ..., 6 is Saturday
  const diff = day === 0 ? 1 : 8 - day;
  d.setDate(d.getDate() + diff);
  return toIsoDate(d);
};

/** Chuẩn hóa hiển thị DD/MM/YYYY cho mọi ngày tháng (giữ nguyên date-only, chuyển UTC sang giờ máy nếu có giờ/múi giờ) */
export const formatDDMMYYYY = (dateInput: string | Date | null | undefined): string => {
  if (!dateInput) return 'N/A';
  try {
    if (typeof dateInput === 'string') {
      const trimmed = dateInput.trim();
      // Chỉ cắt trực tiếp khi là ngày thuần YYYY-MM-DD hoặc mốc 00:00:00 không kèm múi giờ
      if (/^\d{4}-\d{2}-\d{2}$/.test(trimmed) || /^\d{4}-\d{2}-\d{2}T00:00:00(?:\.0+)?$/.test(trimmed)) {
        const parts = trimmed.slice(0, 10).split('-');
        return `${parts[2]}/${parts[1]}/${parts[0]}`;
      }
      // Nếu chuỗi dạng DD/MM/YYYY sẵn
      if (/^\d{2}\/\d{2}\/\d{4}$/.test(trimmed)) {
        return trimmed;
      }
    }
    const d = typeof dateInput === 'string' ? toSchoolWallTime(new Date(ensureUtcSuffix(dateInput))) : dateInput;
    if (isNaN(d.getTime())) {
      return String(dateInput);
    }
    const day = pad(d.getDate());
    const month = pad(d.getMonth() + 1);
    const year = d.getFullYear();
    return `${day}/${month}/${year}`;
  } catch {
    return String(dateInput);
  }
};

/** Chuẩn hóa hiển thị HH:mm - DD/MM/YYYY theo giờ địa phương */
export const formatDDMMYYYYHHMM = (dateInput: string | Date | null | undefined): string => {
  if (!dateInput) return 'N/A';
  try {
    const d = typeof dateInput === 'string' ? toSchoolWallTime(new Date(ensureUtcSuffix(dateInput.trim()))) : dateInput;
    if (isNaN(d.getTime())) {
      return formatDDMMYYYY(dateInput);
    }
    return `${pad(d.getHours())}:${pad(d.getMinutes())} · ${pad(d.getDate())}/${pad(d.getMonth() + 1)}/${d.getFullYear()}`;
  } catch {
    return formatDDMMYYYY(dateInput);
  }
};

export const monthRange = (year: number, month1to12: number): { from: string; to: string } => {
  const from = new Date(year, month1to12 - 1, 1);
  const to = new Date(year, month1to12, 0);
  return { from: toIsoDate(from), to: toIsoDate(to) };
};

export interface TransferEffectiveDateBounds {
  minDate: string;
  maxDate?: string;
  schoolYearStartDate?: string;
  schoolYearEndDate?: string;
  schoolYearName?: string;
  isSchoolYearEnded: boolean;
  defaultDate: string;
}

/**
 * Computes valid [min, max] date bounds and clamped default date for a class transfer effective date
 * inside the active school year (never in the past and never outside [StartDate, EndDate]).
 */
export const getTransferEffectiveDateBounds = (
  todayIsoStr: string,
  schoolYear?: { yearName?: string; startDate?: string; endDate?: string } | null
): TransferEffectiveDateBounds => {
  const startIso = schoolYear?.startDate ? schoolYear.startDate.slice(0, 10) : undefined;
  const endIso = schoolYear?.endDate ? schoolYear.endDate.slice(0, 10) : undefined;
  const minDate = startIso && startIso > todayIsoStr ? startIso : todayIsoStr;
  const isSchoolYearEnded = Boolean(endIso && endIso < todayIsoStr);

  const nextMonday = getNextMondayIso();
  let defaultDate = nextMonday < minDate ? minDate : nextMonday;
  if (isSchoolYearEnded) {
    defaultDate = '';
  } else if (endIso && defaultDate > endIso) {
    defaultDate = endIso >= minDate ? endIso : '';
  }

  return {
    minDate,
    maxDate: endIso,
    schoolYearStartDate: startIso,
    schoolYearEndDate: endIso,
    schoolYearName: schoolYear?.yearName,
    isSchoolYearEnded,
    defaultDate,
  };
};

/** Validates a class transfer effective date string and DateInput text state against school year bounds. */
export const validateTransferEffectiveDateInput = (
  isoDate: string,
  textState: 'valid' | 'empty' | 'invalid',
  todayIsoStr: string,
  bounds: TransferEffectiveDateBounds,
  required: boolean,
  fieldLabel: string
): string | null => {
  if (bounds.isSchoolYearEnded && (required || isoDate || textState === 'invalid')) {
    return `Năm học${bounds.schoolYearName ? ` ${bounds.schoolYearName}` : ''} đã kết thúc vào ngày ${formatDDMMYYYY(bounds.schoolYearEndDate!)}, không thể đặt ngày hiệu lực chuyển lớp.`;
  }

  if (textState === 'invalid') {
    if (bounds.schoolYearStartDate && bounds.schoolYearEndDate) {
      return `${fieldLabel} phải nằm trong thời gian năm học hiện tại (${formatDDMMYYYY(bounds.schoolYearStartDate)} - ${formatDDMMYYYY(bounds.schoolYearEndDate)}) và không ở quá khứ.`;
    }
    return `${fieldLabel} không hợp lệ.`;
  }

  if (!isoDate) {
    return required ? `Vui lòng chọn ${fieldLabel.toLowerCase()} (không được để trống).` : null;
  }

  if (isoDate < todayIsoStr) {
    return `${fieldLabel} không được là ngày trong quá khứ.`;
  }

  if (
    bounds.schoolYearStartDate &&
    bounds.schoolYearEndDate &&
    (isoDate < bounds.schoolYearStartDate || isoDate > bounds.schoolYearEndDate)
  ) {
    return `${fieldLabel} phải nằm trong thời gian năm học hiện tại (${formatDDMMYYYY(bounds.schoolYearStartDate)} - ${formatDDMMYYYY(bounds.schoolYearEndDate)}).`;
  }

  return null;
};
