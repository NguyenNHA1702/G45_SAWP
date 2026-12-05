const pad = (n: number) => String(n).padStart(2, '0');

let clockOffsetMs = 0;

/** Returns the current school Date, shifted by any active /api/dev/clock override. */
export const schoolNow = (): Date => new Date(Date.now() + clockOffsetMs);

/**
 * Syncs the frontend clock offset with the backend /api/dev/clock endpoint (dev only).
 * Silently no-ops if the endpoint is disabled (404) or unreachable.
 */
export const syncDevClock = async (): Promise<void> => {
  try {
    const base = (import.meta.env.VITE_API_BASE_URL as string | undefined) || '/api';
    const url = `${base.replace(/\/$/, '')}/dev/clock`;
    const controller = new AbortController();
    const timer = setTimeout(() => controller.abort(), 800);
    const res = await fetch(url, { signal: controller.signal });
    clearTimeout(timer);
    if (!res.ok) return;
    const data = (await res.json()) as { schoolNow?: string; isOverridden?: boolean };
    if (data.isOverridden && data.schoolNow) {
      const targetMs = new Date(data.schoolNow).getTime();
      if (!Number.isNaN(targetMs)) {
        clockOffsetMs = targetMs - Date.now();
        return;
      }
    }
    clockOffsetMs = 0;
  } catch {
    // Ignore when backend is offline or dev clock is disabled
  }
};

/**
 * Keeps the frontend clock offset in step with runtime changes to /api/dev/clock (dev only).
 * Polls every few seconds, so a clock change in the backend reaches open pages without a reload.
 */
export const startDevClockSync = (intervalMs = 5000): void => {
  if (!import.meta.env.DEV) return;
  setInterval(() => void syncDevClock(), intervalMs);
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
  const d = typeof dateInput === 'string' ? new Date(dateInput) : dateInput;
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
  const d = typeof dateInput === 'string' ? new Date(ensureUtcSuffix(dateInput)) : dateInput;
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
    const d = typeof dateInput === 'string' ? new Date(ensureUtcSuffix(dateInput)) : dateInput;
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
    const d = typeof dateInput === 'string' ? new Date(ensureUtcSuffix(dateInput.trim())) : dateInput;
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
