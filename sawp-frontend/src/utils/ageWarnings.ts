// OVR-23 (BR-79): a student's age is never a reason to refuse a record. When an age is outside the standard (the
// standard primary-school ages, or the standard age of a class's grade), the API saves nothing and answers with the
// warning instead: its code is MSG98, MSG99 or MSG324 and its errors list hold the warning texts. The screen shows
// the texts, Office Staff tick that they checked the school's records, and the screen sends the save again with the
// acknowledgement. The age itself is computed only by the API, so every screen shows the same text.

import type { ApiResponse } from '../types/common.types';

/** The codes of the three age warnings (SRS section 4.2). */
export const AGE_WARNING_CODES = ['MSG98', 'MSG99', 'MSG324'];

/** The tick box text for one student (student forms). */
export const AGE_WARNING_ACKNOWLEDGEMENT_ONE = 'Tôi đã kiểm tra hồ sơ của trường về độ tuổi của học sinh này.';

/** The tick box text for several warnings (class assignment and the imports). */
export function ageWarningAcknowledgementMany(count: number): string {
  return `Tôi đã kiểm tra ${count} cảnh báo về độ tuổi với hồ sơ của trường.`;
}

/**
 * The warning texts of an answer that is an unacknowledged age warning, or an empty list when the answer is
 * something else (a success or a real error).
 */
export function ageWarningTextsOf(response: Partial<ApiResponse<unknown>> | undefined | null): string[] {
  if (!response || response.success) {
    return [];
  }
  const code = response.code ?? '';
  if (!AGE_WARNING_CODES.includes(code)) {
    return [];
  }
  const texts: string[] = [];
  for (const text of response.errors ?? []) {
    if (text) {
      texts.push(text);
    }
  }
  if (texts.length === 0 && response.message) {
    texts.push(response.message);
  }
  return texts;
}
