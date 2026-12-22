import { useEffect, useMemo, useState } from 'react';
import { useSearchParams } from 'react-router';
import { Award, CheckCircle2, Eye, Lock, MessageCircle, Newspaper, Pin, RefreshCw } from 'lucide-react';
import toast from 'react-hot-toast';
import { classApi } from '../../services/implementations/classApi';
import { contactBookApi } from '../../services/implementations/contactBookApi';
import { GeometricModal } from '../../components/common/GeometricModal';
import { CustomSelect } from '../../components/common/CustomSelect';
import { PostAttachmentsRenderer } from '../../components/contactBook/PostAttachmentsRenderer';
import '../../components/contactBook/ContactBook.css';
import {
  getPostCategoryLabel,
  type ClassPostDto,
  type StudentEvaluationDto,
  type StudentEvaluationRosterItemDto,
} from '../../types/contactBook.types';
import type { ClassSummaryDto, SchoolYearDto } from '../../types/class.types';
import { asApiError } from '../../utils/apiError';
import { formatViFullDateTime } from '../../utils/date';
import { computeSchoolWeeks } from '../../utils/schoolWeeks';

/**
 * OVR-44 (UC-57 A3, UC-58 A5, BR-57): Office Staff and the School Board read the contact book of any class of the
 * active school year: the class feed (posts, attachments, comments) and the weekly evaluations, with the private note
 * to the Parent and the Parent's acknowledgement and feedback. Read only: this page has no way to post, comment, react,
 * pin, lock, remove, write, finalize, unlock or acknowledge anything.
 */

type TabKey = 'feed' | 'evaluations';

/** The URL parameter that keeps the chosen class, so a link or a reload opens the same class. */
const CLASS_PARAMETER = 'classId';

/** The rating names of UC-58 step 4. */
function ratingLabel(rating: string): string {
  if (rating === 'Excellent') {
    return 'Tích cực';
  }
  if (rating === 'Good') {
    return 'Đạt yêu cầu';
  }
  if (rating === 'NeedsAttention') {
    return 'Cần nhắc nhở';
  }
  return rating;
}

/** The badge colour of a rating (a fill only; the text stays the badge's own colour). */
function ratingBadgeClass(rating: string): string {
  if (rating === 'Excellent') {
    return 'badge badge--pink';
  }
  if (rating === 'Good') {
    return 'badge badge--green';
  }
  return 'badge badge--yellow';
}

/**
 * "Lớp 1A · Nguyễn Thị Hoa" (the homeroom Teacher's name as the account shows it), or the class name alone when the
 * class has no homeroom Teacher.
 */
function classOptionLabel(schoolClass: ClassSummaryDto): string {
  if (schoolClass.homeroomTeacherName) {
    return `Lớp ${schoolClass.className} · ${schoolClass.homeroomTeacherName}`;
  }
  return `Lớp ${schoolClass.className}`;
}

/** Classes by grade, then by name (1A, 1B, …, 2A, …). */
function sortClasses(classes: ClassSummaryDto[]): ClassSummaryDto[] {
  const sorted = [...classes];
  sorted.sort((first, second) => {
    if (first.grade !== second.grade) {
      return first.grade - second.grade;
    }
    return first.className.localeCompare(second.className, 'vi');
  });
  return sorted;
}

/** The Parent-acknowledgement cell of the evaluation table. */
function AcknowledgementStatus({ evaluation }: { evaluation: StudentEvaluationDto | null | undefined }) {
  if (!evaluation) {
    return <span style={{ color: 'var(--text-secondary)', fontSize: 'var(--type-helper)' }}>--</span>;
  }
  if (evaluation.isAcknowledged) {
    return (
      <span style={{ color: 'var(--text-success)', fontWeight: 700, fontSize: 'var(--type-helper)', display: 'inline-flex', alignItems: 'center', gap: 4 }}>
        <CheckCircle2 size={14} aria-hidden="true" /> Đã xác nhận
      </span>
    );
  }
  return <span style={{ color: 'var(--text-warning)', fontWeight: 600, fontSize: 'var(--type-helper)' }}>Chờ phụ huynh xác nhận</span>;
}

