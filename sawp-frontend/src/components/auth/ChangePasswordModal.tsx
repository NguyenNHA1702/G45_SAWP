import { useState } from 'react';
import type { FormEvent } from 'react';
import toast from 'react-hot-toast';
import { KeyRound, Lock, ShieldCheck } from 'lucide-react';
import { authApi } from '../../services/implementations/authApi';
import { asApiError } from '../../utils/apiError';
import { SYSTEM_MESSAGES } from '../../constants/messages';
import { GeometricModal } from '../common/GeometricModal';
import { PasswordInput } from '../common/PasswordInput';

interface Props {
  open: boolean;
  onClose: () => void;
}

export function ChangePasswordModal({ open, onClose }: Props) {
  const [currentPassword, setCurrentPassword] = useState('');
  const [newPassword, setNewPassword] = useState('');
  const [confirmPassword, setConfirmPassword] = useState('');
  const [loading, setLoading] = useState(false);

  // Password rules validation (BR-02: 4 required character groups + different from current)
  const hasMinLength = newPassword.length >= 8;
  const hasUpper = /[A-Z]/.test(newPassword);
  const hasLower = /[a-z]/.test(newPassword);
  const hasDigit = /[0-9]/.test(newPassword);
  const hasSpecial = /[!@#$%^&*()_+\-=\[\]{};':"\\|,.<>/?]/.test(newPassword);
  const isDifferentFromCurrent = !currentPassword || newPassword !== currentPassword;
  const isMatch = confirmPassword.length > 0 && newPassword === confirmPassword;

  const handleResetAndClose = () => {
    setCurrentPassword('');
    setNewPassword('');
    setConfirmPassword('');
    onClose();
  };

  const handleSubmit = async (e: FormEvent) => {
    e.preventDefault();

    if (!currentPassword || !newPassword || !confirmPassword) {
      toast.error(SYSTEM_MESSAGES.MSG01.content);
      return;
    }

    if (newPassword.length < 8) {
      toast.error('Mật khẩu mới phải có tối thiểu 8 ký tự.');
      return;
    }

    if (newPassword === currentPassword) {
      toast.error(SYSTEM_MESSAGES.MSG89.content);
      return;
    }

    // BR-02: Yêu cầu chữ hoa, chữ thường, số, ký tự đặc biệt & khớp xác nhận
    if (!hasUpper || !hasLower || !hasDigit || !hasSpecial || newPassword !== confirmPassword) {
      toast.error(SYSTEM_MESSAGES.MSG04.content);
      return;
    }

    setLoading(true);
    try {
      const res = await authApi.changePassword({ currentPassword, newPassword, confirmPassword });
      toast.success(res.message || SYSTEM_MESSAGES.MSG46.content);
      handleResetAndClose();
    } catch (err) {
      const apiErr = asApiError(err);
      toast.error(apiErr.message);
    } finally {
      setLoading(false);
    }
  };

  return (
    <GeometricModal
      open={open}
      onClose={handleResetAndClose}
      title="Đổi mật khẩu tài khoản"
      subtitle="Cập nhật mật khẩu định kỳ để bảo vệ tài khoản công tác và dữ liệu học sinh"
      badgeText="Bảo mật tài khoản"
      badgeColor="violet"
      icon={<KeyRound size={22} color="var(--color-fg)" />}
      iconBg="var(--color-tertiary)"
      maxWidth="md"
    >
      {/* Policy Tip Box */}
      <div
        style={{
          display: 'flex',
          alignItems: 'flex-start',
          gap: 12,
          padding: '12px 16px',
          background: '#FFFDF5',
          border: '2px solid var(--color-fg)',
          boxShadow: '2px 2px 0 0 var(--color-fg)',
          borderRadius: 'var(--radius-md)',
          marginBottom: 18,
          fontSize: 'var(--type-helper)',
          lineHeight: 1.5,
        }}
      >
        <ShieldCheck size={18} color="var(--color-accent)" style={{ flexShrink: 0, marginTop: 2 }} />
        <div>
          <strong style={{ color: 'var(--text-primary)' }}>Yêu cầu độ mạnh mật khẩu (bắt buộc):</strong>{' '}
          Tối thiểu 8 ký tự, bắt buộc gồm chữ in hoa, chữ thường, chữ số, ký tự đặc biệt và phải khác mật khẩu hiện tại.
        </div>
      </div>

      <form onSubmit={handleSubmit} noValidate style={{ display: 'flex', flexDirection: 'column', gap: 16 }}>
        {/* 1. Mật khẩu hiện tại */}
        <div className="field" style={{ display: 'flex', flexDirection: 'column', gap: 6 }}>
          <label className="label" htmlFor="cur-pass" style={{ fontSize: 'var(--type-helper)', fontWeight: 800, letterSpacing: '0.04em' }}>
            MẬT KHẨU HIỆN TẠI <span style={{ color: 'var(--text-error)' }}>*</span>
          </label>
          <PasswordInput
            id="cur-pass"
            className="input"
            value={currentPassword}
            onChange={(e) => setCurrentPassword(e.target.value)}
            disabled={loading}
            placeholder="Nhập mật khẩu bạn đang sử dụng"
            style={{
              width: '100%',
              boxSizing: 'border-box',
              borderRadius: 'var(--radius-full)',
              border: '2px solid var(--color-fg)',
              padding: '10px 46px 10px 18px',
              fontWeight: 600,
              fontSize: 'var(--type-helper)',
            }}
            required
          />
        </div>

        {/* 2. Mật khẩu mới */}
        <div className="field" style={{ display: 'flex', flexDirection: 'column', gap: 6 }}>
          <label className="label" htmlFor="new-pass" style={{ fontSize: 'var(--type-helper)', fontWeight: 800, letterSpacing: '0.04em' }}>
            MẬT KHẨU MỚI <span style={{ color: 'var(--text-error)' }}>*</span>
          </label>
          <PasswordInput
            id="new-pass"
            className="input"
            value={newPassword}
            onChange={(e) => setNewPassword(e.target.value)}
            disabled={loading}
            placeholder="Tối thiểu 8 ký tự, gồm chữ hoa, thường, số, ký tự đặc biệt"
            style={{
              width: '100%',
              boxSizing: 'border-box',
              borderRadius: 'var(--radius-full)',
              border: '2px solid var(--color-fg)',
              padding: '10px 46px 10px 18px',
              fontWeight: 600,
              fontSize: 'var(--type-helper)',
            }}
            required
          />

          {/* Validation Chips */}
          {newPassword.length > 0 && (
            <div style={{ display: 'flex', gap: 6, flexWrap: 'wrap', marginTop: 4 }}>
              <span className={`badge ${hasMinLength ? 'badge--mint' : 'badge--muted'}`} style={{ fontSize: 'var(--type-helper)', padding: '2px 8px', border: hasMinLength ? '1px solid #059669' : '1px solid var(--color-border)' }}>
                {hasMinLength ? '✓' : '○'} ≥ 8 ký tự
              </span>
              <span className={`badge ${hasUpper ? 'badge--mint' : 'badge--muted'}`} style={{ fontSize: 'var(--type-helper)', padding: '2px 8px', border: hasUpper ? '1px solid #059669' : '1px solid var(--color-border)' }}>
                {hasUpper ? '✓' : '○'} Chữ hoa (A–Z)
              </span>
              <span className={`badge ${hasLower ? 'badge--mint' : 'badge--muted'}`} style={{ fontSize: 'var(--type-helper)', padding: '2px 8px', border: hasLower ? '1px solid #059669' : '1px solid var(--color-border)' }}>
                {hasLower ? '✓' : '○'} Chữ thường (a–z)
              </span>
              <span className={`badge ${hasDigit ? 'badge--mint' : 'badge--muted'}`} style={{ fontSize: 'var(--type-helper)', padding: '2px 8px', border: hasDigit ? '1px solid #059669' : '1px solid var(--color-border)' }}>
                {hasDigit ? '✓' : '○'} Chữ số (0–9)
              </span>
              <span className={`badge ${hasSpecial ? 'badge--mint' : 'badge--muted'}`} style={{ fontSize: 'var(--type-helper)', padding: '2px 8px', border: hasSpecial ? '1px solid #059669' : '1px solid var(--color-border)' }}>
                {hasSpecial ? '✓' : '○'} Ký tự đặc biệt
              </span>
              {currentPassword.length > 0 && (
                <span className={`badge ${isDifferentFromCurrent ? 'badge--mint' : 'badge--pink'}`} style={{ fontSize: 'var(--type-helper)', padding: '2px 8px', border: '1px solid var(--color-border)' }}>
                  {isDifferentFromCurrent ? '✓' : '✕'} Khác mật khẩu cũ
                </span>
              )}
            </div>
          )}
        </div>

        {/* 3. Xác nhận mật khẩu mới */}
        <div className="field" style={{ display: 'flex', flexDirection: 'column', gap: 6 }}>
          <label className="label" htmlFor="cfm-pass" style={{ fontSize: 'var(--type-helper)', fontWeight: 800, letterSpacing: '0.04em' }}>
            XÁC NHẬN MẬT KHẨU MỚI <span style={{ color: 'var(--text-error)' }}>*</span>
          </label>
          <PasswordInput
            id="cfm-pass"
            className="input"
            value={confirmPassword}
            onChange={(e) => setConfirmPassword(e.target.value)}
            disabled={loading}
            placeholder="Nhập lại chính xác mật khẩu mới"
            style={{
              width: '100%',
              boxSizing: 'border-box',
              borderRadius: 'var(--radius-full)',
              border: '2px solid var(--color-fg)',
              padding: '10px 46px 10px 18px',
              fontWeight: 600,
              fontSize: 'var(--type-helper)',
            }}
            required
          />

          {confirmPassword.length > 0 && (
            <div style={{ marginTop: 2 }}>
              {isMatch ? (
                <span className="badge badge--mint" style={{ fontSize: 'var(--type-helper)', padding: '2px 8px', border: '1px solid #059669' }}>
                  ✓ Mật khẩu xác nhận trùng khớp
                </span>
              ) : (
                <span className="badge badge--pink" style={{ fontSize: 'var(--type-helper)', padding: '2px 8px', border: '1px solid #E11D48' }}>
                  ✕ Mật khẩu xác nhận chưa khớp
                </span>
              )}
            </div>
          )}
        </div>

        {/* Buttons: the row wraps on a narrow phone, so neither button is cut off */}
        <div style={{ display: 'flex', flexWrap: 'wrap', justifyContent: 'flex-end', gap: 12, marginTop: 12, paddingTop: 14, borderTop: '1.5px dashed var(--color-border)' }}>
          <button
            type="button"
            className="btn btn--secondary"
            onClick={handleResetAndClose}
            disabled={loading}
            style={{
              borderRadius: 'var(--radius-full)',
              border: '2px solid var(--color-fg)',
              boxShadow: '2px 2px 0 0 var(--color-fg)',
              fontWeight: 700,
              padding: '10px 22px',
            }}
          >
            Hủy bỏ
          </button>
          <button
            type="submit"
            className="btn btn--primary"
            disabled={loading}
            style={{
              borderRadius: 'var(--radius-full)',
              border: '2px solid var(--color-fg)',
              boxShadow: '4px 4px 0 0 var(--color-fg)',
              fontWeight: 800,
              padding: '10px 24px',
              background: 'var(--color-accent)',
              color: 'var(--text-inverse)',
              display: 'inline-flex',
              alignItems: 'center',
              gap: 8,
            }}
          >
            {loading ? (
              <span>Đang lưu...</span>
            ) : (
              <>
                <Lock size={16} />
                <span>Cập nhật mật khẩu</span>
              </>
            )}
          </button>
        </div>
      </form>
    </GeometricModal>
  );
}
