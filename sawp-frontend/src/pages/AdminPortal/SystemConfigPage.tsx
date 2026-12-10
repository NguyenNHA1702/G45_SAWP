import { Settings } from 'lucide-react';
import { PermissionsMatrixTab } from '../../components/admin/AdminMetadataTabs';

/**
 * System Configuration (System Administrator): the role permissions (UC-54). The school calendar belongs to Office
 * Staff (UC-20, OVR-19) and the lunch cutoff to Service Staff (UC-32, OVR-58); reference data and notification templates
 * are removed (OVR-29).
 */
export default function SystemConfigPage() {
  return (
    <div style={{ display: 'flex', flexDirection: 'column', gap: 20 }}>
      <div className="card" style={{ minWidth: 0 }}>
        <span className="badge badge--amber" style={{ marginBottom: 8 }}>
          <Settings size={13} /> Cấu hình hệ thống
        </span>
        <h1 style={{ margin: '4px 0 4px' }}>Phân quyền chi tiết theo vai trò</h1>
        <p style={{ margin: 0, color: 'var(--text-secondary)', fontSize: 'var(--type-helper)' }}>
          Quản trị phân quyền của các vai trò trong hệ thống.
        </p>
      </div>
      <PermissionsMatrixTab />
    </div>
  );
}
