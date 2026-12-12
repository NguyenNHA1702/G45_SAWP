import { useEffect, useMemo, useRef, useState } from 'react';
import { BookOpen, Check, Edit3, ListPlus, Plus, PlusCircle, Search, Trash2, UtensilsCrossed } from 'lucide-react';
import toast from 'react-hot-toast';
import { GeometricModal } from '../common/GeometricModal';
import { lunchApi } from '../../services/implementations/lunchApi';
import { DISH_CATEGORY_OPTIONS, getDishCategoryInfo, normalizeDishCategory } from '../../constants/dishCategories';
import type { Dish } from '../../types/lunch.types';
import { CustomSelect } from '../common/CustomSelect';

interface DishLibraryModalProps {
  open: boolean;
  onClose: () => void;
  onChanged?: () => void;
}

const MAX_DISH_NAME_LENGTH = 120;
const MAX_BATCH_DISH_COUNT = 100;
const UNSAFE_HTML_PATTERN = /[<>]/;

function normalizeDishKey(raw: string): string {
  return raw.trim().normalize('NFC').toLowerCase();
}

function parseBulkDishLines(rawText: string): string[] {
  return rawText
    .split(/\r?\n/)
    .map((line) => line.trim().replace(/^(?:[-•*+]\s+|\d+[.)]\s+)/, '').trim())
    .filter((line) => line.length > 0);
}

