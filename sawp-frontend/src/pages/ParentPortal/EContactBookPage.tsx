import { useEffect, useState } from 'react';
import { useNavigate, useSearchParams } from 'react-router';
import {
  ArrowRight,
  Award,
  Bell,
  CalendarCheck2,
  CheckCircle2,
  Clock,
  MessageCircle,
  Newspaper,
  Pin,
  RefreshCw,
  Send,
  Sparkles,
  Trash2,
  User,
  UtensilsCrossed,
} from 'lucide-react';
import toast from 'react-hot-toast';
import { useParentChild } from '../../contexts/ParentChildContext';
import { contactBookApi } from '../../services/implementations/contactBookApi';
import { attendanceApi } from '../../services/implementations/attendanceApi';
import { lunchApi } from '../../services/implementations/lunchApi';
import { notificationApi } from '../../services/implementations/notificationApi';
import { PostAttachmentsRenderer } from '../../components/contactBook/PostAttachmentsRenderer';
import '../../components/contactBook/ContactBook.css';
import {
  getPostCategoryLabel,
  POST_CATEGORY_OPTIONS,
  type ClassPostDto,
  type StudentEvaluationDto,
} from '../../types/contactBook.types';
import type { AttendanceDay } from '../../types/attendance.types';
import type { DishSummary, MealType, StudentLunchDay } from '../../types/lunch.types';
import type { AppNotification } from '../../types/notification.types';
import { LUNCH_CUTOFF_LABEL } from '../../constants/lunch';
import { getSystemMessage } from '../../constants/messages';
import { asApiError } from '../../utils/apiError';
import { formatDDMMYYYY, formatViFullDateTime, formatViTime, todayIso } from '../../utils/date';

type TabKey = 'feed' | 'evaluation' | 'overview';

