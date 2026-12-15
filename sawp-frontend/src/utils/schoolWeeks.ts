import { schoolNow } from './date';

/**
 * The study weeks of a school year, for the week pickers of the contact book (UC-63: "Tuần 1..N").
 * Week 1 starts on the Monday of the week that holds the school year's first day; a week runs Monday to Sunday.
 * Without dates (no active school year loaded yet) the year 01/09/2026 – 30/06/2027 is assumed.
 */
export interface SchoolWeekOption {
  weekNumber: number;
  label: string;
  isFuture: boolean;
}

export function computeSchoolWeeks(startDateStr?: string, endDateStr?: string): {
  weeks: SchoolWeekOption[];
  currentWeek: number;
} {
  const start = startDateStr ? new Date(startDateStr) : new Date(2026, 8, 1);
  const end = endDateStr ? new Date(endDateStr) : new Date(2027, 5, 30);
  const startDay = new Date(start.getFullYear(), start.getMonth(), start.getDate());
  const endDay = new Date(end.getFullYear(), end.getMonth(), end.getDate());

  const diffToMonday = (startDay.getDay() + 6) % 7;
  const week1Monday = new Date(startDay);
  week1Monday.setDate(startDay.getDate() - diffToMonday);

  const msPerDay = 86400000;
  const totalDays = Math.max(7, Math.ceil((endDay.getTime() - week1Monday.getTime()) / msPerDay) + 1);
  const totalWeeks = Math.min(52, Math.max(1, Math.ceil(totalDays / 7)));

  const now = schoolNow();
  const today = new Date(now.getFullYear(), now.getMonth(), now.getDate());
  const daysSinceStart = Math.floor((today.getTime() - week1Monday.getTime()) / msPerDay);
  const currentWeek = Math.min(totalWeeks, Math.max(1, Math.floor(daysSinceStart / 7) + 1));

  const fmt = (d: Date) =>
    `${String(d.getDate()).padStart(2, '0')}/${String(d.getMonth() + 1).padStart(2, '0')}`;

  const weeks: SchoolWeekOption[] = [];
  for (let w = 1; w <= totalWeeks; w++) {
    const wStart = new Date(week1Monday);
    wStart.setDate(week1Monday.getDate() + (w - 1) * 7);
    const wEnd = new Date(wStart);
    wEnd.setDate(wStart.getDate() + 6);
    weeks.push({
      weekNumber: w,
      label: `Tuần ${w} (${fmt(wStart)} – ${fmt(wEnd)})`,
      isFuture: w > currentWeek,
    });
  }
  return { weeks, currentWeek };
}
