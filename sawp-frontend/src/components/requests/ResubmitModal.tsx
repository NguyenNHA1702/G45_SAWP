import { useState, useEffect } from 'react';
import { AlertCircle, Send, X } from 'lucide-react';
import toast from 'react-hot-toast';
import { GeometricModal } from '../common/GeometricModal';
import { administrativeRequestApi } from '../../services/implementations/administrativeRequestApi';
import { DirectFileUploader } from '../common/DirectFileUploader';
import type { AdministrativeRequestSummary } from '../../types/request.types';

interface ResubmitModalProps {
  open: boolean;
  onClose: () => void;
  request: AdministrativeRequestSummary | null;
  onSuccess: () => void;
}

export function ResubmitModal({ open, onClose, request, onSuccess }: ResubmitModalProps) {
  const [reason, setReason] = useState('');
  const [purpose, setPurpose] = useState('');
  const [numberOfCopies, setNumberOfCopies] = useState<number>(1);
  const [additionalNotes, setAdditionalNotes] = useState('');
  const [attachmentUrl, setAttachmentUrl] = useState('');
  const [loading, setLoading] = useState(false);
  const [formError, setFormError] = useState<string | null>(null);

  useEffect(() => {
    if (request) {
      setReason(request.classTransfer?.transferReason || '');
      setPurpose(request.documentRequest?.purpose || '');
      setNumberOfCopies(request.documentRequest?.numberOfCopies || 1);
      setAdditionalNotes('');
      setAttachmentUrl(request.attachmentUrl || '');
      setFormError(null);
    }
  }, [request]);

  if (!request) return null;

  const isClassTransfer = request.requestType === 'ClassTransfer';
  const isOtherRequest = request.requestType === 'Other';

  const handleSubmit = async (e: React.FormEvent) => {
    e.preventDefault();
    if (isClassTransfer && reason.trim().length < 5) {
      const msg = 'Vui lòng nhập lý do xin chuyển lớp cập nhật (tối thiểu 5 ký tự).';
      setFormError(msg);
      toast.error(msg);
      return;
    }
    if (!isClassTransfer && purpose.trim().length < 5) {
      const msg = isOtherRequest
        ? 'Vui lòng nhập nội dung đề xuất / kiến nghị cập nhật (tối thiểu 5 ký tự).'
        : 'Vui lòng nhập mục đích xin cấp giấy tờ cập nhật (tối thiểu 5 ký tự).';
      setFormError(msg);
      toast.error(msg);
      return;
    }
    setFormError(null);
    if (!isClassTransfer && !isOtherRequest && (numberOfCopies < 1 || numberOfCopies > 10)) {
      toast.error('Số lượng bản sao phải từ 1 đến 10 bản.');
      return;
    }

    try {
      setLoading(true);
      const res = await administrativeRequestApi.resubmitRequest(request.id, {
        transferReason: isClassTransfer ? reason.trim() : undefined,
        purpose: !isClassTransfer ? purpose.trim() : undefined,
        numberOfCopies: !isClassTransfer && !isOtherRequest ? numberOfCopies : undefined,
        additionalNotes: additionalNotes.trim() || undefined,
        attachmentUrl: attachmentUrl.trim() || undefined,
      });

      if (res.success) {
        toast.success('Đã nộp lại hồ sơ thành công! Giáo vụ sẽ kiểm tra lại.');
        onSuccess();
        onClose();
      } else {
        toast.error(res.message || 'Không thể nộp lại hồ sơ');
      }
    } catch {
      toast.error('Đã xảy ra lỗi khi gửi lại thông tin.');
    } finally {
      setLoading(false);
    }
  };

  return (
    <GeometricModal
      open={open}
      onClose={onClose}
      title="Bổ sung hồ sơ & Nộp lại"
      badgeText={request.requestNumber}
      badgeColor="amber"
      maxWidth="md"
    >
      <div style={{ display: 'flex', flexDirection: 'column', gap: 16 }}>
        {/* Yêu cầu từ Giáo vụ */}
        <div
          style={{
            backgroundColor: '#FFFBEB',
            border: '1.5px solid #F59E0B',
            borderRadius: 12,
            padding: '12px 16px',
            display: 'flex',
            alignItems: 'flex-start',
            gap: 12,
          }}
        >
          <AlertCircle size={22} color="#D97706" style={{ flexShrink: 0, marginTop: 2 }} />
          <div>
            <div style={{ fontWeight: 700, color: 'var(--text-warning)', fontSize: 'var(--type-helper)', marginBottom: 4 }}>
              YÊU CẦU BỔ SUNG TỪ GIÁO VỤ:
            </div>
            <div style={{ color: 'var(--text-warning)', fontSize: 'var(--type-helper)', lineHeight: 1.5 }}>
              {request.amendmentNotes || 'Vui lòng kiểm tra lại thông tin và bổ sung tài liệu minh chứng cần thiết.'}
            </div>
          </div>
        </div>

        <form noValidate onSubmit={handleSubmit} style={{ display: 'flex', flexDirection: 'column', gap: 16 }}>
          {isClassTransfer ? (
            <div>
              <label style={{ display: 'block', fontWeight: 700, fontSize: 'var(--type-helper)', marginBottom: 6 }}>
                Lý do xin chuyển lớp (Cập nhật hoặc giải trình thêm): <span style={{ color: 'var(--text-error)' }}>*</span>
              </label>
              <textarea
                data-dev-fill="Gia đình chuyển nơi ở sang quận khác, xin chuyển lớp để con được đưa đón cùng anh trai học cùng khối"
                className="input"
                style={{ width: '100%', minHeight: 90, borderRadius: 10, padding: '10px 12px', borderColor: formError ? 'var(--text-error)' : undefined }}
                value={reason}
                onChange={(e) => {
                  setReason(e.target.value);
                  if (formError) setFormError(null);
                }}
                placeholder="Nhập lý do chuyển lớp chi tiết theo hướng dẫn của giáo vụ..."
                required
              />
              {formError && (
                <div role="alert" style={{ marginTop: 6, fontSize: 'var(--type-helper)', fontWeight: 600, color: 'var(--text-error)' }}>
                  {formError}
                </div>
              )}
            </div>
          ) : isOtherRequest ? (
            <div>
              <label style={{ display: 'block', fontWeight: 700, fontSize: 'var(--type-helper)', marginBottom: 6 }}>
                Nội dung đề xuất / kiến nghị (Cập nhật rõ ràng): <span style={{ color: 'var(--text-error)' }}>*</span>
              </label>
              <textarea
                data-dev-fill="Gia đình đề nghị nhà trường cho phép đón con muộn 30 phút vào thứ Năm hằng tuần do lịch làm việc của bố mẹ"
                className="input"
                style={{ width: '100%', minHeight: 90, borderRadius: 10, padding: '10px 12px', borderColor: formError ? 'var(--text-error)' : undefined }}
                value={purpose}
                onChange={(e) => {
                  setPurpose(e.target.value);
                  if (formError) setFormError(null);
                }}
                placeholder="Cập nhật nội dung đơn đề xuất / kiến nghị theo hướng dẫn của giáo vụ..."
                required
              />
              {formError && (
                <div role="alert" style={{ marginTop: 6, fontSize: 'var(--type-helper)', fontWeight: 600, color: 'var(--text-error)' }}>
                  {formError}
                </div>
              )}
            </div>
          ) : (
            <>
              <div>
                <label style={{ display: 'block', fontWeight: 700, fontSize: 'var(--type-helper)', marginBottom: 6 }}>
                  Mục đích xin cấp giấy tờ (Cập nhật rõ ràng): <span style={{ color: 'var(--text-error)' }}>*</span>
                </label>
                <textarea
                  data-dev-fill="Nộp cho cơ quan của phụ huynh để bổ sung hồ sơ xin trợ cấp phúc lợi"
                  className="input"
                  style={{ width: '100%', minHeight: 80, borderRadius: 10, padding: '10px 12px', borderColor: formError ? 'var(--text-error)' : undefined }}
                  value={purpose}
                  onChange={(e) => {
                    setPurpose(e.target.value);
                    if (formError) setFormError(null);
                  }}
                  placeholder="Ghi rõ nộp cơ quan nào, lý do xin cấp..."
                  required
                />
                {formError && (
                  <div role="alert" style={{ marginTop: 6, fontSize: 'var(--type-helper)', fontWeight: 600, color: 'var(--text-error)' }}>
                    {formError}
                  </div>
                )}
              </div>

              <div>
                <label style={{ display: 'block', fontWeight: 700, fontSize: 'var(--type-helper)', marginBottom: 6 }}>
                  Số bản cần cấp (1 - 10 bản): <span style={{ color: 'var(--text-error)' }}>*</span>
                </label>
                <input
                  type="number"
                  min={1}
                  max={10}
                  className="input"
                  style={{ width: 140, borderRadius: 10, padding: '8px 12px' }}
                  value={numberOfCopies}
                  onChange={(e) => setNumberOfCopies(Number(e.target.value))}
                  required
                />
              </div>
            </>
          )}

          <div>
            <label style={{ display: 'block', fontWeight: 700, fontSize: 'var(--type-helper)', marginBottom: 6 }}>
              Ý kiến / Ghi chú giải trình bổ sung (tùy chọn):
            </label>
            <input
              data-dev-fill="Gia đình đã bổ sung thông tin theo hướng dẫn của phòng Giáo vụ"
              type="text"
              className="input"
              style={{ width: '100%', borderRadius: 10, padding: '8px 12px' }}
              value={additionalNotes}
              onChange={(e) => setAdditionalNotes(e.target.value)}
              placeholder="Gửi lời nhắn hoặc ghi chú thêm cho Giáo vụ..."
            />
          </div>

          <DirectFileUploader
            value={attachmentUrl}
            onChange={setAttachmentUrl}
            label="Tệp đính kèm bổ sung (PDF, JPG, PNG):"
            hint="Chấp nhận tệp PDF, JPG, PNG tối đa 10MB."
          />

          <div style={{ display: 'flex', justifyContent: 'flex-end', gap: 10, marginTop: 8 }}>
            <button
              type="button"
              className="btn btn--outline"
              onClick={onClose}
              disabled={loading}
              style={{ display: 'inline-flex', alignItems: 'center', gap: 6 }}
            >
              <X size={16} /> Đóng
            </button>
            <button
              type="submit"
              className="btn btn--primary"
              disabled={loading}
              style={{ display: 'inline-flex', alignItems: 'center', gap: 6 }}
            >
              <Send size={16} /> {loading ? 'Đang gửi...' : 'Xác nhận & Nộp lại'}
            </button>
          </div>
        </form>
      </div>
    </GeometricModal>
  );
}