export default function EContactBookPage() {
  const { activeChild, loading: childLoading } = useParentChild();
  const navigate = useNavigate();
  const [searchParams] = useSearchParams();
  const [activeTab, setActiveTab] = useState<TabKey>('feed');

  // Thông báo kỳ đăng ký suất ăn bán trú (25–28 cuối tháng) từ chuông thông báo
  const queryLunchMonth = searchParams.get('lunchRegistrationMonth');
  const [lunchWindowNotice, setLunchWindowNotice] = useState<AppNotification | null>(null);

  useEffect(() => {
    let cancelled = false;
    notificationApi
      .getPaged(1, 15)
      .then((res) => {
        if (cancelled) return;
        const found = (res.items || []).find(
          (n) => typeof n.linkUrl === 'string' && n.linkUrl.includes('lunchRegistrationMonth=')
        );
        if (found) setLunchWindowNotice(found);
      })
      .catch(() => {
        // silent
      });
    return () => {
      cancelled = true;
    };
  }, [queryLunchMonth]);

  const resolvedLunchMonth = (() => {
    if (queryLunchMonth && /^\d{4}-\d{2}$/.test(queryLunchMonth)) return queryLunchMonth;
    const match = lunchWindowNotice?.linkUrl?.match(/lunchRegistrationMonth=(\d{4}-\d{2})/);
    if (match) return match[1];
    return null;
  })();

  const formattedLunchMonthLabel = resolvedLunchMonth
    ? `${resolvedLunchMonth.slice(5, 7)}/${resolvedLunchMonth.slice(0, 4)}`
    : null;

  // Tab 1: Class Feed
  const [posts, setPosts] = useState<ClassPostDto[]>([]);
  const [postsLoading, setPostsLoading] = useState(false);
  const [categoryFilter, setCategoryFilter] = useState<string>('ALL');
  const [pinnedCollapsed, setPinnedCollapsed] = useState(false);
  const [commentInputs, setCommentInputs] = useState<Record<number, string>>({});
  const [submittingComment, setSubmittingComment] = useState<number | null>(null);

  // Tab 2: Evaluations
  const [evaluations, setEvaluations] = useState<StudentEvaluationDto[]>([]);
  const [evalLoading, setEvalLoading] = useState(false);
  const [parentFeedbackInputs, setParentFeedbackInputs] = useState<Record<number, string>>({});
  const [acknowledgingId, setAcknowledgingId] = useState<number | null>(null);

  // Tab 3: Daily overview
  const [todayAttendance, setTodayAttendance] = useState<AttendanceDay | null>(null);
  const [overviewLoading, setOverviewLoading] = useState(false);
  const [todayLunch, setTodayLunch] = useState<StudentLunchDay | null>(null);
  const [lunchLoading, setLunchLoading] = useState(false);

  // Load feed when child or class changes
  useEffect(() => {
    if (activeChild?.currentClassId) {
      loadFeed(activeChild.currentClassId);
    } else {
      setPosts([]);
    }

    if (activeChild?.studentId) {
      loadEvaluations(activeChild.studentId);
      loadTodayAttendance(activeChild.studentId);
      loadTodayLunch(activeChild.studentId);
    } else {
      setEvaluations([]);
      setTodayAttendance(null);
      setTodayLunch(null);
    }
  }, [activeChild?.studentId, activeChild?.currentClassId]);

  const loadFeed = async (classId: number, silent = false) => {
    if (!silent) setPostsLoading(true);
    try {
      const res = await contactBookApi.getClassPosts(classId);
      if (res.success && res.data) {
        setPosts(res.data);
      }
    } catch {
      // silent
    } finally {
      if (!silent) setPostsLoading(false);
    }
  };

  const loadEvaluations = async (studentId: number) => {
    setEvalLoading(true);
    try {
      const res = await contactBookApi.getStudentEvaluations(studentId);
      if (res.success && res.data) {
        setEvaluations(res.data);
      }
    } catch {
      // silent
    } finally {
      setEvalLoading(false);
    }
  };

  const loadTodayAttendance = async (studentId: number) => {
    setOverviewLoading(true);
    try {
      const todayStr = todayIso();
      const res = await attendanceApi.getStudentHistory(studentId, todayStr, todayStr);
      if (res && res.days && res.days.length > 0) {
        setTodayAttendance(res.days[0]);
      } else {
        setTodayAttendance(null);
      }
    } catch {
      // silent
    } finally {
      setOverviewLoading(false);
    }
  };

  const loadTodayLunch = async (studentId: number) => {
    setLunchLoading(true);
    try {
      const todayStr = todayIso();
      const monthStr = todayStr.slice(0, 7);
      const schedule = await lunchApi.getStudentSchedule(studentId, monthStr);
      const found = (schedule.days || []).find((d) => d.date.slice(0, 10) === todayStr) ?? null;
      setTodayLunch(found);
    } catch {
      setTodayLunch(null);
    } finally {
      setLunchLoading(false);
    }
  };

  // Reactions
  const handleToggleReaction = async (postId: number, reactionType = 'Heart') => {
    try {
      const res = await contactBookApi.toggleReaction(postId, reactionType);
      if (!res.success) {
        toast.error(res.errors?.[0] || res.message || 'Không thể thực hiện thao tác.');
        return;
      }
      setPosts((prev) =>
        prev.map((p) => {
          if (p.id !== postId) return p;
          const isSame = p.userHasReacted && (p.userReactionType?.toLowerCase() === reactionType.toLowerCase() || (!p.userReactionType && reactionType === 'Heart'));
          if (isSame) {
            return { ...p, userHasReacted: false, userReactionType: undefined, reactionCount: Math.max(0, p.reactionCount - 1) };
          }
          return {
            ...p,
            userHasReacted: true,
            userReactionType: reactionType,
            reactionCount: p.userHasReacted ? p.reactionCount : p.reactionCount + 1,
          };
        })
      );
      if (activeChild?.currentClassId) {
        void loadFeed(activeChild.currentClassId, true);
      }
    } catch (err: unknown) {
      const apiErr = asApiError(err);
      toast.error(apiErr.errors?.[0] || apiErr.message || 'Không thể thực hiện thao tác.');
    }
  };

  const handleDeleteComment = async (commentId: number) => {
    if (!window.confirm('Bạn có chắc chắn muốn xóa bình luận này không?')) return;
    try {
      const res = await contactBookApi.deleteComment(commentId);
      if (res.success) {
        toast.success('Đã xóa bình luận.');
        setPosts((prev) =>
          prev.map((p) => ({ ...p, comments: p.comments.filter((c) => c.id !== commentId) }))
        );
        if (activeChild?.currentClassId) {
          void loadFeed(activeChild.currentClassId, true);
        }
      } else {
        toast.error(res.errors?.[0] || res.message || 'Không thể xóa bình luận.');
      }
    } catch (err: unknown) {
      const apiErr = asApiError(err);
      toast.error(apiErr.errors?.[0] || apiErr.message || 'Không thể xóa bình luận.');
    }
  };

  // Comments
  const handleAddComment = async (postId: number) => {
    const text = (commentInputs[postId] || '').trim();
    if (!text) {
      toast.error(getSystemMessage('MSG01')?.content || 'Vui lòng nhập nội dung bình luận.');
      return;
    }

    setSubmittingComment(postId);
    try {
      const res = await contactBookApi.addComment(postId, { content: text });
      if (res.success) {
        toast.success('Đã gửi bình luận');
        setCommentInputs((prev) => ({ ...prev, [postId]: '' }));
        if (res.data) {
          const newComment = res.data;
          setPosts((prev) =>
            prev.map((p) => (p.id === postId ? { ...p, comments: [...p.comments, newComment] } : p))
          );
        }
        if (activeChild?.currentClassId) {
          void loadFeed(activeChild.currentClassId, true);
        }
      } else {
        toast.error(res.errors?.[0] || res.message || 'Lỗi khi gửi bình luận');
      }
    } catch (err: unknown) {
      const apiErr = asApiError(err);
      toast.error(apiErr.errors?.[0] || apiErr.message || 'Lỗi khi gửi bình luận');
    } finally {
      setSubmittingComment(null);
    }
  };

  // Acknowledge evaluation
  const handleAcknowledge = async (evaluationId: number) => {
    const feedback = (parentFeedbackInputs[evaluationId] || '').trim();
    setAcknowledgingId(evaluationId);
    try {
      const res = await contactBookApi.acknowledgeEvaluation(evaluationId, {
        parentFeedback: feedback || undefined,
      });
      if (res.success) {
        toast.success(getSystemMessage('MSG53')?.content || 'Đã xác nhận phiếu nhận xét thành công.');
        if (activeChild?.studentId) {
          loadEvaluations(activeChild.studentId);
        }
      } else {
        toast.error(res.errors?.[0] || res.message || 'Lỗi khi xác nhận');
      }
    } catch (err: unknown) {
      const apiErr = asApiError(err);
      toast.error(apiErr.errors?.[0] || apiErr.message || 'Lỗi khi xác nhận');
    } finally {
      setAcknowledgingId(null);
    }
  };

  if (childLoading) {
    return (
      <div className="container" style={{ textAlign: 'center', padding: '60px 0' }}>
        <RefreshCw size={36} className="spin" color="var(--color-accent)" style={{ margin: '0 auto 16px' }} />
        <div style={{ fontWeight: 700 }}>Đang tải thông tin học sinh...</div>
      </div>
    );
  }

  if (!activeChild) {
    return (
      <div className="container">
        <div className="card" style={{ textAlign: 'center', padding: 48, marginTop: 32 }}>
          <User size={48} color="var(--color-muted-fg)" style={{ margin: '0 auto 16px' }} />
          <h3>Chưa có hồ sơ học sinh liên kết</h3>
          <p style={{ color: 'var(--color-muted-fg)' }}>
            Vui lòng liên kết với con của bạn trong mục "Hồ sơ các con" để theo dõi sổ liên lạc điện tử.
          </p>
        </div>
      </div>
    );
  }

  return (
    <div className="container pop-in">
      {/* Decorative Memphis shapes */}
      <span className="decor decor--circle" style={{ top: -20, right: 40 }} aria-hidden="true" />
      <span className="decor decor--triangle" style={{ bottom: 20, left: 10 }} aria-hidden="true" />

      {/* Header */}
      <header className="page-header" style={{ marginBottom: 20 }}>
        <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'flex-start', flexWrap: 'wrap', gap: 16 }}>
          <div>
            <span className="badge badge--yellow" style={{ marginBottom: 8 }}>
              <Sparkles size={14} /> Sổ liên lạc điện tử (Không chấm điểm số)
            </span>
            <h1 style={{ margin: '4px 0 8px' }}>
              Đồng hành cùng con <span className="squiggle">{activeChild.fullName}</span>
            </h1>
            <p style={{ color: 'var(--color-muted-fg)', margin: 0 }}>
              Lớp: <strong>{activeChild.currentClassName || 'Chưa xếp lớp'}</strong> · Mã học sinh: <strong>{activeChild.studentCode}</strong>
            </p>
          </div>
        </div>
      </header>

      {/* Thông báo đăng ký suất ăn bán trú (25–28 cuối tháng) từ chuông thông báo */}
      {(resolvedLunchMonth || lunchWindowNotice) && (
        <div
          className="card"
          style={{
            marginBottom: 20,
            padding: '16px 20px',
            border: '1.5px solid #F59E0B',
            boxShadow: 'var(--shadow-soft)',
            borderRadius: 'var(--radius-md)',
            background: '#FFFBEB',
            display: 'flex',
            justifyContent: 'space-between',
            alignItems: 'center',
            flexWrap: 'wrap',
            gap: 16,
          }}
        >
          <div style={{ display: 'flex', alignItems: 'flex-start', gap: 12, flex: '1 1 280px' }}>
            <div
              style={{
                width: 40,
                height: 40,
                borderRadius: 'var(--radius-sm)',
                border: '1px solid #F59E0B',
                background: '#FEF3C7',
                display: 'flex',
                alignItems: 'center',
                justifyContent: 'center',
                flexShrink: 0,
              }}
            >
              <Bell size={20} color="#B45309" />
            </div>
            <div>
              <div style={{ display: 'flex', alignItems: 'center', gap: 8, flexWrap: 'wrap', marginBottom: 4 }}>
                <span className="badge badge--amber" style={{ fontWeight: 700 }}>
                  Kỳ đăng ký 25–28 cuối tháng
                </span>
                <span className="badge badge--mint" style={{ fontWeight: 700 }}>
                  Chốt suất trong ngày: {LUNCH_CUTOFF_LABEL}
                </span>
              </div>
              <div style={{ fontWeight: 800, fontSize: 'var(--fs-base)', color: 'var(--color-fg)', marginBottom: 4 }}>
                {lunchWindowNotice?.title ||
                  `Đăng ký suất ăn bán trú${formattedLunchMonthLabel ? ` tháng ${formattedLunchMonthLabel}` : ''}`}
              </div>
              <p style={{ margin: 0, fontSize: 'var(--fs-sm)', color: '#475569', lineHeight: 1.5 }}>
                {lunchWindowNotice?.content ||
                  `Phụ huynh vui lòng đăng ký ngày ăn, chế độ ăn hoặc khai báo dị ứng từ ngày 25–28 cuối tháng. Lưu ý hạn cuối thay đổi trong ngày là ${LUNCH_CUTOFF_LABEL}.`}
              </p>
            </div>
          </div>

          <button
            type="button"
            className="btn btn--primary"
            onClick={() => {
              const target = new URLSearchParams();
              if (activeChild?.studentId) target.set('studentId', String(activeChild.studentId));
              if (resolvedLunchMonth) target.set('month', resolvedLunchMonth);
              target.set('openRegister', '1');
              navigate(`/parent/lunch?${target.toString()}`);
            }}
            style={{
              fontWeight: 700,
              padding: '9px 18px',
              display: 'inline-flex',
              alignItems: 'center',
              gap: 8,
              flexShrink: 0,
            }}
          >
            <UtensilsCrossed size={16} /> Đăng ký bán trú <ArrowRight size={16} />
          </button>
        </div>
      )}

      {/* Navigation Tabs */}
      <div className="responsive-tabs" style={{ display: 'flex', gap: 10, marginBottom: 24, borderBottom: '1px solid var(--color-border)', paddingBottom: 10 }}>
        <button
          type="button"
          className={`btn ${activeTab === 'feed' ? 'btn--primary' : 'btn--secondary'}`}
          onClick={() => setActiveTab('feed')}
        >
          <Newspaper size={16} /> Bảng tin lớp ({posts.length})
        </button>
        <button
          type="button"
          className={`btn ${activeTab === 'evaluation' ? 'btn--primary' : 'btn--secondary'}`}
          onClick={() => setActiveTab('evaluation')}
        >
          <Award size={16} /> Sổ nhận xét ({evaluations.length})
        </button>
        <button
          type="button"
          className={`btn ${activeTab === 'overview' ? 'btn--primary' : 'btn--secondary'}`}
          onClick={() => setActiveTab('overview')}
        >
          <CalendarCheck2 size={16} /> Tổng quan hôm nay
        </button>
      </div>

      {/* TAB 1: BẢNG TIN LỚP HỌC */}
      {activeTab === 'feed' && (() => {
        const pinnedPosts = posts.filter((p) => p.isPinned);
        const allRegularPosts = posts.filter((p) => !p.isPinned);
        const regularPosts = allRegularPosts.filter(
          (p) => categoryFilter === 'ALL' || p.category.toLowerCase() === categoryFilter.toLowerCase()
        );

        const renderPostCard = (post: ClassPostDto) => (
          <article key={post.id} className={`cb-post-card ${post.isPinned ? 'cb-post-card--pinned' : ''}`}>
            <div className="cb-post-header">
              <div className="cb-post-author">
                <div className={`cb-post-avatar ${post.isPinned ? 'cb-post-avatar--pinned' : ''}`} aria-hidden="true">
                  {(post.authorName?.trim().split(/\s+/).at(-1)?.[0] ?? 'G').toUpperCase()}
                </div>
                <div style={{ minWidth: 0 }}>
                  <div style={{ fontWeight: 700, fontSize: 'var(--fs-sm)', color: 'var(--color-fg)' }}>
                    {post.authorName}
                  </div>
                  <div className="cb-post-meta">
                    <span>{formatViFullDateTime(post.createdAt)}</span>
                    <span>·</span>
                    <span>{post.className}</span>
                  </div>
                </div>
              </div>
              <div style={{ display: 'flex', alignItems: 'center', gap: 6, flexWrap: 'wrap' }}>
                {post.isPinned && (
                  <span className="badge badge--amber" style={{ fontWeight: 700 }}>
                    <Pin size={12} /> Đã ghim
                  </span>
                )}
                <span className="badge badge--violet">{getPostCategoryLabel(post.category)}</span>
              </div>
            </div>

            <h3 className="cb-post-title">{post.title}</h3>
            <p className="cb-post-content">{post.content}</p>

                  {/* Attachments / Images / Video Gallery */}
                  <PostAttachmentsRenderer attachments={post.attachments} />

                  {/* Reaction & Comments stats */}
                  <div
                    style={{
                      display: 'flex',
                      alignItems: 'center',
                      flexWrap: 'wrap',
                      gap: 10,
                      paddingTop: 12,
                      borderTop: '1px solid var(--color-border)',
                    }}
                  >
                    {[
                      { type: 'Heart', emoji: '❤️', label: 'Thả tim', activeBg: '#FEE2E2', activeColor: '#DC2626' },
                      { type: 'Like', emoji: '👍', label: 'Thích', activeBg: '#DBEAFE', activeColor: '#1D4ED8' },
                      { type: 'Clap', emoji: '👏', label: 'Vỗ tay', activeBg: '#FEF3C7', activeColor: '#B45309' },
                      { type: 'Smile', emoji: '😊', label: 'Vui', activeBg: '#DCFCE7', activeColor: '#15803D' },
                    ].map((rx) => {
                      const isActive =
                        post.userHasReacted &&
                        (post.userReactionType?.toLowerCase() === rx.type.toLowerCase() ||
                          (!post.userReactionType && rx.type === 'Heart'));
                      return (
                        <button
                          key={rx.type}
                          type="button"
                          onClick={() => handleToggleReaction(post.id, rx.type)}
                          style={{
                            display: 'inline-flex',
                            alignItems: 'center',
                            gap: 5,
                            background: isActive ? rx.activeBg : '#F1F5F9',
                            color: isActive ? rx.activeColor : '#475569',
                            border: isActive ? `1.5px solid ${rx.activeColor}` : '1.5px solid #CBD5E1',
                            borderRadius: 999,
                            padding: '5px 12px',
                            cursor: 'pointer',
                            fontWeight: 700,
                            fontSize: '0.82rem',
                          }}
                        >
                          <span>{rx.emoji}</span>
                          <span>{rx.label}</span>
                        </button>
                      );
                    })}
                    <span style={{ fontSize: '0.85rem', fontWeight: 700, color: '#475569' }}>
                      ({post.reactionCount} cảm xúc)
                    </span>

                    <span style={{ fontSize: '0.875rem', color: 'var(--color-muted-fg)', display: 'flex', alignItems: 'center', gap: 4, marginLeft: 'auto' }}>
                      <MessageCircle size={16} /> {post.comments.length} bình luận
                    </span>
                  </div>

                  {/* Comment list */}
                  {post.comments.length > 0 && (
                    <div style={{ marginTop: 16, display: 'flex', flexDirection: 'column', gap: 10 }}>
                      {post.comments.map((cm) => (
                        <div
                          key={cm.id}
                          style={{
                            background: '#F8FAFC',
                            padding: '10px 14px',
                            borderRadius: 12,
                            border: '1px solid #E2E8F0',
                          }}
                        >
                          <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', gap: 8, marginBottom: 4 }}>
                            <div style={{ fontWeight: 700, fontSize: '0.85rem' }}>
                              {cm.authorName}{' '}
                              <span style={{ fontWeight: 500, fontSize: '0.75rem', color: 'var(--color-muted-fg)' }}>
                                ({cm.authorRoleLabel})
                              </span>
                            </div>
                            <div style={{ display: 'flex', alignItems: 'center', gap: 8 }}>
                              <span style={{ fontSize: '0.75rem', color: 'var(--color-muted-fg)' }}>
                                {formatViTime(cm.createdAt)}
                              </span>
                              {cm.canDelete && (
                                <button
                                  type="button"
                                  title="Xóa bình luận của bạn"
                                  onClick={() => handleDeleteComment(cm.id)}
                                  style={{
                                    border: 'none',
                                    background: 'transparent',
                                    color: '#DC2626',
                                    cursor: 'pointer',
                                    padding: 2,
                                    display: 'inline-flex',
                                    alignItems: 'center',
                                  }}
                                >
                                  <Trash2 size={14} />
                                </button>
                              )}
                            </div>
                          </div>
                          <div style={{ fontSize: '0.9rem', color: '#334155', overflowWrap: 'break-word' }}>{cm.content}</div>
                        </div>
                      ))}
                    </div>
                  )}

                  {/* Comment Form */}
                  {post.allowComments ? (
                    <div className="cb-comment-form">
                      <input
                        type="text"
                        className="input"
                        placeholder="Viết lời nhắn / bình luận cho lớp..."
                        value={commentInputs[post.id] || ''}
                        onChange={(e) => setCommentInputs({ ...commentInputs, [post.id]: e.target.value })}
                        onKeyDown={(e) => {
                          if (e.key === 'Enter') handleAddComment(post.id);
                        }}
                      />
                      <button
                        type="button"
                        className="btn btn--primary btn--sm"
                        disabled={submittingComment === post.id}
                        onClick={() => handleAddComment(post.id)}
                      >
                        <Send size={15} /> Gửi
                      </button>
                    </div>
                  ) : (
                    <div style={{ marginTop: 12, fontSize: '0.8rem', color: 'var(--color-muted-fg)', fontStyle: 'italic' }}>
                      🔒 Bài viết này hiện đã tắt tính năng bình luận.
                    </div>
                  )}
                </article>
              );

              return (
                <div>
                  {postsLoading ? (
                    <div className="card" style={{ textAlign: 'center', padding: 48, border: 'var(--border-subtle)', boxShadow: 'var(--shadow-soft)' }}>
                      <RefreshCw size={28} className="spin" color="var(--color-accent)" style={{ margin: '0 auto 12px' }} />
                      <div>Đang tải bài viết lớp...</div>
                    </div>
                  ) : posts.length === 0 ? (
                    <div className="card" style={{ textAlign: 'center', padding: 48, border: 'var(--border-subtle)', boxShadow: 'var(--shadow-soft)' }}>
                      <Newspaper size={48} color="var(--color-muted-fg)" style={{ margin: '0 auto 16px' }} />
                      <h3>Chưa có bài viết nào trên bảng tin</h3>
                      <p style={{ color: 'var(--color-muted-fg)' }}>
                        Khi giáo viên chủ nhiệm đăng thông báo dặn dò hoặc ảnh hoạt động lớp, thông tin sẽ xuất hiện tại đây.
                      </p>
                    </div>
                  ) : (
                    <>
                      {pinnedPosts.length > 0 && (
                        <section className="cb-pinned-zone" aria-label="Tin quan trọng đã ghim">
                          <div className="cb-section-head">
                            <h2 className="cb-section-title">
                              <Pin size={17} color="#B45309" />
                              <span>Tin quan trọng đã ghim</span>
                              <span className="badge badge--amber">{pinnedPosts.length}</span>
                            </h2>
                            <button
                              type="button"
                              className="btn btn--secondary btn--sm"
                              onClick={() => setPinnedCollapsed((prev) => !prev)}
                            >
                              {pinnedCollapsed ? `Hiện (${pinnedPosts.length})` : 'Thu gọn'}
                            </button>
                          </div>
                          {!pinnedCollapsed && (
                            <div className="cb-post-list">
                              {pinnedPosts.map(renderPostCard)}
                            </div>
                          )}
                        </section>
                      )}

                      <section aria-label="Bảng tin gần đây">
                        <div className="cb-section-head">
                          <h2 className="cb-section-title">
                            <Newspaper size={17} color="var(--color-accent)" />
                            <span>Bảng tin gần đây</span>
                            <span className="badge badge--violet">{regularPosts.length}</span>
                          </h2>
                        </div>

                        {allRegularPosts.length > 0 && (
                          <div className="cb-filter-bar" role="group" aria-label="Lọc theo loại bài viết">
                            <button
                              type="button"
                              className={`cb-filter-pill ${categoryFilter === 'ALL' ? 'cb-filter-pill--active' : ''}`}
                              onClick={() => setCategoryFilter('ALL')}
                            >
                              Tất cả ({allRegularPosts.length})
                            </button>
                            {POST_CATEGORY_OPTIONS.map((opt) => {
                              const count = allRegularPosts.filter(
                                (p) => p.category.toLowerCase() === opt.value.toLowerCase()
                              ).length;
                              if (count === 0) return null;
                              return (
                                <button
                                  key={opt.value}
                                  type="button"
                                  className={`cb-filter-pill ${categoryFilter === opt.value ? 'cb-filter-pill--active' : ''}`}
                                  onClick={() => setCategoryFilter(opt.value)}
                                >
                                  {opt.label} ({count})
                                </button>
                              );
                            })}
                          </div>
                        )}

                        {regularPosts.length === 0 ? (
                          <div className="card" style={{ textAlign: 'center', padding: 32, border: 'var(--border-subtle)', boxShadow: 'var(--shadow-soft)' }}>
                            <p style={{ margin: 0, color: 'var(--color-muted-fg)', fontSize: 'var(--fs-sm)' }}>
                              {allRegularPosts.length === 0
                                ? 'Hiện tại toàn bộ thông báo của lớp đều đang được ghim ở phía trên.'
                                : 'Không có bài viết nào thuộc danh mục đã chọn.'}
                            </p>
                          </div>
                        ) : (
                          <div className="cb-post-list">
                            {regularPosts.map(renderPostCard)}
                          </div>
                        )}
                      </section>
                    </>
                  )}
                </div>
              );
            })()}

      {/* TAB 2: SỔ NHẬN XÉT CỦA CON */}
      {activeTab === 'evaluation' && (
        <div>
          {evalLoading ? (
            <div className="card" style={{ textAlign: 'center', padding: 48 }}>
              <RefreshCw size={28} className="spin" color="var(--color-accent)" style={{ margin: '0 auto 12px' }} />
              <div>Đang tải sổ nhận xét...</div>
            </div>
          ) : evaluations.length === 0 ? (
            <div className="card" style={{ textAlign: 'center', padding: 48 }}>
              <Award size={48} color="var(--color-muted-fg)" style={{ margin: '0 auto 16px' }} />
              <h3>Chưa có phiếu nhận xét nào</h3>
              <p style={{ color: 'var(--color-muted-fg)' }}>
                Giáo viên chủ nhiệm sẽ gửi nhận xét nề nếp định kỳ vào cuối tuần.
              </p>
            </div>
          ) : (
            <div style={{ display: 'flex', flexDirection: 'column', gap: 20 }}>
              {evaluations.map((ev) => (
                <div key={ev.id} className="card" style={{ border: 'var(--border-subtle)', boxShadow: 'var(--shadow-soft)', borderLeft: '5px solid var(--color-accent)' }}>
                  <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'flex-start', flexWrap: 'wrap', gap: 8 }}>
                    <div>
                      <span className="badge badge--yellow" style={{ marginBottom: 6 }}>
                        Tuần {ev.weekNumber} · {formatDDMMYYYY(ev.evaluationDate)}
                      </span>
                      <h3 style={{ margin: '4px 0' }}>Phiếu nhận xét rèn luyện & nề nếp</h3>
                      <div style={{ fontSize: '0.85rem', color: 'var(--color-muted-fg)' }}>
                        Giáo viên: <strong>{ev.teacherName}</strong> · Lớp {ev.className}
                      </div>
                    </div>

                    <div style={{ display: 'flex', gap: 6, flexWrap: 'wrap' }}>
                      {ev.isLocked && !ev.isAcknowledged && (
                        <span
                          style={{
                            display: 'inline-flex',
                            alignItems: 'center',
                            gap: 4,
                            background: '#E0E7FF',
                            color: '#3730A3',
                            padding: '4px 10px',
                            borderRadius: 999,
                            fontWeight: 700,
                            fontSize: '0.8rem',
                          }}
                        >
                          🔒 Đã chốt nhận xét
                        </span>
                      )}
                      {ev.isAcknowledged ? (
                        <span
                          style={{
                            display: 'inline-flex',
                            alignItems: 'center',
                            gap: 4,
                            background: '#DCFCE7',
                            color: '#15803D',
                            padding: '4px 12px',
                            borderRadius: 999,
                            fontWeight: 700,
                            fontSize: '0.8rem',
                          }}
                        >
                          <CheckCircle2 size={14} /> Đã xác nhận
                        </span>
                      ) : (
                        <span
                          style={{
                            display: 'inline-flex',
                            alignItems: 'center',
                            gap: 4,
                            background: '#FEF3C7',
                            color: '#B45309',
                            padding: '4px 12px',
                            borderRadius: 999,
                            fontWeight: 700,
                            fontSize: '0.8rem',
                          }}
                        >
                          <Clock size={14} /> Chờ phụ huynh xác nhận
                        </span>
                      )}
                    </div>
                  </div>

                  {/* Rating display (TC_CTB_20: hỗ trợ cả mã tiếng Anh và nhãn tiếng Việt) */}
                  <div style={{ marginTop: 16, display: 'flex', alignItems: 'center', gap: 8 }}>
                    <span style={{ fontWeight: 700, fontSize: '0.9rem' }}>Đánh giá chung:</span>
                    {(ev.rating === 'Excellent' || ev.rating === 'Tốt' || ev.rating === 'Xuất sắc') && (
                      <span className="badge badge--pink" style={{ fontSize: '0.85rem' }}>
                        ⭐⭐⭐ Tốt / Tích cực & Tiến bộ
                      </span>
                    )}
                    {(ev.rating === 'Good' || ev.rating === 'Khá' || ev.rating === 'Đạt' || ev.rating === 'Đạt yêu cầu') && (
                      <span className="badge badge--green" style={{ fontSize: '0.85rem' }}>
                        ⭐⭐ Đạt yêu cầu chăm ngoan
                      </span>
                    )}
                    {(ev.rating === 'NeedsAttention' || ev.rating === 'Cần nhắc nhở' || ev.rating === 'Cần lưu ý') && (
                      <span className="badge badge--yellow" style={{ fontSize: '0.85rem' }}>
                        ⭐ Cần lưu ý nhắc nhở
                      </span>
                    )}
                    {!['Excellent', 'Tốt', 'Xuất sắc', 'Good', 'Khá', 'Đạt', 'Đạt yêu cầu', 'NeedsAttention', 'Cần nhắc nhở', 'Cần lưu ý'].includes(ev.rating) && (
                      <span className="badge badge--green" style={{ fontSize: '0.85rem' }}>
                        ⭐ {ev.rating}
                      </span>
                    )}
                  </div>

                  {/* Badges */}
                  {ev.badges && ev.badges.length > 0 && (
                    <div style={{ marginTop: 12 }}>
                      <span style={{ fontWeight: 700, fontSize: '0.9rem', marginRight: 8 }}>Huy hiệu nề nếp:</span>
                      <div style={{ display: 'inline-flex', gap: 8, flexWrap: 'wrap', marginTop: 4 }}>
                        {ev.badges.map((b, idx) => (
                          <span
                            key={idx}
                            style={{
                              background: '#EDE9FE',
                              color: '#6D28D9',
                              padding: '4px 10px',
                              borderRadius: 999,
                              fontWeight: 700,
                              fontSize: '0.8rem',
                              border: '1.5px solid #C4B5FD',
                            }}
                          >
                            🏅 {b}
                          </span>
                        ))}
                      </div>
                    </div>
                  )}

                  {/* Teacher Note */}
                  <div
                    style={{
                      marginTop: 16,
                      background: '#F8FAFC',
                      padding: 16,
                      borderRadius: 12,
                      border: '1.5px solid #E2E8F0',
                    }}
                  >
                    <div style={{ fontWeight: 800, fontSize: '0.9rem', marginBottom: 6, color: '#1E293B' }}>
                      📝 Lời nhắn của GVCN:
                    </div>
                    <p style={{ margin: 0, lineHeight: 1.6, color: '#334155', whiteSpace: 'pre-line' }}>
                      {ev.teacherNote}
                    </p>

                    {ev.privateRemind && (
                      <div style={{ marginTop: 10, paddingTop: 10, borderTop: '1px dashed #CBD5E1', fontSize: '0.85rem', color: '#B45309' }}>
                        <strong>📌 Dặn dò riêng gia đình:</strong> {ev.privateRemind}
                      </div>
                    )}
                  </div>

                  {/* Parent Acknowledgment & Feedback */}
                  <div style={{ marginTop: 16, paddingTop: 16, borderTop: '1px solid var(--color-border)' }}>
                    {ev.isAcknowledged ? (
                      <div style={{ background: '#F0FDF4', padding: 14, borderRadius: 12, border: '1px solid #BBF7D0' }}>
                        <div style={{ fontWeight: 700, color: '#166534', fontSize: '0.9rem' }}>
                          ✓ Đã xác nhận bởi {ev.acknowledgedByGuardianName || 'Phụ huynh'} lúc{' '}
                          {ev.acknowledgedAt ? formatViFullDateTime(ev.acknowledgedAt) : ''}
                        </div>
                        {ev.parentFeedback && (
                          <p style={{ margin: '6px 0 0', fontStyle: 'italic', color: '#14532D', overflowWrap: 'anywhere', wordBreak: 'break-word' }}>
                            &quot; {ev.parentFeedback} &quot;
                          </p>
                        )}
                      </div>
                    ) : (
                      <div>
                        <div style={{ fontWeight: 700, fontSize: '0.9rem', marginBottom: 8 }}>
                          ✓ Xác nhận của Phụ huynh:
                        </div>
                        <input
                          type="text"
                          className="input"
                          maxLength={500}
                          placeholder="Nhập lời nhắn gửi cô giáo (tối đa 500 ký tự)..."
                          value={parentFeedbackInputs[ev.id] || ''}
                          onChange={(e) => setParentFeedbackInputs({ ...parentFeedbackInputs, [ev.id]: e.target.value })}
                          style={{ marginBottom: 6 }}
                        />
                        <div style={{ fontSize: '0.75rem', color: 'var(--color-muted-fg)', marginBottom: 10 }}>
                          {(parentFeedbackInputs[ev.id] || '').length}/500 ký tự
                        </div>
                        <button
                          type="button"
                          className="btn btn--primary"
                          disabled={acknowledgingId === ev.id}
                          onClick={() => handleAcknowledge(ev.id)}
                        >
                          <CheckCircle2 size={16} /> Xác nhận &quot;Đã đọc&quot; và gửi phản hồi
                        </button>
                      </div>
                    )}
                  </div>
                </div>
              ))}
            </div>
          )}
        </div>
      )}

      {/* TAB 3: TỔNG QUAN HÔM NAY (WIDGET READ-ONLY) */}
      {activeTab === 'overview' && (
        <div style={{ display: 'grid', gridTemplateColumns: 'repeat(auto-fit, minmax(min(100%, 320px), 1fr))', gap: 20 }}>
          {/* Card 1: Chuyên cần hôm nay */}
          <div className="card">
            <div style={{ display: 'flex', alignItems: 'center', gap: 10, marginBottom: 14 }}>
              <div
                style={{
                  width: 40,
                  height: 40,
                  borderRadius: 12,
                  background: '#DCFCE7',
                  display: 'flex',
                  alignItems: 'center',
                  justifyContent: 'center',
                }}
              >
                <CalendarCheck2 size={22} color="#15803D" />
              </div>
              <div>
                <h3 style={{ margin: 0, fontSize: '1.1rem' }}>Chuyên cần hôm nay</h3>
                <div style={{ fontSize: '0.8rem', color: 'var(--color-muted-fg)' }}>
                  {new Date().toLocaleDateString('vi-VN', { weekday: 'long', year: 'numeric', month: 'long', day: 'numeric' })}
                </div>
              </div>
            </div>

            {overviewLoading ? (
              <div style={{ textAlign: 'center', padding: 20 }}>Đang kiểm tra...</div>
            ) : todayAttendance ? (
              <div>
                <div style={{ display: 'flex', alignItems: 'center', gap: 8, marginBottom: 8 }}>
                  <span style={{ fontWeight: 700 }}>Trạng thái:</span>
                  <span
                    className={`badge ${
                      todayAttendance.status === 'Present'
                        ? 'badge--green'
                        : todayAttendance.status === 'Late'
                        ? 'badge--yellow'
                        : 'badge--pink'
                    }`}
                  >
                    {todayAttendance.status === 'Present'
                      ? 'Có mặt tại lớp'
                      : todayAttendance.status === 'Late'
                      ? 'Đi muộn'
                      : 'Vắng mặt'}
                  </span>
                </div>
                {todayAttendance.remarks && (
                  <div style={{ fontSize: '0.85rem', color: 'var(--color-muted-fg)' }}>
                    Ghi chú: {todayAttendance.remarks}
                  </div>
                )}
              </div>
            ) : (
              <div style={{ background: '#F8FAFC', padding: 14, borderRadius: 12, color: '#64748B', fontSize: '0.9rem' }}>
                Chưa có dữ liệu điểm danh hôm nay hoặc lớp chưa thực hiện roll call.
              </div>
            )}
          </div>

          {/* Card 2: Bán trú bữa trưa */}
          <div className="card">
            <div style={{ display: 'flex', alignItems: 'center', gap: 10, marginBottom: 14 }}>
              <div
                style={{
                  width: 40,
                  height: 40,
                  borderRadius: 12,
                  background: '#FEF08A',
                  display: 'flex',
                  alignItems: 'center',
                  justifyContent: 'center',
                }}
              >
                <UtensilsCrossed size={22} color="#854D0E" />
              </div>
              <div>
                <h3 style={{ margin: 0, fontSize: '1.1rem' }}>Bữa trưa bán trú</h3>
                <div style={{ fontSize: '0.8rem', color: 'var(--color-muted-fg)' }}>Thực đơn & Suất ăn của con</div>
              </div>
            </div>

            {lunchLoading ? (
              <div style={{ textAlign: 'center', padding: 20 }}>Đang tải thực đơn & suất ăn...</div>
            ) : !todayLunch ? (
              <div style={{ background: '#F8FAFC', padding: 14, borderRadius: 12, color: '#64748B', fontSize: '0.9rem' }}>
                Chưa có thông tin phục vụ bán trú cho ngày hôm nay.
              </div>
            ) : !todayLunch.isServing ? (
              <div style={{ background: '#F8FAFC', padding: 14, borderRadius: 12, color: '#64748B', fontSize: '0.9rem' }}>
                Hôm nay nhà trường không tổ chức phục vụ bữa trưa bán trú
                {todayLunch.serviceRemarks ? ` (${todayLunch.serviceRemarks})` : '.'}
              </div>
            ) : (() => {
              const mealLabelMap: Record<string, string> = {
                StandardLunch: 'Suất tiêu chuẩn',
                '1': 'Suất tiêu chuẩn',
                VegetarianLunch: 'Suất ăn chay',
                '2': 'Suất ăn chay',
                SpecialDiet: 'Chế độ ăn riêng',
                '3': 'Chế độ ăn riêng',
              };
              const mealKey = todayLunch.mealType != null ? String(todayLunch.mealType) : 'StandardLunch';
              const mealTypeLabel = mealLabelMap[mealKey] ?? 'Suất tiêu chuẩn';

              const selectDishes = (mt?: MealType | null): DishSummary[] => {
                if (!todayLunch.menus) return [];
                if (mt === 'VegetarianLunch' || mt === 2) {
                  return todayLunch.menus.vegetarian?.length ? todayLunch.menus.vegetarian : todayLunch.menus.standard ?? [];
                }
                if (mt === 'SpecialDiet' || mt === 3) {
                  return todayLunch.menus.special?.length ? todayLunch.menus.special : todayLunch.menus.standard ?? [];
                }
                return todayLunch.menus.standard ?? [];
              };

              const dishes = selectDishes(todayLunch.mealType);

              return (
                <div style={{ background: '#FFFDF5', border: '1.5px solid #FDE68A', padding: 14, borderRadius: 12, display: 'flex', flexDirection: 'column', gap: 10 }}>
                  <div style={{ display: 'flex', alignItems: 'center', justifyContent: 'space-between', flexWrap: 'wrap', gap: 8 }}>
                    {todayLunch.isRegistered ? (
                      <span className="badge badge--green">Đã đăng ký · {mealTypeLabel}</span>
                    ) : todayLunch.cancellationSource ? (
                      <span className="badge badge--pink">Đã hủy suất</span>
                    ) : (
                      <span className="badge badge--yellow">Chưa đăng ký suất ăn</span>
                    )}
                    <span style={{ fontSize: '0.78rem', color: 'var(--color-muted-fg)' }}>
                      Giờ chốt: {todayLunch.cutoffTime || LUNCH_CUTOFF_LABEL}
                    </span>
                  </div>

                  {todayLunch.cancellationReason && (
                    <div style={{ fontSize: '0.82rem', color: '#B91C1C' }}>
                      Lý do hủy: {todayLunch.cancellationReason}
                    </div>
                  )}

                  {dishes.length > 0 ? (
                    <div>
                      <div style={{ fontWeight: 700, fontSize: '0.9rem', marginBottom: 6 }}>Thực đơn hôm nay:</div>
                      <ul style={{ margin: 0, paddingLeft: 20, fontSize: '0.875rem', lineHeight: 1.6, color: '#475569' }}>
                        {dishes.map((d) => (
                          <li key={d.id}>{d.name}</li>
                        ))}
                      </ul>
                    </div>
                  ) : todayLunch.serviceRemarks ? (
                    <div style={{ fontSize: '0.875rem', color: '#475569' }}>
                      <strong>Thực đơn / Ghi chú:</strong> {todayLunch.serviceRemarks}
                    </div>
                  ) : (
                    <div style={{ fontSize: '0.875rem', color: '#64748B' }}>
                      Bếp chưa cập nhật chi tiết món ăn cho ngày hôm nay.
                    </div>
                  )}

                  {todayLunch.allergyConflicts && todayLunch.allergyConflicts.length > 0 && (
                    <div style={{ fontSize: '0.8rem', color: '#B45309', background: '#FEF3C7', padding: '6px 10px', borderRadius: 8 }}>
                      ⚠️ Lưu ý dị ứng: {todayLunch.allergyConflicts.join(', ')}
                    </div>
                  )}
                </div>
              );
            })()}
          </div>
        </div>
      )}
    </div>
  );
}
