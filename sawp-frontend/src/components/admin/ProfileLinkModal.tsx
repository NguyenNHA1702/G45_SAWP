import { useEffect, useState } from 'react';
import { Link2, X } from 'lucide-react';
import toast from 'react-hot-toast';
import { adminApi } from '../../services/implementations/adminApi';
import type { AdminUserDto, AdminUserProfileLinkInfoDto } from '../../types/admin.types';

interface ProfileLinkModalProps {
  user: AdminUserDto | null;
  onClose: () => void;
}

/**
 * [Hồ sơ] in User Account Management, read only (OVR-61): the guardian record or staff profile an account is linked to.
 * The link is made when the account is created (UC-53, UC-67) and never changes; a wrong Parent account is disabled and
 * created again from the right guardian record.
 */
export function ProfileLinkModal({ user, onClose }: ProfileLinkModalProps) {
  const [info, setInfo] = useState<AdminUserProfileLinkInfoDto | null>(null);
  const [loading, setLoading] = useState(false);

  useEffect(() => {
    if (!user) {
      setInfo(null);
      return;
    }
    let cancelled = false;
    setLoading(true);
    adminApi
      .getUserProfileLinks(user.id)
      .then((res) => {
        if (!cancelled && res.success && res.data) {
          setInfo(res.data);
        }
      })
      .catch(() => {
        toast.error('Không thể tải thông tin hồ sơ liên kết.');
      })
      .finally(() => {
        if (!cancelled) {
          setLoading(false);
        }
      });
    return () => {
      cancelled = true;
    };
  }, [user]);

  if (!user) return null;

  const hasNoLink = info !== null && !info.linkedStaffLabel && !info.linkedGuardianLabel;

  return (
    <div style={{ position: 'fixed', inset: 0, background: 'rgba(15, 23, 42, 0.55)', display: 'grid', placeItems: 'center', zIndex: 1000, padding: 16 }}>
      <div role="dialog" aria-labelledby="profile-link-title" className="card" style={{ width: '100%', maxWidth: 480, display: 'flex', flexDirection: 'column', gap: 14 }}>
        <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center' }}>
          <h3 id="profile-link-title" style={{ margin: 0, display: 'flex', alignItems: 'center', gap: 8 }}>
            <Link2 size={18} /> Hồ sơ liên kết
          </h3>
          <button type="button" className="btn btn--secondary btn--sm" aria-label="Đóng" onClick={onClose}>
            <X size={15} />
          </button>
        </div>

        <div style={{ fontSize: 'var(--type-helper)', background: 'var(--color-muted)', padding: '10px 12px', borderRadius: 10, wordBreak: 'break-word' }}>
          <div>
            <strong>Tài khoản:</strong> {user.fullName} (<code>{user.email}</code>)
          </div>
          {loading && <div style={{ marginTop: 4 }}>Đang tải...</div>}
          {info?.linkedStaffLabel && (
            <div style={{ marginTop: 4 }}>Hồ sơ nhân sự: <strong>{info.linkedStaffLabel}</strong></div>
          )}
          {info?.linkedGuardianLabel && (
            <div style={{ marginTop: 4 }}>Hồ sơ người giám hộ: <strong>{info.linkedGuardianLabel}</strong></div>
          )}
          {hasNoLink && <div style={{ marginTop: 4 }}>Tài khoản chưa liên kết hồ sơ nào.</div>}
        </div>

        <p style={{ margin: 0, fontSize: 'var(--type-helper)', color: 'var(--text-secondary)' }}>
          Tài khoản được liên kết với hồ sơ khi tạo và không đổi liên kết sau đó. Nếu liên kết sai, hãy vô hiệu hóa tài khoản
          và tạo lại từ đúng hồ sơ.
        </p>

        <div style={{ display: 'flex', justifyContent: 'flex-end' }}>
          <button type="button" className="btn btn--secondary btn--sm" onClick={onClose}>
            Đóng
          </button>
        </div>
      </div>
    </div>
  );
}
