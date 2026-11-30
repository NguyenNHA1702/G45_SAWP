import axios from 'axios';
import type { ApiResponse } from '../types/common.types';
import { SYSTEM_MESSAGES, getSystemMessage } from '../constants/messages';

export class ApiError extends Error {
  code: string | null;
  errors: string[];

  constructor(message: string, code: string | null, errors: string[] = []) {
    super(message);
    this.name = 'ApiError';
    this.code = code;
    this.errors = errors;
  }
}

export const stripSpecCodes = (text?: string | null): string => {
  if (!text) return '';
  const hadLeadingTheo = /^\s*theo\s+(?:quy định\s+)?BR-\d+/i.test(text);
  const cleaned = text
    .replace(/\s*\((?:theo\s+)?(?:UC|BR|WFL|OVR|GAP|SRS|TC_)[-_\s]?\d[^)]*\)/gi, '')
    .replace(/\bTheo quy định\s+BR-\d+\s*,?\s*/gi, '')
    .replace(/\bTheo\s+BR-\d+\s*,\s*/gi, '')
    .replace(/\s+([.,;!?])/g, '$1')
    .replace(/\s{2,}/g, ' ')
    .trim();
  if (hadLeadingTheo && cleaned.length > 0) {
    return cleaned.charAt(0).toUpperCase() + cleaned.slice(1);
  }
  return cleaned;
};

const fromResponse = (r: ApiResponse<unknown>): ApiError => {
  const dictionary = r.code ? getSystemMessage(r.code)?.content : undefined;
  const rawMessage = r.message || dictionary || SYSTEM_MESSAGES.MSG50.content;
  const cleanedErrors = (r.errors ?? []).map((err) => stripSpecCodes(err)).filter(Boolean);
  return new ApiError(stripSpecCodes(rawMessage), r.code, cleanedErrors);
};

export const asApiError = (e: unknown): ApiError => {
  if (e instanceof ApiError) return e;
  if (axios.isAxiosError<ApiResponse<unknown>>(e) && e.response?.data && typeof e.response.data === 'object') {
    return fromResponse(e.response.data);
  }
  return new ApiError(SYSTEM_MESSAGES.MSG50.content, 'MSG50');
};

export const unwrap = async <T>(p: Promise<{ data: ApiResponse<T> }>): Promise<ApiResponse<T>> => {
  try {
    const res = await p;
    if (!res.data.success) throw fromResponse(res.data);
    return res.data;
  } catch (e) {
    throw asApiError(e);
  }
};

export const unwrapData = async <T>(p: Promise<{ data: ApiResponse<T> }>): Promise<T> => {
  const r = await unwrap(p);
  return r.data as T;
};
