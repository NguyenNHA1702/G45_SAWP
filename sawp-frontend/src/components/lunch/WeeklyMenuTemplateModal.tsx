import { useEffect, useMemo, useState } from 'react';
import {
  CalendarCheck2,
  CalendarRange,
  Check,
  Clock,
  Copy,
  Edit3,
  Plus,
  PlusCircle,
  Search,
  Sparkles,
  Trash2,
  Wand2,
  X,
} from 'lucide-react';
import toast from 'react-hot-toast';
import { GeometricModal } from '../common/GeometricModal';
import { DatePickerPill } from '../common/DatePickerPill';
import { CustomSelect } from '../common/CustomSelect';
import { lunchApi } from '../../services/implementations/lunchApi';
import { formatDateDDMMYYYY } from '../../constants/lunch';
import { DISH_CATEGORY_OPTIONS, getDishCategoryInfo, normalizeDishCategory } from '../../constants/dishCategories';
import type { Dish, WeeklyMenuTemplate, WeeklyMenuTemplateItemInput } from '../../types/lunch.types';

interface WeeklyMenuTemplateModalProps {
  open: boolean;
  onClose: () => void;
  defaultDate: string;
  onApplied?: () => void;
  onTemplatesChanged?: () => void;
}

const WEEKDAYS = [
  { value: 1, label: 'Thứ 2', shortTag: 'T2' },
  { value: 2, label: 'Thứ 3', shortTag: 'T3' },
  { value: 3, label: 'Thứ 4', shortTag: 'T4' },
  { value: 4, label: 'Thứ 5', shortTag: 'T5' },
  { value: 5, label: 'Thứ 6', shortTag: 'T6' },
  { value: 6, label: 'Thứ 7 (Học bù)', shortTag: 'T7' },
];

const UNSAFE_HTML_PATTERN = /[<>]/;

function addDaysIso(iso: string, days: number): string {
  const [y, m, d] = iso.split('-').map(Number);
  const dt = new Date(y, m - 1, d + days);
  return `${dt.getFullYear()}-${String(dt.getMonth() + 1).padStart(2, '0')}-${String(dt.getDate()).padStart(2, '0')}`;
}

function normalizeSearchText(raw: string): string {
  return raw.trim().normalize('NFC').toLowerCase();
}

