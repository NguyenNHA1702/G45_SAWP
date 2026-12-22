// Student forms shown as their own pages (docs/ui-guidelines.md, "Modals and pages"): the create form, the Excel
// import with its result table, and the student record. Each page renders the same form component as the old popup,
// in the page presentation of GeometricModal, so a stray click cannot close it and lose what was typed.
import { useEffect, useState } from 'react';
import { useLocation, useNavigate, useParams } from 'react-router';
import { ModalPresentation } from '../../components/common/GeometricModal';
import { CreateStudentModal } from '../../components/students/CreateStudentModal';
import { DuplicateResolveModal } from '../../components/students/DuplicateResolveModal';
import { ExcelImportModal } from '../../components/students/ExcelImportModal';
import { StudentDetailModal } from '../../components/students/StudentDetailModal';
import type { CreateStudentDto, StudentProfileDto } from '../../types/student.types';

/** Where every student form page goes back to. */
const STUDENT_LIST_PATH = '/students';

/** /students/new – create a student record (UC-08). */
export function StudentCreatePage() {
  const navigate = useNavigate();
  const [pendingStudent, setPendingStudent] = useState<CreateStudentDto | null>(null);
  const [existingStudent, setExistingStudent] = useState<StudentProfileDto | null>(null);
  const [duplicateDialogOpen, setDuplicateDialogOpen] = useState(false);

  return (
    <div className="container">
      <ModalPresentation.Provider value="page">
        <CreateStudentModal
          open
          onClose={() => navigate(STUDENT_LIST_PATH)}
          onCreated={() => navigate(STUDENT_LIST_PATH)}
          onDuplicateDetected={(pending, existing) => {
            setPendingStudent(pending);
            setExistingStudent(existing);
            setDuplicateDialogOpen(true);
          }}
        />
      </ModalPresentation.Provider>
      <DuplicateResolveModal
        open={duplicateDialogOpen}
        onClose={() => setDuplicateDialogOpen(false)}
        pendingStudent={pendingStudent}
        existingStudent={existingStudent}
        onResolved={() => navigate(STUDENT_LIST_PATH)}
      />
    </div>
  );
}

/** /students/import – import student records from Excel (UC-10), with the result table. */
export function StudentImportPage() {
  const navigate = useNavigate();
  return (
    <div className="container">
      <ModalPresentation.Provider value="page">
        <ExcelImportModal open onClose={() => navigate(STUDENT_LIST_PATH)} onImportCompleted={() => undefined} />
      </ModalPresentation.Provider>
    </div>
  );
}

const STUDENT_DETAIL_ID_KEY = 'sawp_student_detail_id';

/** /students/detail (legacy /students/:studentId redirects here) – view and update one student record (UC-07, UC-09). */
export function StudentDetailPage() {
  const navigate = useNavigate();
  const location = useLocation();
  const params = useParams();
  const pathStudentId = Number(params.studentId);
  const [studentId] = useState<number>(() => {
    const stateId = Number((location.state as { studentId?: number } | null)?.studentId);
    if (Number.isInteger(stateId) && stateId > 0) {
      sessionStorage.setItem(STUDENT_DETAIL_ID_KEY, String(stateId));
      return stateId;
    }
    if (Number.isInteger(pathStudentId) && pathStudentId > 0) {
      sessionStorage.setItem(STUDENT_DETAIL_ID_KEY, String(pathStudentId));
      return pathStudentId;
    }
    const stored = Number(sessionStorage.getItem(STUDENT_DETAIL_ID_KEY));
    return Number.isInteger(stored) && stored > 0 ? stored : 0;
  });

  useEffect(() => {
    if (Number.isInteger(pathStudentId) && pathStudentId > 0) {
      navigate('/students/detail', { replace: true, state: { studentId: pathStudentId } });
    }
  }, [pathStudentId, navigate]);

  const isValidId = Number.isInteger(studentId) && studentId > 0;
  if (!isValidId) {
    return (
      <div className="container">
        <p role="alert">Mã hồ sơ học sinh không hợp lệ.</p>
      </div>
    );
  }
  return (
    <div className="container">
      <ModalPresentation.Provider value="page">
        <StudentDetailModal open studentId={studentId} onClose={() => navigate(STUDENT_LIST_PATH)} />
      </ModalPresentation.Provider>
    </div>
  );
}
