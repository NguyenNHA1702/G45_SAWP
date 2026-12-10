import { useCallback, useEffect, useState } from 'react';
import { Save, ShieldCheck } from 'lucide-react';
import toast from 'react-hot-toast';
import { adminApi } from '../../services/implementations/adminApi';
import { asApiError } from '../../utils/apiError';
import type { RolePermissionMatrixDto } from '../../types/admin.types';
import { CustomSelect } from '../common/CustomSelect';

export function PermissionsMatrixTab() {
  const [matrix, setMatrix] = useState<RolePermissionMatrixDto | null>(null);
  const [selectedRoleId, setSelectedRoleId] = useState<number>(0);
  const [grantedCodes, setGrantedCodes] = useState<string[]>([]);
  const [loading, setLoading] = useState(true);
  const [saving, setSaving] = useState(false);

  const loadMatrix = useCallback(async () => {
    setLoading(true);
    try {
      const res = await adminApi.getPermissionsMatrix();
      if (res.success && res.data) {
        setMatrix(res.data);
        const firstRole = res.data.roles[0];
        if (firstRole) {
          setSelectedRoleId((prev) => (prev && res.data!.roles.some((r) => r.roleId === prev) ? prev : firstRole.roleId));
        }
      }
    } catch {
      toast.error('Không thể tải ma trận phân quyền.');
    } finally {
      setLoading(false);
    }
  }, []);

  useEffect(() => {
    loadMatrix();
  }, [loadMatrix]);

  useEffect(() => {
    if (!matrix || !selectedRoleId) return;
    const role = matrix.roles.find((r) => r.roleId === selectedRoleId);
    setGrantedCodes(role ? [...role.grantedPermissionCodes] : []);
  }, [matrix, selectedRoleId]);

  const toggleCode = (code: string) => {
    setGrantedCodes((prev) => (prev.includes(code) ? prev.filter((c) => c !== code) : [...prev, code]));
  };

  const handleSave = async () => {
    if (!selectedRoleId) return;
    try {
      setSaving(true);
      const res = await adminApi.updateRolePermissions(selectedRoleId, grantedCodes);
      if (res.success) {
        toast.success(res.message || 'Đã cập nhật quyền cho vai trò.');
        await loadMatrix();
      } else {
        toast.error(res.errors?.[0] || res.message || 'Cập nhật phân quyền thất bại.');
      }
    } catch (err) {
      const apiErr = asApiError(err);
      toast.error(apiErr.errors?.[0] || apiErr.message || 'Cập nhật phân quyền thất bại.');
    } finally {
      setSaving(false);
    }
  };

  if (loading || !matrix) {
    return <div className="card" style={{ padding: 24, textAlign: 'center' }}>Đang tải ma trận phân quyền...</div>;
  }

  return (
    <div className="card" style={{ display: 'flex', flexDirection: 'column', gap: 16 }}>
      <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', flexWrap: 'wrap', gap: 12 }}>
        <div>
          <h3 style={{ margin: 0, display: 'flex', alignItems: 'center', gap: 8 }}>
            <ShieldCheck size={18} color="var(--color-accent)" /> Cấu hình Phân quyền theo Vai trò
          </h3>
          <p style={{ margin: '4px 0 0', fontSize: 'var(--type-helper)', color: 'var(--text-secondary)' }}>
            Chọn vai trò và bật/tắt các quyền thao tác chi tiết trong hệ thống.
          </p>
        </div>
        <div style={{ display: 'flex', gap: 8, alignItems: 'center' }}>
          <CustomSelect className="input" value={selectedRoleId} onChange={(e) => setSelectedRoleId(Number(e.target.value))}>
            {matrix.roles.map((r) => (
              <option key={r.roleId} value={r.roleId}>
                {r.roleName} ({r.grantedPermissionCodes.length} quyền)
              </option>
            ))}
          </CustomSelect>
          <button type="button" className="btn btn--primary btn--sm" disabled={saving} onClick={handleSave}>
            <Save size={15} /> {saving ? 'Đang lưu...' : 'Lưu phân quyền'}
          </button>
        </div>
      </div>

      <div style={{ display: 'grid', gridTemplateColumns: 'repeat(auto-fill, minmax(260px, 1fr))', gap: 10 }}>
        {matrix.permissions.map((perm) => {
          const checked = grantedCodes.includes(perm.code);
          return (
            <label
              key={perm.id}
              style={{
                display: 'flex',
                alignItems: 'flex-start',
                gap: 10,
                padding: '10px 12px',
                borderRadius: 10,
                border: checked ? '2px solid var(--color-accent)' : '1.5px solid var(--color-border)',
                background: checked ? '#F5F3FF' : '#FFFFFF',
                cursor: 'pointer',
              }}
            >
              <input type="checkbox" checked={checked} onChange={() => toggleCode(perm.code)} style={{ marginTop: 3 }} />
              <div>
                <div style={{ fontWeight: 700, fontSize: 'var(--type-helper)' }}>{perm.name}</div>
                <div style={{ fontSize: 'var(--type-helper)', color: 'var(--text-secondary)' }}>
                  <code>{perm.module}</code> • <code>{perm.code}</code>
                </div>
                {perm.description && <div style={{ fontSize: 'var(--type-helper)', color: 'var(--text-secondary)', marginTop: 2 }}>{perm.description}</div>}
              </div>
            </label>
          );
        })}
      </div>
    </div>
  );
}
