// /classes/import?schoolYearId=… – the class-assignment import (UC-69) as its own page (docs/ui-guidelines.md,
// "Modals and pages"): its preview table is too big for a popup, and a stray click must not lose the upload.
import { useEffect, useState } from 'react';
import { useNavigate, useSearchParams } from 'react-router';
import { ModalPresentation } from '../../components/common/GeometricModal';
import { ImportClassAssignmentsModal } from '../../components/classes/ImportClassAssignmentsModal';
import { classApi } from '../../services/implementations/classApi';
import type { SchoolYearDto } from '../../types/class.types';

const CLASS_LIST_PATH = '/classes';

export default function ClassImportPage() {
  const navigate = useNavigate();
  const [searchParams] = useSearchParams();
  const schoolYearId = Number(searchParams.get('schoolYearId'));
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
          onClose={() => navigate(`${CLASS_LIST_PATH}?schoolYearId=${schoolYear.id}`)}
          onImported={() => undefined}
        />
      </ModalPresentation.Provider>
    </div>
  );
}