/** One post of the class feed, read only: no reaction, comment, pin, lock or delete controls. */
function ReadOnlyPostCard({ post }: { post: ClassPostDto }) {
  let cardClass = 'cb-post-card';
  if (post.isPinned) {
    cardClass = 'cb-post-card cb-post-card--pinned';
  }

  return (
    <article className={cardClass} data-testid="read-only-post">
      <div className="cb-post-header">
        <div style={{ minWidth: 0 }}>
          <div style={{ display: 'flex', alignItems: 'center', gap: 6, flexWrap: 'wrap', marginBottom: 2 }}>
            <span className="badge badge--violet">{getPostCategoryLabel(post.category)}</span>
            {post.isPinned && (
              <span className="badge badge--amber">
                <Pin size={12} aria-hidden="true" /> Đã ghim
              </span>
            )}
          </div>
          <div className="cb-post-meta">
            <span>
              {post.authorName} · Đăng lúc: {formatViFullDateTime(post.createdAt)}
            </span>
          </div>
        </div>
      </div>

      <h3 className="cb-post-title">{post.title}</h3>
      <p className="cb-post-content">{post.content}</p>

      <PostAttachmentsRenderer attachments={post.attachments} />

      <div className="cb-reaction-bar">
        <span style={{ fontSize: 'var(--type-helper)', color: 'var(--text-secondary)' }}>{post.reactionCount} cảm xúc</span>
        <span style={{ fontSize: 'var(--type-helper)', color: 'var(--text-secondary)', display: 'inline-flex', alignItems: 'center', gap: 4, marginLeft: 'auto' }}>
          <MessageCircle size={14} aria-hidden="true" /> {post.comments.length} bình luận
        </span>
        {!post.allowComments && (
          <span style={{ fontSize: 'var(--type-helper)', color: 'var(--text-warning)', fontWeight: 600 }}>(Đã tắt bình luận)</span>
        )}
      </div>

      {post.comments.length > 0 && (
        <div className="cb-comments-list">
          {post.comments.map((comment) => (
            <div key={comment.id} className="cb-comment-item" data-testid="read-only-comment">
              <div style={{ fontSize: 'var(--type-helper)', fontWeight: 700, color: 'var(--text-primary)' }}>
                {comment.authorName}{' '}
                <span style={{ fontWeight: 400, color: 'var(--text-secondary)' }}>({comment.authorRoleLabel})</span>
              </div>
              <div style={{ fontSize: 'var(--type-helper)', color: 'var(--text-primary)', overflowWrap: 'anywhere' }}>{comment.content}</div>
            </div>
          ))}
        </div>
      )}
    </article>
  );
}

