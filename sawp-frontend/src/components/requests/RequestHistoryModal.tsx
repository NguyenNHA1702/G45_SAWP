import React, { useEffect, useState } from 'react';
import { Clock, CheckCircle2, AlertCircle, FileText } from 'lucide-react';
import { GeometricModal } from '../common/GeometricModal';
import { administrativeRequestApi } from '../../services/implementations/administrativeRequestApi';
import { formatDDMMYYYYHHMM } from '../../utils/date';
import type { RequestHistoryItem } from '../../types/request.types';

interface RequestHistoryModalProps {
  isOpen: boolean;
  onClose: () => void;
  requestId: number;
  requestNumber: string;
}

export const RequestHistoryModal: React.FC<RequestHistoryModalProps> = ({
  isOpen,
  onClose,
  requestId,
  requestNumber,
}) => {
  const [history, setHistory] = useState<RequestHistoryItem[]>([]);
  const [loading, setLoading] = useState(false);

  useEffect(() => {
    if (!isOpen || !requestId) return;
    let isMounted = true;
    setLoading(true);

    administrativeRequestApi.getRequestHistory(requestId)
      .then((res) => {
        if (isMounted && res.success && Array.isArray(res.data)) {
          setHistory(res.data);
        }
      })
      .catch(() => {
        if (isMounted) setHistory([]);
      })
      .finally(() => {
        if (isMounted) setLoading(false);
      });

    return () => {
      isMounted = false;
    };
  }, [isOpen, requestId]);

  if (!isOpen) return null;

  return (
    <GeometricModal
      open={isOpen}
      onClose={onClose}
      title="Lịch sử tiến trình xử lý"
      badgeText={requestNumber}
      badgeColor="violet"
      maxWidth="md"
    >
      <div style={{ display: 'flex', flexDirection: 'column', gap: 16 }}>
        <div>
          {loading ? (
            <div style={{ textAlign: 'center', padding: '40px 0', color: 'var(--text-secondary)' }}>
              <Clock size={32} className="animate-spin" style={{ margin: '0 auto 12px' }} />
              <p style={{ margin: 0 }}>Đang tải lịch sử tiến trình...</p>
            </div>
          ) : history.length === 0 ? (
            <div style={{ textAlign: 'center', padding: '40px 0', color: 'var(--text-secondary)' }}>
              <FileText size={36} style={{ margin: '0 auto 12px', opacity: 0.5 }} />
              <p style={{ margin: 0 }}>Chưa có bản ghi lịch sử cho đơn này.</p>
            </div>
          ) : (
            <div style={{ display: 'flex', flexDirection: 'column', gap: 16, position: 'relative' }}>
              <div
                style={{
                  position: 'absolute',
                  left: 19,
                  top: 14,
                  bottom: 14,
                  width: 2,
                  backgroundColor: '#E2E8F0',
                  zIndex: 0,
                }}
              />
              {history.map((item, index) => {
                const isFinal = index === history.length - 1;
                const isRejected = item.status === 'Rejected' || item.status === 'Cancelled';
                const isCompleted = item.status === 'Completed' || item.status === 'Approved';
                const isReturned = item.status === 'ReturnedToStaff' || item.status === 'NeedMoreInfo';

                let dotColor = '#4F46E5';
                let dotBg = '#EEF2FF';
                if (isRejected) {
                  dotColor = '#EF4444';
                  dotBg = '#FEE2E2';
                } else if (isReturned) {
                  dotColor = '#EA580C';
                  dotBg = '#FFF7ED';
                } else if (isCompleted) {
                  dotColor = '#10B981';
                  dotBg = '#D1FAE5';
                }

                return (
                  <div
                    key={index}
                    style={{
                      display: 'flex',
                      alignItems: 'flex-start',
                      gap: 14,
                      position: 'relative',
                      zIndex: 1,
                    }}
                  >
                    <div
                      style={{
                        width: 38,
                        height: 38,
                        borderRadius: '50%',
                        backgroundColor: dotBg,
                        border: `1.5px solid ${dotColor}`,
                        display: 'flex',
                        alignItems: 'center',
                        justifyContent: 'center',
                        color: dotColor,
                        flexShrink: 0,
                        boxShadow: 'var(--shadow-soft)',
                      }}
                    >
                      {isCompleted ? (
                        <CheckCircle2 size={20} />
                      ) : isRejected || isReturned ? (
                        <AlertCircle size={20} />
                      ) : (
                        <Clock size={18} />
                      )}
                    </div>
                    <div
                      style={{
                        flex: 1,
                        backgroundColor: isFinal ? '#F8FAFC' : '#FFFFFF',
                        border: 'var(--border-subtle)',
                        borderRadius: 12,
                        padding: '12px 14px',
                        boxShadow: isFinal ? 'var(--shadow-soft)' : 'none',
                      }}
                    >
                      <div
                        style={{
                          display: 'flex',
                          alignItems: 'center',
                          justifyContent: 'space-between',
                          marginBottom: 4,
                          flexWrap: 'wrap',
                          gap: 6,
                        }}
                      >
                        <strong style={{ fontSize: 'var(--type-helper)', color: 'var(--text-primary)' }}>{item.action}</strong>
                        <span style={{ fontSize: 'var(--type-helper)', color: 'var(--text-secondary)', fontWeight: 600 }}>
                          {formatDDMMYYYYHHMM(item.timestamp)}
                        </span>
                      </div>
                      <p
                        style={{
                          margin: 0,
                          fontSize: 'var(--type-helper)',
                          color: 'var(--text-secondary)',
                          lineHeight: 1.5,
                          whiteSpace: 'pre-wrap',
                        }}
                      >
                        {item.description}
                      </p>
                      {item.performedBy && (
                        <div
                          style={{
                            marginTop: 6,
                            fontSize: 'var(--type-helper)',
                            color: 'var(--text-secondary)',
                            display: 'flex',
                            alignItems: 'center',
                            gap: 4,
                          }}
                        >
                          <span>Thực hiện:</span>
                          <strong style={{ color: 'var(--text-secondary)' }}>{item.performedBy}</strong>
                          {item.performedByRole && (
                            <span
                              style={{
                                marginLeft: 4,
                                backgroundColor: '#EEF2FF',
                                color: 'var(--text-link)',
                                borderRadius: 999,
                                padding: '1px 8px',
                                fontSize: 'var(--type-helper)',
                                fontWeight: 700,
                              }}
                            >
                              {item.performedByRole}
                            </span>
                          )}
                        </div>
                      )}
                    </div>
                  </div>
                );
              })}
            </div>
          )}
        </div>

        {/* Footer */}
        <div style={{ display: 'flex', justifyContent: 'flex-end', marginTop: 4 }}>
          <button type="button" className="btn btn--outline" onClick={onClose}>
            Đóng
          </button>
        </div>
      </div>
    </GeometricModal>
  );
};
