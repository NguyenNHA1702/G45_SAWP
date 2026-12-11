import { useEffect, useMemo, useState } from 'react';
import {
  Award,
  Check,
  CheckCircle2,
  Heart,
  Lock,
  MessageCircle,
  Newspaper,
  Pencil,
  Pin,
  Plus,
  RefreshCw,
  Send,
  Sparkles,
  Trash2,
  Unlock,
  Users,
} from 'lucide-react';
import toast from 'react-hot-toast';
import { contactBookApi } from '../../services/implementations/contactBookApi';
import { classApi } from '../../services/implementations/classApi';
import { GeometricModal } from '../../components/common/GeometricModal';
import { PostAttachmentsRenderer } from '../../components/contactBook/PostAttachmentsRenderer';
import '../../components/contactBook/ContactBook.css';
import {
  getPostCategoryLabel,
  POST_CATEGORY_OPTIONS,
  type ClassPostDto,
  type StudentEvaluationRosterItemDto,
  type CreateStudentEvaluationDto,
  type PostAttachmentInputDto,
} from '../../types/contactBook.types';
import { asApiError } from '../../utils/apiError';
import type { ClassRosterDto } from '../../types/class.types';
import { getSystemMessage } from '../../constants/messages';
import { formatViFullDateTime } from '../../utils/date';
import { CustomSelect } from '../../components/common/CustomSelect';

type TabKey = 'feed' | 'evaluations';

const AVAILABLE_BADGES = [
  '🌟 Phát biểu sôi nổi',
  '🤝 Giúp đỡ bạn bè',
  '🍱 Tự giác ăn hết suất',
  '⏰ Đi học đúng giờ',
  '📚 Chăm đọc sách',
  '🧹 Giữ vệ sinh chung',
  '🎨 Sáng tạo trong học tập',
  '💪 Nỗ lực tiến bộ',
];

interface SchoolWeekOption {
  weekNumber: number;
  label: string;
  isFuture: boolean;
}

function computeSchoolWeeks(startDateStr?: string, endDateStr?: string): {
  weeks: SchoolWeekOption[];
  currentWeek: number;
} {
  const start = startDateStr ? new Date(startDateStr) : new Date(2026, 8, 1);
  const end = endDateStr ? new Date(endDateStr) : new Date(2027, 5, 30);
  const startDay = new Date(start.getFullYear(), start.getMonth(), start.getDate());
  const endDay = new Date(end.getFullYear(), end.getMonth(), end.getDate());

  const diffToMonday = (startDay.getDay() + 6) % 7;
  const week1Monday = new Date(startDay);
  week1Monday.setDate(startDay.getDate() - diffToMonday);

  const msPerDay = 86400000;
  const totalDays = Math.max(7, Math.ceil((endDay.getTime() - week1Monday.getTime()) / msPerDay) + 1);
  const totalWeeks = Math.min(52, Math.max(1, Math.ceil(totalDays / 7)));

  const now = new Date();
  const today = new Date(now.getFullYear(), now.getMonth(), now.getDate());
  const daysSinceStart = Math.floor((today.getTime() - week1Monday.getTime()) / msPerDay);
  const currentWeek = Math.min(totalWeeks, Math.max(1, Math.floor(daysSinceStart / 7) + 1));

  const fmt = (d: Date) =>
    `${String(d.getDate()).padStart(2, '0')}/${String(d.getMonth() + 1).padStart(2, '0')}`;

  const weeks: SchoolWeekOption[] = [];
  for (let w = 1; w <= totalWeeks; w++) {
    const wStart = new Date(week1Monday);
    wStart.setDate(week1Monday.getDate() + (w - 1) * 7);
    const wEnd = new Date(wStart);
    wEnd.setDate(wStart.getDate() + 6);
    weeks.push({
      weekNumber: w,
      label: `Tuần ${w} (${fmt(wStart)} – ${fmt(wEnd)})`,
      isFuture: w > currentWeek,
    });
  }
  return { weeks, currentWeek };
}