/** The weekly evaluation of one student, read only (UC-58 A5). */
function EvaluationDetails({ evaluation }: { evaluation: StudentEvaluationDto }) {
  const labelStyle = { display: 'block', fontWeight: 700, fontSize: 'var(--type-label)', color: 'var(--text-primary)', marginBottom: 4 };
  const textStyle = { margin: 0, color: 'var(--text-primary)', overflowWrap: 'anywhere' as const, whiteSpace: 'pre-wrap' as const };

  let acknowledgementText = 'Phụ huynh chưa xác nhận đã đọc.';
  if (evaluation.isAcknowledged) {
    acknowledgementText = 'Đã được phụ huynh xác nhận';
    if (evaluation.acknowledgedAt) {
      acknowledgementText = `${acknowledgementText} lúc ${formatViFullDateTime(evaluation.acknowledgedAt)}`;
    }
    if (evaluation.acknowledgedByGuardianName) {
      acknowledgementText = `${acknowledgementText} (${evaluation.acknowledgedByGuardianName})`;
    }
  }

  return (
    <div style={{ display: 'flex', flexDirection: 'column', gap: 14 }} data-testid="evaluation-details">
      <p style={{ margin: 0, fontSize: 'var(--type-helper)', color: 'var(--text-secondary)' }}>
        Giáo viên: {evaluation.teacherName} · Tuần {evaluation.weekNumber}
      </p>
      <div>
        <span style={labelStyle}>Đánh giá nề nếp</span>
        <span className={ratingBadgeClass(evaluation.rating)}>{ratingLabel(evaluation.rating)}</span>
      </div>
      <div>
        <span style={labelStyle}>Huy hiệu</span>
        {evaluation.badges.length === 0 && <p style={textStyle}>--</p>}
        {evaluation.badges.length > 0 && (
          <div style={{ display: 'flex', flexWrap: 'wrap', gap: 6 }}>
            {evaluation.badges.map((badge) => (
              <span key={badge} className="badge badge--green">{badge}</span>
            ))}
          </div>
        )}
      </div>
      <div>
        <span style={labelStyle}>Lời nhận xét của cô giáo</span>
        <p style={textStyle}>{evaluation.teacherNote}</p>
      </div>
      <div>
        <span style={labelStyle}>Dặn dò riêng cho phụ huynh</span>
        <p style={textStyle}>{evaluation.privateRemind || '--'}</p>
      </div>
      <div>
        <span style={labelStyle}>Xác nhận của phụ huynh</span>
        <p style={textStyle}>{acknowledgementText}</p>
      </div>
      {evaluation.isAcknowledged && (
        <div>
          <span style={labelStyle}>Phản hồi của phụ huynh</span>
          <p style={textStyle}>{evaluation.parentFeedback || '--'}</p>
        </div>
      )}
      {evaluation.isLocked && !evaluation.isAcknowledged && (
        <p style={{ margin: 0, color: 'var(--text-link)', fontWeight: 700, fontSize: 'var(--type-helper)', display: 'inline-flex', alignItems: 'center', gap: 4 }}>
          <Lock size={14} aria-hidden="true" /> Đã chốt nhận xét
        </p>
      )}
    </div>
  );
}