export function WeeklyMenuTemplateModal({
  open,
  onClose,
  defaultDate,
  onApplied,
  onTemplatesChanged,
}: WeeklyMenuTemplateModalProps) {
  const [templates, setTemplates] = useState<WeeklyMenuTemplate[]>([]);
  const [allDishes, setAllDishes] = useState<Dish[]>([]);
  const [loading, setLoading] = useState(false);
  const [saving, setSaving] = useState(false);

  const [selectedTplId, setSelectedTplId] = useState<number | null>(null);
  const [editingMode, setEditingMode] = useState<'apply' | 'edit'>('apply');
  const [isDraftDirty, setIsDraftDirty] = useState(false);

  // Form áp dụng mẫu
  const [applyFrom, setApplyFrom] = useState(defaultDate);
  const [applyTo, setApplyTo] = useState(() => addDaysIso(defaultDate, 4));
  const [applyCutoff, setApplyCutoff] = useState('08:15');
  const [overwriteExisting, setOverwriteExisting] = useState(true);

  // Create / edit form of a template (one menu per weekday, OVR-14)
  const [tplName, setTplName] = useState('');
  const [tplDesc, setTplDesc] = useState('');
  const [activeDay, setActiveDay] = useState<number>(1);
  const [draftItems, setDraftItems] = useState<WeeklyMenuTemplateItemInput[]>([]);
  const [dishSearch, setDishSearch] = useState('');
  const [pickerCategory, setPickerCategory] = useState<number | 'ALL'>('ALL');
  const [suggestRound, setSuggestRound] = useState<number>(0);

  // Inline quick-add dish while composing a weekly menu
  const [showQuickAdd, setShowQuickAdd] = useState(false);
  const [quickDishName, setQuickDishName] = useState('');
  const [quickDishCategory, setQuickDishCategory] = useState<number>(2);
  const [quickAdding, setQuickAdding] = useState(false);

  const loadAll = async (preferredId?: number | null) => {
    try {
      setLoading(true);
      const [tpls, dishList] = await Promise.all([
        lunchApi.getMenuTemplates(false),
        lunchApi.getDishes({ includeInactive: true }),
      ]);
      setTemplates(tpls);
      setAllDishes(dishList);
      if (preferredId !== undefined) {
        setSelectedTplId(preferredId);
      } else if (tpls.length > 0 && selectedTplId === null) {
        setSelectedTplId(tpls[0].id);
      }
    } catch {
      toast.error('Không thể tải danh sách thực đơn tuần.');
    } finally {
      setLoading(false);
    }
  };

  useEffect(() => {
    if (open) {
      setApplyFrom(defaultDate);
      setApplyTo(addDaysIso(defaultDate, 4));
      setEditingMode('apply');
      setIsDraftDirty(false);
      setShowQuickAdd(false);
      loadAll();
    }
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [open, defaultDate]);

  const selectedTemplate = useMemo(
    () => templates.find((t) => t.id === selectedTplId) ?? null,
    [templates, selectedTplId]
  );

  const dishes = useMemo(() => allDishes.filter((d) => d.isActive), [allDishes]);

  const dishById = useMemo(() => {
    const map = new Map<number, Dish>();
    allDishes.forEach((d) => map.set(d.id, d));
    return map;
  }, [allDishes]);

  const resetPickerUi = () => {
    setDishSearch('');
    setPickerCategory('ALL');
    setShowQuickAdd(false);
    setQuickDishName('');
  };

  const startCreateTemplate = () => {
    setSelectedTplId(null);
    setTplName('');
    setTplDesc('');
    setDraftItems([]);
    setActiveDay(1);
    setIsDraftDirty(false);
    resetPickerUi();
    setEditingMode('edit');
  };

  const startEditTemplate = (tpl: WeeklyMenuTemplate) => {
    setSelectedTplId(tpl.id);
    setTplName(tpl.name);
    setTplDesc(tpl.description || '');
    setDraftItems(
      tpl.items.map((i) => ({
        dayOfWeek: i.dayOfWeek,
        dishId: i.dishId,
        sortOrder: i.sortOrder,
      }))
    );
    setActiveDay(1);
    setIsDraftDirty(false);
    resetPickerUi();
    setEditingMode('edit');
  };

  const startDuplicateTemplate = (tpl: WeeklyMenuTemplate) => {
    const existingNameKeys = new Set(templates.map((t) => normalizeSearchText(t.name)));
    let copyIndex = 1;
    let suggestedCopyName = `${tpl.name} (Bản sao)`.slice(0, 120);
    while (existingNameKeys.has(normalizeSearchText(suggestedCopyName)) && copyIndex < 50) {
      copyIndex++;
      suggestedCopyName = `${tpl.name} (Bản sao ${copyIndex})`.slice(0, 120);
    }
    setSelectedTplId(null);
    setTplName(suggestedCopyName);
    setTplDesc(tpl.description || '');
    setDraftItems(
      tpl.items.map((i) => ({
        dayOfWeek: i.dayOfWeek,
        dishId: i.dishId,
        sortOrder: i.sortOrder,
      }))
    );
    setActiveDay(1);
    setIsDraftDirty(true);
    resetPickerUi();
    setEditingMode('edit');
    toast.success(`Đã nhân bản từ "${tpl.name}". Hãy đổi tên và điều chỉnh món nếu cần.`);
  };

  const getSortedDayItems = (items: WeeklyMenuTemplateItemInput[], dayOfWeek: number): WeeklyMenuTemplateItemInput[] => {
    return items
      .filter((item) => item.dayOfWeek === dayOfWeek)
      .slice()
      .sort((a, b) => {
        const catA = normalizeDishCategory(dishById.get(a.dishId)?.category ?? 2);
        const catB = normalizeDishCategory(dishById.get(b.dishId)?.category ?? 2);
        if (catA !== catB) return catA - catB;
        return a.sortOrder - b.sortOrder;
      });
  };

  const canonicalizeTemplateItems = (items: WeeklyMenuTemplateItemInput[]): WeeklyMenuTemplateItemInput[] => {
    const result: WeeklyMenuTemplateItemInput[] = [];
    for (const wd of WEEKDAYS) {
      const sorted = getSortedDayItems(items, wd.value);
      sorted.forEach((item, idx) => {
        result.push({
          dayOfWeek: wd.value,
          dishId: item.dishId,
          sortOrder: idx + 1,
        });
      });
    }
    return result;
  };

  const isDishSelectedForActiveDay = (dishId: number): boolean =>
    draftItems.some((item) => item.dayOfWeek === activeDay && item.dishId === dishId);

  const isDishOnAllMonToFri = (dishId: number): boolean => {
    for (let day = 1; day <= 5; day++) {
      if (!draftItems.some((item) => item.dayOfWeek === day && item.dishId === dishId)) {
        return false;
      }
    }
    return true;
  };

  const toggleDraftDish = (dishId: number) => {
    setIsDraftDirty(true);
    setDraftItems((previousItems) => {
      const wasSelected = previousItems.some((item) => item.dayOfWeek === activeDay && item.dishId === dishId);
      if (wasSelected) {
        return previousItems.filter((item) => !(item.dayOfWeek === activeDay && item.dishId === dishId));
      }
      const nextSortOrder = previousItems.filter((i) => i.dayOfWeek === activeDay).length + 1;
      return previousItems.concat([{ dayOfWeek: activeDay, dishId, sortOrder: nextSortOrder }]);
    });
  };

  const handleApplyDishToMonFri = (dishId: number) => {
    const dishName = dishById.get(dishId)?.name ?? 'Món ăn';
    setIsDraftDirty(true);
    setDraftItems((previousItems) => {
      const next = previousItems.slice();
      for (let day = 1; day <= 5; day++) {
        const exists = next.some((item) => item.dayOfWeek === day && item.dishId === dishId);
        if (!exists) {
          const nextOrder = next.filter((item) => item.dayOfWeek === day).length + 1;
          next.push({ dayOfWeek: day, dishId, sortOrder: nextOrder });
        }
      }
      return canonicalizeTemplateItems(next);
    });
    toast.success(`Đã áp "${dishName}" cho cả Thứ 2 – Thứ 6.`);
  };

  const handleClearActiveDay = () => {
    const dayInfo = WEEKDAYS.find((w) => w.value === activeDay);
    setIsDraftDirty(true);
    setDraftItems((previousItems) => previousItems.filter((item) => item.dayOfWeek !== activeDay));
    toast.success(`Đã xóa các món đang chọn của ${dayInfo?.label ?? 'ngày này'}.`);
  };

  const handleCopyDayMenuToAllWeekdays = () => {
    const sourceItems = getSortedDayItems(draftItems, activeDay);
    if (sourceItems.length === 0) {
      toast.error('Ngày đang chọn chưa có món để sao chép.');
      return;
    }
    setIsDraftDirty(true);
    setDraftItems((previousItems) => {
      const keptItems = previousItems.filter((item) => item.dayOfWeek < 1 || item.dayOfWeek > 5);
      for (let dayOfWeek = 1; dayOfWeek <= 5; dayOfWeek++) {
        sourceItems.forEach((src, index) => {
          keptItems.push({ dayOfWeek, dishId: src.dishId, sortOrder: index + 1 });
        });
      }
      return keptItems;
    });
    toast.success('Đã sao chép danh sách món cho Thứ 2 – Thứ 6.');
  };

  /**
   * Auto-fills missing categories across Monday..Friday from active library dishes,
   * rotating dishes across weekdays so consecutive days do not repeat the same dish.
   * When Monday..Friday already cover every available category, rotates to a new combination.
   */
  const handleAutoSuggestWeek = () => {
    if (dishes.length === 0) {
      toast.error('Thư viện món ăn đang trống. Hãy thêm món trước.');
      return;
    }

    const poolsByCategory = new Map<number, Dish[]>();
    for (const opt of DISH_CATEGORY_OPTIONS) {
      const group = dishes
        .filter((d) => d.isActive && normalizeDishCategory(d.category) === opt.value)
        .slice()
        .sort((a, b) => a.name.localeCompare(b.name, 'vi'));
      if (group.length > 0) {
        poolsByCategory.set(opt.value, group);
      }
    }

    if (poolsByCategory.size === 0) {
      toast.error('Chưa có món ăn đang hoạt động trong thư viện.');
      return;
    }

    let allMonFriComplete = true;
    for (let day = 1; day <= 5; day++) {
      const dayDishes = draftItems
        .filter((i) => i.dayOfWeek === day)
        .map((i) => dishById.get(i.dishId))
        .filter((d): d is Dish => Boolean(d));
      for (const catValue of poolsByCategory.keys()) {
        if (!dayDishes.some((d) => normalizeDishCategory(d.category) === catValue)) {
          allMonFriComplete = false;
          break;
        }
      }
      if (!allMonFriComplete) break;
    }

    const round = suggestRound;
    setSuggestRound((r) => r + 1);
    setIsDraftDirty(true);

    setDraftItems((previousItems) => {
      const next = allMonFriComplete
        ? previousItems.filter((i) => i.dayOfWeek < 1 || i.dayOfWeek > 5)
        : previousItems.slice();

      for (const [catValue, pool] of poolsByCategory.entries()) {
        // Prefer plain rice dish as default daily starch when filling empty starch slots
        const preferredStarch =
          catValue === 1
            ? pool.find((d) => normalizeSearchText(d.name).includes('cơm trắng')) ?? pool[0]
            : null;

        let prevPickedId: number | null = null;
        for (let day = 1; day <= 5; day++) {
          const existingInCat = next.find((item) => {
            if (item.dayOfWeek !== day) return false;
            const d = dishById.get(item.dishId);
            return d ? normalizeDishCategory(d.category) === catValue : false;
          });

          if (existingInCat) {
            prevPickedId = existingInCat.dishId;
            continue;
          }

          let chosen: Dish;
          if (catValue === 1 && preferredStarch && round === 0) {
            chosen = preferredStarch;
          } else {
            let candidateIdx = (day - 1 + round) % pool.length;
            if (pool.length > 1 && pool[candidateIdx].id === prevPickedId) {
              candidateIdx = (candidateIdx + 1) % pool.length;
            }
            chosen = pool[candidateIdx];
          }

          prevPickedId = chosen.id;
          next.push({
            dayOfWeek: day,
            dishId: chosen.id,
            sortOrder: next.filter((i) => i.dayOfWeek === day).length + 1,
          });
        }
      }

      return canonicalizeTemplateItems(next);
    });

    if (allMonFriComplete) {
      toast.success('Đã đổi sang tổ hợp gợi ý thực đơn mới cho Thứ 2 – Thứ 6.');
    } else {
      toast.success('Đã tự động điền các nhóm món còn thiếu cho Thứ 2 – Thứ 6.');
    }
  };

  const openQuickAddPanel = (prefillName?: string) => {
    const initialName = (prefillName ?? dishSearch).trim();
    setQuickDishName(initialName);
    setQuickDishCategory(pickerCategory !== 'ALL' ? pickerCategory : 2);
    setShowQuickAdd(true);
  };

  const handleQuickCreateAndSelectDish = async () => {
    const trimmed = quickDishName.trim();
    if (!trimmed) {
      toast.error('Vui lòng nhập tên món mới.');
      return;
    }
    if (UNSAFE_HTML_PATTERN.test(trimmed)) {
      toast.error('Tên món ăn không được chứa ký tự "<" hoặc ">".');
      return;
    }
    try {
      setQuickAdding(true);
      const inactiveMatch = allDishes.find(
        (d) => !d.isActive && normalizeSearchText(d.name) === normalizeSearchText(trimmed)
      );
      let savedDish: Dish;
      if (inactiveMatch) {
        const res = await lunchApi.updateDish(inactiveMatch.id, {
          name: inactiveMatch.name,
          category: quickDishCategory,
          isActive: true,
        });
        savedDish = res.data;
        setAllDishes((prev) => prev.map((d) => (d.id === savedDish.id ? savedDish : d)));
      } else {
        const res = await lunchApi.createDish({
          name: trimmed,
          category: quickDishCategory,
          isActive: true,
        });
        savedDish = res.data;
        setAllDishes((prev) => prev.concat([savedDish]));
      }
      setIsDraftDirty(true);
      setDraftItems((prev) => {
        if (prev.some((i) => i.dayOfWeek === activeDay && i.dishId === savedDish.id)) {
          return prev;
        }
        return prev.concat([
          {
            dayOfWeek: activeDay,
            dishId: savedDish.id,
            sortOrder: prev.filter((i) => i.dayOfWeek === activeDay).length + 1,
          },
        ]);
      });
      setQuickDishName('');
      setDishSearch('');
      setShowQuickAdd(false);
      onTemplatesChanged?.();
      const activeDayLabel = WEEKDAYS.find((w) => w.value === activeDay)?.label ?? 'ngày đang chọn';
      toast.success(
        inactiveMatch
          ? `Đã kích hoạt lại "${savedDish.name}" và chọn cho ${activeDayLabel}.`
          : `Đã thêm "${savedDish.name}" vào thư viện và chọn cho ${activeDayLabel}.`
      );
    } catch (err: unknown) {
      const apiErr = (err as { response?: { data?: { message?: string; errors?: string[] } } })?.response?.data;
      toast.error(apiErr?.errors?.[0] || apiErr?.message || 'Thêm nhanh món ăn thất bại.');
    } finally {
      setQuickAdding(false);
    }
  };

  const handleSaveTemplate = async () => {
    if (!tplName.trim()) {
      toast.error('Vui lòng nhập tên thực đơn tuần.');
      return;
    }
    if (draftItems.length === 0) {
      toast.error('Vui lòng chọn ít nhất 1 món ăn cho thực đơn tuần.');
      return;
    }
    try {
      setSaving(true);
      const orderedItems = canonicalizeTemplateItems(draftItems);
      const payload = {
        name: tplName.trim(),
        description: tplDesc.trim() || undefined,
        isActive: true,
        items: orderedItems,
      };
      let savedId = selectedTplId;
      if (selectedTplId) {
        const res = await lunchApi.updateMenuTemplate(selectedTplId, payload);
        toast.success(res.message || 'Đã cập nhật thực đơn tuần.');
      } else {
        const res = await lunchApi.createMenuTemplate(payload);
        savedId = res.data.id;
        toast.success(res.message || 'Đã tạo thực đơn tuần.');
      }
      setIsDraftDirty(false);
      setEditingMode('apply');
      await loadAll(savedId);
      onTemplatesChanged?.();
    } catch (err: unknown) {
      const apiErr = (err as { response?: { data?: { message?: string; errors?: string[] } } })?.response?.data;
      toast.error(apiErr?.errors?.[0] || apiErr?.message || 'Lưu thực đơn tuần thất bại.');
    } finally {
      setSaving(false);
    }
  };

  const handleDeleteTemplate = async (tpl: WeeklyMenuTemplate) => {
    try {
      setSaving(true);
      const res = await lunchApi.deleteMenuTemplate(tpl.id);
      toast.success(res.message || 'Đã xóa thực đơn tuần.');
      const nextSelected = selectedTplId === tpl.id ? null : selectedTplId;
      await loadAll(nextSelected);
      onTemplatesChanged?.();
    } catch {
      toast.error('Không thể xóa thực đơn tuần.');
    } finally {
      setSaving(false);
    }
  };

  const handleApplyTemplate = async () => {
    if (!selectedTemplate) {
      toast.error('Vui lòng chọn một thực đơn tuần.');
      return;
    }
    if (!applyFrom || !applyTo || applyTo < applyFrom) {
      toast.error('Khoảng ngày áp dụng không hợp lệ.');
      return;
    }
    try {
      setSaving(true);
      const res = await lunchApi.applyMenuTemplate(selectedTemplate.id, {
        fromDate: applyFrom,
        toDate: applyTo,
        cutoffTime: applyCutoff || undefined,
        overwriteExistingMenus: overwriteExisting,
      });
      const r = res.data;
      const parts = [`Áp dụng ${r.appliedDates.length} ngày`];
      if (r.skippedLockedDates.length > 0) {
        parts.push(`bỏ qua ${r.skippedLockedDates.length} ngày đã khóa (${r.skippedLockedDates.map((d) => formatDateDDMMYYYY(d)).join(', ')})`);
      }
      if (r.skippedNonSchoolDates.length > 0) {
        parts.push(`bỏ qua ${r.skippedNonSchoolDates.length} ngày nghỉ/lễ`);
      }
      toast.success(parts.join(' • '));
      onApplied?.();
      onClose();
    } catch (err: unknown) {
      const apiErr = (err as { response?: { data?: { message?: string; errors?: string[] } } })?.response?.data;
      toast.error(apiErr?.errors?.[0] || apiErr?.message || 'Áp dụng thực đơn tuần thất bại.');
    } finally {
      setSaving(false);
    }
  };

  // Map dishId -> list of short weekday tags (other than activeDay) where this dish is already selected
  const otherWeekdaysByDishId = useMemo(() => {
    const map = new Map<number, string[]>();
    for (const wd of WEEKDAYS) {
      if (wd.value === activeDay) continue;
      for (const item of draftItems) {
        if (item.dayOfWeek === wd.value) {
          const list = map.get(item.dishId) ?? [];
          if (!list.includes(wd.shortTag)) {
            list.push(wd.shortTag);
            map.set(item.dishId, list);
          }
        }
      }
    }
    return map;
  }, [draftItems, activeDay]);

  const activeDayItems = useMemo(
    () => getSortedDayItems(draftItems, activeDay),
    // eslint-disable-next-line react-hooks/exhaustive-deps
    [draftItems, activeDay, dishById]
  );

  const activeDayDishes = useMemo(
    () =>
      activeDayItems
        .map((item) => dishById.get(item.dishId))
        .filter((d): d is Dish => Boolean(d)),
    [activeDayItems, dishById]
  );

  const missingCategoriesForActiveDay = useMemo(() => {
    const presentCats = new Set<number>(activeDayDishes.map((d) => normalizeDishCategory(d.category)));
    return DISH_CATEGORY_OPTIONS.filter((opt) => !presentCats.has(opt.value));
  }, [activeDayDishes]);

  const filteredDishesForEdit = useMemo(() => {
    const q = normalizeSearchText(dishSearch);
    return dishes.filter((d) => {
      if (pickerCategory !== 'ALL' && normalizeDishCategory(d.category) !== pickerCategory) {
        return false;
      }
      if (q && !normalizeSearchText(d.name).includes(q)) {
        return false;
      }
      return true;
    });
  }, [dishes, dishSearch, pickerCategory]);

  const groupedDishesForEdit = useMemo(() => {
    return DISH_CATEGORY_OPTIONS.map((cat) => ({
      category: cat,
      items: filteredDishesForEdit.filter((d) => normalizeDishCategory(d.category) === cat.value),
      selectedInDayCount: activeDayDishes.filter((d) => normalizeDishCategory(d.category) === cat.value).length,
    })).filter((group) => group.items.length > 0);
  }, [filteredDishesForEdit, activeDayDishes]);

  const exactDishExistsForSearch = useMemo(() => {
    const q = normalizeSearchText(dishSearch);
    if (!q) return true;
    return dishes.some((d) => normalizeSearchText(d.name) === q);
  }, [dishes, dishSearch]);

  const activeWeekdayInfo = WEEKDAYS.find((w) => w.value === activeDay) ?? WEEKDAYS[0];
  const hasUnsavedInput = editingMode === 'edit' && isDraftDirty;

  return (
    <GeometricModal
      open={open}
      onClose={onClose}
      title="Thực Đơn Tuần"
      subtitle="Thiết kế thực đơn theo tuần (một thực đơn chung cho mỗi ngày) và áp dụng nhanh cho lịch phục vụ"
      badgeText={`${templates.length} thực đơn tuần`}
      badgeColor="violet"
      icon={<Sparkles size={22} color="var(--color-fg)" />}
      iconBg="#EDE9FE"
      maxWidth="full"
      hasUnsavedInput={hasUnsavedInput}
    >
      <div className="responsive-split-sidebar">
        {/* Cột trái: Danh sách thực đơn tuần */}
        <div style={{ display: 'flex', flexDirection: 'column', gap: 12 }}>
          <button
            type="button"
            className="btn btn--primary btn--sm"
            onClick={startCreateTemplate}
            style={{ justifyContent: 'center', height: 42 }}
          >
            <Plus size={15} /> Tạo thực đơn tuần mới
          </button>

          <div
            tabIndex={0}
            role="region"
            aria-label="Danh sách mẫu thực đơn tuần"
            style={{
              display: 'flex',
              flexDirection: 'column',
              gap: 10,
              maxHeight: 540,
              overflowY: 'auto',
              paddingRight: 4,
              paddingBottom: 4,
            }}
          >
            {loading ? (
              <div style={{ padding: 16, textAlign: 'center', fontSize: 'var(--type-helper)', color: 'var(--text-secondary)', fontWeight: 700 }}>
                Đang tải...
              </div>
            ) : templates.length === 0 ? (
              <div style={{ padding: 16, textAlign: 'center', fontSize: 'var(--type-helper)', color: 'var(--text-secondary)', fontWeight: 700 }}>
                Chưa có thực đơn tuần nào.
              </div>
            ) : (
              templates.map((tpl) => {
                const isSelected = selectedTplId === tpl.id;
                return (
                  <div
                    key={tpl.id}
                    onClick={() => {
                      setSelectedTplId(tpl.id);
                      setIsDraftDirty(false);
                      setEditingMode('apply');
                    }}
                    style={{
                      padding: 12,
                      borderRadius: 'var(--radius-md)',
                      border: '2px solid var(--color-fg)',
                      background: isSelected ? '#F5F3FF' : '#FFFFFF',
                      boxShadow: isSelected ? '4px 4px 0 0 var(--color-fg)' : '2px 2px 0 0 var(--color-fg)',
                      cursor: 'pointer',
                      transition: 'transform 0.12s ease, box-shadow 0.12s ease',
                    }}
                  >
                    <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'flex-start', gap: 8 }}>
                      <strong style={{ fontSize: 'var(--type-label)', color: 'var(--text-primary)', overflowWrap: 'anywhere' }}>
                        {tpl.name}
                      </strong>
                      <div style={{ display: 'flex', gap: 6, flexShrink: 0 }} onClick={(e) => e.stopPropagation()}>
                        <button
                          type="button"
                          className="btn btn--secondary btn--sm"
                          onClick={() => startDuplicateTemplate(tpl)}
                          title="Nhân bản thành mẫu mới"
                          aria-label={`Nhân bản ${tpl.name}`}
                          style={{ padding: '4px 8px', minWidth: 28, minHeight: 28, border: '2px solid var(--color-fg)', boxShadow: '2px 2px 0 0 var(--color-fg)', background: '#FEF3C7' }}
                        >
                          <Copy size={12} />
                        </button>
                        <button
                          type="button"
                          className="btn btn--secondary btn--sm"
                          onClick={() => startEditTemplate(tpl)}
                          title="Sửa thực đơn tuần"
                          aria-label={`Sửa ${tpl.name}`}
                          style={{ padding: '4px 8px', minWidth: 28, minHeight: 28, border: '2px solid var(--color-fg)', boxShadow: '2px 2px 0 0 var(--color-fg)', background: '#FFFFFF' }}
                        >
                          <Edit3 size={12} />
                        </button>
                        <button
                          type="button"
                          className="btn btn--secondary btn--sm"
                          onClick={() => handleDeleteTemplate(tpl)}
                          title="Xóa thực đơn tuần"
                          aria-label={`Xóa ${tpl.name}`}
                          style={{ padding: '4px 8px', minWidth: 28, minHeight: 28, border: '2px solid var(--color-fg)', boxShadow: '2px 2px 0 0 var(--color-fg)', background: '#FFF1F2', color: 'var(--text-error)' }}
                        >
                          <Trash2 size={12} />
                        </button>
                      </div>
                    </div>
                    {tpl.description && (
                      <div style={{ fontSize: 'var(--type-helper)', color: 'var(--text-secondary)', marginTop: 4, lineHeight: 1.4, overflowWrap: 'anywhere' }}>
                        {tpl.description}
                      </div>
                    )}
                    <div style={{ marginTop: 8 }}>
                      <span className="badge badge--violet" style={{ fontSize: 'var(--type-helper)', padding: '2px 8px' }}>
                        {tpl.items.length} lượt món cấu hình
                      </span>
                    </div>
                  </div>
                );
              })
            )}
          </div>
        </div>

        {/* Cột phải: Áp dụng mẫu hoặc Chỉnh sửa mẫu */}
        <div
          style={{
            background: '#FFFDF5',
            border: '2px solid var(--color-fg)',
            borderRadius: 'var(--radius-md)',
            boxShadow: '4px 4px 0 0 var(--color-fg)',
            padding: 18,
            display: 'flex',
            flexDirection: 'column',
            gap: 14,
            minWidth: 0,
          }}
        >
          {editingMode === 'apply' ? (
            selectedTemplate ? (
              <>
                <div style={{ paddingBottom: 10, borderBottom: '1.5px dashed var(--color-border)' }}>
                  <h3 style={{ margin: 0, fontSize: 'var(--type-heading-2)', color: 'var(--text-primary)', fontWeight: 800, fontFamily: 'var(--font-heading)' }}>
                    {selectedTemplate.name}
                  </h3>
                  <p style={{ margin: '4px 0 0', fontSize: 'var(--type-helper)', color: 'var(--text-secondary)' }}>
                    {selectedTemplate.description || 'Xem trước thực đơn từng thứ trong tuần và áp dụng nhanh cho khoảng ngày phục vụ.'}
                  </p>
                </div>

                {/* Xem trước T2-T6 (+ T7 nếu có cấu hình) */}
                <div
                  tabIndex={0}
                  role="region"
                  aria-label="Xem trước thực đơn các ngày trong tuần"
                  style={{
                    display: 'grid',
                    gridTemplateColumns: 'repeat(auto-fit, minmax(min(100%, 185px), 1fr))',
                    gap: 10,
                    maxHeight: 280,
                    overflowY: 'auto',
                    paddingRight: 4,
                    paddingBottom: 4,
                  }}
                >
                  {WEEKDAYS.filter((wd) => wd.value <= 5 || selectedTemplate.items.some((i) => i.dayOfWeek === 6)).map((wd) => {
                    const dayItems = selectedTemplate.items
                      .filter((i) => i.dayOfWeek === wd.value)
                      .slice()
                      .sort((a, b) => {
                        const catDiff = normalizeDishCategory(a.category) - normalizeDishCategory(b.category);
                        return catDiff !== 0 ? catDiff : a.sortOrder - b.sortOrder;
                      });
                    return (
                      <div
                        key={wd.value}
                        style={{
                          background: '#FFFFFF',
                          border: '2px solid var(--color-fg)',
                          borderRadius: 'var(--radius-sm)',
                          boxShadow: '2px 2px 0 0 var(--color-fg)',
                          padding: 10,
                          display: 'flex',
                          flexDirection: 'column',
                          gap: 6,
                        }}
                      >
                        <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', gap: 6 }}>
                          <span className="badge badge--violet" style={{ fontSize: 'var(--type-helper)', padding: '2px 8px' }}>
                            {wd.label}
                          </span>
                          <span style={{ fontSize: 'var(--type-helper)', fontWeight: 700, color: 'var(--text-secondary)' }}>
                            {dayItems.length} món
                          </span>
                        </div>
                        {dayItems.length > 0 ? (
                          <div style={{ display: 'flex', flexDirection: 'column', gap: 3, fontSize: 'var(--type-helper)', lineHeight: 1.4, color: 'var(--text-primary)', fontWeight: 600 }}>
                            {dayItems.map((item) => {
                              const cat = getDishCategoryInfo(item.category);
                              return (
                                <div key={`${wd.value}-${item.dishId}`} style={{ overflowWrap: 'anywhere' }}>
                                  {cat.emoji} {item.dishName}
                                </div>
                              );
                            })}
                          </div>
                        ) : (
                          <div style={{ fontSize: 'var(--type-helper)', color: 'var(--text-secondary)' }}>Chưa có món</div>
                        )}
                      </div>
                    );
                  })}
                </div>

                {/* Form áp dụng khoảng ngày */}
                <div
                  style={{
                    background: '#FFFFFF',
                    border: '2px solid var(--color-fg)',
                    borderRadius: 'var(--radius-md)',
                    boxShadow: '3px 3px 0 0 var(--color-fg)',
                    padding: 14,
                    display: 'flex',
                    flexDirection: 'column',
                    gap: 12,
                  }}
                >
                  <strong style={{ fontSize: 'var(--type-label)', color: 'var(--text-primary)', display: 'inline-flex', alignItems: 'center', gap: 6, fontFamily: 'var(--font-heading)' }}>
                    <CalendarRange size={16} color="var(--color-accent)" /> Áp dụng thực đơn tuần này cho khoảng ngày
                  </strong>
                  <div style={{ display: 'flex', alignItems: 'flex-end', gap: 12, flexWrap: 'wrap' }}>
                    <div style={{ display: 'flex', flexDirection: 'column', gap: 4 }}>
                      <span className="label" style={{ fontSize: 'var(--type-label)' }}>TỪ NGÀY</span>
                      <DatePickerPill
                        value={applyFrom}
                        size="md"
                        background="#FFFDF5"
                        ariaLabel="Chọn từ ngày áp dụng thực đơn"
                        onChange={(val) => {
                          setApplyFrom(val);
                          if (applyTo && val > applyTo) setApplyTo(val);
                        }}
                      />
                    </div>
                    <div style={{ display: 'flex', flexDirection: 'column', gap: 4 }}>
                      <span className="label" style={{ fontSize: 'var(--type-label)' }}>ĐẾN NGÀY</span>
                      <DatePickerPill
                        value={applyTo}
                        min={applyFrom}
                        size="md"
                        background="#FFFDF5"
                        ariaLabel="Chọn đến ngày áp dụng thực đơn"
                        onChange={(val) => {
                          setApplyTo(val);
                          if (applyFrom && val < applyFrom) setApplyFrom(val);
                        }}
                      />
                    </div>
                    <div style={{ display: 'flex', flexDirection: 'column', gap: 4, minWidth: 135 }}>
                      <label className="label" htmlFor="tpl-apply-cutoff" style={{ fontSize: 'var(--type-label)' }}>GIỜ CHỐT</label>
                      <div style={{ position: 'relative' }}>
                        <Clock size={15} color="var(--color-accent)" style={{ position: 'absolute', left: 12, top: '50%', transform: 'translateY(-50%)', pointerEvents: 'none' }} />
                        <input
                          id="tpl-apply-cutoff"
                          type="time"
                          min="06:00"
                          max="11:00"
                          className="input"
                          value={applyCutoff}
                          onChange={(e) => setApplyCutoff(e.target.value)}
                          style={{ border: '2px solid var(--color-fg)', fontWeight: 800, paddingLeft: 34, minHeight: 42, height: 42, borderRadius: 'var(--radius-full)' }}
                        />
                      </div>
                    </div>
                  </div>

                  <button
                    type="button"
                    aria-pressed={overwriteExisting}
                    onClick={() => setOverwriteExisting(!overwriteExisting)}
                    style={{
                      display: 'flex',
                      alignItems: 'center',
                      gap: 10,
                      padding: '8px 12px',
                      borderRadius: 'var(--radius-sm)',
                      border: '2px solid var(--color-fg)',
                      background: overwriteExisting ? '#FEF3C7' : '#F8FAFC',
                      boxShadow: '2px 2px 0 0 var(--color-fg)',
                      cursor: 'pointer',
                      textAlign: 'left',
                    }}
                  >
                    <span
                      style={{
                        width: 20,
                        height: 20,
                        borderRadius: 6,
                        border: '2px solid var(--color-fg)',
                        background: overwriteExisting ? 'var(--color-accent)' : '#FFFFFF',
                        color: 'var(--text-inverse)',
                        display: 'grid',
                        placeItems: 'center',
                        flexShrink: 0,
                      }}
                    >
                      {overwriteExisting && <Check size={13} strokeWidth={3} />}
                    </span>
                    <span style={{ fontSize: 'var(--type-helper)', fontWeight: 800, color: 'var(--text-primary)' }}>
                      Ghi đè thực đơn những ngày chưa khóa (luôn bỏ qua ngày nghỉ lễ và ngày đã chốt sổ)
                    </span>
                  </button>

                  <div style={{ display: 'flex', justifyContent: 'flex-end', gap: 10, paddingTop: 4, flexWrap: 'wrap' }}>
                    <button
                      type="button"
                      className="btn btn--secondary"
                      onClick={() => startDuplicateTemplate(selectedTemplate)}
                      style={{ border: '2px solid var(--color-fg)', boxShadow: '2px 2px 0 0 var(--color-fg)', background: '#FEF3C7' }}
                    >
                      <Copy size={14} /> Nhân bản mẫu
                    </button>
                    <button
                      type="button"
                      className="btn btn--secondary"
                      onClick={() => startEditTemplate(selectedTemplate)}
                      style={{ border: '2px solid var(--color-fg)', boxShadow: '2px 2px 0 0 var(--color-fg)', background: '#FFFFFF' }}
                    >
                      <Edit3 size={14} /> Chỉnh sửa thực đơn tuần
                    </button>
                    <button type="button" className="btn btn--primary" onClick={handleApplyTemplate} disabled={saving}>
                      <CalendarCheck2 size={15} /> {saving ? 'Đang áp dụng...' : 'Áp dụng thực đơn'}
                    </button>
                  </div>
                </div>
              </>
            ) : (
              <div style={{ padding: 36, textAlign: 'center', fontSize: 'var(--type-body)', color: 'var(--text-secondary)', fontWeight: 700 }}>
                Chọn một thực đơn tuần ở bên trái để xem và áp dụng, hoặc bấm <strong>Tạo thực đơn tuần mới</strong>.
              </div>
            )
          ) : (
            /* Chế độ tạo / sửa thực đơn tuần */
            <>
              <div className="responsive-grid-2">
                <div>
                  <label className="label" htmlFor="tpl-edit-name" style={{ fontSize: 'var(--type-label)', marginBottom: 4 }}>
                    TÊN THỰC ĐƠN TUẦN *
                  </label>
                  <input
                    id="tpl-edit-name"
                    type="text"
                    className="input"
                    maxLength={120}
                    value={tplName}
                    onChange={(e) => {
                      setTplName(e.target.value);
                      setIsDraftDirty(true);
                    }}
                    placeholder="VD: Thực đơn Tuần C – Hải sản & Canh chua"
                    style={{ border: '2px solid var(--color-fg)', fontWeight: 700 }}
                  />
                </div>
                <div>
                  <label className="label" htmlFor="tpl-edit-desc" style={{ fontSize: 'var(--type-label)', marginBottom: 4 }}>
                    MÔ TẢ NGẮN
                  </label>
                  <input
                    data-dev-fill="Áp dụng cho các tuần học kỳ I"
                    id="tpl-edit-desc"
                    type="text"
                    className="input"
                    maxLength={250}
                    value={tplDesc}
                    onChange={(e) => {
                      setTplDesc(e.target.value);
                      setIsDraftDirty(true);
                    }}
                    placeholder="Ghi chú phạm vi áp dụng..."
                    style={{ border: '2px solid var(--color-fg)', fontWeight: 600 }}
                  />
                </div>
              </div>

              {/* Thanh công cụ nhanh & 6 thẻ ngày trong tuần (nhìn đối chiếu toàn tuần) */}
              <div style={{ display: 'flex', flexDirection: 'column', gap: 8 }}>
                <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', flexWrap: 'wrap', gap: 8 }}>
                  <strong style={{ fontSize: 'var(--type-label)', color: 'var(--text-primary)' }}>
                    LỊCH MÓN TRONG TUẦN (CHỌN THỨ ĐỂ SOẠN)
                  </strong>
                  <div style={{ display: 'flex', gap: 8, flexWrap: 'wrap' }}>
                    <button
                      type="button"
                      className="btn btn--secondary btn--sm"
                      onClick={handleAutoSuggestWeek}
                      title="Tự động điền khay cân bằng 5 nhóm cho T2–T6 (bấm tiếp để xoay sang tổ hợp món khác)"
                      style={{
                        border: '2px solid var(--color-fg)',
                        boxShadow: '2px 2px 0 0 var(--color-fg)',
                        background: '#EDE9FE',
                        color: 'var(--text-primary)',
                        fontWeight: 800,
                      }}
                    >
                      <Wand2 size={13} /> Gợi ý nhanh T2–T6
                    </button>
                    <button
                      type="button"
                      className="btn btn--secondary btn--sm"
                      onClick={handleCopyDayMenuToAllWeekdays}
                      style={{ border: '2px solid var(--color-fg)', boxShadow: '2px 2px 0 0 var(--color-fg)', background: '#FFFFFF' }}
                    >
                      <Copy size={13} /> Chép ngày này cho T2–T6
                    </button>
                    {activeDayDishes.length > 0 && (
                      <button
                        type="button"
                        className="btn btn--secondary btn--sm"
                        onClick={handleClearActiveDay}
                        style={{
                          border: '2px solid var(--color-fg)',
                          boxShadow: '2px 2px 0 0 var(--color-fg)',
                          background: '#FFF1F2',
                          color: 'var(--text-error)',
                        }}
                      >
                        <Trash2 size={13} /> Xóa món {activeWeekdayInfo.shortTag}
                      </button>
                    )}
                  </div>
                </div>

                <div
                  role="group"
                  aria-label="Chọn ngày trong tuần để thiết kế thực đơn"
                  style={{
                    display: 'grid',
                    gridTemplateColumns: 'repeat(auto-fit, minmax(min(100%, 140px), 1fr))',
                    gap: 8,
                  }}
                >
                  {WEEKDAYS.map((wd) => {
                    const daySorted = getSortedDayItems(draftItems, wd.value);
                    const dayNames = daySorted
                      .map((x) => dishById.get(x.dishId)?.name)
                      .filter((n): n is string => Boolean(n));
                    const active = activeDay === wd.value;
                    const summaryText =
                      dayNames.length === 0
                        ? 'Chưa chọn món'
                        : dayNames.length <= 2
                          ? dayNames.join(' • ')
                          : `${dayNames.slice(0, 2).join(' • ')} (+${dayNames.length - 2})`;

                    return (
                      <button
                        key={wd.value}
                        type="button"
                        aria-pressed={active}
                        onClick={() => setActiveDay(wd.value)}
                        style={{
                          padding: '8px 10px',
                          borderRadius: 'var(--radius-sm)',
                          border: '2px solid var(--color-fg)',
                          background: active ? '#FEF3C7' : '#FFFFFF',
                          boxShadow: active ? '3px 3px 0 0 var(--color-fg)' : '1px 1px 0 0 var(--color-fg)',
                          textAlign: 'left',
                          cursor: 'pointer',
                          display: 'flex',
                          flexDirection: 'column',
                          gap: 4,
                          minWidth: 0,
                        }}
                      >
                        <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', gap: 6, width: '100%' }}>
                          <span style={{ fontWeight: 800, fontSize: 'var(--type-helper)', color: 'var(--text-primary)' }}>
                            {wd.label}
                          </span>
                          <span
                            style={{
                              fontSize: 'var(--type-helper)',
                              fontWeight: 800,
                              padding: '1px 7px',
                              borderRadius: 'var(--radius-full)',
                              border: '1.5px solid var(--color-fg)',
                              background: dayNames.length >= 4 ? '#D1FAE5' : dayNames.length > 0 ? '#FEF3C7' : '#F1F5F9',
                              color: 'var(--text-primary)',
                              whiteSpace: 'nowrap',
                            }}
                          >
                            {dayNames.length}
                          </span>
                        </div>
                        <span
                          style={{
                            fontSize: 'var(--type-helper)',
                            color: 'var(--text-secondary)',
                            fontWeight: dayNames.length > 0 ? 600 : 400,
                            lineHeight: 1.35,
                            overflowWrap: 'anywhere',
                          }}
                        >
                          {summaryText}
                        </span>
                      </button>
                    );
                  })}
                </div>
              </div>

              {/* Khay ăn đang chọn cho Thứ hiện tại */}
              <div
                style={{
                  padding: '12px 14px',
                  background: '#FFFFFF',
                  border: '2px solid var(--color-fg)',
                  borderRadius: 'var(--radius-md)',
                  boxShadow: '3px 3px 0 0 var(--color-fg)',
                  display: 'flex',
                  flexDirection: 'column',
                  gap: 10,
                }}
              >
                <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', flexWrap: 'wrap', gap: 8 }}>
                  <strong style={{ fontSize: 'var(--type-label)', color: 'var(--text-primary)' }}>
                    Khay thực đơn {activeWeekdayInfo.label} ({activeDayDishes.length} món)
                  </strong>
                  {missingCategoriesForActiveDay.length === 0 ? (
                    <span style={{ fontSize: 'var(--type-helper)', fontWeight: 800, color: 'var(--text-success)' }}>
                      ✓ Đã đủ 5 nhóm món cân bằng
                    </span>
                  ) : (
                    <div style={{ display: 'flex', alignItems: 'center', gap: 6, flexWrap: 'wrap' }}>
                      <span style={{ fontSize: 'var(--type-helper)', fontWeight: 700, color: 'var(--text-secondary)' }}>
                        Chưa chọn nhóm:
                      </span>
                      {missingCategoriesForActiveDay.map((cat) => (
                        <button
                          key={cat.value}
                          type="button"
                          onClick={() => setPickerCategory(cat.value)}
                          title={`Lọc ngay nhóm ${cat.label}`}
                          style={{
                            padding: '2px 8px',
                            minHeight: 26,
                            borderRadius: 'var(--radius-full)',
                            border: '1.5px dashed var(--color-fg)',
                            background: '#FFFDF5',
                            fontSize: 'var(--type-helper)',
                            fontWeight: 700,
                            color: 'var(--text-primary)',
                            cursor: 'pointer',
                          }}
                        >
                          {cat.emoji} {cat.label}
                        </button>
                      ))}
                    </div>
                  )}
                </div>

                {activeDayDishes.length === 0 ? (
                  <div style={{ fontSize: 'var(--type-helper)', color: 'var(--text-secondary)', fontWeight: 600 }}>
                    Chưa có món nào cho {activeWeekdayInfo.label}. Tick chọn món theo từng nhóm bên dưới hoặc bấm{' '}
                    <strong>Gợi ý nhanh T2–T6</strong>.
                  </div>
                ) : (
                  <div style={{ display: 'flex', flexWrap: 'wrap', gap: 8 }}>
                    {activeDayDishes.map((dish) => {
                      const cat = getDishCategoryInfo(dish.category);
                      const onAllMonFri = isDishOnAllMonToFri(dish.id);
                      return (
                        <div
                          key={dish.id}
                          style={{
                            display: 'inline-flex',
                            alignItems: 'center',
                            gap: 6,
                            padding: '4px 8px 4px 10px',
                            borderRadius: 'var(--radius-full)',
                            border: '2px solid var(--color-fg)',
                            background: '#FEF3C7',
                            boxShadow: '2px 2px 0 0 var(--color-fg)',
                            fontSize: 'var(--type-helper)',
                            fontWeight: 800,
                            color: 'var(--text-primary)',
                          }}
                        >
                          <span style={{ overflowWrap: 'anywhere' }}>
                            {cat.emoji} {dish.name}
                            {!dish.isActive ? ' (Ngưng dùng)' : ''}
                          </span>
                          {!onAllMonFri ? (
                            <button
                              type="button"
                              onClick={() => handleApplyDishToMonFri(dish.id)}
                              title={`Áp dụng món "${dish.name}" cho cả Thứ 2 – Thứ 6`}
                              aria-label={`Áp dụng món ${dish.name} cho cả Thứ 2 đến Thứ 6`}
                              style={{
                                padding: '2px 8px',
                                minHeight: 24,
                                borderRadius: 'var(--radius-full)',
                                border: '1.5px solid var(--color-fg)',
                                background: '#FFFFFF',
                                color: 'var(--text-link)',
                                fontSize: 'var(--type-helper)',
                                fontWeight: 800,
                                cursor: 'pointer',
                                whiteSpace: 'nowrap',
                              }}
                            >
                              +T2–T6
                            </button>
                          ) : (
                            <span
                              title="Món này đã có ở cả Thứ 2 – Thứ 6"
                              style={{
                                padding: '1px 6px',
                                borderRadius: 'var(--radius-full)',
                                background: '#ECFDF5',
                                border: '1px solid var(--color-fg)',
                                color: 'var(--text-success)',
                                fontSize: 'var(--type-helper)',
                                fontWeight: 800,
                                whiteSpace: 'nowrap',
                              }}
                            >
                              T2–T6
                            </span>
                          )}
                          <button
                            type="button"
                            onClick={() => toggleDraftDish(dish.id)}
                            title={`Bỏ chọn ${dish.name}`}
                            aria-label={`Bỏ chọn món ${dish.name} khỏi ${activeWeekdayInfo.label}`}
                            style={{
                              width: 24,
                              height: 24,
                              borderRadius: '50%',
                              border: '1.5px solid var(--color-fg)',
                              background: '#FFF1F2',
                              color: 'var(--text-error)',
                              display: 'grid',
                              placeItems: 'center',
                              cursor: 'pointer',
                              flexShrink: 0,
                              padding: 0,
                            }}
                          >
                            <X size={13} strokeWidth={2.8} />
                          </button>
                        </div>
                      );
                    })}
                  </div>
                )}
              </div>

              {/* Tìm kiếm + Thêm nhanh món mới ngay tại chỗ + Tab lọc 5 nhóm */}
              <div style={{ display: 'flex', flexDirection: 'column', gap: 8 }}>
                <div style={{ display: 'flex', gap: 8, flexWrap: 'wrap', alignItems: 'center' }}>
                  <div style={{ position: 'relative', flex: '1 1 220px', minWidth: 0 }}>
                    <Search size={15} style={{ position: 'absolute', left: 12, top: '50%', transform: 'translateY(-50%)', color: 'var(--text-secondary)' }} />
                    <input
                      id="tpl-dish-search"
                      aria-label="Tìm nhanh món trong thư viện"
                      type="text"
                      className="input"
                      placeholder="Tìm nhanh món ăn (hoặc gõ tên món mới để thêm ngay)..."
                      value={dishSearch}
                      onChange={(e) => setDishSearch(e.target.value)}
                      style={{ paddingLeft: 36, border: '2px solid var(--color-fg)', fontWeight: 600 }}
                    />
                  </div>
                  <button
                    type="button"
                    className="btn btn--secondary btn--sm"
                    onClick={() => (showQuickAdd ? setShowQuickAdd(false) : openQuickAddPanel())}
                    style={{
                      height: 44,
                      border: '2px solid var(--color-fg)',
                      boxShadow: '2px 2px 0 0 var(--color-fg)',
                      background: showQuickAdd ? '#EDE9FE' : '#FFFFFF',
                      fontWeight: 800,
                      whiteSpace: 'nowrap',
                    }}
                  >
                    <PlusCircle size={15} /> {showQuickAdd ? 'Đóng thêm món' : 'Thêm món mới'}
                  </button>
                </div>

                {showQuickAdd && (
                  <div
                    style={{
                      padding: 12,
                      background: '#F5F3FF',
                      border: '2px solid var(--color-fg)',
                      borderRadius: 'var(--radius-md)',
                      boxShadow: '2px 2px 0 0 var(--color-fg)',
                      display: 'flex',
                      flexWrap: 'wrap',
                      gap: 10,
                      alignItems: 'flex-end',
                    }}
                  >
                    <div style={{ flex: '1 1 200px', minWidth: 0 }}>
                      <label className="label" htmlFor="tpl-quick-dish-name" style={{ fontSize: 'var(--type-label)', marginBottom: 4 }}>
                        TÊN MÓN MỚI (LƯU VÀO THƯ VIỆN & CHỌN LUÔN)
                      </label>
                      <input
                        id="tpl-quick-dish-name"
                        type="text"
                        className="input"
                        maxLength={120}
                        value={quickDishName}
                        onChange={(e) => setQuickDishName(e.target.value)}
                        onKeyDown={(e) => {
                          if (e.key === 'Enter') {
                            e.preventDefault();
                            handleQuickCreateAndSelectDish();
                          }
                        }}
                        placeholder="VD: Cá thu sốt cà chua"
                        style={{ border: '2px solid var(--color-fg)', fontWeight: 600, background: '#FFFFFF' }}
                      />
                    </div>
                    <div style={{ flex: '0 1 220px', minWidth: 160 }}>
                      <label className="label" htmlFor="tpl-quick-dish-cat" style={{ fontSize: 'var(--type-label)', marginBottom: 4 }}>
                        NHÓM MÓN
                      </label>
                      <CustomSelect
                        id="tpl-quick-dish-cat"
                        aria-label="Nhóm món mới"
                        className="select"
                        value={quickDishCategory}
                        onChange={(e) => setQuickDishCategory(Number(e.target.value))}
                        style={{ border: '2px solid var(--color-fg)', fontWeight: 700, background: '#FFFFFF' }}
                      >
                        {DISH_CATEGORY_OPTIONS.map((opt) => (
                          <option key={opt.value} value={opt.value}>
                            {opt.emoji} {opt.label}
                          </option>
                        ))}
                      </CustomSelect>
                    </div>
                    <button
                      type="button"
                      className="btn btn--primary btn--sm"
                      onClick={handleQuickCreateAndSelectDish}
                      disabled={quickAdding}
                      style={{ height: 44 }}
                    >
                      <Plus size={15} /> {quickAdding ? 'Đang thêm...' : `Lưu & Chọn cho ${activeWeekdayInfo.shortTag}`}
                    </button>
                  </div>
                )}

                {/* Thanh lọc nhóm món */}
                <div role="group" aria-label="Lọc thư viện theo nhóm món" style={{ display: 'flex', gap: 6, flexWrap: 'wrap' }}>
                  <button
                    type="button"
                    aria-pressed={pickerCategory === 'ALL'}
                    onClick={() => setPickerCategory('ALL')}
                    style={{
                      padding: '5px 12px',
                      borderRadius: 'var(--radius-full)',
                      border: '2px solid var(--color-fg)',
                      background: pickerCategory === 'ALL' ? 'var(--color-accent)' : '#FFFFFF',
                      color: pickerCategory === 'ALL' ? 'var(--text-inverse)' : 'var(--text-primary)',
                      boxShadow: pickerCategory === 'ALL' ? '2px 2px 0 0 var(--color-fg)' : 'none',
                      fontWeight: 800,
                      fontSize: 'var(--type-helper)',
                      cursor: 'pointer',
                    }}
                  >
                    Tất cả 5 nhóm ({dishes.length})
                  </button>
                  {DISH_CATEGORY_OPTIONS.map((opt) => {
                    const active = pickerCategory === opt.value;
                    const selectedCnt = activeDayDishes.filter((d) => normalizeDishCategory(d.category) === opt.value).length;
                    return (
                      <button
                        key={opt.value}
                        type="button"
                        aria-pressed={active}
                        onClick={() => setPickerCategory(opt.value)}
                        style={{
                          padding: '5px 12px',
                          borderRadius: 'var(--radius-full)',
                          border: '2px solid var(--color-fg)',
                          background: active ? 'var(--color-accent)' : '#FFFFFF',
                          color: active ? 'var(--text-inverse)' : 'var(--text-primary)',
                          boxShadow: active ? '2px 2px 0 0 var(--color-fg)' : 'none',
                          fontWeight: 800,
                          fontSize: 'var(--type-helper)',
                          cursor: 'pointer',
                        }}
                      >
                        {opt.emoji} {opt.label}
                        {selectedCnt > 0 ? ` (${selectedCnt})` : ''}
                      </button>
                    );
                  })}
                </div>
              </div>

              {/* Khu vực chọn món phân theo từng nhóm rõ ràng */}
              <div
                tabIndex={0}
                role="region"
                aria-label="Danh sách món ăn phân theo nhóm để chọn"
                style={{
                  display: 'flex',
                  flexDirection: 'column',
                  gap: 14,
                  maxHeight: 330,
                  overflowY: 'auto',
                  padding: 14,
                  background: '#FFFFFF',
                  border: '2px solid var(--color-fg)',
                  borderRadius: 'var(--radius-md)',
                  boxShadow: '3px 3px 0 0 var(--color-fg)',
                }}
              >
                {groupedDishesForEdit.length === 0 ? (
                  <div style={{ padding: 16, textAlign: 'center', display: 'flex', flexDirection: 'column', alignItems: 'center', gap: 10 }}>
                    <div style={{ fontSize: 'var(--type-body)', color: 'var(--text-secondary)', fontWeight: 700 }}>
                      Không tìm thấy món ăn phù hợp trong thư viện.
                    </div>
                    {dishSearch.trim() && !exactDishExistsForSearch && !showQuickAdd && (
                      <button
                        type="button"
                        className="btn btn--primary btn--sm"
                        onClick={() => openQuickAddPanel(dishSearch.trim())}
                      >
                        <Plus size={15} /> Thêm nhanh &ldquo;{dishSearch.trim()}&rdquo; vào thư viện
                      </button>
                    )}
                  </div>
                ) : (
                  groupedDishesForEdit.map(({ category: cat, items, selectedInDayCount }) => (
                    <div
                      key={cat.value}
                      style={{
                        display: 'flex',
                        flexDirection: 'column',
                        gap: 8,
                        paddingBottom: 10,
                        borderBottom: '1px dashed var(--color-border)',
                      }}
                    >
                      <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', gap: 8, flexWrap: 'wrap' }}>
                        <strong style={{ fontSize: 'var(--type-label)', color: 'var(--text-primary)' }}>
                          {cat.emoji} {cat.label}
                        </strong>
                        <span style={{ fontSize: 'var(--type-helper)', fontWeight: 700, color: selectedInDayCount > 0 ? 'var(--text-success)' : 'var(--text-secondary)' }}>
                          {selectedInDayCount > 0 ? `Đã chọn ${selectedInDayCount} món` : 'Chưa chọn'}
                        </span>
                      </div>

                      <div style={{ display: 'flex', flexWrap: 'wrap', gap: 8 }}>
                        {items.map((d) => {
                          const selected = isDishSelectedForActiveDay(d.id);
                          const usedOtherDays = otherWeekdaysByDishId.get(d.id) ?? [];
                          return (
                            <button
                              key={d.id}
                              type="button"
                              aria-pressed={selected}
                              onClick={() => toggleDraftDish(d.id)}
                              style={{
                                display: 'inline-flex',
                                alignItems: 'center',
                                gap: 6,
                                padding: '6px 12px',
                                borderRadius: 'var(--radius-full)',
                                border: selected ? '2px solid var(--color-fg)' : '1.5px solid var(--color-muted-fg)',
                                background: selected ? '#FEF3C7' : usedOtherDays.length > 0 ? '#F8FAFC' : '#FFFDF5',
                                boxShadow: selected ? '2px 2px 0 0 var(--color-fg)' : 'none',
                                fontWeight: selected ? 800 : 600,
                                fontSize: 'var(--type-helper)',
                                color: 'var(--text-primary)',
                                cursor: 'pointer',
                                textAlign: 'left',
                              }}
                            >
                              {selected && <Check size={13} strokeWidth={3} />}
                              <span style={{ overflowWrap: 'anywhere' }}>{d.name}</span>
                              {usedOtherDays.length > 0 && (
                                <span
                                  title={`Đã chọn ở ${usedOtherDays.join(', ')}`}
                                  style={{
                                    fontSize: 'var(--type-helper)',
                                    fontWeight: 700,
                                    color: 'var(--text-secondary)',
                                    whiteSpace: 'nowrap',
                                  }}
                                >
                                  ({usedOtherDays.join(', ')})
                                </span>
                              )}
                            </button>
                          );
                        })}
                      </div>
                    </div>
                  ))
                )}

                {groupedDishesForEdit.length > 0 && dishSearch.trim() && !exactDishExistsForSearch && !showQuickAdd && (
                  <div style={{ display: 'flex', justifyContent: 'center', paddingTop: 4 }}>
                    <button
                      type="button"
                      className="btn btn--secondary btn--sm"
                      onClick={() => openQuickAddPanel(dishSearch.trim())}
                      style={{ border: '2px solid var(--color-fg)', boxShadow: '2px 2px 0 0 var(--color-fg)', background: '#F5F3FF' }}
                    >
                      <Plus size={14} /> Chưa thấy đúng món? Thêm nhanh &ldquo;{dishSearch.trim()}&rdquo;
                    </button>
                  </div>
                )}
              </div>

              <div style={{ display: 'flex', justifyContent: 'flex-end', gap: 10, flexWrap: 'wrap' }}>
                <button
                  type="button"
                  className="btn btn--secondary"
                  onClick={() => {
                    setIsDraftDirty(false);
                    setEditingMode('apply');
                  }}
                  style={{ border: '2px solid var(--color-fg)', boxShadow: '2px 2px 0 0 var(--color-fg)', background: '#FFFFFF' }}
                >
                  Quay lại
                </button>
                <button type="button" className="btn btn--primary" onClick={handleSaveTemplate} disabled={saving}>
                  {saving ? 'Đang lưu...' : 'Lưu thực đơn tuần'}
                </button>
              </div>
            </>
          )}
        </div>
      </div>
    </GeometricModal>
  );
}
