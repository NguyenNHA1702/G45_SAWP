// The warnings of a class import preview (UC-21 step 4).
//
// A whole school year can give hundreds of age warnings (OVR-23, BR-79), one long sentence per student. Listing every
// sentence filled the screen and pushed the class table far down. This box shows the class warnings as a list, and the
// age warnings grouped by their text: each text once, with the number of students, and the students under it by class
// in a box that scrolls. A group opens on a click; small groups start open.
import React from 'react';
import { AlertTriangle } from 'lucide-react';
import { TextWithKeys } from '../import/TextWithKeys';
import { KeyValue } from '../import/KeyValue';
import { isTextSelected } from '../../utils/textSelection';
import type { ClassImportAgeWarningDto } from '../../types/classImport.types';

// A file with at most this many age warnings shows every group open; a larger file starts with the groups closed.
const MAX_AGE_WARNINGS_SHOWN_OPEN = 5;

interface StudentsOfClass {
  className: string;
  students: ClassImportAgeWarningDto[];
}

interface AgeWarningGroup {
  text: string;
  messageCode: string;
  studentCount: number;
  classes: StudentsOfClass[];
}

// Groups the age warnings by their text, and the students of each text by class.
function groupAgeWarnings(ageWarnings: ClassImportAgeWarningDto[]): AgeWarningGroup[] {
  const groups: AgeWarningGroup[] = [];
  for (const warning of ageWarnings) {
    let group = groups.find((g) => g.text === warning.text);
    if (group === undefined) {
      group = { text: warning.text, messageCode: warning.messageCode, studentCount: 0, classes: [] };
      groups.push(group);
    }
    group.studentCount = group.studentCount + 1;

    let studentsOfClass = group.classes.find((c) => c.className === warning.className);
    if (studentsOfClass === undefined) {
      studentsOfClass = { className: warning.className, students: [] };
      group.classes.push(studentsOfClass);
    }
    studentsOfClass.students.push(warning);
  }

  // Texts, classes and student codes in reading order: numbers inside them compare as numbers ("Khối 2" before "Khối 10")
  const readingOrder = { numeric: true };
  groups.sort((a, b) => a.text.localeCompare(b.text, 'vi', readingOrder));
  for (const group of groups) {
    group.classes.sort((a, b) => a.className.localeCompare(b.className, 'vi', readingOrder));
    for (const studentsOfClass of group.classes) {
      studentsOfClass.students.sort((a, b) => a.studentCode.localeCompare(b.studentCode, 'vi', readingOrder));
    }
  }
  return groups;
}

interface ClassImportWarningsProps {
  /** Every warning as one sentence each; shown as a plain list when the API gives no grouped warnings. */
  warnings: string[];
  classWarnings?: string[];
  ageWarnings?: ClassImportAgeWarningDto[];
  /** Values to mark as keys in the warning texts: the sheet names and the class names of the file. */
  keyValues?: string[];
}

export const ClassImportWarnings: React.FC<ClassImportWarningsProps> = ({ warnings, classWarnings, ageWarnings, keyValues = [] }) => {
  if (warnings.length === 0) {
    return null;
  }

  const hasGroupedWarnings = classWarnings !== undefined && ageWarnings !== undefined;
  const ageWarningGroups = hasGroupedWarnings ? groupAgeWarnings(ageWarnings) : [];
  const ageWarningCount = hasGroupedWarnings ? ageWarnings.length : 0;
  const groupsStartOpen = ageWarningCount <= MAX_AGE_WARNINGS_SHOWN_OPEN;

  return (
    <div className="import-warnings" data-testid="class-import-warnings">
      <div className="import-warnings__title">
        <AlertTriangle size={16} aria-hidden="true" /> Cảnh báo ({warnings.length})
      </div>

      {!hasGroupedWarnings && (
        <ul className="import-warnings__list">
          {warnings.map((w) => (
            <li key={w}>
              <TextWithKeys text={w} values={keyValues} />
            </li>
          ))}
        </ul>
      )}

      {hasGroupedWarnings && classWarnings.length > 0 && (
        <ul className="import-warnings__list" data-testid="class-import-class-warnings">
          {classWarnings.map((w) => (
            <li key={w}>
              <TextWithKeys text={w} values={keyValues} />
            </li>
          ))}
        </ul>
      )}

      {hasGroupedWarnings && ageWarningCount > 0 && (
        <div className="import-warnings__ages" data-testid="class-import-age-warnings">
          <p className="import-warnings__ages-intro">
            {ageWarningCount} học sinh có độ tuổi khác độ tuổi chuẩn của khối, theo từng nội dung cảnh báo:
          </p>
          {ageWarningGroups.map((group) => (
            <details
              key={group.text}
              className="import-warnings__group"
              open={groupsStartOpen}
              data-testid="class-import-age-warning-group"
            >
              <summary
                onClick={(e) => {
                  // Selecting the text to copy it does not open or close the group
                  if (isTextSelected()) {
                    e.preventDefault();
                  }
                }}
              >
                <span>{group.text}</span>{' '}
                <strong className="import-warnings__count">({group.studentCount} học sinh)</strong>
              </summary>
              <div
                className="import-warnings__students"
                tabIndex={0}
                role="region"
                aria-label={`Học sinh có cảnh báo: ${group.text}`}
              >
                <ul className="import-warnings__list">
                  {group.classes.map((studentsOfClass) => (
                    <li key={studentsOfClass.className}>
                      <strong>
                        Lớp <KeyValue value={studentsOfClass.className} /> ({studentsOfClass.students.length}):
                      </strong>
                      {studentsOfClass.students.map((s, index) => (
                        <React.Fragment key={s.studentCode}>
                          {index > 0 ? '; ' : ' '}
                          <KeyValue value={s.studentCode} /> {s.fullName}
                        </React.Fragment>
                      ))}
                    </li>
                  ))}
                </ul>
              </div>
            </details>
          ))}
        </div>
      )}
    </div>
  );
};
