import axios from 'axios';
import { stripSpecCodes } from '../utils/apiError';

const sanitizeEnvelope = (payload: unknown) => {
  if (!payload || typeof payload !== 'object' || Array.isArray(payload) || payload instanceof Blob) return;
  const obj = payload as Record<string, unknown>;
  if (typeof obj.message === 'string') {
    obj.message = stripSpecCodes(obj.message);
  }
  if (Array.isArray(obj.errors)) {
    obj.errors = obj.errors.map((e) => (typeof e === 'string' ? stripSpecCodes(e) : e));
  }
};

export const TOKEN_KEY = 'sawp_token';
export const USER_KEY = 'sawp_user';

export const getAuthToken = (): string | null => {
  return sessionStorage.getItem(TOKEN_KEY) || localStorage.getItem(TOKEN_KEY);
};

export const getAuthUser = (): string | null => {
  return sessionStorage.getItem(USER_KEY) || localStorage.getItem(USER_KEY);
};

export const clearAuthSession = () => {
  sessionStorage.removeItem(TOKEN_KEY);
  sessionStorage.removeItem(USER_KEY);
  localStorage.removeItem(TOKEN_KEY);
  localStorage.removeItem(USER_KEY);
};

export const apiClient = axios.create({
  baseURL: import.meta.env.VITE_API_URL ?? '/api',
  timeout: 60000,
  headers: { 'Content-Type': 'application/json' },
});

apiClient.interceptors.request.use((config) => {
  const token = getAuthToken();
  if (token) {
    config.headers.Authorization = `Bearer ${token}`;
  }
  return config;
});

apiClient.interceptors.response.use(
  (res) => {
    sanitizeEnvelope(res.data);
    return res;
  },
  (error) => {
    if (axios.isAxiosError(error)) {
      sanitizeEnvelope(error.response?.data);
    }
    if (axios.isAxiosError(error) && error.response?.status === 401) {
      clearAuthSession();
      if (!window.location.pathname.startsWith('/login')) {
        window.location.href = '/login?expired=1';
      }
    }
    // UC-60 A1: the temporary password must be changed before anything else
    if (
      axios.isAxiosError(error) &&
      error.response?.status === 403 &&
      error.response.headers?.['x-password-change-required'] === 'true' &&
      window.location.pathname !== '/change-password'
    ) {
      window.location.href = '/change-password';
    }
    return Promise.reject(error);
  },
);
