// One standard lunch for every registered student (OVR-14): there are no meal types, diets or allergen tags.

export type DishCategory = 'Starch' | 'MainDish' | 'SideDish' | 'Soup' | 'Dessert' | 1 | 2 | 3 | 4 | 5;

export interface DishSummary {
  id: number;
  name: string;
  category: DishCategory;
}

export interface Dish extends DishSummary {
  isActive: boolean;
  updatedAt: string;
}

export interface UpsertDishPayload {
  name: string;
  category: number;
  isActive: boolean;
}

export interface WeeklyMenuTemplateItem {
  dayOfWeek: number;
  dishId: number;
  dishName: string;
  category: DishCategory;
  sortOrder: number;
}

export interface WeeklyMenuTemplate {
  id: number;
  name: string;
  description?: string | null;
  isActive: boolean;
  updatedAt: string;
  items: WeeklyMenuTemplateItem[];
}

export interface WeeklyMenuTemplateItemInput {
  dayOfWeek: number;
  dishId: number;
  sortOrder: number;
}

export interface UpsertWeeklyMenuTemplatePayload {
  name: string;
  description?: string;
  isActive: boolean;
  items: WeeklyMenuTemplateItemInput[];
}

export interface ApplyMenuTemplatePayload {
  fromDate: string;
  toDate: string;
  cutoffTime?: string;
  overwriteExistingMenus: boolean;
}

export interface ApplyMenuTemplateResult {
  appliedDates: string[];
  skippedLockedDates: string[];
  skippedNonSchoolDates: string[];
  skippedExistingDates: string[];
}

export type LunchCancellationSource = 'Parent' | 'Leave' | 'Attendance' | 'Staff' | 1 | 2 | 3 | 4;

export interface ClassHeadcount {
  classId: number;
  className: string;
  meals: number;
  deductedByAttendance: number;
  attendanceSubmitted: boolean;
}

export interface MealHeadcount {
  date: string;
  isServiceDay: boolean;
  isFinalized: boolean;
  finalizeTime: string; // the meal cut-off time, e.g. "08:15:00"
  totalMeals: number;
  deductedByAttendance: number;
  deductedByLeave: number;
  classes: ClassHeadcount[];
}

export interface ClassMealSummary {
  classId: number;
  className: string;
  grade: number;
  initialRegistered: number;
  cancelledCount: number;
  actualCount: number;
}

export interface MealAuditLog {
  studentId: number;
  studentCode: string;
  studentName: string;
  className: string;
  changeType: 'AutoCancelled' | 'ParentCancelled' | 'Restored' | 'LateAdded' | string;
  reason: string;
  timestamp: string;
  isBeforeCutoff: boolean;
}

export interface StudentMealOperationItem {
  registrationId: number;
  studentId: number;
  studentCode: string;
  studentName: string;
  classId: number;
  className: string;
  grade: number;
  isActive: boolean;
  // Staff note of a meal restored after the cut-off; never a diet or allergy note.
  remarks?: string | null;
  cancellationSource?: LunchCancellationSource | null;
  cancelledAt?: string | null;
  cancellationReason?: string | null;
}

export interface DailyMealBoard {
  date: string;
  isServing: boolean;
  isLocked: boolean;
  lockedAt?: string;
  lockedByName?: string | null;
  lockNotes?: string | null;
  cutoffTime: string;
  serviceRemarks?: string | null;
  // The one menu of the day.
  dishes: DishSummary[];
  canManage: boolean;
  totalInitialRegistered: number;
  totalAutoCancelled: number;
  totalActiveToCook: number;
  totalAnomalies: number;
  classBreakdowns: ClassMealSummary[];
  mealChangeLogs: MealAuditLog[];
  studentMeals: StudentMealOperationItem[];
}

export interface LockMealDayPayload {
  date: string;
  notes?: string;
}

export interface UnlockMealDayPayload {
  date: string;
  reason: string;
}

export interface RestoreMealPayload {
  studentId: number;
  date: string;
  reason: string;
}

// ---- UC-32: service days, the registration/cancellation cut-off, remarks and the menu ----
export interface LunchServiceDayConfig {
  date: string;
  isServing: boolean;
  cutoffTime: string;
  isLocked: boolean;
  lockedAt?: string | null;
  remarks?: string | null;
  dishes: DishSummary[];
}

export interface UpsertLunchServiceDaysPayload {
  dates: string[];
  isServing: boolean;
  cutoffTime: string;
  remarks?: string;
  menuTemplateId?: number;
  // The dishes of the day's one menu; leave out to keep the current menu.
  dishIds?: number[];
}

// ---- UC-31: the Parent views the child's lunch calendar and registration state ----
export interface StudentLunchDay {
  date: string;
  isServing: boolean;
  cutoffTime: string;
  isLocked: boolean;
  isCutoffPassed: boolean;
  hasApprovedLeave?: boolean;
  isMakeupSchoolDay?: boolean;
  serviceRemarks?: string | null;
  dishes: DishSummary[];
  registrationId?: number | null;
  isRegistered: boolean;
  cancellationSource?: LunchCancellationSource | null;
  cancelledAt?: string | null;
  cancellationReason?: string | null;
}

export interface StudentLunchSchedule {
  studentId: number;
  studentCode: string;
  studentName: string;
  className: string;
  month: string;
  totalServingDays: number;
  totalRegisteredDays: number;
  totalCancelledDays: number;
  monthlyWindowStartDay?: number;
  monthlyWindowEndDay?: number;
  isInMonthlyRegistrationWindow?: boolean;
  days: StudentLunchDay[];
}

export interface NotifyLunchRegistrationWindowPayload {
  targetMonth?: string;
  customMessage?: string;
}

export interface NotifyLunchRegistrationWindowResult {
  targetMonth: string;
  notifiedParentCount: number;
  notificationTitle: string;
}

// ---- UC-29: the Parent registers lunch for one or more service days ----
export interface BatchLunchRegistrationPayload {
  studentId: number;
  dates: string[];
}

export interface BatchLunchRegistrationResult {
  registeredCount: number;
  registeredDates: string[];
  skippedDuplicateDates: string[];
}

// ---- UC-30: the Parent cancels an active registration ----
export interface CancelLunchRegistrationPayload {
  studentId: number;
  date: string;
  reason?: string;
}

export interface LunchPeriodReport {
  fromDate: string;
  toDate: string;
  totalServiceDays: number;
  totalInitialRegistered: number;
  totalCancelled: number;
  totalActualMeals: number;
  classSummaries: ClassMealSummary[];
}