export function DishLibraryModal({ open, onClose, onChanged }: DishLibraryModalProps) {
  const [dishes, setDishes] = useState<Dish[]>([]);
  const [loading, setLoading] = useState(false);
  const [saving, setSaving] = useState(false);

  const [search, setSearch] = useState('');
  const [filterCategory, setFilterCategory] = useState<number | 'ALL'>('ALL');
  const [showInactive, setShowInactive] = useState(true);

  const [entryMode, setEntryMode] = useState<'single' | 'bulk'>('single');
  const [editingId, setEditingId] = useState<number | null>(null);
  const [name, setName] = useState('');
  const [bulkText, setBulkText] = useState('');
  const [category, setCategory] = useState<number>(2);
  const [isActive, setIsActive] = useState(true);

  const nameInputRef = useRef<HTMLInputElement | null>(null);

  const loadDishes = async () => {
    try {
      setLoading(true);
      const list = await lunchApi.getDishes({ includeInactive: true });
      setDishes(list);
    } catch {
      toast.error('Không thể tải thư viện món ăn.');
    } finally {
      setLoading(false);
    }
  };

  const resetForm = (preserveCategory = false) => {
    setEditingId(null);
    setName('');
    setBulkText('');
    if (!preserveCategory) {
      setCategory(2);
      setIsActive(true);
    }
  };

  useEffect(() => {
    if (open) {
      loadDishes();
      setEntryMode('single');
      resetForm(false);
    }
  }, [open]);

  const startEdit = (d: Dish) => {
    setEntryMode('single');
    setEditingId(d.id);
    setName(d.name);
    setCategory(normalizeDishCategory(d.category));
    setIsActive(d.isActive);
    setTimeout(() => nameInputRef.current?.focus(), 0);
  };

  const existingDishKeySet = useMemo(() => {
    const keys = new Set<string>();
    for (const dish of dishes) {
      keys.add(normalizeDishKey(dish.name));
    }
    return keys;
  }, [dishes]);

  const bulkPreview = useMemo(() => {
    const lines = parseBulkDishLines(bulkText);
    const seenKeys = new Set<string>(existingDishKeySet);
    const skippedKeys = new Set<string>();

    const newNames: string[] = [];
    const duplicateNames: string[] = [];
    const invalidLines: string[] = [];

    for (const candidate of lines) {
      if (candidate.length > MAX_DISH_NAME_LENGTH || UNSAFE_HTML_PATTERN.test(candidate)) {
        invalidLines.push(candidate);
        continue;
      }
      const key = normalizeDishKey(candidate);
      if (seenKeys.has(key)) {
        if (!skippedKeys.has(key)) {
          skippedKeys.add(key);
          duplicateNames.push(candidate);
        }
        continue;
      }
      seenKeys.add(key);
      newNames.push(candidate);
    }

    return {
      totalLines: lines.length,
      newNames,
      duplicateNames,
      invalidLines,
      exceedsLimit: newNames.length > MAX_BATCH_DISH_COUNT,
    };
  }, [bulkText, existingDishKeySet]);

  const handleSubmitSingle = async () => {
    const trimmed = name.trim();
    if (!trimmed) {
      toast.error('Vui lòng nhập tên món ăn.');
      return;
    }
    if (UNSAFE_HTML_PATTERN.test(trimmed)) {
      toast.error('Tên món ăn không được chứa ký tự "<" hoặc ">".');
      return;
    }
    try {
      setSaving(true);
      const payload = {
        name: trimmed,
        category,
        isActive,
      };
      const wasEditing = editingId !== null;
      if (editingId !== null) {
        const res = await lunchApi.updateDish(editingId, payload);
        toast.success(res.message || 'Đã cập nhật món ăn.');
        resetForm(false);
      } else {
        const res = await lunchApi.createDish(payload);
        toast.success(res.message || 'Đã thêm món ăn mới.');
        resetForm(true);
      }
      await loadDishes();
      onChanged?.();
      if (!wasEditing) {
        setTimeout(() => nameInputRef.current?.focus(), 0);
      }
    } catch (err: unknown) {
      const apiErr = (err as { response?: { data?: { message?: string; errors?: string[] } } })?.response?.data;
      toast.error(apiErr?.errors?.[0] || apiErr?.message || 'Lưu món ăn thất bại.');
    } finally {
      setSaving(false);
    }
  };

  const handleSubmitBulk = async () => {
    if (bulkPreview.totalLines === 0) {
      toast.error('Vui lòng nhập hoặc dán ít nhất một tên món ăn.');
      return;
    }
    if (bulkPreview.invalidLines.length > 0) {
      toast.error(`Có ${bulkPreview.invalidLines.length} dòng vượt quá ${MAX_DISH_NAME_LENGTH} ký tự hoặc chứa ký tự không hợp lệ.`);
      return;
    }
    if (bulkPreview.exceedsLimit) {
      toast.error(`Mỗi lần chỉ nhập tối đa ${MAX_BATCH_DISH_COUNT} món mới.`);
      return;
    }
    if (bulkPreview.newNames.length === 0) {
      toast('Tất cả món trong danh sách đều đã có trong thư viện.');
      return;
    }

    try {
      setSaving(true);
      const res = await lunchApi.createDishesBatch({
        category,
        isActive,
        names: bulkPreview.newNames,
      });
      const addedCount = res.data.createdDishes.length;
      const totalSkipped = bulkPreview.duplicateNames.length + res.data.skippedExistingNames.length;
      if (totalSkipped > 0) {
        toast.success(`Đã thêm ${addedCount} món mới (bỏ qua ${totalSkipped} món đã có).`);
      } else {
        toast.success(res.message || `Đã thêm ${addedCount} món ăn mới.`);
      }
      setBulkText('');
      await loadDishes();
      onChanged?.();
    } catch (err: unknown) {
      const apiErr = (err as { response?: { data?: { message?: string; errors?: string[] } } })?.response?.data;
      toast.error(apiErr?.errors?.[0] || apiErr?.message || 'Nhập danh sách món ăn thất bại.');
    } finally {
      setSaving(false);
    }
  };

  const handleSubmit = async (e: React.FormEvent) => {
    e.preventDefault();
    if (editingId !== null || entryMode === 'single') {
      await handleSubmitSingle();
    } else {
      await handleSubmitBulk();
    }
  };

  const handleDelete = async (dish: Dish) => {
    try {
      setSaving(true);
      const res = await lunchApi.deleteDish(dish.id);
      toast.success(res.message || 'Đã xử lý món ăn.');
      if (editingId === dish.id) resetForm(false);
      await loadDishes();
      onChanged?.();
    } catch (err: unknown) {
      const apiErr = (err as { response?: { data?: { message?: string; errors?: string[] } } })?.response?.data;
      toast.error(apiErr?.errors?.[0] || apiErr?.message || 'Không thể xóa món ăn.');
    } finally {
      setSaving(false);
    }
  };

  const statusFilteredDishes = useMemo(
    () => dishes.filter((d) => showInactive || d.isActive),
    [dishes, showInactive]
  );

  const countByCategory = useMemo(() => {
    const counts = new Map<number, number>();
    for (const dish of statusFilteredDishes) {
      const cat = normalizeDishCategory(dish.category);
      counts.set(cat, (counts.get(cat) ?? 0) + 1);
    }
    return counts;
  }, [statusFilteredDishes]);

  const filteredDishes = useMemo(() => {
    const q = normalizeDishKey(search);
    return statusFilteredDishes.filter((d) => {
      if (filterCategory !== 'ALL' && normalizeDishCategory(d.category) !== filterCategory) return false;
      if (q && !normalizeDishKey(d.name).includes(q)) return false;
      return true;
    });
  }, [statusFilteredDishes, search, filterCategory]);

  const selectedCategoryInfo = getDishCategoryInfo(category);
  const hasUnsavedInput = editingId !== null || name.trim().length > 0 || bulkText.trim().length > 0;

  return (
    <GeometricModal
      open={open}
      onClose={onClose}
      title="Thư Viện Món Ăn Bán Trú"
      subtitle="Quản lý danh mục món ăn chuẩn theo 5 nhóm để ghép thực đơn tuần"
      badgeText={`${dishes.filter((d) => d.isActive).length} món đang dùng`}
      badgeColor="amber"
      icon={<BookOpen size={22} color="var(--color-fg)" />}
      iconBg="#FEF3C7"
      maxWidth="full"
      hasUnsavedInput={hasUnsavedInput}
    >
      <div className="responsive-split-sidebar">
        {/* Form Thêm / Sửa món */}
        <form
          onSubmit={handleSubmit}
          style={{
            background: '#FFFDF5',
            border: '2px solid var(--color-fg)',
            borderRadius: 'var(--radius-md)',
            boxShadow: '4px 4px 0 0 var(--color-fg)',
            padding: 16,
            display: 'flex',
            flexDirection: 'column',
            gap: 14,
            alignSelf: 'start',
          }}
        >
          <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', gap: 8, flexWrap: 'wrap', paddingBottom: 8, borderBottom: '1.5px dashed var(--color-border)' }}>
            <strong style={{ fontSize: 'var(--type-label)', color: 'var(--text-primary)', display: 'inline-flex', alignItems: 'center', gap: 6, fontFamily: 'var(--font-heading)' }}>
              {editingId ? (
                <>
                  <Edit3 size={15} color="var(--color-accent)" />
                  Chỉnh sửa món ăn
                </>
              ) : entryMode === 'bulk' ? (
                <>
                  <ListPlus size={16} color="var(--color-accent)" />
                  Nhập nhanh nhiều món
                </>
              ) : (
                <>
                  <PlusCircle size={15} color="var(--color-accent)" />
                  Thêm món mới
                </>
              )}
            </strong>
            {editingId && (
              <button
                type="button"
                onClick={() => resetForm(false)}
                style={{
                  background: '#FFF1F2',
                  border: '1.5px solid var(--color-fg)',
                  borderRadius: 'var(--radius-full)',
                  padding: '3px 10px',
                  minHeight: 26,
                  color: 'var(--text-error)',
                  fontWeight: 800,
                  fontSize: 'var(--type-helper)',
                  cursor: 'pointer',
                }}
              >
                Hủy sửa
              </button>
            )}
          </div>

          {!editingId && (
            <div
              role="group"
              aria-label="Chọn cách thêm món ăn"
              style={{
                display: 'grid',
                gridTemplateColumns: 'repeat(2, minmax(0, 1fr))',
                gap: 6,
                padding: 4,
                background: '#FFFFFF',
                border: '1.5px solid var(--color-fg)',
                borderRadius: 'var(--radius-sm)',
              }}
            >
              <button
                type="button"
                aria-pressed={entryMode === 'single'}
                onClick={() => setEntryMode('single')}
                style={{
                  padding: '6px 8px',
                  borderRadius: 'var(--radius-sm)',
                  border: entryMode === 'single' ? '1.5px solid var(--color-fg)' : '1.5px solid transparent',
                  background: entryMode === 'single' ? 'var(--color-accent)' : 'transparent',
                  color: entryMode === 'single' ? 'var(--text-inverse)' : 'var(--text-primary)',
                  fontWeight: 800,
                  fontSize: 'var(--type-helper)',
                  cursor: 'pointer',
                }}
              >
                Thêm 1 món
              </button>
              <button
                type="button"
                aria-pressed={entryMode === 'bulk'}
                onClick={() => setEntryMode('bulk')}
                style={{
                  padding: '6px 8px',
                  borderRadius: 'var(--radius-sm)',
                  border: entryMode === 'bulk' ? '1.5px solid var(--color-fg)' : '1.5px solid transparent',
                  background: entryMode === 'bulk' ? 'var(--color-accent)' : 'transparent',
                  color: entryMode === 'bulk' ? 'var(--text-inverse)' : 'var(--text-primary)',
                  fontWeight: 800,
                  fontSize: 'var(--type-helper)',
                  cursor: 'pointer',
                }}
              >
                Nhập nhiều món
              </button>
            </div>
          )}

          <div>
            <label className="label" htmlFor="dish-lib-category" style={{ fontSize: 'var(--type-label)', marginBottom: 4 }}>
              NHÓM MÓN
            </label>
            <CustomSelect
              id="dish-lib-category"
              aria-label="Nhóm món ăn"
              className="select"
              value={category}
              onChange={(e) => setCategory(Number(e.target.value))}
              style={{ border: '2px solid var(--color-fg)', fontWeight: 700 }}
            >
              {DISH_CATEGORY_OPTIONS.map((opt) => (
                <option key={opt.value} value={opt.value}>
                  {opt.emoji} {opt.label}
                </option>
              ))}
            </CustomSelect>
          </div>

          {editingId !== null || entryMode === 'single' ? (
            <div>
              <label className="label" htmlFor="dish-lib-name" style={{ fontSize: 'var(--type-label)', marginBottom: 4 }}>
                TÊN MÓN ĂN *
              </label>
              <input
                ref={nameInputRef}
                id="dish-lib-name"
                type="text"
                className="input"
                maxLength={MAX_DISH_NAME_LENGTH}
                value={name}
                onChange={(e) => setName(e.target.value)}
                placeholder="VD: Cá hồi áp chảo sốt cam"
                style={{ border: '2px solid var(--color-fg)', fontWeight: 600 }}
              />
              {!editingId && (
                <div style={{ marginTop: 4, fontSize: 'var(--type-helper)', color: 'var(--text-secondary)' }}>
                  Nhấn Enter để thêm liên tiếp nhiều món cùng nhóm.
                </div>
              )}
            </div>
          ) : (
            <div>
              <label className="label" htmlFor="dish-lib-bulk" style={{ fontSize: 'var(--type-label)', marginBottom: 4 }}>
                DANH SÁCH MÓN (MỖI DÒNG 1 MÓN) *
              </label>
              <textarea
                id="dish-lib-bulk"
                className="input"
                rows={6}
                value={bulkText}
                onChange={(e) => setBulkText(e.target.value)}
                placeholder={'Dán hoặc gõ mỗi dòng 1 món, ví dụ:\nCanh rau dền thịt băm\nCanh chua cá lóc\nCanh mướp mồng tơi'}
                style={{
                  border: '2px solid var(--color-fg)',
                  fontWeight: 600,
                  width: '100%',
                  boxSizing: 'border-box',
                  resize: 'vertical',
                  lineHeight: 1.5,
                }}
              />
              {bulkPreview.totalLines > 0 && (
                <div
                  style={{
                    marginTop: 8,
                    padding: '10px 12px',
                    borderRadius: 'var(--radius-sm)',
                    border: '1.5px solid var(--color-fg)',
                    background: '#FFFFFF',
                    display: 'flex',
                    flexDirection: 'column',
                    gap: 4,
                    fontSize: 'var(--type-helper)',
                  }}
                >
                  <div style={{ fontWeight: 800, color: 'var(--text-success)' }}>
                    Sẽ thêm mới: {bulkPreview.newNames.length} món ({selectedCategoryInfo.emoji} {selectedCategoryInfo.label})
                  </div>
                  {bulkPreview.duplicateNames.length > 0 && (
                    <div style={{ color: 'var(--text-warning)', fontWeight: 600, overflowWrap: 'anywhere' }}>
                      Tự bỏ qua {bulkPreview.duplicateNames.length} món đã có:{' '}
                      {bulkPreview.duplicateNames.slice(0, 4).join(', ')}
                      {bulkPreview.duplicateNames.length > 4 ? ` (+${bulkPreview.duplicateNames.length - 4})` : ''}
                    </div>
                  )}
                  {bulkPreview.invalidLines.length > 0 && (
                    <div style={{ color: 'var(--text-error)', fontWeight: 700 }}>
                      Có {bulkPreview.invalidLines.length} dòng quá {MAX_DISH_NAME_LENGTH} ký tự hoặc chứa ký tự &lt; &gt;.
                    </div>
                  )}
                  {bulkPreview.exceedsLimit && (
                    <div style={{ color: 'var(--text-error)', fontWeight: 700 }}>
                      Vượt quá giới hạn {MAX_BATCH_DISH_COUNT} món mỗi lần nhập.
                    </div>
                  )}
                </div>
              )}
            </div>
          )}

          <button
            type="button"
            aria-pressed={isActive}
            onClick={() => setIsActive(!isActive)}
            style={{
              display: 'flex',
              alignItems: 'center',
              gap: 10,
              padding: '8px 12px',
              borderRadius: 'var(--radius-sm)',
              border: '2px solid var(--color-fg)',
              background: isActive ? '#ECFDF5' : '#F8FAFC',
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
                background: isActive ? 'var(--color-accent)' : '#FFFFFF',
                color: 'var(--text-inverse)',
                display: 'grid',
                placeItems: 'center',
                flexShrink: 0,
              }}
            >
              {isActive && <Check size={13} strokeWidth={3} />}
            </span>
            <span style={{ fontSize: 'var(--type-helper)', fontWeight: 800, color: 'var(--text-primary)' }}>
              Đang sử dụng (hiển thị khi lên thực đơn)
            </span>
          </button>

          <button
            type="submit"
            className="btn btn--primary"
            disabled={saving || (editingId === null && entryMode === 'bulk' && bulkPreview.newNames.length === 0)}
            style={{ justifyContent: 'center' }}
          >
            <Plus size={15} />
            {saving
              ? 'Đang lưu...'
              : editingId
                ? 'Lưu cập nhật'
                : entryMode === 'bulk'
                  ? `Thêm ${bulkPreview.newNames.length} món vào thư viện`
                  : 'Thêm vào thư viện'}
          </button>
        </form>

        {/* Danh sách món */}
        <div style={{ display: 'flex', flexDirection: 'column', gap: 12, minWidth: 0 }}>
          <div style={{ display: 'flex', gap: 8, flexWrap: 'wrap', alignItems: 'center' }}>
            <div style={{ position: 'relative', flex: '1 1 200px', minWidth: 0 }}>
              <Search size={15} style={{ position: 'absolute', left: 12, top: '50%', transform: 'translateY(-50%)', color: 'var(--text-secondary)' }} />
              <input
                id="dish-lib-search"
                aria-label="Tìm tên món ăn trong thư viện"
                type="text"
                className="input"
                placeholder="Tìm tên món..."
                value={search}
                onChange={(e) => setSearch(e.target.value)}
                style={{ paddingLeft: 36, border: '2px solid var(--color-fg)', fontWeight: 600 }}
              />
            </div>
            <button
              type="button"
              aria-pressed={showInactive}
              onClick={() => setShowInactive(!showInactive)}
              style={{
                display: 'inline-flex',
                alignItems: 'center',
                gap: 7,
                height: 44,
                padding: '0 12px',
                borderRadius: 'var(--radius-sm)',
                border: '2px solid var(--color-fg)',
                background: showInactive ? '#FEF3C7' : '#FFFFFF',
                boxShadow: '2px 2px 0 0 var(--color-fg)',
                fontSize: 'var(--type-helper)',
                fontWeight: 800,
                color: 'var(--text-primary)',
                cursor: 'pointer',
                whiteSpace: 'nowrap',
              }}
            >
              <span
                style={{
                  width: 18,
                  height: 18,
                  borderRadius: 5,
                  border: '2px solid var(--color-fg)',
                  background: showInactive ? 'var(--color-accent)' : '#FFFFFF',
                  color: 'var(--text-inverse)',
                  display: 'grid',
                  placeItems: 'center',
                }}
              >
                {showInactive && <Check size={12} strokeWidth={3} />}
              </span>
              Hiện món ngưng dùng
            </button>
          </div>

          {/* Thanh tab lọc nhanh 5 nhóm món kèm số lượng */}
          <div role="group" aria-label="Lọc theo nhóm món ăn" style={{ display: 'flex', gap: 6, flexWrap: 'wrap' }}>
            <button
              type="button"
              aria-pressed={filterCategory === 'ALL'}
              onClick={() => setFilterCategory('ALL')}
              style={{
                padding: '5px 12px',
                borderRadius: 'var(--radius-full)',
                border: '2px solid var(--color-fg)',
                background: filterCategory === 'ALL' ? 'var(--color-accent)' : '#FFFFFF',
                color: filterCategory === 'ALL' ? 'var(--text-inverse)' : 'var(--text-primary)',
                boxShadow: filterCategory === 'ALL' ? '2px 2px 0 0 var(--color-fg)' : 'none',
                fontSize: 'var(--type-helper)',
                fontWeight: 800,
                cursor: 'pointer',
              }}
            >
              Tất cả ({statusFilteredDishes.length})
            </button>
            {DISH_CATEGORY_OPTIONS.map((opt) => {
              const active = filterCategory === opt.value;
              const cnt = countByCategory.get(opt.value) ?? 0;
              return (
                <button
                  key={opt.value}
                  type="button"
                  aria-pressed={active}
                  onClick={() => setFilterCategory(opt.value)}
                  style={{
                    padding: '5px 12px',
                    borderRadius: 'var(--radius-full)',
                    border: '2px solid var(--color-fg)',
                    background: active ? 'var(--color-accent)' : '#FFFFFF',
                    color: active ? 'var(--text-inverse)' : 'var(--text-primary)',
                    boxShadow: active ? '2px 2px 0 0 var(--color-fg)' : 'none',
                    fontSize: 'var(--type-helper)',
                    fontWeight: 800,
                    cursor: 'pointer',
                  }}
                >
                  {opt.emoji} {opt.label} ({cnt})
                </button>
              );
            })}
          </div>

          <div
            tabIndex={0}
            role="region"
            aria-label="Danh sách món ăn trong thư viện"
            style={{
              border: '2px solid var(--color-fg)',
              borderRadius: 'var(--radius-md)',
              boxShadow: '4px 4px 0 0 var(--color-fg)',
              maxHeight: 430,
              overflowY: 'auto',
              background: '#FFFFFF',
            }}
          >
            {loading ? (
              <div style={{ padding: 28, textAlign: 'center', fontSize: 'var(--type-body)', color: 'var(--text-secondary)', fontWeight: 700 }}>
                Đang tải danh mục món ăn...
              </div>
            ) : filteredDishes.length === 0 ? (
              <div style={{ padding: 28, textAlign: 'center', fontSize: 'var(--type-body)', color: 'var(--text-secondary)', fontWeight: 700 }}>
                Không có món ăn phù hợp.
              </div>
            ) : (
              filteredDishes.map((d) => {
                const cat = getDishCategoryInfo(d.category);
                return (
                  <div
                    key={d.id}
                    style={{
                      display: 'flex',
                      alignItems: 'center',
                      justifyContent: 'space-between',
                      gap: 12,
                      padding: '12px 14px',
                      borderBottom: '1.5px solid var(--color-border)',
                      background: editingId === d.id ? '#EDE9FE' : d.isActive ? '#FFFFFF' : '#F8FAFC',
                    }}
                  >
                    <div style={{ minWidth: 0 }}>
                      <div style={{ display: 'flex', alignItems: 'center', gap: 8, flexWrap: 'wrap' }}>
                        <UtensilsCrossed size={14} color="var(--color-accent)" style={{ flexShrink: 0 }} />
                        <strong style={{ fontSize: 'var(--type-body)', color: d.isActive ? 'var(--text-primary)' : 'var(--text-secondary)', overflowWrap: 'anywhere' }}>
                          {d.name}
                        </strong>
                        {!d.isActive && (
                          <span className="badge badge--pink" style={{ fontSize: 'var(--type-helper)', color: 'var(--text-on-fill)' }}>
                            Ngưng dùng
                          </span>
                        )}
                      </div>
                      <div style={{ display: 'flex', gap: 6, flexWrap: 'wrap', marginTop: 6, alignItems: 'center' }}>
                        <span
                          style={{
                            fontSize: 'var(--type-helper)',
                            fontWeight: 700,
                            padding: '2px 10px',
                            borderRadius: 'var(--radius-full)',
                            background: '#F1F5F9',
                            border: '1.5px solid var(--color-fg)',
                            color: 'var(--text-primary)',
                          }}
                        >
                          {cat.emoji} {cat.label}
                        </span>
                      </div>
                    </div>

                    <div style={{ display: 'flex', gap: 8, flexShrink: 0 }}>
                      <button
                        type="button"
                        className="btn btn--secondary btn--sm"
                        onClick={() => startEdit(d)}
                        title="Sửa món"
                        aria-label={`Sửa món ${d.name}`}
                        style={{
                          padding: '6px 10px',
                          border: '2px solid var(--color-fg)',
                          boxShadow: '2px 2px 0 0 var(--color-fg)',
                          background: '#FFFFFF',
                        }}
                      >
                        <Edit3 size={14} />
                      </button>
                      <button
                        type="button"
                        className="btn btn--secondary btn--sm"
                        onClick={() => handleDelete(d)}
                        title="Xóa / Ngưng dùng"
                        aria-label={`Xóa hoặc ngưng dùng món ${d.name}`}
                        style={{
                          padding: '6px 10px',
                          border: '2px solid var(--color-fg)',
                          boxShadow: '2px 2px 0 0 var(--color-fg)',
                          background: '#FFF1F2',
                          color: 'var(--text-error)',
                        }}
                      >
                        <Trash2 size={14} />
                      </button>
                    </div>
                  </div>
                );
              })
            )}
          </div>
        </div>
      </div>
    </GeometricModal>
  );
}