export default function ClassContactBookViewPage() {
  const [searchParams, setSearchParams] = useSearchParams();
  const [schoolYear, setSchoolYear] = useState<SchoolYearDto | null>(null);
  const [classes, setClasses] = useState<ClassSummaryDto[]>([]);
  const [loadingClasses, setLoadingClasses] = useState(true);
  const [activeTab, setActiveTab] = useState<TabKey>('feed');
  const [posts, setPosts] = useState<ClassPostDto[]>([]);
  const [loadingPosts, setLoadingPosts] = useState(false);
  const [roster, setRoster] = useState<StudentEvaluationRosterItemDto[]>([]);
  const [loadingRoster, setLoadingRoster] = useState(false);
  const [openedEvaluation, setOpenedEvaluation] = useState<StudentEvaluationRosterItemDto | null>(null);

  const schoolWeeks = useMemo(
    () => computeSchoolWeeks(schoolYear?.startDate, schoolYear?.endDate),
    [schoolYear],
  );
  const [weekNumber, setWeekNumber] = useState<number>(() => computeSchoolWeeks().currentWeek);

  // The chosen class stays in component state (any legacy ?classId=… is read once and removed from the URL)
  const [preferredClassId, setPreferredClassId] = useState<number | null>(() => {
    const raw = Number(searchParams.get(CLASS_PARAMETER));
    return Number.isInteger(raw) && raw > 0 ? raw : null;
  });

  useEffect(() => {
    if (searchParams.toString().length > 0) {
      const raw = Number(searchParams.get(CLASS_PARAMETER));
      if (Number.isInteger(raw) && raw > 0) setPreferredClassId(raw);
      setSearchParams({}, { replace: true });
    }
  }, [searchParams, setSearchParams]);

  let selectedClass: ClassSummaryDto | null = null;
  for (const schoolClass of classes) {
    if (schoolClass.id === preferredClassId) {
      selectedClass = schoolClass;
    }
  }
  if (selectedClass === null && classes.length > 0) {
    selectedClass = classes[0];
  }
  const selectedClassId = selectedClass ? selectedClass.id : null;

  // The active school year and its classes
  useEffect(() => {
    const loadClasses = async () => {
      setLoadingClasses(true);
      try {
        const yearResponse = await classApi.getActiveSchoolYear();
        const activeYear = yearResponse.data ?? null;
        setSchoolYear(activeYear);
        if (activeYear) {
          setWeekNumber(computeSchoolWeeks(activeYear.startDate, activeYear.endDate).currentWeek);
          const classResponse = await classApi.getClasses(activeYear.id);
          setClasses(sortClasses(classResponse.data ?? []));
        }
      } catch (error) {
        toast.error(asApiError(error).message);
      } finally {
        setLoadingClasses(false);
      }
    };
    void loadClasses();
  }, []);

  // The class feed of the chosen class
  useEffect(() => {
    if (selectedClassId === null) {
      return;
    }
    const loadPosts = async () => {
      setLoadingPosts(true);
      try {
        const response = await contactBookApi.getClassPosts(selectedClassId);
        setPosts(response.data ?? []);
      } catch (error) {
        setPosts([]);
        toast.error(asApiError(error).message);
      } finally {
        setLoadingPosts(false);
      }
    };
    void loadPosts();
  }, [selectedClassId]);

  // The weekly evaluations of the chosen class and week
  useEffect(() => {
    if (selectedClassId === null) {
      return;
    }
    const loadRoster = async () => {
      setLoadingRoster(true);
      try {
        const response = await contactBookApi.getClassEvaluationsRoster(selectedClassId, weekNumber);
        setRoster(response.data ?? []);
      } catch (error) {
        setRoster([]);
        toast.error(asApiError(error).message);
      } finally {
        setLoadingRoster(false);
      }
    };
    void loadRoster();
  }, [selectedClassId, weekNumber]);

  const chooseClass = (classId: number) => {
    setPreferredClassId(classId);
  };

  let evaluatedCount = 0;
  for (const item of roster) {
    if (item.evaluation) {
      evaluatedCount = evaluatedCount + 1;
    }
  }

  if (loadingClasses) {
    return (
      <div className="container" style={{ textAlign: 'center', padding: '60px 0' }}>
        <RefreshCw size={36} className="spin" color="var(--color-accent)" style={{ margin: '0 auto 16px' }} aria-hidden="true" />
        <div style={{ fontWeight: 700, color: 'var(--text-primary)' }}>Đang tải danh sách lớp...</div>
      </div>
    );
  }

  return (
    <div className="container">
      <header className="page-header" style={{ marginBottom: 20 }}>
        <span className="badge badge--violet" style={{ marginBottom: 8 }}>
          <Eye size={14} aria-hidden="true" /> Chỉ xem
        </span>
        <h1 style={{ margin: '4px 0 8px' }}>Sổ liên lạc lớp</h1>
        <p style={{ color: 'var(--text-secondary)', margin: 0 }}>
          Năm học: <strong>{schoolYear ? schoolYear.yearName : '—'}</strong> · Xem bảng tin lớp và sổ nhận xét học sinh của mọi lớp. Trang này chỉ để xem, không đăng bài, bình luận hay sửa nhận xét.
        </p>
      </header>

      {classes.length === 0 && (
        <div className="card" style={{ textAlign: 'center', padding: 40 }}>
          <p style={{ margin: 0, color: 'var(--text-secondary)' }}>Năm học đang hoạt động chưa có lớp học nào.</p>
        </div>
      )}

      {selectedClass !== null && (
        <>
          <div className="card responsive-filter-bar" style={{ marginBottom: 20, display: 'flex', alignItems: 'center', flexWrap: 'wrap', gap: 12 }}>
            <label htmlFor="contact-book-class" style={{ fontWeight: 700, fontSize: 'var(--type-label)', color: 'var(--text-primary)' }}>
              Lớp học:
            </label>
            <CustomSelect
              id="contact-book-class"
              className="input"
              style={{ flex: '1 1 260px', minWidth: 0, maxWidth: 420 }}
              value={selectedClass.id}
              searchable
              onChange={(event) => chooseClass(Number(event.target.value))}
            >
              {classes.map((schoolClass) => (
                <option key={schoolClass.id} value={schoolClass.id}>
                  {classOptionLabel(schoolClass)}
                </option>
              ))}
            </CustomSelect>
          </div>

          <div className="responsive-tabs" style={{ display: 'flex', flexWrap: 'wrap', gap: 10, marginBottom: 24, borderBottom: '1px solid var(--color-border)', paddingBottom: 10 }}>
            <button
              type="button"
              className={activeTab === 'feed' ? 'btn btn--primary' : 'btn btn--secondary'}
              aria-pressed={activeTab === 'feed'}
              onClick={() => setActiveTab('feed')}
            >
              <Newspaper size={16} aria-hidden="true" /> <span>Bảng tin lớp ({posts.length})</span>
            </button>
            <button
              type="button"
              className={activeTab === 'evaluations' ? 'btn btn--primary' : 'btn btn--secondary'}
              aria-pressed={activeTab === 'evaluations'}
              onClick={() => setActiveTab('evaluations')}
            >
              <Award size={16} aria-hidden="true" /> <span>Sổ nhận xét học sinh</span>
            </button>
          </div>

          {activeTab === 'feed' && (
            <section aria-label={`Bảng tin lớp ${selectedClass.className}`}>
              {loadingPosts && (
                <div className="card" style={{ textAlign: 'center', padding: 40, color: 'var(--text-primary)' }}>Đang tải bảng tin...</div>
              )}
              {!loadingPosts && posts.length === 0 && (
                <div className="card" style={{ textAlign: 'center', padding: 40 }}>
                  <p style={{ margin: 0, color: 'var(--text-secondary)' }}>Lớp chưa có bài viết nào trên bảng tin.</p>
                </div>
              )}
              {!loadingPosts && posts.length > 0 && (
                <div className="cb-post-list">
                  {posts.map((post) => (
                    <ReadOnlyPostCard key={post.id} post={post} />
                  ))}
                </div>
              )}
            </section>
          )}

          {activeTab === 'evaluations' && (
            <section aria-label={`Sổ nhận xét học sinh lớp ${selectedClass.className}`}>
              <div className="card responsive-filter-bar" style={{ marginBottom: 20, display: 'flex', alignItems: 'center', justifyContent: 'space-between', flexWrap: 'wrap', gap: 12 }}>
                <div style={{ display: 'flex', alignItems: 'center', gap: 10, flexWrap: 'wrap', flex: '1 1 260px', minWidth: 0 }}>
                  <label htmlFor="contact-book-week" style={{ fontWeight: 700, fontSize: 'var(--type-label)', color: 'var(--text-primary)' }}>
                    Chọn tuần học:
                  </label>
                  <CustomSelect
                    id="contact-book-week"
                    className="input"
                    style={{ flex: '1 1 200px', minWidth: 0, maxWidth: 280 }}
                    value={weekNumber}
                    onChange={(event) => setWeekNumber(Number(event.target.value))}
                  >
                    {schoolWeeks.weeks.map((week) => (
                      <option key={week.weekNumber} value={week.weekNumber} disabled={week.isFuture}>
                        {week.isFuture ? `${week.label} (Chưa đến)` : week.label}
                      </option>
                    ))}
                  </CustomSelect>
                </div>
                <span style={{ fontSize: 'var(--type-helper)', color: 'var(--text-secondary)' }}>
                  Đã nhận xét: <strong>{evaluatedCount}</strong> / {roster.length} học sinh
                </span>
              </div>

              {loadingRoster && (
                <div className="card" style={{ textAlign: 'center', padding: 40, color: 'var(--text-primary)' }}>Đang tải danh sách học sinh...</div>
              )}
              {!loadingRoster && (
                <div
                  className="card table-scroll-cue"
                  style={{ padding: 0, overflowX: 'auto' }}
                  role="region"
                  tabIndex={0}
                  aria-label={`Nhận xét tuần ${weekNumber} của lớp ${selectedClass.className}`}
                >
                  <table style={{ width: '100%', minWidth: 720, borderCollapse: 'collapse', textAlign: 'left' }}>
                    <thead>
                      <tr style={{ borderBottom: '2px solid var(--color-border)' }}>
                        <th style={{ padding: '12px 16px', fontSize: 'var(--type-label)' }}>Học sinh</th>
                        <th style={{ padding: '12px 16px', fontSize: 'var(--type-label)' }}>Đánh giá nề nếp</th>
                        <th style={{ padding: '12px 16px', fontSize: 'var(--type-label)' }}>Huy hiệu</th>
                        <th style={{ padding: '12px 16px', fontSize: 'var(--type-label)' }}>Xác nhận PH</th>
                        <th style={{ padding: '12px 16px', fontSize: 'var(--type-label)', textAlign: 'right' }}>Chi tiết</th>
                      </tr>
                    </thead>
                    <tbody>
                      {roster.length === 0 && (
                        <tr>
                          <td colSpan={5} style={{ padding: 24, textAlign: 'center', color: 'var(--text-secondary)' }}>
                            Lớp chưa có học sinh.
                          </td>
                        </tr>
                      )}
                      {roster.map((item) => (
                        <tr key={item.studentId} style={{ borderBottom: '1px solid var(--color-border)' }} data-testid={`evaluation-row-${item.studentCode}`}>
                          <td style={{ padding: '12px 16px' }}>
                            <div style={{ fontWeight: 700, color: 'var(--text-primary)' }}>{item.studentName}</div>
                            <div style={{ fontSize: 'var(--type-helper)', color: 'var(--text-secondary)' }}>{item.studentCode}</div>
                          </td>
                          <td style={{ padding: '12px 16px' }}>
                            {item.evaluation && (
                              <span className={ratingBadgeClass(item.evaluation.rating)}>{ratingLabel(item.evaluation.rating)}</span>
                            )}
                            {!item.evaluation && (
                              <span style={{ color: 'var(--text-secondary)', fontSize: 'var(--type-helper)' }}>Chưa nhận xét</span>
                            )}
                          </td>
                          <td style={{ padding: '12px 16px', fontSize: 'var(--type-helper)', color: 'var(--text-secondary)' }}>
                            {item.evaluation && item.evaluation.badges.length > 0 ? `${item.evaluation.badges.length} huy hiệu` : '--'}
                          </td>
                          <td style={{ padding: '12px 16px' }}>
                            <AcknowledgementStatus evaluation={item.evaluation} />
                          </td>
                          <td style={{ padding: '12px 16px', textAlign: 'right' }}>
                            {item.evaluation && (
                              <button
                                type="button"
                                className="btn btn--secondary btn--sm"
                                onClick={() => setOpenedEvaluation(item)}
                                aria-label={`Xem chi tiết nhận xét của ${item.studentName}`}
                              >
                                Xem chi tiết
                              </button>
                            )}
                          </td>
                        </tr>
                      ))}
                    </tbody>
                  </table>
                </div>
              )}
            </section>
          )}
        </>
      )}

      <GeometricModal
        open={openedEvaluation !== null}
        onClose={() => setOpenedEvaluation(null)}
        title={openedEvaluation ? openedEvaluation.studentName : ''}
        subtitle={openedEvaluation ? `${openedEvaluation.studentCode} · Tuần ${weekNumber}` : ''}
        badgeText="Chỉ xem"
        badgeColor="violet"
        icon={<Award size={20} color="var(--color-fg)" />}
        maxWidth="md"
      >
        {openedEvaluation && openedEvaluation.evaluation && <EvaluationDetails evaluation={openedEvaluation.evaluation} />}
      </GeometricModal>
    </div>
  );
}
