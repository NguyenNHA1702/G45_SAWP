import { SYSTEM_MESSAGES } from '../constants/messages';

const USERNAME_REGEX = /^[A-Za-z0-9._-]{3,50}$/;
const PERSON_NAME_REGEX = /^[\p{L}\s'\-.]+$/u;
const CONTAINS_LETTER_REGEX = /\p{L}/u;
const PHONE_REGEX = /^0[0-9]{9}$/;
const EMAIL_REGEX = /^[^\s@<>]+@[^\s@<>]+\.[^\s@<>]+$/;
const HTML_TAG_REGEX = /<[^>]*>/;

export function containsHtmlTags(value: string): boolean {
  return value.includes('<') || value.includes('>') || HTML_TAG_REGEX.test(value);
}

export function validateUsername(username: string): string | null {
  const trimmed = username.trim();
  if (!trimmed) return 'Vui lòng nhập tên đăng nhập.';
  if (/\s/.test(trimmed)) return 'Tên đăng nhập không được chứa khoảng trắng.';
  if (containsHtmlTags(trimmed) || !USERNAME_REGEX.test(trimmed)) {
    return "Tên đăng nhập chỉ được gồm chữ cái không dấu, chữ số và ký tự '.', '_', '-' (từ 3 đến 50 ký tự).";
  }
  return null;
}

/**
 * Person name, checked as typed (only leading/trailing spaces ignored), the same rule as the backend
 * (StudentValidationHelper.ValidateFullName): 2–100 characters, letters, spaces and ' - ., no repeated spaces.
 */
export function validatePersonFullName(fullName: string, label = 'Họ và tên'): string | null {
  const trimmed = fullName.trim();
  if (!trimmed) return `Vui lòng nhập ${label.toLowerCase()}.`;
  if (trimmed.length < 2 || trimmed.length > 100) return `Độ dài ${label.toLowerCase()} phải từ 2 đến 100 ký tự.`;
  if (containsHtmlTags(trimmed)) return `${label} không được chứa thẻ HTML.`;
  if (!PERSON_NAME_REGEX.test(trimmed) || !CONTAINS_LETTER_REGEX.test(trimmed)) {
    return `${label} chỉ được chứa chữ cái, khoảng trắng và dấu (' - .), không được chứa chữ số hoặc ký tự đặc biệt.`;
  }
  if (/\s{2,}|[^\S ]/.test(trimmed)) return `${label} không được chứa nhiều khoảng trắng liền nhau, dấu tab hoặc xuống dòng.`;
  return null;
}

export function validateEmailAddress(email: string, required = true): string | null {
  const trimmed = email.trim();
  if (!trimmed) return required ? 'Vui lòng nhập địa chỉ email.' : null;
  if (trimmed.length > 256 || containsHtmlTags(trimmed) || !EMAIL_REGEX.test(trimmed)) {
    return 'Email không hợp lệ.';
  }
  return null;
}

export function validatePhoneNumber(phone: string): string | null {
  const trimmed = phone.trim();
  if (!trimmed) return null;
  if (!PHONE_REGEX.test(trimmed)) {
    return 'Số điện thoại không hợp lệ (cần gồm 10 chữ số và bắt đầu bằng số 0).';
  }
  return null;
}

/** Student code as typed: upper-case letters, digits, '-' or '_', 3–30 characters (the backend rule). */
export const STUDENT_CODE_REGEX = /^HS[A-Z0-9_-]{1,28}$/;
export const STUDENT_CODE_RULE = "bắt đầu bằng 'HS', 3–30 ký tự, chỉ gồm chữ in hoa không dấu, chữ số, '-' hoặc '_', không khoảng trắng";

/**
 * Every error of the guardian fields of a form (the same checks as the backend), so they are shown together.
 * With `nameRequired` the name is always needed (link a new guardian, edit a contact); otherwise only when a contact
 * field is filled (the optional guardian of the create-student form).
 */
export function guardianFieldErrors(
  g: { fullName: string; phoneNumber: string; email: string },
  nameRequired = false,
): string[] {
  const errors: string[] = [];
  const name = g.fullName.trim();
  const phone = g.phoneNumber.trim();
  const email = g.email.trim();
  if (!name) {
    if (nameRequired) errors.push('Vui lòng nhập họ tên người giám hộ.');
    else if (phone || email) errors.push('Vui lòng nhập Họ tên phụ huynh khi cung cấp thông tin liên hệ (SĐT / Email).');
  } else {
    const nameErr = validatePersonFullName(name, 'Họ tên phụ huynh');
    if (nameErr) errors.push(nameErr);
  }
  if (phone && !PHONE_REGEX.test(phone)) errors.push(SYSTEM_MESSAGES.MSG122.content);
  if (email && (containsHtmlTags(email) || !EMAIL_REGEX.test(email))) errors.push(SYSTEM_MESSAGES.MSG123.content);
  return errors;
}