export default function TeacherContactBookPage() {
  const [homeroom, setHomeroom] = useState<ClassRosterDto | null>(null);
  const [loadingHomeroom, setLoadingHomeroom] = useState(false);
  const [activeTab, setActiveTab] = useState<TabKey>('feed');

  // Tab 1: Posts
  const [posts, setPosts] = useState<ClassPostDto[]>([]);
  const [loadingPosts, setLoadingPosts] = useState(false);
  const [categoryFilter, setCategoryFilter] = useState<string>('ALL');
  const [pinnedCollapsed, setPinnedCollapsed] = useState(false);
  const [showCreateModal, setShowCreateModal] = useState(false);
  const [editingPost, setEditingPost] = useState<ClassPostDto | null>(null);
  const [postTitle, setPostTitle] = useState('');
  const [postContent, setPostContent] = useState('');
  const [postCategory, setPostCategory] = useState('General');
  const [postIsPinned, setPostIsPinned] = useState(false);
  const [postAllowComments, setPostAllowComments] = useState(true);
  const [postImageUrl, setPostImageUrl] = useState('');
  const [postExternalLinks, setPostExternalLinks] = useState<string[]>([]);
  const [postAttachments, setPostAttachments] = useState<PostAttachmentInputDto[]>([]);
  const [uploadingFiles, setUploadingFiles] = useState(false);
  const [submittingPost, setSubmittingPost] = useState(false);
  const [commentInputs, setCommentInputs] = useState<Record<number, string>>({});
  const [submittingComment, setSubmittingComment] = useState<number | null>(null);

  // Tab 2: Evaluations
  const { weeks: schoolWeeks, currentWeek } = useMemo(
    () => computeSchoolWeeks(homeroom?.schoolYearStartDate, homeroom?.schoolYearEndDate),
    [homeroom?.schoolYearStartDate, homeroom?.schoolYearEndDate]
  );
  const [weekNumber, setWeekNumber] = useState<number>(() => computeSchoolWeeks().currentWeek);
  const [roster, setRoster] = useState<StudentEvaluationRosterItemDto[]>([]);
  const [loadingRoster, setLoadingRoster] = useState(false);
  const [selectedStudent, setSelectedStudent] = useState<StudentEvaluationRosterItemDto | null>(null);
  const [evalRating, setEvalRating] = useState('Good');
  const [evalBadges, setEvalBadges] = useState<string[]>([]);
  const [evalNote, setEvalNote] = useState('');
  const [evalRemind, setEvalRemind] = useState('');
  const [submittingEval, setSubmittingEval] = useState(false);
  const [finalizingId, setFinalizingId] = useState<number | null>(null);
  const [finalizingWeek, setFinalizingWeek] = useState(false);

  useEffect(() => {
    loadHomeroom();
  }, []);

  const loadHomeroom = async () => {
    setLoadingHomeroom(true);
    try {
      const res = await classApi.getMyHomeroomClass();
      if (res.success && res.data) {
        setHomeroom(res.data);
        const { currentWeek: cw } = computeSchoolWeeks(res.data.schoolYearStartDate, res.data.schoolYearEndDate);
        setWeekNumber(cw);
        loadPosts(res.data.classId);
        loadRoster(res.data.classId, cw);
      }
    } catch {
      toast.error('Lỗi khi tải thông tin lớp chủ nhiệm.');
    } finally {
      setLoadingHomeroom(false);
    }
  };

  const loadPosts = async (classId: number, silent = false) => {
    if (!silent) setLoadingPosts(true);
    try {
      const res = await contactBookApi.getClassPosts(classId);
      if (res.success && res.data) {
        setPosts(res.data);
      }
    } catch {
      // silent
    } finally {
      if (!silent) setLoadingPosts(false);
    }
  };

  const loadRoster = async (classId: number, week: number) => {
    setLoadingRoster(true);
    try {
      const res = await contactBookApi.getClassEvaluationsRoster(classId, week);
      if (res.success && res.data) {
        setRoster(res.data);
      }
    } catch {
      // silent
    } finally {
      setLoadingRoster(false);
    }
  };

  const handleFileChange = async (e: React.ChangeEvent<HTMLInputElement>) => {
    const files = e.target.files;
    if (!files || files.length === 0) return;

    if (postAttachments.length + postExternalLinks.length + files.length > 10) {
      toast.error('Mỗi bài viết chỉ được đính kèm tối đa 10 tệp hoặc liên kết.');
      e.target.value = '';
      return;
    }

    const allowedExtensions = ['.jpg', '.jpeg', '.png', '.pdf', '.doc', '.docx', '.xls', '.xlsx'];
    const newAttachments: PostAttachmentInputDto[] = [];

    for (let i = 0; i < files.length; i++) {
      const file = files[i];
      if (file.name.length > 150) {
        toast.error('Tên tệp không được vượt quá 150 ký tự.');
        e.target.value = '';
        return;
      }
      const ext = '.' + file.name.split('.').pop()?.toLowerCase();

      // BR-50: Giới hạn kích thước tệp đính kèm <= 5MB
      if (file.size > 5 * 1024 * 1024) {
        toast.error(getSystemMessage('MSG41')?.content || 'Tệp không hợp lệ, không đúng định dạng hoặc vượt quá dung lượng cho phép.');
        e.target.value = '';
        return;
      }

      // BR-50: Chặn các định dạng tệp nguy hại hoặc không hỗ trợ (ví dụ: .exe)
      if (!allowedExtensions.includes(ext)) {
        toast.error(getSystemMessage('MSG41')?.content || 'Tệp không hợp lệ, không đúng định dạng hoặc vượt quá dung lượng cho phép.');
        e.target.value = '';
        return;
      }
    }

    setUploadingFiles(true);
    try {
      for (let i = 0; i < files.length; i++) {
        const file = files[i];
        const res = await contactBookApi.uploadAttachment(file);
        if (res.success && res.data) {
          newAttachments.push({
            fileUrl: res.data.url,
            fileName: res.data.fileName,
            fileType: res.data.fileType,
            fileSizeBytes: res.data.fileSize,
          });
        } else {
          toast.error(res.message || 'Lỗi khi tải tệp lên');
        }
      }
      setPostAttachments((prev) => [...prev, ...newAttachments]);
    } catch {
      toast.error('Lỗi khi tải tệp lên');
    } finally {
      setUploadingFiles(false);
      e.target.value = '';
    }
  };

  const openCreatePostModal = () => {
    setEditingPost(null);
    setPostTitle('');
    setPostContent('');
    setPostCategory('General');
    setPostIsPinned(false);
    setPostAllowComments(true);
    setPostImageUrl('');
    setPostExternalLinks([]);
    setPostAttachments([]);
    setShowCreateModal(true);
  };

  const openEditPostModal = (post: ClassPostDto) => {
    setEditingPost(post);
    setPostTitle(post.title);
    setPostContent(post.content);
    setPostCategory(post.category || 'General');
    setPostIsPinned(post.isPinned);
    setPostAllowComments(post.allowComments);
    setPostImageUrl('');

    const fileAtts: PostAttachmentInputDto[] = [];
    const linkUrls: string[] = [];
    for (const att of post.attachments || []) {
      if (att.fileSizeBytes > 0 && (att.fileUrl.startsWith('/api/') || att.fileUrl.startsWith('/files/'))) {
        fileAtts.push({
          fileUrl: att.fileUrl,
          fileName: att.fileName,
          fileType: att.fileType,
          fileSizeBytes: att.fileSizeBytes,
        });
      } else if (att.fileUrl) {
        linkUrls.push(att.fileUrl);
      }
    }
    setPostAttachments(fileAtts);
    setPostExternalLinks(linkUrls);
    setShowCreateModal(true);
  };

  const handleCreatePost = async () => {
    const trimmedTitle = postTitle.trim();
    const trimmedContent = postContent.trim();
    if (trimmedTitle.length < 5 || trimmedTitle.length > 200) {
      toast.error('Tiêu đề bài viết phải từ 5 đến 200 ký tự.');
      return;
    }
    if (trimmedContent.length < 10 || trimmedContent.length > 5000) {
      toast.error('Nội dung bài viết phải từ 10 đến 5000 ký tự.');
      return;
    }
    if (!homeroom) return;

    const combinedUrls = [
      ...postExternalLinks,
      ...(postImageUrl.trim() ? [postImageUrl.trim()] : []),
    ];

    setSubmittingPost(true);
    try {
      const res = editingPost
        ? await contactBookApi.updateClassPost(editingPost.id, {
            title: trimmedTitle,
            content: trimmedContent,
            category: postCategory,
            isPinned: postIsPinned,
            allowComments: postAllowComments,
            attachmentUrls: combinedUrls,
            attachments: postAttachments,
          })
        : await contactBookApi.createClassPost({
            classId: homeroom.classId,
            title: trimmedTitle,
            content: trimmedContent,
            category: postCategory,
            isPinned: postIsPinned,
            allowComments: postAllowComments,
            attachmentUrls: combinedUrls.length > 0 ? combinedUrls : undefined,
            attachments: postAttachments.length > 0 ? postAttachments : undefined,
          });

      if (res.success) {
        toast.success(
          editingPost
            ? 'Cập nhật bài viết thành công.'
            : getSystemMessage('MSG51')?.content || 'Đăng bài viết lên bảng tin lớp thành công.'
        );
        setShowCreateModal(false);
        setEditingPost(null);
        setPostTitle('');
        setPostContent('');
        setPostCategory('General');
        setPostImageUrl('');
        setPostExternalLinks([]);
        setPostAttachments([]);
        loadPosts(homeroom.classId);
      } else {
        toast.error(res.errors?.[0] || res.message || 'Không thể lưu bài viết.');
      }
    } catch (err: unknown) {
      const apiErr = asApiError(err);
      toast.error(apiErr.errors?.[0] || apiErr.message || 'Không thể lưu bài viết lên bảng tin.');
    } finally {
      setSubmittingPost(false);
    }
  };

  const handleTogglePin = async (postId: number) => {
    try {
      await contactBookApi.togglePinPost(postId);
      toast.success('Đã cập nhật trạng thái ghim.');
      if (homeroom) loadPosts(homeroom.classId);
    } catch {
      toast.error('Lỗi khi thao tác ghim.');
    }
  };

  const handleToggleCommentsLock = async (postId: number) => {
    try {
      const res = await contactBookApi.toggleCommentsLock(postId);
      toast.success(res.data ? 'Đã mở bình luận cho bài viết.' : 'Đã khóa bình luận cho bài viết.');
      if (homeroom) loadPosts(homeroom.classId);
    } catch {
      toast.error('Lỗi khi cập nhật trạng thái bình luận.');
    }
  };

  const handleDeletePost = async (postId: number) => {
    if (!window.confirm(getSystemMessage('MSG45')?.content || 'Bạn có chắc chắn muốn xóa bài viết này?')) {
      return;
    }
    try {
      await contactBookApi.deleteClassPost(postId);
      toast.success('Đã xóa bài viết.');
      if (homeroom) loadPosts(homeroom.classId);
    } catch {
      toast.error('Lỗi khi xóa bài viết.');
    }
  };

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
          const isSame =
            p.userHasReacted &&
            (p.userReactionType?.toLowerCase() === reactionType.toLowerCase() ||
              (!p.userReactionType && reactionType === 'Heart'));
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
      if (homeroom) void loadPosts(homeroom.classId, true);
    } catch (err: unknown) {
      const apiErr = asApiError(err);
      toast.error(apiErr.errors?.[0] || apiErr.message || 'Không thể thực hiện thao tác.');
    }
  };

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
        toast.success('Đã gửi bình luận.');
        setCommentInputs((prev) => ({ ...prev, [postId]: '' }));
        if (res.data) {
          const newComment = res.data;
          setPosts((prev) =>
            prev.map((p) => (p.id === postId ? { ...p, comments: [...p.comments, newComment] } : p))
          );
        }
        if (homeroom) void loadPosts(homeroom.classId, true);
      } else {
        toast.error(res.errors?.[0] || res.message || 'Lỗi khi gửi bình luận.');
      }
    } catch (err: unknown) {
      const apiErr = asApiError(err);
      toast.error(apiErr.errors?.[0] || apiErr.message || 'Lỗi khi gửi bình luận.');
    } finally {
      setSubmittingComment(null);
    }
  };

  const handleDeleteComment = async (commentId: number) => {
    if (!window.confirm(getSystemMessage('MSG45')?.content || 'Bạn có chắc chắn muốn thực hiện thao tác này?')) {
      return;
    }
    try {
      const res = await contactBookApi.deleteComment(commentId);
      if (res.success) {
        toast.success('Đã xóa bình luận.');
        setPosts((prev) =>
          prev.map((p) => ({ ...p, comments: p.comments.filter((c) => c.id !== commentId) }))
        );
        if (homeroom) void loadPosts(homeroom.classId, true);
      } else {
        toast.error(res.errors?.[0] || res.message || 'Không thể xóa bình luận.');
      }
    } catch (err: unknown) {
      const apiErr = asApiError(err);
      toast.error(apiErr.errors?.[0] || apiErr.message || 'Lỗi khi xóa bình luận.');
    }
  };

  const handleFinalizeEvaluation = async (evaluationId: number) => {
    setFinalizingId(evaluationId);
    try {
      const res = await contactBookApi.finalizeEvaluation(evaluationId);
      if (res.success && res.data) {
        toast.success(res.message || 'Đã chốt phiếu nhận xét.');
        const updated = res.data;
        setRoster((prev) =>
          prev.map((r) => (r.evaluation?.id === evaluationId ? { ...r, evaluation: updated } : r))
        );
        setSelectedStudent((prev) =>
          prev && prev.evaluation?.id === evaluationId ? { ...prev, evaluation: updated } : prev
        );
      } else {
        toast.error(res.errors?.[0] || res.message || 'Không thể chốt nhận xét.');
      }
    } catch (err: unknown) {
      const apiErr = asApiError(err);
      toast.error(apiErr.errors?.[0] || apiErr.message || 'Không thể chốt nhận xét.');
    } finally {
      setFinalizingId(null);
    }
  };

  const handleUnlockEvaluation = async (evaluationId: number) => {
    setFinalizingId(evaluationId);
    try {
      const res = await contactBookApi.unlockEvaluation(evaluationId);
      if (res.success && res.data) {
        toast.success(res.message || 'Đã mở khóa phiếu nhận xét.');
        const updated = res.data;
        setRoster((prev) =>
          prev.map((r) => (r.evaluation?.id === evaluationId ? { ...r, evaluation: updated } : r))
        );
        setSelectedStudent((prev) =>
          prev && prev.evaluation?.id === evaluationId ? { ...prev, evaluation: updated } : prev
        );
      } else {
        toast.error(res.errors?.[0] || res.message || 'Không thể mở khóa nhận xét.');
      }
    } catch (err: unknown) {
      const apiErr = asApiError(err);
      toast.error(apiErr.errors?.[0] || apiErr.message || 'Không thể mở khóa nhận xét.');
    } finally {
      setFinalizingId(null);
    }
  };

  const handleFinalizeWeek = async () => {
    if (!homeroom) return;
    setFinalizingWeek(true);
    try {
      const res = await contactBookApi.finalizeWeekEvaluations(homeroom.classId, weekNumber);
      if (res.success) {
        toast.success(res.message || `Đã chốt nhận xét Tuần ${weekNumber}.`);
        await loadRoster(homeroom.classId, weekNumber);
      } else {
        toast.error(res.errors?.[0] || res.message || 'Không thể chốt nhận xét tuần.');
      }
    } catch (err: unknown) {
      const apiErr = asApiError(err);
      toast.error(apiErr.errors?.[0] || apiErr.message || 'Không thể chốt nhận xét tuần.');
    } finally {
      setFinalizingWeek(false);
    }
  };

  const openEvaluationModal = (item: StudentEvaluationRosterItemDto) => {
    setSelectedStudent(item);
    if (item.evaluation) {
      setEvalRating(item.evaluation.rating || 'Good');
      setEvalBadges(item.evaluation.badges || []);
      setEvalNote(item.evaluation.teacherNote || '');
      setEvalRemind(item.evaluation.privateRemind || '');
    } else {
      setEvalRating('Good');
      setEvalBadges(['🌟 Phát biểu sôi nổi', '🤝 Giúp đỡ bạn bè']);
      setEvalNote('Em chăm ngoan, hoàn thành tốt nhiệm vụ học tập trong tuần.');
      setEvalRemind('');
    }
  };

  const toggleBadge = (badge: string) => {
    setEvalBadges((prev) =>
      prev.includes(badge) ? prev.filter((b) => b !== badge) : [...prev, badge]
    );
  };

  const handleSaveEvaluation = async () => {
    if (!selectedStudent || !homeroom) return;
    const trimmedNote = evalNote.trim();
    if (!evalRating) {
      toast.error('Vui lòng chọn xếp loại nề nếp.');
      return;
    }
    if (trimmedNote.length < 10 || trimmedNote.length > 1500) {
      toast.error('Lời nhận xét của giáo viên phải từ 10 đến 1500 ký tự.');
      return;
    }
    if (evalRemind.trim().length > 500) {
      toast.error('Dặn dò riêng tối đa 500 ký tự.');
      return;
    }
    if (weekNumber > currentWeek) {
      toast.error(`Không thể nhận xét cho tuần tương lai (hiện tại là tuần ${currentWeek}).`);
      return;
    }

    setSubmittingEval(true);
    try {
      const payload: CreateStudentEvaluationDto = {
        id: selectedStudent.evaluation?.id,
        studentId: selectedStudent.studentId,
        classId: homeroom.classId,
        weekNumber,
        evaluationDate: new Date().toISOString(),
        rating: evalRating,
        badges: evalBadges,
        teacherNote: evalNote.trim(),
        privateRemind: evalRemind.trim() || undefined,
      };

      const res = await contactBookApi.createOrUpdateEvaluation(payload);
      if (res.success) {
        toast.success(getSystemMessage('MSG52')?.content || 'Đã lưu và gửi phiếu đánh giá rèn luyện của học sinh.');
        setSelectedStudent(null);
        loadRoster(homeroom.classId, weekNumber);
      } else {
        toast.error(res.errors?.[0] || res.message || 'Không thể lưu nhận xét học sinh.');
      }
    } catch (err: any) {
      toast.error(err?.response?.data?.errors?.[0] || err?.response?.data?.message || 'Không thể lưu nhận xét học sinh.');
    } finally {
      setSubmittingEval(false);
    }
  };

  if (loadingHomeroom) {
    return (
      <div className="container" style={{ textAlign: 'center', padding: '60px 0' }}>
        <RefreshCw size={36} className="spin" color="var(--color-accent)" style={{ margin: '0 auto 16px' }} />
        <div style={{ fontWeight: 700 }}>Đang tải dữ liệu lớp chủ nhiệm...</div>
      </div>
    );
  }

  if (!homeroom) {
    return (
      <div className="container">
        <div className="card" style={{ textAlign: 'center', padding: 48, marginTop: 32 }}>
          <Users size={48} color="var(--color-muted-fg)" style={{ margin: '0 auto 16px' }} />
          <h3>Bạn chưa được phân công làm Giáo viên chủ nhiệm</h3>
          <p style={{ color: 'var(--text-secondary)' }}>
            Chức năng quản lý Sổ liên lạc lớp học chỉ dành cho Giáo viên chủ nhiệm của lớp trong năm học hiện tại.
          </p>
        </div>
      </div>
    );
  }

  return (
    <div className="container">
      {/* Decorative Memphis shapes */}
      <span className="decor decor--circle" style={{ top: -20, right: 30 }} aria-hidden="true" />
      <span className="decor decor--triangle" style={{ bottom: 20, left: 10 }} aria-hidden="true" />

      {/* Header */}
      <header className="page-header" style={{ marginBottom: 20 }}>
        <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'flex-start', flexWrap: 'wrap', gap: 16 }}>
          <div>
            <span className="badge badge--pink" style={{ marginBottom: 8 }}>
              <Sparkles size={14} /> Quản lý Sổ liên lạc điện tử (GVCN)
            </span>
            <h1 style={{ margin: '4px 0 8px' }}>
              Lớp chủ nhiệm <span className="squiggle">{homeroom.className}</span>
            </h1>
            <p style={{ color: 'var(--text-secondary)', margin: 0 }}>
              Sĩ số: <strong>{homeroom.totalEnrolled ?? homeroom.totalStudents ?? homeroom.students?.length ?? 0} học sinh</strong> · Năm học: <strong>{homeroom.academicYear || homeroom.schoolYearName || '—'}</strong>
            </p>
          </div>

          {activeTab === 'feed' && (
            <button
              type="button"
              className="btn btn--primary"
              onClick={openCreatePostModal}
            >
              <Plus size={18} /> Đăng bài viết mới
            </button>
          )}
        </div>
      </header>

      {/* Navigation Tabs */}
      <div
        className="responsive-tabs"
        style={{
          display: 'flex',
          gap: 10,
          marginBottom: 24,
          borderBottom: '1px solid var(--color-border)',
          paddingBottom: 10,
          maxWidth: '100%',
        }}
      >
        <button
          type="button"
          className={`btn ${activeTab === 'feed' ? 'btn--primary' : 'btn--secondary'}`}
          style={{ maxWidth: '100%', minWidth: 0, whiteSpace: 'normal', textAlign: 'left' }}
          onClick={() => setActiveTab('feed')}
        >
          <Newspaper size={16} style={{ flexShrink: 0 }} /> <span>Bảng tin lớp ({posts.length})</span>
        </button>
        <button
          type="button"
          className={`btn ${activeTab === 'evaluations' ? 'btn--primary' : 'btn--secondary'}`}
          style={{ maxWidth: '100%', minWidth: 0, textAlign: 'center' }}
          onClick={() => setActiveTab('evaluations')}
        >
          <Award size={16} style={{ flexShrink: 0 }} /> <span>Sổ nhận xét (T{weekNumber})</span>
        </button>
      </div>

      {/* TAB 1: BẢNG TIN LỚP */}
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
                  <div style={{ display: 'flex', alignItems: 'center', gap: 6, flexWrap: 'wrap', marginBottom: 2 }}>
                    <span className="badge badge--violet">{getPostCategoryLabel(post.category)}</span>
                    {post.isPinned && (
                      <span className="badge badge--amber" style={{ fontWeight: 700 }}>
                        <Pin size={12} /> Đã ghim
                      </span>
                    )}
                  </div>
                  <div className="cb-post-meta">
                    <span>Đăng lúc: {formatViFullDateTime(post.createdAt)}</span>
                  </div>
                </div>
              </div>

              <div className="cb-post-actions">
                <button
                  type="button"
                  className="btn btn--secondary btn--sm"
                  onClick={() => openEditPostModal(post)}
                  title="Chỉnh sửa bài viết"
                >
                  <Pencil size={14} /> Sửa
                </button>
                <button
                  type="button"
                  className="btn btn--secondary btn--sm"
                  onClick={() => handleTogglePin(post.id)}
                  title={post.isPinned ? 'Gỡ ghim' : 'Ghim lên đầu'}
                  style={post.isPinned ? { background: '#FEF3C7', borderColor: '#F59E0B', color: 'var(--text-warning)' } : undefined}
                >
                  <Pin size={14} /> {post.isPinned ? 'Gỡ ghim' : 'Ghim'}
                </button>
                <button
                  type="button"
                  className="btn btn--secondary btn--sm"
                  onClick={() => handleToggleCommentsLock(post.id)}
                  title={post.allowComments ? 'Khóa bình luận' : 'Mở bình luận'}
                >
                  {post.allowComments ? 'Khóa BL' : 'Mở BL'}
                </button>
                <button
                  type="button"
                  className="btn btn--secondary btn--sm"
                  style={{ color: 'var(--text-error)', borderColor: '#FCA5A5' }}
                  onClick={() => handleDeletePost(post.id)}
                  title="Xóa bài viết"
                  aria-label="Xóa bài viết"
                >
                  <Trash2 size={14} />
                </button>
              </div>
            </div>

            <h3 className="cb-post-title">{post.title}</h3>
            <p className="cb-post-content">{post.content}</p>

            {/* Attachments */}
            <PostAttachmentsRenderer attachments={post.attachments} />

            {/* Reaction & Comments bar */}
            <div className="cb-reaction-bar">
              {[
                { type: 'Heart', emoji: '❤️', label: 'Thả tim', activeBg: '#FEE2E2', activeColor: 'var(--text-error)' },
                { type: 'Like', emoji: '👍', label: 'Thích', activeBg: '#DBEAFE', activeColor: 'var(--text-link)' },
                { type: 'Clap', emoji: '👏', label: 'Vỗ tay', activeBg: '#FEF3C7', activeColor: 'var(--text-warning)' },
                { type: 'Smile', emoji: '😊', label: 'Vui', activeBg: '#DCFCE7', activeColor: 'var(--text-success)' },
              ].map((rx) => {
                const isActive =
                  post.userHasReacted &&
                  (post.userReactionType?.toLowerCase() === rx.type.toLowerCase() ||
                    (!post.userReactionType && rx.type === 'Heart'));
                return (
                  <button
                    key={rx.type}
                    type="button"
                    className="cb-reaction-btn"
                    onClick={() => handleToggleReaction(post.id, rx.type)}
                    style={{
                      background: isActive ? rx.activeBg : '#F8FAFC',
                      color: isActive ? rx.activeColor : 'var(--text-secondary)',
                      border: isActive ? `1.5px solid ${rx.activeColor}` : '1px solid #CBD5E1',
                    }}
                  >
                    <span>{rx.emoji}</span>
                    <span>{rx.label}</span>
                  </button>
                );
              })}
              <span style={{ fontSize: 'var(--type-helper)', color: 'var(--text-secondary)', display: 'inline-flex', alignItems: 'center', gap: 4 }}>
                <Heart size={14} color="#DC2626" fill="#DC2626" /> {post.reactionCount} cảm xúc
              </span>
              <span style={{ fontSize: 'var(--type-helper)', color: 'var(--text-secondary)', display: 'inline-flex', alignItems: 'center', gap: 4, marginLeft: 'auto' }}>
                <MessageCircle size={14} /> {post.comments.length} bình luận
              </span>
              {!post.allowComments && (
                <span style={{ fontSize: 'var(--type-helper)', color: 'var(--text-warning)', fontWeight: 600 }}>
                  (Đã tắt bình luận)
                </span>
              )}
            </div>

            {/* Comments list with delete action */}
            {post.comments.length > 0 && (
              <div className="cb-comments-list">
                {post.comments.map((c) => (
                  <div
                    key={c.id}
                    className="cb-comment-item"
                    style={{
                      display: 'flex',
                      justifyContent: 'space-between',
                      alignItems: 'center',
                      gap: 8,
                    }}
                  >
                    <div style={{ minWidth: 0 }}>
                      <div style={{ fontSize: 'var(--type-helper)', fontWeight: 700 }}>
                        {c.authorName} <span style={{ fontWeight: 400, color: 'var(--text-secondary)' }}>({c.authorRoleLabel})</span>
                      </div>
                      <div style={{ fontSize: 'var(--type-helper)', color: 'var(--text-primary)', overflowWrap: 'break-word' }}>{c.content}</div>
                    </div>
                    {c.canDelete && (
                      <button
                        type="button"
                        onClick={() => handleDeleteComment(c.id)}
                        style={{
                          background: 'transparent',
                          border: 'none',
                          color: 'var(--text-error)',
                          cursor: 'pointer',
                          padding: 4,
                          flexShrink: 0,
                        }}
                        // OVR-42: the homeroom Teacher may also remove a Parent's comment, so the label is not "your comment"
                        title="Xóa bình luận"
                        aria-label="Xóa bình luận"
                      >
                        <Trash2 size={14} />
                      </button>
                    )}
                  </div>
                ))}
              </div>
            )}

            {/* Teacher comment input */}
            {post.allowComments && (
              <div className="cb-comment-form">
                <input
                  type="text"
                  className="input"
                  placeholder="Viết bình luận / phản hồi phụ huynh..."
                  value={commentInputs[post.id] || ''}
                  onChange={(e) => setCommentInputs((prev) => ({ ...prev, [post.id]: e.target.value }))}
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
            )}
          </article>
        );

        return (
          <div>
            {loadingPosts ? (
              <div className="card" style={{ textAlign: 'center', padding: 48, border: 'var(--border-subtle)', boxShadow: 'var(--shadow-soft)' }}>
                <RefreshCw size={28} className="spin" color="var(--color-accent)" style={{ margin: '0 auto 12px' }} />
                <div>Đang tải bài viết...</div>
              </div>
            ) : posts.length === 0 ? (
              <div className="card" style={{ textAlign: 'center', padding: 48, border: 'var(--border-subtle)', boxShadow: 'var(--shadow-soft)' }}>
                <Newspaper size={48} color="var(--color-muted-fg)" style={{ margin: '0 auto 16px' }} />
                <h3>Lớp chưa có bài đăng nào</h3>
                <p style={{ color: 'var(--text-secondary)', maxWidth: 460, margin: '0 auto 16px' }}>
                  Hãy đăng thông báo dặn dò chuẩn bị đồ dùng học tập hoặc ảnh hoạt động để phụ huynh nắm bắt thông tin.
                </p>
                <button
                  type="button"
                  className="btn btn--primary btn--sm"
                  onClick={openCreatePostModal}
                >
                  <Plus size={16} /> Đăng bài viết đầu tiên
                </button>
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
                      <p style={{ margin: 0, color: 'var(--text-secondary)', fontSize: 'var(--type-helper)' }}>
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

      {/* TAB 2: SỔ NHẬN XÉT HỌC SINH */}
      {activeTab === 'evaluations' && (
        <div>
          {/* Week Selector */}
          <div className="card" style={{ marginBottom: 20, display: 'flex', alignItems: 'center', justifyContent: 'space-between', flexWrap: 'wrap', gap: 12 }}>
            <div style={{ display: 'flex', alignItems: 'center', gap: 10, flexWrap: 'wrap', flex: '1 1 260px', minWidth: 0 }}>
              <span style={{ fontWeight: 700, fontSize: 'var(--type-helper)', whiteSpace: 'nowrap' }}>Chọn tuần học:</span>
              <CustomSelect
                className="input"
                style={{ flex: '1 1 200px', minWidth: 0, maxWidth: 280 }}
                value={weekNumber}
                onChange={(e) => {
                  const w = Number(e.target.value);
                  setWeekNumber(w);
                  if (homeroom) loadRoster(homeroom.classId, w);
                }}
              >
                {schoolWeeks.map((w) => (
                  <option key={w.weekNumber} value={w.weekNumber} disabled={w.isFuture}>
                    {w.label}{w.isFuture ? ' (Chưa đến)' : ''}
                  </option>
                ))}
              </CustomSelect>
            </div>

            <div style={{ display: 'flex', alignItems: 'center', gap: 12, flexWrap: 'wrap' }}>
              <span style={{ fontSize: 'var(--type-helper)', color: 'var(--text-secondary)' }}>
                Đã nhận xét:{' '}
                <strong>{roster.filter((r) => r.evaluation !== null).length}</strong> / {roster.length} học sinh
              </span>
              {roster.some((r) => r.evaluation && !r.evaluation.isLocked) && (
                <button
                  type="button"
                  className="btn btn--secondary btn--sm"
                  disabled={finalizingWeek}
                  onClick={handleFinalizeWeek}
                  style={{ display: 'inline-flex', alignItems: 'center', gap: 6 }}
                >
                  <Lock size={14} /> {finalizingWeek ? 'Đang chốt...' : `Chốt nhận xét Tuần ${weekNumber}`}
                </button>
              )}
            </div>
          </div>

          {/* Roster Table */}
          {loadingRoster ? (
            <div className="card" style={{ textAlign: 'center', padding: 48 }}>
              <RefreshCw size={28} className="spin" color="var(--color-accent)" style={{ margin: '0 auto 12px' }} />
              <div>Đang tải danh sách học sinh...</div>
            </div>
          ) : (
            <>
              <div className="card desktop-table-wrap" style={{ padding: 0, overflow: 'hidden' }}>
                <table style={{ width: '100%', borderCollapse: 'collapse', textAlign: 'left' }}>
                  <thead>
                    <tr style={{ background: '#F8FAFC', borderBottom: '2px solid var(--color-border)' }}>
                      <th style={{ padding: '12px 16px' }}>Học sinh</th>
                      <th style={{ padding: '12px 16px' }}>Đánh giá nề nếp</th>
                      <th style={{ padding: '12px 16px' }}>Huy hiệu</th>
                      <th style={{ padding: '12px 16px' }}>Xác nhận PH</th>
                      <th style={{ padding: '12px 16px', textAlign: 'right' }}>Thao tác</th>
                    </tr>
                  </thead>
                  <tbody>
                    {roster.map((item) => (
                      <tr key={item.studentId} style={{ borderBottom: '1px solid var(--color-border)' }}>
                        <td style={{ padding: '12px 16px' }}>
                          <div style={{ fontWeight: 700 }}>{item.studentName}</div>
                          <div style={{ fontSize: 'var(--type-helper)', color: 'var(--text-secondary)' }}>{item.studentCode}</div>
                        </td>

                        <td style={{ padding: '12px 16px' }}>
                          {item.evaluation ? (
                            <span
                              className={`badge ${
                                item.evaluation.rating === 'Excellent'
                                  ? 'badge--pink'
                                  : item.evaluation.rating === 'Good'
                                  ? 'badge--green'
                                  : 'badge--yellow'
                              }`}
                            >
                              {item.evaluation.rating === 'Excellent'
                                ? '⭐⭐⭐ Tích cực'
                                : item.evaluation.rating === 'Good'
                                ? '⭐⭐ Đạt'
                                : '⭐ Cần lưu ý'}
                            </span>
                          ) : (
                            <span style={{ color: 'var(--text-secondary)', fontStyle: 'italic', fontSize: 'var(--type-helper)' }}>
                              Chưa nhận xét
                            </span>
                          )}
                        </td>

                        <td style={{ padding: '12px 16px' }}>
                          {item.evaluation?.badges && item.evaluation.badges.length > 0 ? (
                            <span style={{ fontSize: 'var(--type-helper)' }}>{item.evaluation.badges.length} huy hiệu</span>
                          ) : (
                            <span style={{ color: 'var(--text-secondary)', fontSize: 'var(--type-helper)' }}>--</span>
                          )}
                        </td>

                        <td style={{ padding: '12px 16px' }}>
                          <div style={{ display: 'flex', flexDirection: 'column', gap: 4 }}>
                            {item.evaluation?.isAcknowledged ? (
                              <span style={{ color: 'var(--text-success)', fontWeight: 700, fontSize: 'var(--type-helper)', display: 'flex', alignItems: 'center', gap: 4 }}>
                                <CheckCircle2 size={14} /> Đã xác nhận
                              </span>
                            ) : item.evaluation ? (
                              <span style={{ color: 'var(--text-warning)', fontSize: 'var(--type-helper)' }}>Chờ phụ huynh xác nhận</span>
                            ) : (
                              <span style={{ color: 'var(--text-secondary)', fontSize: 'var(--type-helper)' }}>--</span>
                            )}
                            {item.evaluation?.isLocked && !item.evaluation.isAcknowledged && (
                              <span style={{ color: 'var(--text-link)', fontWeight: 700, fontSize: 'var(--type-helper)', display: 'inline-flex', alignItems: 'center', gap: 4 }}>
                                <Lock size={12} /> Đã chốt nhận xét
                              </span>
                            )}
                          </div>
                        </td>

                        <td style={{ padding: '12px 16px', textAlign: 'right' }}>
                          <div style={{ display: 'inline-flex', gap: 8, alignItems: 'center', justifyContent: 'flex-end', flexWrap: 'wrap' }}>
                            {item.evaluation && item.evaluation.isLocked && !item.evaluation.isAcknowledged && (
                              <button
                                type="button"
                                className="btn btn--secondary btn--sm"
                                disabled={finalizingId === item.evaluation.id}
                                onClick={() => handleUnlockEvaluation(item.evaluation!.id)}
                                style={{ display: 'inline-flex', alignItems: 'center', gap: 4 }}
                              >
                                <Unlock size={13} /> Mở khóa nhận xét
                              </button>
                            )}
                            {item.evaluation && !item.evaluation.isLocked && (
                              <button
                                type="button"
                                className="btn btn--secondary btn--sm"
                                disabled={finalizingId === item.evaluation.id}
                                onClick={() => handleFinalizeEvaluation(item.evaluation!.id)}
                                style={{ display: 'inline-flex', alignItems: 'center', gap: 4 }}
                              >
                                <Lock size={13} /> Chốt
                              </button>
                            )}
                            <button
                              type="button"
                              className="btn btn--primary btn--sm"
                              onClick={() => openEvaluationModal(item)}
                            >
                              {item.evaluation
                                ? item.evaluation.isAcknowledged || item.evaluation.isLocked
                                  ? 'Xem chi tiết'
                                  : 'Sửa nhận xét'
                                : 'Viết nhận xét'}
                            </button>
                          </div>
                        </td>
                      </tr>
                    ))}
                  </tbody>
                </table>
              </div>

              <div className="mobile-card-list">
                {roster.map((item) => (
                  <div key={`m-${item.studentId}`} className="mobile-item-card">
                    <div className="mobile-item-card__head">
                      <div>
                        <strong style={{ fontSize: 'var(--type-helper)', color: 'var(--text-primary)' }}>{item.studentName}</strong>
                        <div className="mobile-item-card__meta">{item.studentCode}</div>
                      </div>
                      {item.evaluation ? (
                        <span
                          className={`badge ${
                            item.evaluation.rating === 'Excellent'
                              ? 'badge--pink'
                              : item.evaluation.rating === 'Good'
                              ? 'badge--green'
                              : 'badge--yellow'
                          }`}
                        >
                          {item.evaluation.rating === 'Excellent'
                            ? '⭐⭐⭐ Tích cực'
                            : item.evaluation.rating === 'Good'
                            ? '⭐⭐ Đạt'
                            : '⭐ Cần lưu ý'}
                        </span>
                      ) : (
                        <span className="badge badge--muted">Chưa nhận xét</span>
                      )}
                    </div>

                    <div className="mobile-item-card__foot">
                      <div style={{ display: 'flex', flexWrap: 'wrap', gap: 8, alignItems: 'center', fontSize: 'var(--type-helper)' }}>
                        {item.evaluation?.badges && item.evaluation.badges.length > 0 && (
                          <span className="badge badge--amber">{item.evaluation.badges.length} huy hiệu</span>
                        )}
                        {item.evaluation?.isAcknowledged ? (
                          <span style={{ color: 'var(--text-success)', fontWeight: 700, display: 'inline-flex', alignItems: 'center', gap: 4 }}>
                            <CheckCircle2 size={14} /> Đã xác nhận
                          </span>
                        ) : item.evaluation ? (
                          <span style={{ color: 'var(--text-warning)', fontWeight: 600 }}>Chờ phụ huynh xác nhận</span>
                        ) : null}
                      </div>
                      <button
                        type="button"
                        className="btn btn--primary btn--sm"
                        style={{ flex: '1 1 140px', justifyContent: 'center' }}
                        onClick={() => openEvaluationModal(item)}
                      >
                        {item.evaluation
                          ? item.evaluation.isAcknowledged || item.evaluation.isLocked
                            ? 'Xem chi tiết'
                            : 'Sửa nhận xét'
                          : 'Viết nhận xét'}
                      </button>
                    </div>
                  </div>
                ))}
              </div>
            </>
          )}
        </div>
      )}

      {/* MODAL 1: CREATE / EDIT CLASS POST */}
      <GeometricModal
        open={showCreateModal}
        onClose={() => {
          setShowCreateModal(false);
          setEditingPost(null);
        }}
        title={editingPost ? 'Chỉnh sửa bài viết lớp' : 'Đăng bài viết mới cho lớp'}
        subtitle={`Lớp ${homeroom?.className} · Năm học ${homeroom?.academicYear || homeroom?.schoolYearName || '—'}`}
        badgeText="Bảng tin lớp"
        badgeColor="violet"
        icon={<Newspaper size={24} color="#1E293B" />}
        maxWidth="md"
      >
        <div style={{ display: 'flex', flexDirection: 'column', gap: 14 }}>
          <div>
            <label style={{ display: 'block', fontWeight: 700, fontSize: 'var(--type-helper)', marginBottom: 4 }}>
              Phân loại bài viết (*)
            </label>
            <CustomSelect
              className="input"
              value={postCategory}
              onChange={(e) => setPostCategory(e.target.value)}
            >
              {POST_CATEGORY_OPTIONS.map((opt) => (
                <option key={opt.value} value={opt.value}>
                  {opt.label}
                </option>
              ))}
            </CustomSelect>
          </div>

          <div>
            <label style={{ display: 'block', fontWeight: 700, fontSize: 'var(--type-helper)', marginBottom: 4 }}>
              Tiêu đề bài viết (*)
            </label>
            <input
              type="text"
              className="input"
              placeholder="Ví dụ: Chuẩn bị dụng cụ môn Mỹ thuật ngày mai..."
              value={postTitle}
              onChange={(e) => setPostTitle(e.target.value)}
            />
          </div>

          <div>
            <label style={{ display: 'block', fontWeight: 700, fontSize: 'var(--type-helper)', marginBottom: 4 }}>
              Nội dung chi tiết (*)
            </label>
            <textarea
              className="input"
              rows={4}
              placeholder="Nhập nội dung dặn dò chi tiết cho phụ huynh..."
              value={postContent}
              onChange={(e) => setPostContent(e.target.value)}
            />
          </div>

          <div>
            <label style={{ display: 'block', fontWeight: 700, fontSize: 'var(--type-helper)', marginBottom: 4 }}>
              Tải lên tệp đính kèm (Ảnh hoặc PDF / Word / Excel ≤ 5MB)
            </label>
            <input
              type="file"
              multiple
              accept=".jpg,.jpeg,.png,.pdf,.doc,.docx,.xls,.xlsx"
              className="input"
              disabled={uploadingFiles}
              onChange={handleFileChange}
            />
            {uploadingFiles && (
              <div style={{ fontSize: 'var(--type-helper)', color: 'var(--text-link)', marginTop: 4 }}>
                Đang tải tệp lên máy chủ...
              </div>
            )}
            {postAttachments.length > 0 && (
              <div style={{ display: 'flex', flexDirection: 'column', gap: 6, marginTop: 8 }}>
                {postAttachments.map((att, idx) => (
                  <div
                    key={idx}
                    style={{
                      display: 'flex',
                      alignItems: 'center',
                      justifyContent: 'space-between',
                      background: '#F1F5F9',
                      padding: '6px 12px',
                      borderRadius: 8,
                      fontSize: 'var(--type-helper)',
                    }}
                  >
                    <span style={{ fontWeight: 600, overflow: 'hidden', textOverflow: 'ellipsis', whiteSpace: 'nowrap', maxWidth: 360 }}>
                      📎 {att.fileName} ({(att.fileSizeBytes / (1024 * 1024)).toFixed(2)} MB)
                    </span>
                    <button
                      type="button"
                      onClick={() => setPostAttachments((prev) => prev.filter((_, i) => i !== idx))}
                      style={{ background: 'transparent', border: 'none', color: 'var(--text-error)', cursor: 'pointer', fontWeight: 700 }}
                    >
                      ✕
                    </button>
                  </div>
                ))}
              </div>
            )}
          </div>

          <div>
            <label style={{ display: 'block', fontWeight: 700, fontSize: 'var(--type-helper)', marginBottom: 4 }}>
              Đính kèm liên kết ngoài (Video YouTube / Ảnh / Tài liệu Drive)
            </label>
            <input
              type="text"
              className="input"
              placeholder="https://... (Ví dụ: Link video YouTube, ảnh, tài liệu)"
              value={postImageUrl}
              onChange={(e) => setPostImageUrl(e.target.value)}
            />
            {postExternalLinks.length > 0 && (
              <div style={{ display: 'flex', flexDirection: 'column', gap: 6, marginTop: 8 }}>
                {postExternalLinks.map((url, idx) => (
                  <div
                    key={`${url}-${idx}`}
                    style={{
                      display: 'flex',
                      alignItems: 'center',
                      justifyContent: 'space-between',
                      background: '#F1F5F9',
                      padding: '6px 12px',
                      borderRadius: 8,
                      fontSize: 'var(--type-helper)',
                    }}
                  >
                    <span style={{ fontWeight: 600, overflow: 'hidden', textOverflow: 'ellipsis', whiteSpace: 'nowrap', maxWidth: 360 }}>
                      🔗 {url}
                    </span>
                    <button
                      type="button"
                      onClick={() => setPostExternalLinks((prev) => prev.filter((_, i) => i !== idx))}
                      style={{ background: 'transparent', border: 'none', color: 'var(--text-error)', cursor: 'pointer', fontWeight: 700 }}
                      title="Gỡ liên kết"
                    >
                      ✕
                    </button>
                  </div>
                ))}
              </div>
            )}
          </div>

          <div style={{ display: 'flex', gap: 20, marginTop: 4 }}>
            <label style={{ display: 'flex', alignItems: 'center', gap: 6, cursor: 'pointer', fontSize: 'var(--type-helper)' }}>
              <input
                type="checkbox"
                checked={postIsPinned}
                onChange={(e) => setPostIsPinned(e.target.checked)}
              />
              Ghim bài viết lên đầu trang
            </label>
            <label style={{ display: 'flex', alignItems: 'center', gap: 6, cursor: 'pointer', fontSize: 'var(--type-helper)' }}>
              <input
                type="checkbox"
                checked={postAllowComments}
                onChange={(e) => setPostAllowComments(e.target.checked)}
              />
              Cho phép phụ huynh bình luận
            </label>
          </div>

          <div style={{ display: 'flex', justifyContent: 'flex-end', gap: 10, marginTop: 16 }}>
            <button
              type="button"
              className="btn btn--secondary"
              onClick={() => {
                setShowCreateModal(false);
                setEditingPost(null);
              }}
            >
              Hủy
            </button>
            <button
              type="button"
              className="btn btn--primary"
              disabled={submittingPost}
              onClick={handleCreatePost}
            >
              <Send size={15} /> {editingPost ? 'Lưu thay đổi' : 'Đăng bài ngay'}
            </button>
          </div>
        </div>
      </GeometricModal>

      {/* MODAL 2: EVALUATION FORM */}
      <GeometricModal
        open={!!selectedStudent}
        onClose={() => setSelectedStudent(null)}
        title={`Nhận xét nề nếp - Tuần ${weekNumber}`}
        subtitle={selectedStudent ? `Học sinh: ${selectedStudent.studentName} (${selectedStudent.studentCode})` : undefined}
        badgeText="Sổ nhận xét"
        badgeColor="pink"
        icon={<Award size={24} color="#1E293B" />}
        maxWidth="md"
      >
        {selectedStudent && (() => {
          const isEvalLocked = Boolean(selectedStudent.evaluation?.isAcknowledged || selectedStudent.evaluation?.isLocked);
          return (
          <div style={{ display: 'flex', flexDirection: 'column', gap: 16 }}>
              {/* Parent Acknowledgment & Feedback Notice (BR-59 & TC_CTB_24) */}
              {selectedStudent.evaluation?.isAcknowledged && (
                <div style={{ background: '#F0FDF4', padding: 14, borderRadius: 12, border: '1.5px solid #86EFAC' }}>
                  <div style={{ fontWeight: 800, color: 'var(--text-success)', fontSize: 'var(--type-helper)', display: 'flex', alignItems: 'center', gap: 6 }}>
                    <CheckCircle2 size={16} /> Đã được phụ huynh xác nhận lúc{' '}
                    {selectedStudent.evaluation?.acknowledgedAt
                      ? formatViFullDateTime(selectedStudent.evaluation.acknowledgedAt)
                      : ''}
                  </div>
                  <div style={{ marginTop: 6, fontSize: 'var(--type-helper)', color: 'var(--text-success)' }}>
                    🔒 Phiếu đánh giá đã khóa, không thể chỉnh sửa sau khi phụ huynh đã xác nhận.
                  </div>
                </div>
              )}

              {selectedStudent.evaluation?.isLocked && !selectedStudent.evaluation.isAcknowledged && (
                <div style={{ background: '#EEF2FF', padding: 14, borderRadius: 12, border: '1.5px solid #A5B4FC', display: 'flex', justifyContent: 'space-between', alignItems: 'center', gap: 12, flexWrap: 'wrap' }}>
                  <div>
                    <div style={{ fontWeight: 800, color: 'var(--text-link)', fontSize: 'var(--type-helper)', display: 'flex', alignItems: 'center', gap: 6 }}>
                      <Lock size={16} /> Phiếu nhận xét đã được chốt
                    </div>
                    <div style={{ marginTop: 4, fontSize: 'var(--type-helper)', color: 'var(--text-link)' }}>
                      Hết tuần hệ thống tự chốt hoặc GVCN đã chốt. Nhấn "Mở khóa nhận xét" nếu cần chỉnh sửa sai sót.
                    </div>
                  </div>
                  <button
                    type="button"
                    className="btn btn--secondary btn--sm"
                    disabled={finalizingId === selectedStudent.evaluation.id}
                    onClick={() => handleUnlockEvaluation(selectedStudent.evaluation!.id)}
                    style={{ display: 'inline-flex', alignItems: 'center', gap: 6, background: '#FFFFFF' }}
                  >
                    <Unlock size={14} /> Mở khóa nhận xét
                  </button>
                </div>
              )}

              {/* Rating selection */}
              <div>
                <label style={{ display: 'block', fontWeight: 700, fontSize: 'var(--type-helper)', marginBottom: 6 }}>
                  Đánh giá nề nếp chung (*)
                </label>
                <div className="cb-rating-grid">
                  <button
                    type="button"
                    disabled={isEvalLocked}
                    onClick={() => setEvalRating('Excellent')}
                    className={`cb-rating-btn ${evalRating === 'Excellent' ? 'cb-rating-btn--active' : ''}`}
                    style={{ opacity: isEvalLocked ? 0.75 : 1, cursor: isEvalLocked ? 'not-allowed' : 'pointer' }}
                  >
                    ⭐⭐⭐ Tích cực
                  </button>
                  <button
                    type="button"
                    disabled={isEvalLocked}
                    onClick={() => setEvalRating('Good')}
                    className={`cb-rating-btn ${evalRating === 'Good' ? 'cb-rating-btn--active' : ''}`}
                    style={{ opacity: isEvalLocked ? 0.75 : 1, cursor: isEvalLocked ? 'not-allowed' : 'pointer' }}
                  >
                    ⭐⭐ Đạt yêu cầu
                  </button>
                  <button
                    type="button"
                    disabled={isEvalLocked}
                    onClick={() => setEvalRating('NeedsAttention')}
                    className={`cb-rating-btn ${evalRating === 'NeedsAttention' ? 'cb-rating-btn--active' : ''}`}
                    style={{ opacity: isEvalLocked ? 0.75 : 1, cursor: isEvalLocked ? 'not-allowed' : 'pointer' }}
                  >
                    ⭐ Cần nhắc nhở
                  </button>
                </div>
              </div>

              {/* Badges selection */}
              <div>
                <label style={{ display: 'block', fontWeight: 700, fontSize: 'var(--type-helper)', marginBottom: 6 }}>
                  Trao tặng Huy hiệu tuyên dương (Chọn 1 hoặc nhiều)
                </label>
                <div style={{ display: 'flex', gap: 8, flexWrap: 'wrap' }}>
                  {AVAILABLE_BADGES.map((badge) => {
                    const isSelected = evalBadges.includes(badge);
                    return (
                      <button
                        key={badge}
                        type="button"
                        disabled={isEvalLocked}
                        onClick={() => toggleBadge(badge)}
                        style={{
                          background: isSelected ? '#DDD6FE' : '#F1F5F9',
                          color: isSelected ? 'var(--text-link)' : 'var(--text-secondary)',
                          border: '1.5px solid',
                          borderColor: isSelected ? '#7C3AED' : '#CBD5E1',
                          padding: '6px 12px',
                          borderRadius: 999,
                          fontSize: 'var(--type-helper)',
                          fontWeight: 700,
                          cursor: isEvalLocked ? 'not-allowed' : 'pointer',
                          opacity: isEvalLocked ? 0.75 : 1,
                        }}
                      >
                        {isSelected ? '✓ ' : '+ '}
                        {badge}
                      </button>
                    );
                  })}
                </div>
              </div>

              {/* Teacher Note */}
              <div>
                <label style={{ display: 'block', fontWeight: 700, fontSize: 'var(--type-helper)', marginBottom: 4 }}>
                  Lời nhận xét của cô giáo (*)
                </label>
                <textarea
                  className="input"
                  rows={3}
                  maxLength={1500}
                  disabled={isEvalLocked}
                  placeholder="Ghi nhận xét về nề nếp, sinh hoạt, sự tiến bộ của em..."
                  value={evalNote}
                  onChange={(e) => setEvalNote(e.target.value)}
                />
              </div>

              {/* Private reminder */}
              <div>
                <label style={{ display: 'block', fontWeight: 700, fontSize: 'var(--type-helper)', marginBottom: 4 }}>
                  Dặn dò riêng cho phụ huynh (Tùy chọn)
                </label>
                <input
                  type="text"
                  className="input"
                  maxLength={500}
                  disabled={isEvalLocked}
                  placeholder="Ví dụ: Nhắc phụ huynh bọc lại vở bài tập Toán của con..."
                  value={evalRemind}
                  onChange={(e) => setEvalRemind(e.target.value)}
                />
              </div>

              <div className="cb-modal-footer">
                <button
                  type="button"
                  className="btn btn--secondary"
                  onClick={() => setSelectedStudent(null)}
                >
                  {isEvalLocked ? 'Đóng' : 'Hủy'}
                </button>
                {selectedStudent.evaluation && !isEvalLocked && (
                  <button
                    type="button"
                    className="btn btn--secondary"
                    disabled={finalizingId === selectedStudent.evaluation.id}
                    onClick={() => handleFinalizeEvaluation(selectedStudent.evaluation!.id)}
                    style={{ display: 'inline-flex', alignItems: 'center', gap: 6 }}
                  >
                    <Lock size={15} /> Chốt nhận xét
                  </button>
                )}
                {!isEvalLocked && (
                  <button
                    type="button"
                    className="btn btn--primary"
                    disabled={submittingEval}
                    onClick={handleSaveEvaluation}
                  >
                    <Check size={16} /> Lưu & Gửi phiếu nhận xét
                  </button>
                )}
              </div>
            </div>
          );
        })()}
      </GeometricModal>
    </div>
  );
}
