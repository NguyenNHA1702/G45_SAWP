import { useEffect, useState } from 'react';
import type { FormEvent } from 'react';
import {
  User,
  Mail,
  Phone,
  MapPin,
  Briefcase,
  ShieldCheck,
  KeyRound,
  GraduationCap,
  CheckCircle2,
  Calendar,
  Sparkles,
  School,
  HeartHandshake,
  AlertCircle,
  RefreshCw,
} from 'lucide-react';
import toast from 'react-hot-toast';
import { profileApi } from '../../services/implementations/profileApi';
import { ChangePasswordModal } from '../../components/auth/ChangePasswordModal';
import { USER_KEY } from '../../services/apiClient';
import { SYSTEM_MESSAGES } from '../../constants/messages';
import { asApiError } from '../../utils/apiError';
import { formatRelationship } from '../../utils/formatters';
import { formatDDMMYYYY } from '../../utils/date';
import {
  containsHtmlTags,
  validatePersonFullName,
  validatePhoneNumber,
} from '../../utils/validation';
import type { UserProfile } from '../../types/profile.types';
import NameCaseHint from '../../components/common/NameCaseHint';
import FieldError from '../../components/common/FieldError';

/** The fields of the profile form that can have an error under them. */
interface ProfileFieldErrors {
  fullName?: string;
  phoneNumber?: string;
  address?: string;
  occupation?: string;
}

/** Element ids of the field errors, so each input can point to its error (aria-describedby). */
const FIELD_ERROR_IDS = {
  fullName: 'profile-fullname-error',
  phoneNumber: 'profile-phone-error',
  address: 'profile-address-error',
  occupation: 'profile-occupation-error',
};

/** The input ids, in the order of the form, to move the focus to the first field with an error. */
const FIELD_INPUT_IDS: Array<[keyof ProfileFieldErrors, string]> = [
  ['fullName', 'profile-fullname'],
  ['phoneNumber', 'profile-phone'],
  ['address', 'profile-address'],
  ['occupation', 'profile-occupation'],
];

/** Checks every field of the form and returns the error of each one that is wrong. */
function checkProfileFields(
  fullName: string,
  phoneNumber: string,
  address: string,
  occupation: string,
  isGuardian: boolean,
): ProfileFieldErrors {
  const errors: ProfileFieldErrors = {};
  const nameError = validatePersonFullName(fullName);
  if (nameError) errors.fullName = nameError;
  const phoneError = validatePhoneNumber(phoneNumber);
  if (phoneError) errors.phoneNumber = phoneError;
  if (!isGuardian) return errors;

  // OVR-15: a guardian record always has an address
  if (!address.trim()) {
    errors.address = 'Vui lòng nhập địa chỉ.';
  } else if (containsHtmlTags(address)) {
    errors.address = "Địa chỉ không được chứa thẻ HTML hoặc ký tự '<', '>'.";
  } else if (address.trim().length > 250) {
    errors.address = 'Địa chỉ không được vượt quá 250 ký tự.';
  }
  if (containsHtmlTags(occupation)) {
    errors.occupation = "Nghề nghiệp không được chứa thẻ HTML hoặc ký tự '<', '>'.";
  } else if (occupation.trim().length > 100) {
    errors.occupation = 'Nghề nghiệp không được vượt quá 100 ký tự.';
  }
  return errors;
}

