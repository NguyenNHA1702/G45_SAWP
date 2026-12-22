// /classes/import?schoolYearId=… – the class-assignment import (UC-21) as its own page (docs/ui-guidelines.md,
// "Modals and pages"): its preview table is too big for a popup, and a stray click must not lose the upload.
import { useEffect, useState } from 'react';
import { useLocation, useNavigate, useSearchParams } from 'react-router';
import { ModalPresentation } from '../../components/common/GeometricModal';
import { ImportClassAssignmentsModal } from '../../components/classes/ImportClassAssignmentsModal';
import { classApi } from '../../services/implementations/classApi';
import type { SchoolYearDto } from '../../types/class.types';

const CLASS_LIST_PATH = '/classes';
const CLASS_IMPORT_YEAR_KEY = 'sawp_class_import_year_id';

export default function ClassImportPage() {
  const navigate = useNavigate();
  const location = useLocation();
  const [searchParams, setSearchParams] = useSearchParams();
  const [schoolYearId] = useState<number>(() => {
    const stateId = Number((location.state as { schoolYearId?: number } | null)?.schoolYearId);
    if (Number.isInteger(stateId) && stateId > 0) {
      sessionStorage.setItem(CLASS_IMPORT_YEAR_KEY, String(stateId));
      return stateId;
    }
    const queryId = Number(searchParams.get('schoolYearId'));
    if (Number.isInteger(queryId) && queryId > 0) {
      sessionStorage.setItem(CLASS_IMPORT_YEAR_KEY, String(queryId));
      return queryId;
    }
    const stored = Number(sessionStorage.getItem(CLASS_IMPORT_YEAR_KEY));
    return Number.isInteger(stored) && stored > 0 ? stored : 0;
  });

  useEffect(() => {
    if (searchParams.toString().length > 0) {
      setSearchParams({}, { replace: true });
    }
  }, [searchParams, setSearchParams]);
  const [schoolYear, setSchoolYear] = useState<SchoolYearDto | null>(null);
  const [loading, setLoading] = useState(true);

  useEffect(() => {
    const loadSchoolYear = async () => {
      try {
        const res = await classApi.getSchoolYears();
        const years = res.data ?? [];
        let found: SchoolYearDto | null = null;
        for (const year of years) {
          if (year.id === schoolYearId) {
            found = year;
          }
        }
        setSchoolYear(found);
      } finally {
        setLoading(false);
      }
    };
    void loadSchoolYear();
  }, [schoolYearId]);

  if (loading) {
    return (
      <div className="container">
        <p>Đang tải năm học...</p>
      </div>
    );
  }
  if (!schoolYear) {
    return (
      <div className="container">
        <p role="alert">Không tìm thấy năm học để nhập xếp lớp. Vui lòng mở lại từ trang Quản lý lớp học.</p>
      </div>
    );
  }
  return (
    <div className="container">
      <ModalPresentation.Provider value="page">
        <ImportClassAssignmentsModal
          open
          schoolYear={schoolYear}
          onClose={() => navigate(CLASS_LIST_PATH, { state: { schoolYearId: schoolYear.id } })}
          onImported={() => undefined}
        />
      </ModalPresentation.Provider>
    </div>
  );
}
