import React, { useEffect, useState } from 'react';
import { ArrowLeft, Download, ExternalLink, FileText, Loader2, X } from 'lucide-react';
import { leaveRequestApi } from '../../services/implementations/leaveRequestApi';

interface AttachmentPreviewModalProps {
  url: string | null;
  title?: string;
  onClose: () => void;
}

export const AttachmentPreviewModal: React.FC<AttachmentPreviewModalProps> = ({
  url,
  title,
  onClose,
}) => {
  const [objectUrl, setObjectUrl] = useState<string | null>(null);
  const [mimeType, setMimeType] = useState<string>('');
  const [fileName, setFileName] = useState<string>('minh-chung');
  const [loading, setLoading] = useState(false);
  const [error, setError] = useState<string | null>(null);

  useEffect(() => {
    if (!url) return;

    let active = true;
    let createdUrl: string | null = null;

    setLoading(true);
    setError(null);
    setObjectUrl(null);
    setMimeType('');

    leaveRequestApi
      .fetchAttachmentBlob(url)
      .then(({ blob, fileName: resolvedName }) => {
        if (!active) return;
        createdUrl = URL.createObjectURL(blob);
        setObjectUrl(createdUrl);
        setMimeType(blob.type || '');
        setFileName(resolvedName);
      })
      .catch(() => {
        if (!active) return;
        setError('Không thể tải tệp minh chứng. Vui lòng thử lại hoặc kiểm tra quyền truy cập.');
      })
      .finally(() => {
        if (active) setLoading(false);
      });

    return () => {
      active = false;
      if (createdUrl) URL.revokeObjectURL(createdUrl);
    };
  }, [url]);

  useEffect(() => {
    if (!url) return;
    const handleKeyDown = (e: KeyboardEvent) => {
      if (e.key === 'Escape') onClose();
    };
    window.addEventListener('keydown', handleKeyDown);
    return () => window.removeEventListener('keydown', handleKeyDown);
  }, [url, onClose]);

  if (!url) return null;

  const isImage =
    mimeType.startsWith('image/') ||
    /\.(png|jpe?g|gif|webp)$/i.test(fileName);
  const isPdf =
    mimeType === 'application/pdf' || /\.pdf$/i.test(fileName);

  const handleDownload = () => {
    if (!objectUrl) return;
    const a = document.createElement('a');
    a.href = objectUrl;
    a.download = fileName;
    document.body.appendChild(a);
    a.click();
    document.body.removeChild(a);
  };

  return (
    <div
      role="dialog"
      aria-modal="true"
      aria-label={title || 'Xem tệp minh chứng'}
      onClick={onClose}
      style={{
        position: 'fixed',
        inset: 0,
        zIndex: 1200,
        background: 'rgba(15, 23, 42, 0.65)',
        display: 'flex',
        alignItems: 'center',
        justifyContent: 'center',
        padding: 16,
      }}
    >
      <div
        onClick={(e) => e.stopPropagation()}
        style={{
          width: 'min(920px, 96vw)',
          maxHeight: '92vh',
          background: '#fff',
          borderRadius: 16,
          border: '2px solid var(--color-border, #1e293b)',
          boxShadow: '0 20px 50px rgba(0, 0, 0, 0.25)',
          display: 'flex',
          flexDirection: 'column',
          overflow: 'hidden',
        }}
      >
        {/* Header */}
        <div
          style={{
            display: 'flex',
            alignItems: 'center',
            justifyContent: 'space-between',
            gap: 12,
            padding: '12px 16px',
            borderBottom: '1px solid #e2e8f0',
            background: '#f8fafc',
          }}
        >
          <div style={{ display: 'flex', alignItems: 'center', gap: 10, minWidth: 0 }}>
            <button
              type="button"
              onClick={onClose}
              className="btn btn--secondary btn--sm"
              style={{ display: 'inline-flex', alignItems: 'center', gap: 6, flexShrink: 0 }}
            >
              <ArrowLeft size={14} />
              <span>Quay lại</span>
            </button>
            <span
              title={title || fileName}
              style={{
                fontWeight: 700,
                fontSize: 'var(--type-body)',
                color: 'var(--text-primary)',
                overflow: 'hidden',
                textOverflow: 'ellipsis',
                whiteSpace: 'nowrap',
              }}
            >
              {title || fileName}
            </span>
          </div>

          <div style={{ display: 'flex', alignItems: 'center', gap: 8, flexShrink: 0 }}>
            {objectUrl && (
              <>
                <button
                  type="button"
                  onClick={handleDownload}
                  className="btn btn--secondary btn--sm"
                  style={{ display: 'inline-flex', alignItems: 'center', gap: 6 }}
                >
                  <Download size={14} />
                  <span>Tải xuống</span>
                </button>
                <a
                  href={objectUrl}
                  target="_blank"
                  rel="noopener noreferrer"
                  className="btn btn--secondary btn--sm"
                  style={{ display: 'inline-flex', alignItems: 'center', gap: 6, textDecoration: 'none' }}
                >
                  <ExternalLink size={14} />
                  <span>Tab mới</span>
                </a>
              </>
            )}
            <button
              type="button"
              onClick={onClose}
              aria-label="Đóng"
              style={{
                width: 34,
                height: 34,
                borderRadius: 10,
                border: '1.5px solid #cbd5e1',
                background: '#fff',
                color: 'var(--text-primary)',
                display: 'inline-flex',
                alignItems: 'center',
                justifyContent: 'center',
                cursor: 'pointer',
              }}
            >
              <X size={18} />
            </button>
          </div>
        </div>

        {/* Body */}
        <div
          style={{
            flex: 1,
            minHeight: 320,
            maxHeight: '76vh',
            overflow: 'auto',
            background: '#f1f5f9',
            display: 'flex',
            alignItems: 'center',
            justifyContent: 'center',
            padding: 16,
          }}
        >
          {loading && (
            <div style={{ display: 'flex', flexDirection: 'column', alignItems: 'center', gap: 10, color: 'var(--text-secondary)' }}>
              <Loader2 size={28} className="spin" />
              <span>Đang tải tệp minh chứng...</span>
            </div>
          )}

          {!loading && error && (
            <div style={{ textAlign: 'center', color: 'var(--text-error)', maxWidth: 420 }}>
              <p style={{ margin: '0 0 12px', fontWeight: 600 }}>{error}</p>
              <button type="button" onClick={onClose} className="btn btn--secondary btn--sm">
                Quay lại
              </button>
            </div>
          )}

          {!loading && !error && objectUrl && isImage && (
            <img
              src={objectUrl}
              alt={title || fileName}
              style={{
                maxWidth: '100%',
                maxHeight: '72vh',
                objectFit: 'contain',
                borderRadius: 8,
                boxShadow: '0 4px 16px rgba(0,0,0,0.12)',
                background: '#fff',
              }}
            />
          )}

          {!loading && !error && objectUrl && !isImage && isPdf && (
            <iframe
              src={objectUrl}
              title={title || fileName}
              style={{
                width: '100%',
                height: '72vh',
                border: 'none',
                borderRadius: 8,
                background: '#fff',
              }}
            />
          )}

          {!loading && !error && objectUrl && !isImage && !isPdf && (
            <div style={{ textAlign: 'center', color: 'var(--text-primary)', display: 'flex', flexDirection: 'column', alignItems: 'center', gap: 12 }}>
              <FileText size={40} />
              <div>Không hỗ trợ xem trực tiếp định dạng tệp này.</div>
              <button type="button" onClick={handleDownload} className="btn btn--primary btn--sm">
                <Download size={14} /> Tải tệp xuống
              </button>
            </div>
          )}
        </div>
      </div>
    </div>
  );
};
