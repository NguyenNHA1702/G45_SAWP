import { useEffect, useMemo, useState } from 'react';
import { BookOpen, Check, Edit3, Plus, PlusCircle, Search, Trash2, UtensilsCrossed } from 'lucide-react';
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

export function DishLibraryModal({ open, onClose, onChanged }: DishLibraryModalProps) {
  const [dishes, setDishes] = useState<Dish[]>([]);
  const [loading, setLoading] = useState(false);
  const [saving, setSaving] = useState(false);

  const [search, setSearch] = useState('');
  const [filterCategory, setFilterCategory] = useState<number | 'ALL'>('ALL');
  const [showInactive, setShowInactive] = useState(true);

  const [editingId, setEditingId] = useState<number | null>(null);
  const [name, setName] = useState('');
  const [category, setCategory] = useState<number>(2);
  const [isActive, setIsActive] = useState(true);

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

  useEffect(() => {
    if (open) {
      loadDishes();
      resetForm();
    }
  }, [open]);

  const resetForm = () => {
    setEditingId(null);
    setName('');
    setCategory(2);
    setIsActive(true);
  };

  const startEdit = (d: Dish) => {
    setEditingId(d.id);
    setName(d.name);
    setCategory(normalizeDishCategory(d.category));
    setIsActive(d.isActive);
  };

  const handleSubmit = async (e: React.FormEvent) => {
    e.preventDefault();
    const trimmed = name.trim();
    if (!trimmed) {
      toast.error('Vui lòng nhập tên món ăn.');
      return;
    }
    try {
      setSaving(true);
      const payload = {
        name: trimmed,
        category,
        isActive,
      };
      if (editingId) {
        const res = await lunchApi.updateDish(editingId, payload);
        toast.success(res.message || 'Đã cập nhật món ăn.');
      } else {
        const res = await lunchApi.createDish(payload);
        toast.success(res.message || 'Đã thêm món ăn mới.');
      }
      resetForm();
      await loadDishes();
      onChanged?.();
    } catch (err: unknown) {
      const apiErr = (err as { response?: { data?: { message?: string; errors?: string[] } } })?.response?.data;
      toast.error(apiErr?.errors?.[0] || apiErr?.message || 'Lưu món ăn thất bại.');
    } finally {
      setSaving(false);
    }
  };

  const handleDelete = async (dish: Dish) => {
    try {
      setSaving(true);
      const res = await lunchApi.deleteDish(dish.id);
      toast.success(res.message || 'Đã xử lý món ăn.');
      if (editingId === dish.id) resetForm();
      await loadDishes();
      onChanged?.();
    } catch (err: unknown) {
      const apiErr = (err as { response?: { data?: { message?: string; errors?: string[] } } })?.response?.data;
      toast.error(apiErr?.errors?.[0] || apiErr?.message || 'Không thể xóa món ăn.');
    } finally {
      setSaving(false);
    }
  };

  const filteredDishes = useMemo(() => {
    const q = search.trim().toLowerCase();
    return dishes.filter((d) => {
      if (!showInactive && !d.isActive) return false;
      if (filterCategory !== 'ALL' && normalizeDishCategory(d.category) !== filterCategory) return false;
      if (q && !d.name.toLowerCase().includes(q)) return false;
      return true;
    });
  }, [dishes, search, filterCategory, showInactive]);

  return (
    <GeometricModal
      open={open}
      onClose={onClose}
      title="Thư Viện Món Ăn Bán Trú"
      subtitle="Quản lý danh mục món ăn để ghép thực đơn"
      badgeText={`${dishes.filter((d) => d.isActive).length} món đang dùng`}
      badgeColor="amber"
      icon={<BookOpen size={22} color="var(--color-fg)" />}
      iconBg="#FEF3C7"
      maxWidth="full"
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
          <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', paddingBottom: 8, borderBottom: '1.5px dashed var(--color-border)' }}>
            <strong style={{ fontSize: 'var(--type-helper)', display: 'inline-flex', alignItems: 'center', gap: 6, fontFamily: 'var(--font-heading)' }}>
              {editingId ? <Edit3 size={15} color="var(--color-accent)" /> : <PlusCircle size={15} color="var(--color-accent)" />}
              {editingId ? 'Chỉnh sửa món ăn' : 'Thêm món mới'}
            </strong>
            {editingId && (
              <button
                type="button"
                onClick={resetForm}
                style={{
                  background: '#FFF1F2',
                  border: '1.5px solid var(--color-fg)',
                  borderRadius: 'var(--radius-full)',
                  padding: '2px 10px',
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

          <div>
            <label className="label" style={{ fontSize: 'var(--type-helper)', marginBottom: 4 }}>TÊN MÓN ĂN *</label>
            <input
              type="text"
              className="input"
              maxLength={120}
              value={name}
              onChange={(e) => setName(e.target.value)}
              placeholder="VD: Cá hồi áp chảo sốt cam"
              style={{ border: '2px solid var(--color-fg)', fontWeight: 600 }}
            />
          </div>

          <div>
            <label className="label" style={{ fontSize: 'var(--type-helper)', marginBottom: 4 }}>NHÓM MÓN</label>
            <CustomSelect
              className="select"
              value={category}
              onChange={(e) => setCategory(Number(e.target.value))}
              style={{ border: '2px solid var(--color-fg)', fontWeight: 700 }}
            >
              {DISH_CATEGORY_OPTIONS.map((opt) => (
                <option key={opt.value} value={opt.value}>
                  {opt.label}
                </option>
              ))}
            </CustomSelect>
          </div>

          <button
            type="button"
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

          <button type="submit" className="btn btn--primary" disabled={saving} style={{ justifyContent: 'center' }}>
            <Plus size={15} />
            {saving ? 'Đang lưu...' : editingId ? 'Lưu cập nhật' : 'Thêm vào thư viện'}
          </button>
        </form>

        {/* Danh sách món */}
        <div style={{ display: 'flex', flexDirection: 'column', gap: 12, minWidth: 0 }}>
          <div style={{ display: 'flex', gap: 8, flexWrap: 'wrap', alignItems: 'center' }}>
            <div style={{ position: 'relative', flex: '1 1 180px' }}>
              <Search size={15} style={{ position: 'absolute', left: 12, top: '50%', transform: 'translateY(-50%)', color: 'var(--text-secondary)' }} />
              <input
                type="text"
                className="input"
                placeholder="Tìm tên món..."
                value={search}
                onChange={(e) => setSearch(e.target.value)}
                style={{ paddingLeft: 36, border: '2px solid var(--color-fg)', fontWeight: 600 }}
              />
            </div>
            <CustomSelect
              className="select"
              value={filterCategory}
              onChange={(e) => setFilterCategory(e.target.value === 'ALL' ? 'ALL' : Number(e.target.value))}
              style={{ width: 'auto', border: '2px solid var(--color-fg)', fontWeight: 700 }}
            >
              <option value="ALL">Tất cả nhóm món</option>
              {DISH_CATEGORY_OPTIONS.map((opt) => (
                <option key={opt.value} value={opt.value}>
                  {opt.label}
                </option>
              ))}
            </CustomSelect>
            <button
              type="button"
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

          <div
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
              <div style={{ padding: 28, textAlign: 'center', color: 'var(--text-secondary)', fontWeight: 700 }}>Đang tải danh mục món ăn...</div>
            ) : filteredDishes.length === 0 ? (
              <div style={{ padding: 28, textAlign: 'center', color: 'var(--text-secondary)', fontWeight: 700 }}>Không có món ăn phù hợp.</div>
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
                      background: editingId === d.id ? '#EDE9FE' : '#FFFFFF',
                      opacity: d.isActive ? 1 : 0.65,
                    }}
                  >
                    <div style={{ minWidth: 0 }}>
                      <div style={{ display: 'flex', alignItems: 'center', gap: 8, flexWrap: 'wrap' }}>
                        <UtensilsCrossed size={14} color="var(--color-accent)" style={{ flexShrink: 0 }} />
                        <strong style={{ fontSize: 'var(--type-helper)', color: 'var(--text-primary)' }}>{d.name}</strong>
                        {!d.isActive && (
                          <span className="badge badge--pink" style={{ fontSize: 'var(--type-min)' }}>Ngưng dùng</span>
                        )}
                      </div>
                      <div style={{ display: 'flex', gap: 6, flexWrap: 'wrap', marginTop: 6, alignItems: 'center' }}>
                        <span
                          style={{
                            fontSize: 'var(--type-min)',
                            fontWeight: 700,
                            padding: '2px 8px',
                            borderRadius: 'var(--radius-full)',
                            background: '#F1F5F9',
                            border: '1.5px solid var(--color-fg)',
                            color: 'var(--text-primary)',
                          }}
                        >
                          {cat.label}
                        </span>
                      </div>
                    </div>

                    <div style={{ display: 'flex', gap: 8, flexShrink: 0 }}>
                      <button
                        type="button"
                        className="btn btn--secondary btn--sm"
                        onClick={() => startEdit(d)}
                        title="Sửa món"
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
