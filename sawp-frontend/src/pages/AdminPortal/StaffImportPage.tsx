// /admin/users/import – the staff account import as its own page (docs/ui-guidelines.md, "Modals and pages").
import { useNavigate } from 'react-router';
import { ModalPresentation } from '../../components/common/GeometricModal';
import { StaffImportModal } from '../../components/admin/StaffImportModal';

const USER_LIST_PATH = '/admin/users';

export default function StaffImportPage() {
  const navigate = useNavigate();
  return (
    <div className="container">
      <ModalPresentation.Provider value="page">
        <StaffImportModal open onClose={() => navigate(USER_LIST_PATH)} onImported={() => undefined} />
      </ModalPresentation.Provider>
    </div>
  );
}