export default function ProfilePage() {
  const [profile, setProfile] = useState<UserProfile | null>(null);
  const [loading, setLoading] = useState(true);
  const [saving, setSaving] = useState(false);
  const [passwordModalOpen, setPasswordModalOpen] = useState(false);

  // Editable form state
  const [fullName, setFullName] = useState('');
  const [phoneNumber, setPhoneNumber] = useState('');
  const [email, setEmail] = useState('');
  const [address, setAddress] = useState('');
  const [occupation, setOccupation] = useState('');
  // The check result of each field, shown under that field; empty when the field is fine
  const [fieldErrors, setFieldErrors] = useState<ProfileFieldErrors>({});

  const loadProfile = async () => {
    setLoading(true);
    try {
      const data = await profileApi.getProfile();
      setProfile(data);
      setFullName(data.fullName || '');
      setPhoneNumber(data.phoneNumber || '');
      setEmail(data.email || '');
      if (data.guardianProfile) {
        setAddress(data.guardianProfile.address || '');
        setOccupation(data.guardianProfile.occupation || '');
      }
    } catch (err) {
      toast.error(asApiError(err).message);
    } finally {
      setLoading(false);
    }
  };

  useEffect(() => {
    loadProfile();
  }, []);

  /** Removes a field's error once the user changes that field. */
  const clearFieldError = (field: keyof ProfileFieldErrors) => {
    setFieldErrors((current) => ({ ...current, [field]: undefined }));
  };

  const handleSubmit = async (e: FormEvent) => {
    e.preventDefault();
    const errors = checkProfileFields(fullName, phoneNumber, address, occupation, Boolean(profile?.guardianProfile));
    setFieldErrors(errors);
    for (const [field, inputId] of FIELD_INPUT_IDS) {
      if (errors[field]) {
        document.getElementById(inputId)?.focus();
        return;
      }
    }

    setSaving(true);
    try {
      const updated = await profileApi.updateProfile({
        fullName: fullName.trim(), // OVR-16: trimmed only, never collapsed
        // Sent as typed (trimmed): an empty phone or occupation box clears it; an empty address is refused above
        phoneNumber: phoneNumber.trim(),
        address: profile?.guardianProfile ? address.trim() : undefined,
        occupation: profile?.guardianProfile ? occupation.trim() : undefined,
      });

      setProfile(updated);
      setFullName(updated.fullName);
      setPhoneNumber(updated.phoneNumber || '');
      setEmail(updated.email || '');
      if (updated.guardianProfile) {
        setAddress(updated.guardianProfile.address || '');
        setOccupation(updated.guardianProfile.occupation || '');
      }

      // Sync sessionStorage (where authApi stores current tab session) so header/sidebar display updates immediately
      try {
        const storedUserJson = sessionStorage.getItem(USER_KEY) ?? localStorage.getItem(USER_KEY);
        if (storedUserJson) {
          const storedUser = JSON.parse(storedUserJson);
          storedUser.fullName = updated.fullName;
          storedUser.email = updated.email;
          sessionStorage.setItem(USER_KEY, JSON.stringify(storedUser));
          window.dispatchEvent(new CustomEvent('user-updated'));
          window.dispatchEvent(new Event('storage'));
        }
      } catch {
        // silent
      }

      toast.success(SYSTEM_MESSAGES.MSG47.content);
    } catch (err) {
      const apiErr = asApiError(err);
      toast.error(apiErr.errors?.[0] || apiErr.message);
    } finally {
      setSaving(false);
    }
  };

  if (loading) {
    return (
      <div className="container" style={{ padding: '48px 16px', textAlign: 'center' }}>
        <div style={{ display: 'inline-flex', alignItems: 'center', gap: 10, fontWeight: 600 }}>
          <RefreshCw className="animate-spin" size={20} color="var(--color-primary)" />
          <span>Đang tải thông tin hồ sơ cá nhân...</span>
        </div>
      </div>
    );
  }

  if (!profile) {
    return (
      <div className="container" style={{ padding: '48px 16px', textAlign: 'center' }}>
        <div className="banner banner--danger" style={{ maxWidth: 500, margin: '0 auto' }}>
          <AlertCircle size={20} />
          <span>Không thể tải hồ sơ. Vui lòng thử lại sau.</span>
        </div>
        <button
          type="button"
          className="btn btn--secondary btn--sm"
          style={{ marginTop: 16 }}
          onClick={loadProfile}
        >
          <RefreshCw size={14} /> Thử lại
        </button>
      </div>
    );
  }

  // Get initial letters for avatar
  const avatarText = profile.fullName
    ? profile.fullName
        .split(' ')
        .map((w) => w[0])
        .filter(Boolean)
        .slice(-2)
        .join('')
        .toUpperCase()
    : profile.email.substring(0, 2).toUpperCase();

  const formattedJoinDate = profile.createdAt
    ? formatDDMMYYYY(profile.createdAt)
    : 'N/A';

  return (
    <div className="container pop-in" style={{ paddingBottom: 60 }}>
      {/* Page Header */}
      <header className="page-header" style={{ marginBottom: 24 }}>
        <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'flex-start', flexWrap: 'wrap', gap: 16 }}>
          <div>
            <div style={{ display: 'flex', gap: 8, alignItems: 'center', marginBottom: 8 }}>
              <span className="badge badge--violet" style={{ border: '2px solid var(--color-fg)', padding: '5px 14px', borderRadius: 'var(--radius-full)', fontWeight: 800 }}>
                <Sparkles size={14} /> Tài khoản hệ thống SAWP
              </span>
            </div>
            <h1 style={{ margin: '4px 0 8px' }}>
              Hồ Sơ <span className="squiggle">Cá Nhân</span>
            </h1>
            <p style={{ color: 'var(--text-secondary)', margin: 0, fontSize: 'var(--type-body)' }}>
              Quản lý thông tin định danh, liên hệ cá nhân và vai trò công tác của bạn tại trường.
            </p>
          </div>
        </div>
      </header>

      {/* Responsive 2-column Grid */}
      <style>{`
        .profile-layout-grid {
          display: grid;
          grid-template-columns: minmax(360px, 440px) minmax(0, 1fr);
          gap: 24px;
          align-items: start;
        }
        @media (max-width: 992px) {
          .profile-layout-grid {
            grid-template-columns: 1fr;
          }
        }
      `}</style>

      <div className="profile-layout-grid">
        {/* Left Column: Account Identity Sticker & Personal Contact Form */}
        <div style={{ display: 'flex', flexDirection: 'column', gap: 24 }}>
          {/* Card: Account Sticker */}
          <div
            className="card"
            style={{
              textAlign: 'center',
              padding: '32px 24px',
              background: '#FFFDF5',
              border: '2px solid var(--color-fg)',
              boxShadow: '4px 4px 0 0 var(--color-fg)',
              borderRadius: 'var(--radius-lg)',
            }}
          >
            {/* Big Avatar Sticker */}
            <div
              style={{
                width: 88,
                height: 88,
                margin: '0 auto 16px',
                borderRadius: '50%',
                background: '#EDE9FE',
                border: '2.5px solid var(--color-fg)',
                boxShadow: '3px 3px 0 0 var(--color-fg)',
                display: 'grid',
                placeItems: 'center',
                fontSize: 'var(--type-display)',
                fontWeight: 900,
                color: 'var(--text-link)',
                fontFamily: 'var(--font-heading)',
              }}
            >
              {avatarText}
            </div>

            <h2 style={{ fontSize: 'var(--type-heading-1)', margin: '0 0 4px', fontFamily: 'var(--font-heading)', fontWeight: 800 }}>
              {profile.fullName}
            </h2>
            <div style={{ color: 'var(--text-secondary)', fontSize: 'var(--type-helper)', marginBottom: 14, fontWeight: 600 }}>
              {profile.email}
            </div>

            {/* Role Badges */}
            <div style={{ display: 'flex', flexWrap: 'wrap', justifyContent: 'center', gap: 8, marginBottom: 20 }}>
              {profile.roles.map((r) => (
                <span
                  key={r}
                  className={`badge ${
                    r === 'Admin'
                      ? 'badge--pink'
                      : r === 'Teacher'
                      ? 'badge--mint'
                      : r === 'Parent'
                      ? 'badge--amber'
                      : 'badge--violet'
                  }`}
                  style={{ border: '1.5px solid var(--color-fg)', fontWeight: 800, padding: '4px 12px' }}
                >
                  {r === 'Admin'
                    ? 'Quản trị viên'
                    : r === 'SchoolBoard'
                    ? 'Ban Giám Hiệu'
                    : r === 'OfficeStaff'
                    ? 'Cán bộ Giáo vụ'
                    : r === 'Teacher'
                    ? 'Giáo viên'
                    : r === 'ServiceStaff'
                    ? 'Nhân viên Bếp / Dịch vụ'
                    : r === 'Parent'
                    ? 'Phụ huynh'
                    : r}
                </span>
              ))}
            </div>

            {/* Account Metadata List */}
            <div
              style={{
                borderTop: '2px dashed var(--color-fg)',
                paddingTop: 16,
                marginTop: 8,
                textAlign: 'left',
                display: 'flex',
                flexDirection: 'column',
                gap: 12,
                fontSize: 'var(--type-helper)',
              }}
            >
              <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center' }}>
                <span style={{ color: 'var(--text-secondary)', fontWeight: 600 }}>Trạng thái tài khoản</span>
                <span
                  className="badge badge--mint"
                  style={{ border: '1px solid var(--color-fg)', fontWeight: 700 }}
                >
                  ● {profile.isActive ? 'Đang hoạt động' : 'Tạm khóa'}
                </span>
              </div>

              <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center' }}>
                <span style={{ color: 'var(--text-secondary)', fontWeight: 600 }}>Ngày tham gia</span>
                <span style={{ fontWeight: 800, color: 'var(--text-primary)' }}>{formattedJoinDate}</span>
              </div>
            </div>

            {/* Quick action: Change password */}
            <div style={{ marginTop: 24 }}>
              <button
                type="button"
                className="btn btn--secondary"
                style={{
                  width: '100%',
                  justifyContent: 'center',
                  borderRadius: 'var(--radius-full)',
                  border: '2px solid var(--color-fg)',
                  boxShadow: '2px 2px 0 0 var(--color-fg)',
                  fontWeight: 700,
                  padding: '10px 18px',
                }}
                onClick={() => setPasswordModalOpen(true)}
              >
                <KeyRound size={16} />
                <span>Đổi mật khẩu tài khoản</span>
              </button>
            </div>
          </div>

          {/* Card: Editable Contact Info (Đưa sang cột trái) */}
          <div
            className="card"
            style={{
              background: '#FFFFFF',
              border: '2px solid var(--color-fg)',
              boxShadow: '4px 4px 0 0 var(--color-fg)',
              borderRadius: 'var(--radius-lg)',
              padding: '24px',
            }}
          >
            <div style={{ display: 'flex', alignItems: 'center', gap: 12, marginBottom: 20 }}>
              <div
                style={{
                  width: 44,
                  height: 44,
                  borderRadius: '50%',
                  background: '#FEF3C7',
                  border: '2px solid var(--color-fg)',
                  boxShadow: '2px 2px 0 0 var(--color-fg)',
                  display: 'grid',
                  placeItems: 'center',
                  flexShrink: 0,
                }}
              >
                <User size={22} color="#B45309" strokeWidth={2.5} />
              </div>
              <div>
                <h3 style={{ margin: 0, fontFamily: 'var(--font-heading)', fontSize: 'var(--type-heading-2)' }}>
                  Thông tin cá nhân & Liên hệ
                </h3>
                <p style={{ margin: '2px 0 0', fontSize: 'var(--type-helper)', color: 'var(--text-secondary)' }}>
                  Cập nhật họ tên hiển thị và các kênh liên lạc của bạn
                </p>
              </div>
            </div>

            <form onSubmit={handleSubmit} style={{ display: 'flex', flexDirection: 'column', gap: 16 }}>
              {/* Họ và tên */}
              <div className="field">
                <label className="label" htmlFor="profile-fullname" style={{ fontSize: 'var(--type-helper)', fontWeight: 800, letterSpacing: '0.04em' }}>
                  HỌ VÀ TÊN <span style={{ color: 'var(--text-error)' }}>*</span>
                </label>
                <div>
                  <input
                    data-dev-fill="Nguyễn Thị Hương"
                    id="profile-fullname"
                    aria-invalid={fieldErrors.fullName ? true : undefined}
                    aria-describedby={fieldErrors.fullName ? FIELD_ERROR_IDS.fullName : undefined}
                    type="text"
                    className="input"
                    value={fullName}
                    onChange={(e) => { setFullName(e.target.value); clearFieldError('fullName'); }}
                    placeholder="Nhập họ và tên đầy đủ"
                    style={{
                      width: '100%',
                      boxSizing: 'border-box',
                      borderRadius: 'var(--radius-full)',
                      border: '2px solid var(--color-fg)',
                      padding: '9px 18px',
                      fontWeight: 700,
                    }}
                  />
                  <FieldError id={FIELD_ERROR_IDS.fullName} message={fieldErrors.fullName} />
                  <NameCaseHint value={fullName} onAccept={setFullName} />
                </div>
              </div>

              {/* Điện thoại */}
              <div className="field">
                <label className="label" htmlFor="profile-phone" style={{ fontSize: 'var(--type-helper)', fontWeight: 800, letterSpacing: '0.04em' }}>
                  <Phone size={13} style={{ display: 'inline', verticalAlign: '-2px', marginRight: 4 }} />
                  SỐ ĐIỆN THOẠI
                </label>
                <input
                  id="profile-phone"
                  aria-invalid={fieldErrors.phoneNumber ? true : undefined}
                  aria-describedby={fieldErrors.phoneNumber ? FIELD_ERROR_IDS.phoneNumber : undefined}
                  type="tel"
                  className="input"
                  value={phoneNumber}
                  onChange={(e) => { setPhoneNumber(e.target.value); clearFieldError('phoneNumber'); }}
                  placeholder="09xxxxxxxx"
                  style={{
                    width: '100%',
                    boxSizing: 'border-box',
                    borderRadius: 'var(--radius-full)',
                    border: '2px solid var(--color-fg)',
                    padding: '9px 18px',
                    fontWeight: 700,
                  }}
                />
                <FieldError id={FIELD_ERROR_IDS.phoneNumber} message={fieldErrors.phoneNumber} />
              </div>

              {/* Địa chỉ Email (BR-69: chỉ xem, do nhà trường thay đổi qua xác minh) */}
              <div className="field">
                <label className="label" htmlFor="profile-email" style={{ fontSize: 'var(--type-helper)', fontWeight: 800, letterSpacing: '0.04em' }}>
                  <Mail size={13} style={{ display: 'inline', verticalAlign: '-2px', marginRight: 4 }} />
                  EMAIL ĐĂNG NHẬP
                </label>
                <input
                  id="profile-email"
                  type="email"
                  className="input"
                  value={email}
                  readOnly
                  disabled
                  title="Không thể tự thay đổi email đăng nhập"
                  style={{
                    width: '100%',
                    boxSizing: 'border-box',
                    borderRadius: 'var(--radius-full)',
                    border: '2px solid var(--color-border)',
                    background: '#F1F5F9',
                    color: 'var(--text-secondary)',
                    padding: '9px 18px',
                    fontWeight: 700,
                    cursor: 'not-allowed',
                  }}
                />
                <small style={{ display: 'block', marginTop: 4, fontSize: 'var(--type-helper)', color: 'var(--text-secondary)' }}>
                  {profile.guardianProfile
                    ? 'Email đăng nhập không thể tự sửa. Vui lòng liên hệ Phòng Giáo vụ nếu cần yêu cầu đổi email.'
                    : 'Email đăng nhập không thể tự sửa. Vui lòng liên hệ Quản trị viên hệ thống để được hỗ trợ.'}
                </small>
              </div>

              {/* Nếu là Phụ huynh: thêm Địa chỉ và Nghề nghiệp */}
              {profile.guardianProfile && (
                <>
                  <div className="field">
                    <label className="label" htmlFor="profile-address" style={{ fontSize: 'var(--type-helper)', fontWeight: 800, letterSpacing: '0.04em' }}>
                      <MapPin size={13} style={{ display: 'inline', verticalAlign: '-2px', marginRight: 4 }} />
                      ĐỊA CHỈ LIÊN HỆ
                    </label>
                    <input
                      data-dev-fill="Số 12 ngõ 45 Trần Duy Hưng, phường Trung Hòa, quận Cầu Giấy, Hà Nội"
                      id="profile-address"
                      aria-invalid={fieldErrors.address ? true : undefined}
                      aria-describedby={fieldErrors.address ? FIELD_ERROR_IDS.address : undefined}
                      type="text"
                      className="input"
                      value={address}
                      onChange={(e) => { setAddress(e.target.value); clearFieldError('address'); }}
                      placeholder="Số nhà, đường, quận/huyện..."
                      maxLength={255}
                      style={{
                        width: '100%',
                        boxSizing: 'border-box',
                        borderRadius: 'var(--radius-full)',
                        border: '2px solid var(--color-fg)',
                        padding: '9px 18px',
                        fontWeight: 600,
                      }}
                    />
                    <FieldError id={FIELD_ERROR_IDS.address} message={fieldErrors.address} />
                  </div>

                  <div className="field">
                    <label className="label" htmlFor="profile-occupation" style={{ fontSize: 'var(--type-helper)', fontWeight: 800, letterSpacing: '0.04em' }}>
                      <Briefcase size={13} style={{ display: 'inline', verticalAlign: '-2px', marginRight: 4 }} />
                      NGHỀ NGHIỆP
                    </label>
                    <input
                      data-dev-fill="Nhân viên văn phòng"
                      id="profile-occupation"
                      aria-invalid={fieldErrors.occupation ? true : undefined}
                      aria-describedby={fieldErrors.occupation ? FIELD_ERROR_IDS.occupation : undefined}
                      type="text"
                      className="input"
                      value={occupation}
                      onChange={(e) => { setOccupation(e.target.value); clearFieldError('occupation'); }}
                      placeholder="Nghề nghiệp / Đơn vị công tác"
                      maxLength={255}
                      style={{
                        width: '100%',
                        boxSizing: 'border-box',
                        borderRadius: 'var(--radius-full)',
                        border: '2px solid var(--color-fg)',
                        padding: '9px 18px',
                        fontWeight: 600,
                      }}
                    />
                    <FieldError id={FIELD_ERROR_IDS.occupation} message={fieldErrors.occupation} />
                  </div>
                </>
              )}

              {/* Save Button */}
              <div style={{ display: 'flex', justifyContent: 'flex-end', marginTop: 8 }}>
                <button
                  type="submit"
                  className="btn btn--primary"
                  disabled={saving}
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
                  {saving ? (
                    <>
                      <RefreshCw className="animate-spin" size={16} />
                      <span>Đang lưu thay đổi...</span>
                    </>
                  ) : (
                    <>
                      <CheckCircle2 size={16} />
                      <span>Lưu thay đổi</span>
                    </>
                  )}
                </button>
              </div>
            </form>
          </div>
        </div>

        {/* Right Column: Institutional Records (Staff Profile & Guardian Records) */}
        <div style={{ display: 'flex', flexDirection: 'column', gap: 24, minWidth: 0 }}>
          {profile.staffProfile && (
            <div
              className="card"
              style={{
                background: '#FFFFFF',
                border: '2px solid var(--color-fg)',
                boxShadow: '4px 4px 0 0 var(--color-fg)',
                borderRadius: 'var(--radius-lg)',
                padding: '24px',
              }}
            >
              <div style={{ display: 'flex', alignItems: 'center', justifyContent: 'space-between', marginBottom: 18, flexWrap: 'wrap', gap: 12 }}>
                <div style={{ display: 'flex', alignItems: 'center', gap: 12 }}>
                  <div
                    style={{
                      width: 44,
                      height: 44,
                      borderRadius: '50%',
                      background: '#EDE9FE',
                      border: '2px solid var(--color-fg)',
                      boxShadow: '2px 2px 0 0 var(--color-fg)',
                      display: 'grid',
                      placeItems: 'center',
                      flexShrink: 0,
                    }}
                  >
                    <School size={22} color="var(--color-accent)" strokeWidth={2.5} />
                  </div>
                  <div>
                    <h3 style={{ margin: 0, fontFamily: 'var(--font-heading)', fontSize: 'var(--type-heading-2)' }}>
                      Hồ sơ công tác cán bộ
                    </h3>
                    <p style={{ margin: '2px 0 0', fontSize: 'var(--type-helper)', color: 'var(--text-secondary)' }}>
                      Thông tin chức danh, tổ bộ môn do Nhà trường quản lý
                    </p>
                  </div>
                </div>
                <span className="badge badge--violet" style={{ border: '1.5px solid var(--color-fg)', fontWeight: 700, padding: '4px 12px' }}>
                  <ShieldCheck size={13} style={{ marginRight: 4 }} /> Do nhà trường quản lý
                </span>
              </div>

              <div
                style={{
                  display: 'grid',
                  gridTemplateColumns: 'repeat(auto-fit, minmax(200px, 1fr))',
                  gap: 16,
                }}
              >
                <div
                  style={{
                    padding: '14px 18px',
                    background: '#FFFDF5',
                    border: '2px solid var(--color-fg)',
                    boxShadow: '2px 2px 0 0 var(--color-fg)',
                    borderRadius: 'var(--radius-md)',
                  }}
                >
                  <div style={{ fontSize: 'var(--type-helper)', color: 'var(--text-secondary)', fontWeight: 700, textTransform: 'uppercase', marginBottom: 4 }}>
                    Mã số cán bộ
                  </div>
                  <div style={{ fontWeight: 800, fontSize: 'var(--type-body)', fontFamily: 'var(--font-heading)', color: 'var(--text-link)' }}>
                    {profile.staffProfile.staffCode || 'Chưa cập nhật'}
                  </div>
                </div>

                <div
                  style={{
                    padding: '14px 18px',
                    background: '#ECFDF5',
                    border: '2px solid var(--color-fg)',
                    boxShadow: '2px 2px 0 0 var(--color-fg)',
                    borderRadius: 'var(--radius-md)',
                  }}
                >
                  <div style={{ fontSize: 'var(--type-helper)', color: 'var(--text-success)', fontWeight: 700, textTransform: 'uppercase', marginBottom: 4 }}>
                    Phòng ban / Tổ chuyên môn
                  </div>
                  <div style={{ fontWeight: 800, fontSize: 'var(--type-body)', color: 'var(--text-success)' }}>
                    {profile.staffProfile.department || 'Ban Giám Hiệu'}
                  </div>
                </div>

                <div
                  style={{
                    padding: '14px 18px',
                    background: '#FEF3C7',
                    border: '2px solid var(--color-fg)',
                    boxShadow: '2px 2px 0 0 var(--color-fg)',
                    borderRadius: 'var(--radius-md)',
                  }}
                >
                  <div style={{ fontSize: 'var(--type-helper)', color: 'var(--text-warning)', fontWeight: 700, textTransform: 'uppercase', marginBottom: 4 }}>
                    Vị trí / Chức vụ
                  </div>
                  <div style={{ fontWeight: 800, fontSize: 'var(--type-body)', color: 'var(--text-warning)' }}>
                    {profile.staffProfile.position || 'Cán bộ'}
                  </div>
                </div>

                <div
                  style={{
                    padding: '14px 18px',
                    background: '#EDE9FE',
                    border: '2px solid var(--color-fg)',
                    boxShadow: '2px 2px 0 0 var(--color-fg)',
                    borderRadius: 'var(--radius-md)',
                  }}
                >
                  <div style={{ fontSize: 'var(--type-helper)', color: 'var(--text-link)', fontWeight: 700, textTransform: 'uppercase', marginBottom: 4 }}>
                    Phân công Chủ nhiệm
                  </div>
                  <div style={{ fontWeight: 800, fontSize: 'var(--type-body)', color: 'var(--text-primary)', display: 'flex', alignItems: 'center', gap: 6 }}>
                    <GraduationCap size={16} color="var(--color-accent)" />
                    {profile.staffProfile.isHomeroomTeacher
                      ? `Lớp ${profile.staffProfile.homeroomClassName || 'Đang phân công'}`
                      : 'Không phụ trách GVCN'}
                  </div>
                </div>
              </div>
            </div>
          )}

          {/* Card 3: Guardian Profile (if Parent) */}
          {profile.guardianProfile && (
            <div
              className="card"
              style={{
                background: '#FFFFFF',
                border: '2px solid var(--color-fg)',
                boxShadow: '4px 4px 0 0 var(--color-fg)',
                borderRadius: 'var(--radius-lg)',
                padding: '24px',
              }}
            >
              <div style={{ display: 'flex', alignItems: 'center', justifyContent: 'space-between', marginBottom: 18, flexWrap: 'wrap', gap: 12 }}>
                <div style={{ display: 'flex', alignItems: 'center', gap: 12 }}>
                  <div
                    style={{
                      width: 44,
                      height: 44,
                      borderRadius: '50%',
                      background: '#D1FAE5',
                      border: '2px solid var(--color-fg)',
                      boxShadow: '2px 2px 0 0 var(--color-fg)',
                      display: 'grid',
                      placeItems: 'center',
                      flexShrink: 0,
                    }}
                  >
                    <HeartHandshake size={22} color="#059669" strokeWidth={2.5} />
                  </div>
                  <div>
                    <h3 style={{ margin: 0, fontFamily: 'var(--font-heading)', fontSize: 'var(--type-heading-2)' }}>
                      Hồ sơ phụ huynh & Giám hộ
                    </h3>
                    <p style={{ margin: '2px 0 0', fontSize: 'var(--type-helper)', color: 'var(--text-secondary)' }}>
                      Danh sách các con đang theo học
                    </p>
                  </div>
                </div>
              </div>

              {/* Children Table */}
              <div style={{ marginTop: 12 }}>
                <h4 style={{ fontSize: 'var(--type-helper)', marginBottom: 12, display: 'flex', alignItems: 'center', gap: 6, fontWeight: 800 }}>
                  <GraduationCap size={16} color="var(--color-accent)" /> Danh sách học sinh phụ trách ({profile.guardianProfile.children.length})
                </h4>

                {profile.guardianProfile.children.length === 0 ? (
                  <div className="banner banner--info" style={{ fontSize: 'var(--type-helper)', border: '2px solid var(--color-fg)', borderRadius: 'var(--radius-md)' }}>
                    Chưa có học sinh nào được liên kết với tài khoản này. Vui lòng liên hệ Phòng Giáo vụ của nhà trường để được liên kết hồ sơ của con.
                  </div>
                ) : (
                  // A region that scrolls sideways must take keyboard focus so it can be scrolled without a mouse (WCAG 2.1.1)
                  <div
                    tabIndex={0}
                    role="region"
                    aria-label="Danh sách học sinh phụ trách"
                    style={{ overflowX: 'auto', border: '2px solid var(--color-fg)', borderRadius: 'var(--radius-md)' }}
                  >
                    <table style={{ width: '100%', borderCollapse: 'collapse', fontSize: 'var(--type-helper)' }}>
                      <thead>
                        <tr style={{ borderBottom: '2px solid var(--color-fg)', background: '#F8FAFC' }}>
                          <th style={{ padding: '10px 12px', textAlign: 'left', fontWeight: 800 }}>Mã HS</th>
                          <th style={{ padding: '10px 12px', textAlign: 'left', fontWeight: 800 }}>Họ và tên con</th>
                          <th style={{ padding: '10px 12px', textAlign: 'left', fontWeight: 800 }}>Lớp học</th>
                          <th style={{ padding: '10px 12px', textAlign: 'left', fontWeight: 800 }}>Ngày sinh</th>
                          <th style={{ padding: '10px 12px', textAlign: 'left', fontWeight: 800 }}>Mối quan hệ</th>
                          <th style={{ padding: '10px 12px', textAlign: 'center', fontWeight: 800 }}>Liên hệ chính</th>
                        </tr>
                      </thead>
                      <tbody>
                        {profile.guardianProfile.children.map((child) => (
                          <tr
                            key={child.studentId}
                            style={{ borderBottom: '1px solid var(--color-border)', transition: 'background 0.15s' }}
                            onMouseEnter={(e) => (e.currentTarget.style.background = '#FFFDF5')}
                            onMouseLeave={(e) => (e.currentTarget.style.background = 'transparent')}
                          >
                            <td style={{ padding: '10px 12px' }}>
                              <span className="badge badge--violet" style={{ border: '1.5px solid var(--color-fg)', fontWeight: 800 }}>
                                {child.studentCode}
                              </span>
                            </td>
                            <td style={{ padding: '10px 12px', fontWeight: 700 }}>{child.fullName}</td>
                            <td style={{ padding: '10px 12px' }}>
                              {child.className ? (
                                <span className="badge badge--mint" style={{ border: '1px solid var(--color-fg)', fontWeight: 700 }}>
                                  Lớp {child.className}
                                </span>
                              ) : (
                                <span style={{ color: 'var(--text-secondary)' }}>Chưa xếp lớp</span>
                              )}
                            </td>
                            <td style={{ padding: '10px 12px', color: 'var(--text-secondary)' }}>
                              <Calendar size={13} style={{ display: 'inline', verticalAlign: '-2px', marginRight: 4 }} />
                              {formatDDMMYYYY(child.dateOfBirth)}
                            </td>
                            <td style={{ padding: '10px 12px', fontWeight: 600 }}>{formatRelationship(child.relationship)}</td>
                            <td style={{ padding: '10px 12px', textAlign: 'center' }}>
                              {child.isPrimaryContact ? (
                                <span className="badge badge--amber" style={{ fontSize: 'var(--type-helper)', border: '1px solid var(--color-fg)', fontWeight: 700 }}>
                                  ⭐ Người liên hệ chính
                                </span>
                              ) : (
                                <span style={{ color: 'var(--text-secondary)', fontSize: 'var(--type-helper)' }}>
                                  Phụ
                                </span>
                              )}
                            </td>
                          </tr>
                        ))}
                      </tbody>
                    </table>
                  </div>
                )}
              </div>
            </div>
          )}
        </div>
      </div>

      {/* Change Password Modal */}
      <ChangePasswordModal
        open={passwordModalOpen}
        onClose={() => setPasswordModalOpen(false)}
      />
    </div>
  );
}
