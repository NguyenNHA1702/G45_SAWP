import { useParentChild } from '../../contexts/ParentChildContext';
import { CustomSelect } from '../common/CustomSelect';
import './ChildSelectorPill.css';

export function ChildSelectorPill() {
  const { children, activeChild, selectChild, loading, isParent } = useParentChild();

  if (!isParent) {
    return null;
  }

  if (loading && !activeChild) {
    return <span className="child-selector__label" style={{ padding: '4px 10px', display: 'inline-flex', alignItems: 'center' }}>⏳ Đang tải...</span>;
  }

  if (children.length === 0) {
    return null;
  }

  return (
    <div className="child-selector" title="Chọn học sinh theo dõi">
      <span className="child-selector__icon" aria-hidden="true">👶</span>
      <span className="child-selector__label">Bé:</span>
      <CustomSelect
        id="child-selector-dropdown"
        aria-label="Chọn học sinh theo dõi"
        className="child-selector__select select--sm"
        value={activeChild?.studentId ?? ''}
        onChange={(e) => selectChild(Number(e.target.value))}
        style={{
          border: 'none',
          boxShadow: 'none',
          background: 'transparent',
          minHeight: 'auto',
          padding: '2px 4px',
          width: 'auto',
        }}
      >
        {children.map((child) => (
          <option key={child.studentId} value={child.studentId}>
            {child.fullName} — Lớp {child.currentClassName}
          </option>
        ))}
      </CustomSelect>
    </div>
  );
}
